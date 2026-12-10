// The funnel of Feedback Trail Vortex, drawn without the CPU touching a vertex: the live ring of light at the mouth and
// its echoes going down the funnel (each a glowing ribbon whose shape is a cosine series, so it keeps the waveform it
// was born with), shock rings that open outward from the mouth on a kick, a few round dots of light winding in along
// the wall, a sparse drift of soft dust at the sides, and sprites (the bead on the head of each arm and the glow in the
// throat). The mesh is built once; every moving thing is a handful of uniforms.
// vertex = (seed, seed, layer: 0 ring, 1 mote, 2 sprite, 3 dust).
// uv0: ring (position around 0..1, side -1..1, slot, 0) | mote and dust (corner x, corner y, seed, index) | sprite (corner x, corner y, index, 0)
// A ring of age a has radius (base + wave) * exp(-shrink a) + 0.025, sits exp(-recede a) of the way back up the funnel
// and has turned by its spin at birth + 0.75 a: the same law the arms follow, so the arms lie on the funnel wall.
// A shock ring (slot FUN_FIRST_SHOCK and up) stays in the plane of the mouth and carries its scale in place of an age.
Shader "XrMusicViz/VortexFunnel"
{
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

            #define FUN_RINGS 17        // slot 0 is the live ring at the mouth, 1..14 its echoes, 15 and 16 the shock rings
            #define FUN_FIRST_SHOCK 15
            #define FUN_SPRITES 8       // six beads, then the throat's core and its wide halo

            float4 _RingA[FUN_RINGS];           // age (s) or scale of a shock ring, spin at birth, half width (m), opacity
            float4 _RingB[FUN_RINGS];           // colour (linear), base radius (m)
            float4 _RingC[FUN_RINGS * 4];       // sixteen cosine terms of the ring's wave
            float4 _Sprite[FUN_SPRITES];        // xyz: position, w: half size
            float4 _SpriteColor[FUN_SPRITES];   // rgb: colour (linear), a: opacity
            float4 _Motion;                     // shrink rate, recede rate, depth, lift
            float4 _Frame;                      // z of the mouth, metres a full-scale wave moves a ring, radius of the mouth, stretch across
            float4 _Look;                       // clock of the dots, spin, treble level, treble count
            float4 _Flash;                      // treble onset, strength of the dust, 0, 0
            float4 _DotDeep;
            float4 _DotPale;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 a : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 shape : TEXCOORD1;   // xy: coordinates in the shape, z: layer, w: kind
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 World(float3 p)
            {
                return mul(unity_ObjectToWorld, float4(p, 1)).xyz;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float layer = v.vertex.z;
                // The visual may be scaled, so widths are measured along its up axis.
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(0, 1, 0)));
                float3 right = UNITY_MATRIX_I_V._m00_m10_m20;
                float3 up = UNITY_MATRIX_I_V._m01_m11_m21;
                float3 world = 0;
                float4 color = 0;
                float4 shape = float4(v.a.x, v.a.y, layer, 0);
                float stretch = _Frame.w;

                if (layer < 0.5)
                {
                    int slot = (int)(v.a.z + 0.5);
                    float4 ra = _RingA[slot];
                    float4 rb = _RingB[slot];
                    float4 q0 = _RingC[slot * 4];
                    float4 q1 = _RingC[slot * 4 + 1];
                    float4 q2 = _RingC[slot * 4 + 2];
                    float4 q3 = _RingC[slot * 4 + 3];

                    float theta = v.a.x * 6.2831853;
                    // The ring's wave is even in the angle, so it is a cosine series (Chebyshev recurrence).
                    float c1 = cos(theta);
                    float t0 = 1.0;
                    float t1 = c1;
                    float t2 = 2.0 * c1 * t1 - t0;
                    float t3 = 2.0 * c1 * t2 - t1;
                    float t4 = 2.0 * c1 * t3 - t2;
                    float t5 = 2.0 * c1 * t4 - t3;
                    float t6 = 2.0 * c1 * t5 - t4;
                    float t7 = 2.0 * c1 * t6 - t5;
                    float t8 = 2.0 * c1 * t7 - t6;
                    float t9 = 2.0 * c1 * t8 - t7;
                    float t10 = 2.0 * c1 * t9 - t8;
                    float t11 = 2.0 * c1 * t10 - t9;
                    float t12 = 2.0 * c1 * t11 - t10;
                    float t13 = 2.0 * c1 * t12 - t11;
                    float t14 = 2.0 * c1 * t13 - t12;
                    float t15 = 2.0 * c1 * t14 - t13;
                    float wave = q0.x * t0 + q0.y * t1 + q0.z * t2 + q0.w * t3
                               + q1.x * t4 + q1.y * t5 + q1.z * t6 + q1.w * t7
                               + q2.x * t8 + q2.y * t9 + q2.z * t10 + q2.w * t11
                               + q3.x * t12 + q3.y * t13 + q3.z * t14 + q3.w * t15;

                    float shock = slot >= FUN_FIRST_SHOCK ? 1.0 : 0.0;
                    float shrink = lerp(exp(-_Motion.x * ra.x), ra.x, shock);
                    float recede = lerp(exp(-_Motion.y * ra.x), 1.0, shock);
                    float radius = (rb.w + _Frame.y * wave) * shrink + 0.025 * (1.0 - shock);
                    float phi = theta + ra.y + 0.75 * ra.x * (1.0 - shock);
                    float2 dir = float2(cos(phi), sin(phi));
                    float3 local = float3(dir.x * radius * stretch, dir.y * radius + _Motion.w * (1.0 - recede),
                                          _Frame.x + _Motion.z * (1.0 - recede));
                    world = World(local);
                    float3 tangent = mul((float3x3)unity_ObjectToWorld, float3(-dir.y * stretch, dir.x, 0.0));
                    float3 side = cross(tangent, _WorldSpaceCameraPos - world);
                    float sideLength = length(side);
                    side = sideLength > 1e-7 ? side / sideLength : right;
                    world += side * (v.a.y * ra.z * scale);
                    color = float4(rb.rgb, ra.w);
                    shape = float4(v.a.y, 0, layer, slot < 0.5 ? 1.0 : 0.0);
                }
                else if (layer < 1.5)
                {
                    // A dot of light: born near the mouth, it winds in along the wall and goes out before the throat. Each
                    // time round it starts from a new place.
                    float seedA = v.vertex.x;
                    float seedB = v.vertex.y;
                    float seedC = v.a.z;
                    float run = seedA + _Look.x * (0.18 + 0.1 * frac(seedC * 7.13));
                    float cycle = floor(run);
                    float u = run - cycle;
                    float age = u * 1.9;
                    float shrink = exp(-_Motion.x * age);
                    float recede = exp(-_Motion.y * age);
                    float reach = 0.62 + 0.72 * frac(seedC * 5.31 + cycle * 0.382);
                    float radius = _Frame.z * reach * shrink + 0.02;
                    float angle = frac(seedB + cycle * 0.61803) * 6.2831853 + _Look.y + 2.0 * age;
                    float3 local = float3(cos(angle) * radius * stretch, sin(angle) * radius + _Motion.w * (1.0 - recede),
                                          _Frame.x - 0.04 + _Motion.z * (1.0 - recede));
                    float shine = saturate(u * 7.0) * saturate((1.0 - u) * 2.2) * saturate((0.82 - u) * 4.0);
                    // One in six is chosen at a time, and the choice moves on with each treble onset.
                    float chosen = fmod(v.a.w + _Look.w * 5.0, 6.0) < 0.5 ? 1.0 : 0.0;
                    float flash = chosen * _Flash.x;
                    float3 tone = lerp(_DotDeep.rgb, _DotPale.rgb, frac(seedC * 9.7));
                    tone = lerp(tone, 1.0, flash * 0.6);
                    float size = (0.03 + 0.014 * flash) * (0.5 + 0.5 * shrink);
                    world = World(local) + (right * v.a.x + up * v.a.y) * (size * scale);
                    color = float4(tone, saturate(shine * (0.5 + 0.5 * _Look.z + flash)));
                }
                else if (layer < 2.5)
                {
                    int index = (int)(v.a.z + 0.5);
                    float4 sp = _Sprite[index];
                    world = World(sp.xyz) + (right * v.a.x + up * v.a.y) * (sp.w * scale);
                    color = _SpriteColor[index];
                    shape = float4(v.a.x, v.a.y, layer, index);
                }
                else
                {
                    // Dust: soft round points of light in the space around the funnel, drifting up and across so the
                    // sides of the picture are not empty. Each fades in and out as it goes, and they twinkle slowly.
                    float seedA = v.vertex.x;
                    float seedB = v.vertex.y;
                    float seedC = v.a.z;
                    float side = v.a.w < 18.0 ? -1.0 : 1.0;
                    float rise = frac(seedC + _Look.x * (0.012 + 0.016 * seedA));
                    float x = side * (1.1 + 1.15 * seedB) * stretch + 0.1 * sin(_Look.x * 0.23 + seedA * 40.0);
                    float y = (rise - 0.5) * 2.6 + 0.07 * sin(_Look.x * 0.31 + seedB * 37.0);
                    float z = _Frame.x + seedA * 1.9 - 0.65;
                    float twinkle = 0.55 + 0.45 * sin(_Look.x * (0.7 + 1.1 * seedB) + seedA * 50.0);
                    float envelope = sin(rise * 3.14159265);
                    float size = 0.034 + 0.05 * frac(seedA * 13.7 + seedB * 5.3);
                    float3 tone = lerp(_DotDeep.rgb, _DotPale.rgb, frac(seedA * 3.9 + seedB));
                    world = World(float3(x, y, z)) + (right * v.a.x + up * v.a.y) * (size * scale);
                    color = float4(tone, saturate(envelope * twinkle * _Flash.y));
                    shape = float4(v.a.x, v.a.y, layer, 0);
                }

                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.color = color;
                o.shape = shape;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float layer = i.shape.z;
                float3 light = i.color.rgb;
                float cover = 0;

                if (layer < 0.5)
                {
                    // A thin bright thread inside a wide soft glow: the glow of neighbouring rings runs together into
                    // a lit wall. The live ring at the mouth (kind 1) is a little wider and brighter.
                    float x2 = i.shape.x * i.shape.x;
                    float loop = i.shape.w;
                    float core = exp(-x2 * lerp(36.0, 26.0, loop));
                    float halo = exp(-x2 * lerp(4.5, 3.2, loop)) * saturate(1.0 - x2);
                    light = i.color.rgb * (1.0 + core * 0.4);
                    cover = i.color.a * (core * lerp(0.8, 0.85, loop) + halo * lerp(0.3, 0.35, loop));
                }
                else if (layer < 1.5)
                {
                    float2 p = i.shape.xy;
                    float r2 = dot(p, p);
                    float r = sqrt(r2);
                    float core = exp(-r2 * 26.0);
                    float halo = exp(-r * 4.5) * saturate(1.0 - r);
                    light = lerp(i.color.rgb, 1.0, saturate(core * 0.9));
                    cover = saturate(core * 0.9 + halo * 0.35) * i.color.a;
                }
                else if (layer < 2.5)
                {
                    float kind = i.shape.w;
                    float2 p = i.shape.xy;
                    float r2 = dot(p, p);
                    float r = sqrt(r2);
                    float3 tone = i.color.rgb;
                    if (kind < 5.5)
                    {
                        // A bead of light on the head of an arm: a white-hot point in a glow of the arm's colour.
                        float core = exp(-r2 * 55.0);
                        float mid = exp(-r2 * 12.0);
                        float halo = exp(-r * 4.5) * saturate(1.0 - r);
                        cover = saturate(core * 0.95 + mid * 0.45 + halo * 0.3);
                        light = lerp(tone, 1.0, saturate(core * 1.3)) * (0.9 + 0.5 * core);
                    }
                    else if (kind < 6.5)
                    {
                        // The throat: a point of light with a small cross of flare.
                        float core = exp(-r2 * 30.0);
                        float mid = exp(-r2 * 6.0);
                        float halo = exp(-r * 3.5) * saturate(1.0 - r);
                        float rays = (exp(-abs(p.x) * 12.0) * exp(-p.y * p.y * 30.0) + exp(-abs(p.y) * 12.0) * exp(-p.x * p.x * 30.0)) * 0.25;
                        cover = saturate(core * 0.9 + mid * 0.3 + halo * 0.2 + rays);
                        light = lerp(tone, 1.0, saturate(core * 1.2 + rays));
                    }
                    else
                    {
                        // The wide soft glow around the throat.
                        cover = (exp(-r2 * 4.0) * 0.7 + exp(-r * 2.5) * 0.3) * saturate((1.0 - r) * 2.5);
                    }

                    cover *= i.color.a;
                }
                else
                {
                    float2 p = i.shape.xy;
                    float r2 = dot(p, p);
                    float r = sqrt(r2);
                    cover = (exp(-r2 * 7.0) * 0.75 + exp(-r * 2.5) * 0.25) * saturate((1.0 - r) * 2.5) * i.color.a;
                }

                return half4(XrToneMap(light), saturate(cover));
            }
            ENDCG
        }
    }
}
