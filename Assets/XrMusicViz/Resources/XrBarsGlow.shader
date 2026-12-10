// Soft additive light for the spectrum bar visuals (BarsGlow in BarsKit.cs): round glows that face the
// viewer and soft strips that fade away from one edge, all in one mesh in the visual's own space, so they
// follow the stage when it is moved or scaled.
Shader "XrMusicViz/BarsGlow"
{
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One, One OneMinusSrcAlpha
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

            struct appdata
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float2 corner : TEXCOORD0;   // -1..1 on a glow, 0 on a strip
                float3 axis : TEXCOORD1;
                float3 drive : TEXCOORD2;    // x: metres along the axis, y: glow radius, z: strength
                float2 fall : TEXCOORD3;     // where in the falloff: 0 is brightest, 1 is gone
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR0;
                float2 fall : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 local = v.vertex.xyz + v.axis * v.drive.x;
                float3 world = mul(unity_ObjectToWorld, float4(local, 1)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                world += (right * v.corner.x + up * v.corner.y) * (v.drive.y * scale);
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.color = half4(v.color.rgb, v.color.a * v.drive.z);
                o.fall = v.fall;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.fall, i.fall);
                half a = (exp(-r2 * 3.5) * 0.75 + exp(-r2 * 20) * 0.25) * saturate((1 - r2) * 2.5);
                return half4(XrToneMap(i.color.rgb), saturate(i.color.a * a));
            }
            ENDCG
        }
    }
}
