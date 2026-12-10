// Sky: three palette colours by view height, dithered so the dark gradient does not band.
Shader "XrMusicViz/Sky"
{
    Properties
    {
        _Bottom ("Bottom", Color) = (0, 0, 0, 1)
        _Horizon ("Horizon", Color) = (0.05, 0.02, 0.1, 1)
        _Top ("Top", Color) = (0, 0, 0.02, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "IgnoreProjector"="True" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Bottom;
            half4 _Horizon;
            half4 _Top;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float h = normalize(i.dir).y;
                half3 c = h < 0 ? lerp(_Horizon.rgb, _Bottom.rgb, saturate(-h * 2.2)) : lerp(_Horizon.rgb, _Top.rgb, pow(saturate(h), 0.55));
                float n = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                c += (n - 0.5) / 255.0;
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
