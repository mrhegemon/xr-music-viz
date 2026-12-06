// Procedural soft dot for halos and motes: no texture, additive, vertex colour.
// Lives in Resources so Shader.Find keeps working in player builds.
Shader "XrMusicViz/SoftGlow"
{
    Properties { _Falloff ("Falloff", Float) = 5 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float _Falloff;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv * 2 - 1;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float a = exp(-r2 * _Falloff) * 0.75 + exp(-r2 * 40) * 0.25;
                a *= saturate((1 - r2) * 4);
                return fixed4(i.color.rgb, i.color.a * a);
            }
            ENDCG
        }
    }
}
