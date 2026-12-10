// Ballistic streaks of light. CascadeStreaks writes each streak once, at birth; the flight under drag and
// gravity, the stretch from tail to head and the cooling colour are all worked out here from _Clock.
// The vertex positions are launch points, not real positions, so batching must stay off.
Shader "XrMusicViz/CascadeStreaks"
{
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            float _Clock;

            struct appdata
            {
                float4 vertex : POSITION;   // launch point
                float3 normal : NORMAL;     // launch velocity
                float4 color : COLOR;       // hot colour, opacity
                float4 corner : TEXCOORD0;  // end (0 tail, 1 head), side (-1, 1), birth, life
                float4 flight : TEXCOORD1;  // half width, tail seconds, drag, gravity
                float4 cool : TEXCOORD2;    // colour it cools to
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 tint : TEXCOORD0;
                float4 seg : TEXCOORD1;     // along, across, length, half width (world metres)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Fly(float3 from, float3 speed, float drag, float gravity, float t)
            {
                float3 down = float3(0.0, -gravity, 0.0);
                if (drag < 0.01) return from + speed * t + 0.5 * down * t * t;
                float s = (1.0 - exp(-drag * t)) / drag;
                return from + speed * s + down * (t - s) / drag;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float t = _Clock - v.corner.z;
                float life = v.corner.w;
                if (life <= 0.0 || t < 0.0 || t >= life)
                {
                    o.pos = float4(0.0, 0.0, 0.0, 1.0); // dead streak: all corners coincide
                    return o;
                }

                float age = t / life;
                float3 head = Fly(v.vertex.xyz, v.normal, v.flight.z, v.flight.w, t);
                float3 tail = Fly(v.vertex.xyz, v.normal, v.flight.z, v.flight.w, max(0.0, t - v.flight.y));
                float3 headW = mul(unity_ObjectToWorld, float4(head, 1.0)).xyz;
                float3 tailW = mul(unity_ObjectToWorld, float4(tail, 1.0)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float w = v.flight.x * scale * (1.0 - 0.4 * age);

                float3 axis = headW - tailW;
                float len = length(axis);
                float3 dir = len > 1e-5 ? axis / len : UNITY_MATRIX_V[0].xyz;
                float3 side = cross(dir, _WorldSpaceCameraPos - headW);
                float sideLength = length(side);
                side = sideLength > 1e-5 ? side / sideLength : UNITY_MATRIX_V[1].xyz;
                float3 world = lerp(tailW - dir * w, headW + dir * w, v.corner.x) + side * (v.corner.y * w);
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.seg = float4(lerp(-w, len + w, v.corner.x), v.corner.y * w, len, w);

                float fade = saturate(age * 25.0) * saturate((1.0 - age) * 2.2);
                o.tint = half4(lerp(v.color.rgb, v.cool.rgb, saturate(age * 1.8)), v.color.a * fade);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                // A soft capsule from tail to head, brightest at the head.
                float w = max(i.seg.w, 1e-6);
                float beyond = max(max(-i.seg.x, i.seg.x - i.seg.z), 0.0);
                float d2 = (beyond * beyond + i.seg.y * i.seg.y) / (w * w);
                float along = i.seg.z > 1e-5 ? saturate(i.seg.x / i.seg.z) : 1.0;
                half body = exp(-d2 * 3.0) * saturate((1.0 - d2) * 2.5);
                half core = exp(-d2 * 16.0) * along;
                half a = saturate(i.tint.a * body * lerp(0.08, 1.0, along * along));
                return half4(XrToneMap(i.tint.rgb * (1.0 + core * 0.7)), a);
            }
            ENDCG
        }
    }
}
