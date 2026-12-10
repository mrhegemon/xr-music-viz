// Light, not a surface: additive, brightest where seen face on, fading to nothing at the edge.
// Nested spheres read as a bloom. Meshes without normals draw flat and faint.
Shader "XrMusicViz/Halo"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 0.5)
        _Power ("Edge softness", Range(0.5, 8)) = 2.5
        _Strength ("Strength", Range(0, 2)) = 0.55
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One, One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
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
            half _Power;
            half _Strength;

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
                half4 color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                half a = color.a * 0.5;
                if (dot(i.normal, i.normal) > 0.01)
                {
                    half ndv = saturate(dot(normalize(i.normal), normalize(i.view)));
                    a = color.a * pow(ndv, _Power) * _Strength;
                }

                return half4(XrToneMap(color.rgb), saturate(a));
            }
            ENDCG
        }
    }
}
