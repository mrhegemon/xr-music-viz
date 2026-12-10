// Aurora Veil: three curtains of northern light and the sparks along them, one mesh, one draw call.
// The mesh holds parameters rather than positions (see AuroraVeilSim.BuildGeometry); the vertex shader
// folds the drapes, reads the spectrum profile to lift the columns, and billboards the sparks.
// Additive light with coverage in alpha, so it glows on black and stays readable over passthrough.
Shader "XrMusicViz/AuroraVeil"
{
    Properties
    {
        _RayTex ("Rays", 2D) = "gray" {}
    }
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
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"

            sampler2D _RayTex;
            float4 _Arc;            // x half angle, y depth of the arc's centre, z arch height, w end fade
            float4 _Layers[3];      // per sheet: x radius, y lower edge, z column height, w light
            float4 _Profile[64];    // middle to end of the arc: x level, y lingering level, z swell
            float4 _Ramp[15];       // per sheet: fringe, edge, body, upper, tips (linear)
            float4 _Clock;          // x folds, y rays, z sparks, w shiver
            float4 _Drive;          // x mid shiver, y mid level, z spark level, w gain

            // ---- shape and light ----
            #define AURORA_TAU 6.2831853

            struct AuroraPoint
            {
                float3 pos;         // object space
                float2 offset;      // sparks: corner of the billboard in view space
                float4 uvm;         // curtain: along, share of column, metres above the edge, crease. Spark: corner.
                float4 info;        // x level, y swell, z light, w sheet (-1 marks a spark)
                float3 tint;
                float3 fringe;
            };

            // d is 0 in the middle of the arc and 1 at either end.
            float4 AuroraProfile(float d)
            {
                float x = saturate(d) * 63.0;
                int i = (int)min(x, 62.0);
                return lerp(_Profile[i], _Profile[i + 1], x - i);
            }

            float3 AuroraRamp(int first, float h)
            {
                if (h < 0.16) return lerp(_Ramp[first + 1].rgb, _Ramp[first + 2].rgb, h / 0.16);
                if (h < 0.5) return lerp(_Ramp[first + 2].rgb, _Ramp[first + 3].rgb, (h - 0.16) / 0.34);
                return lerp(_Ramp[first + 3].rgb, _Ramp[first + 4].rgb, saturate((h - 0.5) / 0.42));
            }

            // A point of one drape. s runs along the arc (0..1), up is metres above the lower edge.
            // Returns the position and, in w, how much light gathers where the sheet bunches or turns edge on.
            // Time rates carry two decimals, so _Clock can wrap at 200 pi without a jump.
            float4 AuroraCurtain(float s, float up, int layer, float4 sheet, float swell)
            {
                float t = _Clock.x;
                float phase = layer * 2.17;
                float k1 = AURORA_TAU * (2.4 + layer * 0.35);
                float k2 = AURORA_TAU * (5.7 + layer * 0.55);
                float p1 = s * k1 + t * 0.31 + phase;
                float p2 = s * k2 - t * 0.47 + phase * 1.7;
                float rise = max(up, 0.0);

                float slide = 0.024 * sin(p1) + 0.0085 * sin(p2);
                float squeeze = 0.024 * k1 * cos(p1) + 0.0085 * k2 * cos(p2);
                // higher up the drape lags and leans, so the rays are never quite plumb
                float sway = rise * (0.019 * sin(s * 11.0 + t * 0.37 + rise * 2.4 + phase)
                                   + 0.008 * sin(s * 27.0 - t * 0.83 + rise * 5.0));
                float theta = (s + slide + sway - 0.5) * 2.0 * _Arc.x;

                float radius = sheet.x + 0.12 * cos(p1) + 0.045 * cos(p2) + rise * 0.07 * sin(p1 + 1.9);
                float turn = (0.12 * k1 * sin(p1) + 0.045 * k2 * sin(p2)) / (2.0 * _Arc.x * sheet.x);
                float crease = clamp(sqrt(1.0 + turn * turn) / max(0.45, 1.0 + squeeze), 0.6, 2.0);

                float d = s * 2.0 - 1.0;
                float y = sheet.y + _Arc.z * (1.0 - d * d) + up
                        + 0.075 * sin(s * (7.1 + 2.6 * layer) + t * 0.29 + phase)
                        + 0.032 * sin(s * (19.0 + 4.3 * layer) - t * 0.71 + phase * 3.0);
                // the mids shiver along the lower edge
                y += _Drive.x * 0.03 * sin(s * 74.0 - _Clock.w * 11.0 + phase * 2.0) * saturate(1.0 - rise * 2.2);
                y += 0.045 * swell;     // and each bass swell rolls along it as a low wave

                return float4(radius * sin(theta), y, _Arc.y + radius * cos(theta), crease);
            }

            AuroraPoint AuroraShape(float3 grid, float4 spark, float4 twinkle)
            {
                AuroraPoint o;
                float s = grid.x;
                int layer = (int)(grid.z + 0.5);
                float4 sheet = _Layers[layer];
                int first = layer * 5;
                float d = abs(s * 2.0 - 1.0);
                float4 prof = AuroraProfile(d * (1.0 - 0.11 * layer));
                float level = layer == 0 ? prof.x : (layer == 1 ? lerp(prof.x, prof.y, 0.5) : prof.y);
                float swell = prof.z * (1.0 - 0.22 * layer);
                float endFade = smoothstep(0.0, _Arc.w, s) * smoothstep(0.0, _Arc.w, 1.0 - s);

                if (spark.z < 0.5)
                {
                    float d4 = d * d * d * d;
                    float tall = sheet.z * (0.34 + 0.66 * level) * (1.0 - 0.34 * d4) + 0.17 * swell;
                    float h = max(grid.y, 0.0);
                    float up = grid.y > 0.0 ? grid.y * tall : grid.y;
                    float4 at = AuroraCurtain(s, up, layer, sheet, swell);
                    o.pos = at.xyz;
                    o.offset = float2(0.0, 0.0);
                    o.uvm = float4(s, h, up, at.w);
                    o.info = float4(level, swell, sheet.w * endFade * _Drive.w, layer);
                    // colours climb toward the ends, where the high notes are
                    o.tint = AuroraRamp(first, saturate(h + 0.14 * d * d));
                    o.fringe = _Ramp[first].rgb;
                }
                else
                {
                    float cyc = frac(twinkle.x + _Clock.z * twinkle.y);
                    float wave = max(0.0, sin(cyc * AURORA_TAU));
                    float flare = wave * wave * wave;
                    flare *= flare * smoothstep(twinkle.z - 0.16, twinkle.z + 0.16, _Drive.z);
                    float4 at = AuroraCurtain(s, grid.y + 0.07 * cyc, layer, sheet, swell);
                    o.pos = at.xyz;
                    o.offset = spark.xy * (spark.w * (0.6 + 0.4 * flare) * step(0.003, flare));
                    o.uvm = float4(spark.x, spark.y, 0.0, 0.0);
                    o.info = float4(level, swell, flare * (0.9 + 0.9 * _Drive.z + swell) * endFade, -1.0);
                    o.tint = lerp(_Ramp[first + 1].rgb, float3(1.0, 1.0, 1.0), 0.6);
                    o.fringe = float3(0.0, 0.0, 0.0);
                }

                return o;
            }

            float4 AuroraLight(float4 uvm, float4 info, float3 tint, float3 fringe)
            {
                // sampled before any branch so the mip choice stays well defined
                float shift = max(info.w, 0.0) * 0.31;
                float4 a = tex2D(_RayTex, float2(uvm.x + _Clock.y * 0.011 + shift, 0.5));
                float4 b = tex2D(_RayTex, float2(uvm.x * 0.73 - _Clock.y * 0.017 + shift * 1.9, 0.5));
                float3 col;
                if (info.w < -0.5)
                {
                    float r2 = dot(uvm.xy, uvm.xy);
                    float2 q = abs(uvm.xy);
                    float shape = 1.3 * exp(-r2 * 24.0) + 0.2 * exp(-r2 * 5.0)
                                + 0.3 * (exp(-q.x * 18.0 - q.y * 3.2) + exp(-q.y * 18.0 - q.x * 3.2));
                    col = tint * (shape * saturate((1.0 - r2) * 3.0) * info.z);
                }
                else
                {
                    float h = uvm.y;
                    float m = uvm.z;
                    // two sets of rays slide past each other and shimmer; the mids sharpen them
                    float rays = 0.62 * a.r + 0.55 * b.r;
                    rays = max(0.0, 0.58 + (rays - 0.58) * (0.9 + 0.55 * _Drive.y));
                    float tops = 0.46 + 0.54 * saturate(0.6 * a.g + 0.6 * b.g);
                    float reach = saturate(1.0 - h / tops);
                    float striation = lerp(0.7 + 0.45 * rays, 0.05 + 1.4 * rays * rays, saturate(h * 2.6));

                    // the lower edge is crisp on the front drape and softer on each one behind it
                    float rise = smoothstep(-0.006 - 0.02 * info.w, 0.016 + 0.065 * info.w, m);
                    float body = rise * reach * (0.4 + 0.6 * reach) * striation * (0.6 + 0.8 * b.b);
                    float x = (m - 0.03) / (0.04 + 0.03 * info.x);
                    float border = rise * exp(-x * x) * (0.35 + 0.95 * rays) * (1.0 - 0.32 * info.w);
                    // the fringe belongs to the front drape only; on the ones behind it reads as a dark contour line
                    float under = (1.0 - rise) * exp(min(m, 0.0) * 46.0) * saturate((m + 0.07) * 40.0)
                                * (info.w < 0.5 ? 1.0 : 0.0);

                    float level = info.x;
                    float swell = info.y;
                    col = tint * (body * (0.2 + 0.68 * level) + border * (0.18 + 0.5 * level))
                        + fringe * (under * (0.1 + 0.4 * level));
                    col *= 1.0 + 1.5 * swell;
                    col += lerp(tint, float3(1.0, 1.0, 1.0), 0.28) * (swell * (0.85 * border + 0.34 * body));
                    col *= info.z * lerp(1.0, uvm.w, 0.85);
                }

                // Alpha carries the brightness. The light added (rgb * alpha) stays col, and the extra
                // coverage dims the real room a little more behind the veil in passthrough.
                float peak = max(col.r, max(col.g, col.b));
                float alpha = saturate(peak * 1.4);
                return float4(XrToneMap(col / max(alpha, 0.001)), alpha);
            }
            // ---- end of shape and light ----

            struct appdata
            {
                float4 vertex : POSITION;
                float4 spark : TEXCOORD0;
                float4 twinkle : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uvm : TEXCOORD0;
                float4 info : TEXCOORD1;
                float3 tint : TEXCOORD2;
                float3 fringe : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                AuroraPoint a = AuroraShape(v.vertex.xyz, v.spark, v.twinkle);
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float3 view = UnityObjectToViewPos(a.pos);
                view.xy += a.offset * scale;
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1.0));
                o.uvm = a.uvm;
                o.info = a.info;
                o.tint = a.tint;
                o.fringe = a.fringe;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                return AuroraLight(i.uvm, i.info, i.tint, i.fringe);
            }
            ENDCG
        }
    }
}
