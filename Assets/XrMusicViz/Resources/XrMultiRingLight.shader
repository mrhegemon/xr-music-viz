// Soft additive light for Multi-Ring Spectrum (MultiRingLightMesh in MultiRingKit.cs): bar blooms, cap glows, the lit
// treads and risers of the tiers, the stage and the sparks, all one mesh and one draw call in the visual's own space.
// Per vertex: position = where the light is anchored, uv0 = (offset xyz, 1 for a billboard), uv1 = (falloff x, falloff y,
// profile), uv2 = (metres up, scale across, scale along, strength), colour = the light's palette colour (already linear).
//   billboard  a quad that turns to face the viewer but keeps its long side along the visual's up axis, so a tall
//              glow stays on its bar from any side; offset x, y are multiplied by the two scales (metres)
//   flat       a quad in the visual's own space: offset xyz are multiplied by the across scale (y by the along scale)
// profile 0: round glow, bright in the middle (also the fade of a tread or riser away from its lit edge)
// profile 1: a tube: soft across, even along, rounded off at the ends
// profile 2: a spark: a small hard bright core with a faint halo
Shader "XrMusicViz/MultiRingLight"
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
                float4 shape : TEXCOORD0;
                float4 fall : TEXCOORD1;
                float4 drive : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR0;
                float3 fall : TEXCOORD0;     // x, y: where in the falloff, z: profile
                float2 level : TEXCOORD1;    // x: strength, y: how much of it burns toward white
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 local = v.vertex.xyz;
                local.y += v.drive.x;
                float3 world = mul(unity_ObjectToWorld, float4(local, 1)).xyz;

                // Billboard: toward the viewer, the long side along the visual's up axis.
                float3 axis = mul((float3x3)unity_ObjectToWorld, float3(0, 1, 0));
                float scale = max(length(axis), 1e-5);
                axis /= scale;
                float3 toCamera = _WorldSpaceCameraPos - world;
                toCamera /= max(length(toCamera), 1e-5);
                float3 up = axis - toCamera * dot(axis, toCamera);
                float upLength = length(up);
                up = upLength > 1e-3 ? up / upLength : UNITY_MATRIX_V[1].xyz;
                float3 right = normalize(cross(toCamera, up));
                float3 faced = (right * (v.shape.x * v.drive.y) + up * (v.shape.y * v.drive.z)) * scale;

                // Laid: placed in the visual's own space.
                float3 laid = mul((float3x3)unity_ObjectToWorld, float3(v.shape.x * v.drive.y, v.shape.y * v.drive.z, v.shape.z * v.drive.y));

                world += lerp(laid, faced, v.shape.w);
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.color = v.color.rgb;
                o.fall = v.fall.xyz;
                o.level = float2(v.drive.w, saturate(v.drive.w - 1.0) * 0.5);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float x2 = i.fall.x * i.fall.x;
                float y2 = i.fall.y * i.fall.y;
                float r2 = x2 + y2;
                float round0 = (exp(-r2 * 3.5) * 0.75 + exp(-r2 * 20.0) * 0.25) * saturate((1.0 - r2) * 2.5);
                float ends = 1.0 - smoothstep(0.55, 1.0, abs(i.fall.y));
                float tube = (exp(-x2 * 3.5) * 0.7 + exp(-x2 * 16.0) * 0.3) * saturate((1.0 - x2) * 2.5) * ends;
                float spark = (exp(-r2 * 24.0) + 0.22 * exp(-r2 * 5.5)) * saturate((1.0 - r2) * 2.5);
                float a = lerp(lerp(round0, tube, saturate(i.fall.z)), spark, saturate(i.fall.z - 1.0));
                half3 rgb = lerp(i.color, half3(1, 1, 1), i.level.y);
                // A soft knee, not a clamp: a strong hit brightens the middle of a glow without flattening it into a plateau
                // with a hard edge.
                return half4(XrToneMap(rgb), 1.0 - exp(-i.level.x * a * 1.2));
            }
            ENDCG
        }
    }
}
