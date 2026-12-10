// Halftone Pulse: a two-ink screen print made of flat dots, for HalftonePulseVisual.
// One mesh, one draw call, one quad per dot, drawn in this order (index order is paint order):
//   uv1.x = 0  keyline: four thin bars that frame the sheet; uv1.zw = half length and half width in metres
//   uv1.x = 1  first ink (A): one dot on every site of a 45 degree lattice, uv1.y = seed
//   uv1.x = 2  second ink (B): the same lattice, printed a third of a dot off (the misregistration), uv1.y = seed.
//              Where a B dot lies over its own A dot the colour is the overprint, darker than either ink.
//   uv1.x = 3  sparkle: a larger dot that flicks above the skyline on treble, uv1.y and uv1.z = seeds,
//              the vertex position is its foot
// The vertex position is the dot's centre and uv0 is the quad corner (-1 or 1). The size and colour of every dot are worked
// out here in the vertex stage from a few uniforms: the mesh never changes. Edges are one pixel wide (fwidth, fragment stage)
// with a little fibre noise in them, and there is no glow and no gradient inside a dot. A dot too small to see simply is not
// drawn. Nothing covers the whole sheet: the paper is whatever is behind the poster.
Shader "XrMusicViz/HalftonePulse"
{
    Properties
    {
        _ColA0 ("First ink, bright end", Color) = (0.1, 0.85, 1, 1)
        _ColA1 ("First ink, deep end", Color) = (0.55, 0.2, 1, 1)
        _ColB0 ("Second ink, low", Color) = (1, 0.2, 0.6, 1)
        _ColB1 ("Second ink, high", Color) = (1, 0.5, 0.25, 1)
        _ColKey ("Keyline", Color) = (0.8, 0.9, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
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

            // The lattice, as HalftonePulseVisual lays it out.
            #define STEP 0.04              // metres between the rows and columns of the fine grid; sites are where column + row is even
            #define DOT 0.056568542        // STEP * sqrt(2): the distance between neighbouring dots. Radii are given in these.
            #define HALF_W 1.8
            #define HALF_H 1.12
            #define LAST_COLUMN 44.0
            #define MARGIN 0.010           // clear metres round a disc inside its quad, for the soft pixel of edge
            #define MIS float2(0.0150, -0.0112)   // where the second ink lands, off the first
            #define MIS_KICK 0.8           // and how much farther off it slips on a kick
            #define PI_F 3.14159265

            // How large things are, in dots (1 = DOT across from centre to centre-line, i.e. a radius of one dot).
            #define SKY_LO 0.11            // the sky's dots: smallest at the top of the sheet,
            #define SKY_HI 0.30            // largest low on it
            #define SKY_POW 1.6
            #define BODY_TIP 0.10          // the mountain's dots: small at its skyline,
            #define BODY_BASE 0.47         // large at its foot, but never touching its neighbours
            #define BODY_ROWS 10.0         // the ramp is at least this many rows long
            #define BODY_LONG 0.75         // and this share of the mountain's height
            #define BODY_WAVE 0.9          // how far the sky's slow waves also move the mountain's dots (times the wave strength)
            #define PLINTH 0.54            // the bottom two rows are always inked
            #define SUN_BASE 0.62
            #define SUN_TOP 0.42
            #define CORONA 0.26
            #define KNOCK 0.55             // how much of the sun the mountain in front of it knocks out
            #define EDGE 0.38              // the second ink's row of dots that follows the skyline
            #define EDGE_MID 0.14
            #define TOP_BASE 0.14          // the row along the top edge
            #define TOP_LEVEL 0.28
            #define TOP_FLICK 0.34
            #define RING_A 0.40            // how far a ring's crest swells each ink
            #define RING_B 0.46
            #define RING_SUN 0.85          // the first ink's ring is mostly left out inside the sun, where the second ink pulses alone
            #define VIGNETTE 0.82          // the sky's dots at the sides of the sheet are this size relative to the middle
            #define SLIT_PERIOD 0.125      // the stripes cut out of the low sun
            #define SLIT_GAP 0.62
            #define GRAIN 0.0045           // metres: how far fibre noise moves a dot's edge
            #define KEY_ALPHA 0.22

            float4 _Cols[24];   // 0..11: height in metres above the bottom edge of the skyline in each of 48 columns (45 used), four to a vector,
                                // column 0 beside the middle line; 12..23: the treble level of each column, 0..1
            float4 _RipR;       // radius in metres of up to four rings, along the short axis, travelling out from the sun
            float4 _RipA;       // how strong each ring is (0 once it has faded)
            float4 _RipX;       // how many times wider than tall each ring is
            float4 _FlkX;       // x in metres of up to four runs of larger dots along the top row
            float4 _FlkA;       // how strong each run is
            float4 _Sun;        // x: height of the sun's centre; y: its radius; z: radius of its corona; w: unused
            float4 _Wave;       // x, y: phases (radians) of two diagonal waves; z: wave strength in dots; w: stripe phase, 0..1
            float4 _Mood;       // x: idle (0 playing, 1 silent); y: breathing phase; z: treble; w: treble hit
            float4 _Hits;       // x: kick (bass hit envelope, 0..1); y: mid hit; z: mid level; w: seconds, wrapped at 1024 for the sparkles
            half4 _ColA0;
            half4 _ColA1;
            half4 _ColB0;
            half4 _ColB1;
            half4 _ColKey;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 data : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 offset : TEXCOORD0;   // metres from the quad's centre
                float4 rad : TEXCOORD1;      // x: radius, y: radius of the first ink's dot under a second-ink dot, z: kind (a bar: x, y = half length, half width)
                float3 ink : TEXCOORD2;
                float3 over : TEXCOORD3;     // a second-ink dot's colour where it lies over the first ink
                float2 centre : TEXCOORD4;   // the quad's centre on the poster, so that the grain is fixed to the poster
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Hoskins' hashes: no sine, so they are the same on every GPU.
            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float hash12(float2 p)
            {
                float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
                p3 += dot(p3, float3(p3.y, p3.z, p3.x) + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float vnoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = p - cell;
                f = f * f * (3.0 - 2.0 * f);
                float a = hash12(cell);
                float b = hash12(cell + float2(1.0, 0.0));
                float c = hash12(cell + float2(0.0, 1.0));
                float d = hash12(cell + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Lane(float4 four, float lane)
            {
                return lane < 0.5 ? four.x : (lane < 1.5 ? four.y : (lane < 2.5 ? four.z : four.w));
            }

            float ColumnValue(float base, float column)
            {
                float vecIndex = floor(column * 0.25);
                return Lane(_Cols[(int)(base + vecIndex)], column - vecIndex * 4.0);
            }

            float Luma(float3 c)
            {
                return dot(c, float3(0.299, 0.587, 0.114));
            }

            // The colour where the two inks lie over each other: their product, kept saturated, and about half as bright as the
            // darker of the two.
            float3 Overprint(float3 a, float3 b)
            {
                float3 p = a * b;
                float goal = 0.5 * min(Luma(a), Luma(b));
                return saturate(p * (goal / max(Luma(p), 1e-4)));
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.data.x;
                float2 at = v.vertex.xy;

                if (kind < 0.5)
                {
                    // A bar of the keyline: a rectangle with a little room round it for the soft pixel of edge.
                    o.offset = v.uv * (v.data.zw + MARGIN);
                    o.rad = float4(v.data.z, v.data.w, 0.0, 0.0);
                    o.ink = _ColKey.rgb;
                    o.centre = at;
                    o.pos = UnityObjectToClipPos(float3(at + o.offset, 0.0));
                    return o;
                }

                float radius = 0.0;                          // metres
                float radiusA = 0.0;                         // the first ink's dot at the same site, for the overprint
                float3 ink = float3(0.0, 0.0, 0.0);
                float3 over = float3(0.0, 0.0, 0.0);
                float2 centre = at;

                if (kind < 2.5)
                {
                    float seed = v.data.y;
                    float yAbove = at.y + HALF_H;
                    float yn = saturate(yAbove * (0.5 / HALF_H));
                    float ax = abs(at.x);
                    float column = min(floor(ax / STEP), LAST_COLUMN);
                    float tip = ColumnValue(0.0, column);
                    float tipLeft = ColumnValue(0.0, max(column - 1.0, 0.0));
                    float tipRight = ColumnValue(0.0, min(column + 1.0, LAST_COLUMN));

                    // Rows between this dot and the outline of the mountain, measured across the outline, negative above it.
                    float slope = abs(tipRight - tipLeft) * (0.5 / STEP);
                    float below = (tip - yAbove) * (1.0 / STEP) * rsqrt(1.0 + slope * slope);

                    float rowIndex = floor(yAbove / STEP);
                    float rowJitter1 = hash11(rowIndex * 1.37 + 4.1) - 0.5;
                    float rowJitter2 = hash11(rowIndex * 2.11 + 9.7) - 0.5;
                    float seed2 = frac(seed * 37.7);

                    float dy = at.y - _Sun.x;
                    float dSun = sqrt(at.x * at.x + dy * dy);
                    float inDisc = 1.0 - smoothstep(_Sun.y - 0.5 * STEP, _Sun.y + 0.5 * STEP, dSun);

                    // Two diagonal waves drift across the sky and move the dot sizes a little.
                    float wave = 0.5 * (sin(at.x * 5.9 + at.y * 4.4 - _Wave.x) + sin(at.x * 7.6 - at.y * 5.7 + _Wave.y));
                    float vignette = lerp(1.0, VIGNETTE, smoothstep(0.9, 2.0, ax));

                    // The kick's rings: ellipses about the sun, a narrow lip on the outer side of each crest and a longer wake behind.
                    float4 across = at.x / _RipX;
                    float4 gap = sqrt(across * across + dy * dy) - _RipR;
                    float4 wake = 0.10 + 0.05 * _RipR;
                    float4 spread = lerp(wake * wake, float4(0.0016, 0.0016, 0.0016, 0.0016), step(0.0, gap));
                    float4 lobe = exp(-gap * gap / spread) * _RipA;
                    float crest = max(max(lobe.x, lobe.y), max(lobe.z, lobe.w));

                    // First ink: the sky, the mountain in front of it (a halftone ramp from its foot to its skyline), the plinth.
                    float sky = lerp(SKY_LO, SKY_HI, pow(1.0 - yn, SKY_POW)) * vignette + _Wave.z * wave;
                    float swell = 0.05 * _Hits.x * exp(-dSun * dSun * 1.4);
                    float rampRows = max(BODY_ROWS, BODY_LONG * tip * (1.0 / STEP));
                    float body = lerp(BODY_TIP, BODY_BASE, pow(smoothstep(0.0, 1.0, below / rampRows), 0.9)) * smoothstep(-0.3, 0.8, below);
                    body *= lerp(0.86, 1.0, seed) * lerp(0.5, 1.0, step(0.045, seed2)) * (1.0 + BODY_WAVE * _Wave.z * wave);   // a few dots of the ramp drop out, a little jitter, a slow ripple
                    float plinth = PLINTH * (1.0 - smoothstep(1.0, 2.4, yAbove * (1.0 / STEP)));
                    float sizeA = min(max(max(sky + swell, body), plinth) + RING_A * crest * (1.0 - RING_SUN * inDisc), 0.66);

                    // Ink A runs from its bright end low on the sheet to its deep end high on it, brighter where the mountain is.
                    float tintA = saturate((1.0 - yn) * 1.15 + 0.22 * rowJitter1);
                    tintA = max(tintA, lerp(0.3, 1.0, smoothstep(0.0, 14.0, below)) * smoothstep(-0.3, 1.5, below));
                    float3 colA = lerp(_ColA1.rgb, _ColA0.rgb, tintA);

                    // The mid-sized swell in ink density from dot to dot: one value per dot.
                    float mottle = 0.93 + 0.14 * vnoise(at * 6.0 + float2(7.3, 3.1));

                    if (kind < 1.5)
                    {
                        radius = sizeA * DOT;
                        ink = colA * mottle;
                    }
                    else
                    {
                        float vyr = (dy + _Sun.y) / (2.0 * _Sun.y);       // 0 at the sun's lowest point, 1 at its top
                        float core = lerp(SUN_BASE, SUN_TOP, smoothstep(0.02, 0.98, vyr));
                        float corona = CORONA * pow(1.0 - smoothstep(_Sun.y, _Sun.z, dSun), 1.5);
                        float sun = lerp(corona, core, inDisc) + 0.05 * _Hits.x * inDisc;
                        sun *= 1.0 - KNOCK * smoothstep(1.0, 12.0, below);

                        // Stripes cut across the low sun, wider toward its foot, creeping down it.
                        float lowMask = 1.0 - smoothstep(0.22, 0.62, vyr);
                        float along = frac((dy + _Sun.y) * (1.0 / SLIT_PERIOD) - _Wave.w);
                        float gapWidth = lerp(SLIT_GAP, 0.0, smoothstep(0.0, 0.58, vyr));
                        sun *= lerp(1.0, smoothstep(gapWidth - 0.10, gapWidth + 0.06, along), lowMask);

                        // A row of dots that follows the skyline, swelling on mid hits.
                        float edge = smoothstep(-0.7, 0.1, below) * (1.0 - smoothstep(1.3, 2.1, below)) * (EDGE + EDGE_MID * _Hits.y);

                        // The top row: the treble's levels along it, and the runs of larger dots the treble sends flicking across.
                        float rowFromTop = (2.0 * HALF_H - yAbove) * (1.0 / STEP);
                        float topWeight = 1.0 - smoothstep(1.6, 2.6, rowFromTop);
                        float4 reach = (at.x - _FlkX) * (1.0 / 0.3);
                        float flick = min(dot(exp(-reach * reach), _FlkA), 1.0);
                        float topLevel = ColumnValue(12.0, column);
                        float top = topWeight * (TOP_BASE + TOP_LEVEL * saturate(topLevel * 1.6) + TOP_FLICK * flick);

                        float sizeB = min(max(max(sun, edge), top) + RING_B * crest, 0.68);
                        float tintB = saturate(smoothstep(0.35, 1.0, yn) + 0.16 * rowJitter2);
                        float3 colB = lerp(_ColB0.rgb, _ColB1.rgb, tintB);
                        radius = sizeB * DOT;
                        radiusA = sizeA * DOT;
                        ink = colB * mottle;
                        over = Overprint(colA, colB) * mottle;
                        centre = at + MIS * (1.0 + MIS_KICK * _Hits.x);
                    }
                }
                else
                {
                    // A sparkle: each lives a short life of its own above the skyline, fades in and out smoothly, and starts its
                    // next life somewhere new while it is invisible.
                    float seed = v.data.y;
                    float seed2 = v.data.z;
                    float rate = (896.0 + 64.0 * floor(seed * 11.0)) * (1.0 / 1024.0);   // cycles a second, 0.9 to 1.5
                    float cycle = _Hits.w * rate + frac(seed * 7.31 + seed2 * 0.37);
                    float life = frac(cycle);
                    float turn = fmod(floor(cycle), 64.0);
                    float ha = hash11(turn * 1.731 + seed * 91.7);
                    float hb = hash11(turn * 2.317 + seed * 47.3);
                    float hc = hash11(turn * 3.113 + seed * 13.9);
                    float flick = sin(PI_F * life);
                    flick *= flick;

                    float ax = abs(at.x);
                    float tip = ColumnValue(0.0, min(floor(ax / STEP), LAST_COLUMN));
                    float edgeness = saturate(ax / HALF_W);
                    float treble = _Mood.z * (0.35 + 0.9 * edgeness) + 0.9 * _Mood.w;
                    float gate = smoothstep(hc * 0.85, hc * 0.85 + 0.25, treble);

                    float height = min(tip + 0.06 + 0.22 * ha + 0.08 * life, 2.0 * HALF_H - 0.1);
                    at = float2(at.x + (hb - 0.5) * 1.9 * STEP, height - HALF_H);
                    centre = at;
                    radius = (0.30 + 0.14 * hb) * flick * gate * (1.0 + 0.4 * _Mood.w) * DOT;
                    float tintB = saturate(smoothstep(0.35, 1.0, saturate(height * (0.5 / HALF_H))));
                    ink = lerp(_ColB0.rgb, _ColB1.rgb, tintB);
                }

                if (radius < 0.0004)
                {
                    // Too small to see: nothing to draw, so the quad collapses off screen.
                    o.pos = float4(2.0, 2.0, 2.0, 1.0);
                    return o;
                }

                o.offset = v.uv * (radius + MARGIN);
                o.rad = float4(radius, radiusA, kind, 0.0);
                o.ink = ink;
                o.over = over;
                o.centre = centre;
                o.pos = UnityObjectToClipPos(float3(centre + o.offset, 0.0));
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                // Metres per pixel (read before any branch: derivatives need the whole quad to take the same path).
                float pixel = max(length(fwidth(i.offset)) * 0.70710678, 1e-6);

                if (i.rad.z < 0.5)
                {
                    float2 outside = abs(i.offset) - i.rad.xy;
                    return half4((half3)i.ink, (half)(saturate(0.5 - max(outside.x, outside.y) / pixel) * KEY_ALPHA));
                }

                float edge = length(i.offset) - i.rad.x;
                if (edge > pixel + GRAIN) return half4(0, 0, 0, 0);

                // Fibre noise moves the edge of a dot by a hair, fixed to the poster rather than to the dot.
                float shift = (vnoise((i.centre + i.offset) * 90.0) - 0.5) * GRAIN;
                // A disc under a pixel across fades out with its area instead of leaving a half-covered speck.
                float cover = saturate(0.5 - (edge + shift) / pixel) * saturate(i.rad.x / (0.9 * pixel));
                float3 colour = i.ink;
                if (i.rad.z > 1.5 && i.rad.z < 2.5)
                {
                    // A second-ink dot over its own first-ink dot (which sits the misregistration away): the overprint colour inside that disc.
                    float edgeA = length(i.offset + MIS * (1.0 + MIS_KICK * _Hits.x)) - i.rad.y + shift;
                    float coverA = saturate(0.5 - edgeA / pixel) * saturate(i.rad.y / (0.9 * pixel));
                    colour = lerp(i.ink, i.over, coverA);
                }

                return half4((half3)colour, (half)cover);
            }
            ENDCG
        }
    }
}
