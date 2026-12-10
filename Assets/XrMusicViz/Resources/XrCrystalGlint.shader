// Crystal Drops' glints: four-point stars struck off the facets, one billboard quad each.
// vertex.xy = corner (-1..1), uv0.x = which glint. Additive.
Shader "XrMusicViz/CrystalGlint"
{
    SubShader
    {
        Tags { "Queue"="Transparent+12" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            #define GLINTS 24

            float4 _Glint[GLINTS];       // xyz: where, w: reach of the arms
            float4 _GlintColor[GLINTS];  // rgb: linear colour, a: brightness

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float2 corner : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int which = (int)(v.uv.x + 0.5);
                float4 glint = _Glint[which];
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 viewPos = UnityObjectToViewPos(glint.xyz);
                viewPos.z += 0.08 * scale; // in front of the facet it flashes on
                viewPos.xy += v.vertex.xy * glint.w * scale;
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                o.color = _GlintColor[which];
                o.corner = v.vertex.xy;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float2 p = i.corner;
                float2 taper = saturate(1.0 - abs(p));
                float arms = exp(-abs(p.x) * 24.0) * taper.y * taper.y + exp(-abs(p.y) * 24.0) * taper.x * taper.x;
                float core = exp(-dot(p, p) * 40.0);
                float a = saturate((arms + core) * i.color.a);
                return half4(XrToneMap(i.color.rgb * (1.2 + core)), a);
            }
            ENDCG
        }
    }
}
