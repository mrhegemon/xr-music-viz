// Stem Band Layers' surfaces of light in one draw call: the bass wall (bars of light that burn brightest at the
// crest), the soft dots (needle tips, runner beads, thread pulses and the peak caps on the wall), the glow the
// wall throws on the floor and the mist round the braid. Colours are linear vertex colours (alpha is opacity).
//   uv0 = (u, v, kind, 0)  kind 0: wall, u = fraction around the circle, v = 0 floor to 1 crest
//                          kind 1: dot, (u, v) = corner of a camera-facing quad
//                          kind 2: floor glow, (u, v) = corner of a quad lying on the floor
//                          kind 3: mist, u = fraction around the circle, v = 0 at its lower edge to 1 at its upper edge
//   uv1.x = dot size, or for the floor glow the radius of the wall's foot on the scale of the quad (0 middle, 1 edge)
//   _Spin = how far the stripes have crawled round the wall, in stripes
Shader "XrMusicViz/StemBandLayers"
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

            float _Spin;

            struct appdata
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float4 a : TEXCOORD0;
                float2 size : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 tint : COLOR;
                float4 look : TEXCOORD0; // u, v, kind, size
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                if (v.a.z > 0.5 && v.a.z < 1.5)
                {
                    float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                    viewPos.xy += v.a.xy * (v.size.x * 0.5 * scale);
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                }
                else
                {
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                }

                o.tint = v.color;
                o.look = float4(v.a.xyz, v.size.x);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half3 tint = i.tint.rgb;
                half a = i.tint.a;
                if (i.look.z < 0.5)
                {
                    // Bars of light rising from the floor, burning brightest at the cap. Stripes that get thinner
                    // than a pixel or two (the sides of the wall) fade to an even glow instead of shimmering.
                    float scaled = i.look.x * 48.0 + _Spin;
                    float x = abs(frac(scaled) - 0.5) * 2.0;
                    float thin = saturate(fwidth(scaled) * 1.6 - 0.25);
                    float bar = lerp(1.0 - smoothstep(0.3, 0.96, x), 0.55, thin);
                    float v = saturate(i.look.y);
                    float rise = v * sqrt(v);
                    float cap = smoothstep(0.82, 1.0, v);
                    float taper = saturate((1.0 - v) * 24.0 + 0.55);
                    a *= (0.1 + 0.9 * rise) * (0.3 + 0.7 * bar) * taper;
                    half peak = max(tint.r, max(tint.g, tint.b));
                    tint = lerp(tint * (1.0 + 0.8 * cap), half3(peak, peak, peak) * 1.3, cap * 0.4);
                }
                else if (i.look.z < 1.5)
                {
                    float r2 = dot(i.look.xy, i.look.xy);
                    a *= (exp(-r2 * 4.5) * 0.6 + exp(-r2 * 20.0) * 0.65) * saturate((1.0 - r2) * 3.0);
                    float core = exp(-r2 * 28.0);
                    half peak = max(tint.r, max(tint.g, tint.b));
                    tint = lerp(tint * (1.0 + core * 0.5), half3(peak, peak, peak), core * 0.45);
                }
                else if (i.look.z < 2.5)
                {
                    // The light the wall throws on the floor: a bright band hugging its foot and a dim pool inside.
                    float d = length(i.look.xy);
                    float off = (d - i.look.w) / 0.14;
                    float ring = exp(-off * off);
                    float pool = 1.0 - smoothstep(0.0, i.look.w, d);
                    a *= (ring * 0.9 + pool * 0.22) * saturate((1.0 - d) * 4.0);
                }
                else
                {
                    // The mist round the braid: brightest on the braid's own height, gone at its upper and lower edge.
                    float band = sin(3.14159265 * saturate(i.look.y));
                    a *= band * band;
                }

                return half4(XrToneMap(tint), saturate(a));
            }
            ENDCG
        }
    }
}
