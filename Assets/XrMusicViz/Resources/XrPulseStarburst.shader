// Pulse Starburst in one draw call: needles of light on a sphere with a bright bud at each tip, shock rings,
// a hot core and a diffraction glint. Per vertex (see PulseStarburstVisual.BuildMesh):
//   uv0 = (x, y, kind, seed or index)   kind: 0 needle, 1 tip, 2 shock ring, 3 core glow, 4 glint
//   uv1 = (latitude, major, half width or size, ramp position)
//   vertex = needle direction (needle, tip), (cos, sin, edge) (ring)
// The needle length formula is repeated in PulseStarburstVisual.NeedleLength: keep the two in step.
// The vertex positions are not real positions, so batching must stay off.
Shader "XrMusicViz/PulseStarburst"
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

            float4x4 _Spin;
            float _Band[48];
            float4 _Jab;      // bass, mid and treble springs, clock
            float4 _Drive;    // loudness, energy, bass, treble
            float4 _Hits;     // bass, mid, treble envelopes, treble hit count
            float4 _Rings[4]; // radius, strength, half width, ramp position
            float4 _Ramp[8];

            struct appdata
            {
                float4 vertex : POSITION;
                float4 a : TEXCOORD0;
                float4 b : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 tint : TEXCOORD0;
                float4 look : TEXCOORD1; // u, v, kind, radial distance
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

            // Bass lives at the equator, treble at the poles; each range springs its own needles.
            float NeedleLength(float3 rest, float lat, float major, out float level, out float trebleShare)
            {
                level = Band(lat * 0.96);
                float bass = 1.0 - smoothstep(0.22, 0.42, lat);
                trebleShare = smoothstep(0.58, 0.8, lat);
                float mid = saturate(1.0 - bass - trebleShare);
                float jab = bass * _Jab.x + mid * _Jab.y + trebleShare * _Jab.z;
                float idle = 0.06 * (0.5 + 0.5 * sin(_Jab.w * 1.6 + dot(rest, float3(3.1, 4.7, 2.3))));
                float len = 0.17 + idle + level * (0.56 + 0.14 * major) + major * 0.11;
                return len * (1.0 + 0.32 * jab);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.a.z;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float3 white = float3(1.0, 1.0, 1.0);
                float3 centre = mul(unity_ObjectToWorld, float4(0.0, 0.0, 0.0, 1.0)).xyz;
                const float inner = 0.08;

                if (kind < 1.5)
                {
                    float lat = v.b.x;
                    float major = v.b.y;
                    float level, trebleShare;
                    float len = NeedleLength(v.vertex.xyz, lat, major, level, trebleShare);
                    float3 d = mul((float3x3)_Spin, v.vertex.xyz);
                    float3 tint = Ramp(v.b.w);

                    if (kind < 0.5)
                    {
                        float end = v.a.x;
                        float3 root = mul(unity_ObjectToWorld, float4(d * inner, 1.0)).xyz;
                        float3 tip = mul(unity_ObjectToWorld, float4(d * (inner + len), 1.0)).xyz;
                        float3 world = lerp(root, tip, end);
                        float3 side = cross(tip - root, _WorldSpaceCameraPos - world);
                        float sideLength = length(side);
                        side = sideLength > 1e-6 ? side / sideLength : UNITY_MATRIX_V[0].xyz;
                        float width = lerp(v.b.z * (0.65 + 0.85 * level), 0.0028, end) * scale;
                        world += side * (v.a.y * width);
                        o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                        float alpha = lerp(0.27, 1.0, end) * (0.34 + 0.66 * level) * (major > 0.5 ? 1.0 : 0.68);
                        o.tint = half4(lerp(tint, white, end * level * 0.3), alpha);
                        o.look = float4(end, v.a.y, 0.0, inner + len * end);
                    }
                    else
                    {
                        float chosen = step(0.62, frac(v.a.w * 31.7 + _Hits.w * 0.618));
                        float flash = chosen * trebleShare * _Hits.z;
                        float size = (0.024 + 0.034 * level) * (major > 0.5 ? 1.35 : 0.85) * (1.0 + flash * 1.3);
                        float3 world = mul(unity_ObjectToWorld, float4(d * (inner + len), 1.0)).xyz;
                        float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                        viewPos.xy += v.a.xy * (size * 0.5 * scale);
                        o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                        o.tint = half4(lerp(tint, white, saturate(0.28 + flash * 0.6)),
                            saturate((major > 0.5 ? 0.42 : 0.3) + 0.6 * level + flash));
                        o.look = float4(v.a.x, v.a.y, 1.0, inner + len);
                    }
                }
                else if (kind < 2.5)
                {
                    // A shock front facing the viewer, centred on the star: a bright rim with a soft wake inside it,
                    // stronger where the spectrum is loud (mirrored left and right, so it has no dead side).
                    float4 ring = _Rings[(int)(v.a.w + 0.5)];
                    float radius = (v.vertex.z < 0.0 ? ring.x - ring.z * 5.0 : ring.x + ring.z) * scale;
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(centre, 1.0)).xyz;
                    viewPos.xy += v.vertex.xy * radius;
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                    float side = abs(v.vertex.x);
                    float down = v.vertex.y;
                    float level = Band(saturate(0.5 - 0.5 * down + 0.12 * side) * 0.92);
                    o.tint = half4(lerp(Ramp(ring.w), white, 0.25 + 0.3 * level), ring.y * (0.55 + 0.7 * level));
                    o.look = float4(0.0, v.vertex.z, 2.0, ring.x);
                }
                else
                {
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(centre, 1.0)).xyz;
                    float size = v.b.z;
                    float2 uv = v.a.xy;
                    float alpha;
                    float3 tint;
                    float profile = kind;
                    if (kind < 3.5)
                    {
                        int layer = (int)(v.a.w + 0.5);
                        size *= 1.0 + 0.12 * _Drive.x + 0.2 * _Hits.x;
                        if (layer == 0)
                        {
                            tint = lerp(Ramp(0.1), white, 0.6);
                            alpha = 0.9;
                            profile = 3.0;
                        }
                        else if (layer == 1)
                        {
                            tint = Ramp(0.28);
                            alpha = 0.3 + 0.26 * _Drive.z + 0.12 * _Hits.x;
                            profile = 3.2;
                        }
                        else
                        {
                            tint = Ramp(0.62);
                            alpha = 0.05 + 0.07 * _Drive.x;
                            profile = 3.2;
                        }
                    }
                    else
                    {
                        size *= 0.72 + 0.4 * _Hits.x + 0.22 * _Drive.x;
                        float s, c;
                        sincos(_Jab.w * 0.11, s, c);
                        uv = float2(c * uv.x - s * uv.y, s * uv.x + c * uv.y);
                        tint = lerp(Ramp(0.2), white, 0.3);
                        alpha = 0.2 + 0.6 * _Hits.x + 0.18 * _Drive.x;
                    }

                    viewPos.xy += v.a.xy * (size * 0.5 * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                    o.tint = half4(tint, saturate(alpha));
                    o.look = float4(uv, profile, 0.0);
                }

                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float kind = i.look.z;
                float2 uv = i.look.xy;
                half3 tint = i.tint.rgb;
                half a = i.tint.a;

                if (kind < 0.5)
                {
                    // A needle: bright spine, and each kick's ring lights it where the two cross.
                    float x = uv.y;
                    float passing = 0.0;
                    for (int k = 0; k < 4; k++)
                    {
                        float d = (i.look.w - _Rings[k].x) / 0.07;
                        passing += _Rings[k].y * exp(-d * d);
                    }
                    half body = saturate(1.0 - x * x);
                    half core = exp(-x * x * 12.0);
                    tint = lerp(tint * (1.0 + core * 0.5), half3(1.0, 1.0, 1.0), saturate(passing * 0.45));
                    a = saturate(a * body * (1.0 + passing * 1.4));
                }
                else if (kind < 1.5)
                {
                    float r2 = dot(uv, uv);
                    a *= (exp(-r2 * 4.5) * 0.6 + exp(-r2 * 22.0) * 0.55) * saturate((1.0 - r2) * 3.0);
                    tint *= 1.0 + exp(-r2 * 30.0) * 0.6;
                }
                else if (kind < 2.5)
                {
                    float q = saturate(uv.y * 0.5 + 0.5);
                    float wake = saturate(q / 0.833);
                    a = saturate(a * wake * wake * wake * wake * saturate((1.0 - q) * 6.0));
                }
                else if (kind < 3.5)
                {
                    float r2 = dot(uv, uv);
                    half edge = saturate(1.0 - r2);
                    a *= kind < 3.1 ? saturate(exp(-r2 * 9.0) + exp(-r2 * 2.8) * 0.35) * edge : exp(-r2 * 3.4) * edge;
                }
                else
                {
                    // Four long diffraction spikes with four short ones between.
                    float2 q = uv;
                    float spikes = exp(-abs(q.x) * 60.0) * exp(-q.y * q.y * 3.5) + exp(-abs(q.y) * 60.0) * exp(-q.x * q.x * 3.5);
                    float2 e = float2(q.x + q.y, q.x - q.y) * 0.7071;
                    float diag = exp(-abs(e.x) * 50.0) * exp(-e.y * e.y * 13.0) + exp(-abs(e.y) * 50.0) * exp(-e.x * e.x * 13.0);
                    a = saturate(a * (spikes + diag * 0.4) * saturate((1.0 - dot(q, q)) * 1.5));
                }

                return half4(XrToneMap(tint), saturate(a));
            }
            ENDCG
        }
    }
}
