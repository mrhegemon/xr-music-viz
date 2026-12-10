// Everything in the air around the Ripple Pool, in one mesh: the splash each drop throws up and the
// streak it fell down, glitter riding the water and motes rising off it. All of it is placed here from
// the same ripple list the water uses.
// vertex: splash and streak = (ripple slot, droplet number, 0); the others = their spot (x, 0, z).
// uv0 = quad corner (-1..1). uv1 = (kind, three random numbers).
Shader "XrMusicViz/RipplePoolSpray"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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
            #include "XrRipplePoolWaves.cginc"

            #define GRAVITY 2.4            // slower than the world's, so a splash hangs for a moment
            #define STREAK_SECONDS 0.28

            float4 _PoolGlint;
            float _PoolClock;
            float _PoolSparkle;
            float _PoolEnergy;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 corner : TEXCOORD0;
                float4 seed : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // A hidden sprite keeps size and axis at zero, so its quad has no area.
                float kind = v.seed.x;
                float3 centre = float3(0, 0, 0);
                float3 velocity = float3(0, 0, 0);
                float3 axis = float3(0, 0, 0);   // upright strokes only: from the centre to the top
                float size = 0;
                float4 color = float4(0, 0, 0, 0);

                if (kind < 0.5)
                {
                    // A droplet of the crown a drop throws up.
                    int slot = (int)(v.vertex.x + 0.5);
                    float4 a = _PoolRippleA[slot];
                    float splash = _PoolRippleB[slot].w;
                    float rise = (0.7 + 0.8 * v.seed.z) * (0.45 + 0.55 * splash);
                    float flight = 2 * rise / GRAVITY;
                    float t = a.z;
                    if (v.vertex.y + 0.5 < splash * XR_POOL_DROPLETS && t < flight)
                    {
                        float angle = v.vertex.y * 2.39996 + frac(a.x * 13.7 + a.y * 7.3) * XR_POOL_TAU + v.seed.y * 0.5;
                        float2 way = float2(cos(angle), sin(angle));
                        float reach = (0.1 + 0.5 * v.seed.w) * (0.45 + 0.55 * splash);
                        float gone = 0.025 + 0.06 * splash + reach * t;
                        float lived = t / flight;
                        centre = float3(a.x + way.x * gone, 0.015 + XrPoolBase(length(a.xy)) + rise * t - 0.5 * GRAVITY * t * t, a.y + way.y * gone);
                        velocity = float3(way.x * reach, rise - GRAVITY * t, way.y * reach);
                        size = (0.026 + 0.03 * v.seed.y) * (0.55 + 0.55 * splash) * (1 - 0.4 * lived);
                        color = float4(lerp(_PoolRippleC[slot].rgb, float3(1, 1, 1), 0.4) * 1.6,
                                       (1 - lived * lived) * _PoolRippleC[slot].w);
                    }
                }
                else if (kind < 1.5)
                {
                    // The streak of the falling drop, sinking into the point it hit.
                    int slot = (int)(v.vertex.x + 0.5);
                    float4 a = _PoolRippleA[slot];
                    float splash = _PoolRippleB[slot].w;
                    float lived = a.z / STREAK_SECONDS;
                    if (splash > 0 && lived < 1)
                    {
                        float tall = (0.14 + 0.44 * splash) * (1 - 0.8 * lived);
                        axis = float3(0, tall * 0.5, 0);
                        centre = float3(a.x, 0.02 + XrPoolBase(length(a.xy)) + tall * 0.5, a.y);
                        size = 0.014 + 0.032 * splash;
                        color = float4(lerp(_PoolRippleC[slot].rgb, float3(1, 1, 1), 0.5) * 1.6,
                                       (1 - lived) * (v.corner.y < 0 ? 0.9 : 0.0) * _PoolRippleC[slot].w);
                    }
                }
                else if (kind < 2.5)
                {
                    // Glitter on the water: it twinkles with the highs and flares as a crest passes.
                    float2 p = v.vertex.xz;
                    XrPoolPoint s = XrPoolSurface(p, length(p));
                    centre = float3(p.x + s.shift.x, s.height + s.base + 0.006, p.y + s.shift.y);
                    float wink = pow(saturate(sin(_PoolClock * (1.5 + 2.5 * v.seed.y) + v.seed.z * XR_POOL_TAU)), 12);
                    float bright = saturate(wink * (0.12 + 0.88 * _PoolSparkle) + s.crest * v.seed.w);
                    size = bright > 0.02 ? 0.012 + 0.03 * bright : 0;
                    color = float4(lerp(_PoolGlint.rgb, float3(1, 1, 1), 0.45) * 1.5, bright);
                }
                else
                {
                    // A mote rising off the pool.
                    float2 p = v.vertex.xz;
                    float climb = frac(_PoolClock * (0.045 + 0.065 * v.seed.y) + v.seed.z);
                    float2 sway = float2(sin(_PoolClock * 0.6 + v.seed.w * XR_POOL_TAU),
                                         cos(_PoolClock * 0.47 + v.seed.y * XR_POOL_TAU)) * 0.04;
                    centre = float3(p.x + sway.x, 0.05 + XrPoolBase(length(p)) + climb * 0.55, p.y + sway.y);
                    size = 0.014 + 0.016 * v.seed.w;
                    color = float4(XrPoolRamp(length(p)) * 1.4, sin(climb * 3.14159265) * (0.3 + 0.6 * _PoolEnergy));
                }

                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 world = mul(unity_ObjectToWorld, float4(centre, 1)).xyz;
                if (axis.y > 0)
                {
                    // Turns about its own length to face the viewer.
                    float3 along = mul((float3x3)unity_ObjectToWorld, axis);
                    float3 side = cross(along, _WorldSpaceCameraPos - world);
                    float len = length(side);
                    side = len > 0.000001 ? side / len : float3(1, 0, 0);
                    world += along * v.corner.y + side * (v.corner.x * size * scale);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                    o.uv = float2(v.corner.x, 0);
                }
                else
                {
                    // A round spark, stretched along the way it is moving.
                    float3 view = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                    float2 drift = mul((float3x3)UNITY_MATRIX_V, mul((float3x3)unity_ObjectToWorld, velocity)).xy;
                    float speed = length(drift);
                    float2 ahead = speed > 0.0001 ? drift / speed : float2(0, 1);
                    float2 abreast = float2(ahead.y, -ahead.x);
                    float stretch = 1 + min(speed * 1.5, 1.8);
                    view.xy += (abreast * v.corner.x + ahead * (v.corner.y * stretch)) * (size * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
                    o.uv = v.corner;
                }

                o.color = color;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float a = (exp(-r2 * 5) * 0.55 + exp(-r2 * 22) * 0.6) * saturate((1 - r2) * 3);
                return float4(XrToneMap(i.color.rgb), saturate(i.color.a * a));
            }
            ENDCG
        }
    }
}
