// Particle Cascade Canopy's drops: ballistic streaks of light, written once at birth and flown on the GPU (the
// vertex positions are launch points, not real positions, so batching must stay off). Four things belong to the
// canopy alone:
//  - A drop fades in over _Rise seconds (the crown is a soft fountain head, not a cup of sticks), and one that
//    carries a hem (extra.w, a height in object space) fades out as it falls through that height, so the pour
//    ends in one soft lower edge whatever the jet's strength. A hem of -100 means no hem.
//  - A drop cools along the app palette as it falls (_Ramp, the eight palette stops in linear light): warm
//    at the nozzle, cool at the hem, and it starts white-hot.
//  - A soft halo of light round every streak. The quad is _Spread times wider than the streak's core and the halo
//    grows in over the first third of a second, so the crown stays crisp while the arcs and the curtain glow.
//    Where streaks overlap, the halos run together into one band of light along the whole arc.
//  - A depth cue: the far side of the bell is dimmer than the near side, so the front arcs lie over the back ones.
// A streak is never thinner than a pixel or so: it widens and dims instead of shimmering on a phone.
Shader "XrMusicViz/CanopyDrops"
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

            float _Clock;
            float _Rise;
            float _HemSoft;
            float _Bloom;       // strength of the halo, relative to the streak itself
            float _Spread;      // reach of the halo, in half widths of the streak
            float _CueFar;      // brightness of the far side of the piece
            float _CueNear;     // brightness of the near side
            float4 _Ramp[8];    // the palette, linear

            struct appdata
            {
                float4 vertex : POSITION;   // launch point
                float3 normal : NORMAL;     // launch velocity
                float4 color : COLOR;       // palette position at launch and at the end, whiteness at launch, opacity
                float4 corner : TEXCOORD0;  // end (0 tail, 1 head), side (-1, 1), birth, life
                float4 flight : TEXCOORD1;  // half width, tail seconds, drag, gravity
                float4 extra : TEXCOORD2;   // weight of the halo, -, -, height of its hem
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 tint : TEXCOORD0;
                float4 seg : TEXCOORD1;     // along, across, length, half width of the core (world metres)
                float2 halo : TEXCOORD2;    // weight of the halo, its reach in core half widths
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Fly(float3 from, float3 speed, float drag, float gravity, float t)
            {
                float3 down = float3(0.0, -gravity, 0.0);
                if (drag < 0.01) return from + speed * t + 0.5 * down * t * t;
                float s = (1.0 - exp(-drag * t)) / drag;
                return from + speed * s + down * (t - s) / drag;
            }

            float3 RampAt(float t)
            {
                float x = saturate(t) * 7.0;
                float whole = min(floor(x), 6.0);
                int k = (int)whole;
                return lerp(_Ramp[k].rgb, _Ramp[k + 1].rgb, x - whole);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float t = _Clock - v.corner.z;
                float life = v.corner.w;
                if (life <= 0.0 || t < 0.0 || t >= life)
                {
                    o.pos = float4(0.0, 0.0, 0.0, 1.0); // dead streak: all corners coincide
                    return o;
                }

                float age = t / life;
                float3 head = Fly(v.vertex.xyz, v.normal, v.flight.z, v.flight.w, t);

                // How visible it is: rising in, falling through its hem, and going out at the end of its life.
                float rise = saturate(t / max(_Rise, 1e-3));
                rise = rise * rise * (3.0 - 2.0 * rise);
                float hasHem = step(-50.0, v.extra.w);
                float hem = saturate((head.y - v.extra.w) / max(_HemSoft, 1e-3));
                float fall = saturate((1.0 - age) * lerp(2.2, 12.0, hasHem));
                float fade = rise * fall * hem;
                if (fade * v.color.w < 0.004)
                {
                    o.pos = float4(0.0, 0.0, 0.0, 1.0); // too faint to see: do not rasterise it
                    return o;
                }

                float3 tail = Fly(v.vertex.xyz, v.normal, v.flight.z, v.flight.w, max(0.0, t - v.flight.y));
                float3 headW = mul(unity_ObjectToWorld, float4(head, 1.0)).xyz;
                float3 tailW = mul(unity_ObjectToWorld, float4(tail, 1.0)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float w = v.flight.x * scale * (1.0 - 0.4 * age);

                // Never thinner than about a pixel: widen the core and dim it by the same amount.
                float3 toEye = _WorldSpaceCameraPos - headW;
                float pixel = 2.0 * length(toEye) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float core = max(w, pixel * 0.6);
                float cover = w / max(core, 1e-6);

                // The halo: a streak that carries one is drawn on a quad this much wider than its core.
                float hasHalo = step(0.001, v.extra.x);
                float reach = lerp(1.0, max(1.0, _Spread * (1.0 - 0.3 * age)), hasHalo);
                float quad = core * reach;
                float halo = v.extra.x * _Bloom * (0.25 + 0.75 * saturate((t - 0.04) / 0.3));

                float3 axis = headW - tailW;
                float len = length(axis);
                float3 dir = len > 1e-5 ? axis / len : UNITY_MATRIX_V[0].xyz;
                // A drop falling fast would draw a long dim scratch: cap the streak, the drops overlap anyway.
                len = min(len, 0.36 * scale);
                tailW = headW - dir * len;
                float3 side = cross(dir, toEye);
                float sideLength = length(side);
                side = sideLength > 1e-5 ? side / sideLength : UNITY_MATRIX_V[1].xyz;
                float3 world = lerp(tailW - dir * quad, headW + dir * quad, v.corner.x) + side * (v.corner.y * quad);
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.seg = float4(lerp(-quad, len + quad, v.corner.x), v.corner.y * quad, len, core);

                // Colour: along the palette as it falls, white hot at the nozzle.
                float cooling = pow(saturate(age * 1.2), 0.85);
                float3 colour = RampAt(lerp(v.color.x, v.color.y, cooling));
                colour = lerp(colour, float3(1.0, 1.0, 1.0), v.color.z * saturate(1.0 - age * 3.0));

                // Depth cue: the far side of the piece is dimmer than the near side.
                float3 pivot = mul(unity_ObjectToWorld, float4(0.0, 0.0, 0.0, 1.0)).xyz;
                float nearness = saturate(0.5 + 0.5 * (length(_WorldSpaceCameraPos - pivot) - length(toEye)) / max(scale, 1e-4));
                float cue = lerp(_CueFar, _CueNear, nearness);

                o.tint = half4(colour, v.color.w * fade * cover * cue);
                o.halo = float2(halo, reach);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                // A soft capsule from tail to head, brightest at the head, with a halo round it.
                float w = max(i.seg.w, 1e-6);
                float beyond = max(max(-i.seg.x, i.seg.x - i.seg.z), 0.0);
                float d2 = (beyond * beyond + i.seg.y * i.seg.y) / (w * w);
                float along = i.seg.z > 1e-5 ? saturate(i.seg.x / i.seg.z) : 1.0;
                half body = exp(-d2 * 3.0) * saturate((1.0 - d2) * 2.5);
                half core = exp(-d2 * 16.0) * along;
                float kk = max(i.halo.y * i.halo.y, 1.0);
                float glow = exp(-d2 * 0.3) * saturate((kk - d2) / (kk * 0.6));
                half a = saturate(i.tint.a * (body * lerp(0.14, 1.0, along * along) + glow * i.halo.x * lerp(0.3, 1.0, along)));
                return half4(XrToneMap(i.tint.rgb * (1.0 + core * 0.7)), a);
            }
            ENDCG
        }
    }
}
