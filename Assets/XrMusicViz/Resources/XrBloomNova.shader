// Bloom Nova's star in one draw call: a white-hot photosphere (a ball drawn analytically on one quad: limb darkening,
// two scales of boiling granulation, a glowing chromosphere), a corona of thin rays that follow the spectrum, two soft
// blooms, prominence arches standing on the limb or lying across the disc, treble sparkles and, for every kick, a flare:
// a flash, an arcade of arches that climbs, a thin saturated shock ring and a plume of embers. A drizzle of flecks leaves the
// limb all the time. Everything but the sparkles is drawn in the plane facing the viewer (view space), so from a headset
// below or a screen in front the star is a disc with a crown of arches; the layers stand at different depths, each drawn
// the same size on screen as it would be at the star's own depth, so a moving head sees them slide against one another.
// Per vertex (see BloomNovaVisual.BuildMesh):
//   uv0 = (x, y, kind, w)  kind: 0 photosphere, 1 corona, 2 bloom, 3 arch, 5 sparkle, 6 shock ring, 7 flash,
//                                 8 ember, 9 fleck
//   uv1, uv2 and vertex depend on the kind.
// The vertex positions are not real positions, so batching must stay off.
Shader "XrMusicViz/BloomNova"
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

            #define NOVA_PI 3.14159265
            #define NOVA_TAU 6.2831853

            // Metres behind (positive) or in front of (negative) the star's own distance from the viewer. The haze sits
            // farthest back and the flare's embers nearest, but never more than about 0.6 m either way.
            #define Z_HAZE 0.6
            #define Z_CORONA 0.22
            #define Z_BODY 0.0
            #define Z_LOOPS -0.15
            #define Z_SHOCK -0.08
            #define Z_FLARE -0.3
            #define Z_EMBER -0.4
            #define Z_FLECK -0.25

            float4x4 _Spin;
            float _Band[48];
            float4 _Core;     // radius, hue position 0..1, clock, flow phase of the arches
            float4 _Drive;    // loudness, energy, bass, treble
            float4 _Hits;     // bass, mid, treble envelopes, treble hit count
            float4 _Swirl;    // boil phase of the photosphere, mid level, kick spring, flux
            float4 _Waves[4]; // flares: age, strength (zero once spent), angle on the limb, colour position
            float4 _Ramp[8];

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
                half4 tint : TEXCOORD0;
                float4 look : TEXCOORD1;  // u, v, kind, extra
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Band(float t)
            {
                float x = saturate(t) * 47.0;
                int i = min((int)x, 46);
                return lerp(_Band[i], _Band[i + 1], x - i);
            }

            float3 Ramp(float t)
            {
                float x = saturate(t) * 7.0;
                int i = min((int)x, 6);
                return lerp(_Ramp[i].rgb, _Ramp[i + 1].rgb, x - i);
            }

            // Four plane waves along the corners of a tetrahedron: soft blobs of light in a loose lattice.
            float Lattice(float3 p, float3 ph)
            {
                return 0.25 * (cos(dot(p, float3( 0.5774,  0.5774,  0.5774)) + ph.x) +
                               cos(dot(p, float3( 0.5774, -0.5774, -0.5774)) + ph.y) +
                               cos(dot(p, float3(-0.5774,  0.5774, -0.5774)) + ph.z) +
                               cos(dot(p, float3(-0.5774, -0.5774,  0.5774)) - ph.x - ph.y - ph.z));
            }

            // Hash without sines, so it stays clean on a phone's GPU.
            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            // Smooth value noise in three dimensions, 0 to 1.
            float VNoise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(cell);
                float n100 = Hash13(cell + float3(1.0, 0.0, 0.0));
                float n010 = Hash13(cell + float3(0.0, 1.0, 0.0));
                float n110 = Hash13(cell + float3(1.0, 1.0, 0.0));
                float n001 = Hash13(cell + float3(0.0, 0.0, 1.0));
                float n101 = Hash13(cell + float3(1.0, 0.0, 1.0));
                float n011 = Hash13(cell + float3(0.0, 1.0, 1.0));
                float n111 = Hash13(cell + float3(1.0, 1.0, 1.0));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            // The same colour with its weaker channels pulled down: richer, never darker in its strongest one.
            float3 Saturated(float3 c, float amount)
            {
                float m = max(c.r, max(c.g, c.b));
                return m * pow(c / max(m, 0.001), float3(amount, amount, amount));
            }

            // Colour of the surface by its heat: deep palette colour, the colour itself, a paler hot one, white.
            float3 HeatColor(float h, float3 tint)
            {
                float3 hot = lerp(tint, float3(1.0, 1.0, 1.0), 0.55);
                float3 c = lerp(tint * 0.22, tint * 0.75, saturate((h - 0.15) / 0.27));
                c = lerp(c, tint * 1.05, saturate((h - 0.42) / 0.2));
                c = lerp(c, hot, saturate((h - 0.62) / 0.22));
                return lerp(c, float3(1.0, 1.0, 1.0), saturate((h - 0.84) / 0.22));
            }

            struct Stage
            {
                float3 centre;   // the star's centre, world space
                float3 viewer;   // the head: halfway between the eyes in a headset, the camera otherwise
                float dist;      // how far the star is from the viewer
                float scale;     // the object's scale
            };

            // A point 'offset' metres from the star's centre in the plane facing the viewer, 'behind' metres farther from
            // the viewer than the star (negative: nearer). The layer is moved along the line from the head to the star
            // and scaled about the head, so seen from the head it lands exactly where it would have landed at the star's
            // own distance, at the same size. Each eye is a little to one side of the head, so the layers differ in
            // disparity, and a head that moves sees them slide against one another. (Scaling about each eye instead would
            // cancel the depth out again.)
            float4 LayerClip(Stage st, float2 offset, float behind)
            {
                float k = max(1.0 + behind * st.scale / st.dist, 0.25);
                float3 layerCentre = st.viewer + (st.centre - st.viewer) * k;
                float3 viewPos = mul(UNITY_MATRIX_V, float4(layerCentre, 1.0)).xyz;
                viewPos.xy += offset * (st.scale * k);
                return mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
            }

            // An arch standing on the limb: its feet are 'span' radians either side of the angle phi, its crown is
            // 'height' above the rim and leans 'lean' spans to one side.
            float2 ArchPoint(float u, float phi, float span, float lean, float rim, float height)
            {
                float theta = phi + span * (2.0 * u - 1.0 + lean * sin(NOVA_PI * u));
                float r = rim + height * pow(max(sin(NOVA_PI * u), 1e-3), 0.8);
                return float2(cos(theta), sin(theta)) * r;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float kind = v.a.z;
                float clock = _Core.z;
                float R = _Core.x;
                float hue = _Core.y;
                float3 white = float3(1.0, 1.0, 1.0);
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                Stage st;
                // The whole star drifts slowly about its place (a few centimetres), so the picture is never quite still.
                float3 drift = float3(0.075 * sin(clock * 0.31) + 0.035 * sin(clock * 0.83 + 1.0),
                                      0.05 * sin(clock * 0.43 + 2.0) + 0.025 * sin(clock * 0.97), 0.0);
                st.centre = mul(unity_ObjectToWorld, float4(drift, 1.0)).xyz;
#if defined(USING_STEREO_MATRICES)
                st.viewer = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
#else
                st.viewer = _WorldSpaceCameraPos;
#endif
                st.dist = max(distance(st.centre, st.viewer), 0.1);
                st.scale = scale;
                // A spent flare leaves its vertices here, all in one place, so its triangles are never drawn.
                float4 pos = float4(0.0, 0.0, 0.0, 1.0);
                half4 tint = half4(0.0, 0.0, 0.0, 0.0);
                float4 look = float4(0.0, 0.0, 0.0, 0.0);

                if (kind < 0.5)
                {
                    // The ball: a quad a little wider than the glow round it, shaded in the fragment shader.
                    pos = LayerClip(st, v.a.xy * (R * 1.28), Z_BODY);
                    tint = half4(Ramp(0.02 + 0.28 * hue), 1.0);
                    look = float4(v.a.xy * 1.28, 0.0, 0.0);
                }
                else if (kind < 1.5)
                {
                    // A ring of light facing the viewer; each direction reaches out as far as its band is loud, in thin
                    // rays of different lengths.
                    float angle = v.a.x;
                    float idle = 0.14 + 0.1 * sin(clock * 0.6 + angle * 3.0);
                    float level = max(Band(v.a.w * 0.92), idle);
                    float rayA = 0.5 + 0.5 * sin(angle * 53.0 + clock * 0.3 + 2.2 * sin(angle * 5.0 - clock * 0.37));
                    float rayB = 0.5 + 0.5 * sin(angle * 29.0 - clock * 0.5 + 1.7 * sin(angle * 9.0 + clock * 0.4));
                    float envelope = 0.5 + 0.5 * sin(angle * 7.0 + clock * 0.21 + 1.3 * sin(angle * 3.0 - clock * 0.17));
                    envelope = 0.3 + 0.7 * envelope * envelope;
                    float streak = (rayA * rayA * rayA * 0.65 + rayB * rayB * rayB * rayB * 0.55) * envelope;
                    float reach = R * (0.12 + 0.4 * level * level + streak * (0.24 + 0.6 * level)) * (1.0 + 0.35 * _Hits.x);
                    reach = min(reach, R * 1.3);
                    float ring = v.vertex.z;
                    float radius = ring < 0.5 ? R * 0.92 : (ring < 1.5 ? R * 1.06 : R * 1.06 + reach);
                    pos = LayerClip(st, v.vertex.xy * radius, Z_CORONA);
                    float glow = ring > 0.5 ? 0.4 + 0.4 * level + 0.35 * _Hits.x : 0.0;
                    float3 warm = lerp(Ramp(0.12 + 0.3 * hue), white, 0.25);
                    float3 cool = Ramp(0.5 + 0.3 * hue);
                    tint = half4(ring < 1.5 ? warm : cool, glow);
                    look = float4(ring, 0.0, 0.0, 0.0);
                }
                else if (kind < 2.5)
                {
                    int layer = (int)(v.a.w + 0.5);
                    float size = v.b.x * (R / 0.3) * (1.0 + 0.05 * _Drive.x + 0.12 * _Hits.x);
                    float behind = layer == 0 ? Z_HAZE * 0.55 : Z_HAZE;
                    pos = LayerClip(st, v.a.xy * (size * 0.5), behind);
                    float3 glowTint = layer == 0 ? lerp(Ramp(0.1 + 0.3 * hue), white, 0.08) : Ramp(0.45 + 0.3 * hue);
                    float alpha = layer == 0 ? 0.22 + 0.12 * _Drive.z + 0.18 * _Hits.x : 0.05 + 0.04 * _Drive.x;
                    tint = half4(glowTint, alpha);
                    look = float4(v.a.xy, 0.0, size * 0.5 / max(R, 0.01));
                }
                else if (kind < 3.5)
                {
                    // A prominence strand: an arch of plasma standing on the limb (or lying across the disc), in the
                    // plane facing the viewer.
                    float u = v.a.x;
                    float side = v.a.y;
                    float slot = v.a.w;
                    float phi = v.b.x;
                    float span = v.b.y;
                    float seed = v.b.z;
                    float strand = v.b.w;
                    float halfWidth = v.vertex.y;
                    float lean = v.c.x;
                    float face = v.c.z;
                    float rim = R * v.c.w;
                    float arch = 4.0 * u * (1.0 - u);
                    float nest = 1.0 - 0.15 * strand;   // the strands of one arcade nest, the outer one the tallest
                    float level = 0.0;
                    float height = 0.0;
                    float alpha = 0.0;
                    float live = 1.0;
                    float behind = Z_LOOPS - 0.05 * strand;
                    float3 col = white;

                    if (slot < -0.5)
                    {
                        float tier = v.vertex.x;
                        float band = v.vertex.z;
                        float idle = 0.5 + 0.5 * sin(clock * 0.5 + phi * 2.0 + seed * 17.0);
                        level = max(Band(band), 0.2 * idle);
                        float gain = tier < 0.5 ? 0.4 : (tier < 1.5 ? 0.3 : 0.2);
                        height = (0.04 + gain * level * sqrt(level)) * (1.0 + _Swirl.z * (tier < 0.5 ? 0.5 : 0.15)) * nest * v.c.y;
                        height = min(height, 0.46);
                        // More of them stand up as the music builds; in a lull only a few are left.
                        float arcSeed = frac(phi * 7.31);
                        float show = smoothstep(arcSeed * 0.55, arcSeed * 0.55 + 0.25, 0.28 + 0.9 * _Drive.y + 0.6 * level);
                        height *= 0.5 + 0.5 * show;
                        phi += 0.05 * sin(clock * 0.3 + seed * 30.0);
                        span *= (1.0 + 0.25 * level) * (1.0 - 0.1 * strand);

                        float hit = tier < 0.5 ? _Hits.x : (tier < 1.5 ? _Hits.y : _Hits.z);
                        float pulse = 0.5 + 0.5 * sin((u * 1.3 - _Core.w - seed) * NOVA_TAU);
                        pulse = pulse * pulse * pulse;
                        pulse *= pulse;
                        col = Ramp((tier < 0.5 ? 0.02 : (tier < 1.5 ? 0.38 : 0.72)) + seed * 0.2);
                        col = lerp(col, white, saturate(pulse * level * 0.4 + (1.0 - arch) * 0.1));
                        // Clumps of gas make the arch uneven, thinning toward its crown.
                        float clump = 0.72 + 0.28 * sin(u * 23.0 + seed * 91.0 - clock * 2.0) * sin(u * 9.0 + seed * 17.0);
                        alpha = ((0.2 + 0.55 * level + 0.25 * hit) * clump * (1.0 - 0.3 * arch) + 0.3 * pulse * (0.3 + level)) * show;
                        if (face > 0.5)
                        {
                            // A loop across the disc: its crest stays inside the limb, it is in front of the surface and
                            // it only glows when its band is loud.
                            height = min(R * (0.18 + 0.55 * level) * nest, R * 0.97 - rim);
                            alpha *= 0.85 * saturate(level * 2.5);
                            behind = Z_LOOPS - 0.12 - 0.04 * strand;
                        }
                    }
                    else
                    {
                        // A flare's arcade climbs fast, widens and fades.
                        float4 w = _Waves[(int)(slot + 0.5)];
                        float rise = 1.0 - exp(-3.2 * w.x);
                        phi = w.z;
                        height = w.y * (0.06 + 0.4 * rise) * nest;
                        span *= (1.0 + 0.55 * rise) * (1.0 - 0.1 * strand);
                        // The arcade is swept to one side as it climbs, a different side for every flare.
                        lean = (frac(phi * 1.7 + 0.3) - 0.5) * 0.7 * rise;
                        level = w.y;
                        col = lerp(Ramp(w.w), white, 0.22 + 0.08 * strand);
                        alpha = w.y * saturate(w.x * 14.0) * saturate((1.0 - w.x / 1.45) * 1.6) * (0.9 - 0.1 * strand);
                        live = w.y > 0.002 ? 1.0 : 0.0;
                        behind = Z_FLARE - 0.04 * strand;
                    }

                    float2 p = ArchPoint(u, phi, span, lean, rim, height);
                    float2 before = ArchPoint(max(u - 0.03, 0.0), phi, span, lean, rim, height);
                    float2 after = ArchPoint(min(u + 0.03, 1.0), phi, span, lean, rim, height);
                    float2 tang = after - before;
                    float tl = length(tang);
                    tang = tl > 1e-5 ? tang / tl : float2(1.0, 0.0);
                    float width = halfWidth * (0.7 + 0.8 * level) * (0.55 + 0.45 * saturate(sin(NOVA_PI * u) * 3.0));
                    if (live > 0.5) pos = LayerClip(st, p + float2(-tang.y, tang.x) * (side * width), behind);
                    tint = half4(col, saturate(alpha));
                    look = float4(u, side, 0.0, 0.0);
                }
                else if (kind < 5.5)
                {
                    // Treble sparkles, turning with the star.
                    float seed = v.b.w;
                    float radius = v.b.x * R;
                    float size = v.b.z;
                    float3 p = mul(v.vertex.xyz * radius, (float3x3)_Spin) + drift;
                    float twinkle = 0.5 + 0.5 * sin(clock * (2.0 + 5.0 * seed) + seed * 57.0);
                    float chosen = step(0.84, frac(seed * 13.17 + _Hits.w * 0.618));
                    float flash = chosen * _Hits.z;
                    float3 col = lerp(Ramp(0.55 + 0.4 * seed), white, saturate(0.3 + flash * 0.6));
                    float alpha = 0.12 + 0.5 * _Drive.w * twinkle + flash;
                    size *= 0.7 + 0.6 * _Drive.w * twinkle + flash * 0.7;
                    float3 world = mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
                    float3 viewPos = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                    viewPos.xy += v.a.xy * (size * 0.5 * scale);
                    pos = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                    tint = half4(col, saturate(alpha));
                    look = float4(v.a.xy, 0.0, seed);
                }
                else if (kind < 6.5)
                {
                    // A shock ring: sweeps out from the limb, brightest on the flare's side but always a whole ring. The
                    // strip is 'thick' metres either side of 'front'; the fragment shader draws a thin bright core in it
                    // with a glow of the flare's colour trailing off toward the inside.
                    float4 w = _Waves[(int)(v.a.w + 0.5)];
                    float theta = v.a.x;
                    float x = v.a.y;
                    float travel = 1.0 - exp(-2.1 * w.x);
                    float front = R * 1.1 + (0.42 * w.y + 0.04) * travel;
                    float thick = 0.09 + 0.015 * travel;
                    float turn = theta - w.z;
                    turn -= NOVA_TAU * floor((turn + NOVA_PI) / NOVA_TAU);
                    float reach = 1.2 + 1.9 * travel;
                    float m = cos(saturate(abs(turn) / reach) * 1.5707963);
                    m = 0.45 + 0.55 * m * m;
                    float life = saturate(1.0 - w.x / 1.3);
                    float alpha = w.y * pow(life, 0.6) * m * saturate(w.x * 12.0);
                    if (w.y > 0.002) pos = LayerClip(st, float2(cos(theta), sin(theta)) * (front + x * thick), Z_SHOCK);
                    tint = half4(Saturated(Ramp(w.w), 1.8) * 1.2, saturate(alpha));
                    look = float4(x, 0.0, 0.0, 0.0);
                }
                else if (kind < 7.5)
                {
                    // The flash at the foot of a flare.
                    float4 w = _Waves[(int)(v.a.w + 0.5)];
                    float size = 0.22 + 0.26 * w.y;
                    float2 foot = float2(cos(w.z), sin(w.z)) * (R * 1.02);
                    if (w.y > 0.002) pos = LayerClip(st, foot + v.a.xy * size, Z_FLARE);
                    float flash = w.y * exp(-w.x * 5.5) * saturate(w.x * 30.0);
                    tint = half4(lerp(Ramp(w.w), white, 0.55), saturate(flash));
                    look = float4(v.a.xy, 0.0, 0.0);
                }
                else if (kind < 8.5)
                {
                    // An ember: flies from the limb under drag, a plume along the flare's axis and a spray all round.
                    float4 w = _Waves[(int)(v.a.w + 0.5)];
                    float spray = v.b.w;
                    float offs = (v.b.x - 0.5) * 2.0;
                    float theta = w.z + (spray < 0.5 ? offs * abs(offs) * 0.85 : offs * NOVA_PI);
                    float speed = (spray < 0.5 ? 0.55 + 0.6 * v.b.y : 0.28 + 0.4 * v.b.y) * w.y;
                    float drag = spray < 0.5 ? 2.3 : 2.0;
                    float life = (spray < 0.5 ? 0.7 : 0.9) + 0.6 * v.b.z;
                    float age = w.x;
                    float travel = speed * (1.0 - exp(-drag * age)) / drag;
                    float behind = speed * (1.0 - exp(-drag * max(age - 0.075, 0.0))) / drag;
                    float head = R + travel;
                    float tail = R + min(behind, max(travel - 0.02, 0.0));
                    float2 dir = float2(cos(theta), sin(theta));
                    float halfWidth = (spray < 0.5 ? 0.0135 : 0.0095) * (1.0 - 0.4 * saturate(age / life));
                    float live = (age < life && w.y > 0.002) ? 1.0 : 0.0;
                    float young = saturate(1.0 - age / life);
                    if (live > 0.5) pos = LayerClip(st, dir * lerp(tail, head, v.a.x) + float2(-dir.y, dir.x) * (v.a.y * halfWidth), Z_EMBER);
                    float alpha = w.y * saturate(age * 25.0) * saturate(young * 2.2) * 0.9;
                    tint = half4(lerp(Ramp(w.w), white, 0.55 * young), saturate(alpha));
                    look = float4(v.a.x, v.a.y, 0.0, 0.0);
                }
                else
                {
                    // The solar wind: a fleck leaves the limb, slows, fades and starts again. Louder music lets more fly.
                    float period = 1.7 + 1.3 * v.b.y;
                    float ph = frac(clock / period + v.b.x);
                    float age = ph * period;
                    float theta = v.b.z * NOVA_TAU + 0.15 * sin(clock * 0.2 + v.b.x * 20.0);
                    float speed = 0.26 + 0.28 * v.b.y;
                    float travel = speed * (1.0 - exp(-1.3 * age)) / 1.3;
                    float2 dir = float2(cos(theta), sin(theta));
                    float start = R * 1.12;
                    pos = LayerClip(st, dir * lerp(start + travel * 0.55, start + travel, v.a.x) + float2(-dir.y, dir.x) * (v.a.y * 0.0058), Z_FLECK);
                    float live = step(frac(v.b.x * 7.13), 0.1 + 0.9 * _Drive.x);
                    float alpha = live * saturate(ph * 8.0) * saturate((1.0 - ph) * 2.5) * 0.6;
                    tint = half4(lerp(Ramp(0.15 + 0.5 * v.b.y), white, 0.35), saturate(alpha));
                    look = float4(v.a.x, v.a.y, 0.0, 0.0);
                }

                look.z = kind;
                o.pos = pos;
                o.tint = tint;
                o.look = look;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float kind = i.look.z;
                float3 tint = i.tint.rgb;
                float a = i.tint.a;

                if (kind < 0.5)
                {
                    // A ball of white-hot plasma. The surface has a heat: it falls toward the limb (limb darkening), and
                    // broad patches that turn with the star plus two scales of granulation that boil in place raise and
                    // lower it. A kick makes the whole surface hotter. Heat becomes colour: deep palette colour, the
                    // colour, paler, white. Outside the limb a chromosphere glows and frays. The result is the light the
                    // pixel gives off; it is split into an alpha and a colour so that dark parts stay clear.
                    float2 uv = i.look.xy;
                    float r2 = dot(uv, uv);
                    float3 white = float3(1.0, 1.0, 1.0);
                    float3 light = float3(0.0, 0.0, 0.0);
                    if (r2 < 1.64)
                    {
                        float rr = sqrt(r2);
                        float t = _Core.z;
                        if (rr < 1.0)
                        {
                            float mu = sqrt(saturate(1.0 - r2));
                            float3 d = mul((float3x3)_Spin, float3(uv, mu));
                            float tb = _Swirl.x;
                            float3 w0 = d * 4.0;
                            w0 += 1.8 * float3(sin(w0.y * 0.37 + tb * 0.35), sin(w0.z * 0.33 - tb * 0.3), sin(w0.x * 0.39 + tb * 0.4));
                            float c0 = Lattice(w0, float3(tb * 0.8, -tb * 0.6, tb * 0.5));
                            float3 w1 = d * 9.0 + 1.3 * float3(sin(w0.z * 0.5 - tb * 0.9), sin(w0.x * 0.45 + tb * 0.8), sin(w0.y * 0.55 - tb * 0.7));
                            float c1 = Lattice(w1, float3(-tb * 1.4, tb * 1.1, tb * 0.9));
                            float3 p1 = d * 14.0;
                            p1 += 0.45 * sin(p1.yzx * 1.3 + tb * float3(0.9, 0.8, 0.7));
                            float n1 = VNoise(p1) - 0.5;
                            float3 p2 = d * 32.0 + 17.0;
                            p2 += 0.35 * sin(p2.yzx * 1.3 + tb * float3(1.7, 1.5, 1.9));
                            float n2 = VNoise(p2) - 0.5;
                            float grain = 0.18 * c0 + 0.14 * c1 + 0.52 * n1 + 0.4 * n2;
                            float spots = sin(d.x * 2.1 + 0.6 * sin(d.y * 1.7 + t * 0.05) + t * 0.03) *
                                          sin(d.y * 2.3 - 0.8 * sin(d.z * 1.9 - t * 0.04)) *
                                          sin(d.z * 2.0 + 0.5 * sin(d.x * 1.5 + t * 0.06));
                            float spot = smoothstep(0.3, 0.9, spots);
                            float limb = 1.0 - 0.58 * (1.0 - mu);
                            float heat = limb * (0.84 + grain) + 0.22 * _Hits.x + 0.08 * _Drive.y - 0.21 * spot;
                            light = HeatColor(heat, tint) * 1.25;
                            // A brighter band just inside the limb: the edge of the chromosphere.
                            float inner = (1.0 - rr) / 0.06;
                            light += (tint * 0.9 + white * 0.1) * (exp(-inner * inner) * 0.4);
                        }
                        else
                        {
                            float theta = atan2(uv.y, uv.x);
                            float rag = 0.5 + 0.5 * sin(theta * 7.0 + t * 0.4 + 1.7 * sin(theta * 3.0 - t * 0.3));
                            float rimLen = 0.04 * (0.6 + 0.8 * rag) * (1.0 + 0.8 * _Hits.x);
                            float3 rimColor = (tint * 0.85 + white * 0.15) * (1.25 * (1.0 + 0.6 * _Hits.x));
                            light = rimColor * (exp(-(rr - 1.0) / rimLen) * 0.75);
                        }
                    }

                    float peak = max(light.r, max(light.g, light.b));
                    a = saturate(peak);
                    tint = light / max(a, 0.001);
                }
                else if (kind < 1.5)
                {
                    // look.x runs 0 (just inside the limb) to 1 (crest) to 2 (tip of the streamer).
                    float q = i.look.x;
                    float tail = saturate(2.0 - q);
                    a *= q <= 1.0 ? saturate(q * 2.0 - 0.6) : tail * tail;
                }
                else if (kind < 2.5)
                {
                    // Soft glow, kept off the photosphere so its granules stay readable.
                    float r2 = dot(i.look.xy, i.look.xy);
                    float rr = sqrt(r2) * i.look.w;
                    a *= exp(-r2 * 3.6) * saturate(1.0 - r2) * smoothstep(0.55, 1.3, rr);
                }
                else if (kind < 3.5)
                {
                    // A bright thread in a wider soft glow, so the plasma has body and does not read as wire.
                    float x = i.look.y;
                    float core = exp(-x * x * 9.0);
                    float halo = exp(-x * x * 2.2) * saturate(1.0 - x * x);
                    tint *= 1.0 + core * 0.45;
                    a *= core * 0.75 + halo * 0.5;
                    // The footpoints are the brightest part of a loop.
                    float foot = saturate(1.0 - 5.0 * min(i.look.x, 1.0 - i.look.x));
                    a *= 1.0 + 0.6 * foot;
                }
                else if (kind < 5.5)
                {
                    // A sparkle: a round glint, and on the crisp ones a thin cross through it. The soft ones read as
                    // nearer, out-of-focus points of light.
                    float2 q = i.look.xy;
                    float r2 = dot(q, q);
                    float blur = frac(i.look.w * 7.31);
                    float disc = exp(-r2 * lerp(22.0, 5.0, blur)) * 0.6 + exp(-r2 * lerp(5.0, 3.0, blur)) * 0.3;
                    float bars = exp(-q.y * q.y * 90.0) * exp(-abs(q.x) * 3.5) + exp(-q.x * q.x * 90.0) * exp(-abs(q.y) * 3.5);
                    a *= (disc + bars * 0.8 * (1.0 - blur)) * saturate((1.0 - r2) * 3.0);
                }
                else if (kind < 6.5)
                {
                    // x runs from the inside of the ring (-1) to its outside (1). A thin core, whitened, sits at 0.3 with
                    // a glow of the ring's own colour that trails off toward the inside and stops short outside.
                    float d = i.look.x - 0.3;
                    float core = exp(-d * d * 30.0);
                    float glow = exp(-d * d * (d < 0.0 ? 2.4 : 9.0));
                    a *= core * 0.9 + glow * 0.65;
                    tint = lerp(tint, float3(1.0, 1.0, 1.0), core * 0.3) * (1.0 + 0.25 * core);
                }
                else if (kind < 7.5)
                {
                    float2 uv = i.look.xy;
                    float r2 = dot(uv, uv);
                    float rays = exp(-abs(uv.x) * 9.0) * exp(-uv.y * uv.y * 5.0) + exp(-abs(uv.y) * 9.0) * exp(-uv.x * uv.x * 5.0);
                    a *= saturate((exp(-r2 * 7.0) + rays * 0.6) * saturate((1.0 - r2) * 3.0));
                }
                else
                {
                    // A streak, brightest at its head.
                    float side = i.look.y;
                    float along = saturate(i.look.x);
                    a *= exp(-side * side * 3.5) * (0.15 + 0.85 * along * along);
                    tint *= 1.0 + 0.5 * along * along;
                }

                return half4(XrToneMap(tint), saturate(a));
            }
            ENDCG
        }
    }
}
