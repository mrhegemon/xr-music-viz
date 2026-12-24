// Raymarched 3D fractals for the fractal scenes. The mesh is a sphere around the solid; each
// fragment marches from the camera through that sphere. Formula 0 is a kaleidoscopic fold
// world (Aestrethra), 1 a Mandelbulb, 2 a Mandelbox, 3 a quaternion Julia set.
// Additive light; misses stay clear so passthrough shows through.
Shader "XrMusicViz/FractalWorld"
{
    Properties
    {
        _Ramp0 ("Bottom colour", Color) = (1, 0.55, 0.15, 1)
        _Ramp1 ("Lower colour", Color) = (1, 0.15, 0.65, 1)
        _Ramp2 ("Upper colour", Color) = (0.55, 0.2, 1, 1)
        _Ramp3 ("Top colour", Color) = (0.1, 0.85, 1, 1)
        _Formula ("Formula", Float) = 0
        _Power ("Power", Float) = 8
        _Fold ("Fold", Float) = 1.15
        _Scale ("Scale", Float) = 2.15
        _Bass ("Bass", Float) = 0
        _Mid ("Mid", Float) = 0
        _Treble ("Treble", Float) = 0
        _Pulse ("Pulse", Float) = 0
        _Clock ("Clock", Float) = 0
        _Fly ("Fly", Float) = 0
        _Spin ("Spin", Float) = 0
        _Julia ("Julia constant", Vector) = (-0.2, 0.6, 0.2, 0)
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
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "XrCommon.cginc"

            float4 _Ramp0, _Ramp1, _Ramp2, _Ramp3;
            float _Formula, _Power, _Fold, _Scale;
            float _Bass, _Mid, _Treble, _Pulse, _Clock, _Fly, _Spin;
            float4 _Julia;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                return o;
            }

            float2 rot2(float2 p, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            float3 palette(float t)
            {
                t = saturate(t);
                float3 a = lerp(_Ramp0.rgb, _Ramp1.rgb, saturate(t * 3.0));
                float3 b = lerp(_Ramp2.rgb, _Ramp3.rgb, saturate(t * 3.0 - 2.0));
                return t < 0.66 ? lerp(a, _Ramp2.rgb, saturate(t * 3.0 - 1.0)) : b;
            }

            // Distance estimate and an orbit trap used for colour.
            float mapFractal(float3 p, out float trap)
            {
                trap = 1e5;
                float formula = _Formula;

                if (formula < 0.5)
                {
                    // Kaleidoscopic fold world: abs folds, a plane swap, a twist, then a scale.
                    float scale = _Scale;
                    float s = 1.0;
                    float3 offset = float3(1.05, 0.82 + _Mid * 0.18, 1.18);
                    [loop] for (int i = 0; i < 7; i++)
                    {
                        p = abs(p);
                        if (p.x < p.y) p.xy = p.yx;
                        if (p.x < p.z) p.xz = p.zx;
                        if (p.y < p.z) p.yz = p.zy;
                        p.xy = rot2(p.xy, _Fold + _Clock * 0.07);
                        p.xz = rot2(p.xz, _Fold * 0.37);
                        float r2 = dot(p, p);
                        if (r2 < 0.25)
                        {
                            float k = 0.25 / max(r2, 1e-4);
                            p *= k;
                            s *= k;
                        }
                        else if (r2 < 1.0)
                        {
                            float k = 1.0 / r2;
                            p *= k;
                            s *= k;
                        }
                        p = p * scale - offset * (scale - 1.0);
                        s *= scale;
                        trap = min(trap, length(p.xy));
                    }
                    return (length(p) - 1.35) / max(s, 1e-4);
                }

                if (formula < 1.5)
                {
                    float3 z = p;
                    float dr = 1.0;
                    float r = 0.0;
                    float power = _Power;
                    [loop] for (int i = 0; i < 7; i++)
                    {
                        r = length(z);
                        if (r > 2.0) break;
                        float theta = acos(clamp(z.z / max(r, 1e-5), -1.0, 1.0));
                        float phi = atan2(z.y, z.x);
                        dr = pow(max(r, 1e-5), power - 1.0) * power * dr + 1.0;
                        float zr = pow(r, power);
                        theta *= power;
                        phi *= power;
                        z = zr * float3(sin(theta) * cos(phi), sin(theta) * sin(phi), cos(theta));
                        z += p;
                        trap = min(trap, length(z));
                    }
                    r = max(r, 1e-5);
                    return 0.5 * log(r) * r / max(dr, 1e-5);
                }

                if (formula < 2.5)
                {
                    float3 z = p;
                    float dr = 1.0;
                    float scale = _Scale;
                    float minR = 0.5;
                    float fixedR = 1.0;
                    [loop] for (int i = 0; i < 8; i++)
                    {
                        z = clamp(z, -1.0, 1.0) * 2.0 - z;
                        float r2 = dot(z, z);
                        if (r2 < minR)
                        {
                            float k = fixedR / minR;
                            z *= k;
                            dr *= k;
                        }
                        else if (r2 < fixedR)
                        {
                            float k = fixedR / r2;
                            z *= k;
                            dr *= k;
                        }
                        z = z * scale + p;
                        dr = dr * abs(scale) + 1.0;
                        trap = min(trap, length(z));
                    }
                    return length(z) / max(abs(dr), 1e-5);
                }

                // Quaternion Julia: q <- q^2 + c, derivative tracked as |dq|.
                float4 q = float4(p, 0.0);
                float4 c = _Julia;
                float dq = 1.0;
                float r = 0.0;
                [loop] for (int i = 0; i < 8; i++)
                {
                    r = length(q);
                    if (r > 4.0) break;
                    dq = 2.0 * r * dq;
                    q = float4(
                        q.x * q.x - q.y * q.y - q.z * q.z - q.w * q.w,
                        2.0 * q.x * q.y,
                        2.0 * q.x * q.z,
                        2.0 * q.x * q.w) + c;
                    trap = min(trap, length(q.xyz));
                }
                r = max(length(q), 1e-5);
                return 0.5 * r * log(r) / max(dq, 1e-5);
            }

            float map(float3 p, out float trap)
            {
                float spin = _Spin;
                p.xy = rot2(p.xy, spin);
                p.xz = rot2(p.xz, spin * 0.61);
                p += float3(sin(_Clock * 0.31), cos(_Clock * 0.23), sin(_Clock * 0.17)) * _Fly;
                // Object-space sphere radius is 0.5; formulas live near radius 1–2.
                float domain = 3.6;
                float d = mapFractal(p * domain, trap);
                return d / domain;
            }

            float3 normalAt(float3 p)
            {
                float trap;
                float2 e = float2(0.0018, 0.0);
                return normalize(float3(
                    map(p + e.xyy, trap) - map(p - e.xyy, trap),
                    map(p + e.yxy, trap) - map(p - e.yxy, trap),
                    map(p + e.yyx, trap) - map(p - e.yyx, trap)));
            }

            bool hitSphere(float3 ro, float3 rd, float radius, out float t0, out float t1)
            {
                float b = dot(ro, rd);
                float c = dot(ro, ro) - radius * radius;
                float h = b * b - c;
                t0 = 0;
                t1 = 0;
                if (h < 0.0) return false;
                h = sqrt(h);
                t0 = -b - h;
                t1 = -b + h;
                return t1 > 0.0;
            }

            half4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 ro = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                float3 rd = normalize(i.local - ro);
                float tEnter, tExit;
                if (!hitSphere(ro, rd, 0.5, tEnter, tExit)) discard;
                tEnter = max(tEnter, 0.0);

                float t = tEnter;
                float trap = 0.0;
                float glow = 0.0;
                float hit = 0.0;
                float3 p = ro;
                [loop] for (int step = 0; step < 36; step++)
                {
                    p = ro + rd * t;
                    float d = map(p, trap);
                    glow += exp(-max(d, 0.0) * 28.0) * 0.018;
                    if (d < 0.0016)
                    {
                        hit = 1.0;
                        break;
                    }
                    t += max(d, 0.004);
                    if (t > tExit) break;
                }

                if (hit < 0.5 && glow < 0.02) discard;

                float3 n = hit > 0.5 ? normalAt(p) : -rd;
                float3 light = normalize(float3(0.35, 0.82, 0.44));
                float diff = saturate(dot(n, light));
                float rim = pow(1.0 - saturate(dot(n, -rd)), 2.2);
                float shade = 0.18 + 0.62 * diff + 0.35 * rim;
                float hue = saturate(trap * 0.35 + _Treble * 0.25 + p.y * 0.4 + 0.35);
                float3 col = palette(hue) * shade;
                col += palette(saturate(hue + 0.25)) * (_Pulse * 0.55 + _Bass * 0.25);
                col *= 0.85 + _Treble * 0.4;
                float alpha = hit > 0.5 ? 0.92 : saturate(glow * 1.8);
                col += palette(0.7) * glow * (0.6 + _Pulse);
                return half4(XrToneMap(col) * alpha, alpha);
            }
            ENDCG
        }
    }
}
