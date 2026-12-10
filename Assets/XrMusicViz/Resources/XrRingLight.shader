// Light drawn from one mesh, for the ring visuals (Tiered Halos, Circular Wave Halo, Sphere Wave Cage,
// Arc Lattice, Gyro Gimbal): camera-facing strands, soft dots, star glints and flat sheets. Additive, with the
// coverage kept in alpha, so it glows on black and still reads over passthrough.
// RingLightMesh writes: position, strand direction (normal), linear colour with strength in alpha, and
// uv0 = (profile x, profile y, half width or radius in metres, kind: 0 strand, 1 dot, 2 glint, 3 sheet).
Shader "XrMusicViz/RingLight"
{
    Properties
    {
        _Core ("Core sharpness", Range(2, 40)) = 12
        _Surround ("Soft surround", Range(0, 1)) = 0.3
        _FarFade ("Brightness of the far side", Range(0, 1)) = 1
        _FarRadius ("Radius used for the far side", Float) = 1
        _Pose ("Turn applied to the mesh (quaternion)", Vector) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            half _Core;
            half _Surround;
            half _FarFade;
            float _FarRadius;
            float4 _Pose;

            // The visual turns its light with a quaternion here; the renderer stays put, so its bounds stay snug.
            float3 Posed(float3 p)
            {
                return p + 2.0 * cross(_Pose.xyz, cross(_Pose.xyz, p) + _Pose.w * p);
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float3 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 world = mul(unity_ObjectToWorld, float4(Posed(v.vertex.xyz), 1)).xyz;
                float3 toEye = _WorldSpaceCameraPos - world;
                float kind = v.uv.w;

                // The side of the object away from the viewer can be dimmed, which gives wire shapes depth.
                float3 centre = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float3 ahead = _WorldSpaceCameraPos - centre;
                float facing = dot(world - centre, ahead * rsqrt(max(dot(ahead, ahead), 1e-6)));
                float nearness = lerp(_FarFade, 1.0, saturate(0.5 + 0.75 * facing / max(_FarRadius * scale, 1e-4)));

                o.color = v.color;
                o.color.a *= nearness;
                if (kind > 2.5)
                {
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                    o.uv = float3(0, 0, 3);
                    return o;
                }

                // Nothing is drawn thinner than about a pixel: widen it and dim it instead, so it never sparkles.
                float width = v.uv.z * scale;
                float least = length(toEye) * 1.6 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float wide = width > 0 ? max(width, least) : 0;
                float thin = width > 0 ? width / wide : 0;
                if (kind < 0.5)
                {
                    float3 tangent = mul((float3x3)unity_ObjectToWorld, Posed(v.normal));
                    float3 across = cross(tangent, toEye);
                    across *= rsqrt(max(dot(across, across), 1e-16));
                    world += across * (v.uv.x * wide);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                    o.color.a *= thin;
                    o.uv = float3(v.uv.x, 0, 0);
                    return o;
                }

                float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                viewPos.xy += v.uv.xy * wide;
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                o.color.a *= thin * thin;
                o.uv = float3(v.uv.xy, kind);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                if (i.uv.z > 2.5) return half4(XrToneMap(i.color.rgb), saturate(i.color.a));

                float r2 = dot(i.uv.xy, i.uv.xy);
                half edge = saturate((1.0 - r2) * 3.0);
                half core = exp(-r2 * _Core);
                half shape = core + _Surround * exp(-r2 * 3.0);
                if (i.uv.z > 1.5)
                {
                    float2 q = i.uv.xy * i.uv.xy;
                    shape += 0.6 * (exp(-q.x * 140.0 - q.y * 4.0) + exp(-q.y * 140.0 - q.x * 4.0));
                }

                half3 light = i.color.rgb * (1.0 + 0.4 * core);
                light = lerp(light, half3(1, 1, 1), 0.18 * core * core * saturate(i.color.a));
                return half4(XrToneMap(light), saturate(i.color.a * shape * edge));
            }
            ENDCG
        }
    }
}
