// Crystal Garden: the crystals. About a hundred and fifty irregular crystals (a hexagonal prism that tapers to a
// flat top, a pyramid tip with six sides at six heights that hovers above it, and glowing plates that close the
// shapes) in ONE mesh. The script uploads one level, peak, glint and set of colours per band; this vertex shader
// builds the heights, the taper, the hover and the slow turn of the whole garden, so nothing is rebuilt on the CPU.
//
// Shading, all in the garden's own frame so the lights stay put as the viewer moves about it:
//   - the facet normal comes from the screen-space derivatives of the position, so every facet is flat, whatever
//     the heights, the lean and the apex do to it;
//   - a dark jewel: the body of a facet is darkest in the middle and brightest toward its bevelled edges;
//   - a glow that rises from the foot of the crystal with the level and the mids, in the crystal's inner colour;
//   - whole facets flash as their reflection catches a softbox (the key light, which swings slowly) or its cool
//     twin, and a sharp specular glint sweeps over the tips; a fresnel rim in the crystal's rim colour;
//   - the foot is in shade, and so are the sides that face the heart of the garden; crystals far from the viewer
//     are dimmer, so the garden has depth.
// Opaque, so it reads over black and over passthrough.
//
// Mesh layout (CrystalGardenVisual builds it):
//   vertex = offset of the corner from the crystal axis, in the floor plane, at the crystal's base radius
//   uv0    = band (level) index, ring role (0 base, 1 body top, 2 tip base, 3 apex), facet kind (0 side, 1 tip,
//            2 plate over the body, 3 plate under the body, 4 plate under the tip), palette index
//   uv1    = crystal axis (x, z), lean (x, z): how far the axis shifts per metre of height
//   uv2    = facet number, random number of the crystal, how far the tip side hangs below the top, angle the side faces
//   uv3    = base radius, size (height scale), taper, length of the tip
//   uv4    = where the apex sits over the top of the body (x, z), as a fraction of the top radius
//   uv5    = distance to the three edges of the facet
Shader "XrMusicViz/CrystalGarden"
{
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Back
            ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"

            #define CRYSTALS 48

            float4 _State[CRYSTALS];    // x: level 0..1, y: peak hold, z: how hard the tip flashes
            float4 _Tints[CRYSTALS];    // linear colour of the body of each palette slot
            float4 _Inner[CRYSTALS];    // colour of the core glow
            float4 _Rims[CRYSTALS];     // colour of the rim and the edges
            float4 _Spin;               // x: cos and y: sin of the turn of the garden, z: clock in seconds
            float4 _Drive;              // x: mid glow, y: bass hit, z: treble, w: treble hit
            float4 _Wave;               // radii of the kicks travelling out from the middle
            float4 _WaveAmp;            // how bright each of them is
            float4 _Key;                // direction of the key light in the garden's frame

            struct appdata
            {
                float4 vertex : POSITION;
                float4 info : TEXCOORD0;
                float4 axis : TEXCOORD1;
                float4 facet : TEXCOORD2;
                float4 shape : TEXCOORD3;
                float4 apex : TEXCOORD4;
                float4 edge : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 a : TEXCOORD0;       // xyz: position in the garden's frame, w: the facet's random number
                float4 b : TEXCOORD1;       // xyz: vector to the eye, w: facet kind
                float4 c : TEXCOORD2;       // rgb: colour of the facet, a: occlusion
                float4 d : TEXCOORD3;       // rgb: core colour, a: depth cue
                float4 e : TEXCOORD4;       // rgb: rim colour, a: kick light at the heart of the garden
                float4 f : TEXCOORD5;       // x: height in the glow, y: kick light, z: glint, w: level
                float4 g : TEXCOORD6;       // xyz: distance to the edges, w: how much edge a crystal of this size shows
                UNITY_VERTEX_OUTPUT_STEREO
            };

            static const float3 FillDir = float3(0.7741, 0.1489, -0.6153);

            float2 Turned(float2 p)
            {
                return float2(_Spin.x * p.x + _Spin.y * p.y, -_Spin.y * p.x + _Spin.x * p.y);
            }

            // Light of the kicks passing through the garden: a soft ring at each radius.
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

            // Metres above the floor: the top of the body, the base of the hovering tip, the apex.
            void CrystalHeights(float lvl, float pk, float wave, float size, float tipMax, float rnd, out float yb, out float yt, out float ya)
            {
                float breath = 0.022 * size * sin(_Spin.z * 0.85 + rnd * 25.13);
                float hc = (0.12 + lvl) * size + breath + 0.10 * min(wave, 1.0) * min(size, 1.0);
                // Above 0.95 m the body saturates smoothly toward 1.2 m: the loudest kick keeps the garden in the frame.
                float over = max(hc - 0.95, 0.0);
                hc += 0.25 * (1.0 - exp(-over * 4.0)) - over;
                float ht = min(tipMax, 0.42 * hc);
                float lift = min(0.12, max(pk - lvl, 0.0) * 0.55);
                float gap = (0.014 + 0.006 * sin(_Spin.z * 1.3 + rnd * 40.0) + lift) * size;
                yb = max(hc - ht, 0.02);
                yt = yb + gap;
                ya = yt + ht;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int id = (int)(v.info.x + 0.5);
                int pal = (int)(v.info.w + 0.5);
                float role = v.info.y;
                float kind = v.info.z;
                float2 centre = v.axis.xy;
                float2 lean = v.axis.zw;
                float facet = v.facet.x;
                float rnd = v.facet.y;
                float delta = v.facet.z;
                float faceAngle = v.facet.w;
                float r0 = v.shape.x;
                float size = v.shape.y;
                float taper = v.shape.z;
                float tipMax = v.shape.w;

                float4 st = _State[id];
                float lvl = st.x;
                float pk = max(st.y, lvl);
                float cenLen = max(length(centre), 1e-3);
                float yb, yt, ya;
                CrystalHeights(lvl, pk, WaveAt(cenLen), size, tipMax, rnd, yb, yt, ya);
                float ht = ya - yt;

                // The corner: its ring (the top of the body is narrower by the taper, the base of the tip a little
                // wider than that), its height, and for the apex its place off the axis.
                float ring = role < 0.5 ? 1.0 : (role < 2.5 ? (1.0 - taper) * (role > 1.5 ? 1.05 : 1.0) : 0.0);
                float y = role < 0.5 ? 0.0 : (role < 1.5 ? yb : (role < 2.5 ? yt + delta * ht : ya));
                float2 foot = centre + v.vertex.xz * ring + (role > 2.5 ? v.apex.xy * (r0 * (1.0 - taper)) : float2(0.0, 0.0)) + lean * y;
                float2 turned = Turned(foot);
                float3 local = float3(turned.x, y, turned.y);

                o.pos = UnityObjectToClipPos(float4(local, 1));
                float3 eyeLocal = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                float3 viewPos = UnityObjectToViewPos(local);
                float3 centreView = UnityObjectToViewPos(float3(0.0, 0.4, 0.0));
                float depthCue = 0.42 + 0.58 * saturate(0.5 + (viewPos.z - centreView.z) / 2.6);

                // Occlusion: dark at the foot, and dark on the sides that face the heart of the garden.
                float2 outward = centre / cenLen;
                float2 faceDir = float2(cos(faceAngle), sin(faceAngle));
                float inward = saturate(-dot(faceDir, outward)) * saturate((cenLen - 0.05) / 0.25);
                float aoBase = 0.30 + 0.70 * pow(saturate(y / 0.30), 0.75);
                float aoSide = 1.0 - 0.40 * inward * (1.0 - saturate(y / 0.55));

                // Each facet leans a little toward the core colour of its crystal or toward its rim colour,
                // like light split in a gem.
                float fh = frac(sin(rnd * 91.7 + facet * 3.17 + kind * 2.3 + 1.3) * 43758.5453);
                float split = fh * 2.0 - 1.0;
                float3 tint = _Tints[pal].rgb;
                float3 faceTint = lerp(tint, split < 0.0 ? _Inner[pal].rgb : _Rims[pal].rgb, abs(split) * 0.8);
                // The tips lean toward the rim colour of their crystal: a gem is not one colour from foot to point.
                faceTint = lerp(faceTint, _Rims[pal].rgb, 0.4 * step(0.5, kind) * step(kind, 1.5));

                // The glow climbs the crystal as the level and the mids rise.
                float reach = 0.25 + 0.8 * lvl + 0.55 * _Drive.x;
                float heart = _Drive.y * saturate(1.0 - cenLen / 0.75);

                o.a = float4(local, fh);
                o.b = float4(eyeLocal - local, kind);
                o.c = float4(faceTint, aoBase * aoSide);
                o.d = float4(_Inner[pal].rgb, depthCue);
                o.e = float4(_Rims[pal].rgb, heart);
                o.f = float4(y / (reach * max(size, 0.25)), WaveAt(length(foot)), st.z, lvl);
                o.g = float4(v.edge.xyz, saturate((r0 - 0.028) * 16.0));
                return o;
            }

            float SStep(float lo, float hi, float x)
            {
                float t = saturate((x - lo) / (hi - lo));
                return t * t * (3.0 - 2.0 * t);
            }

            half4 frag (v2f i) : SV_Target
            {
                float kind = i.b.w;
                float3 toEye = normalize(i.b.xyz);
                // The facet's own normal, from how its position changes over the screen; turned to face the viewer.
                float3 n = cross(ddx(i.a.xyz), ddy(i.a.xyz));
                n *= rsqrt(max(dot(n, n), 1e-20));
                n = dot(n, toEye) < 0.0 ? -n : n;

                float3 tint = i.c.rgb;
                float occlusion = i.c.a;
                float3 core = i.d.rgb;
                float depthCue = i.d.a;
                float3 rimColour = i.e.rgb;
                float heart = i.e.a;
                float level = i.f.w;
                float wave = min(i.f.y, 1.5);       // the kick ring passing through the garden
                float glint = i.f.z;
                float mid = _Drive.x;
                float trebleHit = _Drive.w;
                float3 white = float3(1, 1, 1);
                // Pale colours (the ends of Ocean and Ember, all of Mono) are held back, so the facets keep their shading.
                float expo = 1.0 - 0.55 * saturate((dot(tint, float3(0.2126, 0.7152, 0.0722)) - 0.25) / 0.45);

                // Facet edges: a bevel about a pixel and a half wide along every border of the facet. The edge
                // distances are in facet widths: the bigger the facet, the longer the slope into the dark core.
                float nearest = min(i.g.x, min(i.g.y, i.g.z));
                float edgeK = kind < 0.5 ? 2.0 : (kind < 1.5 ? 3.0 : 1.0);
                float slope = nearest * edgeK;
                float edge = (1.0 - saturate(nearest / max(fwidth(nearest) * 1.3, 1e-5))) * i.g.w;

                float3 keyDir = _Key.xyz;
                float dk = saturate(dot(n, keyDir) * 0.85 + 0.15);
                float df = saturate(dot(n, FillDir));
                float ndv = saturate(dot(n, toEye));
                float fres = pow(1.0 - ndv, 3.0);
                float tip = step(0.5, kind) * step(kind, 1.5);

                if (kind > 1.5)
                {
                    // Plates close the crystals and glow: the light leaking out between the body and the tip.
                    // The underside of a foot is only ever seen from below the floor (the gallery looks up at the garden): a little
                    // dimmer than the rest, still lit and outlined, so the feet read as glowing pads.
                    float under = step(2.5, kind) * step(kind, 3.5);
                    float cored = saturate(slope * 1.8);
                    float power = 0.30 + 0.5 * level + 0.5 * wave + 0.5 * mid;
                    float3 glow = lerp(core, white, 0.15 + 0.2 * cored) * (power * (0.8 + 0.3 * cored));
                    glow *= 1.0 - under * 0.2;
                    glow += lerp(rimColour, white, 0.4) * (edge * 0.55);
                    return half4(XrToneMap(glow), 1);
                }

                // A dark jewel lit from inside, with whole facets that catch the softbox: each facet has its own brightness.
                float fh = i.a.w;
                float facetBright = 0.55 + 0.75 * frac(fh * 7.31);
                float bevel = smoothstep(0.0, 0.8, slope);
                float bodyShade = lerp(1.0, 0.45, bevel);
                // A warm key, a cool fill and a faint cool light from behind (the key mirrored), so a viewer who walks
                // round to the far side of the garden still sees the facets modelled.
                float db = saturate(dot(n, float3(-keyDir.x, keyDir.y, -keyDir.z)));
                float3 lightColour = float3(1.0, 0.86, 0.70) * (dk * 0.90) + float3(0.42, 0.60, 1.0) * (df * 0.35 + db * 0.30);
                float3 albedo = lerp(tint, white, tip * (0.06 + 0.25 * glint));
                float3 body = albedo * (0.03 + lightColour) * (facetBright * bodyShade * occlusion * depthCue * expo * (1.0 + tip * 0.35));

                // The glow of the crystal's core, brightest at its foot. The mids make it brighter and taller.
                float g = pow(saturate(1.0 - i.f.x), 2.4);
                float glowAmount = g * (0.30 + 0.40 * mid + 0.2 * level + 0.2 * wave) + 0.015;
                float3 inner = lerp(core, white, 0.15 * g) * (glowAmount * expo * (0.5 + 0.5 * (1.0 - bevel)) * depthCue);

                // Reflections: the garden's softboxes mirrored in the facets that face them, a sharp glint that sweeps
                // over the facets as the key light swings and the garden turns, and a pale sky at the grazing angles.
                // In full precision: a half float has too few steps near one for a power of 160.
                float3 refl = reflect(-toEye, n);
                float box1 = SStep(0.80, 0.92, dot(refl, keyDir));
                float box2 = SStep(0.84, 0.94, dot(refl, FillDir));
                float3 halfway = normalize(keyDir + toEye);
                float sk = saturate(dot(n, halfway));
                float spec = pow(sk, 160.0);
                float sky = SStep(-0.15, 0.95, refl.y);
                float3 sheen = lerp(tint, white, 0.20) * (box1 * 1.1 * (0.6 + 0.4 * facetBright) * expo)
                    + lerp(rimColour, white, 0.45) * (box2 * 0.45 * expo)
                    + white * (spec * 1.2 * (1.0 + tip * 2.5 * glint))
                    + lerp(rimColour, tint, 0.3) * (sky * fres * 0.20 * expo);

                float3 rimLight = lerp(rimColour, white, 0.05) * (fres * (0.30 + 0.25 * dk + 0.4 * trebleHit * (0.4 + 0.6 * fh)) * expo);
                float3 edgeLight = lerp(lerp(tint, rimColour, 0.5), white, 0.08) * (edge * (0.22 + 0.55 * dk * dk + 0.2 * wave));
                float3 c = body + inner + sheen + rimLight + edgeLight + tint * (wave * 0.12 * expo);
                // A little more colour than the lights alone give: the sum of warm and cool lights washes a facet toward grey.
                float lumC = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = max(lumC + (c - lumC) * 1.6, 0.0);
                // A bright facet is already at full brightness, so the kick ring turns the facets it passes
                // toward white: that shows on every colour, where more light would not. Capped, so the facets
                // keep their colour and their shading on the loudest frames.
                float3 mapped = lerp(XrToneMap(c), white, saturate(min(wave * 0.12 + heart * 0.06, 0.35)));
                return half4(mapped, 1);
            }
            ENDCG
        }
    }
}
