// A twelve-fold mandala drawn from signed distances, for MandalaVisual. One mesh and one draw call:
// the outer rings (petals, gold petals behind them, scallops, spectrum crown) on a shallow dome, and a heart
// held in front of them.
// The plane is folded into one 15 degree half-sector, so each shape is computed once and appears 24 times.
// Edges are one pixel wide (from fwidth). Colour is added as light and alpha covers only what is drawn,
// so it glows on black and stays readable over passthrough. The great petals are filled with light that is
// strongest along their edges and spills out over the gaps; each kick sends a ripple outward that pushes the
// rings with it.
Shader "XrMusicViz/Mandala"
{
    Properties
    {
        _ColPetal ("Petals", Color) = (1, 0.15, 0.65, 1)
        _ColUnder ("Gold petals", Color) = (1, 0.72, 0.12, 1)
        _ColLine ("Line work", Color) = (0.1, 0.85, 1, 1)
        _ColTip ("Tips and beads", Color) = (1, 0.78, 0.6, 1)
        _ColHeart ("Heart", Color) = (1, 0.55, 0.15, 1)
        _ColWeave ("Core weave", Color) = (0.33, 0.52, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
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

            #define SECTOR 0.52359878        // 30 degrees: twelve petals
            #define HALF_SECTOR 0.26179939

            half4 _ColPetal;
            half4 _ColUnder;
            half4 _ColLine;
            half4 _ColTip;
            half4 _ColHeart;
            half4 _ColWeave;

            float4 _Spin;        // radians: x inner rings, y petals, z scallops, w crown
            float4 _SpinCore;    // x heart lotus, y weave (radians), z = 1 / core swell
            float4 _Petal;       // petal arcs: x centre along the axis, y arc radius, z arc centre offset, w tip radius
            float4 _Under;       // the same for the gold petals behind them
            float4 _Lotus;       // the same for the heart lotus
            float4 _Bud;         // the same for the buds between its petals
            float4 _Level;       // 0..1: x bass, y low mid, z mid, w high mid
            float4 _Hit;         // 0..1: x kick, y snap, z spark, w light on the tips (treble)
            float4 _Core;        // x bindu radius, y weave circle radius, z weave stroke, w rim stroke
            float4 _WaveAt;      // radii of up to three waves of light leaving the centre
            float4 _WaveAmp;     // their strengths
            float4 _Lum;         // light: x fill of the great petals, y glow round them, z fill of the gold petals, w glow of the crown
            float4 _Warp;        // x scale of the outer rings (below 1 swells them), y how far a ripple pushes them, in metres, z flash of the whole outer pattern
            float4 _Crown[8];    // spectrum ticks: rgb linear light, a = outer end radius
            float _CrownPeak[8]; // radius of each tick's peak mark

            struct appdata { float4 vertex : POSITION; float3 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            // uv.xy is the place in the mandala in metres; uv.z is 1 on the core and 0 outside it.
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

            // Turns by spin, then folds onto the nearest petal axis: the angle from it, 0..15 degrees.
            float FoldAngle(float a, float spin)
            {
                float t = (a + spin) / SECTOR;
                return abs(t - floor(t + 0.5)) * SECTOR;
            }

            // Place in the folded frame: x runs out along the axis, y away from it (never negative).
            float2 Folded(float r, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return float2(c, s) * r;
            }

            // The same place seen from the axis half way between two petals.
            float2 Between(float2 q)
            {
                return float2(0.9659258 * q.x + 0.2588190 * q.y, 0.2588190 * q.x - 0.9659258 * q.y);
            }

            // Distance to a pointed petal on the axis: where two circles overlap. Only the arc that
            // matters in the folded half is needed.
            float PetalDistance(float2 q, float4 shape)
            {
                return length(float2(q.x - shape.x, q.y + shape.z)) - shape.y;
            }

            // Coverage of the inside of a shape at signed distance d, with a one pixel edge.
            float Inside(float d, float px)
            {
                return saturate(0.5 - d / px);
            }

            // Coverage of a stroke of half width w along d = 0.
            float Stroke(float d, float w, float px)
            {
                return saturate(0.5 + (w - abs(d)) / px);
            }

            // A short soft light around a shape that ends at reach.
            float Bloom(float d, float reach)
            {
                float g = saturate(1.0 - max(d, 0.0) / reach);
                return g * g * g;
            }

            // Inside a shape: 1 along its edge, falling to 0 once deeper than reach. Light that pools at the rim.
            float EdgeGlow(float d, float reach)
            {
                float g = saturate(1.0 + d / reach);
                return g * g;
            }

            // Adds light of one colour over coverage k, and covers the background where it is drawn.
            void Add(inout half3 sum, inout half cover, half3 tint, float k, float gain)
            {
                sum += tint * (half)(k * gain);
                cover += (half)(k * saturate(gain));
            }

            // The heart: bindu, lotus, buds, a weave of overlapping circles and a rim. Radius 0.5 m.
            void DrawCore(float r, float a, float px, inout half3 sum, inout half cover)
            {
                float kick = _Hit.x;

                // bindu, its halo and a fine ring around it
                float dBindu = r - _Core.x;
                float hot = saturate(1.0 - r / _Core.x);
                half3 bright = lerp(_ColHeart.rgb, half3(1, 1, 1), (half)(0.15 + 0.75 * hot));
                Add(sum, cover, bright, Inside(dBindu, px), 0.75 + 0.45 * hot + 0.3 * kick);
                Add(sum, cover, _ColHeart.rgb, Bloom(dBindu, 0.09 + 0.08 * kick) * saturate(dBindu / px + 0.5), 0.14 + 0.5 * kick);
                Add(sum, cover, _ColLine.rgb, Stroke(dBindu - 0.017, 0.0024, px), 0.85);

                [branch] if (r < 0.29)
                {
                    float2 q = Folded(r, FoldAngle(a, _SpinCore.x));
                    float root = saturate((r - _Core.x - 0.028) / px + 0.5);

                    // twelve small petals that light up with the kick
                    float d = PetalDistance(q, _Lotus);
                    float body = Inside(d, px) * root;
                    float along = saturate((q.x - 0.07) / (_Lotus.w - 0.07));
                    Add(sum, cover, _ColHeart.rgb, body, (0.05 + 0.45 * kick + 0.1 * _Level.x) * (1.0 - 0.6 * along));
                    Add(sum, cover, _ColHeart.rgb, Stroke(d, 0.0027 + 0.003 * kick, px) * root, 0.9 + 0.5 * kick);
                    Add(sum, cover, _ColHeart.rgb, Stroke(d + 0.014, 0.0016, px) * root, 0.35 + 0.4 * _Level.x);

                    // buds between them, hidden where a petal lies in front
                    float2 u = Between(q);
                    float du = PetalDistance(u, _Bud);
                    float open = (1.0 - body) * root;
                    Add(sum, cover, _ColPetal.rgb, Inside(du, px) * open, 0.07 + 0.25 * _Level.x);
                    Add(sum, cover, _ColPetal.rgb, Stroke(du, 0.0024, px) * open, 0.85 + 0.4 * _Level.x);
                    float dSeed = length(u - float2(_Bud.w + 0.011, 0.0)) - 0.0055;
                    Add(sum, cover, _ColTip.rgb, Inside(dSeed, px), 0.8);
                }

                // a ring, and springing from it the weave: arcs that cross their neighbours into a lace
                Add(sum, cover, _ColLine.rgb, Stroke(r - 0.29, 0.0027, px), 0.75 + 0.35 * _Level.y);

                [branch] if (r > 0.27 && r < 0.492)
                {
                    float2 q = Folded(r, FoldAngle(a, _SpinCore.y));
                    float root = saturate((r - 0.29) / px + 0.5) * saturate((0.49 - r) / px + 0.5);   // ring to rim
                    float d1 = length(q - float2(0.364, 0.0)) - _Core.y;
                    float d2 = length(q - float2(0.315233, 0.182)) - _Core.y;   // the neighbour, 30 degrees on
                    float dw = min(abs(d1), abs(d2));
                    Add(sum, cover, _ColWeave.rgb, Stroke(dw, _Core.z, px) * root, 0.8 + 0.6 * _Level.y);
                    Add(sum, cover, _ColWeave.rgb, Stroke(d1 + 0.034, 0.0014, px) * root, 0.35 + 0.35 * _Level.y);
                    Add(sum, cover, _ColWeave.rgb, Bloom(dw, 0.026) * root, 0.06 + 0.2 * _Level.y);
                    // a wash where two circles overlap
                    Add(sum, cover, _ColWeave.rgb, Inside(max(d1, d2), px) * root, 0.02 + 0.1 * _Level.y);

                    // a jewel in each circle and a small one between neighbours
                    float dj = length(q - float2(0.364, 0.0)) - (0.01 + 0.011 * _Level.x);
                    Add(sum, cover, _ColTip.rgb, Inside(dj, px), 0.55 + 0.6 * _Level.y);
                    float dk = length(Between(q) - float2(0.455, 0.0)) - 0.0075;
                    Add(sum, cover, _ColHeart.rgb, Inside(dk, px), 0.8);
                }

                // rim of the core, thickening on the kick
                Add(sum, cover, _ColPetal.rgb, Stroke(r - 0.49, _Core.w, px), 0.6 + 0.6 * kick);
            }

            // Everything outside the core, in rings from 0.5 m to 1.45 m. rr is the true distance from the
            // centre; r is the same place after a ripple has pushed the rings about (and the kick has swelled them).
            void DrawOuter(float rr, float a, float px, inout half3 sum, inout half cover)
            {
                float kick = _Hit.x;
                bool rippling = _WaveAmp.x + _WaveAmp.y + _WaveAmp.z > 0.001;
                float r = rr * _Warp.x;
                [branch] if (rippling)
                {
                    float3 away = rr - _WaveAt.xyz;
                    float3 push = exp(-away * away * 200.0) * _WaveAmp.xyz;
                    r -= _Warp.y * (push.x + push.y + push.z);
                }

                [branch] if (r < 0.64)
                {
                    float f = FoldAngle(a, _Spin.x);
                    // the heart's light spills over the first rings
                    Add(sum, cover, _ColPetal.rgb, Bloom(r - 0.5, 0.12), 0.02 + 0.14 * kick);
                    Add(sum, cover, _ColLine.rgb, Stroke(r - 0.575, 0.0026 + 0.004 * _Level.y, px), 0.7 + 0.5 * _Level.y);
                    Add(sum, cover, _ColLine.rgb, Stroke(r - 0.632, 0.0024, px), 0.8);

                    // 48 pearls strung between the two rings
                    float fm = abs(abs(f - HALF_SECTOR * 0.5) - HALF_SECTOR * 0.25);
                    float dp = length(float2(fm * r, r - 0.602)) - (0.0068 + 0.005 * _Level.y);
                    Add(sum, cover, _ColTip.rgb, Inside(dp, px), 0.35 + 0.8 * _Level.y);
                    Add(sum, cover, _ColTip.rgb, Bloom(dp, 0.012) * saturate(dp / px + 0.5), 0.1 + 0.3 * _Level.y);
                }

                [branch] if (r > 0.625 && r < 1.17)
                {
                    float tipLight = _Hit.w;
                    float2 q = Folded(r, FoldAngle(a, _Spin.y));
                    float root = saturate((r - 0.632) / px + 0.5);   // petals spring from the ring
                    float d = PetalDistance(q, _Petal);
                    float body = Inside(d, px) * root;
                    float along = saturate((q.x - 0.64) / (_Petal.w - 0.64));
                    float tip = along * along;
                    tip *= tip;

                    // the gold petals behind, seen in the gaps and shaded where a great petal lies over them
                    float2 u = Between(q);
                    float du = PetalDistance(u, _Under);
                    float open = (1.0 - body) * root;
                    float rise = saturate((u.x - 0.7) / (_Under.w - 0.7));
                    float shade = 0.3 + 0.7 * saturate(d / 0.07);
                    float gold = Inside(du, px) * open;
                    Add(sum, cover, _ColUnder.rgb, gold, _Lum.z * (0.25 + 1.0 * EdgeGlow(du, 0.045)) * (0.3 + 0.7 * rise) * shade);
                    Add(sum, cover, _ColUnder.rgb, Stroke(du, 0.0032, px) * open, 0.95 + 0.6 * _Level.w);
                    Add(sum, cover, _ColUnder.rgb, Stroke(du + 0.024, 0.0016, px) * open, 0.35 + 0.5 * _Level.w);
                    half3 paleGold = lerp(_ColUnder.rgb, half3(1, 1, 1), (half)0.5);
                    float goldRib = Stroke(u.y, 0.0014, px) * saturate((_Under.w - 0.05 - u.x) / px + 0.5) * Inside(du + 0.012, px) * open;
                    Add(sum, cover, paleGold, goldRib * saturate((u.x - 0.78) / 0.06), 0.55 + 0.4 * _Lum.z);
                    float dBud = length(u - float2(_Under.w + 0.022, 0.0)) - (0.0065 + 0.008 * tipLight);
                    Add(sum, cover, paleGold, Inside(dBud, px), 0.45 + 1.0 * tipLight);
                    Add(sum, cover, _ColUnder.rgb, Bloom(du, 0.04) * saturate(du / px + 0.5) * open, 0.18 * _Lum.z);

                    // the great petals: a fill of light that pools along the edge, three nested outlines and a midrib
                    half3 inkRoot = lerp(_ColLine.rgb, _ColPetal.rgb, (half)saturate(along * 2.4));
                    half3 inkTip = lerp(_ColPetal.rgb, _ColTip.rgb, (half)saturate(0.1 + tip * (0.4 + 1.3 * tipLight)));
                    half3 fill = lerp(inkRoot, inkTip, (half)along);
                    Add(sum, cover, fill, body, _Lum.x * (0.35 + 1.05 * EdgeGlow(d, 0.1)) * (0.6 + 0.4 * along));
                    half3 rimColour = lerp(_ColPetal.rgb, _ColTip.rgb, (half)saturate(tip * (0.25 + 1.5 * tipLight)));
                    Add(sum, cover, rimColour, Stroke(d, 0.0036 + 0.0045 * _Hit.y, px) * root, 1.0 + 0.4 * _Level.z + 0.9 * tip * tipLight + 0.5 * kick);
                    Add(sum, cover, _ColPetal.rgb, Stroke(d + 0.032, 0.0021, px) * root, 0.45 + 0.8 * _Level.z);
                    Add(sum, cover, _ColLine.rgb, Stroke(d + 0.062, 0.0017, px) * root, 0.25 + 0.7 * _Level.z + 0.4 * _Hit.y);
                    float rib = Stroke(q.y, 0.0016, px) * root * saturate((_Petal.w - 0.13 - q.x) / px + 0.5);
                    Add(sum, cover, _ColLine.rgb, rib, 0.55);
                    // and the light spills out of them over the gaps
                    Add(sum, cover, _ColPetal.rgb, Bloom(d, 0.07) * saturate(d / px + 0.5) * root, _Lum.y);

                    // treble pours light into the points
                    Add(sum, cover, _ColTip.rgb, body * tip, 0.04 + 0.95 * tipLight);
                    float dTip = length(q - float2(_Petal.w + 0.028, 0.0)) - (0.01 + 0.012 * _Hit.z);
                    Add(sum, cover, _ColTip.rgb, Inside(dTip, px), 0.55 + 0.8 * tipLight);
                    Add(sum, cover, _ColTip.rgb, Bloom(dTip, 0.075) * saturate(dTip / px + 0.5), 0.08 + 0.5 * tipLight);
                }

                // scalloped border with a bead in every notch
                [branch] if (r > 1.07 && r < 1.18)
                {
                    float f = FoldAngle(a, _Spin.z);
                    float arch = r - (1.112 + 0.03 * sin(12.0 * f));
                    Add(sum, cover, _ColLine.rgb, Stroke(arch, 0.0027 + 0.0028 * _Level.w, px), 0.75 + 0.6 * _Level.w);
                    Add(sum, cover, _ColUnder.rgb, Stroke(arch + 0.018, 0.0016, px), 0.6);
                    float notch = min(f, HALF_SECTOR - f);
                    float dn = length(float2(notch * r, r - 1.142)) - (0.0062 + 0.006 * _Hit.z);
                    Add(sum, cover, _ColTip.rgb, Inside(dn, px), 0.3 + 0.9 * _Hit.w);
                }

                // the crown: the spectrum, mirrored into every half-sector (lows on the ring's own twelve axes)
                [branch] if (r > 1.15)
                {
                    float f = FoldAngle(a, _Spin.w);
                    float slot = min(f * (8.0 / HALF_SECTOR), 7.0);
                    int n = (int)slot;
                    float across = abs(f - (floor(slot) + 0.5) * (HALF_SECTOR / 8.0)) * r;
                    float4 tick = _Crown[n];
                    float dBar = max(across - 0.0085, max(1.172 - r, r - tick.a));
                    float grow = saturate((r - 1.172) / max(tick.a - 1.172, 0.02));
                    half3 light = (half3)tick.rgb;
                    // each bar is dim at its root and hot at its end, capped with a bright line
                    Add(sum, cover, light * (half)(0.45 + 0.85 * grow), Inside(dBar, px), 1.0);
                    half3 cap = lerp(light, half3(1, 1, 1) * max(light.r, max(light.g, light.b)), (half)0.5);
                    Add(sum, cover, cap, Stroke(r - tick.a + 0.002, 0.0024, px) * Inside(across - 0.0085, px), 0.9);
                    // behind it a faint ghost of the highest the bar has been lately, ending in a thin line
                    float dGhost = max(across - 0.0085, max(1.172 - r, r - _CrownPeak[n]));
                    Add(sum, cover, light, Inside(dGhost, px), 0.12);
                    Add(sum, cover, cap, Stroke(r - _CrownPeak[n], 0.0016, px) * Inside(across - 0.0085, px), 0.4);
                    Add(sum, cover, light, Bloom(dBar, 0.04) * saturate(dBar / px + 0.5), _Lum.w);
                    Add(sum, cover, _ColLine.rgb, Stroke(r - 1.162, 0.0014, px), 0.4);
                }

                // Each kick throws a ring of light that brightens whatever it crosses and pushes it outward.
                [branch] if (rippling)
                {
                    float3 gap = abs(rr - _WaveAt.xyz);
                    float3 lobe = saturate(1.0 - gap * 6.5);
                    float wave = dot(lobe * lobe, _WaveAmp.xyz);
                    sum *= (half)(1.0 + 2.2 * wave);
                    float ring = dot(saturate(0.5 + (0.0048 - gap) / px), _WaveAmp.xyz);
                    Add(sum, cover, _ColHeart.rgb, ring, 0.8);
                    Add(sum, cover, _ColHeart.rgb, wave * wave, 0.05);
                }
                sum *= (half)_Warp.z;
            }

            half4 frag (v2f i) : SV_Target
            {
                bool core = i.uv.z > 0.5;
                float2 p = i.uv.xy * (core ? _SpinCore.z : 1.0);
                float px = max(length(fwidth(p)) * 0.7071, 1e-5);
                float r = length(p);
                float a = atan2(p.y, abs(p.x) < 1e-6 ? 1e-6 : p.x);

                half3 sum = half3(0, 0, 0);
                half cover = 0;
                [branch] if (core)
                    DrawCore(r, a, px, sum, cover);
                else
                    DrawOuter(r, a, px, sum, cover);

                // premultiplied light: rgb is added, alpha only hides what lies behind the pattern
                return half4(XrToneMap(sum), saturate(cover));
            }
            ENDCG
        }
    }
}
