// Phosphor Scope: an oscilloscope drawn as light. Every line of it is one mesh and one draw call.
// vertex  = (x, y on the flat glass in metres, z = slot of a copy in a ring buffer)
// normal  = (direction in x, y, brightness weight: how long the beam dwells there)
// uv0     = (direction out x, y, side -1..1 across the ribbon, along 0..1); a dust mote uses uv0.xy as its corner,
//           a bar uses uv0.y as its height above the floor
// uv1     = (kind, parameter). Kinds: 0 trace copy, 1 rose copy, 2 graticule line, 3 channel marker, 4 rim of the
//           glass, 5 dust, 7 bar of the spectrum. The parameter of a line is its half width in metres, of a dust mote
//           its radius, of a trace point its height as a share of the reach (-1..1).
// The glass is curved: barrel-shaped, and its edges fall away from the viewer. Copies of the trace and of the rose
// live in ring buffers; the head slot arrives as a uniform and each copy ages here, so the CPU never moves old
// data. Light is additive; alpha keeps the coverage for passthrough. The dark tube behind it is XrPhosphorGlass.
Shader "XrMusicViz/PhosphorScope"
{
    Properties
    {
        _Core ("Hot core", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            float _Core;
            float4 _Ring;      // trace ring: head slot, phase 0..1, ghosts written, copies
            float4 _RingL;     // rose ring: the same
            float4 _Beam;      // core half width (m), swell of the rose (mids) 0..1, graticule glow 0..1, swell of the trace (kick) 0..1
            float4 _Gain;      // light of the live trace, of its ghosts, of the live rose, of its ghosts
            float4 _Look;      // palette position of the live beam and of the oldest ghost, ghost falloff, dust light
            float4 _Rose;      // size of the rose in metres, centre x, centre y
            float4 _Clock;     // -, colour phase of the rose (0..1, wrapped), silence, -
            float4 _Screen;    // half width and half height of the graticule, barrel, bulge
            float4 _Grid;      // graticule light (rgb, linear) and its coverage
            float4 _Wave[4];   // kick rings: radius (m) and light
            float4 _WaveC;     // centre of the rings
            float4 _Bars;      // height of a cell (m), how dark the gap between cells is, glow
            float4 _Ramp[8];   // the palette as linear light

            struct appdata
            {
                float4 vertex : POSITION;
                float3 into : NORMAL;
                float4 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;   // rgb light, coverage
                float4 data : TEXCOORD1;    // ribbon: across, -, hot core, how much wider the glow is drawn; dust: corner; bar: across, height, level, peak
                float4 aux : TEXCOORD2;     // what to draw (0 beam, 1 fine line, 2 rim, 3 dust, 4 bar), swell
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Colours brighter than 1 keep their hue longer than XrToneMap lets them: a dense knot stays coloured.
            float3 ScopeTone (float3 c)
            {
                float m = max(c.r, max(c.g, c.b));
                return m <= 1.0 ? c : lerp(c / m, float3(1, 1, 1), saturate((m - 1.0) * 0.12));
            }

            float3 RampAt (float t)
            {
                float f = saturate(t) * 7.0;
                float whole = floor(f);
                int a = (int)whole;
                int b = min(a + 1, 7);
                return lerp(_Ramp[a].rgb, _Ramp[b].rgb, f - whole);
            }

            // Flat glass to curved: the corners are drawn in a little, and the edges fall away from the viewer.
            float3 Glass (float2 p, float depth)
            {
                float2 n = p / _Screen.xy;
                float2 q = float2(p.x * (1.0 - _Screen.z * n.y * n.y), p.y * (1.0 - _Screen.z * n.x * n.x));
                return float3(q, depth + _Screen.w * dot(n, n));
            }

            // How much a kick ring lights the graticule at p: a band as wide as the ring's glow.
            float WaveBoost (float2 p)
            {
                float d = length(p - _WaveC.xy);
                float sum = 0.0;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float e = (d - _Wave[k].x) / 0.16;
                    sum += _Wave[k].y * exp(-e * e);
                }

                return sum;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.uv1.x;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float pixelAtOneMetre = 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);

                float2 place = v.vertex.xy;     // place on the glass, metres
                float2 dirIn = v.into.xy;
                float2 dirOut = v.uv0.xy;

                if (kind > 6.5)
                {
                    // A bar of the spectrum: a flat quad on the front glass; the shader cuts it into cells.
                    float3 barWorld = mul(unity_ObjectToWorld, float4(Glass(place, 0.004), 1.0)).xyz;
                    o.pos = mul(UNITY_MATRIX_VP, float4(barWorld, 1.0));
                    o.color = float4(RampAt(v.into.z) * v.uv1.y, 1.0);
                    o.data = float4(v.uv0.z, v.uv0.y, v.into.x, v.into.y);
                    o.aux = float4(4.0, 0.0, 0.0, 0.0);
                    return o;
                }

                float depth = 0.02;
                float radius = 0.0;      // half width of the line of light, in metres
                float halo = 1.0;        // how many times wider than that the ribbon is drawn
                float widen = 1.0;       // ... and how much wider than the plain profile the glow is drawn with it
                float minPixels = 1.0;
                float3 light = float3(0, 0, 0);
                float cover = 1.0;
                float hot = 0.0;
                float profile = 1.0;
                float swell = 0.0;
                float reach = 1.0;       // how far a joint may reach, in half widths (the markers keep a sharp mitre)
                float2 n = place / _Screen.xy;
                float vignette = 1.0 - 0.62 * smoothstep(0.35, 1.45, length(n));
                float glow = 0.7 + 0.9 * _Beam.z;

                if (kind < 1.5)
                {
                    // A copy of the trace or of the rose. Its age follows from where it sits behind the head.
                    float isRose = step(0.5, kind);
                    float4 ring = lerp(_Ring, _RingL, isRose);
                    float rank = v.vertex.z <= ring.x ? ring.x - v.vertex.z : ring.x - v.vertex.z + ring.w;
                    float live = step(rank, 0.5);
                    float written = step(rank, ring.z + 0.5);
                    // The copy that has just been left behind fades in from nothing, so the picture never jumps.
                    float arrival = (rank > 0.5 && rank < 1.5) ? ring.y : 1.0;
                    float old = saturate((rank - 1.0 + ring.y) / (ring.w - 1.0)) * (1.0 - live);
                    float ghost = pow(max(1.0 - old, 0.0), lerp(_Look.z, 1.2, isRose)) * arrival * lerp(_Gain.y, _Gain.w, isRose);
                    float fade = lerp(ghost, lerp(_Gain.x, _Gain.z, isRose), live);
                    float weight = v.into.z;
                    float tone;
                    float age;
                    if (isRose < 0.5)
                    {
                        // The beam is violet in the troughs and cyan on the crests, and walks down the palette as it cools.
                        float height = clamp(v.uv1.y, -1.0, 1.0);
                        tone = lerp(saturate(_Look.x + 0.12 * height), _Look.y, pow(old, 0.65));
                        depth = 0.03 + rank * 0.020;
                        // The beam is blanked at the two ends of the sweep, so no ribbon ends in a flat cut (the coverage
                        // goes down with the light, so a passthrough background is not darkened there).
                        cover = smoothstep(0.0, 0.04, min(v.uv0.w, 1.0 - v.uv0.w));
                        age = saturate(old * 4.0);
                        swell = _Beam.w * (1.0 - old);
                    }
                    else
                    {
                        // The colour sweeps along the palette and back, so it is continuous round the closed curve.
                        float sweep = abs(frac(v.uv0.w + _Clock.y) * 2.0 - 1.0);
                        tone = saturate(sweep) * (1.0 - 0.10 * old);
                        depth = 0.03 + rank * 0.030;
                        age = saturate(old * 3.0);
                        swell = _Beam.y * (1.0 - old);
                        // The curve is stored for a rose of size one: it is scaled and put in place here, so every ghost
                        // is as big as the live one however the size has moved since it was drawn.
                        place = _Rose.yz + place * _Rose.x;
                        dirIn *= _Rose.x;
                        dirOut *= _Rose.x;
                    }

                    // The beam and its first few echoes are fat and soft; the older ghosts thin out to fine lines (a soft
                    // ribbon as wide as the live beam folds at every tight turn of a busy waveform, and old ghosts that
                    // wide cost a lot of fill for very little light). The kick swells the glow round the live beam and the
                    // newest echoes of the trace, the mids do the same for the rose; the core itself grows by less than 30 percent.
                    light = RampAt(tone) * (fade * weight * (1.0 + 0.3 * age));
                    hot = live * weight * weight * lerp(1.0, 0.6, isRose);
                    float baseHalo = lerp(lerp(3.8, 4.4, isRose), lerp(2.6, 2.4, isRose), age);
                    halo = baseHalo + lerp(2.2, 1.6, isRose) * swell;
                    widen = halo / baseHalo;
                    minPixels = 0.85;
                    radius = _Beam.x * lerp(1.0, 0.95, isRose) * (1.0 + 0.28 * swell) * lerp(1.0, 0.55, old) * written;
                    profile = 0.0;
                }
                else if (kind < 4.5)
                {
                    radius = v.uv1.y;
                    if (kind < 2.5)
                    {
                        light = _Grid.rgb * (v.into.z * vignette * (glow + 2.4 * WaveBoost(place)));
                        cover = _Grid.a;
                    }
                    else if (kind < 3.5)
                    {
                        light = RampAt(_Look.x) * v.into.z;
                        cover = 0.9;
                        reach = 2.0;
                    }
                    else
                    {
                        light = _Grid.rgb * (v.into.z * (0.6 + 0.8 * _Beam.z));
                        cover = _Grid.a;
                        halo = 1.0;
                        profile = 2.0;
                    }
                }

                float3 local = Glass(place, depth);
                float3 world = mul(unity_ObjectToWorld, float4(local, 1.0)).xyz;

                if (kind > 4.5)
                {
                    // A mote of dust: a quad that always faces the viewer.
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                    float spot = v.uv1.y * scale;
                    float wide = max(spot, length(viewPos) * pixelAtOneMetre * 1.5);
                    float2 corner = v.uv0.xy * 2.0 - 1.0;
                    viewPos.xy += corner * (wide * step(1e-6, spot));
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                    o.color = float4(lerp(RampAt(_Look.x), float3(1, 1, 1), 0.35) * (v.into.z * _Look.w), spot / max(wide, 1e-6));
                    o.data = float4(corner, 0.0, 0.0);
                    o.aux = float4(3.0, 0.0, 0.0, 0.0);
                    return o;
                }

                // A ribbon facing the viewer. At a joint both edges sit the same distance from the strand along the mitre,
                // so the bright core stays on the strand (edges of different reach would push it off the corner and draw an
                // arrowhead). That distance is held to a round join's reach, because a true mitre at a sharp turn would
                // throw a spike out past the corner, and to half of what the shorter of the two segments leaves (the joint
                // at the other end of the segment takes the other half), so the inside of a turn does not fold over itself
                // and add its light twice: on the tight crests of a busy waveform that fold shows as a small white tick.
                float3 toEye = _WorldSpaceCameraPos - world;
                float3 worldIn = mul((float3x3)unity_ObjectToWorld, float3(dirIn, 0.0));
                float3 worldOut = mul((float3x3)unity_ObjectToWorld, float3(dirOut, 0.0));
                float3 sideIn = cross(worldIn, toEye);
                sideIn *= rsqrt(max(dot(sideIn, sideIn), 1e-14));
                float3 sideOut = cross(worldOut, toEye);
                sideOut *= rsqrt(max(dot(sideOut, sideOut), 1e-14));
                float3 miter = sideIn + sideOut;
                float miterLength = dot(miter, miter);
                miter = miterLength > 1e-4 ? miter * rsqrt(miterLength) : sideIn;
                float cosHalf = max(dot(miter, sideIn), 0.05);

                // Nothing is drawn thinner than about a pixel: it fades instead, so it never crawls.
                float metres = radius * scale;
                float shown = step(1e-6, metres);
                float core = max(metres, length(toEye) * pixelAtOneMetre * minPixels);
                float wideRibbon = core * halo;

                float shorter = min(length(worldIn), length(worldOut));
                float innerReach = 0.5 * shorter / (sqrt(max(1.0 - cosHalf * cosHalf, 1e-6)) * max(wideRibbon, 1e-9));
                float stretch = min(min(reach, 1.0 / cosHalf), max(innerReach, 0.25));
                world += miter * (v.uv0.z * wideRibbon * shown * stretch);
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.color = float4(light, cover * metres / max(core, 1e-6));
                o.data = float4(v.uv0.z, 0.0, hot, widen);
                o.aux = float4(profile, swell, 0.0, 0.0);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 rgb = i.color.rgb;
                float peak = max(rgb.r, max(rgb.g, rgb.b));
                float alpha = 0.0;
                float kind = i.aux.x;
                float pixel = fwidth(i.data.y);   // for the bars; zero for everything else
                if (kind < 0.5)
                {
                    // The beam: a hot core in a soft glow. The kick makes the glow brighter and wider, the core stays as it is.
                    float x = saturate(abs(i.data.x));
                    float xs = x * i.data.w;
                    float core = exp(-xs * xs * 24.0);
                    float body = exp(-xs * xs * 7.0);
                    float glow = exp(-xs * 3.6) * (1.0 - x * x);
                    alpha = core * 0.9 + body * 0.5 * (1.0 + 0.5 * i.aux.y) + glow * 0.45 * (1.0 + 1.2 * i.aux.y);
                    rgb += core * i.data.z * _Core * 0.14 * peak;
                }
                else if (kind < 1.5)
                {
                    // A fine line, soft at its sides.
                    float x = saturate(abs(i.data.x));
                    float body = 1.0 - x * x;
                    alpha = body * body;
                }
                else if (kind < 2.5)
                {
                    // The rim: a hard thin edge, and light that fades away toward the inside of the glass.
                    float s = i.data.x;
                    float x = saturate(abs(s));
                    float edge = exp(-x * x * 90.0);
                    float soft = exp(-x * x * 4.0) * (1.0 - x * x);
                    alpha = s > 0.0 ? max(soft, edge) : edge;
                }
                else if (kind < 3.5)
                {
                    // A mote of dust: a white-hot point in a small halo.
                    float2 p = i.data.xy;
                    float r2 = dot(p, p);
                    float core = exp(-r2 * 40.0);
                    float halo = exp(-r2 * 7.0) * 0.40;
                    alpha = (core * 0.95 + halo) * saturate((1.0 - r2) * 3.0);
                    rgb += core * _Core * 0.25 * peak;
                }
                else
                {
                    // A bar of the spectrum: cells of light up to its level, a bright cap where its peak was held.
                    float across = abs(i.data.x);
                    float pitch = _Bars.x;
                    float cellPos = i.data.y / pitch;
                    float cellIndex = floor(cellPos);
                    float within = cellPos - cellIndex;
                    float aa = pixel / pitch + 0.0001;
                    float gapMask = smoothstep(0.0, 0.20 + aa, within) * (1.0 - smoothstep(0.80 - aa, 1.0, within));
                    float lit = smoothstep(0.0, 1.0, saturate((i.data.z - cellIndex * pitch) / pitch));
                    // A cap resting on the floor (a bin with nothing to say) is dimmed, so the floor is not a row of white dots.
                    float cap = (1.0 - saturate(abs(cellIndex - floor(i.data.w / pitch)))) * lerp(0.30, 1.0, smoothstep(0.0, 0.09, i.data.w));
                    float sideMask = 1.0 - smoothstep(0.45, 1.0, across);
                    float shade = 0.55 + 0.45 * saturate(i.data.y / 0.5);
                    float cells = lit * shade * 0.80 + cap * 0.95;
                    alpha = cells * lerp(1.0 - _Bars.y, 1.0, gapMask) * sideMask;
                    rgb = lerp(rgb, float3(peak, peak, peak), cap * 0.55);
                }

                return half4((half3)ScopeTone(rgb), (half)saturate(alpha * i.color.a));
            }
            ENDCG
        }
    }
}
