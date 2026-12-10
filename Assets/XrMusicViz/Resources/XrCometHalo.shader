// Comet Halo's light. One static mesh (see CometHaloMesh.cs) holds every comet tail, gas tail and head, the band of
// each orbit, the dust circling on them, the shock rings, the layers of the sun and a ring buffer of sparks. This
// shader places all of it on the GPU from a few uniform arrays (where each orbit lies, where each comet is), so the
// CPU writes about seventy vectors a frame and no vertices. uv0.w of the mesh picks the kind of piece:
//   1 dust tail    2 gas tail    3 head layer    4 orbit band    5 orbit dust    6 shock ring    7 sun layer    8 spark
// and uv.w handed to the fragment picks the shape:
//   0 soft dot  1 star  2 four-point flare  3 coma  4 wide aura                       (sprites that face the viewer)
//   10 dust tail  11 gas tail  12 orbit band  13 shock front                          (ribbons)
// Light is additive, with coverage kept in alpha so it still reads over passthrough. Far pieces are dimmer than
// near ones (a depth cue measured from the visual's own origin), and a ribbon is never thinner than about a pixel:
// it widens and dims instead of shimmering on a phone.
Shader "XrMusicViz/CometHalo"
{
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            float4 _Params;       // x clock (seconds), y kick onset, z treble onset, w mid onset
            float4 _Beads;        // where the three mid beads are along a tail (0..1), far off when idle
            float4 _Cue;          // x brightness of the far side, y brightness of the near side
            float4 _OrbitU[3];    // xyz the orbit's long axis, w its radius
            float4 _OrbitW[3];    // xyz its second axis, w its direction of travel (+1 or -1)
            float4 _OrbitN[3];    // xyz its normal, w its phase (radians)
            float4 _OrbitS[3];    // x flare, y mean level of its comets, z half width of its band, w its own onset
            float4 _InkHead[3];   // light of the head and of the front of the dust tail
            float4 _InkTail[3];   // light of the far end of the dust tail
            float4 _InkGas[3];    // light of the gas tail
            float4 _InkCore[3];   // white hot version of the head
            float4 _CometA[12];   // x angle of the head, y arc of the tail (radians), z half width of the tail, w strength
            float4 _CometB[12];   // x radius, y lift out of the plane, z level, w swell
            float4 _Shock[3];     // x radius of the front, y half width outside, z strength (0 when idle), w half width inside
            float4 _ShockInk[3];  // light of each shock front
            float4 _SunA[6];      // x radius, y shape, z spin (radians)
            float4 _SunC[6];      // rgb light, a strength

            struct appdata
            {
                float4 vertex : POSITION;   // spark: where it was born
                float3 normal : NORMAL;     // spark: its velocity
                float4 color : COLOR;       // spark: its light and strength
                float4 a : TEXCOORD0;       // x, y: where on the piece, z: which one, w: kind
                float4 b : TEXCOORD1;       // head: layer; dust: phase, radius, size, speed; spark: birth, life, size, drag
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;   // light (may exceed 1), strength
                float4 uv : TEXCOORD1;      // x, y: where on the piece, z: seed, w: shape
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Wrap(float x)
            {
                return x - 6.2831853 * floor((x + 3.14159265) / 6.2831853);
            }

            // The head end of a tail is rounded off, not cut square. It never reaches zero: a piece of zero size is
            // collapsed to one point of the screen, and a ribbon must not have half of itself there.
            float RoundCap(float s)
            {
                float t = 1.0 - saturate(s / 0.07);
                return max(0.03, sqrt(saturate(1.0 - t * t)));
            }

            // A point on the unit circle of an orbit.
            float3 Circle(int r, float ang)
            {
                return _OrbitU[r].xyz * cos(ang) + _OrbitW[r].xyz * sin(ang);
            }

            // How lit an orbit is at an angle: near the heads of its comets, and longer behind them.
            float Lit(int r, float ang)
            {
                float dir = _OrbitW[r].w;
                float glowSum = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float4 ck = _CometA[r * 4 + k];
                    float d = Wrap(ang - ck.x);
                    float behind = step(0.0, -d * dir);
                    glowSum += ck.w * exp(-d * d * lerp(3.5, 0.8, behind));
                }

                return glowSum;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.a.w;
                float2 corner = v.a.xy;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float3 pivot = mul(unity_ObjectToWorld, float4(0.0, 0.0, 0.0, 1.0)).xyz;

                float3 pos = float3(0.0, 0.0, 0.0);    // the point on the piece, object space
                float3 along = float3(1.0, 0.0, 0.0);  // the way a ribbon runs there
                float3 rgb = float3(0.0, 0.0, 0.0);
                float strength = 0.0;
                float size = 0.0;                      // radius of a sprite or half width of a ribbon, object metres
                float shape = 0.0;
                float seed = 0.0;
                float mode = 0.0;                      // 0 sprite, 1 ribbon facing the viewer, 2 flat, 3 ring facing the viewer
                float cued = 1.0;                      // 1: the far side is dimmer than the near side
                float spin = 0.0;

                if (kind < 1.5)
                {
                    // The dust tail of a comet: an arc of its orbit trailing behind the head, white hot to the
                    // colour of the comet to the colour of its tail.
                    int c = (int)(v.a.z + 0.5);
                    int r = c / 4;
                    float4 ca = _CometA[c];
                    float4 cb = _CometB[c];
                    float s = v.a.x;
                    float ang = ca.x - _OrbitW[r].w * ca.y * s;
                    float wind = 1.0 + 0.14 * s * s;
                    pos = Circle(r, ang) * (cb.x * wind) + _OrbitN[r].xyz * (cb.y * s * s);
                    along = _OrbitW[r].xyz * cos(ang) - _OrbitU[r].xyz * sin(ang);
                    float3 bd = (s - _Beads.xyz) / 0.07;
                    float bead = (r == 1) ? dot(exp(-bd * bd), float3(1.0, 1.0, 1.0)) : 0.0;
                    float g1 = saturate(s / 0.1);
                    float g2 = saturate((s - 0.08) / 0.6);
                    rgb = lerp(lerp(_InkCore[r].rgb, _InkHead[r].rgb, g1), _InkTail[r].rgb, g2) * (1.05 + 0.9 * bead);
                    strength = ca.w * pow(saturate(1.0 - s), 1.15) + bead * 0.5 * (1.0 - 0.5 * s);
                    size = (ca.z * pow(saturate(1.0 - s), 0.85) * (1.0 + 0.35 * bead) + 0.0015) * RoundCap(s);
                    shape = 10.0;
                    seed = (float)c * 1.37;
                    mode = 1.0;
                }
                else if (kind < 2.5)
                {
                    // The gas tail: straight away from the sun, bending a little against the way the comet travels.
                    int c = (int)(v.a.z + 0.5);
                    int r = c / 4;
                    float4 ca = _CometA[c];
                    float4 cb = _CometB[c];
                    float s = v.a.x;
                    float3 headAt = Circle(r, ca.x) * cb.x;
                    float3 away = headAt * rsqrt(max(dot(headAt, headAt), 1e-6));
                    float3 travel = (_OrbitW[r].xyz * cos(ca.x) - _OrbitU[r].xyz * sin(ca.x)) * _OrbitW[r].w;
                    float reach = (0.32 + 0.55 * cb.z) * (1.0 + 0.5 * _OrbitS[r].w);
                    pos = headAt + away * (reach * s) - travel * (0.22 * reach * s * s);
                    along = away - travel * (0.44 * s);
                    rgb = _InkGas[r].rgb;
                    strength = (0.28 + 0.45 * cb.z) * pow(saturate(1.0 - s), 1.4);
                    size = lerp(0.012, 0.05, s) * (0.8 + 0.6 * cb.z) * RoundCap(s);
                    shape = 11.0;
                    seed = (float)c * 2.17 + 3.0;
                    mode = 1.0;
                }
                else if (kind < 3.5)
                {
                    // A comet's head: a coma, a hot core and a star.
                    int c = (int)(v.a.z + 0.5);
                    int r = c / 4;
                    float4 cb = _CometB[c];
                    pos = Circle(r, _CometA[c].x) * cb.x;
                    int layer = (int)(v.b.x + 0.5);
                    if (layer == 0)
                    {
                        size = (0.15 + 0.1 * cb.z) * cb.w;
                        rgb = _InkHead[r].rgb * 1.1;
                        strength = 0.5 + 0.25 * cb.z;
                        shape = 3.0;
                    }
                    else if (layer == 1)
                    {
                        size = (0.05 + 0.03 * cb.z) * cb.w;
                        rgb = _InkCore[r].rgb * 1.35;
                        strength = 1.0;
                        shape = 0.0;
                    }
                    else
                    {
                        size = (0.11 + 0.06 * cb.z) * cb.w;
                        rgb = _InkCore[r].rgb * 1.3;
                        strength = 0.8;
                        shape = 1.0;
                    }
                }
                else if (kind < 4.5)
                {
                    // The band of an orbit: flat in the plane of the orbit, brighter near its comets.
                    int r = (int)(v.a.z + 0.5);
                    float ang = v.a.x * 6.2831853;
                    float4 os = _OrbitS[r];
                    pos = Circle(r, ang) * (_OrbitU[r].w + v.a.y * os.z);
                    float lighted = Lit(r, ang);
                    rgb = lerp(_InkHead[r].rgb, _InkCore[r].rgb, 0.25 * saturate(lighted)) * (1.0 + 0.3 * lighted);
                    strength = (0.09 + 0.14 * os.y + 0.4 * os.x + 0.3 * os.w + 0.3 * lighted) * (0.55 + 0.45 * saturate(os.z / 0.05));
                    size = 1.0;
                    shape = 12.0;
                    mode = 2.0;
                }
                else if (kind < 5.5)
                {
                    // A grain of dust circling on an orbit: brighter near the comets, glinting with the highs.
                    int r = (int)(v.a.z + 0.5);
                    // It rides the orbit's phase (which wraps once a turn, so it is never scaled) and drifts on the clock.
                    float ang = v.b.x + _OrbitN[r].w + _Params.x * _OrbitW[r].w * (v.b.w - 0.8) * 1.2;
                    float4 os = _OrbitS[r];
                    pos = Circle(r, ang) * (_OrbitU[r].w * (1.0 + v.b.y)) + _OrbitN[r].xyz * (v.b.y * 0.5);
                    float twinkle = 0.5 + 0.5 * sin(_Params.x * (2.0 + 5.0 * frac(v.b.w * 17.0)) + v.b.x * 9.0);
                    float lighted = Lit(r, ang);
                    rgb = lerp(_InkHead[r].rgb, _InkCore[r].rgb, 0.45);
                    strength = (0.1 + 0.55 * twinkle * twinkle + 0.5 * lighted) * (0.55 + 0.45 * os.y) * (1.0 + 1.2 * os.w + 0.8 * os.x);
                    size = v.b.z * (1.0 + 0.8 * os.w);
                    shape = 1.0;
                }
                else if (kind < 6.5)
                {
                    // A shock front: a ring that faces the viewer, a bright leading edge and a glow trailing inside it.
                    int k = (int)(v.a.z + 0.5);
                    float4 sh = _Shock[k];
                    float ang = v.a.x * 6.2831853;
                    float edge = lerp(-sh.w, sh.y, step(0.0, corner.y));
                    pos = float3(cos(ang), sin(ang), sh.x + edge);
                    rgb = _ShockInk[k].rgb;
                    strength = sh.z;
                    size = (sh.z > 0.0) ? 1.0 : 0.0;
                    shape = 13.0;
                    mode = 3.0;
                    cued = 0.0;
                }
                else if (kind < 7.5)
                {
                    // A layer of the sun.
                    int k = (int)(v.a.z + 0.5);
                    float4 sa = _SunA[k];
                    float4 sc = _SunC[k];
                    size = sa.x;
                    shape = sa.y;
                    spin = sa.z;
                    rgb = sc.rgb;
                    strength = sc.a;
                    cued = 0.0;
                }
                else
                {
                    // A spark: flies out and slows down on its own.
                    float age = _Params.x - v.b.x;
                    float life = v.b.y;
                    if (age >= 0.0 && age < life)
                    {
                        float drag = max(v.b.w, 0.01);
                        float travelled = (1.0 - exp(-drag * age)) / drag;
                        pos = v.vertex.xyz + v.normal * travelled;
                        float left = saturate(1.0 - age / life);
                        size = v.b.z * (0.45 + 0.55 * left);
                        rgb = v.color.rgb;
                        strength = v.color.a * left * left;
                    }

                    shape = 1.0;
                }

                if (size <= 0.0)
                {
                    o.pos = float4(0.0, 0.0, 0.0, 1.0); // nothing to draw: all corners coincide
                    return o;
                }

                float3 world = mul(unity_ObjectToWorld, float4(pos, 1.0)).xyz;
                float3 toEye = _WorldSpaceCameraPos - world;
                float nearness = saturate(0.5 + 0.5 * (length(_WorldSpaceCameraPos - pivot) - length(toEye)) / max(scale, 1e-4));
                float cue = lerp(1.0, lerp(_Cue.x, _Cue.y, nearness), cued);
                float cover = 1.0;

                if (mode < 0.5)
                {
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                    float cs = cos(spin);
                    float sn = sin(spin);
                    float2 turned = float2(corner.x * cs - corner.y * sn, corner.x * sn + corner.y * cs);
                    viewPos.xy += turned * (size * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                }
                else if (mode < 1.5)
                {
                    float3 dirW = mul((float3x3)unity_ObjectToWorld, along);
                    float3 sideDir = cross(dirW, toEye);
                    sideDir *= rsqrt(max(dot(sideDir, sideDir), 1e-16));
                    float halfW = size * scale;
                    float pixel = 2.0 * length(toEye) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float wide = max(halfW, pixel * 0.8);
                    cover = halfW / max(wide, 1e-6);
                    world += sideDir * (corner.y * wide);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                }
                else if (mode < 2.5)
                {
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                }
                else
                {
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(pivot, 1.0)).xyz;
                    viewPos.xy += pos.xy * (pos.z * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                }

                o.color = float4(rgb, strength * cue * cover);
                o.uv = float4(v.a.x, v.a.y, seed, shape);
                return o;
            }

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float VNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n00 = Hash21(cell);
                float n10 = Hash21(cell + float2(1.0, 0.0));
                float n01 = Hash21(cell + float2(0.0, 1.0));
                float n11 = Hash21(cell + float2(1.0, 1.0));
                return lerp(lerp(n00, n10, f.x), lerp(n01, n11, f.x), f.y);
            }

            float4 frag (v2f i) : SV_Target
            {
                float code = i.uv.w;
                float3 rgb = i.color.rgb;
                float a = 0.0;
                float2 q = i.uv.xy;
                float r2 = dot(q, q);

                if (code < 9.5)
                {
                    float rim = saturate((1.0 - r2) * 3.0);
                    if (code < 0.5)
                    {
                        float core = exp(-r2 * 22.0);
                        a = (exp(-r2 * 4.5) * 0.55 + core * 0.55) * rim;
                        rgb *= 1.0 + 0.7 * core;
                    }
                    else if (code < 1.5)
                    {
                        float core = exp(-r2 * 30.0);
                        a = saturate(core + exp(-r2 * 6.0) * 0.22) * rim;
                        rgb = rgb * (1.0 + core) + core * 0.25;
                    }
                    else if (code < 2.5)
                    {
                        float2 s = abs(q);
                        float core = exp(-r2 * 30.0);
                        float spikes = exp(-s.x * 24.0 - s.y * 3.4) + exp(-s.y * 24.0 - s.x * 3.4);
                        a = saturate(core + spikes * 0.6 + exp(-r2 * 5.0) * 0.18) * saturate(1.0 - r2);
                        rgb *= 1.0 + 0.8 * core;
                    }
                    else if (code < 3.5)
                    {
                        // The coma of a comet: a soft cloud round a brighter middle, gone before its edge.
                        float core = exp(-r2 * 14.0);
                        float cloud = saturate(1.0 - r2);
                        a = cloud * cloud * cloud * 0.62 + core * 0.45;
                        rgb *= 1.0 + 0.5 * core;
                    }
                    else
                    {
                        // A wide soft aura: smooth all the way to zero at its edge.
                        float cloud = saturate(1.0 - r2);
                        a = cloud * cloud * (0.35 + 0.65 * cloud);
                    }
                }
                else if (code < 10.5)
                {
                    // The dust tail: a soft body with a hot middle line and streaks of gas drifting down it.
                    float y = i.uv.y;
                    float x2 = saturate(y * y);
                    float body = exp(-x2 * 2.4) * saturate((1.0 - x2) * 3.0);
                    float hot = exp(-x2 * 12.0);
                    float2 p = float2(y * 2.6 + i.uv.z * 13.1, i.uv.x * 3.2 - _Params.x * 0.9);
                    float n = 0.65 * VNoise(p) + 0.35 * VNoise(p * 2.3 + 7.7);
                    a = body * (0.55 + 0.9 * n) + hot * 0.35 * (1.0 - i.uv.x);
                    rgb *= 1.0 + 0.5 * hot;
                }
                else if (code < 11.5)
                {
                    // The gas tail: wide, soft and streaky.
                    float y = i.uv.y;
                    float x2 = saturate(y * y);
                    float body = exp(-x2 * 2.2) * saturate((1.0 - x2) * 3.0);
                    float2 p = float2(y * 1.8 + i.uv.z * 9.7, i.uv.x * 2.4 - _Params.x * 1.3);
                    float n = 0.6 * VNoise(p) + 0.4 * VNoise(p * 2.1 + 3.3);
                    a = body * (0.5 + 0.9 * n);
                }
                else if (code < 12.5)
                {
                    // The band of an orbit: a thin hot middle in a soft wide glow.
                    float x2 = saturate(i.uv.y * i.uv.y);
                    float hot = exp(-x2 * 30.0);
                    float body = exp(-x2 * 3.5) * saturate((1.0 - x2) * 3.0);
                    a = body * 0.55 + hot * 0.55;
                    rgb *= 1.0 + 0.3 * hot;
                }
                else
                {
                    // The shock front: a bright leading edge (y = 1 is the outer edge) and a long glow trailing inside it.
                    float u = 0.5 - 0.5 * i.uv.y;
                    float trail = exp(-u * 4.6) * saturate(u * 9.0);
                    float du = (u - 0.07) * 20.0;
                    float hot = exp(-du * du);
                    a = trail * 0.55 + hot * 0.9;
                    rgb = rgb * (1.0 + 0.5 * hot) + hot * 0.12;
                }

                return float4(XrToneMap(rgb), saturate(i.color.a * a));
            }
            ENDCG
        }
    }
}
