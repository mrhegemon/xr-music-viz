// Many solid pieces (bars, caps, gems) in one mesh, for the spectrum bar visuals (BarsMesh in BarsKit.cs).
// Each vertex knows the axis its piece grows along; a small per-frame stream says how far to push it and
// how bright the piece is, so the whole field is one draw call. Lit like XrMusicViz/Solid: a key light that
// follows the viewer and a soft rim, with a gradient from a dim root to a bright tip. No scene lights.
Shader "XrMusicViz/Bars"
{
    Properties
    {
        _Root ("Brightness at the root", Range(0, 1)) = 0.4
        _Cap ("Extra light on end caps", Range(0, 2)) = 0.5
        _Rim ("Edge glow", Range(0, 2)) = 0.7
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"

            half _Root;
            half _Cap;
            half _Rim;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float2 shade : TEXCOORD0;   // y: 0 at the root, 1 at the tip, 2 on end caps
                float3 axis : TEXCOORD1;
                float2 drive : TEXCOORD2;   // x: metres along the axis, y: brightness
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR0;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                half2 shade : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 local = float4(v.vertex.xyz + v.axis * v.drive.x, 1);
                o.pos = UnityObjectToClipPos(local);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(local);
                o.color = v.color.rgb;
                o.shade = half2(v.shade.y, v.drive.y);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normal);
                float3 v = normalize(i.view);
                half ndv = saturate(abs(dot(n, v)));
                float3 viewNormal = mul((float3x3)UNITY_MATRIX_V, n);
                half key = saturate(dot(viewNormal, float3(-0.42, 0.56, 0.71)));
                half rim = (1 - ndv) * (1 - ndv) * (1 - ndv);
                half along = saturate(i.shade.x);
                half cap = saturate(i.shade.x - 1);
                half3 base = i.color * i.shade.y;
                half ramp = lerp(_Root, 1, along * along);
                half3 c = base * (ramp * (0.52 + 0.58 * key) + cap * _Cap + rim * _Rim) + pow(key, 24) * 0.14 * saturate(i.shade.y);
                return half4(XrToneMap(c), 1);
            }
            ENDCG
        }
    }
}
