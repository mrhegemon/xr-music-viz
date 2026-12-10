// Skyline Equalizer: a head-on equaliser made of LED cells, with a second, dimmer skyline of soft towers behind it,
// a few stars over it and a floor that reflects the lower rows. One mesh and one draw call.
// Nothing in the mesh ever moves. Every quad is stored by its middle and its four corners (-1 or 1); the vertex
// shader sizes it (padding the lit cells for their halo, collapsing whatever is dark), places it and bows the wall a
// little toward the viewer at its ends. The levels, the caps, the towers and the colours arrive as uniform arrays;
// the fragment shader draws crisp rounded cells (edges are one pixel wide, from fwidth) with a soft halo. Colour is
// added as light and alpha covers only the cells themselves, so it glows on black and stays readable over
// passthrough. Every quad is tone mapped on its own, so a hot column keeps its hue instead of burning to white.
//
// vertex data:  vertex = middle of the quad (x, y, 0)   uv0 = (corner x, corner y, kind, random 0..1)
//               uv1 = (column or tower, row or half width, 0, 0)
//   kind 0  LED cell            kind 1  its reflection (row counts down from the floor line)
//   kind 2  glow behind a column      kind 3  floor line segment (uv1.y: its half width)
//   kind 4  wash behind the middle    kind 5  peak cap over a column
//   kind 6  glint on a cap            kind 7  tower in the back skyline     kind 8  star
Shader "XrMusicViz/SkylineEqualizer"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "DisableBatching"="True" }
        Blend One One, One OneMinusSrcAlpha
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

            #define COLUMNS 48
            #define RAMP_N 24
            #define ROWS 32.0
            #define MIRROR_ROWS 12.0
            #define CELL_HX 0.028               // half width of a cell, metres
            #define CELL_HY 0.015               // half height
            #define CELL_RADIUS 0.0075          // corner radius
            #define PITCH_Y 0.039               // row pitch
            #define FLOOR_Y (-0.40)             // the floor line
            #define ROW_ZERO (-0.382)           // bottom edge of the first row
            #define HALO_REACH 0.022            // how far a lit cell's halo reaches
            #define TILE_PAD 0.004              // what an unlit cell's quad reaches past it
            #define BEND_K 0.0575               // the wall bows toward the viewer by this much times x squared
            #define LIT_FROM 0.1                // a cell starts to light when the level is this far into it
            #define LIT_SPAN 0.4                // and is fully lit this much further on
            #define GLOW_HW 0.10                // half width of the glow behind a column
            #define GLOW_REACH 0.17             // how far it rises over the top of the column
            #define GLOW_Z 0.05
            #define FLOOR_LOW 0.24              // the floor quad reaches this far under the line
            #define FLOOR_HIGH 0.05             // and this far over it
            #define CAP_HX 0.0315
            #define CAP_HY 0.0065
            #define CAP_PAD 0.016
            #define CAP_Z (-0.03)
            #define GLINT_HW 0.12
            #define GLINT_HH 0.085
            #define WASH_Y 0.22
            #define WASH_HW 1.0
            #define WASH_HH 0.5
            #define WASH_Z 0.25
            #define TOWER_HW 0.0832             // half the width of a tower (it stands for two columns)
            #define TOWER_FEATHER 0.03
            #define TOWER_Z 0.45
            #define BACK_SCALE 1.3
            #define TOWER_INT 0.30
            #define TOWER_TOP 0.25
            #define TOWER_ROOF 1.4
            #define TOWER_SOFT 0.05
            #define TOWER_FADE 0.65
            #define STAR_Z 0.60
            #define STAR_HALF 0.10
            #define GRID_FADE 0.75              // the dark grid fades toward the top
            #define REFLECT 0.30
            #define HALO_LIT 0.20
            #define RAMP_SPAN 0.9               // how much of the palette a column climbs from the floor to the top
            #define RAMP_GAMMA 0.8
            #define RAMP_DRIFT 0.5              // how far the slow drift across the columns shifts the colour
            #define RAMP_BASE 0.05
            #define KICK_PUSH 0.15              // a kick pushes the colours up the ramp toward its hot end for a moment

            float4 _Pulse;      // x: kick, y: mids, z: treble (smoothed hit envelopes), w: clock in seconds
            float4 _WaveAt;     // height (0 at the floor, 1 at the top row) of up to four swells climbing the columns
            float4 _WaveAmp;    // and their strengths
            float4 _RingAt;     // xy: how far from the middle (0) to the ends (1) two rings of the mids have spread; zw: strengths
            float4 _Misc;       // x: strength of the wash behind the middle, y: how much the stars glitter
            float4 _TintCap;    // rgb: peak caps, glints and stars
            float4 _TintWash;   // rgb: wash behind the middle columns
            float4 _TintFloor;  // rgb: the floor line
            float4 _Ramp[RAMP_N];   // colour along the palette, linear light
            float4 _Col[COLUMNS];   // x: how high the column stands, y: where it stood a moment ago, z: where its cap hangs, w: hue phase
            float4 _Back[6];        // how high each of the 24 towers stands, four to a vector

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
                float4 uv : TEXCOORD0;      // xy: metres from the middle of the quad, z: kind, w: more place (see each kind)
                half4 tint : TEXCOORD1;     // rgb: colour, a: strength
                half4 st : TEXCOORD2;       // state (see each kind)
                half4 st2 : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 RampAt(float t)
            {
                float f = saturate(t) * (RAMP_N - 1);
                float i0 = floor(f);
                int a = (int)i0;
                int b = min(a + 1, RAMP_N - 1);
                return lerp(_Ramp[a].rgb, _Ramp[b].rgb, f - i0);
            }

            // Where on the palette a cell of a column sits: climbs with the row, drifts with the column's phase,
            // and the kick pushes it toward the hot end for a moment.
            float CellT(float rowFrac, float phase)
            {
                return pow(saturate(rowFrac), RAMP_GAMMA) * RAMP_SPAN + (phase - 0.5) * RAMP_DRIFT + RAMP_BASE + KICK_PUSH * _Pulse.x;
            }

            float Bend(float x)
            {
                return -BEND_K * x * x;
            }

            // How lit one cell is: (lit, afterglow, swell, ring). row counts from the floor up.
            float4 CellState(float col, float row, float4 cd)
            {
                float top = cd.x * ROWS;
                float lit = saturate((top - row - LIT_FROM) * (1.0 / LIT_SPAN));
                float after = saturate((cd.y * ROWS - row - LIT_FROM) * (1.0 / LIT_SPAN));
                // swells climb every column; the sides trail the middle a little, so the front bows
                float across = (col - 23.5) * (1.0 / 24.0);
                float height = (row + 0.5) * (1.0 / ROWS) + abs(across) * 0.12;
                float4 g = (height - _WaveAt) * 6.0;
                float swell = dot(exp(-g * g), _WaveAmp);
                // rings of the mids spread from the middle to the ends
                float2 r = (abs(across) - _RingAt.xy) * 7.0;
                float ring = dot(exp(-r * r), _RingAt.zw);
                return float4(lit, after, swell, ring);
            }

            // The row slot a column's cap sits in: the one above the top lit cell.
            float CapSlot(float hold)
            {
                return floor(hold * ROWS - LIT_FROM) + 1.0;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float2 s = v.uv0.xy;
                float kind = v.uv0.z;
                float rnd = v.uv0.w;
                float col = v.uv1.x;
                int ci = (int)(col + 0.5);
                float2 mid = v.vertex.xy;
                float2 ext = float2(0.0, 0.0);   // half the size of the quad, metres; nothing at all when it has nothing to draw
                float depth = 0.0;
                float bow = 1.0;                 // how much of the wall's bow this layer follows
                half4 tint = half4(1, 1, 1, 1);
                half4 st = half4(0, 0, 0, 0);
                half4 st2 = half4(0, 0, 0, 0);

                if (kind < 1.5)
                {
                    // an LED cell, or its reflection in the floor
                    float4 cd = _Col[ci];
                    float4 cs = CellState(col, v.uv1.y, cd);
                    float act = min(max(max(cs.x, cs.y * 0.5), max(cs.z, cs.w) * 0.8), 1.0);
                    float pad = TILE_PAD + (HALO_REACH - TILE_PAD) * act;
                    float rowFrac = (v.uv1.y + 0.5) * (1.0 / ROWS);
                    ext = float2(CELL_HX + pad, CELL_HY + pad);
                    tint.rgb = (half3)RampAt(CellT(rowFrac, cd.w));
                    st = (half4)cs;
                    st2.x = (half)(1.0 - GRID_FADE * pow(rowFrac, 1.2));
                    if (kind > 0.5)
                    {
                        // the reflection is dim, softer the farther it falls, and not drawn at all while its cell is dark
                        ext *= step(0.03, act);
                        tint.a = (half)(REFLECT * pow(saturate(1.0 - v.uv1.y * (1.0 / MIRROR_ROWS)), 1.5));
                        st2.y = (half)(1.2 + 1.3 * v.uv1.y);   // blur in millimetres
                    }
                }
                else if (kind < 2.5)
                {
                    // the glow behind a column: follows the slow trail, so it lingers over the skyline
                    float4 cd = _Col[ci];
                    float yTop = ROW_ZERO + cd.y * ROWS * PITCH_Y;
                    float yLo = FLOOR_Y - 0.03;
                    float yHi = yTop + GLOW_REACH;
                    float on = step(0.02, cd.y);
                    mid.y = 0.5 * (yLo + yHi);
                    ext = float2(GLOW_HW, 0.5 * (yHi - yLo)) * on;
                    depth = GLOW_Z;
                    st = half4((half)(0.05 + 0.24 * cd.x), (half)yTop, (half)cd.w, 0);
                }
                else if (kind < 3.5)
                {
                    // a piece of the floor line, lit by the columns on either side of it
                    float here = _Col[ci].x;
                    float lo = 0.5 * (_Col[max(ci - 1, 0)].x + here);
                    float hi = 0.5 * (here + _Col[min(ci + 1, COLUMNS - 1)].x);
                    mid.y = FLOOR_Y + 0.5 * (FLOOR_HIGH - FLOOR_LOW);
                    ext = float2(v.uv1.y, 0.5 * (FLOOR_HIGH + FLOOR_LOW));
                    depth = -0.01;
                    st = half4((half)lerp(lo, hi, 0.5 + 0.5 * s.x), 0, 0, 0);
                }
                else if (kind < 4.5)
                {
                    // the wash behind the middle columns; nothing to draw while it is faint
                    mid = float2(0.0, WASH_Y);
                    ext = float2(WASH_HW, WASH_HH) * step(0.01, _Misc.x);
                    depth = WASH_Z;
                    bow = 0.0;
                    tint.rgb = (half3)_TintWash.rgb;
                    st = half4((half)_Misc.x, 0, 0, 0);
                }
                else if (kind < 6.5)
                {
                    // the peak cap of a column (kind 5) and the glint over it (kind 6), both riding the cap's row slot
                    float4 cd = _Col[ci];
                    float vis = smoothstep(0.03, 0.08, cd.z);
                    float slot = CapSlot(cd.z);
                    float have = step(0.01, vis);
                    mid.y = ROW_ZERO + CELL_HY + slot * PITCH_Y;
                    if (kind < 5.5)
                    {
                        ext = float2(CAP_HX + CAP_PAD, CAP_HY + CAP_PAD) * have;
                        depth = CAP_Z;
                        tint.rgb = (half3)RampAt(CellT(min(slot * (1.0 / ROWS), 1.0), cd.w));
                        st = half4((half)vis, 0, 0, 0);
                    }
                    else
                    {
                        // treble glitters over the caps, more toward the high end; each has its own rate
                        // (whole hundredths of a radian per second, so the clock wraps seamlessly)
                        float rate = 0.01 * floor(100.0 * (4.0 + 6.0 * frac(rnd * 17.37)) + 0.5);
                        float tw = 0.5 + 0.5 * sin(_Pulse.w * rate + rnd * 6.2831853);
                        tw *= tw;
                        tw *= tw;
                        float side = smoothstep(0.1, 0.9, col * (1.0 / 47.0));
                        float spark = _Pulse.z * (0.35 + 0.65 * side) * tw;
                        ext = float2(GLINT_HW, GLINT_HH) * (have * step(0.02, spark));
                        depth = CAP_Z - 0.01;
                        st = half4((half)spark, 0, 0, 0);
                    }
                }
                else if (kind < 7.5)
                {
                    // a tower of the skyline behind: two columns wide, slow, soft and cool
                    float4 b4 = _Back[(int)(col * 0.25)];
                    float k = col - floor(col * 0.25) * 4.0;
                    float hB = k < 0.5 ? b4.x : (k < 1.5 ? b4.y : (k < 2.5 ? b4.z : b4.w));
                    float yTop = FLOOR_Y + hB * ROWS * PITCH_Y * BACK_SCALE;
                    float y0 = FLOOR_Y - 0.04;
                    float y1 = yTop + 0.08;
                    float on = step(0.02, hB);
                    mid.y = 0.5 * (y0 + y1);
                    ext = float2(TOWER_HW + TOWER_FEATHER, 0.5 * (y1 - y0)) * on;
                    depth = TOWER_Z;
                    bow = 0.8;
                    float ph = 0.5 + 0.5 * sin(col * 0.25 - _Pulse.w * 0.04 + 2.0);
                    float baseLight = TOWER_INT * (0.75 + 0.5 * rnd) * (0.55 + 0.45 * min(hB, 1.0)) + 0.5 * TOWER_INT * _Pulse.x;
                    baseLight *= 1.0 - TOWER_FADE * smoothstep(1.2, 1.95, abs(mid.x));   // the ones past the ends of the wall fade out
                    st = half4((half)yTop, (half)baseLight, (half)ph, 0);
                }
                else
                {
                    // a star: it glitters with the highs and always twinkles a little
                    float rate = 0.01 * floor(100.0 * (2.5 + 4.5 * frac(rnd * 13.7)) + 0.5);
                    float tw = 0.5 + 0.5 * sin(_Pulse.w * rate + rnd * 6.2831853);
                    tw = tw * tw * tw;
                    float b = 0.10 + 1.05 * _Misc.y * tw + 0.12 * tw;
                    float size = STAR_HALF * (0.55 + 0.45 * min(b, 1.0));
                    ext = float2(size, size);
                    depth = STAR_Z;
                    bow = 0.0;
                    st = half4((half)b, (half)(STAR_HALF / size), 0, 0);
                }

                float3 p;
                p.x = mid.x + s.x * ext.x;
                p.y = mid.y + s.y * ext.y;
                p.z = depth + bow * Bend(p.x);
                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.uv = float4(s * ext, kind, p.y);
                if (kind > 2.5 && kind < 3.5)
                {
                    // the floor line wants its height over the line and where it is across the wall
                    o.uv.y = p.y - FLOOR_Y;
                    o.uv.w = p.x;
                }

                o.tint = tint;
                o.st = st;
                o.st2 = st2;
                return o;
            }

            // An LED, or its reflection. Everything is added as light; the cell itself is what alpha covers.
            void DrawCell(v2f i, float px, inout float3 sum, inout float cover)
            {
                float2 p = i.uv.xy;
                float edge = max(px, (float)i.st2.y * 0.001);
                float2 q = abs(p) - float2(CELL_HX - CELL_RADIUS, CELL_HY - CELL_RADIUS);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - CELL_RADIUS;
                float body = saturate(0.5 - d / edge);
                float inner = saturate(0.5 - (d + edge) / edge);
                float rim = saturate(body - inner);
                float2 n = p / float2(CELL_HX, CELL_HY);
                float dome = saturate(1.0 - dot(n, n));
                float halo = saturate(1.0 - max(d, 0.0) * (1.0 / HALO_REACH));
                halo = halo * halo * halo * (1.0 - body);

                float3 c = i.tint.rgb;
                float fade = i.tint.a;
                float lit = i.st.x;
                float after = i.st.y;
                float swell = i.st.z;
                float ring = i.st.w;
                float vis = i.st2.x;

                // an unlit cell is dark glass with a faint rim, so the whole grid shows (less toward the top)
                sum += c * ((0.03 * inner + 0.085 * rim) * (1.0 - lit) * vis);
                // where the column stood a moment ago
                sum += c * (0.08 * body * max(after - lit, 0.0));
                // the lit LED, with a whiter heart
                float core = 0.25 * dome * dome;
                sum += lerp(c, float3(1.0, 1.0, 1.0), core) * (body * lit * (0.88 + 0.18 * dome));
                // a swell lifts lit cells and wakes dark ones; a ring of the mids does the same, more softly
                sum += c * (body * swell * (0.3 * (1.0 - lit) + lit));
                sum += c * (body * ring * (0.2 * (1.0 - lit) + 0.6 * lit));
                // a halo around whatever is lit
                sum += c * (halo * (HALO_LIT * lit + 0.12 * swell + 0.22 * ring + 0.04 * after));

                cover += body * saturate(0.1 + lit + 0.2 * after);
                sum *= fade;
                cover *= fade;
            }

            // The glow behind a column, tinted by the colour of each row it passes.
            void DrawGlow(v2f i, inout float3 sum)
            {
                float lx = i.uv.x;
                float y = i.uv.w;
                float yTop = i.st.y;
                float across = exp(-lx * lx * 260.0) * saturate((GLOW_HW - abs(lx)) * 40.0);
                float above = saturate((yTop + GLOW_REACH - y) * (1.0 / GLOW_REACH));
                above = above * above * (3.0 - 2.0 * above);
                float below = saturate((y - (FLOOR_Y - 0.02)) * 25.0);
                float tY = (y - ROW_ZERO) * (1.0 / (ROWS * PITCH_Y));
                float3 c = RampAt(CellT(saturate(tY), i.st.z));
                sum += c * (across * above * below * i.st.x);
            }

            // The thin lit floor line, with a pool of light on it under the lit columns.
            void DrawFloor(v2f i, float px, inout float3 sum, inout float cover)
            {
                float dy = i.uv.y;
                float ends = saturate((1.62 - abs(i.uv.w)) * (1.0 / 0.14));
                float kick = _Pulse.x;
                float thick = max(0.0022 + 0.0018 * kick, px * 0.85);   // never thinner than a pixel and a half, even far away
                float core = saturate(0.5 + (thick - abs(dy)) / px);
                float above = exp(-max(dy, 0.0) * 70.0) * saturate((FLOOR_HIGH - dy) * 50.0) * 0.6;
                float below = exp(-max(-dy, 0.0) * 14.0) * saturate((dy + FLOOR_LOW) * 30.0);
                float pool = dy > 0.0 ? above : below;
                sum += _TintFloor.rgb * (ends * (core * (0.9 + 0.6 * kick) + pool * (0.06 + 0.5 * i.st.x + 0.5 * kick) * 0.6));
                cover += core * ends;
            }

            // A soft wash that the mids lift behind the middle columns.
            void DrawWash(v2f i, inout float3 sum)
            {
                float2 q = i.uv.xy * float2(1.0 / 0.98, 1.0 / 0.46);
                float w = saturate(1.0 - dot(q, q));
                sum += i.tint.rgb * (w * w * i.st.x);
            }

            // The peak cap: a bright, slightly wider bar hanging over the column, white hot with a halo of the column's colour.
            void DrawCap(v2f i, float px, inout float3 sum, inout float cover)
            {
                float2 q = abs(i.uv.xy) - float2(CAP_HX - CAP_HY, 0.0);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - CAP_HY;
                float body = saturate(0.5 - d / px);
                float halo = exp(-max(d, 0.0) * 150.0) * (1.0 - body);
                float3 capc = _TintCap.rgb;
                float vis = i.st.x;
                sum += (capc * (body * 1.5) + (0.5 * capc + 0.5 * i.tint.rgb) * (halo * 0.55)) * vis;
                cover += body * vis;
            }

            // A small four-point star: a long streak sideways, a short one up and down, and a hot middle.
            void DrawGlint(v2f i, inout float3 sum)
            {
                float2 q = i.uv.xy;
                float2 a = abs(q);
                float side = exp(-a.x * 24.0 - a.y * 300.0);
                float tall = exp(-a.y * 30.0 - a.x * 240.0);
                float heart = exp(-dot(q, q) * 9000.0);
                float window = saturate(1.0 - a.x * (1.0 / GLINT_HW)) * saturate(1.0 - a.y * (1.0 / GLINT_HH));
                sum += _TintCap.rgb * ((side + 0.7 * tall + 1.2 * heart) * window * i.st.x);
            }

            // A tower of the back skyline: a soft block with a feathered side and top, brightest at its foot, with a
            // thin lit roof.
            void DrawTower(v2f i, inout float3 sum)
            {
                float lx = i.uv.x;
                float y = i.uv.w;
                float yTop = i.st.x;
                float baseLight = i.st.y;
                float hz = smoothstep(-TOWER_FEATHER, TOWER_FEATHER, TOWER_HW - abs(lx));
                float tv = saturate((y - FLOOR_Y) / max(yTop - FLOOR_Y, 0.001));
                float edge = saturate((yTop + TOWER_SOFT - y) * (1.0 / (2.0 * TOWER_SOFT)));
                edge = edge * edge * (3.0 - 2.0 * edge);
                float roof = exp(-abs(y - yTop) * 55.0) * step(y, yTop + 0.03);
                float shade = TOWER_TOP + (1.0 - TOWER_TOP) * pow(1.0 - tv, 1.4);
                float tY = (y - FLOOR_Y) * (1.0 / (ROWS * PITCH_Y * BACK_SCALE));
                float3 c = RampAt(0.45 + 0.4 * saturate(tY) + (i.st.z - 0.5) * 0.25);
                sum += c * (hz * edge * (shade * baseLight + roof * baseLight * TOWER_ROOF));
            }

            // A star: a bright point with a thin cross, the same shape at any size.
            void DrawStar(v2f i, inout float3 sum)
            {
                float2 q = i.uv.xy;
                float2 a = abs(q);
                float k = i.st.y;
                float core = exp(-dot(q, q) * 22000.0 * k * k);
                float streak = exp(-a.x * 55.0 * k - a.y * 700.0 * k) + exp(-a.y * 55.0 * k - a.x * 700.0 * k);
                float window = saturate(1.0 - a.x * (k * (1.0 / STAR_HALF))) * saturate(1.0 - a.y * (k * (1.0 / STAR_HALF)));
                sum += _TintCap.rgb * ((core + 0.55 * streak) * window * i.st.x);
            }

            half4 frag (v2f i) : SV_Target
            {
                float kind = i.uv.z;
                float2 fw = fwidth(i.uv.xy);
                float3 sum = float3(0, 0, 0);
                float cover = 0.0;
                if (kind < 1.5) DrawCell(i, max(length(fw) * 0.7071, 1e-5), sum, cover);
                else if (kind < 2.5) DrawGlow(i, sum);
                else if (kind < 3.5) DrawFloor(i, max(fw.y, 1e-5), sum, cover);
                else if (kind < 4.5) DrawWash(i, sum);
                else if (kind < 5.5) DrawCap(i, max(length(fw) * 0.7071, 1e-5), sum, cover);
                else if (kind < 6.5) DrawGlint(i, sum);
                else if (kind < 7.5) DrawTower(i, sum);
                else DrawStar(i, sum);

                // premultiplied light: rgb is added, alpha only hides what lies behind the cells
                return half4(XrToneMap((half3)sum), (half)saturate(cover));
            }
            ENDCG
        }
    }
}
