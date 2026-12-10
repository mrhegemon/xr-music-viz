// Crystal Drops' light: the cords the drops hang from, the rings and arms they hang under, the garlands slung
// between them, the candle flames and the soft halos round the drops, all from one static mesh. Cords and halos
// follow the same uniforms as the glass (where each strand hangs from, which way and how far it hangs); the
// rings, arms and garlands are fixed in the mesh and only lit here. Nothing is rewritten by the CPU.
//
// Vertex layout (CrystalDropChandelierVisual builds it once):
//   vertex = rest position of a frame point or of a halo, normal = direction of a frame strand,
//   uv0 = (corner x, corner y, primitive 0 strand / 1 halo, role), uv1 = parameters (below).
// role 0 cord:       uv1 = (hanger, position down it 0..1, half width)
// role 1 frame:      uv1 = (type, position along it 0..1, turn round the chandelier 0..1, half width)
//                    types: 0 to 2 the rings, 3 an arm, 4 the chain, 5 a candle, 6 and 7 the garlands of the middle and outer ring
// role 2 drop halo:  uv1 = (hanger, height of its drop)
// role 3 flame:      uv1 = (arm, 1 for its broad soft glow or 0 for its core)
// role 4 hub core
// Strands are premultiplied; halos are added (alpha 0), so one blend does both.
Shader "XrMusicViz/CrystalLight"
{
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend One OneMinusSrcAlpha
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

            #define CRYSTAL_SLOTS 40

            float4 _Hang[CRYSTAL_SLOTS];    // xyz: where the strand hangs from, w: its length now
            float4 _Down[CRYSTAL_SLOTS];    // xyz: the way it hangs now, w: brightness
            float4 _Tint[CRYSTAL_SLOTS];    // rgb: linear colour, a: flash of a pluck
            float4 _Pluck[CRYSTAL_SLOTS];   // x: where the light of a pluck is down the cord (in cord lengths), y: its strength, z: brightness of the cord, w: how loud the drop is
            float4 _Spin;                   // y: time, z: sin and w: cos of the turn of the chandelier
            float4 _Run;                    // x: head of the light running round the garlands, y: its strength, z: shine of the frame, w: kick of the bass
            float4 _Beat;                   // x: treble, y: the bass hit
            float4 _Space;                  // x: power that takes linear light to the space colours are mixed in, y: the way back (both 1 in a gamma project)
            float4 _Frame[10];              // 0 to 6 colours to mix (rings, arm hub and rim, chain, candle), 7 and 8 linear light (flame, hub core)

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0;
                float3 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Yawed(float3 p)
            {
                return float3(p.x * _Spin.w + p.z * _Spin.z, p.y, p.z * _Spin.w - p.x * _Spin.z);
            }

            // The strand colours are mixed the way an artist would (in the space the palette is written in) and then
            // turned into light, as the CPU did before this moved to the GPU.
            float3 Authored(float3 light)
            {
                return pow(max(light, 1e-5), _Space.x);
            }

            float3 Light(float3 mixed)
            {
                return pow(max(mixed, 0.0), _Space.y);
            }

            // The halos are drawn hushed, a little paler than the glass, as CreatureDraw.Hush does.
            float3 Hushed(float3 c)
            {
                float lum = 0.3 * c.r + 0.55 * c.g + 0.15 * c.b;
                float3 pale = float3(lum * 0.82, lum, lum * 0.98);
                return lerp(pale, c, saturate(0.74 + 0.2 * (lum - 1.0)));
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float primitive = v.uv0.z;
                float role = v.uv0.w;
                float3 centre = v.vertex.xyz;
                float3 tangent = v.normal;
                float3 rgb = float3(1, 1, 1);
                float strength = 0.9;
                float width = 0.0;
                float radius = 0.0;

                if (role < 0.5)
                {
                    // A cord hangs from its anchor the way its drop hangs, and a pluck sends a light down it.
                    int k = (int)(v.uv1.x + 0.5);
                    float4 hang = _Hang[k];
                    float4 dir = _Down[k];
                    float3 tint = Authored(_Tint[k].rgb);
                    float4 pluck = _Pluck[k];
                    centre = hang.xyz + dir.xyz * (hang.w * v.uv1.y);
                    tangent = dir.xyz;
                    float away = (v.uv1.y - pluck.x) / 0.18;
                    float pulse = pluck.y * exp(-away * away);
                    rgb = Light(tint * pluck.z + lerp(tint, float3(1, 1, 1), 0.3) * (pulse * 1.1));
                    strength = 0.9;
                    width = v.uv1.z;
                }
                else if (role < 1.5)
                {
                    float type = v.uv1.x;
                    float t = v.uv1.y;
                    float shine = _Run.z;
                    float away = (frac(v.uv1.z - _Run.x + 0.5) - 0.5) / 0.07;
                    float boost = _Run.y * exp(-away * away);
                    width = v.uv1.w;
                    if (type < 2.5)
                    {
                        // A ring: lit by the mids, with a light running round it, and thickened by the kick.
                        float3 colour = _Frame[(int)(type + 0.5)].rgb;
                        rgb = Light(colour * shine + lerp(colour, float3(1, 1, 1), 0.45) * boost);
                        strength = 0.92;
                        width *= 1.0 + 0.5 * _Run.w;
                    }
                    else if (type < 3.5)
                    {
                        rgb = Light(lerp(_Frame[3].rgb, _Frame[4].rgb, t) * (shine * 0.85));
                        strength = 0.9;
                        width *= 1.0 + 0.3 * _Run.w;
                    }
                    else if (type < 5.5)
                    {
                        // The chain, and the candles: fainter at the root.
                        rgb = Light(type < 4.5 ? _Frame[5].rgb : _Frame[6].rgb);
                        strength = 0.45 + 0.55 * t;
                    }
                    else
                    {
                        // A garland strung between two drops of a ring, with the same light running round it.
                        float3 colour = _Frame[type < 6.5 ? 1 : 2].rgb;
                        rgb = Light(colour * (shine * 0.6) + lerp(colour, float3(1, 1, 1), 0.45) * (boost * 0.8));
                        strength = 0.8;
                    }
                }
                else if (role < 2.5)
                {
                    // The soft glow round a drop.
                    int k = (int)(v.uv1.x + 0.5);
                    float4 hang = _Hang[k];
                    float4 dir = _Down[k];
                    float4 paint = _Tint[k];
                    centre = hang.xyz + dir.xyz * (hang.w + v.uv1.y * 0.5);
                    radius = v.uv1.y * (1.5 + 0.6 * paint.a) * 0.5;
                    rgb = Light(Hushed(Authored(paint.rgb)));
                    strength = saturate(0.07 + 0.17 * _Pluck[k].w + 0.4 * paint.a);
                }
                else if (role < 3.5)
                {
                    // A candle flame, flickering.
                    float arm = v.uv1.x;
                    float flicker = 0.9 + 0.1 * sin(_Spin.y * 11.0 + arm * 2.1) * sin(_Spin.y * 6.3 + arm) + 0.18 * _Beat.x;
                    rgb = _Frame[7].rgb;
                    radius = (v.uv1.y > 0.5 ? 0.06 : 0.021) * flicker;
                    strength = v.uv1.y > 0.5 ? 0.5 : 1.0;
                }
                else
                {
                    rgb = _Frame[8].rgb;
                    radius = 0.15;
                    strength = 0.3 + 0.3 * _Beat.y;
                }

                centre = Yawed(centre);
                tangent = Yawed(tangent);

                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float3 world = mul(unity_ObjectToWorld, float4(centre, 1)).xyz;
                float3 toEye = _WorldSpaceCameraPos - world;
                o.color = float4(rgb, strength);

                if (primitive < 0.5)
                {
                    // Nothing is drawn thinner than about a pixel: widen it and dim it instead, so it never sparkles.
                    float size = width * scale;
                    float least = length(toEye) * 1.4 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float wide = size > 0.0 ? max(size, least) : 0.0;
                    float3 tangentWorld = mul((float3x3)unity_ObjectToWorld, tangent);
                    float3 across = cross(tangentWorld, toEye);
                    across *= rsqrt(max(dot(across, across), 1e-16));
                    world += across * (v.uv0.x * wide);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                    o.color.a *= size > 0.0 ? size / wide : 0.0;
                    o.uv = float3(v.uv0.x * 0.5 + 0.5, 0, 0);
                    return o;
                }

                float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                viewPos.xy += v.uv0.xy * (radius * scale);
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                o.uv = float3(v.uv0.xy, 1);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                if (i.uv.z > 0.5)
                {
                    // A soft halo: nothing but light added.
                    float r2 = dot(i.uv.xy, i.uv.xy);
                    float a = exp(-r2 * 5.0) * 0.75 + exp(-r2 * 40.0) * 0.25;
                    a *= saturate((1.0 - r2) * 4.0);
                    return half4(i.color.rgb * (saturate(i.color.a) * a), 0);
                }

                return XrStrand(i.color, i.uv.x, 0.45);
            }
            ENDCG
        }
    }
}
