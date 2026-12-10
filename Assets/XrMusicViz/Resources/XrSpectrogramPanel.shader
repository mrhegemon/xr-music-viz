// Spectrogram Panel: a curved wall of light. Every analysis band is one crisp column of cells, the live spectrum
// stands under it as a row of bars in the same columns (with a faint reflection), and the last few seconds pour up
// the wall as a heat map that glows, is lit like soft relief, and is swept by a bright wave on every kick.
// vertex = (x, y, layer): layer 0 waterfall (x along the wall 0..1, y up the wall 0..1),
//          1 live bar (x = band, y = 0 at the foot / 1 at the tip), 2 peak mark (x = band), 3 rail or post,
//          4 reflection of a bar (x = band, y = 0 at the mirror line / 1 at its end), 5 soft light around the frame.
// uv0: bar, reflection and peak mark (corner x, corner y, 0, 0) | rail and glow (height, half thickness, brightness,
//      bass response).
// _History holds heat per band and row (r), _Live holds the bars (r height, g peak hold, b colour level).
// The cells are cut in the fragment shader from a texture that has one column per band, so the history never smears.
// Premultiplied light: quiet cells are clear, so passthrough shows through them.
Shader "XrMusicViz/SpectrogramPanel"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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
            #include "XrCommon.cginc"

            sampler2D _History;     // x: band, y: age. r: heat
            sampler2D _Live;        // x: band. r: bar height, g: peak hold, b: bar colour level
            float4 _Wall;           // half angle of the arc, radius of the arc, foot of the waterfall, top
            float4 _Strip;          // foot of the live bars, their height, history rows, bands in the texture
            float4 _Clock;          // phase between rows, bands across the wall, bass hit, time
            float4 _Tone;           // slow loudness (energy), idle, unused, unused
            float4 _KickA;          // seconds since each of three kick waves began (9 = none)
            float4 _KickS;          // how strong each of them is
            float4 _Heat0;
            float4 _Heat1;
            float4 _Heat2;
            float4 _Heat3;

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
                float4 data : TEXCOORD1;    // x: along, y: up or across, z: colour level or post, w: layer
                float2 extra : TEXCOORD2;   // bar height in metres | peak level
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // The wall curves round the viewer. A positive lift brings a point toward them.
            float3 PanelPoint(float x, float y, float lift)
            {
                float s, c;
                sincos((x - 0.5) * 2.0 * _Wall.x, s, c);
                return float3(s * (_Wall.y - lift), y, c * (_Wall.y - lift) - _Wall.y);
            }

            // Four stops from quiet to loud. Heat is already stretched by the visual, so the stops are fixed.
            float3 PanelHeat(float v)
            {
                float3 c = lerp(_Heat0.rgb, _Heat1.rgb, saturate((v - 0.05) / 0.45));
                c = lerp(c, _Heat2.rgb, saturate((v - 0.45) / 0.35));
                return lerp(c, _Heat3.rgb, saturate((v - 0.86) / 0.14));
            }

            // Kick waves running up the wall. They leave the foot, rise faster than the history scrolls and fade in
            // about a second. x: a crest of light across the whole wall, sharp on its leading edge with a short trail;
            // y: the softer swell just behind it, which lifts the cells it passes over (and leaves empty wall alone).
            float2 KickWave(float up)
            {
                float4 away = up - _KickA * 1.15;
                float4 fade = _KickS * exp(-_KickA * 2.0);
                float4 qc = away / (0.03 - 0.021 * step(0.0, away));
                float4 qb = (away + 0.035) / 0.085;
                float4 crest = exp(-qc * qc) * fade;
                float4 swell = exp(-qb * qb) * fade;
                return float2(crest.x + crest.y + crest.z, swell.x + swell.y + swell.z);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float layer = v.vertex.z;
                float3 p = 0;
                float4 color = 0;
                float4 data = float4(v.vertex.x, v.vertex.y, 0, layer);
                float2 extra = 0;
                float bands = _Strip.w;

                if (layer < 0.5)
                {
                    p = PanelPoint(v.vertex.x, lerp(_Wall.z, _Wall.w, v.vertex.y), 0.0);
                }
                else if (layer < 2.5 || (layer > 3.5 && layer < 4.5))
                {
                    float band = v.vertex.x;
                    float4 live = tex2Dlod(_Live, float4((band + 0.5) / bands, 0.5, 0, 0));
                    if (layer < 1.5)
                    {
                        // One bar per band, in the same column as the cells above it.
                        float x = min((band + lerp(0.09, 0.91, v.a.x)) / _Clock.y, 1.0);
                        float height = max(0.014, live.r * _Strip.y);
                        p = PanelPoint(x, _Strip.x + v.vertex.y * height, 0.08);
                        data = float4(v.a.x, v.vertex.y, live.b, layer);
                        extra = float2(height, live.g);
                    }
                    else if (layer < 2.5)
                    {
                        float x = min((band + lerp(0.14, 0.86, v.a.x)) / _Clock.y, 1.0);
                        float mark = max(0.014, live.g * _Strip.y) + 0.026;
                        p = PanelPoint(x, _Strip.x + mark + (v.a.y - 0.5) * 0.007, 0.085);
                        data = float4(v.a.x, v.a.y, live.g, layer);
                        extra = float2(0, live.g);
                    }
                    else
                    {
                        // The bar's reflection in the floor it stands on: a short mirror image that fades out.
                        float x = min((band + lerp(0.09, 0.91, v.a.x)) / _Clock.y, 1.0);
                        float span = 0.05 + 0.1 * live.r;
                        p = PanelPoint(x, _Strip.x - 0.012 - v.vertex.y * span, 0.08);
                        data = float4(v.a.x, v.vertex.y, live.b, layer);
                        extra = float2(span, live.g);
                    }
                }
                else if (layer < 3.5)
                {
                    p = PanelPoint(v.vertex.x, v.a.x + v.vertex.y * v.a.y, 0.045);
                    color.rgb = lerp(_Heat2.rgb, _Heat3.rgb, _Clock.z) * (1.0 + 0.8 * _Clock.z * v.a.w) * (0.85 + 0.3 * _Tone.x);
                    color.a = saturate(v.a.z + _Clock.z * v.a.w);
                    data.z = step(v.a.y, 0.0001);   // a post, which must not fade out at the wall's ends
                }
                else
                {
                    // Soft light around the frame, along the arc (thickness above zero) or up an end (zero).
                    float along = step(0.0001, v.a.y);
                    p = PanelPoint(v.vertex.x, v.a.x + along * v.vertex.y * v.a.y, 0.03);
                    color.rgb = lerp(_Heat2.rgb, _Heat3.rgb, 0.1 + 0.5 * _Clock.z);
                    color.a = saturate(v.a.z * (0.6 + 0.6 * _Tone.x) + _Clock.z * v.a.w);
                    data.z = 1.0 - along;
                }

                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.color = color;
                o.data = data;
                o.extra = extra;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float layer = i.data.w;
                float x = i.data.x;
                half3 c = i.color.rgb;
                half a = i.color.a;
                half3 add = 0;
                half3 pane = 0;
                half paneA = 0;
                // Taken outside the branches below: derivatives must not sit in flow control.
                float cellWidth = fwidth(x * _Clock.y);

                if (layer < 0.5)
                {
                    float up = i.data.y;
                    float xs = x * _Clock.y;                       // position in bands
                    float band = min(floor(xs), _Strip.w - 1.0);
                    float cell = xs - floor(xs);
                    float age = max(0.0, up * (_Strip.z - 1.0) - _Clock.x);
                    // The cell: one band wide and one row tall, each read at the middle of its texel so nothing leaks
                    // in from its neighbours. The wall scrolls smoothly, but a row only blends into the next one
                    // over the middle of its travel, so the cells keep crisp edges while they move.
                    float row0 = floor(age);
                    float rowNext = min(row0 + 1.0, _Strip.z - 1.0);
                    float column = (band + 0.5) / _Strip.w;
                    float heat0 = tex2Dlod(_History, float4(column, (row0 + 0.5) / _Strip.z, 0, 0)).r;
                    float heat1 = tex2Dlod(_History, float4(column, (rowNext + 0.5) / _Strip.z, 0, 0)).r;
                    float blend = smoothstep(0.32, 0.68, age - row0);
                    float heat = lerp(heat0, heat1, blend);

                    // Smooth reads of the same texture around this pixel: they give the wall relief and its glow.
                    float uc = xs / _Strip.w;
                    float rowV = (age + 0.5) / _Strip.z;
                    float2 tap = float2(1.0 / _Strip.w, 2.0 / _Strip.z);
                    float hR = tex2Dlod(_History, float4(uc + tap.x, rowV, 0, 0)).r;
                    float hL = tex2Dlod(_History, float4(uc - tap.x, rowV, 0, 0)).r;
                    float hU = tex2Dlod(_History, float4(uc, rowV + tap.y, 0, 0)).r;
                    float hD = tex2Dlod(_History, float4(uc, rowV - tap.y, 0, 0)).r;
                    float halo = 0.25 * (hR + hL + hU + hD);
                    float2 reach = tap * 2.6;
                    float wide = 0.25 * (tex2Dlod(_History, float4(uc + reach.x, rowV, 0, 0)).r
                        + tex2Dlod(_History, float4(uc - reach.x, rowV, 0, 0)).r
                        + tex2Dlod(_History, float4(uc, rowV + reach.y, 0, 0)).r
                        + tex2Dlod(_History, float4(uc, rowV - reach.y, 0, 0)).r);

                    c = PanelHeat(heat) * (0.45 + 0.9 * heat);
                    a = smoothstep(0.02, 0.28, heat) * (0.55 + 0.45 * heat);

                    // Relief: the heat is a height field lit from the upper left. A slope that faces the light brightens,
                    // the opposite one dims, and the lit edges of the hottest cells catch a glint.
                    float relief = clamp((0.6 * (hR - hL) + 0.8 * (hD - hU)) * 2.2, -0.6, 0.6);
                    c *= 1.0 + 0.55 * relief * saturate(heat * 1.4);
                    float glint = saturate(relief - 0.25);
                    c += _Heat3.rgb * (glint * glint * 0.62 * heat * smoothstep(0.2, 0.5, heat));

                    // The history recedes: older rows are dimmer and lean toward the quiet colour.
                    float upRow = (row0 + blend + _Clock.x) / (_Strip.z - 1.0);
                    float old = smoothstep(0.3, 1.0, upRow);
                    float peakLight = max(c.r, max(c.g, c.b));
                    c *= 1.0 - 0.34 * old;
                    c = lerp(c, _Heat0.rgb * peakLight, 0.32 * old * old);

                    // A hairline seam between columns keeps neighbouring cells of one colour apart.
                    float seamWidth = max(0.06, cellWidth);
                    float seam = smoothstep(0.0, seamWidth, cell) * smoothstep(0.0, seamWidth, 1.0 - cell);
                    c *= 0.62 + 0.38 * seam;
                    a *= 0.75 + 0.25 * seam;

                    // Light spilling into the clear space around hot cells.
                    float spill = lerp(wide, halo, 0.7);
                    add = PanelHeat(spill) * (max(0.0, spill - 0.17) * (1.0 - 0.65 * a) * 1.15);

                    // A kick sends a wave of light up the wall and flares the newest row. The swell behind the crest lifts
                    // the cells it passes over; the crest is a thin hot line across the cells and the gaps between them.
                    float2 wave = KickWave(up);
                    add += PanelHeat(max(heat, 0.5)) * (wave.y * heat * 1.1);
                    float carry = 0.3 + 0.7 * saturate(heat * 1.2 + halo * 1.6);
                    add += lerp(_Heat2.rgb, _Heat3.rgb, 0.55) * (wave.x * 0.5 * carry);
                    float foot = exp(-up * 22.0) * _Clock.z;
                    c *= 1.0 + 0.7 * foot;
                    add += _Heat3.rgb * (foot * 0.1);

                    // The history leaves the top a whole row at a time, so the cells stay crisp as they go.
                    float fade = (1.0 - smoothstep(0.93, 1.0, upRow)) * smoothstep(0.0, 0.006, x) * smoothstep(0.0, 0.006, 1.0 - x);
                    a *= fade;
                    add *= fade;

                    // The wall is smoked glass: where nothing is lit it is a faint dark pane with its column seams
                    // showing, so the frame reads as a window and a hot cell glows against something.
                    paneA = 0.18 * fade * (1.0 - a);
                    pane = _Heat0.rgb * (0.03 + 0.45 * (1.0 - seam)) * paneA;
                }
                else if (layer < 1.5)
                {
                    // Live bar: the wall's own colours climb it, so a tall bar ends in the hottest light.
                    float t = i.data.y;
                    float level = i.data.z;
                    float h = saturate((level * lerp(0.5, 1.12, t) - 0.2) / 0.8);
                    c = PanelHeat(h) * (0.55 + 0.75 * h) * (1.0 + 0.3 * _Clock.z);
                    float cap = smoothstep(1.0 - min(0.5, 0.009 / max(i.extra.x, 0.002)), 1.0, t);
                    c = lerp(c, _Heat3.rgb * 1.15, cap * 0.75);
                    a = lerp(0.14, 0.95, t * t) * (0.7 + 0.3 * level);
                    a = lerp(a, 0.98, cap);
                    a *= smoothstep(0.0, 0.1, i.data.x) * smoothstep(0.0, 0.1, 1.0 - i.data.x);
                }
                else if (layer < 2.5)
                {
                    float2 q = abs(i.data.xy * 2.0 - 1.0);
                    c = _Heat3.rgb;
                    a = (0.3 + 0.6 * i.extra.y) * (1.0 - smoothstep(0.75, 1.0, q.x)) * (1.0 - smoothstep(0.45, 1.0, q.y));
                }
                else if (layer < 3.5)
                {
                    float edge = smoothstep(0.0, 0.035, x) * smoothstep(0.0, 0.035, 1.0 - x);
                    a *= saturate(1.5 - 1.5 * i.data.y * i.data.y) * lerp(edge, 1.0, i.data.z);
                }
                else if (layer < 4.5)
                {
                    // The reflection: the bar's own colour, dim, fading with distance from the foot.
                    float t = i.data.y;
                    float level = i.data.z;
                    float h = saturate((level * 0.9 - 0.2) / 0.8);
                    c = PanelHeat(h) * (0.5 + 0.6 * h);
                    a = 0.36 * (1.0 - t) * (1.0 - t) * (0.45 + 0.55 * level);
                    a *= smoothstep(0.0, 0.12, i.data.x) * smoothstep(0.0, 0.12, 1.0 - i.data.x);
                }
                else
                {
                    // Light around the frame: a bright thread close to the frame with a faint skirt, so it reads as lit
                    // edges and not as haze. It lights the empty space and hides nothing behind it.
                    float across2 = i.data.y * i.data.y;
                    float edge = smoothstep(0.0, 0.04, x) * smoothstep(0.0, 0.04, 1.0 - x);
                    float glow = (0.7 * exp(-13.0 * across2) + 0.3 * exp(-3.0 * across2)) * i.color.a * lerp(edge, 1.0, i.data.z);
                    return half4(XrToneMap(i.color.rgb * glow), 0);
                }

                return half4(XrToneMap(c) * a + add + pane, (a + paneA) * 0.8);
            }
            ENDCG
        }
    }
}
