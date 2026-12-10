// Ribbons that turn to face the viewer from any side. RibbonMesh stores each strand's centre line:
// normal = strand direction, uv.y = which edge (0 or 1), uv1.x = half width.
// A mesh without uv1 (a lattice pod, say) is drawn as it is, flat and solid.
Shader "XrMusicViz/GlowRibbon"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Glow ("Core boost", Range(0, 2)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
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

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 extrude : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float2 uv = float2(v.uv.x, 0.5);
                if (v.extrude.x > 0)
                {
                    float3 tangent = mul((float3x3)unity_ObjectToWorld, v.normal);
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                    float3 side = cross(tangent, _WorldSpaceCameraPos - world);
                    float len = length(side);
                    side = len > 1e-7 ? side / len : float3(1, 0, 0);
                    world += side * ((v.uv.y * 2 - 1) * v.extrude.x * scale);
                    uv.y = v.uv.y;
                }

                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.color = v.color * _Color;
                o.uv = uv;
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
