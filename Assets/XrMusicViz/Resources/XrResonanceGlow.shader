// Everything that glows around the Resonance Orb, in one draw call: the corona that hugs its outline, the
// light of its heart, the orbit line and the orbiting motes. All additive, all placed in the vertex shader.
// uv0.z of the mesh says which of the four a vertex belongs to.
Shader "XrMusicViz/ResonanceGlow"
{
    Properties
    {
        _Ramp0 ("Bottom colour", Color) = (1, 0.55, 0.15, 1)
        _Ramp1 ("Lower colour", Color) = (1, 0.15, 0.65, 1)
        _Ramp2 ("Upper colour", Color) = (0.55, 0.2, 1, 1)
        _Ramp3 ("Top colour", Color) = (0.1, 0.85, 1, 1)
        _CoreColor ("Heart light (alpha: strength)", Color) = (0.7, 0.9, 1, 0.4)
        _CoronaColor ("Corona (alpha: strength)", Color) = (0.8, 0.4, 1, 0.2)
        _OrbRadius ("Radius", Float) = 0.76
        _NoiseScale ("Ripple frequency", Float) = 5.5
        _Ring ("Orbit radius, angle, lift, streak", Vector) = (1.22, 0, 0, 1)
        _Halo ("Heart size, mote light, twinkle, clock", Vector) = (0.6, 0.8, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            #include "XrResonanceOrbField.cginc"

            half4 _CoreColor;
            half4 _CoronaColor;
            float4 _Ring;
            float4 _Halo;
            float4x4 _RingTilt;
            float4 _Kicks[3];  // xy: where on the orbit a beat landed, z: seconds ago, w: strength

            struct appdata
            {
                float4 vertex : POSITION;    // mote: angle, radial offset, height. Others: angle, reach
                float4 corner : TEXCOORD0;   // xy: corner, z: kind (0 mote, 1 heart, 2 corona, 3 orbit), w: random
                float4 extra : TEXCOORD1;    // mote: size, orbit speed, hue, twinkle phase
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : TEXCOORD0;
                float3 uv : TEXCOORD1;       // xy: shape coordinates, z: kind
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // The surge of one beat along the orbit: it starts where the shell was struck and runs both ways.
            float XrSurge(float2 at, float4 kick)
            {
                float away = acos(clamp(dot(at, kick.xy), -1.0, 1.0));
                float t = (kick.z - away * 0.11) * 10.0;
                return t > 0.0 ? t * exp(1.0 - t) * kick.w : 0.0;
            }

            float XrSurges(float2 at)
            {
                return XrSurge(at, _Kicks[0]) + XrSurge(at, _Kicks[1]) + XrSurge(at, _Kicks[2]);
            }

            float3 XrOnOrbit(float2 at, float radius, float height)
            {
                return mul(_RingTilt, float4(at.x * radius, height, at.y * radius, 0.0)).xyz;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.corner.z;
                float2 corner = v.corner.xy;
                float3 uv = float3(corner, kind);
                float3 color = float3(0, 0, 0);
                float scale = length(mul(unity_ObjectToWorld, float4(1, 0, 0, 0)).xyz);

                if (kind < 0.5)
                {
                    // A mote: it orbits, is thrown outward by each beat, and streaks along its path.
                    float angle = v.vertex.x + _Ring.y * v.extra.y;
                    float2 at = float2(cos(angle), sin(angle));
                    float surge = XrSurges(at);
                    float rnd = v.corner.w;
                    float radius = _Ring.x + v.vertex.y + (_Ring.z + surge * 0.11) * (0.35 + 1.3 * rnd);
                    float height = v.vertex.z * (1.0 + 2.5 * surge) + sin(angle * 3.0 + v.extra.w) * 0.012;
                    float3 center = UnityObjectToViewPos(float4(XrOnOrbit(at, radius, height), 1.0));
                    float3 tangent = XrOnOrbit(float2(-at.y, at.x), 1.0, 0.0);
                    float3 heading = mul((float3x3)UNITY_MATRIX_V, mul((float3x3)unity_ObjectToWorld, tangent));
                    float run = length(heading.xy);
                    float2 along = run > 1e-5 ? heading.xy / run : float2(1, 0);
                    float2 across = float2(-along.y, along.x);
                    float stretch = 1.0 + _Ring.w * saturate(run / max(scale, 1e-5));
                    float size = v.extra.x * (1.0 + 0.25 * surge) * scale;
                    center.xy += (along * (corner.x * stretch) + across * corner.y) * size;
                    o.pos = mul(UNITY_MATRIX_P, float4(center, 1.0));

                    float twinkle = 0.8 + 0.2 * sin(_Halo.w * 2.3 + v.extra.w);
                    float flash = rnd > 0.62 ? _Halo.z : 0.0;
                    color = lerp(XrRamp(v.extra.z), float3(1, 1, 1), 0.2 + 0.5 * flash)
                          * (_Halo.y * twinkle * (1.0 + 1.4 * flash + 0.7 * surge));
                }
                else if (kind < 1.5)
                {
                    // The light of the heart: one soft billboard at the centre.
                    float3 center = UnityObjectToViewPos(float4(0, 0, 0, 1));
                    center.xy += corner * (_Halo.x * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(center, 1.0));
                    color = _CoreColor.rgb * _CoreColor.a;
                }
                else if (kind < 2.5)
                {
                    // The corona: a ring in the plane facing this eye, laid along the outline of the shell.
                    float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                    float dist = max(length(eye), 1e-3);
                    float3 toEye = eye / dist;
                    float3 right = cross(float3(0, 1, 0), toEye);
                    float len = length(right);
                    right = len > 1e-3 ? right / len : float3(1, 0, 0);
                    float3 up = cross(toEye, right);
                    float3 ring = right * cos(v.vertex.x) + up * sin(v.vertex.x);
                    // The outline an eye sees lies a little toward it from the middle section, so the shape
                    // is read there (by the sine of that angle) and the glow stays on the edge.
                    float toward = min(_OrbRadius * 1.1 / dist, 0.9);
                    XrOrbPoint p = XrOrbSample(ring * sqrt(1.0 - toward * toward) + toEye * toward);
                    float r = _OrbRadius * (1.0 + p.disp);
                    float reach = v.vertex.y;  // 1 is the outline itself
                    // Up close the outline of a ball looks wider than its middle section.
                    float widen = dist / sqrt(max(dist * dist - r * r, dist * dist * 0.1));
                    o.pos = UnityObjectToClipPos(float4(ring * (r * widen * reach), 1.0));
                    uv.x = reach;
                    color = lerp(XrLatitudeTint(p.u), _CoronaColor.rgb, 0.4)
                          * (_CoronaColor.a * (0.55 + 0.9 * p.spec + 0.8 * XrRingLight(p.rings)));
                }
                else
                {
                    // The orbit itself: a hair of light that ripples as the beat runs round it.
                    float2 at = float2(cos(v.vertex.x), sin(v.vertex.x));
                    float surge = XrSurges(at);
                    float3 center = XrOnOrbit(at, _Ring.x + _Ring.z * 0.8 + surge * 0.09, 0.0);
                    float3 heading = XrOnOrbit(float2(-at.y, at.x), 1.0, 0.0);
                    float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
                    float3 side = cross(heading, eye - center);
                    side *= rsqrt(max(dot(side, side), 1e-8));
                    o.pos = UnityObjectToClipPos(float4(center + side * (corner.y * 0.006), 1.0));
                    float hue = abs(frac(v.vertex.x * 0.15915494) * 2.0 - 1.0);
                    color = XrRamp(hue) * (_Halo.y * (0.2 + 0.7 * surge));
                }

                o.color = color;
                o.uv = uv;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float kind = i.uv.z;
                float a;
                if (kind < 0.5)
                {
                    float r2 = dot(i.uv.xy, i.uv.xy);
                    a = (exp(-r2 * 5.0) * 0.5 + exp(-r2 * 24.0) * 0.8) * saturate((1.0 - r2) * 3.0);
                }
                else if (kind < 1.5)
                {
                    float r2 = dot(i.uv.xy, i.uv.xy);
                    a = (exp(-r2 * 6.0) * 0.45 + exp(-r2 * 34.0) * 0.75) * saturate((1.0 - r2) * 2.0);
                }
                else if (kind < 2.5)
                {
                    float reach = i.uv.x;
                    float inner = saturate((reach - 0.86) / 0.14);
                    a = reach < 1.0
                        ? inner * inner * inner
                        : exp(-(reach - 1.0) * 12.0) * saturate((1.32 - reach) * 6.0);
                }
                else
                {
                    a = saturate(1.0 - i.uv.y * i.uv.y);
                }

                return XrLight(i.color * a);
            }
            ENDCG
        }
    }
}
