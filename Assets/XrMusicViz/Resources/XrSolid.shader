// Opaque body for bars, beads and crystals: per-object colour (instanced, so many objects batch),
// shaped by a light that follows the viewer and a soft glowing edge. Needs no scene lights.
Shader "XrMusicViz/Solid"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Rim ("Edge glow", Range(0, 2)) = 0.7
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(half4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)
            half _Rim;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = dot(v.normal, v.normal) > 0.01 ? UnityObjectToWorldNormal(v.normal) : float3(0, 0, 0);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 c = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
                if (dot(i.normal, i.normal) > 0.01)
                {
                    float3 n = normalize(i.normal);
                    float3 v = normalize(i.view);
                    half ndv = saturate(abs(dot(n, v)));
                    float3 viewNormal = mul((float3x3)UNITY_MATRIX_V, n);
                    half key = saturate(dot(viewNormal, float3(-0.42, 0.56, 0.71)));
                    half rim = (1 - ndv) * (1 - ndv) * (1 - ndv);
                    c = c * (0.42 + 0.68 * key) + c * rim * _Rim + pow(key, 24) * 0.18;
                }

                return half4(XrToneMap(c), 1);
            }
            ENDCG
        }
    }
}
