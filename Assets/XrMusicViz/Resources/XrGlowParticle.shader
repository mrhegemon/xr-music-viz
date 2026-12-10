// Soft round spark: a hot centre inside a wide halo, additive, tinted by the particle colour.
Shader "XrMusicViz/GlowParticle"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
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

            half4 _Color;

            struct appdata { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv * 2 - 1;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                half a = (exp(-r2 * 4.5) * 0.6 + exp(-r2 * 22) * 0.55) * saturate((1 - r2) * 3);
                half core = exp(-r2 * 30);
                return half4(XrToneMap(i.color.rgb * (1 + core * 0.6)), saturate(i.color.a * a));
            }
            ENDCG
        }
    }
}
