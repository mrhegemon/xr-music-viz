Shader "XrMusicViz/CrimsonBranch"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "XrTonandi.cginc"

            // How many wood half-widths the quad of a strand reaches. Past the wood the quad carries only light
            // (alpha 0), so each limb glows onto the twigs beside it.
            #define HALO 4.5

            // Parts (uv0.w): 0 wood, 1 polyp, 2 floor glow, 3 spore, 4 plankton, 5 canopy glow.
            // Wood: vertex/normal = rest curve and tangent, uv0.z = radius, uv1 = (limb, path, level, seed).
            // Polyp: vertex = rest tip, uv0.z = radius, uv1 as for wood. Spore: uv0.z = index.
            float4 _Clock;    // time, sway phase, flicker counter, bass hit
            float4 _Audio;    // bass, mid, treble, treble hit
            float4 _Shape;    // floor, trunk top, ring radius, energy
            float4 _Limb[5];  // scale, cos and sin of its opening, level
            float4 _Pulse[4]; // age, strength of the last kicks
            float4 _Hand[2];  // position, weight
            float4 _Seed[4];  // spore positions
            float4 _Coral[4]; // crimson to warm tip

            struct CbVaryings
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0; // wood: rgb of its edge, a opacity. dots: rgb light, a hiding
                float4 shape : TEXCOORD1; // wood: x across (HALO units), y rim glow, z 2, w glow of a light packet
                                          // dots: xy corner, z 1, w core boost
                float4 core : TEXCOORD2;  // wood: rgb of the hot middle, a the trunk's path (1 on a limb)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Coral(float t)
            {
                float x = saturate(t) * 3.0;
                float low = min(floor(x), 2.0);
                int i = (int)low;
                return lerp(_Coral[i].rgb, _Coral[i + 1].rgb, x - low);
            }

            // Must match CrimsonBranchSim.Animate.
            float3 Animate(float3 p, float limb, float path)
            {
                if (limb > -0.5)
                {
                    float4 m = _Limb[(int)(limb + 0.5)];
                    float dx = p.x;
                    float dy = p.y - _Shape.y;
                    p.x = (dx * m.y - dy * m.z) * m.x;
                    p.y = _Shape.y + (dx * m.z + dy * m.y) * m.x;
                    p.z *= m.x;
                }
                float h = saturate((p.y - _Shape.x) / 1.4);
                float bend = h * sqrt(h);
                p.x += bend * (0.014 + 0.03 * _Audio.x) * sin(_Clock.y + p.y * 2.4 + limb * 1.3);
                p.z += bend * (0.012 + 0.025 * _Audio.y) * sin(_Clock.y * 0.8 + p.x * 3.0 + limb * 2.1);
                float flex = saturate(path / 0.9);
                for (int i = 0; i < 2; i++)
                {
                    if (_Hand[i].w <= 0.0) continue;
                    float3 toHand = _Hand[i].xyz - p;
                    float d = length(toHand);
                    if (d >= 0.9) continue;
                    float fall = 1.0 - d / 0.9;
                    p += toHand * (fall * fall * _Hand[i].w * flex * 0.45);
                }
                return p;
            }

            // Light running up the wood from the root after a kick. Must match CrimsonBranchSim.PulseSpeed.
            float Pulse(float path)
            {
                float glow = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float front = _Pulse[k].x * 3.2;
                    float q = (path - front) / 0.11;
                    float tail = path < front ? exp((path - front) / 0.2) * 0.3 : 0.0;
                    glow = max(glow, (exp(-q * q) + tail) * _Pulse[k].y);
                }
                return glow;
            }

            // How much of the last kick is left, as a slow swell for what the whole fan lights: a quarter second.
            float Kick()
            {
                float k = 0.0;
                for (int n = 0; n < 4; n++) k = max(k, _Pulse[n].y * exp(-_Pulse[n].x * 4.5));
                return k;
            }

            // Light that adds up to white in a colourless palette adds up to a burst there: it is eased back.
            float Calm()
            {
                float3 warm = Coral(1.0);
                float high = max(warm.r, max(warm.g, warm.b));
                float chroma = (high - min(warm.r, min(warm.g, warm.b))) / max(high, 1e-4);
                return 0.5 + 0.5 * saturate(chroma * 1.25);
            }

            CbVaryings vert(TnAttributes v)
            {
                CbVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(CbVaryings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int part = (int)(v.uv0.w + 0.5);
                float cover = 0.0;
                float3 hot = lerp(Coral(1.0), TnRamp(0.18), 0.35);
                float calm = Calm();

                if (part == 0)
                {
                    float limb = v.uv1.x;
                    float path = v.uv1.y;
                    bool trunk = limb < -0.5;
                    float3 p = Animate(v.vertex.xyz, limb, path);
                    float3 q = Animate(v.vertex.xyz + normalize(v.normal) * 0.02, limb, path);
                    float level = trunk ? _Audio.x : _Limb[(int)(limb + 0.5)].w;
                    float pulse = Pulse(path);

                    // Deep crimson at the rim of the wood, coral in the middle of it, both warming toward the tips.
                    float t = saturate(path / 1.45 + (v.uv1.w - 0.5) * 0.12);
                    float gain = 0.8 + 0.2 * level + 0.15 * _Shape.w + 0.12 * _Clock.w;
                    float3 rim = Coral(0.25 + 0.5 * t) * (0.85 * gain);
                    float3 mid = Coral(0.74 + 0.26 * t) * gain;
                    rim += hot * (pulse * 0.95 * calm);
                    mid += hot * (pulse * 0.95 * calm);
                    // Far limbs sit back a little in the light. Draw order is baked for a viewer on the near side.
                    float3 camera = _WorldSpaceCameraPos;
                    float away = (distance(camera, TnToWorld(p)) - distance(camera, TnToWorld(float3(0.0, _Shape.x + 0.6, 0.0))))
                        / (0.9 * max(TnScale(), 1e-4));
                    float dim = 1.0 - 0.3 * saturate(0.5 + away);
                    rim *= dim;
                    mid *= dim;

                    float radius = v.uv0.z * (1.0 + 0.22 * _Audio.x + 0.18 * pulse);
                    // The trunk's quads stay level however it sways, so they stay rectangles: the shading across a
                    // slanted trapezoid breaks into bands along the diagonal of its two triangles.
                    o.pos = TnStrand(p, trunk ? float3(0.0, 1.0, 0.0) : q - p, v.uv0.y * HALO, radius, cover);
                    if (trunk) cover *= smoothstep(0.0, 0.05, path);
                    float climb = 0.4 + 0.6 * smoothstep(0.2, 0.8, path);
                    float edgeGlow = 0.2 + 0.05 * _Shape.w + 0.05 * _Audio.x;
                    o.color = float4(rim, 0.95 * cover);
                    o.shape = float4(v.uv0.y * HALO, edgeGlow * cover, 2.0, 0.45 * pulse * climb * cover * calm);
                    // The trunk hands its path on, for the flared foot the fragment draws. A limb has none.
                    o.core = float4(mid, trunk ? path : 1.0);
                }
                else if (part == 1)
                {
                    float limb = v.uv1.x;
                    float path = v.uv1.y;
                    int arm = (int)(limb + 0.5);
                    float3 p = Animate(v.vertex.xyz, limb, path);
                    float pulse = Pulse(path);
                    float level = _Limb[arm].w;
                    float flicker = TnHash(v.uv1.w * 91.7 + _Clock.z * 17.31) > 0.78 ? _Audio.w : 0.0;
                    float breathe = 0.85 + 0.15 * sin(_Clock.x * 1.3 + v.uv1.w * 20.0);
                    float radius = v.uv0.z * (0.85 + 0.45 * level + 0.8 * pulse + 0.7 * flicker + 0.2 * _Clock.w) * breathe;
                    float3 colour = lerp(TnRamp(0.08 + 0.21 * arm), Coral(1.0), 0.4);
                    colour = lerp(colour, float3(1.0, 0.9, 0.8), saturate(0.5 * flicker + 0.18 * pulse));
                    float light = 0.5 + 0.45 * level + 0.9 * pulse + 0.9 * flicker + 0.25 * _Clock.w;
                    o.pos = TnDot(p, v.uv0.xy, radius * 1.9, cover);
                    o.color = float4(colour * (light * 0.75 * cover), saturate(light) * 0.4 * cover);
                    // Only a lit bud has a hot core; a resting one stays a soft pastel.
                    o.shape = float4(v.uv0.xy, 1.0, 1.1 + 1.5 * saturate(pulse + flicker));
                }
                else if (part == 2)
                {
                    // A soft pool of light on the floor, lying flat. It swells for a quarter second on a kick.
                    float kick = Kick();
                    float radius = v.uv0.z * (1.0 + 0.1 * kick);
                    float3 p = v.vertex.xyz + float3(v.uv0.x * radius, 0.0, v.uv0.y * radius);
                    o.pos = mul(UNITY_MATRIX_VP, float4(TnToWorld(p), 1.0));
                    o.color = float4(Coral(0.55) * (0.24 + 0.1 * _Shape.w + 0.25 * kick * calm), 0.06);
                    o.shape = float4(v.uv0.xy, 1.0, 0.0);
                }
                else if (part == 3)
                {
                    int i = (int)(v.uv0.z + 0.5);
                    float light = 0.8 + 0.8 * _Audio.z;
                    float3 colour = lerp(TnRamp(0.1 + 0.14 * i), Coral(1.0), 0.35);
                    o.pos = TnDot(_Seed[i].xyz, v.uv0.xy, 0.045 + 0.03 * _Audio.z, cover);
                    o.color = float4(colour * (light * cover), 0.35 * cover);
                    o.shape = float4(v.uv0.xy, 1.0, 1.2);
                }
                else if (part == 4)
                {
                    float seed = v.uv0.z;
                    float rate = 0.0238732 * (1.0 + floor(seed * 3.0));
                    float3 p = float3(
                        v.vertex.x + 0.04 * sin(_Clock.x * 0.5 + seed * 6.28),
                        _Shape.x + fmod(v.vertex.y + _Clock.x * rate, 1.5),
                        v.vertex.z + 0.04 * cos(_Clock.x * 0.4 + seed * 12.0));
                    float pulse = Pulse(length(p - float3(0.0, _Shape.x, 0.0)) * 1.05);
                    float light = 0.18 + 0.6 * _Audio.z * step(0.5, seed) + 0.9 * pulse;
                    o.pos = TnDot(p, v.uv0.xy, 0.009 + 0.004 * pulse, cover);
                    o.color = float4(lerp(TnRamp(seed), float3(1.0, 0.8, 0.75), 0.5) * (light * cover), 0.12 * cover);
                    o.shape = float4(v.uv0.xy, 1.0, 0.8);
                }
                else
                {
                    // The fan lights the air around it: a faint warm glow behind the canopy, no more than a tint.
                    float3 heart = float3(0.0, _Shape.x + 0.62, 0.0);
                    float3 colour = Coral(0.78) * (0.07 * (0.6 + 0.4 * _Shape.w + 0.5 * Kick() * calm));
                    o.pos = TnDot(heart, v.uv0.xy, v.uv0.z, cover);
                    o.color = float4(colour * cover, 0.0);
                    o.shape = float4(v.uv0.xy, 1.0, 0.0);
                }

                return o;
            }

            // The wood is shaded as a tube lit from inside and hides what is behind it, so it stays crimson where
            // branches cross instead of adding up to white. Beyond the wood only light is added.
            float4 frag(CbVaryings i) : SV_Target
            {
                if (i.shape.z < 1.5)
                {
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float k = saturate(1.0 - r2);
                    float body = k * k;
                    float core = exp(-r2 * 16.0);
                    float3 light = i.color.rgb * (body + core * i.shape.w);
                    return float4(XrToneMap(light), saturate(i.color.a) * body);
                }

                float ax = abs(i.shape.x);
                // The trunk flares into the ground and melts into the pool of light. The flare is drawn here from
                // the interpolated path, so it is smooth however few samples the trunk has.
                float root = 1.0 - smoothstep(0.0, 0.09, i.core.a);
                float x = saturate(ax / (1.0 + 1.3 * root * root));
                float facing = sqrt(saturate(1.0 - x * x));
                float shade = 0.3 + 0.85 * facing * sqrt(facing);
                float3 wood = lerp(i.color.rgb, i.core.rgb, facing * facing * facing) * shade;
                float edge = saturate((1.0 - x) * 3.5);
                float alpha = saturate(i.color.a) * edge;
                float h = saturate(1.0 - (ax - 0.8) / (HALO - 0.8));
                float3 glow = i.color.rgb * ((i.shape.y + i.shape.w) * h * h);
                return float4(XrToneMap(wood) * alpha + glow, alpha);
            }
            ENDCG
        }
    }
}
