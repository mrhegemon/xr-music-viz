// Helix Lanterns, the light: the two strands (a bright core and a soft aura), the spectrum rungs, a bloom round
// every lantern, the pulses climbing the strands and the sparks. All of it is one static mesh (see
// HelixLanternVisual.cs) moved here from small arrays, so the scene is two draws with the lanterns.
// uv0 = (along or corner x, across or corner y, kind, index), uv1.x = half width.
// Kinds, the same numbers as in the C# file:
//   0 strand core   1 strand aura   2 rung stub                                    (strokes)
//   3 bloom round a lantern   4 bright tip of a rung   5 head of a pulse   6 spark  (sprites)
// The coil formula is the one in the C# file (At) and must stay in step with it.
Shader "XrMusicViz/HelixGlow"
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

            #define RUNGS 16
            #define LANTERNS 16
            #define PER_STRAND 8
            #define PULSES 4
            #define SPARKS 48
            #define TURNS 2.0
            #define HEIGHT 1.7
            #define RADIUS 0.52
            #define SWELL_GAIN 0.12
            #define SPREAD 0.62

            #define K_STRAND 0
            #define K_AURA 1
            #define K_RUNG 2
            #define K_BLOOM 3
            #define K_TIP 4
            #define K_PULSE 5
            #define K_SPARK 6

            float4 _Coil;               // x: turn of the coil, y: swell, z: brightness of a strand at rest, w: thump
            float4 _Music;              // x: treble, y: seconds
            float4 _Strand[18];         // linear colour along each strand, nine stops from the foot to the top
            float4 _Rung[RUNGS];        // x: level, y: how far the two halves have grown toward each other, z: pulse passing
            float4 _Halo[LANTERNS];     // xyz: lantern centre, w: strength of its bloom
            float4 _Pulse[PULSES];      // x: where the pulse is (0 foot, 1 top), y: strength
            float4 _Spark[SPARKS];      // xyz: where, w: half size
            float4 _SparkTint[SPARKS];  // rgb: linear colour, a: strength
            float4 _Look;               // x: thinnest stroke in pixels (half width), y: dimming of the far side

            float3 Coil(float h, float strand, out float3 tangent)
            {
                float turn = TURNS * UNITY_TWO_PI;
                float a = h * turn - _Coil.x + strand * UNITY_PI;
                float swell = 1.0 + SWELL_GAIN * _Coil.y;
                float rise = sin(UNITY_PI * saturate(h));
                float r = RADIUS * (0.82 + 0.18 * rise) * swell;
                float dr = RADIUS * 0.18 * UNITY_PI * cos(UNITY_PI * saturate(h)) * swell;
                float s = sin(a);
                float c = cos(a);
                tangent = float3(c * turn * r + s * dr, HEIGHT, -s * turn * r + c * dr);
                return float3(s * r, (h - 0.5) * HEIGHT, c * r);
            }

            float3 StrandAt(float h, float strand)
            {
                float f = saturate(h) * 8.0;
                float k = min(floor(f), 7.0);
                int o = (int)strand * 9 + (int)k;
                return lerp(_Strand[o].rgb, _Strand[o + 1].rgb, f - k);
            }

            // A sharp front with a short tail, about 30 cm of strand.
            float PulseAt(float h)
            {
                float sum = 0.0;
                for (int j = 0; j < PULSES; j++)
                {
                    float d = h - _Pulse[j].x;
                    sum += _Pulse[j].y * GlowBell(d, d > 0.0 ? 0.03 : 0.11);
                }

                return sum;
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
                float4 shape = float4(v.uv0.y, v.uv0.x, v.uv0.z, 0.5);
                float4 aux = float4(0.0, 0.0, 0.0, 0.0);
                float spriteSize = 0.0;
                float3 tangent = float3(0.0, 1.0, 0.0);

                if (kind == K_STRAND || kind == K_AURA)
                {
                    float h = v.uv0.x;
                    anchor = Coil(h, idx, tangent);
                    along = tangent;
                    float pulse = PulseAt(h);
                    float shimmer = max(0.0, sin(h * 90.0 - _Music.y * 9.0 + idx * 3.0));
                    shimmer = shimmer * shimmer * shimmer * _Music.x;
                    float3 base = StrandAt(h, idx);
                    float edge = saturate(min(h, 1.0 - h) * 18.0);
                    float fade = edge * edge * (3.0 - 2.0 * edge);

                    // The strand burns with the band at its height, so the whole coil shows the spectrum.
                    float rungAt = h * RUNGS - 0.5;
                    int below = (int)clamp(floor(rungAt), 0.0, RUNGS - 2.0);
                    float level = lerp(_Rung[below].x, _Rung[below + 1].x, saturate(rungAt - below));
                    if (kind == K_STRAND)
                    {
                        float shine = _Coil.z + 0.6 * shimmer + 0.9 * pulse + 0.3 * _Coil.w + 0.3 * level;
                        col = float4(base * GlowGamma(shine) + float3(1.0, 1.0, 1.0) * GlowGamma(0.3 * pulse), fade * 0.96);
                        shape.w = 0.5;
                    }
                    else
                    {
                        float shine = 0.7 + 0.35 * _Coil.w + 0.9 * pulse + 0.4 * shimmer + 0.3 * level;
                        col = float4(base * GlowGamma(shine), fade * (0.22 + 0.4 * pulse));
                    }
                }
                else if (kind == K_RUNG || kind == K_TIP)
                {
                    // One half of a rung: it grows from its strand toward the middle as far as the band's level.
                    int k = idx / 2;
                    int side = idx - k * 2;
                    float h = (k + 0.5) / RUNGS;
                    float3 end = Coil(h, side, tangent);
                    float3 other = Coil(h, 1 - side, tangent);
                    float4 rung = _Rung[k];
                    float3 tip = lerp(end, 0.5 * (end + other), rung.y);
                    float3 base = StrandAt(h, side);
                    if (kind == K_RUNG)
                    {
                        anchor = lerp(end, tip, v.uv0.x);
                        along = tip - end;
                        col = float4(base * GlowGamma(0.7 + 0.45 * rung.x + 0.8 * rung.z), 0.92);
                    }
                    else
                    {
                        anchor = tip;
                        spriteSize = 0.05 + 0.02 * rung.x;
                        col = float4(base * GlowGamma(0.85 + 0.5 * rung.x + 0.6 * rung.z), 1.0);
                        shape.w = 0.32;
                        aux = float4(0.45 + 0.4 * rung.x + 0.5 * rung.z, 0.75, 0.45 + 0.5 * rung.x + 0.5 * rung.z, 0.0);
                    }
                }
                else if (kind == K_BLOOM)
                {
                    float strand = floor(idx / (float)PER_STRAND);
                    float h = ((idx - strand * PER_STRAND) + 0.28 + 0.44 * strand) / PER_STRAND;
                    float4 halo = _Halo[idx];
                    anchor = halo.xyz;
                    spriteSize = 0.13 + 0.03 * saturate(halo.w);   // at most 0.32 m across, as the halos it replaces
                    col = float4(StrandAt(h, strand) * GlowGamma(0.95), 1.0);
                    shape.w = 0.45;
                    aux = float4(0.0, 0.0, halo.w, 0.0);
                }
                else if (kind == K_PULSE)
                {
                    int j = idx / 2;
                    int strand = idx - j * 2;
                    float head = _Pulse[j].x;
                    float strength = _Pulse[j].y;
                    float h = saturate(head);
                    anchor = Coil(h, strand, tangent);
                    spriteSize = (head >= 0.0 && head <= 1.0) ? 0.12 : 0.0;
                    col = float4(lerp(StrandAt(h, strand), float3(1.0, 1.0, 1.0), 0.4) * GlowGamma(0.95), 1.0);
                    shape.w = 0.0;
                    aux = float4(1.0, 0.0, 0.9 * strength, 0.0);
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

                float3 world = mul(unity_ObjectToWorld, float4(anchor, 1.0)).xyz;

                // The far side of the coil is a little dimmer than the near side, so the strands cross with depth.
                float3 middle = mul(unity_ObjectToWorld, float4(0.0, 0.0, 0.0, 1.0)).xyz;
                float behind = GlowBehind(world, middle, scale * SPREAD);
                col.rgb *= lerp(1.0, _Look.y, saturate(0.5 + 0.5 * behind));

                if (kind >= K_BLOOM)
                {
                    shape.xy = v.uv0.xy;
                    o.pos = GlowSpriteClip(world, v.uv0.xy, spriteSize * scale);
                }
                else
                {
                    float cover;
                    float3 tangentWorld = mul((float3x3)unity_ObjectToWorld, along);
                    float3 edgeWorld = GlowRibbonPoint(world, tangentWorld, halfWidth * scale, across, _Look.x, cover);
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

                if (kind <= K_RUNG)
                {
                    float4 col = i.col;
                    if (kind == K_AURA)
                    {
                        // Only light: it adds to what is behind it and hides nothing.
                        float x = saturate(abs(i.shape.x * 2.0 - 1.0));
                        float soft = exp(-x * x * 3.0) * (1.0 - x * x);
                        return half4(XrToneMap(col.rgb * (soft * saturate(col.a))), 0.0);
                    }

                    if (kind == K_RUNG)
                    {
                        // Hotter toward the end, where the level is.
                        float along = i.shape.y;
                        col.rgb *= 1.0 + 1.2 * along * along;
                    }

                    return GlowStrokeFrag(col, i.shape.x, i.shape.w, kind == K_STRAND ? 0.35 : 0.5);
                }

                return GlowSpriteFrag(i.col, i.shape.xy, i.shape.w, i.aux.x, i.aux.y, i.aux.z, fw);
            }
            ENDCG
        }
    }
}
