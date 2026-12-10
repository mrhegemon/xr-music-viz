// The whole of the Orbital Particle Orb in one draw call: a shell of particles, three inclined belts, a dust of
// treble sparks, two comets and the glowing core, all moved here from a few numbers per frame.
// Per quad (see OrbitalParticleOrbVisual.Build):
//   uv0 = (corner x, corner y, kind, group)      kind: 0 shell, 1 belt, 2 spark, 3 comet, 4 core glow
//   uv1 = (orbit radius, phase, size, seed)
//   uv2 = (ramp position, -, band low, band high)
//   vertex = rest direction (shell, spark), (radial, off-plane) jitter (belt) or tail fraction (comet)
// The vertex positions are not real positions, so batching must stay off.
Shader "XrMusicViz/OrbitalOrb"
{
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            float4x4 _Shell;      // spin of the particle shell
            float4 _BeltU[3];
            float4 _BeltV[3];
            float4 _CometU[2];
            float4 _CometV[2];
            float4 _Angles;       // belt angles (xyz), clock (w)
            float4 _Comets;       // comet angles (xy)
            float _Band[48];
            float4 _Waves[4];     // radius, strength: each kick travels out through the layers
            float4 _Drive;        // spring, bass, loudness, treble
            float4 _Hits;         // bass, mid, treble envelopes, treble hit count
            float4 _Ramp[8];

            struct appdata
            {
                float4 vertex : POSITION;
                float4 a : TEXCOORD0;
                float4 b : TEXCOORD1;
                float4 c : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 tint : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float2 look : TEXCOORD2; // profile (0 spark, 1 glow, 2 heart), core boost
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Band(float t)
            {
                float x = saturate(t) * 47.0;
                int i = min((int)x, 46);
                return lerp(_Band[i], _Band[i + 1], x - i);
            }

            float3 Ramp(float t)
            {
                float x = saturate(t) * 7.0;
                int i = min((int)x, 6);
                return lerp(_Ramp[i].rgb, _Ramp[i + 1].rgb, x - i);
            }

            float Wave(float r)
            {
                float sum = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float d = (r - _Waves[k].x) / 0.07;
                    sum += _Waves[k].y * exp(-d * d);
                }
                return sum;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.a.z;
                int group = (int)(v.a.w + 0.5);
                float radius = v.b.x;
                float phase = v.b.y;
                float size = v.b.z;
                float seed = v.b.w;
                float clock = _Angles.w;
                float spring = _Drive.x;
                float3 white = float3(1.0, 1.0, 1.0);
                float3 p = float3(0.0, 0.0, 0.0);
                float3 tint = white;
                float alpha = 0.0;
                float profile = 0.0;
                float heat = 0.4;

                if (kind < 0.5)
                {
                    // The shell: bass lights the equator, treble the poles.
                    float3 d = v.vertex.xyz;
                    float lat = abs(d.y);
                    float level = Band(lat * 0.95);
                    float r = radius * (1.0 + spring * 0.16) + level * 0.045 + sin(clock * 1.4 + seed * 6.2831) * 0.006;
                    float push = Wave(r);
                    r += push * 0.08;
                    p = mul((float3x3)_Shell, d * r);
                    tint = lerp(Ramp(0.04 + 0.9 * lat), white, saturate(push * 0.55));
                    alpha = 0.26 + 0.62 * level + push * 0.6;
                    size *= 0.75 + 0.85 * level + push * 0.5;
                }
                else if (kind < 1.5)
                {
                    // Belts: each one a slice of the spectrum mirrored round the ring, rippling where it is loud.
                    float3 u = _BeltU[group].xyz;
                    float3 w = _BeltV[group].xyz;
                    float3 n = cross(u, w);
                    float turnAngle = group == 0 ? _Angles.x : (group == 1 ? _Angles.y : _Angles.z);
                    float angle = phase + turnAngle + sin(clock * 0.35 + seed * 31.0) * 0.12;
                    float m = abs(frac(angle * 0.15915494) * 2.0 - 1.0);
                    float level = Band(lerp(v.c.z, v.c.w, m));
                    float ripple = sin(angle * 7.0 + clock * (group == 1 ? -2.6 : 2.2)) * level * level * 0.065;
                    float r = radius * (1.0 + spring * 0.11) + v.vertex.x;
                    float push = Wave(r);
                    r += push * 0.07 + ripple * 0.85;
                    float s, c;
                    sincos(angle, s, c);
                    p = (c * u + s * w) * r + n * (v.vertex.y + ripple * 0.3);
                    tint = lerp(Ramp(v.c.x), white, saturate(level * level * 0.3 + push * 0.5));
                    alpha = 0.24 + 0.58 * level + push * 0.5 + _Hits.y * 0.22;
                    size *= 0.82 + 0.5 * level + push * 0.4;
                }
                else if (kind < 2.5)
                {
                    // Treble dust: twinkles, and each treble hit flashes a different eighth of it.
                    float r = radius * (1.0 + spring * 0.07);
                    float push = Wave(r);
                    r += push * 0.05;
                    p = mul(v.vertex.xyz * r, (float3x3)_Shell); // counter-spin
                    float twinkle = 0.5 + 0.5 * sin(clock * (2.0 + 4.0 * seed) + seed * 57.0);
                    float chosen = step(0.875, frac(seed * 13.17 + _Hits.w * 0.618));
                    float flash = chosen * _Hits.z;
                    tint = lerp(Ramp(0.55 + 0.45 * seed), white, saturate(flash * 0.75 + twinkle * _Drive.w * 0.35));
                    alpha = 0.22 + 0.55 * _Drive.w * twinkle + flash + push * 0.5;
                    size *= 0.7 + 0.5 * _Drive.w * twinkle + flash * 1.1;
                }
                else if (kind < 3.5)
                {
                    float3 u = _CometU[group].xyz;
                    float3 w = _CometV[group].xyz;
                    float f = v.vertex.x; // 0 the head, 1 the end of the tail
                    float angle = (group == 0 ? _Comets.x : _Comets.y) - f * 1.45;
                    float r = radius * (1.0 + spring * 0.09);
                    float s, c;
                    sincos(angle, s, c);
                    p = (c * u + s * w) * r;
                    tint = lerp(white, Ramp(v.c.x), saturate(f * 4.0 + 0.12));
                    alpha = (1.0 - f) * (1.0 - f) * (0.7 + 0.3 * _Drive.z);
                    size *= 1.0 - 0.7 * f;
                    if (f <= 0.0)
                    {
                        size *= 1.7;
                        alpha = 1.0;
                        heat = 1.0;
                    }
                }
                else
                {
                    // The core: a hot heart inside two soft glows.
                    size *= 1.0 + 0.12 * _Drive.z + 0.16 * _Hits.x + 0.025 * sin(clock * 1.9);
                    if (group == 0)
                    {
                        tint = lerp(Ramp(0.92), white, 0.55);
                        alpha = 0.92;
                        profile = 2.0;
                        heat = 0.9;
                    }
                    else if (group == 1)
                    {
                        tint = Ramp(0.62);
                        alpha = 0.3 + 0.24 * _Drive.y + 0.12 * _Hits.x;
                        profile = 1.0;
                    }
                    else
                    {
                        tint = Ramp(0.3);
                        alpha = 0.06 + 0.07 * _Drive.z;
                        profile = 1.0;
                    }
                }

                float3 world = mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                viewPos.xy += v.a.xy * (size * 0.5 * scale);
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                o.uv = v.a.xy;
                o.tint = half4(tint, saturate(alpha));
                o.look = float2(profile, heat);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                half edge = saturate(1.0 - r2);
                half a;
                if (i.look.x < 0.5) a = (exp(-r2 * 4.5) * 0.6 + exp(-r2 * 22.0) * 0.55) * saturate(edge * 3.0);
                else if (i.look.x < 1.5) a = exp(-r2 * 3.4) * edge;
                else a = saturate(exp(-r2 * 9.0) + exp(-r2 * 2.8) * 0.35) * edge;
                half core = exp(-r2 * 30.0) * i.look.y;
                return half4(XrToneMap(i.tint.rgb * (1.0 + core * 0.6)), saturate(i.tint.a * a));
            }
            ENDCG
        }
    }
}
