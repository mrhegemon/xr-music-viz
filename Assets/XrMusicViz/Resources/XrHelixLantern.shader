// Helix Lanterns: sixteen paper lanterns in one mesh, hung on the GPU.
// vertex = position in lantern units (1 wide, 1 tall, centre at the origin),
// uv0 = (lantern, height up the paper or along the strip, part 0 paper / 1 cap / 2 cord / 3 tassel, turn).
// Opaque, lit from inside: hot at the flame behind the paper, hoops and ribs across it. How hot the flame burns
// (the lantern's brightness) is the level of the band at its height, so the lanterns carry the spectrum; the
// far side of the coil is a little dimmer than the near side, like the strands (see XrHelixGlow.shader).
Shader "XrMusicViz/HelixLantern"
{
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            #define HELIX_LANTERNS 16

            float4 _Lantern[HELIX_LANTERNS];     // xyz: centre, w: flash from a passing pulse
            float4 _LanternDown[HELIX_LANTERNS]; // xyz: the way it hangs, w: brightness
            float4 _LanternTint[HELIX_LANTERNS]; // rgb: linear colour
            float4 _LanternSize;                 // width, height, top of the cord in lantern units, dimming of the far side

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 data : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 shape : TEXCOORD0; // x: facing the viewer, y: height, z: part, w: turn
                float4 tint : TEXCOORD1;  // rgb, brightness
                float flash : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int which = (int)(v.data.x + 0.5);
                float3 down = _LanternDown[which].xyz;
                float3 up = -down;
                float3 side = normalize(cross(up, float3(0, 0, 1)));
                float3 front = cross(side, up);

                float3 unit = v.vertex.xyz;
                if (v.data.z > 1.5 && v.data.z < 2.5 && v.data.y > 0.5) unit.y = _LanternSize.z;
                float3 size = float3(_LanternSize.x, _LanternSize.y, _LanternSize.x);
                float3 p = unit * size;
                float3 n = v.normal / size;
                float3 objectPos = _Lantern[which].xyz + side * p.x + up * p.y + front * p.z;
                float3 objectNormal = side * n.x + up * n.y + front * n.z;

                float3 world = mul(unity_ObjectToWorld, float4(objectPos, 1)).xyz;
                float3 worldNormal = UnityObjectToWorldNormal(objectNormal);
                float ndv = abs(dot(worldNormal, normalize(_WorldSpaceCameraPos - world)));

                // The far side of the coil is a little dimmer, so the lanterns have depth like the strands.
                float3 middle = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float spread = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0))) * 0.62;
                float behind = clamp(dot(world - middle, -UNITY_MATRIX_V[2].xyz) / spread, -1.0, 1.0);
                float dim = lerp(1.0, _LanternSize.w, saturate(0.5 + 0.5 * behind));

                o.pos = UnityWorldToClipPos(world);
                o.shape = float4(ndv, v.data.y, v.data.z, v.data.w);
                o.tint = float4(_LanternTint[which].rgb * dim, _LanternDown[which].w);
                o.flash = _Lantern[which].w;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float ndv = saturate(i.shape.x);
                float3 tint = i.tint.rgb;
                float glow = i.tint.a;
                float3 light;
                if (i.shape.z < 0.5)
                {
                    float height = i.shape.y;
                    // The flame sits low in the middle; the paper is brightest where you look straight into it.
                    float flame = saturate(1.0 - abs(height - 0.42) * 1.8);
                    float hoop = smoothstep(0.38, 0.49, abs(frac(height * 6.0) - 0.5));
                    float rib = smoothstep(0.40, 0.50, abs(frac(i.shape.w * 12.0) - 0.5));
                    light = tint * glow * (0.14 + 0.36 * ndv + 0.7 * flame * ndv);
                    light *= (1.0 - 0.5 * hoop) * (1.0 - 0.22 * rib);
                    light += (tint * 0.4 + 0.6) * (glow * glow * pow(ndv, 6.0) * flame * 0.45);
                    light += tint * (1.0 - ndv) * (1.0 - ndv) * 0.5;
                }
                else if (i.shape.z < 1.5)
                {
                    light = tint * (0.1 + 0.12 * glow) + (tint * 0.55 + 0.45) * ((1.0 - ndv) * (1.0 - ndv) * 0.6);
                }
                else
                {
                    light = tint * (0.3 + 0.35 * glow) * (1.0 - 0.4 * step(2.5, i.shape.z) * i.shape.y);
                }

                light += (tint * 0.7 + 0.3) * (i.flash * 0.5);
                return half4(XrToneMap(light), 1);
            }
            ENDCG
        }
    }
}
