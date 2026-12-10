// Crystal Garden: the light around the crystals, one additive mesh. A floor the crystals grow out of: a warm pool at
// the heart of the garden, thin spokes of light that turn slowly against the garden, a bright ring at its edge, a
// hexagonal footing of light under every main crystal, a soft aura along each crystal, a four-point glint that
// flares on every tip, and fine motes of light drifting up off the tips with the treble. The kicks that run out
// through the garden draw a ring on the floor too. The same state and colour arrays as XrMusicViz/CrystalGarden
// place everything, so nothing is rebuilt on the CPU. Additive, with the coverage kept in alpha, so it glows on
// black and still reads over passthrough; hidden behind the crystals by the depth test. The floor and the footings
// fade when the eye is below the floor, where they would lie across the crystals.
//
// Mesh layout:
//   vertex = floor position for the disc (kind 0), zero for the rest
//   uv0    = band index, kind (0 floor disc, 1 footing, 2 tip glint, 3 mote, 4 aura), corner (-1..1)
//   uv1    = crystal axis (x, z), base radius of the crystal, random number
//   uv2    = turn of the crystal's hexagon, height scale, lean (x, z)
//   uv3    = for a mote: the share of the treble it waits for to show, its phase; then the tip length, palette index
//   uv4    = where the apex sits off the axis, in metres (x, z)
Shader "XrMusicViz/CrystalGardenGlow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha One, One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"

            #define CRYSTALS 48
            #define GARDEN 1.22
            #define RING 1.40
            #define DISC 1.60
            #define FOOT 0.34
            #define SPOKES 30.0
            #define TAU 6.2831853

            float4 _State[CRYSTALS];    // x: level, y: peak hold, z: glint
            float4 _Tints[CRYSTALS];    // linear colour of each palette slot
            float4 _Ramp[6];            // the palette from the heart of the garden to its rim
            float4 _Spin;               // x: cos and y: sin of the turn of the garden, z: clock in seconds, w: the turn
            float4 _Drive;              // x: mid glow, y: bass hit, z: treble, w: treble hit
            float4 _Wave;               // radii of the kicks travelling out from the middle
            float4 _WaveAmp;            // how bright each of them is
            float4 _Mood;               // x: bass level, y: how calm the garden is

            struct appdata
            {
                float4 vertex : POSITION;
                float4 info : TEXCOORD0;
                float4 axis : TEXCOORD1;
                float4 extra : TEXCOORD2;
                float4 mote : TEXCOORD3;
                float4 apex : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 a : TEXCOORD0;       // kind, then what the kind needs
                float4 b : TEXCOORD1;
                float4 c : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float2 Turned(float2 p)
            {
                return float2(_Spin.x * p.x + _Spin.y * p.y, -_Spin.y * p.x + _Spin.x * p.y);
            }

            float WaveAt(float dist)
            {
                float w = 0.0;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float d = (dist - _Wave[k]) * 3.2;
                    w += _WaveAmp[k] * exp(-d * d);
                }
                return w;
            }

            // The same shape as the crystals' vertex shader: only the apex is needed here.
            float ApexHeight(float lvl, float pk, float wave, float size, float tipMax, float rnd)
            {
                float breath = 0.022 * size * sin(_Spin.z * 0.85 + rnd * 25.13);
                float hc = (0.12 + lvl) * size + breath + 0.10 * min(wave, 1.0) * min(size, 1.0);
                // Above 0.95 m the body saturates smoothly toward 1.2 m: the loudest kick keeps the garden in the frame.
                float over = max(hc - 0.95, 0.0);
                hc += 0.25 * (1.0 - exp(-over * 4.0)) - over;
                float ht = min(tipMax, 0.42 * hc);
                float lift = min(0.12, max(pk - lvl, 0.0) * 0.55);
                float gap = (0.014 + 0.006 * sin(_Spin.z * 1.3 + rnd * 40.0) + lift) * size;
                return max(hc - ht, 0.02) + gap + ht;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int id = (int)(v.info.x + 0.5);
                float kind = v.info.y;
                float2 corner = v.info.zw;
                o.a = float4(kind, corner, 0);
                o.b = float4(0, 0, 0, 0);
                o.c = float4(0, 0, 0, 0);

                // Seen from below the floor, the floor light and the footings would lie across the crystals: they fade.
                float eyeHeight = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).y;
                float floorSeen = lerp(0.35, 1.0, saturate(eyeHeight * 4.0 + 0.5));

                if (kind < 0.5)
                {
                    o.pos = UnityObjectToClipPos(float4(v.vertex.xyz, 1));
                    o.a = float4(0, v.vertex.x, v.vertex.z, 0);
                    o.b = float4(floorSeen, 0, 0, 0);
                    return o;
                }

                float2 centre = v.axis.xy;
                float r0 = v.axis.z;
                float rnd = v.axis.w;
                float yaw = v.extra.x;
                float size = v.extra.y;
                float2 lean = v.extra.zw;
                float tipMax = v.mote.z;
                int pal = (int)(v.mote.w + 0.5);
                float4 st = _State[id];
                float lvl = st.x;
                float pk = max(st.y, lvl);
                float glint = st.z;
                float3 tint = _Tints[pal].rgb;
                float waveC = WaveAt(length(centre));
                float ya = ApexHeight(lvl, pk, waveC, size, tipMax, rnd);

                if (kind < 1.5)
                {
                    // A pool of light and a hexagonal footing on the floor under the crystal.
                    float2 turned = Turned(centre) + corner * FOOT;
                    o.pos = UnityObjectToClipPos(float4(turned.x, -0.006, turned.y, 1));
                    float s, c;
                    sincos(yaw, s, c);
                    // The hexagon turns with the garden: its angle is the crystal's own, less the turn.
                    float cy = c * _Spin.x + s * _Spin.y;
                    float sy = s * _Spin.x - c * _Spin.y;
                    o.a = float4(1, corner, lvl);
                    o.b = float4(tint, waveC);
                    o.c = float4(cy, sy, r0, floorSeen);
                    return o;
                }

                float2 apexFlat = centre + lean * ya + v.apex.xy;
                if (kind > 3.5)
                {
                    // The aura: a soft strip of light along the crystal, facing the viewer, from its foot to its tip,
                    // and pushed back along the line of sight, so the crystal hides it and it only glows around it.
                    float2 turnedFoot = Turned(centre);
                    float2 turnedTip = Turned(apexFlat);
                    float3 pFoot = UnityObjectToViewPos(float3(turnedFoot.x, 0.02, turnedFoot.y));
                    float3 pTip = UnityObjectToViewPos(float3(turnedTip.x, ya + 0.05, turnedTip.y));
                    float2 along = pTip.xy - pFoot.xy;
                    float alongLen = length(along);
                    along = alongLen > 1e-4 ? along / alongLen : float2(0, 1);
                    float s = corner.y * 0.5 + 0.5;
                    float3 p = lerp(pFoot, pTip, s);
                    p.xy += float2(-along.y, along.x) * (corner.x * (0.16 + 0.1 * lvl)) + along * (corner.y * 0.08);
                    p *= 1.0 + 0.22 / max(-p.z, 0.1);
                    o.pos = mul(UNITY_MATRIX_P, float4(p, 1));
                    float paleness = saturate((dot(tint, float3(0.2126, 0.7152, 0.0722)) - 0.25) / 0.45);
                    float amount = min(0.05 + 0.2 * lvl + 0.22 * waveC + 0.1 * _Drive.x, 0.45) * (1.0 - 0.55 * paleness) * 0.75;
                    o.a = float4(4, corner, amount);
                    o.b = float4(tint, 0);
                    return o;
                }

                float3 offset = float3(0, 0, 0);
                float strength;
                float reach;
                if (kind < 2.5)
                {
                    // The glint on the tip: a star that flares with the treble and never quite goes out.
                    strength = glint * 1.2 + 0.12 + 0.25 * lvl;
                    reach = (0.04 + 0.14 * glint + 0.03 * lvl) * 0.4;
                }
                else
                {
                    // A mote drifts up from the tip and fades; more of them show as the treble rises.
                    float phase = v.mote.y;
                    float age = frac(_Spin.z * 0.302394 + phase);
                    float seen = saturate((_Drive.z * 1.8 + 0.05 - v.mote.x) * 6.0);
                    offset = float3(sin(_Spin.z * 0.9 + phase * 17.0) * 0.07, 0.05 + age * 0.5, cos(_Spin.z * 0.7 + phase * 23.0) * 0.07);
                    strength = seen * sin(age * 3.14159);
                    reach = (0.026 + 0.022 * frac(phase * 7.3)) * 0.4;
                }

                float2 turnedApex = Turned(apexFlat);
                float3 local = float3(turnedApex.x, ya, turnedApex.y) + offset;
                float3 viewPos = UnityObjectToViewPos(local);
                viewPos.z += 0.08;      // in front of the tip it flares on
                viewPos.xy += corner * reach;
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                o.a = float4(kind, corner, strength);
                o.b = float4(lerp(tint, float3(1, 1, 1), 0.7), 0);
                return o;
            }

            // How much of its floor light a colour keeps: pale colours (Mono, the ends of Ocean and Ember) would wash the floor grey.
            float Keep(float3 tint)
            {
                return 1.0 - 0.55 * saturate((dot(tint, float3(0.2126, 0.7152, 0.0722)) - 0.25) / 0.45);
            }

            // A soft line of the given half width at `at`, about a pixel wide at the least.
            float SoftLine(float x, float at, float width, float pixel)
            {
                float hw = max(width, pixel * 1.1);
                float t = saturate(1.0 - abs(x - at) / hw);
                return t * t * (3.0 - 2.0 * t) * lerp(1.0, saturate(width / hw), 0.6);
            }

            float SStep(float lo, float hi, float x)
            {
                float t = saturate((x - lo) / (hi - lo));
                return t * t * (3.0 - 2.0 * t);
            }

            // The palette from the heart of the garden (0) to its rim (1).
            float3 Ramp(float t)
            {
                float x = saturate(t) * 5.0;
                int i0 = (int)min(floor(x), 4.0);
                return lerp(_Ramp[i0].rgb, _Ramp[i0 + 1].rgb, x - i0);
            }

            half4 FloorLight(v2f i)
            {
                float2 p = i.a.yz;
                float r = length(p);
                float pixel = max(fwidth(r), 1e-4);

                // Bass colour at the heart, treble colour at the rim, like the crystals standing on it.
                float t = saturate(r / GARDEN);
                float3 tint = Ramp(t * t);
                float3 pale = lerp(tint, float3(1, 1, 1), 0.35);

                float bass = _Mood.x;
                float mid = _Drive.x;
                float lift = 0.5 + 0.45 * bass + 0.3 * mid;
                float ringMain = SoftLine(r, RING, 0.010, pixel);
                float faint = SoftLine(r, RING + 0.11, 0.006, pixel) + SoftLine(r, 0.50 * GARDEN, 0.006, pixel) + SoftLine(r, 0.82 * GARDEN, 0.006, pixel);
                // The warm pool the crystals grow out of.
                float wash = exp(-r * r * 1.5) * (0.10 + 0.30 * bass + 0.30 * _Drive.y + 0.08 * mid) * 0.16;

                float ring = 0.0;
                float body = 0.0;
                float travel = 0.0;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float d = r - _Wave[k];
                    ring += _WaveAmp[k] * exp(-d * d * 160.0);
                    body += _WaveAmp[k] * exp(-d * d * 14.0);
                    travel += _WaveAmp[k] * exp(-d * d * 8.0);
                }

                // Radial spokes that turn slowly against the garden, and run brighter as a kick passes over them.
                float fa = (atan2(p.y, p.x) - _Spin.w * 0.5) * (SPOKES / TAU);
                float nearestSpoke = round(fa);
                float da = abs(fa - nearestSpoke) * (TAU / SPOKES);
                float spoke = SoftLine(r * sin(min(da, 1.5)), 0.0, 0.007, pixel);
                float twinkle = 0.6 + 0.4 * sin(_Spin.z * 0.9 + nearestSpoke * (7.0 * TAU / SPOKES));
                float spokeZone = SStep(0.30, 0.70, r) * (1.0 - SStep(RING, DISC - 0.05, r));
                float spokes = spoke * spokeZone * (0.07 * twinkle + 0.45 * min(travel, 1.0) + 0.12 * mid);

                float edgeFade = 1.0 - SStep(DISC - 0.22, DISC, r);        // the lines end with the disc
                float waveFade = 1.0 - SStep(RING - 0.2, RING + 0.15, r);  // the kick's light dies away before it reaches the edge
                float soft = Keep(tint) * (0.22 * faint + wash);
                float kick = (ring * 0.9 + body * 0.18) * waveFade;
                float3 acc = pale * (ringMain * lift + kick + spokes) + tint * soft;
                float cover = (ringMain * lift + kick + spokes + soft) * edgeFade;
                acc *= edgeFade;
                return half4(XrToneMap(acc / max(cover, 1e-3)), saturate(cover) * i.b.x);
            }

            half4 Footing(v2f i)
            {
                float2 p = i.a.yz * FOOT;
                float d = length(p);
                float3 tint = i.b.rgb;
                float lvl = i.a.w;
                float wave = i.b.w;
                float mid = _Drive.x;
                float3 pale = lerp(tint, float3(1, 1, 1), 0.4);

                // The hexagon of the footing, turned to the crystal's own.
                float2 q = float2(i.c.x * p.x + i.c.y * p.y, -i.c.y * p.x + i.c.x * p.y);
                float hexd = max(abs(q.y), 0.8660254 * abs(q.x) + 0.5 * abs(q.y));
                float pixel = max(fwidth(hexd), 1e-4);
                float socket = SoftLine(hexd, 0.8660254 * i.c.z + 0.02, 0.0075, pixel);
                float pool = pow(saturate(1.0 - d / FOOT), 2.6);

                float power = (0.03 + 0.20 * lvl + 0.25 * wave + 0.10 * mid) * Keep(tint);
                float ringLight = socket * (0.55 + 0.5 * lvl + 0.6 * wave);
                float3 acc = tint * (pool * power) + pale * ringLight;
                float cover = pool * power + ringLight;
                return half4(XrToneMap(acc / max(cover, 1e-3)), saturate(cover) * i.c.w);
            }

            half4 Aura(v2f i)
            {
                float s = i.a.z * 0.5 + 0.5;
                float across = pow(saturate(1.0 - i.a.y * i.a.y), 2.2);
                float along = SStep(0.0, 0.1, s) * (1.0 - SStep(0.55, 1.0, s));
                float a = saturate(across * along * i.a.w);
                return half4(XrToneMap(i.b.rgb), a);
            }

            half4 Spark(v2f i)
            {
                float2 uv = i.a.yz;
                float r2 = dot(uv, uv);
                float mask = saturate((1.0 - r2) * 3.0);
                float core = exp(-r2 * 7.0);
                float shape = core;
                if (i.a.x < 2.5)
                {
                    float2 q = uv * uv;
                    shape += 0.9 * (exp(-q.x * 90.0 - q.y * 4.5) + exp(-q.y * 90.0 - q.x * 4.5));
                }

                float a = saturate(shape * i.a.w * mask);
                return half4(XrToneMap(i.b.rgb * 1.2), a);
            }

            half4 frag (v2f i) : SV_Target
            {
                if (i.a.x < 0.5) return FloorLight(i);
                if (i.a.x < 1.5) return Footing(i);
                if (i.a.x > 3.5) return Aura(i);
                return Spark(i);
            }
            ENDCG
        }
    }
}
