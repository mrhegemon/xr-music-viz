// A striped synthwave sun with a soft glow around it, on a quad that is 1.5 times the disc.
Shader "XrMusicViz/Sun"
{
    Properties
    {
        _Low ("Lower colour", Color) = (1, 0.15, 0.65, 1)
        _High ("Upper colour", Color) = (1, 0.65, 0.2, 1)
        _Glow ("Glow", Range(0, 2)) = 0.6
    }
    SubShader
    {
        Tags { "Queue"="Background+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Low;
            half4 _High;
            half _Glow;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = (v.uv * 2 - 1) * 1.5;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float r = length(i.uv);
                float aa = fwidth(r);
                float disc = 1 - smoothstep(1 - aa, 1 + aa, r);
                float y = i.uv.y * 0.5 + 0.5;           // 0 at the bottom of the disc, 1 at the top
                if (y < 0.55)
                {
                    float gap = lerp(0.55, 0.05, saturate(y / 0.55));
                    float phase = frac(y * 15);
                    float w = fwidth(y * 15);
                    disc *= smoothstep(gap - w, gap + w, phase);
                }

                half3 c = lerp(_Low.rgb, _High.rgb, saturate(y));
                float halo = exp(-max(r - 1, 0) * 7) * (1 - step(r, 1)) * 0.35 * _Glow;
                halo *= saturate((1.5 - r) * 4);
                return half4(c, saturate(disc + halo));
            }
            ENDCG
        }
    }
}
