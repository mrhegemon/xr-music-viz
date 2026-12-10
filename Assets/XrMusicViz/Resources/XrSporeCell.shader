// Light for Spore Flock: soft dots, glints and, above all, living cells. One mesh (see SporeGlow.cs) holds
// billboard sprites and one ring that always faces the viewer; uv.w picks the shape.
// Colours are linear and may exceed 1, alpha is strength. Additive, with coverage kept in alpha so it
// still reads over passthrough.
//
// A cell is drawn entirely here: a wobbling membrane with a bright arc on one side, a faint outer coat, a
// translucent body that is lit from the rim, a nucleus that drifts about and a few organelles that orbit it.
// The membrane never gets thinner than about a pixel, and the organelles fade in as the cell grows on screen.
// Near cells are brighter than far ones, measured against the middle of the flock.
Shader "XrMusicViz/SporeCell"
{
    Properties
    {
        _DepthNear ("Near gain", Float) = 1
        _DepthFar ("Far gain", Float) = 1
        _DepthSpan ("Half depth m", Float) = 1
    }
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

            // uv.w codes, the same numbers as in SporeGlow.cs. A cell carries a seed in the fraction (4.0 .. 4.97).
            //   0 soft dot, 1 star, 2 sparkle, 3 membrane echo, 4 cell   (sprites)
            //   30 ring that always faces the viewer                     (ribbon closed into a circle)

            float _DepthNear;
            float _DepthFar;
            float _DepthSpan;

            struct appdata
            {
                float4 vertex : POSITION;   // sprite or ring centre
                float3 normal : NORMAL;     // cell: (wobble, glint, flash); ring: (cos, sin, radius)
                float4 color : COLOR;
                float4 uv : TEXCOORD0;      // xy: where on the piece, z: radius or half width, w: shape
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 uv : TEXCOORD1;
                float3 second : TEXCOORD2;
                float4 aux : TEXCOORD3;     // x: quad units per pixel
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float code = v.uv.w;
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float cover = 1.0;
                float perPixel = 0.0;
                if (code < 29.5)
                {
                    float radius = v.uv.z * scale;
                    float3 toEye = _WorldSpaceCameraPos - world;
                    float dist = length(toEye);
                    // Never smaller than a pixel or two: widen and dim instead of shimmering.
                    float pixelSize = 2.0 * dist / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float wide = radius > 0.0 ? max(radius, pixelSize * 1.6) : 0.0;
                    cover = radius / max(wide, 1e-6);
                    perPixel = pixelSize / max(wide, 1e-6);

                    // Depth against the middle of the flock: the near side is brighter than the far side.
                    float3 hub = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                    float depth = (dist - length(_WorldSpaceCameraPos - hub)) / max(_DepthSpan * scale, 1e-3);
                    cover *= lerp(_DepthNear, _DepthFar, saturate(0.5 + 0.5 * depth));

                    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                    viewPos.xy += v.uv.xy * wide;
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                }
                else
                {
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                    viewPos.xy += v.normal.xy * ((v.normal.z + v.uv.y * v.uv.z) * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                }

                o.color = float4(v.color.rgb, v.color.a * cover);
                o.uv = v.uv;
                o.second = v.normal;
                o.aux = float4(perPixel, 0.0, 0.0, 0.0);
                return o;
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
                    float kind = floor(code + 0.02);
                    float px = max(i.aux.x, 1e-4);
                    if (kind < 0.5)
                    {
                        float core = exp(-r2 * 22.0);
                        a = (exp(-r2 * 4.5) * 0.55 + core * 0.55) * rim;
                        rgb *= 1.0 + 0.7 * core;
                    }
                    else if (kind < 1.5)
                    {
                        float core = exp(-r2 * 30.0);
                        a = saturate(core + exp(-r2 * 6.0) * 0.22) * rim;
                        rgb = rgb * (1.0 + core) + core * 0.25;
                    }
                    else if (kind < 2.5)
                    {
                        float2 s = abs(q);
                        float core = exp(-r2 * 30.0);
                        float spikes = exp(-s.x * 24.0 - s.y * 3.4) + exp(-s.y * 24.0 - s.x * 3.4);
                        a = saturate(core + spikes * 0.6 + exp(-r2 * 5.0) * 0.18) * saturate(1.0 - r2);
                        rgb *= 1.0 + 0.8 * core;
                    }
                    else if (kind < 3.5)
                    {
                        // A thin ring of membrane, for the echo of a shock wave.
                        float de = (sqrt(r2) - 0.8) / max(0.05, 0.9 * px);
                        a = exp(-de * de) * rim;
                    }
                    else
                    {
                        float r = sqrt(r2);
                        float seed = code - kind;
                        float t = _Time.y;
                        float ph = seed * 43.98;
                        float flash = saturate(i.second.z);
                        float ang = atan2(q.y, q.x + 1e-5);

                        // The membrane: a round cell that wobbles with the mids. Whole number lobes, so it has no seam.
                        float wob = i.second.x * (0.6 * sin(2.0 * ang + ph + 1.7 * t) + 0.4 * sin(3.0 * ang - 1.3 * ph + 2.3 * t));
                        float rm = 0.66 * (1.0 + wob);
                        float sig = max(0.045, 0.65 * px) * (1.0 + 0.5 * flash);
                        float dm = (r - rm) / sig;
                        float ring = exp(-dm * dm);
                        float dc = (r - rm * 1.17) / (sig * 1.6);
                        float coat = exp(-dc * dc) * 0.38;
                        float body = 1.0 - smoothstep(rm - sig, rm + sig, r);
                        float edge = saturate(r / rm);
                        float cyto = body * (0.07 + 0.28 * edge * edge * edge);
                        float wall = step(rm, r) * exp(-(r - rm) / 0.10) * 0.20;

                        // A bright arc on the upper left, so each cell reads as a little glass ball.
                        float2 dir = q / max(r, 1e-4);
                        float spec = pow(saturate(dot(dir, float2(-0.6, 0.8))), 5.0);

                        // The nucleus drifts about inside.
                        float2 nc = float2(cos(t * 0.31 + ph), sin(t * 0.23 + ph * 1.7)) * 0.12;
                        float2 dn = q - nc;
                        float dn2 = dot(dn, dn);
                        float nuc = exp(-dn2 / 0.035) * body;
                        float core = exp(-dn2 / 0.006) * body;

                        // Organelles orbit it. They only show once the cell is big enough on screen to hold them.
                        float org = 0.0;
                        float vis = saturate((1.0 / px - 14.0) / 16.0);
                        if (vis > 0.0)
                        {
                            float ro = 0.8 + 0.5 * frac(seed * 13.7);
                            float a1 = ph + t * 0.18;
                            float a2 = ph + 1.9 - t * 0.25;
                            float a3 = ph + 3.8 + t * 0.32;
                            float a4 = ph + 5.7 - t * 0.39;
                            float2 d1 = q - (nc + ro * 0.30 * float2(cos(a1), sin(a1)));
                            float2 d2 = q - (nc + ro * 0.26 * float2(cos(a2), sin(a2)));
                            float2 d3 = q - (nc + ro * 0.36 * float2(cos(a3), sin(a3)));
                            float2 d4 = q - (nc + ro * 0.22 * float2(cos(a4), sin(a4)));
                            org = (exp(-dot(d1, d1) / 0.003) + exp(-dot(d2, d2) / 0.003)
                                 + exp(-dot(d3, d3) / 0.003) + exp(-dot(d4, d4) / 0.003)) * vis * body;
                        }

                        // A glint that runs round the membrane when the highs hit.
                        float gl = 0.0;
                        float glint = i.second.y;
                        if (glint > 0.01)
                        {
                            float ga = ph * 3.0 + t * 1.4;
                            float2 gd = q - rm * float2(cos(ga), sin(ga));
                            gl = glint * (exp(-dot(gd, gd) * 160.0)
                               + 0.6 * (exp(-abs(gd.x) * 40.0 - abs(gd.y) * 5.0) + exp(-abs(gd.y) * 40.0 - abs(gd.x) * 5.0)))
                               * saturate(1.0 - r2);
                        }

                        float3 white = float3(1.0, 1.0, 1.0);
                        float3 membrane = lerp(rgb, white, 0.25 + 0.4 * spec) * (1.0 + 1.2 * spec);
                        float3 nucleus = lerp(rgb, white, 0.5);
                        float aRing = ring * 0.95;
                        float aSoft = coat * 0.9 + cyto * 0.7 + wall;
                        float aNuc = nuc * 0.75 * (1.0 + flash);
                        float aCore = core * 0.9;
                        float aOrg = org * 0.55;
                        float asum = aRing + aSoft + aNuc + aCore + aOrg + gl;
                        float3 acc = membrane * aRing + rgb * (aSoft + aOrg * 0.4) + nucleus * aNuc
                                   + white * (aCore + aOrg * 0.9 + gl);
                        a = saturate(asum) * rim;
                        rgb = acc / max(asum, 1e-4);
                    }
                }
                else
                {
                    float x2 = saturate(i.uv.y * i.uv.y);
                    a = exp(-x2 * 3.2) * saturate((1.0 - x2) * 3.0);
                }

                return float4(XrToneMap(rgb), saturate(i.color.a * a));
            }
            ENDCG
        }
    }
}
