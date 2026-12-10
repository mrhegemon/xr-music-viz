// Rain Veil: about a thousand falling drops with their heads, the rings and spray where they land, and the arcs
// along the foot and the top of the rain, all in one static mesh whose vertices only say what each piece is. Where
// a drop is, how long it is, how bright, and which of them glint or fall in a shower is worked out here from the
// few dozen numbers the visual sends each frame (_Sec, _Ev, _Mood, _Look), so the CPU never touches a vertex.
// Light is additive with coverage kept in alpha, so it still reads over passthrough.
//
// Per vertex:
//   vertex  (angle, radius, phase) of a drop; (angle offset, radius, spawn offset) of a shower drop;
//           (angle, radius, share of the spray) of a spray grain; (position along the arc, 0, 0) of an arc
//   normal  (pace, stretch, seed) of a drop; (outward speed, upward speed, life) of a spray grain
//   uv0     (corner x, corner y, part, slot); a ribbon's corner x is its side (-1, 1)
//   uv1     ribbon point: (height factor, width factor, alpha factor, brightness)
// Parts: 0 drop streak, 1 drop head, 2 shower streak, 3 shower head, 4 ring where a drop lands, 5 spray grain, 6 arc.
// Arc slots: 0 the pool the veil stands in, 1-3 the arcs a landing front sends along the foot, 4-6 the line that
// rides down with each front, 7 the top edge of the rain.
Shader "XrMusicViz/RainVeil"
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

            // Must match RainVeilVisual.
            #define HALF_ARC 1.884956
            #define CENTRE_Z -0.35
            #define BOTTOM -1.9
            #define CYCLE 2.6
            #define CEIL_FADE 0.4
            #define GROUND_FADE 0.3
            #define RIPPLE_LIFE 0.45
            #define FOOT_LIFE 0.75

            float4 _Sec[24];  // per sector, middle (bass) to wing (treble): metres fallen, level, rain ceiling, speed
            float4 _Ramp[12]; // the palette as light, centre to wing
            float4 _Ev[12];   // 0-2 fronts (y, power), 3-5 foot (age, power), 6-8 showers (age, angle, spawn y), 9-11 glints (age, seed)
            float4 _Mood;     // fold phase, mid, energy, quiet
            float4 _Look;     // how brightly the last front is still splashing at the foot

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
                float4 color : TEXCOORD0; // rgb: light (linear, may exceed 1), a: strength
                float4 shape : TEXCOORD1; // xy: across a ribbon or corner of a sprite, z: 0 ribbon, 1 dot, 2 ring
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // The sector data at an angle, blended between the two nearest sectors so nothing steps.
            float4 SectorAt(float angle)
            {
                float f = saturate(abs(angle) * (1.0 / HALF_ARC)) * 23.0;
                float lo = min(floor(f), 22.0);
                int i = (int)lo;
                float t = f - lo;
                float4 a = _Sec[i];
                float4 b = _Sec[i + 1];
                float4 r = lerp(a, b, t);
                // The ceiling is a smooth curve through the sectors, not a polyline, and is level at the middle
                // (the sector before the first is the one after it, mirrored).
                float before = _Sec[i == 0 ? 1 : i - 1].z;
                float after = _Sec[min(i + 2, 23)].z;
                float t2 = t * t;
                r.z = 0.5 * (2.0 * a.z + (b.z - before) * t + (2.0 * before - 5.0 * a.z + 4.0 * b.z - after) * t2
                    + (3.0 * a.z - before - 3.0 * b.z + after) * t2 * t);
                return r;
            }

            // How far the folds push the curtain out, about -0.16 to 0.16.
            float Fold(float angle, float y)
            {
                return 0.11 * sin(angle * 5.5 + _Mood.x) + 0.05 * sin(angle * 11.0 - _Mood.x * 0.7 + y * 2.2);
            }

            float3 On(float angle, float radius, float y)
            {
                return float3(sin(angle) * radius, y, CENTRE_Z + cos(angle) * radius);
            }

            float3 Ink(float at)
            {
                float x = saturate(at) * 11.0;
                float lo = min(floor(x), 10.0);
                int i = (int)lo;
                return lerp(_Ramp[i].rgb, _Ramp[i + 1].rgb, x - lo);
            }

            // A bright band that a kick sends down the curtain.
            float Boost(float y)
            {
                float b = 0.0;
                for (int f = 0; f < 3; f++)
                {
                    float d = (y - _Ev[f].x) * (1.0 / 0.16);
                    b += _Ev[f].y * exp(-d * d);
                }
                return b;
            }

            // Up close the drops get bigger than they should: keep their apparent size from running away.
            float SizeComp(float3 objectPos)
            {
                float3 world = mul(unity_ObjectToWorld, float4(objectPos, 1.0)).xyz;
                return sqrt(clamp(length(_WorldSpaceCameraPos - world) * 0.25, 0.45, 1.25));
            }

            struct Fall
            {
                float3 head;
                float3 ink;
                float strength;
                float streakLength;
                float width;
                float boost;
                float glint;
                float edge;
                float comp;
            };

            // One of the ambient drops. False while it is above the rain ceiling or in the pool.
            bool Falling(float3 A, float3 B, out Fall f)
            {
                f = (Fall)0;
                float4 sector = SectorAt(A.x);
                float y = BOTTOM + frac(A.z - B.x * sector.x * (1.0 / CYCLE)) * CYCLE;
                float edge = saturate((sector.z - y) * (1.0 / CEIL_FADE)) * saturate((y - BOTTOM) * (1.0 / GROUND_FADE));
                if (edge <= 0.002) return false;

                float level = sector.y;
                float quiet = _Mood.w;
                float fold = Fold(A.x, y);
                float boost = Boost(y);
                float glint = 0.0;
                for (int g = 0; g < 3; g++)
                {
                    float pick = frac(B.z + _Ev[9 + g].y);
                    glint = max(glint, pick < 0.04 ? exp(-_Ev[9 + g].x * (1.0 / 0.13)) : 0.0);
                }

                float bright = lerp(0.6 + 0.4 * level, 0.7, quiet);
                // Crests of the folds glow and hollows dim, so the curtain has a body.
                float shade = clamp(1.0 - (1.8 + 1.0 * _Mood.y) * fold, 0.55, 1.4);
                float depthTone = lerp(1.12, 0.82, saturate((A.y - 1.52) * 1.2));
                f.head = On(A.x, A.y + fold, y);
                f.comp = SizeComp(f.head);
                f.strength = min(1.0, bright * shade * depthTone * (1.0 + 1.2 * boost)) * edge;
                f.streakLength = lerp(0.11 + 0.36 * level, 0.11, quiet) * B.y * (1.0 + 0.5 * boost) * (0.85 + 0.3 * shade);
                f.width = 0.0125 * (1.0 + 0.7 * boost) * f.comp;
                f.ink = lerp(Ink(abs(A.x) * (1.0 / HALF_ARC)), float3(1.0, 1.0, 1.0), saturate(0.5 * boost));
                f.boost = boost;
                f.glint = glint;
                f.edge = edge;
                return true;
            }

            // One drop of a shower: it starts at the rain ceiling of its sector and falls fast.
            bool Showering(float3 A, float3 B, int g, out Fall f)
            {
                f = (Fall)0;
                float age = _Ev[6 + g].x;
                float spawn = _Ev[6 + g].z + A.z;
                float y = spawn - 2.7 * B.x * age;
                float edge = saturate((spawn - y) * 5.0) * saturate((y - BOTTOM) * (1.0 / GROUND_FADE));
                if (age > 90.0 || edge <= 0.002) return false;

                float angle = clamp(_Ev[6 + g].y + A.x, -HALF_ARC, HALF_ARC);
                float boost = Boost(y);
                f.head = On(angle, A.y + Fold(angle, y), y);
                f.comp = SizeComp(f.head);
                f.strength = 0.9 * edge;
                f.streakLength = 0.4 * B.y * (1.0 + 0.5 * boost);
                f.width = 0.0115 * (1.0 + 0.7 * boost) * f.comp;
                float3 ink = lerp(Ink(abs(angle) * (1.0 / HALF_ARC)), float3(1.0, 1.0, 1.0), 0.2);
                f.ink = lerp(ink, float3(1.0, 1.0, 1.0), saturate(0.5 * boost));
                f.boost = boost;
                f.glint = 0.0;
                f.edge = edge;
                return true;
            }

            // A camera-facing ribbon through p, running along dir, with half width r (object units). Thinner than
            // about a pixel it is widened and dimmed to match (cover), so it never breaks into crawling dashes.
            float4 RibbonPos(float3 p, float3 dir, float side, float r, out float cover)
            {
                float3 world = mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float3 toEye = _WorldSpaceCameraPos - world;
                float3 along = mul((float3x3)unity_ObjectToWorld, dir);
                float3 across = cross(along, toEye);
                across *= rsqrt(max(dot(across, across), 1e-16));
                float radius = r * scale;
                float pixelSize = 2.0 * length(toEye) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float wide = radius > 0.0 ? max(radius, pixelSize * 0.9) : 0.0;
                cover = radius / max(wide, 1e-6);
                return mul(UNITY_MATRIX_VP, float4(world + across * (side * wide), 1.0));
            }

            // A round sprite at p that always faces the viewer.
            float4 SpritePos(float3 p, float2 corner, float r, out float cover)
            {
                float3 world = mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float3 toEye = _WorldSpaceCameraPos - world;
                float radius = r * scale;
                float pixelSize = 2.0 * length(toEye) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float wide = radius > 0.0 ? max(radius, pixelSize * 1.6) : 0.0;
                cover = radius / max(wide, 1e-6);
                float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                viewPos.xy += corner * wide;
                return mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Hidden unless a branch below places it: every corner of a hidden piece lands on one point.
                o.pos = float4(0.0, 0.0, 0.0, 1.0);

                int part = (int)(v.uv0.z + 0.5);
                int slot = (int)(v.uv0.w + 0.5);
                float3 A = v.vertex.xyz;
                float3 B = v.normal;
                float cover = 1.0;
                Fall f;

                if (part < 4)
                {
                    bool shower = part >= 2;
                    bool alive;
                    if (shower) alive = Showering(A, B, slot, f);
                    else alive = Falling(A, B, f);
                    if (alive)
                    {
                        if ((part & 1) == 0)
                        {
                            // The streak: brightest at the head, fading to nothing at the tail.
                            float3 p = f.head + float3(0.0, f.streakLength * v.uv1.x, 0.0);
                            o.pos = RibbonPos(p, float3(0.0, 1.0, 0.0), v.uv0.x, f.width * v.uv1.y, cover);
                            o.color = float4(f.ink * v.uv1.w, f.strength * v.uv1.z * cover);
                            o.shape = float4(0.0, v.uv0.x, 0.0, 0.0);
                        }
                        else
                        {
                            float radius = 0.026 * (1.0 + 0.6 * f.boost + 1.2 * f.glint) * f.comp;
                            float3 ink = lerp(f.ink, float3(1.0, 1.0, 1.0), saturate(0.2 + 0.7 * f.glint));
                            if (shower) ink = f.ink;
                            o.pos = SpritePos(f.head, v.uv0.xy, radius, cover);
                            o.color = float4(ink * (1.4 + 1.2 * f.glint), min(1.0, f.strength + f.glint * f.edge) * cover);
                            o.shape = float4(v.uv0.xy, 1.0, 0.0);
                        }
                    }
                }
                else if (part == 4)
                {
                    // A ring that opens on the pool where this drop landed. How long ago is how far into its
                    // fall it has come, at the speed of its sector.
                    float4 sector = SectorAt(A.x);
                    float u = frac(A.z - B.x * sector.x * (1.0 / CYCLE));
                    float age = (1.0 - u) * CYCLE / max(B.x * sector.w, 0.05);
                    if (age < RIPPLE_LIFE)
                    {
                        float tau = age * (1.0 / RIPPLE_LIFE);
                        float reach = 0.035 + 0.11 * tau;
                        float3 centre = On(A.x, A.y + Fold(A.x, BOTTOM), BOTTOM);
                        float3 world = mul(unity_ObjectToWorld, float4(centre + float3(v.uv0.x, 0.0, v.uv0.y) * reach, 1.0)).xyz;
                        o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                        float fade = (1.0 - tau) * (1.0 - tau) * 0.4 * (0.4 + 0.8 * sector.y);
                        o.color = float4(Ink(abs(A.x) * (1.0 / HALF_ARC)) * 1.2, fade);
                        o.shape = float4(v.uv0.xy, 2.0, 0.0);
                    }
                }
                else if (part == 5)
                {
                    // A grain of spray thrown up where a front landed: it flies, falls and is gone.
                    float age = _Ev[3 + slot].x;
                    float power = _Ev[3 + slot].y;
                    float life = B.z;
                    if (A.z <= power && age < life)
                    {
                        float3 outward = float3(sin(A.x), 0.0, cos(A.x));
                        float3 p = On(A.x, A.y + Fold(A.x, BOTTOM), BOTTOM + 0.02) + outward * (B.x * age)
                            + float3(0.0, B.y * power * age - 2.1 * age * age, 0.0);
                        if (p.y >= BOTTOM)
                        {
                            float left = saturate(1.0 - age / life);
                            float3 ink = lerp(Ink(abs(A.x) * (1.0 / HALF_ARC)), float3(1.0, 1.0, 1.0), 0.45);
                            o.pos = SpritePos(p, v.uv0.xy, 0.016 + 0.014 * left, cover);
                            o.color = float4(ink * 1.6, left * cover);
                            o.shape = float4(v.uv0.xy, 1.0, 0.0);
                        }
                    }
                }
                else
                {
                    // Arcs round the curtain.
                    float u = A.x;
                    float angle = HALF_ARC * (2.0 * u - 1.0);
                    float4 sector = SectorAt(angle);
                    float taper = saturate(min(u, 1.0 - u) * 8.0);
                    float y = BOTTOM;
                    float spread = 0.0;
                    float halfWidth = 0.0;
                    float strength = 0.0;
                    float whiten = 0.35;
                    // An arc is shown or hidden as a whole, never vertex by vertex: a hidden vertex beside a placed
                    // one would drag a sliver of the ribbon to the middle of the screen. Where it is faint it is
                    // simply dark.
                    bool shown = false;
                    if (slot == 0)
                    {
                        // The pool: a glowing line that thickens and brightens under the loud parts of the spectrum.
                        shown = true;
                        halfWidth = 0.006 * (1.0 + 3.0 * sector.y);
                        strength = (0.07 + 0.1 * _Mood.z + 0.4 * _Look.x) * (0.5 + 1.2 * sector.y) * taper;
                    }
                    else if (slot < 4)
                    {
                        float tau = _Ev[2 + slot].x * (1.0 / FOOT_LIFE);
                        if (tau < 1.0)
                        {
                            shown = true;
                            float left = 1.0 - tau;
                            spread = 0.45 * (1.0 - left * left);
                            halfWidth = 0.016 + 0.028 * tau;
                            strength = _Ev[2 + slot].y * left * left * 0.75 * taper;
                            whiten = 0.15;
                        }
                    }
                    else if (slot < 7)
                    {
                        // A faint line rides down with each front, so a kick can be followed to the ground.
                        float frontY = _Ev[slot - 4].x;
                        float power = _Ev[slot - 4].y;
                        if (power > 0.0 && frontY > BOTTOM)
                        {
                            shown = true;
                            y = frontY;
                            halfWidth = 0.02;
                            strength = power * 0.26 * saturate((sector.z - frontY) * (1.0 / CEIL_FADE))
                                * saturate((frontY - BOTTOM) * 4.0) * taper;
                        }
                    }
                    else
                    {
                        // The top edge of the rain: the shape of the spectrum, drawn as a line of light.
                        shown = true;
                        y = sector.z + 0.1;
                        halfWidth = 0.0095;
                        strength = (0.14 + 0.45 * sector.y) * saturate(min(u, 1.0 - u) * 4.0);
                        whiten = 0.25;
                    }

                    if (shown)
                    {
                        float3 p = On(angle, 1.9 + spread + Fold(angle, y), y);
                        float3 along = float3(cos(angle), 0.0, -sin(angle));
                        o.pos = RibbonPos(p, along, v.uv0.x, halfWidth, cover);
                        float3 ink = lerp(Ink(abs(angle) * (1.0 / HALF_ARC)), float3(1.0, 1.0, 1.0), whiten);
                        o.color = float4(ink * 1.2, strength * cover);
                        o.shape = float4(0.0, v.uv0.x, 0.0, 0.0);
                    }
                }

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 rgb = i.color.rgb;
                float a;
                if (i.shape.z < 0.5)
                {
                    // Soft ribbon: feathered sides, a brighter middle.
                    float x2 = saturate(i.shape.y * i.shape.y);
                    a = exp(-x2 * 3.2) * saturate((1.0 - x2) * 3.0);
                }
                else if (i.shape.z < 1.5)
                {
                    // Soft dot with a hot core.
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float rim = saturate((1.0 - r2) * 3.0);
                    float core = exp(-r2 * 22.0);
                    a = (exp(-r2 * 4.5) * 0.55 + core * 0.55) * rim;
                    rgb *= 1.0 + 0.7 * core;
                }
                else
                {
                    // Flat ring, soft enough not to look drawn.
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float d = (sqrt(r2) - 0.8) * 5.0;
                    a = exp(-d * d) * saturate((1.0 - r2) * 4.0);
                }

                return float4(XrToneMap(rgb), saturate(i.color.a * a));
            }
            ENDCG
        }
    }
}
