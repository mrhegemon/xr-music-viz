// Light for the comet, rain, constellation and flock visuals. One mesh (see FlockGlow.cs) holds
// billboard sprites, camera-facing ribbons and flat pieces; uv.w picks the shape.
// Colours are linear and may exceed 1, alpha is strength. Additive, with coverage kept in alpha so it
// still reads over passthrough.
Shader "XrMusicViz/FlockGlow"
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

            // uv.w codes, the same numbers as in FlockGlow.cs:
            //   0 soft dot, 1 star, 2 sparkle, 3 paper lantern, 4 spore      (sprites)
            //   10 soft ribbon, 11 ribbon with a hot core                    (ribbons)
            //   20 flat ring, 21 flat pool of light, 22 kite sail            (flat quads)
            //   30 ring that always faces the viewer                         (ribbon closed into a circle)

            struct appdata
            {
                float4 vertex : POSITION;   // sprite or ring centre, ribbon centre line or flat corner
                float3 normal : NORMAL;     // ribbon direction; ring: (cos, sin, radius); sail: second colour
                float4 color : COLOR;
                float4 uv : TEXCOORD0;      // xy: where on the piece, z: radius, half width or spar, w: shape
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float4 uv : TEXCOORD1;
                float3 second : TEXCOORD2;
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
                float cover = 1.0;
                if (code < 19.5)
                {
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                    float radius = v.uv.z * scale;
                    float3 toEye = _WorldSpaceCameraPos - world;
                    // Never thinner than a pixel or three: widen and dim instead of shimmering.
                    float pixelSize = 2.0 * length(toEye) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float least = pixelSize * (code < 9.5 ? 1.6 : 0.9);
                    float wide = radius > 0.0 ? max(radius, least) : 0.0;
                    cover = radius / max(wide, 1e-6);
                    if (code < 9.5)
                    {
                        float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                        viewPos.xy += v.uv.xy * wide;
                        o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                    }
                    else
                    {
                        float3 along = mul((float3x3)unity_ObjectToWorld, v.normal);
                        float3 side = cross(along, toEye);
                        side *= rsqrt(max(dot(side, side), 1e-16));
                        world += side * (v.uv.y * wide);
                        o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                    }
                }
                else if (code < 29.5)
                {
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                }
                else
                {
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                    viewPos.xy += v.normal.xy * ((v.normal.z + v.uv.y * v.uv.z) * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                }

                o.color = float4(v.color.rgb, v.color.a * cover);
                o.uv = v.uv;
                o.second = v.normal;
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
                        // A paper lantern lit from inside: ribbed barrel, two wooden rings and a tassel.
                        float2 p = abs(q);
                        float body = 1.0 - (pow(p.x / 0.74, 2.4) + pow(p.y / 0.74, 2.4));
                        float inside = saturate(body * 8.0);
                        float candle = exp(-(q.x * q.x * 5.0 + (q.y + 0.1) * (q.y + 0.1) * 3.4));
                        float rib = 0.8 + 0.2 * abs(cos(q.y * 13.0));
                        float cap = step(p.x, 0.36) * step(0.68, p.y) * step(p.y, 0.84);
                        float tassel = step(p.x, 0.055) * step(q.y, -0.84);
                        float3 paper = i.color.rgb * (0.45 + 0.6 * candle) * rib
                                     + float3(1.0, 0.78, 0.42) * (candle * candle * candle * 0.6);
                        paper += i.color.rgb * saturate(1.0 - body * 2.6) * 0.3;
                        rgb = lerp(paper, i.color.rgb * 0.4 + 0.04, max(cap, tassel));
                        a = max(inside * 0.95, max(cap * 0.95, tassel * 0.7));
                    }
                    else
                    {
                        // A spore: a bright nucleus inside a thin membrane.
                        float d = (sqrt(r2) - 0.64) * 9.0;
                        float nucleus = exp(-r2 * 24.0);
                        float haze = exp(-r2 * 3.0) * rim;
                        a = saturate(nucleus + exp(-d * d) * 0.45 + haze * 0.26);
                        rgb *= 1.0 + 0.9 * nucleus;
                    }
                }
                else if (code < 19.5)
                {
                    float x2 = saturate(i.uv.y * i.uv.y);
                    if (code < 10.5)
                    {
                        a = exp(-x2 * 3.2) * saturate((1.0 - x2) * 3.0);
                    }
                    else
                    {
                        float core = exp(-x2 * 9.0);
                        a = saturate((1.0 - x2) * 1.3) * 0.55 + core * 0.45;
                        rgb *= 1.0 + 0.45 * core;
                    }
                }
                else if (code < 20.5)
                {
                    float d = (sqrt(r2) - 0.8) * 9.0;
                    a = exp(-d * d) * saturate((1.0 - r2) * 4.0);
                }
                else if (code < 21.5)
                {
                    a = exp(-r2 * 3.2) * saturate((1.0 - r2) * 2.0);
                }
                else if (code > 29.5)
                {
                    float x2 = saturate(i.uv.y * i.uv.y);
                    a = exp(-x2 * 3.2) * saturate((1.0 - x2) * 3.0);
                }
                else
                {
                    // Kite sail. q.x is across, q.y from the foot (-1) to the nose (1); uv.z is the cross spar.
                    float spar = i.uv.z;
                    float e = q.y > spar ? (1.0 - q.y) / (1.0 - spar) : (q.y + 1.0) / (spar + 1.0);
                    e = saturate(e - abs(q.x));
                    float hem = exp(-e * e * 70.0);
                    float spine = exp(-q.x * q.x * 700.0);
                    float bar = exp(-(q.y - spar) * (q.y - spar) * 500.0);
                    float strut = saturate(hem + spine * 0.8 + bar * 0.8);
                    float3 panel = q.x * (q.y - spar) > 0.0 ? i.color.rgb : i.second;
                    rgb = panel * (0.5 + 0.45 * (1.0 - e)) + (panel * 0.55 + 0.35) * strut * 0.75;
                    a = lerp(0.7, 0.95, strut);
                }

                return float4(XrToneMap(rgb), saturate(i.color.a * a));
            }
            ENDCG
        }
    }
}
