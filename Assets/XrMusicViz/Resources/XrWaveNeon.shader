// Neon light for the wave visuals (WaveNeonMesh): camera-facing strands with mitred joints, flat bands of
// light and soft round sprites, all in one mesh.
// vertex = centre line point (sprite: centre), normal = strand direction in, uv2 = strand direction out,
// uv0 = (along, across 0..1) or sprite corner, uv1 = (half width or radius, kind: 0 strand, 1 band, 2 sprite).
// Colours are linear and may exceed 1. Additive light; alpha keeps the coverage for passthrough.
Shader "XrMusicViz/WaveNeon"
{
    Properties
    {
        _Core ("Hot core", Range(0, 2)) = 1
        _Halo ("Glow", Range(0, 2)) = 0.55
        _CoreSize ("Core size", Range(0.05, 1)) = 0.34
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            float _Core;
            float _Halo;
            float _CoreSize;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 into : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 shape : TEXCOORD1;
                float3 away : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float3 data : TEXCOORD1; // x, y: along and across (strand, band) or corner (sprite); z: kind
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.shape.y;
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                // Nothing is drawn thinner than about three pixels: it fades instead, so it never crawls.
                float pixelAtOneMetre = 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float radius = v.shape.x * scale;
                float shown = step(1e-6, radius);
                float4 color = v.color;

                if (kind > 1.5)
                {
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                    float wide = max(radius, length(viewPos) * pixelAtOneMetre * 1.5);
                    float2 corner = v.uv * 2.0 - 1.0;
                    viewPos.xy += corner * (wide * shown);
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                    color.a *= radius / max(wide, 1e-6);
                    o.data = float3(corner, 2.0);
                }
                else if (kind > 0.5)
                {
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                    o.data = float3(v.uv.x, v.uv.y, 1.0);
                }
                else
                {
                    float3 toEye = _WorldSpaceCameraPos - world;
                    float3 sideIn = cross(mul((float3x3)unity_ObjectToWorld, v.into), toEye);
                    sideIn *= rsqrt(max(dot(sideIn, sideIn), 1e-14));
                    float3 sideOut = cross(mul((float3x3)unity_ObjectToWorld, v.away), toEye);
                    sideOut *= rsqrt(max(dot(sideOut, sideOut), 1e-14));
                    // Mitred joint, so sharp corners stay full width (limited where the line folds back).
                    float3 miter = sideIn + sideOut;
                    float length2 = dot(miter, miter);
                    miter = length2 > 1e-4 ? miter * rsqrt(length2) : sideIn;
                    float stretch = 1.0 / max(dot(miter, sideIn), 0.45);
                    float wide = max(radius, length(toEye) * pixelAtOneMetre * 1.5);
                    world += miter * ((v.uv.y * 2.0 - 1.0) * wide * shown * stretch);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                    color.a *= radius / max(wide, 1e-6);
                    o.data = float3(v.uv.x, v.uv.y * 2.0 - 1.0, 0.0);
                }

                o.color = color;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 rgb = i.color.rgb;
                float peak = max(rgb.r, max(rgb.g, rgb.b));
                float alpha;
                if (i.data.z > 1.5)
                {
                    float r2 = dot(i.data.xy, i.data.xy);
                    float core = exp(-r2 * 26.0);
                    alpha = (exp(-r2 * 4.5) * _Halo + core * 0.7) * saturate((1.0 - r2) * 3.0);
                    rgb += core * _Core * 0.3 * peak;
                }
                else if (i.data.z > 0.5)
                {
                    // A band of light: a bright hem along the outer edge, thinning toward the inner one.
                    float across = saturate(i.data.y);
                    float hem = exp(-(1.0 - across) * (1.0 - across) * 90.0);
                    alpha = (0.07 + 0.36 * across * across + 0.85 * hem) * saturate(across * 7.0);
                    rgb += hem * _Core * 0.2 * peak;
                }
                else
                {
                    float x = saturate(abs(i.data.y));
                    float core = 1.0 - smoothstep(_CoreSize * 0.55, _CoreSize * 1.2, x);
                    float glow = exp(-x * x * 4.0) * (1.0 - x * x);
                    alpha = core + glow * _Halo;
                    rgb += core * _Core * 0.3 * peak;
                }

                return half4(XrToneMap((half3)rgb), saturate(alpha * i.color.a));
            }
            ENDCG
        }
    }
}
