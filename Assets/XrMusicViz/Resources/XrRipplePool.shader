// The Ripple Pool's water drawn as light: a lit, glowing surface with a polar grid on it, a contour ring on
// every dropped wave, the glint of each wave face that catches the light, a ring of light for every kick and a
// bright rim. The mesh is a flat disc (uv = angle, radius) that XrRipplePoolWaves.cginc shapes into a bowl and
// ripples. Additive, so there is no solid surface and the far side shows through.
Shader "XrMusicViz/RipplePool"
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
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"
            #include "XrRipplePoolWaves.cginc"

            #define RING_STEP 0.09375      // a sixteenth of the radius
            #define SPOKES 48.0
            #define POOL_LIGHT float3(-0.689, 0.556, -0.556)   // where the pool's light comes from, in the pool's own space
            #define POOL_GLOSS float3(-0.385, 0.869, -0.311)   // halfway between it and straight up: where a face glints
            #define SLOPE_GAIN 1.4         // the lit surface leans over further than the water does, so gentle slopes still shade

            float4 _PoolRim;
            float _PoolTurn;
            float _PoolGain;
            float _PoolSpokeLight;
            float _PoolCentreGlow;
            float _PoolFlood;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 plane : TEXCOORD0;   // still x, still z, radius, angle
                float4 wave : TEXCOORD1;    // height of the waves, crest, spectrum level, wave energy
                float4 ring : TEXCOORD2;    // grid colour
                float4 hue : TEXCOORD3;     // wave colour, centre glow
                float4 face : TEXCOORD4;    // slope along x and z, then how squarely the surface faces the viewer
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float2 p = v.vertex.xz;
                float r = v.uv.y;
                XrPoolPoint s = XrPoolSurface(p, r);
                float3 shown = float3(p.x + s.shift.x, s.height + s.base, p.y + s.shift.y);
                o.pos = UnityObjectToClipPos(shown);

                // How squarely the water faces the viewer here. Where a wave leans right over it is seen edge on, many
                // layers of it land on one pixel, and the light of all of them would pile up into a hard bright line.
                float3 lean = normalize(float3(-s.slope.x, 1, -s.slope.y));
                float3 leanView = mul((float3x3)UNITY_MATRIX_V, mul((float3x3)unity_ObjectToWorld, lean));
                float facing = abs(dot(leanView, normalize(UnityObjectToViewPos(shown))));

                float3 ring = XrPoolRamp(r);
                float3 waveHue = s.energy > 0.001 ? s.hue / s.energy : ring;

                o.plane = float4(p.x, p.y, r, v.uv.x);
                o.wave = float4(s.height, min(s.crest, 1.6), s.level, saturate(s.energy));
                o.ring = float4(ring, 0);
                o.hue = float4(waveHue, _PoolCentreGlow * exp(-r * r * 10));
                o.face = float4(s.slope, facing, 0);
                return o;
            }

            // Coverage of a line: never much under 1.4 pixels wide, and dimmed when it is really thinner.
            float Stroke(float dist, float pixel, float reach)
            {
                float w = max(reach, pixel * 0.7);
                return saturate((w - dist) / pixel + 0.5) * sqrt(reach / w);
            }

            float4 frag (v2f i) : SV_Target
            {
                float2 p = i.plane.xy;
                float r = i.plane.z;
                float height = i.wave.x;
                float crest = i.wave.y;
                float level = i.wave.z;
                float energy = i.wave.w;
                float3 ring = i.ring.rgb;
                float3 waveHue = i.hue.rgb;
                float centre = i.hue.w;

                // Metres of still water under one pixel, across the rings and around them.
                float2 stepX = ddx(p);
                float2 stepY = ddy(p);
                float acrossRings = max(fwidth(r), 0.00001);
                float turned = abs(p.x * stepX.y - p.y * stepX.x) + abs(p.x * stepY.y - p.y * stepY.x);
                float aroundRings = max(turned / max(r, 0.01), 0.00001);

                float inside = saturate((XR_POOL_RADIUS - r) / acrossRings + 0.5);

                // The grid fades where its lines would crowd into a few pixels (the folds of a tall wave).
                float ringDist = abs(frac(r / RING_STEP + 0.5) - 0.5) * RING_STEP;
                float ringOn = inside * saturate(r * 25 - 1) * saturate(2 - 5 * acrossRings / RING_STEP);

                float spokeGap = (XR_POOL_TAU / SPOKES) * r;
                float spokeAt = (i.plane.w - _PoolTurn) * (SPOKES / XR_POOL_TAU);
                float spokeDist = abs(frac(spokeAt + 0.5) - 0.5) * spokeGap;
                float spokeOn = inside * saturate((r - 0.16) * 3) * saturate(2 - 5 * aroundRings / max(spokeGap, 0.001));

                // Each dropped wave draws its own front, and two fainter rings behind it, as true circles
                // about the point it fell on, so crossing waves stay legible. The front itself runs white-hot,
                // so a new wave never gets lost among the standing rings.
                float frontA = 0;
                float3 frontLight = float3(0, 0, 0);
                for (int n = 0; n < XR_POOL_RIPPLES; n++)
                {
                    float4 motion = _PoolRippleB[n];   // wave number, speed, light, splash
                    if (motion.z <= 0.001) continue;
                    float4 spot = _PoolRippleA[n];     // centre x, centre z, age, height
                    float2 away = p - spot.xy;
                    float d = length(away);
                    float ahead = d - motion.y * spot.z;
                    float wavelength = XR_POOL_TAU / motion.x;
                    float order = floor(0.5 - ahead / wavelength);   // 0 on the front, 1 and 2 behind it
                    if (order < 0 || order > 2) continue;
                    float dist = abs(ahead + order * wavelength);
                    if (dist > 0.14) continue;   // neither the line nor its glow reaches this far
                    float2 dir = away / max(d, 0.0001);
                    float pixel = max(abs(dot(dir, stepX)) + abs(dot(dir, stepY)), 0.00001);
                    float strength = motion.z * (order < 0.5 ? 1.0 : order < 1.5 ? 0.45 : 0.2);
                    float cover = (Stroke(dist, pixel, 0.0046) + exp(-dist * dist * 650) * 0.26) * strength;
                    cover *= saturate(2 - 5 * pixel / wavelength) * inside;
                    float3 tint = lerp(_PoolRippleC[n].rgb, float3(1, 1, 1), order < 0.5 ? 0.5 : 0.0);
                    frontA += cover;
                    frontLight += tint * cover;
                }

                float rimDist = abs(r - XR_POOL_RADIUS);
                float q = r / XR_POOL_RADIUS;
                float meniscus = smoothstep(0.62, 1.0, q);
                // Soft light standing on the spectrum's ridges, and where waves pile up on each other.
                float ridge = saturate(cos(r * XR_POOL_STANDING_NUMBER));
                float swell = level * ridge * ridge * ridge;
                float piled = saturate((height - 0.07) * 10);

                // The kicks: a ring of light running out from the middle to the rim, and the pool flooding with light.
                float3 shockA = XrPoolShock(_PoolKick.x, _PoolKick.y);
                float3 shockB = XrPoolShock(_PoolKick.z, _PoolKick.w);
                float uA = (r - shockA.x) / shockA.y;
                float uB = (r - shockB.x) / shockB.y;
                float ringShock = exp(-uA * uA) * shockA.z + exp(-uB * uB) * shockB.z;
                float coreShock = exp(-uA * uA * 6) * shockA.z + exp(-uB * uB * 6) * shockB.z;
                float rimA0 = (XR_POOL_RADIUS - shockA.x) / shockA.y;
                float rimB0 = (XR_POOL_RADIUS - shockB.x) / shockB.y;
                float rimShock = exp(-rimA0 * rimA0) * shockA.z + exp(-rimB0 * rimB0) * shockB.z;

                // The surface lit: faces turned toward the light are brighter, faces turned away darker, and a face
                // that tips just so glints. Flat water is neither.
                float3 normal = normalize(float3(-i.face.x * SLOPE_GAIN, 1, -i.face.y * SLOPE_GAIN));
                float lit = dot(normal, POOL_LIGHT) - POOL_LIGHT.y;
                float gloss = pow(saturate(dot(normal, POOL_GLOSS)), 64);
                float shadeMul = clamp(1 + 1.4 * lit, 0.35, 2.2);

                // A loud band is a bolder, much brighter ring: in linear light a small step in alpha hardly shows.
                float ringA = Stroke(ringDist, acrossRings, 0.002 + 0.0026 * level) * ringOn
                            * (0.15 + 0.9 * level + 0.6 * crest + 0.3 * piled) * _PoolGain;
                float haloA = exp(-ringDist * ringDist * 3000) * ringOn * (0.006 + 0.04 * level + 0.04 * crest);
                float spokeA = Stroke(spokeDist, aroundRings, 0.0014) * spokeOn * (_PoolSpokeLight + 0.4 * crest);
                ringA *= 1 + 2.5 * saturate(lit * 2.5);   // the grid brightens on the faces that catch the light
                spokeA *= 1 + 4 * saturate(lit * 2.5);

                // The body of the water: a glow that is deepest in the middle, the spectrum's rings standing on it as
                // soft bands, light on every crest, all of it shaded by the slope of the water.
                float bodyA = inside * shadeMul * (0.032 + 0.085 * exp(-r * r * 2.0) + 0.28 * swell + 0.22 * crest
                                                   + 0.07 * energy + 0.03 * piled + 0.04 * meniscus + 0.3 * centre);
                float floodA = inside * _PoolFlood * (0.06 + 0.16 * exp(-r * r * 1.5));
                float shockLight = inside * (ringShock * 0.5 + coreShock * 0.75);
                float glossA = inside * gloss * (0.3 + 0.45 * energy + 0.4 * level + 0.3 * _PoolFlood);
                float rimA = Stroke(rimDist, acrossRings, 0.0055) * (0.6 + 0.5 * crest + 0.45 * _PoolCentreGlow + 0.8 * rimShock + 0.4 * _PoolFlood)
                           + exp(-rimDist * rimDist * 1100) * saturate((XR_POOL_RADIUS + 0.05 - r) / 0.035)
                             * (0.1 + 0.12 * _PoolCentreGlow + 0.35 * rimShock + 0.15 * _PoolFlood);

                float3 lineColor = lerp(ring, waveHue, saturate(crest * 1.6 + energy * 0.3)) * (1 + 0.9 * crest);
                float3 floodColor = lerp(ring, float3(1, 1, 1), 0.25);
                float3 shockColor = lerp(ring * 1.2, float3(1, 1, 1), 0.55);
                float3 glossColor = lerp(lineColor, float3(1, 1, 1), 0.65);
                float3 light = lineColor * (ringA + haloA + spokeA + bodyA)
                             + frontLight * 1.6
                             + floodColor * floodA
                             + shockColor * shockLight
                             + glossColor * glossA
                             + _PoolRim.rgb * rimA;
                float a = ringA + haloA + spokeA + bodyA + frontA + floodA + shockLight + glossA + rimA;

                // Seen edge on, a layer counts for less, so folds in the water stay as soft as the rest of it.
                float seen = lerp(0.2, 1.0, saturate(i.face.z * 1.8));
                light *= seen;
                a *= seen;
                return float4(XrToneMap(light / max(a, 0.0001)), saturate(a));
            }
            ENDCG
        }
    }
}
