// Radial Bars: the spectrum sun. One mesh and one draw call hold every piece of it, drawn back to front:
//   kind 0  beam  a soft bloom that follows a ray out from the rim (adds light, hides nothing)
//   kind 1  body  the ray: a round spike that tapers to the tip, lit like a tube with a hot spine
//   kind 2  bead  a small round light: the peak marks and the sparks
//   kind 3  disc  the sun itself, hot in the middle, darker toward the limb, with slow filaments and a corona
// Per vertex: uv0 = corner (across -1..1, along 0..1), uv1 = (kind, direction x, direction y, width per metre of
// radius), uv2 = (size, push, brightness, heat), colour = the piece's palette colour (already linear).
// Rays and beams grow from their root along the direction by `size` metres, shifted by `push`, and are as wide as
// the wedge of the sun they sit in, so neighbours touch at the root and part toward the tips. A bead is a quad of
// half size `size` moved `push` along its direction. The disc is a quad of half size `size` and radius `heat`;
// its `push` is the progress (0..1, negative for none) of a ring of light that a kick sends from the heart to the rim.
// Premultiplied light, no depth reads: what is clear shows the passthrough or the background.
Shader "XrMusicViz/RadialSun"
{
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend One OneMinusSrcAlpha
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

            float4 _Heart;      // colour in the middle of the disc
            float4 _Limb;       // colour at the edge of the disc and of its corona
            float4 _Sun;        // x: slow loudness trend (the corona swells with it)

            // How far a beam reaches behind its root and beyond its tip, in metres.
            static const float BeamBehind = 0.03;
            static const float BeamBeyond = 0.11;
            // How wide a spike is, as a share of its wedge, at the root and at the tip.
            static const float RootWidth = 1.04;
            static const float TipWidth = 0.5;

            struct appdata
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float2 corner : TEXCOORD0;
                float4 shape : TEXCOORD1;
                float4 drive : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR0;
                float4 a : TEXCOORD0;       // x: across, y: along in metres (up for round pieces), z: reach or half size, w: kind
                float3 b : TEXCOORD1;       // x: brightness, y: heat or radius, z: push (the disc's kick ring)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.shape.x;
                float2 dir = v.shape.yz;
                float2 side = float2(-dir.y, dir.x);
                float size = v.drive.x;
                float push = v.drive.y;
                float3 p = v.vertex.xyz;
                float across = v.corner.x;
                float along = 0;

                if (kind < 1.5)
                {
                    float isBeam = kind < 0.5 ? 1 : 0;
                    along = lerp(-BeamBehind * isBeam, size + BeamBeyond * isBeam, v.corner.y);
                    float radius = max(length(v.vertex.xy) + push + along, 0.02);
                    float span = v.shape.w * radius;
                    float live = size > 1e-5 ? 1 : 0;
                    p.xy += (dir * (push + along) + side * (across * span)) * live;
                }
                else
                {
                    along = v.corner.y * 2 - 1;
                    float2 offset = float2(across, along) * size;
                    // The disc is not pushed along a direction: its push is the kick ring's progress.
                    float moved = kind < 2.5 ? push : 0;
                    p.xy += dir * moved + offset;
                }

                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.color = v.color.rgb;
                o.a = float4(across, along, size, kind);
                o.b = float3(v.drive.z, v.drive.w, push);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                // Derivatives are taken before any branch.
                float aa = max(fwidth(i.a.x), 1e-4);
                float across = i.a.x;
                float along = i.a.y;
                float size = i.a.z;
                float kind = i.a.w;
                float strength = i.b.x;
                float3 color = i.color;

                if (kind < 0.5)
                {
                    // Beam: bloom across the wedge, strongest in the middle, fading in and out along the ray.
                    float x2 = across * across;
                    float bloom = exp(-x2 * 4.0) * (1.0 - x2);
                    float start = smoothstep(-BeamBehind, 0.0, along);
                    float stop = 1.0 - smoothstep(size, size + BeamBeyond, along);
                    float fall = 0.7 + 0.3 * saturate(along / max(size, 0.05));
                    return half4(color * (strength * bloom * start * stop * fall), 0);
                }

                if (kind < 1.5)
                {
                    // Body: a spike carved out of its wedge, round in section, brighter toward the tip.
                    float s = saturate(along / max(size, 1e-3));
                    float profile = lerp(TipWidth, RootWidth, pow(1.0 - s, 0.9));
                    float ac = abs(across);
                    float cn = saturate(ac / profile);
                    float tube = sqrt(saturate(1.0 - cn * cn));
                    float spine = tube * tube * tube * tube;
                    float ramp = lerp(0.85, 1.0, s * s);
                    float3 c = color * (ramp * (0.62 + 0.55 * tube) * strength);
                    c += spine * (0.10 + 0.38 * i.b.y) * (0.3 + 0.7 * s);
                    float cover = saturate((profile - ac) / aa + 0.5);
                    cover *= 1.0 - smoothstep(size - 0.012, size, along);
                    return half4(XrToneMap(c) * cover, cover);
                }

                float2 q = float2(across, along);

                if (kind < 2.5)
                {
                    // Bead: a bright dot with a halo.
                    float rb = length(q);
                    float dot0 = 1.0 - smoothstep(0.3, 0.55, rb);
                    float halo = exp(-rb * rb * 5.0) * 0.55 * saturate((1.0 - rb) * 4.0);
                    float3 c = (lerp(color, float3(1, 1, 1), 0.35) * dot0 + color * (halo * 0.9)) * strength;
                    return half4(XrToneMap(c), dot0 * 0.9 * min(strength, 1.0));
                }

                // Disc: hot in the middle, the palette toward the limb, slow filaments turning on top, a ring of light
                // per kick, a corona outside.
                float2 pos = q * size;
                float r = length(pos);
                if (r > size * 0.985) return half4(0, 0, 0, 0);
                float radius = max(i.b.y, 0.01);
                float rn = r / radius;
                float t = _Time.y;
                float angle = atan2(pos.y, pos.x + 1e-5);
                // Whole numbers of turns round the disc, so the pattern has no seam.
                float filaments = 0.6 * sin(angle * 7.0 + rn * 6.0 - t * 0.32) + 0.4 * sin(angle * 13.0 - rn * 8.0 + t * 0.47);
                float ripples = sin(rn * 24.0 - t * 1.4);
                float body = smoothstep(0.12, 0.55, rn) * (1.0 - smoothstep(0.82, 1.0, rn));
                float grain = 1.0 + (0.17 * filaments + 0.045 * ripples) * body;
                float inside = 1.0 - smoothstep(0.9, 1.0, rn);
                float g1 = saturate(rn * 1.6);
                float edge = saturate(rn);
                float3 mid = color * (1.0 - edge * edge * edge) + _Limb.rgb * (edge * edge * edge);
                float3 disc = (_Heart.rgb * (1.0 - g1) + mid * g1) * (grain * strength);

                // A kick sends a ring from the heart out to the limb, where the shock ring over the rays takes it on.
                float ring = 0.0;
                if (i.b.z >= 0.0)
                {
                    float p = i.b.z;
                    float d = (r - radius * (0.1 + 0.95 * p)) / (0.03 + 0.06 * p);
                    ring = exp(-d * d) * (1.0 - p) * (1.0 - p);
                }

                disc += lerp(_Heart.rgb, float3(1, 1, 1), 0.55) * (ring * 0.9);
                float window = 1.0 - smoothstep(size * 0.62, size * 0.98, r);
                float corona = (0.78 + 0.32 * _Sun.x) * exp(-max(r - radius, 0.0) / 0.15) * window;
                float3 rgb = XrToneMap(disc) * inside + _Limb.rgb * (corona * (1.0 - inside));
                return half4(rgb, inside);
            }
            ENDCG
        }
    }
}
