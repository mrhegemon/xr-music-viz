// Hard-Cut Burst in one additive draw call: shards of light with a hard edge and a bloom of their own, a glint at
// each tip, a polygon hub with a wide glow, a wide soft band of light where the shards stand, shock rings, the sparks
// a cut throws out, an aura behind the figure and, on a kick, an echo of the shards that swells outward and fades.
// vertex = (seed, seed, layer: 0 shard, 1 glint, 2 hub, 3 ring, 4 spark, 5 aura, 6 echo of a shard).
// uv0: shard (along, side, index, 0) | glint (corner x, corner y, index, 0) | hub (corner x, corner y, 0, 0)
//      | ring (cos, sin, side, slot) | spark (along, side, slot, seed) | aura (corner x, corner y, 0, 0)
//      | echo (along, side, index, 0).
// The mesh never changes: HardCutBurstVisual places the shards through the arrays, and a spark's flight is a
// closed form of its seeds and the age of its burst.
Shader "XrMusicViz/HardCutBurst"
{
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

            #define CUT_BLADES 48
            #define CUT_BURSTS 2
            #define CUT_RINGS 5         // the last one is the ring the shards stand on
            #define CUT_REACH 3.8       // a shard's quad reaches this many half widths to each side: room for its bloom
            #define HUB_REACH 2.8       // the hub's quad reaches this many hub radii: room for its glow

            float4 _Base[CUT_BLADES];       // xyz: foot of the shard, w: half width
            float4 _Tip[CUT_BLADES];        // xyz: point of the shard, w: brightness
            float4 _Tint[CUT_BLADES];       // rgb: colour, w: glint at the point
            float4 _Burst[CUT_BURSTS];      // age, strength, turn, 0
            float4 _Ring[CUT_RINGS];        // radius, strength, half width, 0
            float4 _Hub;                    // radius, sides, turn, brightness
            float4 _Aura;                   // radius, strength, 0, 0
            float4 _Echo;                   // scale, strength, shift back (z), 0
            float4 _ToneA;
            float4 _ToneB;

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
                float4 shape : TEXCOORD1;   // xy: coordinates in the shape, z: layer, w: hub sides, ring half width
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 World(float3 p)
            {
                return mul(unity_ObjectToWorld, float4(p, 1)).xyz;
            }

            // Sideways, as seen by the eye, for a streak running from a to b.
            float3 Across(float3 a, float3 b)
            {
                float3 side = cross(b - a, _WorldSpaceCameraPos - (a + b) * 0.5);
                return side * rsqrt(max(dot(side, side), 1e-10));
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float layer = v.vertex.z;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 right = UNITY_MATRIX_I_V._m00_m10_m20;
                float3 up = UNITY_MATRIX_I_V._m01_m11_m21;
                float3 world = 0;
                float4 color = 0;
                float4 shape = float4(v.a.x, v.a.y, layer, 0);

                if (layer < 0.5)
                {
                    int index = (int)(v.a.z + 0.5);
                    float3 foot = World(_Base[index].xyz);
                    float3 tip = World(_Tip[index].xyz);
                    world = lerp(foot, tip, v.a.x) + Across(foot, tip) * (v.a.y * _Base[index].w * CUT_REACH * scale);
                    color = float4(_Tint[index].rgb, _Tip[index].w);
                }
                else if (layer < 1.5)
                {
                    int index = (int)(v.a.z + 0.5);
                    float glint = _Tint[index].w;
                    float size = glint > 0.01 ? 0.026 + 0.05 * glint : 0.0;
                    world = World(_Tip[index].xyz) + (right * v.a.x + up * v.a.y) * (size * scale);
                    color = float4(lerp(_Tint[index].rgb, 1.0, 0.55) * (1.0 + glint), saturate(glint * 1.3));
                }
                else if (layer < 2.5)
                {
                    world = World(0) + (right * v.a.x + up * v.a.y) * (_Hub.x * HUB_REACH * scale);
                    color = float4(lerp(_ToneA.rgb, _ToneB.rgb, 0.35), _Hub.w);
                    shape = float4(v.a.x * HUB_REACH, v.a.y * HUB_REACH, layer, _Hub.y);
                }
                else if (layer < 3.5)
                {
                    int slot = (int)(v.a.w + 0.5);
                    float4 ring = _Ring[slot];
                    float radius = ring.y > 0.002 ? ring.x + v.a.z * ring.z : 0.0;
                    world = World(float3(v.a.x * radius, v.a.y * radius, 0.03));
                    // A shock ring runs hot and a little pale; the ring the shards stand on keeps both colours.
                    float standing = slot >= CUT_RINGS - 1 ? 1.0 : 0.0;
                    float3 tone = lerp(_ToneB.rgb, lerp(_ToneA.rgb, _ToneB.rgb, 0.5), standing);
                    color = float4(lerp(tone, 1.0, 0.12 * ring.y * (1.0 - standing)) * (1.0 + 0.6 * ring.y * (1.0 - standing)), ring.y);
                    shape = float4(v.a.z, standing, layer, ring.z);
                }
                else if (layer < 4.5)
                {
                    float4 burst = _Burst[(int)(v.a.z + 0.5)];
                    float seed = v.a.w;
                    float angle = v.vertex.x * 6.2831853 + burst.z;
                    float3 way = normalize(float3(cos(angle), sin(angle), (v.vertex.y - 0.5) * 0.9));
                    // Every spark is fast enough to be past the inner wheel before it fades.
                    float speed = 1.8 + 2.9 * seed;
                    float life = 0.55 + 0.85 * frac(seed * 7.31 + v.vertex.y);
                    float age = burst.x;
                    float alive = age < life && burst.y > 0.002 ? 1.0 : 0.0;

                    // Under drag a spark covers speed / drag in all, most of it at once.
                    float reach = 0.2 + speed / 3.2 * (1.0 - exp(-3.2 * age));
                    float before = 0.2 + speed / 3.2 * (1.0 - exp(-3.2 * max(age - 0.085, 0.0)));
                    float width = 0.0105 * (1.0 - 0.55 * saturate(age / life)) * alive;
                    float3 head = World(way * reach);
                    float3 tail = World(way * min(before, reach - 0.03));
                    world = alive > 0.5 ? lerp(tail, head, v.a.x) + Across(tail, head) * (v.a.y * width * scale) : head;

                    float young = saturate(1.0 - age / life);
                    float3 tone = v.vertex.y > 0.5 ? _ToneA.rgb : _ToneB.rgb;
                    color = float4(lerp(tone, 1.0, 0.2 * young * young) * (1.0 + 0.6 * young),
                                   burst.y * saturate(young * 2.2) * alive);
                }
                else if (layer < 5.5)
                {
                    // The aura: one soft disc of the two colours behind the figure, so it has light around it.
                    world = _Aura.y > 0.004 ? World(0) + (right * v.a.x + up * v.a.y) * (_Aura.x * scale) : World(0);
                    color = float4(lerp(_ToneA.rgb, _ToneB.rgb, 0.45), _Aura.y);
                }
                else
                {
                    // The echo of a shard: the same shard, pushed out and back, fainter. It is drawn as a shard.
                    int index = (int)(v.a.z + 0.5);
                    float3 push = float3(0, 0, _Echo.z);
                    float3 foot = World(_Base[index].xyz * _Echo.x + push);
                    float3 tip = World(_Tip[index].xyz * _Echo.x + push);
                    float on = _Echo.y > 0.03 ? 1.0 : 0.0;
                    world = on > 0.5
                        ? lerp(foot, tip, v.a.x) + Across(foot, tip) * (v.a.y * _Base[index].w * _Echo.x * CUT_REACH * scale)
                        : World(0);
                    // A more saturated colour than the shard itself, so the after-image glows instead of greying.
                    color = float4(pow(max(_Tint[index].rgb, 0.0), 1.4), _Tip[index].w * _Echo.y);
                    shape = float4(v.a.x, v.a.y, 0, 0);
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
                    // A shard: narrow foot, broad shoulder, long taper to a point. Across is in half widths, and the
                    // quad reaches CUT_REACH of them, so there is room outside the edge for the bloom.
                    float t = i.shape.x;
                    float s = i.shape.y * CUT_REACH;
                    float wide = t < 0.24 ? lerp(0.45, 1.0, saturate(t / 0.24)) : saturate((1.0 - t) / 0.76);
                    float d = abs(s) - wide;                       // below zero inside the edge
                    float soft = max(fwidth(s), 1e-4);
                    float footSoft = max(fwidth(t), 1e-4);
                    float solid = saturate(0.5 - d / soft) * saturate(t / footSoft + 0.5) * saturate((1.0 - t) / footSoft + 0.5);
                    float edge = saturate(abs(s) / max(wide, 0.12));
                    float tube = 1.0 - edge * edge;                // 1 down the middle, 0 at the edge
                    float along = 1.0 - t;
                    float rim = exp(-d * d * 30.0) * saturate(t * 18.0) * saturate((1.02 - t) * 14.0);
                    // A narrow hot ridge down the middle: the one place the colour is allowed to run toward white.
                    float spine = exp(-s * s * 34.0) * solid * (0.4 + 0.6 * along);
                    // The shard's own bloom, in its own colour: wide and faint, so neighbouring shards share it.
                    float bloom = exp(-max(d, 0.0) * 0.8) * smoothstep(-0.1, 0.12, t) * (1.0 - smoothstep(0.86, 1.1, t))
                                * saturate((CUT_REACH - abs(s)) * 0.7);

                    float bright = i.color.a;
                    float gain = min(bright, 1.2);
                    // A saturated body that deepens toward its edge, a lit rim, and a hot ridge: a tube of neon, not paper.
                    float3 tone = i.color.rgb;
                    float3 deep = lerp(tone, tone * tone, 0.7);
                    float3 hot = lerp(tone, 1.0, 0.35);
                    float3 body = lerp(deep, tone, tube);
                    light = lerp(body, hot, saturate(rim * 0.6)) * (0.95 + 0.3 * bright)
                          + lerp(tone, 1.0, 0.5) * (spine * 0.69);
                    cover = saturate((solid * (0.30 + 0.46 * tube) + rim * 0.55 + spine * 0.45 + bloom * 0.30) * gain);
                }
                else if (layer < 1.5)
                {
                    float2 uv = i.shape.xy;
                    float r2 = dot(uv, uv);
                    float rays = exp(-abs(uv.x) * 16.0) * exp(-uv.y * uv.y * 3.5) + exp(-abs(uv.y) * 16.0) * exp(-uv.x * uv.x * 3.5);
                    cover = saturate((exp(-r2 * 14.0) + rays * 0.55) * saturate((1.0 - r2) * 3.0)) * i.color.a;
                }
                else if (layer < 2.5)
                {
                    // A polygon with as many sides as the formation: 1 on its edge.
                    float2 p = i.shape.xy;
                    float sector = 6.2831853 / max(i.shape.w, 3.0);
                    float angle = atan2(p.y, p.x + 1e-6) + _Hub.z;   // atan2(0, 0) is undefined on some GPUs
                    angle -= sector * floor(angle / sector) + sector * 0.5;
                    float reach = length(p);
                    float d = reach * cos(angle) / cos(sector * 0.5);
                    float soft = max(fwidth(d), 1e-4);
                    float edge = exp(-(d - 1.0) * (d - 1.0) * 90.0);
                    float inner = exp(-(d - 0.62) * (d - 0.62) * 260.0) * 0.55;
                    float body = saturate(0.5 - (d - 1.0) / soft) * 0.14;
                    float heart = exp(-d * d * 7.0);
                    float halo = exp(-max(d - 1.0, 0.0) * 2.1) * 0.32 * saturate((HUB_REACH - reach) * 1.2);
                    float bright = i.color.a;
                    light = i.color.rgb * (0.7 + 1.1 * bright) + heart * bright * 0.7;
                    cover = saturate(edge * 0.9 + inner + body + heart * (0.25 + 0.6 * bright) + halo * (0.5 + bright));
                }
                else if (layer < 3.5)
                {
                    // A shock ring is a crisp band with a bright core. The ring the shards stand on is a fine line of
                    // light in a wide soft band: the line keeps its thickness (about 8 mm) however wide the band is.
                    float x = i.shape.x;
                    float lineK = i.shape.w * i.shape.w * 13800.0;     // 1 / 0.0085^2
                    float shock = saturate(1.0 - x * x) * 0.55 + exp(-x * x * 14.0) * 0.4;
                    float fine = exp(-x * x * lineK) * 0.85 + exp(-x * x * 4.0) * 0.3 * saturate(1.0 - x * x);
                    cover = lerp(shock, fine, i.shape.y) * i.color.a;
                }
                else if (layer < 4.5)
                {
                    float across = i.shape.y;
                    float along = saturate(i.shape.x);
                    cover = saturate(1.0 - across * across) * (0.12 + 0.88 * along * along) * i.color.a;
                }
                else
                {
                    // Soft disc: a bright middle that fades well inside the quad, so there is no edge to see.
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float r = sqrt(r2);
                    float fall = exp(-r2 * 5.0) * 0.75 + exp(-r * 3.0) * 0.25;
                    cover = fall * saturate((1.0 - r) * 3.0) * i.color.a;
                }

                return half4(XrToneMap(light), saturate(cover));
            }
            ENDCG
        }
    }
}
