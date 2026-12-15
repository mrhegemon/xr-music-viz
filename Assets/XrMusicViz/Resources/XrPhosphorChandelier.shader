Shader "XrMusicViz/PhosphorChandelier"
{
    SubShader
    {
        Tags { "Queue"="Transparent+7" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend One OneMinusSrcAlpha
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

            // Packed traces of 24 samples, newest first. Each echo has the audio and motion from its own age.
            float4 _Wave[36];
            float4 _Motion[6];
            float4 _Palette[4];

            struct appdata
            {
                float4 uv : TEXCOORD0; // turn, side, ring, echo age
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float WaveSample(int index, int age)
            {
                return _Wave[age * 6 + index / 4][index % 4];
            }

            float SampleWave(float u, int age)
            {
                // Fold the trace to a circle without a seam at its join.
                float r = (1.0 - abs(frac(u) * 2.0 - 1.0)) * 23.0;
                int i = (int)r;
                return lerp(WaveSample(i, age), WaveSample(min(i + 1, 23), age), frac(r));
            }

            half3 Colour(float u)
            {
                float t = (1.0 - abs(frac(u) * 2.0 - 1.0)) * 3.0;
                int i = (int)t;
                return lerp(_Palette[i].rgb, _Palette[min(i + 1, 3)].rgb, frac(t));
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                const float turn = 6.2831853;
                float u = v.uv.x;
                float ring = v.uv.z;
                float echo = v.uv.w;
                int age = (int)echo;
                float4 motion = _Motion[age];
                float angle = u * turn + motion.x * 0.31 + ring * 2.0944;
                float2 spoke = float2(sin(angle), cos(angle));

                // Three differently tilted ellipses braid past the glass with a wave travelling down each tier.
                float sweep = u * turn * 3.0 - motion.x * 1.7 + ring * 2.0944;
                float wave = SampleWave(u + ring / 3.0, age);
                float radius = 0.82 + 0.105 * ring + 0.17 * motion.y
                    + (0.11 + 0.10 * motion.y) * sin(sweep) + 0.105 * wave + 0.016 * echo;
                float height = 0.43 - ring * 0.19 + 0.20 * cos(angle * 2.0 + ring)
                    + (0.060 + 0.075 * motion.w) * cos(sweep)
                    + 0.095 * wave - 0.023 * echo;
                float3 centre = float3(spoke.x * radius, height, spoke.y * radius);

                // Each eye sees the same 3D centreline. Only the cross-section of the light faces the viewer.
                float3 eye = ObjSpaceViewDir(float4(centre, 1.0));
                float3 tangent = float3(spoke.y, 0.64 * sin(sweep), -spoke.x);
                float3 side = cross(tangent, eye);
                side *= rsqrt(max(dot(side, side), 0.00001));
                float width = (0.030 + 0.018 * motion.y) * (1.0 + 0.055 * echo);
                centre += side * (v.uv.y * 2.0 - 1.0) * width;

                o.pos = UnityObjectToClipPos(centre);
                float glints = pow(saturate(0.5 + 0.5 * sin(angle * 13.0 - motion.x * 6.0)), 8.0);
                float flow = 0.64 + 0.36 * sin(sweep - motion.x * 1.2);
                float opacity = (0.43 + 0.30 * motion.w) * flow * exp(-0.70 * echo);
                half3 colour = Colour(u + ring * 0.29 - motion.x * 0.086 + echo * 0.025);
                o.tint = half4(colour * (1.4 + motion.z * glints), opacity);
                o.uv = float2(v.uv.y, saturate(0.30 + 0.20 * motion.y + motion.z * glints));
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half edge = abs(i.uv.x * 2.0 - 1.0);
                half core = exp(-edge * edge * 24.0);
                half halo = (1.0 - edge * edge) * (1.0 - edge);
                half alpha = i.tint.a * (0.60 * halo + 0.40 * core);
                half3 colour = lerp(i.tint.rgb, half3(1.0, 0.91, 1.0), i.uv.y * core);
                return half4(XrToneMap(colour * (0.65 + 1.30 * core)) * alpha, alpha * 0.72);
            }
            ENDCG
        }
    }
}
