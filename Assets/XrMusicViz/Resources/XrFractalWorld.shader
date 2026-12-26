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
        Blend One One, One OneMinusSrcAlpha
        ZWrite Off
        // March the ray once, including when the viewer steps inside the proxy.
        Cull Front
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
                    // Fold into a single octant. Keep the largest offset on the sorted
                    // axis, then twist the smaller copies around it.
                    float s = 1.0;
                    float3 offset = float3(1.0, 0.91, 0.78) * (_Scale - 1.0);
                    float twist = _Fold + sin(_Clock * 0.28) * 0.09;
                    [loop] for (int i = 0; i < 4; i++)
                    {
                        p = abs(p);
                        if (p.x < p.y) p.xy = p.yx;
                        if (p.x < p.z) p.xz = p.zx;
                        if (p.y < p.z) p.yz = p.zy;
                        p = p * _Scale - offset;
                        s *= _Scale;
                        p.xz = rot2(p.xz, twist);
                        if (i < 3) trap = min(trap, length(p.yz));
                        if (dot(p, p) > 6.25) break;
                    }
                    return (length(p) - 1.12) / s;
                }

                if (formula < 1.5)
                {
                    float3 z = p;
                    float dr = 1.0;
                    float r = 0.0;
                    float power = _Power;
                    [loop] for (int i = 0; i < 6; i++)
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
                        if (i < 3) trap = min(trap, length(z));
                    }
                    r = max(r, 1e-5);
                    return 0.5 * log(r) * r / max(dr, 1e-5);
                }

                if (formula < 2.5)
                {
                    float3 z = p;
                    float dr = 1.0;
                    float scale = _Scale;
                    float minR = 0.31;
                    float fixedR = 1.0;
                    [loop] for (int i = 0; i < 6; i++)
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
                        if (i < 3) trap = min(trap, length(z));
                        if (dot(z, z) > 100.0) break;
                    }
                    return (length(z) - 1.5) / dr;
                }

                // Quaternion Julia: q <- q^2 + c, derivative tracked as |dq|.
                float4 q = float4(p, 0.0);
                float4 c = _Julia;
                float dq = 1.0;
                float r = 0.0;
                [loop] for (int i = 0; i < 9; i++)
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

            float3 rotateRay(float3 p)
            {
                p.xy = rot2(p.xy, _Spin);
                p.xz = rot2(p.xz, _Spin * 0.61 + 0.36);
                return p;
            }

            // Tetrahedral differences sample four corners instead of six faces.
            float3 normalAt(float3 p, float epsilon)
            {
                float trap;
                float2 k = float2(1.0, -1.0);
                float3 n = k.xyy * mapFractal(p + k.xyy * epsilon, trap)
                         + k.yyx * mapFractal(p + k.yyx * epsilon, trap)
                         + k.yxy * mapFractal(p + k.yxy * epsilon, trap)
                         + k.xxx * mapFractal(p + k.xxx * epsilon, trap);
                return n * rsqrt(max(dot(n,n), 1e-12));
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

                // Transform the ray once. Each formula has its own natural radius.
                float domain = _Formula < 0.5 ? 3.68 : _Formula < 1.5 ? 2.75 : _Formula < 2.5 ? 15.9 : 2.88;
                float3 drift = float3(sin(_Clock * 0.31), cos(_Clock * 0.23), sin(_Clock * 0.17)) * _Fly;
                float3 origin = rotateRay(ro + rd * tEnter) * domain + drift;
                float3 ray = rotateRay(rd);
                float limit = (tExit - tEnter) * domain;
                float epsilon = 0.00135 * domain;
                float t = 0.0;
                float trap = 0.0;
                float nearest = domain;
                float3 p = origin;
                float steps = 0.0;
                bool hit = false;
                [loop] for (int step = 0; step < 40; step++)
                {
                    p = origin + ray * t;
                    float d = mapFractal(p, trap);
                    if (d < epsilon)
                    {
                        hit = true;
                        break;
                    }
                    nearest = min(nearest, d);
                    t += d;
                    steps += 1.0;
                    if (t > limit) break;
                }

                if (!hit)
                {
                    float halo = saturate(limit / domain * 5.0) * exp(-nearest * 130.0 / domain) * (0.085 + _Pulse * 0.065);
                    if (halo < 0.001) discard;
                    return half4(palette(0.85) * halo, halo);
                }

                float3 n = normalAt(p, epsilon * 1.9);
                float3 light = rotateRay(normalize(float3(-0.48, 0.68, -0.54)));
                float diffuse = saturate(dot(n, light));
                float rim = 1.0 - saturate(dot(n, -ray));
                float spec = pow(saturate(dot(reflect(ray, n), light)), 16.0);
                float exposed = exp(-max(steps - 4.0, 0.0) * 0.062);
                float3 local = ro + rd * (tEnter + t / domain);
                float orbit = _Formula < 0.5 ? trap * 1.22 : _Formula < 1.5 ? trap
                            : _Formula < 2.5 ? trap * 0.24 : trap * 1.4;
                float hue = saturate(0.01 + orbit * 0.72 + local.y * 1.2 + _Treble * 0.18);
                float3 body = palette(hue);
                float3 edge = palette(saturate(1.0 - hue * 0.8));
                float3 col = body * (0.12 + 1.0 * diffuse + _Bass * 0.09);
                col += edge * (rim * rim) * (0.32 + _Pulse * 0.35);
                col += spec * (0.36 + _Treble * 0.4);
                col *= exposed * (0.93 + _Pulse * 0.36);
                return half4(XrToneMap(col), 0.96);
            }
            ENDCG
        }
    }
}
