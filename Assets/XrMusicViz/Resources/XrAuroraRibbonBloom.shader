// Aurora Ribbon Bloom: veils of light that rise from a glowing heart, curl outward and sway, with motes riding
// them. One static mesh shaped entirely in the vertex shader.
// vertex = (along 0..1, across -1..1, ribbon index)
// uv0 = (layer: 0 ribbon, 1 mote, 2 heart; corner x, corner y; seed), uv1 = (speed seed, phase seed)
// Colours are linear and may exceed 1. Additive light; alpha keeps the coverage for passthrough.
Shader "XrMusicViz/AuroraRibbonBloom"
{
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

            float4 _AbShape[14];  // turn about the axis, lean from upright at the heart, bend, length
            float4 _AbMotion[14]; // sway, twist, level, width
            float4 _AbPulse[4];   // position along, strength
            float4 _AbRamp[8];
            float4 _AbPhase;      // sway, ripple, ray and mote clocks
            float4 _AbTone;       // bass hit, mid hit, treble hit, treble level
            float4 _AbHeart;      // height of the heart, gain

            struct appdata
            {
                float4 vertex : POSITION;
                float4 uv : TEXCOORD0;
                float4 uv2 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 data : TEXCOORD1; // ribbon: along, across, seed, edge-on; sprite: corner
                float kind : TEXCOORD2;  // 0 ribbon, 1 sprite
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 AbColor(float t)
            {
                float f = saturate(t) * 7.0;
                int i = (int)min(f, 6.0);
                return lerp(_AbRamp[i].rgb, _AbRamp[i + 1].rgb, f - i);
            }

            // The bloom leans toward the viewer (-z) so they see into it.
            float3 AbLean(float3 p)
            {
                return float3(p.x, p.y * 0.912 + p.z * 0.41, p.z * 0.912 - p.y * 0.41);
            }

            // A point on the middle line of ribbon i, s of the way out, and which way it is wide there.
            float3 AbCurve(int i, float s, out float3 wide, out float halfWidth)
            {
                float4 shape = _AbShape[i];
                float4 motion = _AbMotion[i];
                float sz, cz;
                sincos(shape.x, sz, cz);
                float3 outward = float3(sz, 0.0, -cz);
                float3 side = float3(cz, 0.0, sz);

                float bend = max(shape.z, 0.05);
                float angle = shape.y + bend * s;
                float sa, ca;
                sincos(angle, sa, ca);
                float radial = shape.w * (cos(shape.y) - ca) / bend;
                float up = shape.w * (sa - sin(shape.y)) / bend;
                float3 across = outward * ca - float3(0.0, sa, 0.0); // normal of the arc in its own plane

                float sway = motion.x * s;
                float3 p = outward * radial + float3(0.0, up, 0.0)
                    + side * (sway * sin(6.0 * s - _AbPhase.x + 1.7 * i))
                    + across * (0.8 * sway * sin(9.0 * s - _AbPhase.y + 1.9 * i));

                float twist = motion.y + sin(3.4 * s - 0.55 * _AbPhase.x + 2.3 * i);
                wide = side * cos(twist) + across * sin(twist);
                halfWidth = 0.5 * motion.w * pow(saturate(sin(3.14159265 * (0.06 + 0.9 * s))), 0.8) * (1.0 - 0.2 * s);
                return p;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int i = (int)(v.vertex.z + 0.5);
                float layer = v.uv.x;
                float3 heart = float3(0.0, _AbHeart.x, 0.0);

                if (layer > 0.5)
                {
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                    float pixelAtOneMetre = 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float3 centre;
                    float radius;
                    float4 color;
                    if (layer > 1.5)
                    {
                        // The heart: a wide soft halo and a small hot centre.
                        float inner = step(0.5, v.uv.w);
                        centre = heart;
                        radius = lerp(0.27, 0.075, inner) * (1.0 + 0.45 * _AbTone.x);
                        color = float4(AbColor(lerp(0.3, 0.06, inner)) * (lerp(0.7, 1.9, inner) + 0.7 * _AbTone.x) * _AbHeart.y,
                            lerp(0.42, 0.95, inner));
                    }
                    else
                    {
                        // Motes drift out along their ribbon; treble hits light some of them up.
                        float seed = v.uv.w;
                        float cycle = frac(v.uv2.y + _AbPhase.w * (0.5 + 0.7 * v.uv2.x));
                        float s = 0.12 + 0.86 * cycle;
                        float3 wide;
                        float halfWidth;
                        float3 p = AbCurve(i, s, wide, halfWidth);
                        p += wide * ((seed * 2.0 - 1.0) * (halfWidth + 0.05 * cycle));
                        p.y += 0.14 * cycle * v.uv2.x;
                        float spark = _AbTone.z * step(0.6, seed);
                        centre = AbLean(p) + heart;
                        radius = 0.006 + 0.007 * v.uv2.x + 0.01 * spark;
                        color = float4(AbColor(0.25 + 0.75 * s) * (1.3 + 1.2 * spark),
                            sin(3.14159265 * cycle) * saturate(0.25 + 0.7 * _AbTone.w + spark));
                    }

                    float3 view = mul(UNITY_MATRIX_V, mul(unity_ObjectToWorld, float4(centre, 1.0))).xyz;
                    float size = max(radius * scale, length(view) * pixelAtOneMetre * 1.5);
                    color.a *= radius * scale / size;
                    view.xy += v.uv.yz * size;
                    o.pos = mul(UNITY_MATRIX_P, float4(view, 1.0));
                    o.color = color;
                    o.data = float4(v.uv.yz, 0.0, 0.0);
                    o.kind = 1.0;
                    return o;
                }

                float s = v.vertex.x;
                float3 wide, unused;
                float halfWidth, unusedWidth;
                float3 centre = AbCurve(i, s, wide, halfWidth);
                float3 ahead = AbCurve(i, s + 0.015, unused, unusedWidth);
                float3 local = AbLean(centre + wide * (v.vertex.y * halfWidth)) + heart;
                float3 normal = mul((float3x3)unity_ObjectToWorld, AbLean(cross(ahead - centre, wide)));
                float3 world = mul(unity_ObjectToWorld, float4(local, 1.0)).xyz;
                float3 toEye = _WorldSpaceCameraPos - world;
                float facing = dot(normal, toEye) * rsqrt(max(dot(normal, normal) * dot(toEye, toEye), 1e-14));

                float pulse = 0.0;
                for (int n = 0; n < 4; n++)
                {
                    float d = (s - _AbPulse[n].x) / 0.085;
                    pulse += _AbPulse[n].y * exp(-d * d);
                }

                // Hue runs from the heart outward; the inner ribbons sit a little further along the palette.
                float hue = 0.04 + 0.86 * s + 0.1 * sin(2.0 * _AbShape[i].x + i) + 0.14 * step(7.5, v.vertex.z);
                float light = (0.46 + 0.95 * _AbMotion[i].z + 1.5 * pulse) * (1.0 - 0.28 * saturate(local.z * 1.5));
                float alpha = smoothstep(0.0, 0.26, s) * (1.0 - smoothstep(0.68, 1.0, s));

                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.color = float4(AbColor(hue) * (light * _AbHeart.y), saturate(alpha * (1.0 + 0.5 * pulse)));
                o.data = float4(s, v.vertex.y, v.uv.w, 1.0 - abs(facing));
                o.kind = 0.0;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 rgb = i.color.rgb;
                float alpha = i.color.a;
                if (i.kind > 0.5)
                {
                    float r2 = dot(i.data.xy, i.data.xy);
                    float core = exp(-r2 * 14.0);
                    alpha *= (exp(-r2 * 4.0) * 0.55 + core * 0.7) * saturate((1.0 - r2) * 3.0);
                    rgb *= 1.0 + core * 0.4;
                }
                else
                {
                    // A veil: a bright hem near one edge, light thinning across it, and fine rays that shimmer.
                    float s = i.data.x;
                    float across = i.data.y * 0.5 + 0.5;
                    float seed = i.data.z;
                    float d = (across - 0.11) / 0.07;
                    float hem = exp(-d * d);
                    float veil = (1.0 - across) * (1.0 - across) * 0.55 + 0.05;
                    float edge = saturate(14.0 * across) * saturate(4.0 * (1.0 - across));
                    float ray = sin(112.0 * s + 3.0 * sin(29.0 * s - 1.3 * _AbPhase.z + seed) + 11.0 * seed)
                        * sin(43.0 * s + 0.8 * _AbPhase.z + 5.0 * seed);
                    float rays = max(0.0, 1.0 + (0.45 + 0.55 * _AbTone.w) * ray);
                    alpha *= (0.78 * hem + veil * rays * (1.0 + 0.7 * i.data.w)) * edge;
                    rgb *= 1.0 + 0.4 * hem;
                }

                return half4(XrToneMap((half3)rgb), saturate(alpha));
            }
            ENDCG
        }
    }
}
