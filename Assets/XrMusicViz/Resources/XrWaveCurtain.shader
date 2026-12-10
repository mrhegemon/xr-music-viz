// Wave Curtain: a beaded curtain of light. The rail at the top is shaken by the music and every strand
// carries what it heard downward, so each note and beat falls through the cloth as a ripple.
// vertex = (across -1..1, down 0..1, layer: 0 string, 1 bead, 2 rail, 3 finial).
// uv0: string/rail (side, 0, 0, 0) | bead (corner x, corner y, random, 0) | finial (corner x, corner y, 0, 0).
// Premultiplied light, readable over passthrough.
Shader "XrMusicViz/WaveCurtain"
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

            #define CURTAIN_COLUMNS 32   // frequency columns: bass in the middle, mirrored to the sides
            #define CURTAIN_ROWS 64
            #define CURTAIN_CRESTS 4

            sampler2D _History;                   // r: level, g: waveform above rest, b: waveform below rest
            float4 _Curtain;                      // half width, top, height, seconds to fall
            float4 _Clock;                        // phase between rows, rows per second, time, energy
            float4 _Drive;                        // bass hit, treble sparkle, idle amount, loudness
            float4 _Crest[CURTAIN_CRESTS];        // seconds since the beat, strength
            float4 _Tone0;
            float4 _Tone1;
            float4 _Tone2;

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
                float3 data : TEXCOORD1;          // x, y: across the shape, z: layer
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float CurtainFold(float across)
            {
                return across * 17.0 + 1.4 * sin(across * 4.3);
            }

            // A point of the cloth: what the rail did "down" seconds ago has reached this height.
            float3 CurtainPoint(float across, float down, out float level, out float crest)
            {
                float age = down * _Curtain.w;
                float row = max(0.0, age * _Clock.y - _Clock.x);
                float4 heard = tex2Dlod(_History, float4((abs(across) * (CURTAIN_COLUMNS - 1) + 0.5) / CURTAIN_COLUMNS,
                                                         (row + 0.5) / CURTAIN_ROWS, 0, 0));
                level = heard.r;
                float wave = heard.g - heard.b;

                crest = 0.0;
                for (int n = 0; n < CURTAIN_CRESTS; n++)
                {
                    float q = (age - _Crest[n].x) / 0.07;
                    crest += _Crest[n].y * exp(-q * q);
                }

                float pin = smoothstep(0.0, 0.16, down);   // the rail holds the top still
                float breeze = sin(_Clock.z * 1.15 + across * 3.1 - down * 4.6);
                float x = across * _Curtain.x;
                x += sin(_Clock.z * 0.85 - down * 2.6 + across * 1.9) * (0.008 + 0.022 * _Drive.z + 0.045 * _Clock.w) * down * down;
                float z = 0.065 * sin(CurtainFold(across));
                z -= pin * (0.2 * level + 0.085 * wave + 0.14 * crest + 0.03 * breeze);
                // The waveform also bends the rows of beads, so the wave shows face on, not only in depth.
                return float3(x, _Curtain.y - down * _Curtain.z + pin * 0.045 * wave, z);
            }

            float3 CurtainTone(float down)
            {
                return down < 0.5 ? lerp(_Tone0.rgb, _Tone1.rgb, down * 2.0) : lerp(_Tone1.rgb, _Tone2.rgb, down * 2.0 - 1.0);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float across = v.vertex.x;
                float down = v.vertex.y;
                float layer = v.vertex.z;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 right = UNITY_MATRIX_I_V._m00_m10_m20;
                float3 up = UNITY_MATRIX_I_V._m01_m11_m21;
                float3 world;
                float4 color;
                float2 shape = v.a.xy;

                if (layer < 1.5)
                {
                    float level, crest;
                    float3 p = CurtainPoint(across, down, level, crest);
                    world = mul(unity_ObjectToWorld, float4(p, 1)).xyz;

                    // Pleats catch the light on one side; a soft shimmer keeps the silent curtain alive.
                    float shade = 0.78 + 0.34 * cos(CurtainFold(across));
                    float shimmer = _Drive.z * (0.5 + 0.5 * sin(_Clock.z * 1.3 + across * 5.0 - down * 7.0));
                    float3 tone = CurtainTone(down);
                    float tail = 1.0 - 0.45 * smoothstep(0.72, 1.0, down);

                    if (layer < 0.5)
                    {
                        world += right * (v.a.x * 0.0023 * scale);
                        color.rgb = tone * (0.45 + 0.8 * level + 0.9 * crest + 0.3 * shimmer) * shade;
                        color.a = saturate(0.2 + 0.32 * level + 0.4 * crest + 0.12 * shimmer) * tail;
                        shape = float2(v.a.x, 0);
                    }
                    else
                    {
                        float seed = v.a.z;
                        float twinkle = saturate(sin(_Clock.z * (3.0 + 3.0 * seed) + seed * 97.0) * 11.0 - 10.0);
                        float sparkle = twinkle * _Drive.y * smoothstep(0.3, 0.85, abs(across));   // the highs live at the sides
                        float size = 0.0064 + 0.0094 * level + 0.0062 * crest + 0.0075 * sparkle + 0.0015 * shimmer;
                        world += (right * v.a.x + up * v.a.y) * (size * 1.9 * scale);
                        color.rgb = tone * (0.36 + 0.95 * level + 0.9 * crest + 0.35 * shimmer) * shade;
                        color.rgb += saturate(level - 0.75) * 0.6 + crest * 0.5 + sparkle * 0.9;
                        color.a = saturate(0.5 + 0.55 * level + crest + sparkle + 0.2 * shimmer) * tail;
                    }
                }
                else if (layer < 2.5)
                {
                    float3 p = float3(across * _Curtain.x, _Curtain.y + 0.03 + v.a.x * 0.0085, 0.0);   // a straight rod
                    world = mul(unity_ObjectToWorld, float4(p, 1)).xyz;
                    color.rgb = _Tone0.rgb * (0.8 + 0.7 * _Drive.x) + _Drive.x * 0.35;
                    color.a = saturate(0.55 + 0.45 * _Drive.x);
                    shape = float2(v.a.x, 0);
                }
                else
                {
                    float3 p = float3(across * _Curtain.x, _Curtain.y + 0.03, 0.0);
                    world = mul(unity_ObjectToWorld, float4(p, 1)).xyz;
                    world += (right * v.a.x + up * v.a.y) * ((0.045 + 0.02 * _Drive.x) * scale);
                    color.rgb = _Tone0.rgb * (1.1 + 0.9 * _Drive.x);
                    color.a = saturate(0.7 + 0.3 * _Drive.x);
                }

                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.color = color;
                o.data = float3(shape, layer);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half3 c = i.color.rgb;
                half a = i.color.a;
                float layer = i.data.z;
                if (layer < 0.5 || (layer > 1.5 && layer < 2.5))
                {
                    a *= saturate((1.0 - i.data.x * i.data.x) * 1.4);
                }
                else
                {
                    // A bead: a solid little disc with a hot middle inside a faint halo.
                    float r = length(i.data.xy) * 1.9;
                    float body = 1.0 - smoothstep(0.82, 1.08, r);
                    float halo = exp(-r * r * 0.85) * 0.3 * saturate((1.9 - r) * 2.0);
                    c += exp(-r * r * 3.0) * 0.35 * i.color.rgb;
                    a *= saturate(body + halo * (1.0 - body));
                }

                return half4(XrToneMap(c) * a, a * 0.8);
            }
            ENDCG
        }
    }
}
