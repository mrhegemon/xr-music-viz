// Strands of light for Stem Band Layers: ribbons that turn to face the viewer, drawn as additive light with a
// hot core and a soft halo. Same vertex layout as XrMusicViz/GlowRibbon: normal = strand direction, uv.y = which
// edge (0 or 1), uv1.x = the half width of the CORE; the ribbon itself is wider so the halo has room, and never
// thinner than a couple of pixels, so hairlines stay bright on a small screen. A width of zero hides the point.
Shader "XrMusicViz/StemBandRibbon"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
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

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 extrude : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float2 look : TEXCOORD0; // across (-1..1), where the core ends (0..1)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                float across = v.uv.y * 2.0 - 1.0;
                float edge = 1.0;
                if (v.extrude.x > 0.0)
                {
                    float3 tangent = mul((float3x3)unity_ObjectToWorld, v.normal);
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                    float3 toEye = _WorldSpaceCameraPos - world;
                    float3 side = cross(tangent, toEye);
                    float len = length(side);
                    side = len > 1e-7 ? side / len : float3(1.0, 0.0, 0.0);
                    float pixel = length(toEye) * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float coreWidth = max(v.extrude.x * scale, pixel * 0.8);
                    float wide = max(v.extrude.x * scale * 2.6, pixel * 2.2);
                    world += side * (across * wide);
                    edge = coreWidth / wide;
                }

                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.color = v.color;
                o.look = float2(across, edge);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half x = saturate(abs(i.look.x));
                half edge = max(i.look.y, 0.12);
                half core = 1.0 - smoothstep(edge * 0.4, edge, x);
                half glow = (1.0 - x) * (1.0 - x) * 0.55 * saturate(1.3 - edge);
                half a = saturate(i.color.a);
                half3 rgb = i.color.rgb;
                half peak = max(rgb.r, max(rgb.g, rgb.b));
                rgb = lerp(rgb * (1.0 + core * 0.35), half3(peak, peak, peak), core * 0.4);
                return half4(XrToneMap(rgb), saturate(a * (core + glow)));
            }
            ENDCG
        }
    }
}
