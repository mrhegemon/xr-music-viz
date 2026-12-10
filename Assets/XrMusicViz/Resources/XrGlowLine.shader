// A line of light: solid in the middle, feathered at the sides, a little brighter than its colour.
// Premultiplied, so it stays readable over passthrough and still glows on black.
// uv.y runs across the width (0 to 1), as on LineRenderer, TrailRenderer and RibbonMesh.
Shader "XrMusicViz/GlowLine"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Glow ("Core boost", Range(0, 2)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend One OneMinusSrcAlpha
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
            half _Glow;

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
                o.uv = v.uv;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                return XrStrand(i.color, i.uv.y, _Glow);
            }
            ENDCG
        }
    }
}
