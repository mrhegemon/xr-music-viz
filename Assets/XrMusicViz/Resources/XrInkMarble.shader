// Marbled ink floating on dark water, for InkMarbleVisual. One quad and one draw call: the fragment shader paints
// the whole picture from a few uniforms, so the CPU simulates nothing.
//  - Every ink drop pushes the marbling away from its centre (the pattern at a point is looked up where it was before
//    the drop spread: c + (p - c) * sqrt(1 - R^2 / |p - c|^2)), then two slow whirlpools twist it.
//  - A warped value-noise field (two warps, then three octaves) plus a gentle slope is cut into bands by its iso-lines:
//    six inks in bands of unequal width, with edges one pixel wide (from fwidth).
//  - Where the field is thin an ink stops short of its band and the dark water shows between the bands. Each edge
//    carries a bright rim, and treble adds a fine comb of filaments along the bands.
// Colour is premultiplied and the panel fades to nothing at its rim, so it sits well over passthrough.
Shader "XrMusicViz/InkMarble"
{
    Properties { }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend One OneMinusSrcAlpha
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

            #define HALF_W 1.6
            #define HALF_H 1.0

            float4 _Cfg;       // x warp strength, y bands per unit of the field, z band drift, w comb phase (radians)
            float4 _Lvl;       // x treble 0..1, y loudness 0..1, z awake (0 in silence, 1 in music), w kick 0..1
            float4 _OffA;      // lattice offsets of the noises: xy first warp, zw second warp (first octave)
            float4 _OffB;      // xy second warp (second octave), zw field (first octave)
            float4 _OffC;      // xy field (second octave), zw field (third octave)
            float4 _Sheen;     // x where the soft highlight lies along its diagonal (metres), y its strength
            float4 _Spec0;     // eight levels of the spectrum, lows at the left of the panel
            float4 _Spec1;
            float4 _Vort[2];   // xy centre (metres), z twist at the centre (radians), w 1 / spread^2
            float4 _Ink[6];    // linear colours of the six inks
            float4 _Water;     // linear colour of the water, a = its opacity
            float4 _Cum[6];    // linear colour laid down by the bands before each band, over one period of the field
            float4 _Avg;       // linear colour of a whole period: the average of the inks, weighted by band width
            float4 _DropA[4];  // xy centre (metres), z radius of the disc (0 = no drop), w radius^2 of its push on the pattern
            float4 _DropB[4];  // rgb linear colour, a opacity of the disc
            float4 _DropC[4];  // x ring phase, y radius of the ripple, z its strength

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            // uv is the place on the panel in metres.
            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // Value noise that repeats every 32 cells, so the clock can wrap its offsets without a seam. The hash
            // arguments stay small: the cell is wrapped before it is hashed.
            float2 Noise2 (float2 p)
            {
                float2 c0 = floor(p);
                float2 f = p - c0;
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                c0 -= 32.0 * floor(c0 * (1.0 / 32.0));
                float2 c1 = c0 + 1.0;
                c1 -= 32.0 * step(32.0, c1);
                float4 s = sin(float4(c0.x, c1.x, c0.x, c1.x) * 1.29898 + float4(c0.y, c0.y, c1.y, c1.y) * 7.8233);
                float4 ha = frac(s * 43758.5453);
                float4 hb = frac(s * 24634.6345);
                float2 r0 = lerp(float2(ha.x, hb.x), float2(ha.y, hb.y), u.x);
                float2 r1 = lerp(float2(ha.z, hb.z), float2(ha.w, hb.w), u.x);
                return lerp(r0, r1, u.y);
            }

            // The first channel of the same noise, for the octaves that need only one.
            float Noise1 (float2 p)
            {
                float2 c0 = floor(p);
                float2 f = p - c0;
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                c0 -= 32.0 * floor(c0 * (1.0 / 32.0));
                float2 c1 = c0 + 1.0;
                c1 -= 32.0 * step(32.0, c1);
                float4 s = sin(float4(c0.x, c1.x, c0.x, c1.x) * 1.29898 + float4(c0.y, c0.y, c1.y, c1.y) * 7.8233);
                float4 h = frac(s * 43758.5453);
                return lerp(lerp(h.x, h.y, u.x), lerp(h.z, h.w, u.x), u.y);
            }

            // Give each octave its own direction and a finer scale: a turn of 37 degrees with twice the frequency, and
            // the same turn twice (74 degrees, four times the frequency).
            float2 RotA (float2 p) { return float2(1.6 * p.x - 1.2 * p.y, 1.2 * p.x + 1.6 * p.y); }
            float2 RotB (float2 p) { return float2(1.12 * p.x - 3.84 * p.y, 3.84 * p.x + 1.12 * p.y); }

            // Faint glow along the bands: eight levels of the spectrum, blended smoothly from left to right.
            float SpecAt (float x)
            {
                float s = (x * (0.5 / HALF_W) + 0.5) * 8.0;
                float4 a0 = saturate(1.0 - abs(s - float4(0.5, 1.5, 2.5, 3.5)));
                float4 a1 = saturate(1.0 - abs(s - float4(4.5, 5.5, 6.5, 7.5)));
                a0 = a0 * a0 * (3.0 - 2.0 * a0);
                a1 = a1 * a1 * (3.0 - 2.0 * a1);
                return dot(a0, _Spec0) + dot(a1, _Spec1);
            }

            // Mean ink colour over the width of one pixel of the field (fw): exact whatever the band density, so thin bands
            // fade into their average instead of shimmering.
            float3 Flat (float uu, float fw)
            {
                float u1 = uu - 0.5 * fw;
                float u2 = uu + 0.5 * fw;
                float n1 = floor(u1);
                float n2 = floor(u2);
                float m1 = u1 - n1;
                float m2 = u2 - n2;
                float4 a1 = step(float4(0.26, 0.35, 0.57, 0.67), m1.xxxx);
                float4 a2 = step(float4(0.26, 0.35, 0.57, 0.67), m2.xxxx);
                float b1 = step(0.90, m1);
                float b2 = step(0.90, m2);
                int i1 = (int)(a1.x + a1.y + a1.z + a1.w + b1);
                int i2 = (int)(a2.x + a2.y + a2.z + a2.w + b2);
                float lo1 = dot(a1, float4(0.26, 0.09, 0.22, 0.10)) + b1 * 0.23;
                float lo2 = dot(a2, float4(0.26, 0.09, 0.22, 0.10)) + b2 * 0.23;
                float3 c1 = _Cum[i1].rgb + (m1 - lo1) * _Ink[i1].rgb;
                float3 c2 = _Cum[i2].rgb + (m2 - lo2) * _Ink[i2].rgb;
                return ((n2 - n1) * _Avg.rgb + c2 - c1) / fw;
            }

            // Width of band i (0..5) as a share of the period.
            float BandWidth (float i)
            {
                return 0.26 - 0.17 * step(1.0, i) + 0.13 * step(2.0, i) - 0.12 * step(3.0, i) + 0.13 * step(4.0, i) - 0.13 * step(5.0, i);
            }

            // Lays colour c over what is there, with coverage k. rgb is premultiplied.
            void Over (inout float3 rgb, inout float a, float3 c, float k)
            {
                rgb = c * k + rgb * (1.0 - k);
                a = k + a * (1.0 - k);
            }

            float4 frag (v2f i) : SV_Target
            {
                float2 P = i.uv;
                float px = max(length(fwidth(P)) * 0.7071, 1e-5);   // metres per pixel
                float warp = _Cfg.x;

                // The drops have pushed the marbling aside.
                float2 q = P;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float4 da = _DropA[k];
                    [branch] if (da.z > 0.0)
                    {
                        float2 d = P - da.xy;
                        float r2 = dot(d, d);
                        float s = max(sqrt(saturate(1.0 - da.w / max(r2, 1e-4))), 0.2);
                        q += d * ((r2 < da.w ? 1.0 : s) - 1.0);
                    }
                }

                // Two slow whirlpools.
                [unroll] for (int v = 0; v < 2; v++)
                {
                    float4 vt = _Vort[v];
                    float2 d = q - vt.xy;
                    float ang = vt.z * exp(-dot(d, d) * vt.w);
                    float sn, cs;
                    sincos(ang, sn, cs);
                    q = vt.xy + float2(cs * d.x - sn * d.y, sn * d.x + cs * d.y);
                }

                // The field: a warp, a second warp of two octaves, then three octaves of the field itself.
                float2 L = q * 0.5;
                float2 w1 = Noise2(L * 1.3 + _OffA.xy) - 0.5;
                float2 p2 = L * 2.1 + w1 * (1.7 * warp);
                float2 w2 = (Noise2(p2 + _OffA.zw) + 0.5 * Noise2(RotA(p2) + _OffB.xy)) * (1.0 / 1.5) - 0.5;
                float2 pf = L * 1.6 + w2 * (2.2 * warp);
                float f = 0.57 * Noise1(pf + _OffB.zw) + 0.29 * Noise1(RotA(pf) + _OffC.xy) + 0.14 * Noise1(RotB(pf) + _OffC.zw);
                f += dot(q, float2(0.14, 0.105));                    // a slope, so the bands run across the panel
                float T = 0.5 + dot(w2, float2(0.8, 0.6));           // how thick the ink lies here
                float uu = f * _Cfg.y + _Cfg.z;

                // Bands of unequal width: 0.26 0.09 0.22 0.10 0.23 0.10 of each period.
                float fw = max(fwidth(uu), 1e-5);
                float fT = fwidth(T);
                float pn = floor(uu);
                float m6 = uu - pn;
                float4 sA = step(float4(0.26, 0.35, 0.57, 0.67), m6.xxxx);
                float sB = step(0.90, m6);
                float idxf = sA.x + sA.y + sA.z + sA.w + sB;
                int idx = (int)idxf;
                float lo = dot(sA, float4(0.26, 0.09, 0.22, 0.10)) + sB * 0.23;
                float wid = 0.26 - 0.17 * sA.x + 0.13 * sA.y - 0.12 * sA.z + 0.13 * sA.w - 0.13 * sB;
                float mloc = (m6 - lo) / wid;                        // 0..1 across this band
                float dlo = (m6 - lo) / fw;                          // pixels from its lower edge
                float dhi = (lo + wid - m6) / fw;                    // and from its upper edge
                bool upper = dhi < dlo;
                float tpx = upper ? -dhi : dlo;                      // pixels to the nearest edge, positive on this band's side
                int idxN = upper ? idx + 1 : idx - 1;
                idxN = idxN > 5 ? 0 : (idxN < 0 ? 5 : idxN);
                float3 cIn = _Ink[idx].rgb;
                float3 cNb = _Ink[idxN].rgb;

                // Where the ink is thin it stops short of the band's upper edge and leaves a vein of water.
                float pnw = pn - 32.0 * floor(pn * (1.0 / 32.0));
                float gi = pnw * 6.0 + idxf;
                float hb = frac(sin(gi * 0.713 + 1.7) * 43758.5453);
                float cspan = clamp((T + 0.18 * (hb - 0.5) - 0.24) / 0.55, 0.32, 1.25);
                float dvein = (cspan - mloc) * wid;
                float aaV = fw + wid * fT * (1.0 / 0.55) + 1e-5;
                float inkmask = smoothstep(-0.75, 0.75, dvein / aaV);
                float veinOn = smoothstep(1.2, 4.0, saturate(1.0 - cspan) * wid / fw);   // a vein only a few pixels wide is not drawn
                inkmask = lerp(1.0, inkmask, veinOn);

                // Density thins toward the end of the ink; the spectrum lights the bands from left to right.
                float mm = saturate(mloc / max(cspan, 0.25));
                float dens = 1.0 - 0.30 * mm * mm - 0.22 * smoothstep(0.80, 1.0, mm);
                float g = SpecAt(P.x);
                float lift = (0.80 + 0.42 * g + 0.20 * _Lvl.y) * (0.55 + 0.45 * _Lvl.z);

                float wIn = smoothstep(-0.75, 0.75, abs(tpx));
                float3 col = lerp(cNb * ((upper ? 1.0 : 0.55) * lift), cIn * (dens * lift), wIn);
                float alpha = lerp(upper ? 0.97 : 0.0, inkmask * (0.97 - 0.18 * mm), wIn);

                // Bands that are only a few pixels wide melt into their mean colour instead of shimmering, and lose their rims.
                float lodmix = smoothstep(0.03, 0.09, fw);
                [branch] if (lodmix > 0.0)
                    col = lerp(col, Flat(uu, fw) * (0.8 * lift), lodmix);
                alpha = lerp(alpha, 0.8, lodmix);
                float keep = (1.0 - lodmix) * smoothstep(2.5, 9.0, min(wid, BandWidth((float)idxN)) / fw);   // rims only between bands wide enough to show them

                // A bright rim where one ink meets the next, and another where the ink meets the water.
                float rim = saturate(1.0 - abs(tpx) / 1.5);
                rim = rim * rim * (3.0 - 2.0 * rim);
                float3 rimCol = lerp((cIn + cNb) * 0.5, float3(1.0, 1.0, 1.0), 0.55);
                float rimGain = (0.55 + g) * (0.7 + 0.3 * _Lvl.z) * (1.0 + 0.3 * _Lvl.w);
                float rimA = saturate(rim * keep * rimGain * 0.95 * (0.4 + 0.6 * saturate(cspan / 0.6)));

                float dtr = dvein / aaV;
                float wr = saturate(1.0 - abs(dtr) / 1.4);
                wr = wr * wr * (3.0 - 2.0 * wr) * saturate(cspan) * saturate((1.0 - cspan) * 8.0) * veinOn;
                float wrA = saturate(wr * keep * 0.6 * (0.6 + 0.8 * g));
                float3 wrCol = lerp(cIn, float3(1.0, 1.0, 1.0), 0.35);

                // Treble: a fine comb of thin bright filaments along the bands, slowly shimmering (never a flash).
                float comb = 0.0;
                [branch] if (_Lvl.x > 0.001)
                {
                    float widPx = wid / fw;
                    float t0 = 1.0 - _Lvl.x * 0.9;
                    [unroll] for (int j = 0; j < 3; j++)
                    {
                        float hs = frac(sin(gi * 1.29898 + (float)(j + 1) * 7.8233) * 43758.5453);
                        float pick = smoothstep(t0, t0 + 0.2, hs);
                        float shim = 0.55 + 0.45 * sin(_Cfg.w * (float)(j + 1) + hs * 6.2832);
                        float along = j == 0 ? 0.2 : (j == 1 ? 0.45 : 0.7);
                        float dd = abs(mloc - along * min(cspan, 1.0)) * widPx;
                        comb += saturate(1.0 - dd / 1.1) * pick * shim;
                    }
                    comb = saturate(comb) * saturate((widPx - 5.0) / 8.0) * _Lvl.x * inkmask;
                }
                float3 combCol = lerp(cIn, float3(1.0, 1.0, 1.0), 0.75);

                // A soft highlight sliding over the water.
                float sh = ((P.x * 0.8 + P.y * 0.6) - _Sheen.x) * (1.0 / 0.7);
                float sheen = exp(-sh * sh) * _Sheen.y;

                float3 rgb = _Water.rgb * _Water.a;
                float a = _Water.a;
                Over(rgb, a, col, alpha);
                Over(rgb, a, combCol, saturate(comb * 0.85));
                Over(rgb, a, wrCol, wrA);
                Over(rgb, a, rimCol, rimA);
                rgb += sheen * a;

                // The drops themselves: a disc of ink with rings, a dark gap around it, a bright rim and a ripple.
                [unroll] for (int m = 0; m < 4; m++)
                {
                    float4 da = _DropA[m];
                    float R = da.z;
                    float2 d = P - da.xy;
                    float r = length(d);
                    [branch] if (R > 0.0 && r < R + 0.34)
                    {
                        float4 db = _DropB[m];
                        float4 dc = _DropC[m];
                        float cov = saturate((R - r) / px + 0.5) * db.a;
                        float uR = saturate(r / R);
                        float tri = abs(frac(uR * 3.0 - dc.x) - 0.5) * 2.0;
                        float aar = 7.0 * px / R + 1e-4;                       // width of one pixel along tri
                        float ringM = smoothstep(0.30 - 0.75 * aar, 0.30 + 0.75 * aar, tri);
                        float shd = 1.0 - 0.22 * uR * uR - 0.20 * ringM * (1.0 - 0.4 * uR);
                        float facing = dot(d, float2(-0.6, 0.8)) / max(r, 1e-4);
                        float3 dcol = db.rgb * (shd * (0.95 + 0.14 * facing));
                        float gap = saturate(1.0 - abs(r - R - 0.012) / 0.011) * db.a * 0.85;
                        Over(rgb, a, _Water.rgb, gap);
                        Over(rgb, a, dcol, cov);
                        float rimD = saturate(1.0 - abs(r - R + 0.004) / (1.8 * px)) * db.a * 0.9;
                        Over(rgb, a, lerp(db.rgb, float3(1.0, 1.0, 1.0), 0.65), rimD);
                        float rip = saturate(1.0 - abs(r - dc.y) / (2.2 * px)) * dc.z;
                        Over(rgb, a, lerp(db.rgb, float3(1.0, 1.0, 1.0), 0.55), rip);
                    }
                }

                // The panel melts away toward its rim in a soft squircle.
                float2 n = P * float2(1.0 / HALF_W, 1.0 / HALF_H);
                n *= n;
                n *= n;
                float fade = 1.0 - smoothstep(0.25, 1.0, n.x + n.y);

                return float4(XrToneMap((half3)(rgb * fade)), a * fade);
            }
            ENDCG
        }
    }
}
