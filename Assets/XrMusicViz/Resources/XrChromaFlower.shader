// Chroma Flower: a glass dahlia in one mesh and one draw call, drawn back to front. The viewer is at -z.
// Every vertex carries a kind in uv1.w and the shader shapes it on the GPU:
//   0 petal     vertex = (across -1..1, along 0..1, 0), uv0 = (petal, whorl, 0, 0)
//   1 floret    vertex = place on the dome, uv0 = (index, distance out, size, 0), uv1 = (corner, 0, 1)
//   2 filament  vertex = (across, along, 0), uv0 = (turn, length, base radius, depth), uv2 = (lean, curl, phase, width)
//   3 ring      vertex = (cos, sin, 0), uv0 = (ripple, edge -1..1, 0, 0)
//   4 sprite    uv1 = (corner, kind of sprite, 4); sprites are camera-facing quads of additive light:
//               0 aura, 1 glint on a petal, 2 bead on a filament, 3 drifting dust, 4 puff of pollen, 5 flash at the heart
// Whorl 0 is a halo of long rays behind the flower; whorls 1 to 3 are the petals, outer to inner.
// Premultiplied: each petal adds its own light and veils a little of what is behind it; sprites only add.
Shader "XrMusicViz/ChromaFlower"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            #define CHROMA_PETALS 52
            #define CHROMA_WHORLS 4
            #define CHROMA_RIPPLES 3
            #define CHROMA_PUFFS 6
            #define CHROMA_RAMP 8
            #define CHROMA_TAU 6.2831853

            float4 _Petal[CHROMA_PETALS];     // turn, lean toward the viewer at the base, curl, length scale
            float4 _PetalTint[CHROMA_PETALS]; // x: place on the palette, y: brightness
            float4 _WhorlA[CHROMA_WHORLS];    // length, width, base radius, depth
            float4 _WhorlB[CHROMA_WHORLS];    // cup, pointed, ray (1) or petal (0), hue change along the petal
            float4 _Ramp[CHROMA_RAMP];        // the palette, linear
            float4 _Ripple[CHROMA_RIPPLES];   // radius of the kick's ring, its strength, its half width
            float4 _Puff[CHROMA_PUFFS];       // seconds since the puff of pollen, its strength
            float4 _Disc;                     // x: turn of the disc, y: wave phase, z: treble, w: flash
            float4 _Beat;                     // x: time, y: bass, z: treble hit, w: bass hit

            struct appdata
            {
                float4 vertex : POSITION;
                float4 a : TEXCOORD0;
                float4 b : TEXCOORD1;
                float4 c : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;    // across, along (or the corner), ray or kind of sprite, kind
                float4 tint : TEXCOORD1;  // rgb, brightness
                float4 shade : TEXCOORD2; // grazing sheen, ring, spare, light from the heart
                float3 rim : TEXCOORD3;   // colour of the rim
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 RampAt (float t)
            {
                float x = saturate(t) * (CHROMA_RAMP - 1);
                int i = (int)min(floor(x), (float)(CHROMA_RAMP - 2));
                return lerp(_Ramp[i].rgb, _Ramp[i + 1].rgb, x - (float)i);
            }

            float RingAt (float r, float widen)
            {
                float sum = 0;
                for (int i = 0; i < CHROMA_RIPPLES; i++)
                {
                    float d = (r - _Ripple[i].x) / max(_Ripple[i].z * widen, 0.001);
                    sum += _Ripple[i].y * exp(-d * d);
                }
                return sum;
            }

            // A narrow claw opening into a rounded spoon, or (pointed = 1) a lance that tapers to a tip.
            float PetalShape (float along, float pointed)
            {
                float tail = saturate((along - 0.64) / 0.36);
                float spoon = along < 0.64
                    ? 0.12 + 0.88 * pow(max(sin(along / 0.64 * 1.5708), 0.0), 1.3)
                    : pow(saturate(1.0 - pow(tail, 2.1)), 0.62);
                float lance = pow(max(sin(pow(along, 0.62) * 3.14159), 0.0), 0.85);
                lance = max(lance, 0.1 * (1.0 - along));
                return lerp(spoon, lance, pointed);
            }

            // The spine of a petal or a filament: an arc that starts `lean` above the flower's plane (toward the
            // viewer) and turns a further `curl` over its length.
            float3 ArcPoint (float turn, float lean, float curl, float len, float baseRadius, float depth, float s,
                             out float3 outward, out float3 inner, out float3 tangent)
            {
                curl = max(curl, 0.02);
                float sin0, cos0, sin1, cos1;
                sincos(lean, sin0, cos0);
                sincos(lean + curl * s, sin1, cos1);
                float reach = len / curl * (sin1 - sin0);
                float rise = len / curl * (cos0 - cos1);
                float aroundSin, aroundCos;
                sincos(turn, aroundSin, aroundCos);
                outward = float3(aroundSin, aroundCos, 0);
                inner = -sin1 * outward + cos1 * float3(0, 0, -1);
                tangent = cos1 * outward + sin1 * float3(0, 0, -1);
                return outward * (baseRadius + reach) + float3(0, 0, depth - rise);
            }

            void PetalPoint (int which, int whorl, float across, float along, out float3 p, out float3 n)
            {
                float4 pose = _Petal[which];
                float4 wa = _WhorlA[whorl];
                float4 wb = _WhorlB[whorl];
                float halfWidth = 0.5 * wa.y * PetalShape(along, wb.y);
                float3 outward, inner, tangent;
                float3 mid = ArcPoint(pose.x, pose.y, pose.z, wa.x * pose.w, wa.z, wa.w, along, outward, inner, tangent);
                float3 sideways = float3(outward.y, -outward.x, 0);
                p = mid + sideways * (across * halfWidth) + inner * (wb.x * across * across * halfWidth);
                n = normalize(inner - sideways * (2.0 * wb.x * across));
            }

            float3 StamenPoint (float4 a, float4 c, float s, out float3 tangent)
            {
                float wob = sin(_Beat.x * 7.0 + c.z * CHROMA_TAU);
                float len = a.y * (0.88 + 0.35 * _Disc.z + 0.3 * _Beat.z * (0.6 + 0.4 * wob));
                float lean = c.x + 0.14 * sin(_Beat.x * 1.3 + c.z * CHROMA_TAU) + 0.12 * _Beat.z * wob;
                float3 outward, inner;
                return ArcPoint(a.x + _Disc.x, lean, c.y, len, a.z, a.w, s, outward, inner, tangent);
            }

            float ObjectScale ()
            {
                return length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
            }

            // A camera-facing quad of light centred on an object-space point. A size of zero hides it.
            void PlaceSprite (inout v2f o, float3 centre, float2 corner, float size, float sub, float3 colour, float bright)
            {
                if (size <= 0.0001 || bright <= 0.0005) return;
                float3 viewPos = UnityObjectToViewPos(centre);
                viewPos.xy += corner * size * ObjectScale();
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                o.uv = float4(corner, sub, 4);
                o.tint = float4(colour, bright);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Anything that is not drawn collapses to one point, which has no area.
                o.pos = float4(0, 0, 0.5, 1);

                float kind = v.b.w;

                if (kind < 0.5)
                {
                    float across = v.vertex.x;
                    float along = v.vertex.y;
                    int which = (int)(v.a.x + 0.5);
                    int whorl = (int)(v.a.y + 0.5);
                    float4 wb = _WhorlB[whorl];
                    float3 p, n;
                    PetalPoint(which, whorl, across, along, p, n);

                    float3 toEye = ObjSpaceViewDir(float4(p, 1));
                    float grazing = 1.0 - saturate(abs(dot(n, toEye)) / max(length(toEye), 0.0001));

                    // Each petal carries a stretch of the palette, warmer toward its tip, and a rim from further along.
                    float hue = _PetalTint[which].x + wb.w * (along - 0.35);
                    float rimHue = hue + 0.22 - 0.44 * step(0.62, hue);
                    float heartMask = whorl == 3 ? 1.0 : (whorl == 2 ? 0.55 : (whorl == 1 ? 0.25 : 0.0));
                    float heart = (1.0 - along);
                    heart = heart * heart * heart * heartMask * (0.3 + 0.9 * _Disc.w);

                    o.pos = UnityObjectToClipPos(float4(p, 1));
                    o.uv = float4(across, along, wb.z, 0);
                    o.tint = float4(RampAt(hue), _PetalTint[which].y);
                    o.rim = RampAt(rimHue);
                    o.shade = float4(grazing * grazing, RingAt(length(p.xy), 1.7), 0, heart);
                    return o;
                }

                if (kind < 1.5)
                {
                    float turnSin, turnCos;
                    sincos(_Disc.x, turnSin, turnCos);
                    float3 rest = v.vertex.xyz;
                    float3 centre = float3(rest.x * turnCos + rest.y * turnSin, rest.y * turnCos - rest.x * turnSin, rest.z);
                    float3 viewPos = UnityObjectToViewPos(centre);
                    viewPos.xy += v.b.xy * v.a.z * ObjectScale();
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                    // Rings of light that run out across the disc.
                    float wave = saturate(sin(v.a.y * 13.0 + v.a.x * 25.0 - _Disc.y * 2.0));
                    float glow = 0.45 + wave * wave * wave * (0.35 + 0.9 * _Disc.z) + _Disc.w;
                    float3 pale = lerp(RampAt(0.95), float3(1, 1, 1), 0.2);
                    o.uv = float4(v.b.xy, 0, 1);
                    o.tint = float4(lerp(pale, RampAt(0.1), v.a.y * v.a.y), glow);
                    o.shade = float4(0, RingAt(v.a.y * 0.16, 1.7), 0, 0);
                    return o;
                }

                if (kind < 2.5)
                {
                    float s = v.vertex.y;
                    float3 tangent;
                    float3 p = StamenPoint(v.a, v.c, s, tangent);
                    float3 viewPos = UnityObjectToViewPos(p);
                    float3 tv = mul((float3x3)UNITY_MATRIX_MV, tangent);
                    float2 side = float2(-tv.y, tv.x);
                    side = side / max(length(side), 0.0001);
                    viewPos.xy += side * (v.vertex.x * v.c.w * (1.0 - 0.45 * s) * ObjectScale());
                    o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                    o.uv = float4(v.vertex.x, s, 0, 2);
                    o.tint = float4(lerp(RampAt(0.82), float3(1, 1, 1), 0.3 + 0.4 * s), 0.75 + 0.8 * _Disc.z);
                    return o;
                }

                if (kind < 3.5)
                {
                    int ripple = (int)(v.a.x + 0.5);
                    float4 ring = _Ripple[ripple];
                    if (ring.y < 0.004) return o;
                    float r = ring.x + v.a.y * ring.z * 2.4;
                    o.pos = UnityObjectToClipPos(float4(v.vertex.x * r, v.vertex.y * r, 0.22, 1));
                    o.uv = float4(v.a.y, 0, 0, 3);
                    o.tint = float4(lerp(RampAt(0.42), float3(1, 1, 1), 0.35), ring.y);
                    return o;
                }

                float sub = v.b.z;
                float2 corner = v.b.xy;
                float3 centre = v.vertex.xyz;
                float size = v.a.w;
                float3 colour = float3(1, 1, 1);
                float bright = 0;

                if (sub < 0.5)
                {
                    // The aura: light that has some mass, behind everything.
                    size = v.a.z;
                    colour = lerp(RampAt(0.5), float3(1, 1, 1), 0.12);
                    bright = 0.1 + 0.3 * _Beat.y + 0.35 * _Beat.w;
                }
                else if (sub < 1.5)
                {
                    // A glint that sits on a petal and twinkles with the highs.
                    int which = (int)(v.a.x + 0.5);
                    float3 p, n;
                    PetalPoint(which, (int)(v.c.z + 0.5), v.a.z, v.a.y, p, n);
                    centre = p + n * 0.02;
                    float tw = 0.5 + 0.5 * sin(_Beat.x * v.c.y + v.c.x * CHROMA_TAU);
                    tw = tw * tw;
                    tw = tw * tw;
                    float level = 0.2 + 0.9 * _Disc.z + 1.2 * _Beat.z;
                    bright = tw * level;
                    size = v.a.w * (0.55 + 0.6 * tw * min(level, 1.5));
                    colour = lerp(RampAt(_PetalTint[which].x + 0.18), float3(1, 1, 1), 0.45);
                }
                else if (sub < 2.5)
                {
                    // The bead at the tip of a filament.
                    float3 tangent;
                    centre = StamenPoint(v.a, v.c, 1.0, tangent);
                    size = v.c.w;
                    bright = 0.55 + 0.9 * _Disc.z + 0.9 * _Beat.z;
                    colour = lerp(RampAt(0.7 + 0.3 * v.c.z), float3(1, 1, 1), 0.4);
                }
                else if (sub < 3.5)
                {
                    // Dust that drifts out from the flower, near and far, and sparkles with the highs.
                    float u = frac(_Beat.x / v.c.y + v.c.x);
                    float ang = v.a.x * CHROMA_TAU + 0.15 * sin(_Beat.x * 0.2 + v.a.y * 6.0);
                    float rad = 0.3 + 0.75 * v.a.y + 0.25 * u;
                    centre = float3(sin(ang) * rad, cos(ang) * rad + 0.12 * u, v.c.z + (v.a.z - 0.5) * v.c.w);
                    float env = sin(3.14159 * u);
                    bright = env * env * (0.3 + 0.9 * _Disc.z + 0.5 * _Beat.z);
                    colour = lerp(RampAt(v.a.x), float3(1, 1, 1), 0.4);
                }
                else if (sub < 4.5)
                {
                    // A puff of pollen thrown out of the heart by a high hat.
                    int slot = (int)(v.c.y + 0.5);
                    float age = _Puff[slot].x;
                    float life = 0.8 + 0.8 * v.a.z;
                    float u = age / life;
                    if (_Puff[slot].y < 0.001 || u >= 1.0) return o;
                    float ang = v.a.x * CHROMA_TAU;
                    float speed = 0.45 + 1.15 * v.a.y;
                    float dist = speed * (1.0 - exp(-1.8 * age)) / 1.8;
                    centre = float3(0, 0, -0.42) + float3(sin(ang), cos(ang), -(0.05 + 0.25 * v.c.x)) * dist;
                    bright = _Puff[slot].y * (1.0 - u) * (1.0 - u) * smoothstep(0.0, 0.04, u);
                    size = v.a.w * (1.0 - 0.45 * u);
                    colour = lerp(RampAt(v.a.x), float3(1, 1, 1), 0.5);
                }
                else
                {
                    // The flash at the heart on a kick.
                    size = v.a.z;
                    colour = lerp(RampAt(0.95), float3(1, 1, 1), 0.45);
                    bright = 0.08 + 0.2 * _Beat.y + 0.7 * _Beat.w;
                }

                PlaceSprite(o, centre, corner, size, sub, colour, bright);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float kind = i.uv.w;
                float3 tint = i.tint.rgb;
                float glow = i.tint.a;

                if (kind > 3.5)
                {
                    float2 corner = i.uv.xy;
                    float sub = i.uv.z;
                    float r2 = dot(corner, corner);
                    float2 q = abs(corner);
                    float edge = saturate((1.0 - r2) * 3.0);
                    float3 add;
                    if (sub < 0.5)
                    {
                        add = tint * (exp(-r2 * 3.4) * edge * glow);
                    }
                    else if (sub < 1.5)
                    {
                        float core = exp(-r2 * 16.0);
                        float cross = exp(-q.x * 16.0 - q.y * 2.6) + exp(-q.y * 16.0 - q.x * 2.6);
                        float diag = exp(-abs(q.x - q.y) * 18.0 - (q.x + q.y) * 3.0) * 0.35;
                        add = (tint * 0.35 + 0.65) * ((core * 0.9 + cross * 0.55 + diag) * edge * glow);
                    }
                    else if (sub < 2.5)
                    {
                        float core = exp(-r2 * 9.0);
                        float hot = exp(-r2 * 40.0);
                        add = (tint * core * 1.1 + (tint * 0.3 + 0.7) * hot * 1.4) * (edge * glow);
                    }
                    else if (sub < 3.5)
                    {
                        add = tint * (exp(-r2 * 4.5) * edge * glow);
                    }
                    else if (sub < 4.5)
                    {
                        add = (tint * 0.5 + 0.5) * ((exp(-r2 * 6.0) * 0.7 + exp(-r2 * 30.0) * 0.5) * edge * glow);
                    }
                    else
                    {
                        float cross = exp(-q.x * 9.0 - q.y * 3.5) + exp(-q.y * 9.0 - q.x * 3.5);
                        add = (tint * 0.3 + 0.7) * ((exp(-r2 * 5.0) * 0.5 + cross * 0.3) * edge * glow);
                    }

                    return half4(XrToneMap(add), 0);
                }

                if (kind > 2.5)
                {
                    float x = i.uv.x;
                    float band = exp(-x * x * 4.84);
                    float core = exp(-x * x * 40.0);
                    float3 add = tint * ((band * 0.85 + core * 0.7) * glow);
                    return half4(XrToneMap(add), 0);
                }

                if (kind > 1.5)
                {
                    float x = i.uv.x;
                    float strand = exp(-x * x * 3.0) * (1.0 - 0.3 * i.uv.y);
                    return half4(XrToneMap(tint * (strand * glow)), strand * 0.35);
                }

                if (kind > 0.5)
                {
                    float r2 = dot(i.uv.xy, i.uv.xy);
                    float disc = saturate((1.0 - r2) * 2.5);
                    float core = exp(-r2 * 5.0);
                    float3 floret = tint * glow * (0.35 + 0.75 * core) + core * glow * 0.18 + tint * i.shade.y * 0.8;
                    return half4(XrToneMap(floret) * disc, disc * 0.86);
                }

                float across = i.uv.x;
                float along = i.uv.y;
                float ray = i.uv.z;
                float side = abs(across);
                float soft = 1.0 - smoothstep(lerp(0.84, 0.55, ray), 1.0, side);
                soft *= lerp(1.0, smoothstep(0.0, 0.16, along), ray);
                float rim = max(smoothstep(0.56, 0.84, side), smoothstep(0.86, 0.96, along));
                float midrib = exp(-across * across * 240.0) * (1.0 - 0.75 * along);
                float veinAt = (side - 0.16 - 0.3 * along) * 13.0;
                float vein = exp(-veinAt * veinAt) * (1.0 - along) * smoothstep(0.06, 0.24, along);
                float lit = 0.45 + 0.72 * glow;

                float3 light = tint * ((0.1 + 0.28 * along * along + 0.28 * vein + 0.6 * midrib) * lit);
                light += i.rim * (0.74 * rim * lit);
                light += (i.rim * 0.5 + 0.5) * (rim * rim * glow * 0.2 + midrib * glow * 0.12);
                light += tint * (i.shade.x * 0.22);
                light += (tint * 0.65 + 0.35) * (i.shade.y * (0.25 + 0.8 * rim));
                light += (tint * 0.4 + 0.6) * i.shade.w;
                // A ray is a veil of light with a bright spine and a hot tip.
                float tipAt = (1.0 - along) * 14.0;
                light += (i.rim * 0.4 + 0.6) * (exp(-tipAt * tipAt) * glow * 0.9 * ray);
                light *= lerp(1.0, 0.8, ray);
                float cover = saturate(0.2 + 0.22 * along + 0.42 * rim + 0.3 * midrib);
                cover *= lerp(1.0, 0.3, ray);
                return half4(XrToneMap(light) * soft, cover * soft);
            }
            ENDCG
        }
    }
}
