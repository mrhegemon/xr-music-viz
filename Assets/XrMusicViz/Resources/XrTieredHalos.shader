// Tiered Halos. The whole chandelier is one static mesh that this vertex shader bends: the CPU sends a few
// dozen numbers a frame (each tier's radius, height, flash, level, tint and spin, the spectrum, the clocks) and
// rewrites only the central stem, so nothing else is rebuilt or uploaded per frame.
// Every vertex says what it is in uv1 = (family, tier, turn, step):
//   0 rim strand      1 veil sheet (step = row)   2 crystal thread (step = end)   3 crystal drop
//   4 swag strand (tier = lower tier, turn = swag, step = point)   5 swag bead   9 stem, chains, crown, finial
// and uv0 = (profile x, profile y, phase of a winking light or the width of a stem strand, kind: 0 strand,
// 1 dot, 2 glint, 3 sheet). Light is additive with the coverage kept in alpha, like XrRingLight (which this
// replaces for this one visual), so it glows on black and still reads over passthrough. The side of the
// chandelier away from the viewer is dimmed, which gives the wire rings depth.
Shader "XrMusicViz/TieredHalos"
{
    Properties
    {
        _Core ("Core sharpness", Range(2, 40)) = 9
        _Surround ("Soft surround", Range(0, 1)) = 0.3
        _FarFade ("Brightness of the far side", Range(0, 1)) = 0.5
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

            #define TH_TIERS 7
            #define TH_BANDS 48
            #define TH_TURN 6.2831853

            half _Core;
            half _Surround;
            half _FarFade;
            float _FarRadius;
            float4 _Pose;

            float4 _ThTier[TH_TIERS * 3]; // per tier: (radius, height, flash, level), (linear tint rgb, spin), (splay)
            float4 _ThBands[TH_BANDS];    // x: the spectrum, eased
            float4 _ThClock;              // time, ripple phase, ripple depth, quiet
            float4 _ThMood;               // bass, fringe sparkle, swag sparkle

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
                float4 slot : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float3 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // One light before it is turned into a quad: where it is, which way a strand runs, its colour with
            // the strength of the light in alpha, and its half width (strand) or radius (dot).
            struct Piece
            {
                float3 position;
                float3 tangent;
                float4 color;
                float size;
            };

            // The spectrum read at a continuous position (0 = lowest band, 1 = highest).
            float BandAt(float position)
            {
                float x = saturate(position) * (TH_BANDS - 1);
                int i = (int)x;
                int j = min(i + 1, TH_BANDS - 1);
                return lerp(_ThBands[i].x, _ThBands[j].x, x - (float)i);
            }

            // The tier's own slice of the spectrum, wrapped twice round and mirrored so no side is ever dead.
            float SliceAt(int k, float turn)
            {
                float mirrored = abs(frac(turn * 2.0) * 2.0 - 1.0);
                float at = ((float)k + mirrored) / (float)TH_TIERS * 0.92;
                float music = saturate(BandAt(at) * (1.0 + 0.45 * (float)k / 6.0));
                float calm = 0.3 + 0.2 * sin(turn * TH_TURN * 3.0 + _ThClock.x * 0.9 + (float)k);
                return lerp(music, calm, _ThClock.w);
            }

            // Loud bands hang much longer than quiet ones, so the hem reads as a spectrum; quiet ones still show.
            float Hang(int k)
            {
                return k == 0 ? 0.32 : 0.165;
            }

            float Hem(float slice)
            {
                return 0.17 + 0.95 * slice * sqrt(slice);
            }

            // A point on a tier's rim, with the ripple the mids put on it (gentler on the small upper rings).
            float3 RimPoint(int k, float angle, float4 tier)
            {
                float wave = sin(5.0 * angle - _ThClock.y + (float)k * 1.3);
                return float3(cos(angle) * tier.x, tier.y + _ThClock.z * (0.35 + 0.65 * tier.x) * wave, sin(angle) * tier.x);
            }

            // A short flash that comes round now and then, at its own pace for each light.
            float Wink(float phase, float rate, float spread, float seed, float sparkle)
            {
                float w = max(0.0, sin(_ThClock.x * (rate + spread * phase) + phase * seed));
                w *= w;
                w *= w;
                w *= w;
                return w * sparkle;
            }

            Piece RimPiece(int k, float turn)
            {
                float4 tier = _ThTier[k * 3];
                float3 tint = _ThTier[k * 3 + 1].rgb;
                float angle = turn * TH_TURN;
                float next = TH_TURN / 96.0;
                Piece p;
                p.position = RimPoint(k, angle, tier);
                p.tangent = RimPoint(k, angle + next, tier) - RimPoint(k, angle - next, tier);
                p.color = float4(lerp(tint, float3(1.0, 1.0, 1.0), 0.35 * tier.z), 0.46 + 0.36 * tier.w + 0.85 * tier.z);
                p.size = 0.019 + 0.011 * tier.w + 0.024 * tier.z;
                return p;
            }

            // The veil of light under a rim: row 0 hangs from the rim, row 1 is 0.55 of the way down, row 2 is the
            // hem, where it fades out.
            Piece VeilPiece(int k, float turn, float row)
            {
                float4 tier = _ThTier[k * 3];
                float4 tintSpin = _ThTier[k * 3 + 1];
                float3 at = RimPoint(k, turn * TH_TURN + tintSpin.w, tier);
                float drop = Hang(k) * Hem(SliceAt(k, turn)) * 0.85;
                float veil = 0.085 + 0.1 * tier.w + 0.28 * tier.z;
                float down = row < 0.5 ? 0.0 : (row < 1.5 ? 0.55 : 1.0);
                float strength = row < 0.5 ? 1.0 : (row < 1.5 ? 0.5 : 0.0);
                Piece p = (Piece)0;
                at.y -= drop * down;
                p.position = at;
                p.color = float4(tintSpin.rgb, veil * strength);
                return p;
            }

            // Where a crystal thread starts on its tier's rim and where it ends.
            void ThreadEnds(int k, float turn, float phase, out float3 top, out float3 bottom, out float slice)
            {
                float4 tier = _ThTier[k * 3];
                float spin = _ThTier[k * 3 + 1].w;
                float splay = _ThTier[k * 3 + 2].x;
                float angle = turn * TH_TURN + spin;
                top = RimPoint(k, angle, tier);
                slice = SliceAt(k, turn);
                float reach = tier.x + splay + 0.006 * sin(_ThClock.x * 1.7 + phase * TH_TURN);
                bottom = float3(cos(angle) * reach, top.y - Hang(k) * Hem(slice), sin(angle) * reach);
            }

            Piece ThreadPiece(int k, float turn, float phase, float end)
            {
                float3 top;
                float3 bottom;
                float slice;
                ThreadEnds(k, turn, phase, top, bottom, slice);
                float4 tier = _ThTier[k * 3];
                Piece p;
                p.position = end < 0.5 ? top : bottom;
                p.tangent = bottom - top;
                p.color = float4(_ThTier[k * 3 + 1].rgb, end < 0.5 ? 0.14 + 0.12 * tier.w : 0.5 + 0.3 * slice);
                p.size = 0.0045;
                return p;
            }

            Piece DropPiece(int k, float turn, float phase)
            {
                float3 top;
                float3 bottom;
                float slice;
                ThreadEnds(k, turn, phase, top, bottom, slice);
                float4 tier = _ThTier[k * 3];
                float wink = Wink(phase, 1.6, 2.4, 91.0, _ThMood.y);
                Piece p = (Piece)0;
                p.position = bottom;
                p.color = float4(lerp(_ThTier[k * 3 + 1].rgb, float3(1.0, 1.0, 1.0), min(0.75, 0.18 + 0.45 * wink)),
                                 0.55 + 0.4 * slice + 0.45 * tier.z + 0.6 * wink);
                p.size = 0.016 + 0.01 * slice + 0.026 * wink + 0.007 * tier.z;
                return p;
            }

            // A swag of beads runs from tier g + 1 down to tier g, half a swag round from where it hangs.
            void SwagEnds(int g, float swag, out float3 upper, out float3 lower, out float3 outward, out float sag)
            {
                float from = ((float)g + 2.0 * swag) * UNITY_PI / 8.0;
                float to = from + UNITY_PI / 8.0;
                float4 tierUpper = _ThTier[(g + 1) * 3];
                float4 tierLower = _ThTier[g * 3];
                upper = RimPoint(g + 1, from, tierUpper);
                lower = RimPoint(g, to, tierLower);
                float middle = 0.5 * (from + to);
                outward = float3(cos(middle), 0.0, sin(middle));
                sag = 0.045 + 0.025 * _ThMood.x + 0.035 * tierLower.z;
            }

            float3 SwagAt(float3 upper, float3 lower, float3 outward, float sag, float s)
            {
                float arc = 4.0 * s * (1.0 - s);
                float3 at = lerp(upper, lower, s) + outward * (0.035 * arc);
                at.y -= sag * arc;
                return at;
            }

            Piece SwagPiece(int g, float swag, float knot)
            {
                float3 upper;
                float3 lower;
                float3 outward;
                float sag;
                SwagEnds(g, swag, upper, lower, outward, sag);
                float4 tierUpper = _ThTier[(g + 1) * 3];
                float4 tierLower = _ThTier[g * 3];
                float s = knot / 8.0;
                Piece p;
                p.position = SwagAt(upper, lower, outward, sag, s);
                p.tangent = SwagAt(upper, lower, outward, sag, min(knot + 1.0, 8.0) / 8.0)
                          - SwagAt(upper, lower, outward, sag, max(knot - 1.0, 0.0) / 8.0);
                p.color = float4(lerp(_ThTier[(g + 1) * 3 + 1].rgb, _ThTier[g * 3 + 1].rgb, s),
                                 0.16 + 0.14 * 0.5 * (tierLower.w + tierUpper.w) + 0.2 * max(tierLower.z, tierUpper.z));
                p.size = 0.0032;
                return p;
            }

            Piece BeadPiece(int g, float swag, float knot, float phase)
            {
                float3 upper;
                float3 lower;
                float3 outward;
                float sag;
                SwagEnds(g, swag, upper, lower, outward, sag);
                float4 tierUpper = _ThTier[(g + 1) * 3];
                float4 tierLower = _ThTier[g * 3];
                float s = knot / 8.0;
                float level = 0.5 * (tierLower.w + tierUpper.w);
                float wink = Wink(phase, 1.4, 2.2, 67.0, _ThMood.z);
                float3 glass = lerp(lerp(_ThTier[(g + 1) * 3 + 1].rgb, _ThTier[g * 3 + 1].rgb, s), float3(1.0, 1.0, 1.0),
                                    min(0.7, 0.12 + 0.5 * wink));
                Piece p = (Piece)0;
                p.position = SwagAt(upper, lower, outward, sag, s);
                p.color = float4(glass, 0.48 + 0.3 * level + 0.4 * max(tierLower.z, tierUpper.z) + 0.6 * wink);
                p.size = 0.0105 + 0.003 * level + 0.022 * wink;
                return p;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float family = v.slot.x;
                int tier = (int)(v.slot.y + 0.5);
                Piece piece;
                if (family < 0.5) piece = RimPiece(tier, v.slot.z);
                else if (family < 1.5) piece = VeilPiece(tier, v.slot.z, v.slot.w);
                else if (family < 2.5) piece = ThreadPiece(tier, v.slot.z, v.uv.z, v.slot.w);
                else if (family < 3.5) piece = DropPiece(tier, v.slot.z, v.uv.z);
                else if (family < 4.5) piece = SwagPiece(tier, v.slot.z, v.slot.w);
                else if (family < 5.5) piece = BeadPiece(tier, v.slot.z, v.slot.w, v.uv.z);
                else
                {
                    // The stem, chains, crown and finial: the CPU writes where they are.
                    piece.position = v.vertex.xyz;
                    piece.tangent = v.normal;
                    piece.color = v.color;
                    piece.size = v.uv.z;
                }

                float kind = v.uv.w;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 world = mul(unity_ObjectToWorld, float4(Posed(piece.position), 1)).xyz;
                float3 toEye = _WorldSpaceCameraPos - world;

                // The side of the object away from the viewer is dimmed, which gives wire shapes depth.
                float3 centre = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float3 ahead = _WorldSpaceCameraPos - centre;
                float facing = dot(world - centre, ahead * rsqrt(max(dot(ahead, ahead), 1e-6)));
                float nearness = lerp(_FarFade, 1.0, saturate(0.5 + 0.75 * facing / max(_FarRadius * scale, 1e-4)));

                o.color = piece.color;
                o.color.a *= nearness;
                if (kind > 2.5)
                {
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                    o.uv = float3(0, 0, 3);
                    return o;
                }

                // Nothing is drawn thinner than about a pixel: widen it and dim it instead, so it never sparkles.
                float width = piece.size * scale;
                float least = length(toEye) * 1.6 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float wide = width > 0 ? max(width, least) : 0;
                float thin = width > 0 ? width / wide : 0;
                if (kind < 0.5)
                {
                    float3 tangent = mul((float3x3)unity_ObjectToWorld, Posed(piece.tangent));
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
