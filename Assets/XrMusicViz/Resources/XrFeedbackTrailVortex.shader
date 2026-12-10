// Feedback Trail Vortex's trails: additive beams that turn to face the viewer, a thin bright thread inside a soft
// glow. The vertex layout is StemBandStrands': normal = strand direction, uv.y = which edge, uv1.x = half width,
// colour linear with alpha as opacity.
Shader "XrMusicViz/FeedbackTrailVortex"
{
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 extrude : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float across : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                float across = 0.0;
                if (v.extrude.x > 0.0)
                {
                    float3 tangent = mul((float3x3)unity_ObjectToWorld, v.normal);
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                    float3 side = cross(tangent, _WorldSpaceCameraPos - world);
                    float sideLength = length(side);
                    side = sideLength > 1e-7 ? side / sideLength : UNITY_MATRIX_V[0].xyz;
                    across = v.uv.y * 2.0 - 1.0;
                    world += side * (across * v.extrude.x * scale);
                }

                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.color = v.color;
                o.across = across;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float x2 = i.across * i.across;
                float core = exp(-x2 * 20.0);
                float glow = exp(-x2 * 3.2) * saturate(1.0 - x2);
                half3 tint = i.color.rgb * (1.0 + core * 0.4);
                return half4(XrToneMap(tint), saturate(i.color.a * (core * 0.85 + glow * 0.34)));
            }
            ENDCG
        }
    }
}
