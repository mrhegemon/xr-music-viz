// Lotus Canopy: 36 cupped petals shaped on the GPU from flat grids, and the seed pod at the heart.
// Petals: vertex = (across -1..1, along 0..1, 0), uv0 = (petal, whorl, length, width),
// uv1 = (base radius, base height, 0, kind 0). Pod: vertex/normal as modelled, uv1.w = 1 side, 2 top, 3 seed.
// Opaque and two-sided: waxy petals warm at the base, veined, with a lit rim, and lit from the heart inside.
Shader "XrMusicViz/LotusCanopy"
{
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            #define LOTUS_PETALS 36
            #define LOTUS_RIPPLES 3

            float4 _Petal[LOTUS_PETALS];     // azimuth, angle at the base, curl, length scale
            float4 _PetalTint[LOTUS_PETALS]; // rgb: linear colour, a: brightness
            float4 _Ripple[LOTUS_RIPPLES];   // x: how far the kick's light has travelled, y: its strength
            float4 _Cup;                     // how deeply the petals of each whorl cup
            float4 _Root;                    // rgb: colour at the base of a petal
            float4 _Heart;                   // rgb: the heart's light, a: its strength

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 a : TEXCOORD0;
                float4 b : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;    // across, along, kind, seen from behind
                float4 tint : TEXCOORD1;  // rgb, brightness
                float4 shade : TEXCOORD2; // key light, grazing sheen, ripple, nearness to the heart
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.b.w;
                float3 p = v.vertex.xyz;
                float3 n = v.normal;
                float2 uv = float2(0, 0);
                float4 tint = float4(_Heart.rgb, 1);
                if (kind < 0.5)
                {
                    float across = v.vertex.x;
                    float along = v.vertex.y;
                    int which = (int)(v.a.x + 0.5);
                    float4 pose = _Petal[which];
                    tint = _PetalTint[which];
                    float cup = v.a.y < 0.5 ? _Cup.x : (v.a.y < 1.5 ? _Cup.y : _Cup.z);

                    // Narrow at the base, broad past the middle, drawn to a point.
                    float tip = saturate((along - 0.55) / 0.45);
                    float shape = along < 0.55 ? 0.2 + 0.8 * sin(along / 0.55 * 1.5708) : 1.0 - pow(tip, 1.7);
                    float halfWidth = 0.5 * v.a.w * shape;

                    // The spine is an arc: it leaves the base at one angle and curls upward along its length.
                    float curl = max(pose.z, 0.02);
                    float sin0, cos0, sin1, cos1;
                    sincos(pose.y, sin0, cos0);
                    sincos(pose.y + curl * along, sin1, cos1);
                    float len = v.a.z * pose.w;
                    float reach = len / curl * (sin1 - sin0);
                    float rise = len / curl * (cos0 - cos1);

                    float aroundSin, aroundCos;
                    sincos(pose.x, aroundSin, aroundCos);
                    float3 outward = float3(aroundSin, 0, aroundCos);
                    float3 sideways = float3(aroundCos, 0, -aroundSin);
                    float3 inner = -sin1 * outward + float3(0, cos1, 0);

                    float lift = cup * across * across * halfWidth;
                    p = outward * (v.b.x + reach) + float3(0, v.b.y + rise, 0) + sideways * (across * halfWidth) + inner * lift;
                    n = normalize(inner - sideways * (2.0 * cup * across));
                    uv = float2(across, along);
                }

                float3 toEye = ObjSpaceViewDir(float4(p, 1));
                float facing = dot(n, toEye);
                float3 shown = facing < 0 ? -n : n;
                float3 viewNormal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(shown));
                float key = saturate(dot(viewNormal, float3(-0.42, 0.56, 0.71)));
                float grazing = 1.0 - saturate(abs(facing) / max(length(toEye), 0.0001));

                float reachOut = length(p) / 0.9;
                float ripple = 0;
                for (int i = 0; i < LOTUS_RIPPLES; i++)
                {
                    float d = (reachOut - _Ripple[i].x) / 0.1;
                    ripple += _Ripple[i].y * exp(-d * d);
                }

                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.uv = float4(uv, kind, facing < 0 ? 1 : 0);
                o.tint = tint;
                o.shade = float4(key, grazing * grazing, ripple, exp(-reachOut * reachOut * 14.0));
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 tint = i.tint.rgb;
                float glow = i.tint.a;
                float3 light;
                if (i.uv.z < 0.5)
                {
                    float across = i.uv.x;
                    float along = i.uv.y;
                    float back = saturate(i.uv.w);
                    float3 body = lerp(_Root.rgb, tint, smoothstep(0.04, 0.66, along));
                    float vein = 1.0 - smoothstep(0.03, 0.17, abs(frac(across * 4.0 + 0.5) - 0.5));
                    vein *= smoothstep(0.03, 0.2, along) * (1.0 - smoothstep(0.62, 0.97, along));
                    float edge = max(smoothstep(0.64, 1.0, abs(across)), smoothstep(0.82, 1.0, along));

                    light = body * (0.17 + 0.46 * i.shade.x) * (1.0 - 0.42 * back) * (0.42 + 0.66 * glow);
                    light += tint * (vein * 0.09 * glow);
                    light += (tint * 0.62 + 0.38) * (edge * edge * edge * (0.22 + 0.55 * glow));
                    light += tint * (i.shade.y * 0.26);
                    light += _Heart.rgb * (i.shade.w * (1.0 - back) * _Heart.a * 0.8);
                    light += (tint * 0.55 + 0.45) * (i.shade.z * 0.85);
                }
                else
                {
                    float strength = _Heart.a;
                    if (i.uv.z < 1.5) light = _Heart.rgb * (0.12 + 0.34 * i.shade.x + 0.2 * strength);
                    else if (i.uv.z < 2.5) light = _Heart.rgb * (0.28 + 0.3 * strength);
                    else light = (_Heart.rgb * 0.6 + 0.4) * (0.55 + 0.75 * strength);
                    light += (_Heart.rgb * 0.5 + 0.5) * (i.shade.z * 0.6);
                }

                return half4(XrToneMap(light), 1);
            }
            ENDCG
        }
    }
}
