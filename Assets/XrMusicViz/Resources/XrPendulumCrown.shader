// Pendulum Crown: the whole piece is one static mesh (see PendulumCrownVisual.cs), moved here from uniform arrays.
// uv0 = (along or corner x, across or corner y, kind, index), uv1.x = half width, uv1.y = a spline step;
// vertex = a fixed anchor (the pivot of a rod or trail, a point of the crown), normal = the reach of a trail.
// Kinds (the same numbers as in the C# file):
//   0 crown frame   1 rod   2 hem thread through the beads   3 comet trail      (strokes)
//   4 bead   5 jewel on the crown   6 spark                                       (sprites)
//   7 veil hung between the pivots and the hem
Shader "XrMusicViz/PendulumCrown"
{
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend One OneMinusSrcAlpha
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
            #include "XrHangingLight.cginc"

            #define PENDULUMS 24
            #define SPARKS 32
            #define SWING_LIMIT 0.55
            #define TWO_PI 6.2831853

            #define K_FRAME 0
            #define K_ROD 1
            #define K_HEM 2
            #define K_TRAIL 3
            #define K_BEAD 4
            #define K_JEWEL 5
            #define K_SPARK 6
            #define K_VEIL 7

            float4 _Bob[25];            // xyz: where the bead hangs (crown space), w: its radius. [24] is the jewel at the top
            float4 _Hue[25];            // rgb: linear colour, w: flash
            float4 _Live[25];           // x: level, y: angle of the rod, z: swing before the soft limit, w: its speed
            float4 _Spark[SPARKS];      // xyz: where, w: half size
            float4 _SparkTint[SPARKS];  // rgb: linear colour, a: strength
            float4 _Run;                // x: where the light running round the crown is (0..1), y: its power, z: shine, w: kick flash
            float4 _Gold;               // rgb: linear colour of the arches and points
            float4 _Band;               // rgb: linear colour of the two bands
            float4 _Rod;                // x: head of the light running down the rods, y: its strength, z: brightness of a rod
            float4 _Look;               // x: strength of the veil, y: seconds of a trail, z: thinnest stroke in pixels (half width), w: dimming of the far side
            float4 _Turn;               // x: sine and y: cosine of the slow turn of the whole crown about its axis

            float Soft(float swing)
            {
                float over = swing * (1.0 / SWING_LIMIT);
                float o2 = over * over;
                return swing * rsqrt(sqrt(1.0 + o2 * o2));
            }

            // The crown sways about its axis. It is turned here, not by its transform, so its bounds stay tight.
            float3 Turn(float3 p)
            {
                return float3(_Turn.y * p.x + _Turn.x * p.z, p.y, -_Turn.x * p.x + _Turn.y * p.z);
            }

            GlowV2F vert (GlowAppdata v)
            {
                GlowV2F o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(GlowV2F, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int kind = (int)(v.uv0.z + 0.5);
                int idx = (int)(v.uv0.w + 0.5);
                float scale = GlowScale();
                float across = v.uv0.y * 2.0 - 1.0;
                float3 anchor = v.vertex.xyz;
                float3 along = v.normal;
                float halfWidth = v.uv1.x;
                float4 col = float4(0.0, 0.0, 0.0, 0.0);
                float4 shape = float4(v.uv0.y, v.uv0.x, v.uv0.z, 0.45);
                float4 aux = float4(0.0, 0.0, 0.0, 0.0);
                float spriteSize = 0.0;

                if (kind == K_FRAME)
                {
                    float3 baseColor = idx < 2 ? _Band.rgb : _Gold.rgb;
                    float shine = idx >= 3 ? 0.75 * _Run.z : _Run.z;
                    float flash = idx == 0 ? 0.5 * _Run.w : 0.0;
                    col = float4(baseColor * GlowGamma(shine + flash), idx >= 3 ? 0.8 : 0.95);
                    aux = float4(lerp(baseColor, float3(1.0, 1.0, 1.0), 0.4), idx < 3 ? 1.0 : 0.0);
                }
                else if (kind == K_ROD)
                {
                    // From the pivot to just inside the bead, so the bead's soft edge never shows a gap.
                    float q = v.uv0.x;
                    float3 pivot = v.vertex.xyz;
                    float3 bob = _Bob[idx].xyz;
                    float3 hue = _Hue[idx].rgb;
                    float span = max(distance(bob, pivot), 1e-3);
                    float stop = saturate(1.0 - 0.7 * _Bob[idx].w / span);
                    anchor = lerp(pivot, bob, q * stop);
                    along = bob - pivot;
                    col = float4(hue * GlowGamma(_Rod.z + 0.2 * _Hue[idx].w + 0.3 * _Live[idx].x), 0.92 * (0.45 + 0.55 * q));
                    aux = float4(lerp(hue, float3(1.0, 1.0, 1.0), 0.4), 1.0);
                }
                else if (kind == K_HEM || kind == K_VEIL)
                {
                    float s = v.uv1.y;
                    int i1 = idx;
                    int i0 = idx == 0 ? PENDULUMS - 1 : idx - 1;
                    int i2 = idx + 1 >= PENDULUMS ? idx + 1 - PENDULUMS : idx + 1;
                    int i3 = i2 + 1 >= PENDULUMS ? i2 + 1 - PENDULUMS : i2 + 1;
                    float3 p0 = _Bob[i0].xyz;
                    float3 p1 = _Bob[i1].xyz;
                    float3 p2 = _Bob[i2].xyz;
                    float3 p3 = _Bob[i3].xyz;
                    float3 edge = GlowCatmullRom(p0, p1, p2, p3, s);
                    float3 hue = lerp(_Hue[i1].rgb, _Hue[i2].rgb, s);
                    float flash = lerp(_Hue[i1].w, _Hue[i2].w, s);
                    float level = lerp(_Live[i1].x, _Live[i2].x, s);
                    if (kind == K_HEM)
                    {
                        // Brighter where the beads are swung out, so the wave shows as light running round the thread.
                        float crest = saturate(0.5 + 1.1 * lerp(_Live[i1].y, _Live[i2].y, s));
                        anchor = edge;
                        along = GlowCatmullRomTangent(p0, p1, p2, p3, s);
                        halfWidth *= 0.8 + 0.45 * crest;
                        col = float4(hue * GlowGamma((0.9 + 0.5 * flash) * (0.7 + 0.5 * crest)), saturate(0.5 + 0.4 * level + 0.2 * flash));
                        shape.w = 0.6;
                    }
                    else
                    {
                        // uv0.y is how far down the skirt this vertex is: 0 at the crown, 1 at the hem.
                        anchor = lerp(v.vertex.xyz, edge, v.uv0.y);
                        col = float4(hue * ((0.13 + 0.25 * level + 0.3 * flash) * _Look.x), _Look.x);
                    }
                }
                else if (kind == K_TRAIL)
                {
                    // Where the bead was a moment ago: the swing is a spring, so it has an exact way back in time.
                    float u = v.uv0.x;
                    float age = (1.0 - u) * _Look.y;
                    float4 live = _Live[idx];
                    int pair = min(idx, PENDULUMS - idx);
                    float omega = TWO_PI * (20.0 + pair) / 30.0;
                    float swing = live.z * cos(omega * age) - (live.w / omega) * sin(omega * age);
                    float theta = Soft(swing) + (live.y - Soft(live.z));
                    float3 reach = v.normal;
                    float len = length(reach);
                    float3 hue = _Hue[idx].rgb;
                    anchor = v.vertex.xyz + reach * sin(theta) + float3(0.0, -len * cos(theta), 0.0);
                    along = reach * cos(theta) + float3(0.0, len * sin(theta), 0.0);
                    halfWidth *= 0.3 + 0.7 * u;
                    col = float4(hue * GlowGamma(0.7 + 0.4 * live.x + 0.4 * _Hue[idx].w), u * u * (0.62 + 0.3 * live.x));
                    shape.w = 0.3;
                }
                else if (kind == K_BEAD)
                {
                    float4 bob = _Bob[idx];
                    float4 hue = _Hue[idx];
                    float level = _Live[idx].x;
                    float grow = 3.4 + 0.9 * hue.w;
                    anchor = bob.xyz;
                    spriteSize = bob.w * grow;
                    col = float4(hue.rgb * GlowGamma(0.78 + 0.5 * level + 0.55 * hue.w), 1.0);
                    shape.w = 1.0 / grow;
                    aux = float4(0.5 + 0.5 * hue.w + 0.2 * level, 0.8, 0.45 + 0.3 * level + 0.4 * hue.w, 0.0);
                }
                else if (kind == K_JEWEL)
                {
                    // A point of the crown. The light that runs round it flares each one as it passes.
                    float turn = (idx + 0.5) / PENDULUMS;
                    float boost = _Run.y * GlowBell(frac(turn - _Run.x + 0.5) - 0.5, 0.045);
                    spriteSize = 0.05 + 0.035 * boost;
                    col = float4(lerp(_Gold.rgb, float3(1.0, 1.0, 1.0), 0.3) * GlowGamma(0.9 + 0.6 * boost), 1.0);
                    shape.w = (0.012 + 0.008 * boost) / spriteSize;
                    aux = float4(0.3 + 0.7 * boost, 0.8, 0.6 + 0.3 * boost, 0.0);
                }
                else if (kind == K_SPARK)
                {
                    float4 spark = _Spark[idx];
                    anchor = spark.xyz;
                    spriteSize = spark.w;
                    col = float4(_SparkTint[idx].rgb, 1.0);
                    shape.w = 0.0;
                    aux = float4(0.9, 0.0, _SparkTint[idx].a, 0.0);
                }

                anchor = Turn(anchor);
                along = Turn(along);
                float3 world = mul(unity_ObjectToWorld, float4(anchor, 1.0)).xyz;

                // The far side of the crown is a little dimmer than the near side, so the ring has depth.
                float3 middle = mul(unity_ObjectToWorld, float4(0.0, 0.2, 0.0, 1.0)).xyz;
                float behind = GlowBehind(world, middle, scale);
                col.rgb *= lerp(1.0, _Look.w, saturate(0.5 + 0.5 * behind));

                if (kind >= K_BEAD && kind <= K_SPARK)
                {
                    shape.xy = v.uv0.xy;
                    o.pos = GlowSpriteClip(world, v.uv0.xy, spriteSize * scale);
                }
                else if (kind == K_VEIL)
                {
                    o.pos = UnityWorldToClipPos(world);
                }
                else
                {
                    float cover;
                    float3 tangentWorld = mul((float3x3)unity_ObjectToWorld, along);
                    float3 edgeWorld = GlowRibbonPoint(world, tangentWorld, halfWidth * scale, across, _Look.z, cover);
                    o.pos = UnityWorldToClipPos(edgeWorld);
                    col.a *= lerp(1.0, cover, 0.6);
                }

                o.col = col;
                o.shape = shape;
                o.aux = aux;
                return o;
            }

            half4 frag (GlowV2F i) : SV_Target
            {
                int kind = (int)(i.shape.z + 0.5);

                // Taken before any branch so every pixel of a quad takes part in it.
                float2 corner = i.shape.xy * 2.0 - 1.0;
                float fw = fwidth(length(corner));

                if (kind <= K_TRAIL)
                {
                    float4 col = i.col;
                    float along = i.shape.y;
                    if (kind == K_FRAME)
                    {
                        col.rgb += i.aux.xyz * (i.aux.w * _Run.y * GlowBell(frac(along - _Run.x + 0.5) - 0.5, 0.07));
                    }
                    else if (kind == K_ROD)
                    {
                        col.rgb += i.aux.xyz * (_Rod.y * GlowBell(along - _Rod.x, 0.16));
                    }

                    float occlude = kind == K_FRAME ? 0.85 : (kind == K_ROD ? 0.75 : (kind == K_HEM ? 0.55 : 0.3));
                    return GlowStrokeFrag(col, i.shape.x, i.shape.w, occlude);
                }

                if (kind <= K_SPARK)
                {
                    return GlowSpriteFrag(i.col, i.shape.xy, i.shape.w, i.aux.x, i.aux.y, i.aux.z, fw);
                }

                float down = saturate(i.shape.x);
                float fade = down * sqrt(down);
                return half4(i.col.rgb * fade, fade * 0.12 * i.col.a);
            }
            ENDCG
        }
    }
}
