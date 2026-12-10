// Ripple Terrain: one static mesh shaped entirely in the vertex shader. A mirrored spectrum raises mountains
// round the rim (bass at the far side), a spire of light stands in the middle and climbs with the kick, every kick
// lifts the whole surface and sends a ring of light over it, and the surface is drawn as contour rings (every
// fifth one a glowing major), spokes, a faint skin and drifting motes.
// vertex = (radius 0..1, turn 0..1 with 0.5 at the far side, layer)
//   layer 0 ring, 1 spoke, 2 skin, 3 mote, 4 core, 5 wave ring (x = which ripple), 6 beam (x = along it)
// uv0 = rings and spokes: (side -1/+1, radius where a spoke starts, ring weight)
//       motes and core: (corner x, corner y, seed, phase); wave rings and beam: (side -1/+1)
// Colours are linear and may exceed 1. Additive light; alpha keeps the coverage for passthrough.
Shader "XrMusicViz/RippleTerrain"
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

            float4 _RtRipple[12];   // radius m, height m, half width m, kind (0 kick, 1 mid)
            float4 _RtMountain[24]; // x: spectrum level, far side to near side
            float4 _RtSwell[32];    // x: swell height, middle to rim
            float4 _RtRamp[8];
            float4 _RtWave;         // idle phase, spire height, idle ripple height, mote clock
            float4 _RtTone;         // bass hit, mid hit, treble hit, treble level
            float4 _RtSize;         // radius, mountain height, gain
            float4 _RtMood;         // lift of the whole surface (m), height of the beam over the spire (m)

            struct appdata
            {
                float4 vertex : POSITION;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 data : TEXCOORD1; // lines: across, core edge, 0, halo; skin: z = 1; sprites: corner, z = 2
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 RtColor(float t)
            {
                float f = saturate(t) * 7.0;
                int i = (int)min(f, 6.0);
                return lerp(_RtRamp[i].rgb, _RtRamp[i + 1].rgb, f - i);
            }

            // Height at radius q (0..1) and turn t, and how much of a passing crest is there (kick, mid).
            float RtHeight(float q, float t, out float2 crest)
            {
                float theta = (t - 0.5) * 6.2831853;
                float r = q * _RtSize.x;

                // Mountains: the spectrum mirrored round the rim, with only a slight roughness so the bands show.
                float f = abs(frac(t) - 0.5) * 46.0;
                int i = (int)min(f, 22.0);
                float k = saturate(f - i);
                float level = lerp(_RtMountain[i].x, _RtMountain[i + 1].x, k * k * (3.0 - 2.0 * k));
                float rim = smoothstep(0.56, 0.86, q) * (1.0 - 0.55 * smoothstep(0.9, 1.0, q));
                float crag = 0.93 + 0.07 * sin(13.0 * theta + 2.0 * sin(5.0 * theta));
                float h = rim * (0.12 + 0.88 * level) * crag * _RtSize.y * (1.0 + 0.4 * _RtTone.x);

                // The bass of the last second rolling outward, the lift of the whole surface on a kick, and the
                // spire: a narrow peak on a low shoulder.
                float s = saturate(q) * 31.0;
                int j = (int)min(s, 30.0);
                h += lerp(_RtSwell[j].x, _RtSwell[j + 1].x, saturate(s - j)) * (1.0 - 0.55 * saturate(q));
                h += _RtMood.x * (1.0 - 0.6 * saturate(q));
                h += _RtWave.y * (0.62 * exp(-r * r * 240.0) + 0.38 * exp(-r * r * 30.0));
                h += _RtWave.z * sin(13.0 * r - _RtWave.x) * smoothstep(0.0, 0.2, r) * (1.0 - smoothstep(0.7, 1.0, q));

                // Crests with a shallow trough behind them.
                float lobe = 1.0 + 0.16 * sin(5.0 * theta) * smoothstep(0.3, 0.6, r);
                crest = float2(0.0, 0.0);
                for (int n = 0; n < 12; n++)
                {
                    float4 ripple = _RtRipple[n];
                    float w = max(ripple.z, 0.001);
                    float a = (r - ripple.x) / w;
                    float b = (r - ripple.x + 1.9 * w) / (1.3 * w);
                    float top = saturate(1.0 - a * a);
                    float dip = saturate(1.0 - b * b);
                    float height = ripple.y * lerp(lobe, 1.0, ripple.w);
                    h += height * (top * top - 0.45 * dip * dip);
                    crest += height * top * top * float2(1.0 - ripple.w, ripple.w);
                }

                return h;
            }

            float3 RtPlace(float q, float t, float h)
            {
                float s, c;
                sincos((t - 0.5) * 6.2831853, s, c);
                float r = q * _RtSize.x;
                return float3(s * r, h, c * r);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float layer = v.vertex.z;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float pixelAtOneMetre = 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float pulse = _RtTone.x;
                float gain = _RtSize.z;
                float2 crest;
                float2 ignored;

                if (layer > 4.5)
                {
                    float3 world;
                    float3 along;
                    float coreWidth;
                    float4 color;
                    if (layer < 5.5)
                    {
                        // A ring of light riding each crest over the whole surface.
                        int n = (int)(v.vertex.x + 0.5);
                        float4 ripple = _RtRipple[n];
                        float life = saturate(ripple.y / 0.07);
                        if (life < 0.02)
                        {
                            o.pos = float4(0.0, 0.0, 0.0, 1.0);
                            o.data = float4(0.0, 1.0, 0.0, 0.0);
                            return o;
                        }

                        float t = v.vertex.y;
                        float q = ripple.x / _RtSize.x;
                        float nt = t + 1.0 / 96.0;
                        float h = RtHeight(q, t, crest);
                        float nh = RtHeight(q, nt, ignored);
                        world = mul(unity_ObjectToWorld, float4(RtPlace(q, t, h + 0.006), 1.0)).xyz;
                        along = mul(unity_ObjectToWorld, float4(RtPlace(q, nt, nh + 0.006), 1.0)).xyz - world;
                        float kind = ripple.w;
                        coreWidth = (0.0042 + 0.0042 * life) * lerp(1.0, 0.7, kind) * (1.0 + 0.45 * pulse * (1.0 - kind)) * scale;
                        float3 hue = kind > 0.5 ? RtColor(0.6 + 0.25 * saturate(q)) : RtColor(0.03 + 0.4 * saturate(q));
                        hue = lerp(hue, float3(1.0, 1.0, 1.0), 0.35);
                        color = float4(hue * ((1.1 + 1.3 * life) * gain), life * 0.95);
                    }
                    else
                    {
                        // A needle of light over the peak that flares with every kick.
                        float h0 = RtHeight(0.0, 0.5, crest);
                        float3 baseWorld = mul(unity_ObjectToWorld, float4(0.0, h0 + 0.02, 0.0, 1.0)).xyz;
                        float3 up = mul((float3x3)unity_ObjectToWorld, float3(0.0, 1.0, 0.0));
                        float along01 = v.vertex.x;
                        world = baseWorld + up * (_RtMood.y * along01);
                        along = up;
                        coreWidth = (0.0045 + 0.007 * pulse) * scale;
                        float fade = (1.0 - along01) * (1.0 - along01);
                        float3 hue = lerp(RtColor(0.02), float3(1.0, 1.0, 1.0), 0.65 - 0.4 * along01);
                        color = float4(hue * ((1.3 + 1.6 * pulse) * gain), saturate(fade * (0.2 + 0.8 * pulse)));
                    }

                    float3 toEye = _WorldSpaceCameraPos - world;
                    float3 side = cross(along, toEye);
                    side *= rsqrt(max(dot(side, side), 1e-14));
                    float seen = max(coreWidth, length(toEye) * pixelAtOneMetre * 0.9);
                    float wide = seen * 2.6;
                    world += side * (v.uv.x * wide);
                    o.color = color;
                    o.data = float4(v.uv.x, seen / wide, 0.0, 1.0);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                    return o;
                }

                float q = v.vertex.x;
                float t = v.vertex.y;
                float h = RtHeight(q, t, crest);

                if (layer > 2.5)
                {
                    float3 centre;
                    float radius;
                    float4 color;
                    if (layer > 3.5)
                    {
                        // The hot tip of the spire.
                        centre = float3(0.0, h + 0.03, 0.0);
                        radius = 0.075 + 0.09 * pulse;
                        color = float4(lerp(RtColor(0.02), float3(1.0, 1.0, 1.0), 0.5) * ((1.4 + 1.8 * pulse) * gain), 0.8);
                    }
                    else
                    {
                        // Motes lift off the surface and fade; treble hits light some of them up.
                        float seed = v.uv.z;
                        float cycle = frac(v.uv.w + _RtWave.w * (0.6 + 0.8 * seed));
                        float spark = _RtTone.z * step(0.55, seed);
                        centre = RtPlace(q, t, h + 0.02 + cycle * (0.07 + 0.2 * seed));
                        radius = 0.015 + 0.016 * seed + 0.026 * spark;
                        color = float4(RtColor(0.55 + 0.45 * v.uv.w) * (1.3 + 1.6 * spark),
                            sin(3.14159265 * cycle) * saturate(0.26 + 0.6 * _RtTone.w + spark));
                    }

                    float3 view = mul(UNITY_MATRIX_V, mul(unity_ObjectToWorld, float4(centre, 1.0))).xyz;
                    float wide = max(radius * scale, length(view) * pixelAtOneMetre * 1.5);
                    color.a *= radius * scale / wide;
                    view.xy += v.uv.xy * wide;
                    o.pos = mul(UNITY_MATRIX_P, float4(view, 1.0));
                    o.color = color;
                    o.data = float4(v.uv.xy, 2.0, 0.0);
                    return o;
                }

                // Colour: warm in the middle to cool at the rim, white on the peaks, hot on crests.
                float r = q * _RtSize.x;
                float cb = saturate(crest.x / 0.13);
                float cm = saturate(crest.y / 0.055);
                float rise = saturate(h / _RtSize.y);
                float spire = exp(-r * r * 140.0) * saturate(_RtWave.y / 0.2);
                // The near half of the rim carries the highs: a treble hit sparkles there.
                float spark = _RtTone.z * smoothstep(0.7, 1.0, q) * smoothstep(0.3, 1.0, abs(frac(t) - 0.5) * 2.0);
                float3 hue = RtColor(0.06 + 0.88 * q);
                hue = lerp(hue, RtColor(0.02), cb * 0.55);
                hue = lerp(hue, RtColor(0.55), cm * 0.5);
                hue = lerp(hue, float3(1.0, 1.0, 1.0), saturate(0.4 * rise * rise + 0.55 * spire + 0.3 * spark));
                float light = 0.7 + 0.8 * rise + 1.1 * cb + 0.8 * cm + 0.5 * pulse + 0.9 * spark;
                light *= (1.0 - 0.2 * saturate(cos((t - 0.5) * 6.2831853) * q)) * gain;

                float3 world = mul(unity_ObjectToWorld, float4(RtPlace(q, t, h), 1.0)).xyz;
                if (layer > 1.5)
                {
                    float skin = (0.04 + 0.12 * rise + 0.2 * cb + 0.08 * cm + 0.3 * spire + 0.05 * pulse) *
                        (1.0 - smoothstep(0.93, 1.0, q));
                    o.color = float4(hue * (light * 0.8), skin);
                    o.data = float4(0.0, 0.0, 1.0, 0.0);
                }
                else
                {
                    // A camera-facing line: find the next point along it and push sideways.
                    float spoke = step(0.5, layer);
                    float weight = (1.0 - spoke) * v.uv.z;
                    float nq = q + 0.02 * spoke;
                    float nt = t + (1.0 - spoke) / 144.0;
                    float nh = RtHeight(nq, nt, ignored);
                    float3 along = mul(unity_ObjectToWorld, float4(RtPlace(nq, nt, nh), 1.0)).xyz - world;
                    float3 toEye = _WorldSpaceCameraPos - world;
                    float3 side = cross(along, toEye);
                    side *= rsqrt(max(dot(side, side), 1e-14));
                    float core = lerp(0.0032 + 0.003 * weight + 0.004 * cb + 0.0015 * cm, 0.002, spoke) * (1.0 + 0.45 * pulse) * scale;
                    float seen = max(core, length(toEye) * pixelAtOneMetre * lerp(1.0, 0.75, spoke));
                    float halo = (1.0 - spoke) * saturate(weight + 1.3 * cb);
                    float wide = seen * (1.0 + 1.7 * halo);
                    world += side * (v.uv.x * wide);
                    float alpha = lerp(0.82 + 0.18 * weight, 0.5 * smoothstep(v.uv.y, v.uv.y + 0.14, q), spoke);
                    o.color = float4(hue * (light * lerp(0.9 + 0.4 * weight, 0.7, spoke)), alpha);
                    o.data = float4(v.uv.x, seen / wide, 0.0, halo);
                }

                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 rgb = i.color.rgb;
                float alpha = i.color.a;
                if (i.data.z > 1.5)
                {
                    float r2 = dot(i.data.xy, i.data.xy);
                    float core = exp(-r2 * 14.0);
                    alpha *= (exp(-r2 * 4.0) * 0.55 + core * 0.8) * saturate((1.0 - r2) * 3.0);
                    rgb *= 1.0 + core * 0.4;
                }
                else if (i.data.z < 0.5)
                {
                    // A line: a solid core, then a soft glow where the ribbon is wider than the core.
                    float x = saturate(abs(i.data.x));
                    float edge = max(i.data.y, 0.1);
                    float core = 1.0 - smoothstep(edge * 0.45, edge, x);
                    float glow = (1.0 - x) * (1.0 - x) * i.data.w * 0.6;
                    alpha *= core + glow;
                    float peak = max(rgb.r, max(rgb.g, rgb.b));
                    rgb = lerp(rgb, float3(peak, peak, peak), core * 0.3);
                }

                return half4(XrToneMap((half3)rgb), saturate(alpha));
            }
            ENDCG
        }
    }
}
