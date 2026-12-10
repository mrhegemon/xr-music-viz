// Arc Lattice: the whole lantern is drawn from one static mesh, and the weave is worked out here. A vertex only
// says what it is (a point of an arc, of a ring or a rib, of a spark, or a light) and where it sits on the
// lantern; the spectrum, the packets of light, the palette and the sparks arrive as a few uniforms, so the CPU
// writes a handful of vectors a frame instead of 4,000 vertices.
//
// Vertex layout (ArcLatticeVisual builds it once):
//   vertex.xyz = parameters a, b, c        uv0 = (corner x, corner y, primitive, role)        uv1 = parameters d, e, f, g
// primitive: 0 strand (corner x is the side, -1 or 1), 1 soft dot, 2 four-pointed glint, 3 broad body of light.
// role, and what a, b, c, d, e, f mean for it:
//   0 arc      a angle at the top, b twist, c position along 0..1, d and e the neighbours along it, f family 0 or 1
//   1 ring     a slot (0 top, 1 top edge, 2 lower, 3 lower edge), b angle
//   2 rib      a 0 cap or 1 keel, b angle of its foot, c position along it
//   3 spark    a which spark, b point of its polyline, d 0 for its core or 1 for the glow round it
//   4 knot     a angle, b position along the arcs, c phase of its twinkle
//   5 top bead a angle, b which bead
//   6 low bead a angle
//   7 slot     a slot (apex, finial glow, finial, body)
// Additive, with the coverage kept in alpha, so it glows on black and still reads over passthrough.
Shader "XrMusicViz/ArcLattice"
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

            #define LATTICE_PI 3.14159265
            #define LATTICE_TURN 6.28318530
            #define TOP_RADIUS 0.7
            #define TOP_Y 0.56
            #define FAR_FADE 0.46
            #define STRAND_GROW 2.0
            #define STRAND_CORE 9.0
            #define STRAND_SURROUND 0.42
            #define STRAND_SOFT 1.1
            #define DOT_CORE 9.0
            #define DOT_SURROUND 0.3

            float4 _Yaw;               // x: sin, y: cos of the turn of the lantern
            float4 _Shape;             // x: push of the belly, y: radius of the lower ring, z: its height, w: how quiet it is 0..1
            float4 _Mood;              // x: time (wraps), y: sparkle of the knots, z: gain of the strands, w: phase of the calm ripple
            float4 _Spectrum[7];       // 25 levels of the music, lowest note first, four to a vector
            float4 _Packet[4];         // x: where the head is along the arcs, y: its power
            float4 _Ramp[13];          // the palette as linear light, t = 0 to 1
            float4 _Charge[4];         // glow of the 16 beads on the top ring, lit by sparks
            float4 _Spark[5];          // x, y: angles it joins, z: strength, w: unused
            float4 _Slot[13];          // x: radius, y: height, z: half width or size
            float4 _SlotColor[13];     // rgb: linear colour, a: strength

            struct appdata
            {
                float4 vertex : POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float3 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Yawed(float3 p)
            {
                return float3(p.x * _Yaw.y + p.z * _Yaw.x, p.y, p.z * _Yaw.y - p.x * _Yaw.x);
            }

            // Four to a vector; the position is a whole number from 0 to 24.
            float LevelAt(float whole)
            {
                float4 v = _Spectrum[(int)(whole * 0.25)];
                float k = whole - 4.0 * floor(whole * 0.25);
                return k < 0.5 ? v.x : (k < 1.5 ? v.y : (k < 2.5 ? v.z : v.w));
            }

            // The spectrum wrapped twice round the lantern and mirrored, so every side has lows and highs.
            float Spectrum(float angle)
            {
                float turn = frac(angle * (1.0 / LATTICE_TURN));
                float mirrored = abs(frac(turn * 2.0) * 2.0 - 1.0);
                float x = mirrored * 24.0;
                float whole = min(floor(x), 23.0);
                float music = lerp(LevelAt(whole), LevelAt(whole + 1.0), x - whole);
                float calm = 0.46 + 0.2 * sin(angle * 2.0 - _Mood.w);
                return lerp(music, calm, _Shape.w);
            }

            // A point of the woven surface: its radius depends only on height and heading, so the arcs weld where they cross.
            float3 Weave(float angle, float u, out float level)
            {
                level = Spectrum(angle);
                float belly = sin(u * LATTICE_PI);
                float radius = lerp(TOP_RADIUS, _Shape.y, u) + (_Shape.x + 0.38 * level) * belly;
                float s, c;
                sincos(angle, s, c);
                return float3(s * radius, lerp(TOP_Y, _Shape.z, u), c * radius);
            }

            // Bright packets that run down the arcs with a sharp head and a long tail.
            float Packets(float u)
            {
                float glow = 0.0;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float d = u - _Packet[i].x;
                    d /= d < 0.0 ? 0.24 : 0.06;
                    glow += _Packet[i].y * exp(-d * d);
                }

                return min(1.3, glow);
            }

            float3 Ramp(float t)
            {
                float x = saturate(t) * 12.0;
                float whole = min(floor(x), 11.0);
                return lerp(_Ramp[(int)whole].rgb, _Ramp[(int)whole + 1].rgb, x - whole);
            }

            float BeadCharge(float which)
            {
                float4 v = _Charge[(int)(which * 0.25)];
                float k = which - 4.0 * floor(which * 0.25);
                return k < 0.5 ? v.x : (k < 1.5 ? v.y : (k < 2.5 ? v.z : v.w));
            }

            // Jagged, and redrawn about fourteen times a second.
            float3 SparkJitter(float spark, float index)
            {
                float tick = fmod(floor(_Mood.x * 14.2857), 61.0);
                float3 seed = float3(spark * 17.0 + index * 3.1 + 1.0, index * 5.7 + spark * 2.3 + 2.0, spark * 7.9 + index * 1.7 + 3.0)
                            + tick * float3(0.731, 1.137, 0.529);
                float3 r = frac(sin(seed * float3(12.9898, 78.233, 37.719)) * 43758.5453);
                return (r - float3(0.5, 0.4, 0.5)) * 0.11;
            }

            float3 SparkPoint(float spark, float index, float3 from, float3 to)
            {
                float s = index / 13.0;
                float lift = 4.0 * s * (1.0 - s);
                float3 at = lerp(from, to, s);
                at.y += 0.09 * lift;
                return at + SparkJitter(spark, index) * min(1.0, lift * 2.5);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 a = v.vertex.xyz;
                float primitive = v.uv0.z;
                float role = v.uv0.w;
                float3 centre = float3(0, 0, 0);
                float3 tangent = float3(0, 1, 0);
                float3 rgb = float3(1, 1, 1);
                float strength = 0.0;
                float width = 0.0;
                float level = 0.0;
                float other = 0.0;

                if (role < 0.5)
                {
                    // An arc of one of the two families, twisting one way or the other.
                    float angle = a.x + a.y * a.z;
                    centre = Weave(angle, a.z, level);
                    float3 before = Weave(a.x + a.y * v.uv1.x, v.uv1.x, other);
                    float3 after = Weave(a.x + a.y * v.uv1.y, v.uv1.y, other);
                    tangent = after - before;
                    float glow = Packets(a.z);
                    // Treble colours at the top running down to bass colours, the two families a step apart.
                    float3 tint = Ramp(v.uv1.z < 0.5 ? lerp(1.0, 0.2, a.z) : lerp(0.72, 0.0, a.z));
                    rgb = lerp(tint, float3(1, 1, 1), min(0.3, 0.2 * glow));
                    strength = (0.34 + 0.46 * level + glow) * _Mood.z;
                    width = 0.0095 + 0.005 * level + 0.012 * glow;
                }
                else if (role < 1.5)
                {
                    int slot = (int)(a.x + 0.5);
                    float4 shape = _Slot[slot];
                    float4 paint = _SlotColor[slot];
                    float s, c;
                    sincos(a.y, s, c);
                    centre = float3(s * shape.x, shape.y, c * shape.x);
                    tangent = float3(c, 0, -s);
                    rgb = paint.rgb;
                    strength = paint.a;
                    width = shape.z;
                }
                else if (role < 2.5)
                {
                    // A curved rib of the cap or of the keel, bowed up or down.
                    bool keel = a.x > 0.5;
                    float radius = keel ? _Slot[2].x : TOP_RADIUS;
                    float y = keel ? _Slot[2].y : TOP_Y;
                    float s, c;
                    sincos(a.y, s, c);
                    float3 foot = float3(s * radius, y, c * radius);
                    float3 tip = float3(0, keel ? _Slot[2].y - 0.27 : TOP_Y + 0.31, 0);
                    float bow = keel ? -0.07 : 0.085;
                    centre = lerp(foot, tip, a.z);
                    centre.y += bow * 4.0 * a.z * (1.0 - a.z);
                    tangent = tip - foot + float3(0, bow * 4.0 * (1.0 - 2.0 * a.z), 0);
                    float4 paint = _SlotColor[keel ? 5 : 4];
                    rgb = paint.rgb;
                    strength = paint.a;
                    width = 0.006;
                }
                else if (role < 3.5)
                {
                    // Treble: a jagged bolt that leaps across the mouth from bead to bead.
                    float4 spark = _Spark[(int)(a.x + 0.5)];
                    float sa, ca, sb, cb;
                    sincos(spark.x, sa, ca);
                    sincos(spark.y, sb, cb);
                    float3 from = float3(sa * TOP_RADIUS, TOP_Y, ca * TOP_RADIUS);
                    float3 to = float3(sb * TOP_RADIUS, TOP_Y, cb * TOP_RADIUS);
                    centre = SparkPoint(a.x, a.y, from, to);
                    tangent = SparkPoint(a.x, min(a.y + 1.0, 13.0), from, to) - SparkPoint(a.x, max(a.y - 1.0, 0.0), from, to);
                    // Each bolt is two strands: a thin white-hot core, and a wider, fainter cyan glow around it.
                    float aura = v.uv1.x;
                    rgb = lerp(_SlotColor[12].rgb, _SlotColor[6].rgb, aura);
                    strength = spark.z * lerp(1.0, 0.34, aura);
                    width = spark.z > 0.0 ? _Slot[12].z * lerp(1.0, 3.6, aura) : 0.0;
                }
                else if (role < 4.5)
                {
                    // A knot where the two families cross, twinkling now and then.
                    centre = Weave(a.x, a.y, level);
                    float glow = Packets(a.y);
                    float wink = max(0.0, sin(_Mood.x * (1.7 + 2.4 * a.z) + a.z * 73.0));
                    wink *= wink;
                    wink *= wink;
                    wink *= wink;
                    wink *= _Mood.y;
                    float3 tint = Ramp(lerp(1.0, 0.2, a.y));
                    rgb = lerp(tint, float3(1, 1, 1), min(0.75, 0.25 + 0.4 * wink + 0.3 * glow));
                    strength = 0.5 + 0.35 * level + 0.7 * glow + 0.5 * wink;
                    width = 0.015 + 0.024 * glow + 0.022 * wink;
                }
                else if (role < 5.5)
                {
                    // A bead on the top ring; a spark that touches it lights it.
                    level = Spectrum(a.x);
                    float charge = BeadCharge(a.y);
                    float s, c;
                    sincos(a.x, s, c);
                    centre = float3(s * TOP_RADIUS, TOP_Y, c * TOP_RADIUS);
                    rgb = lerp(_SlotColor[6].rgb, float3(1, 1, 1), 0.25 + 0.5 * charge);
                    strength = 0.65 + 0.45 * level + 0.6 * charge;
                    width = 0.034 + 0.034 * level + 0.04 * charge;
                }
                else if (role < 6.5)
                {
                    // The lower beads sit where the twisted arcs arrive.
                    float s, c;
                    sincos(a.x, s, c);
                    centre = float3(s * _Slot[2].x, _Slot[2].y, c * _Slot[2].x);
                    rgb = _SlotColor[7].rgb;
                    strength = _SlotColor[7].a;
                    width = _Slot[7].z;
                }
                else
                {
                    int slot = (int)(a.x + 0.5);
                    centre = float3(0, _Slot[slot].y, 0);
                    rgb = _SlotColor[slot].rgb;
                    strength = _SlotColor[slot].a;
                    width = _Slot[slot].z;
                }

                centre = Yawed(centre);
                tangent = Yawed(tangent);

                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 world = mul(unity_ObjectToWorld, float4(centre, 1)).xyz;
                float3 toEye = _WorldSpaceCameraPos - world;

                // The side of the lantern away from the viewer is dimmed, which gives the wire depth.
                float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float3 ahead = _WorldSpaceCameraPos - origin;
                float facing = dot(world - origin, ahead * rsqrt(max(dot(ahead, ahead), 1e-6)));
                float nearness = primitive > 2.5
                    ? 1.0
                    : lerp(FAR_FADE, 1.0, saturate(0.5 + 0.75 * facing / max(TOP_RADIUS * scale, 1e-4)));
                o.color = float4(rgb, strength * nearness);

                // Nothing is drawn thinner than about a pixel: widen it and dim it instead, so it never sparkles.
                float size = width * scale;
                float least = length(toEye) * 1.6 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float wide = size > 0.0 ? max(size, least) : 0.0;
                float thin = size > 0.0 ? size / wide : 0.0;
                if (primitive < 0.5)
                {
                    float3 tangentWorld = mul((float3x3)unity_ObjectToWorld, tangent);
                    float3 across = cross(tangentWorld, toEye);
                    across *= rsqrt(max(dot(across, across), 1e-16));
                    world += across * (v.uv0.x * wide * STRAND_GROW);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                    o.color.a *= thin;
                    o.uv = float3(v.uv0.x * STRAND_GROW, 0, 0);
                    return o;
                }

                float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                viewPos.xy += v.uv0.xy * wide;
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                o.color.a *= thin * thin;
                o.uv = float3(v.uv0.xy, primitive);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv.xy, i.uv.xy);
                float primitive = i.uv.z;
                if (primitive < 0.5)
                {
                    // A line of light: a bright core and a soft surround that spills past it.
                    half edge = saturate((STRAND_GROW * STRAND_GROW - r2) * (3.0 / (STRAND_GROW * STRAND_GROW)));
                    half core = exp(-r2 * STRAND_CORE);
                    half shape = core + STRAND_SURROUND * exp(-r2 * STRAND_SOFT);
                    half3 light = i.color.rgb * (1.0 + 0.4 * core);
                    light = lerp(light, half3(1, 1, 1), 0.18 * core * core * saturate(i.color.a));
                    return half4(XrToneMap(light), saturate(i.color.a * shape * edge));
                }

                if (primitive > 2.5)
                {
                    // The broad body of light the wire hangs in.
                    half body = exp(-r2 * 2.8) * saturate((1.0 - r2) * 3.0);
                    return half4(XrToneMap(i.color.rgb), saturate(i.color.a * body));
                }

                half edge = saturate((1.0 - r2) * 3.0);
                half core = exp(-r2 * DOT_CORE);
                half shape = core + DOT_SURROUND * exp(-r2 * 3.0);
                if (primitive > 1.5)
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
