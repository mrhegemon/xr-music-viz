// Flow Storm: a time-lapse of star trails. Silk strands, each a smooth comet of light, stream across the frame in
// ribbons and wind into three spiral vortices; out-of-focus lights, stars and a layered hot heart sit among them.
// One static mesh, one draw call: this shader works out where every vertex is from its seed and the clock, by pushing
// a point of a lane or of a spiral arm through three twirling vortices and a little sine turbulence. FlowStormVisual
// writes a few uniforms a frame and nothing per particle.
//
// A strand is a strip of quads: the vertex pairs sit on the path at f, f - a little, ... so the comet is one
// continuous curve with no beads. Its head (along = 0) is the newest end, its tail fades out.
//
// POSITION  x head phase (0..1), y along the strip (0 head .. 1 tail) or quad corner x, z side (-1/+1) or quad corner y
// COLOR     four random bytes (0..1); w is also the strand's "visible below this density" threshold
// TEXCOORD0 x kind, y laps per wrap, z lane (or arm turn, or ring / core layer number), w ribbon roll (rad)
//           kinds: 0 lane strand, 1..3 arm strand of that vortex, 4 hair strand, 10 bokeh disc, 11 glint (star),
//                  12 head glow of a strand, 13 core layer, 14 kick ring
// TEXCOORD1 x across offset (-1..1, in half widths), y thickness offset (-1..1), z bundle half width (m), w brightness
// TEXCOORD2 x trail length in path units (strips) or the path kind (sprites), y tone (0..1 along the palette),
//           z depth of the lane (m), w line width (strips) or diameter (sprites), in metres
Shader "XrMusicViz/FlowStorm"
{
    Properties
    {
    }
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            //FLOW-BEGIN (plain arithmetic only: tools3/stormsim.cpp compiles this region on the CPU for previews)
            #define FS_TAU 6.2831853
            #define FS_WRAP 600.0       // flow seconds before the whole storm repeats (FlowStormVisual.WrapSeconds)
            #define FS_WAVES 3
            #define FS_RAMP 8

            float4 _FsFlow;     // x flow phase (0..1 over one wrap), y flow seconds per second (the kick's surge included), z sparkle clock (0..10 s), w body: the mids, smoothed (0..1)
            float4 _FsSwirl;    // x swirl phase (0..1), y swirl strength (0..1), z turbulence (0..1), w density: strands whose random is above it are hidden
            float4 _FsMusic;    // x swell (0..1, smooth), y glow (0..1, quick kick), z twinkle (0..1, treble), w brightness level (about 0.6 .. 1.1)
            float4 _FsExtra;    // x surge (0..1, the kick's slow envelope), y hair (0..1: how many of the finest lines show), z mid pulse (0..1), w treble pulse (0..1)
            float4 _FsWave[FS_WAVES];   // kick rings: x radius (m), y strength, z one over the width (1/m), w seed
            float4 _FsRamp[FS_RAMP];    // the palette, linear, slow and dim first

            // The three vortices: centre, the two axes of their tilted plane, and the axis across it.
            #define FS_C1 float3(-0.66, -0.02, 0.05)
            #define FS_X1 float3(0.9906, 0.1278, -0.0484)
            #define FS_Y1 float3(-0.1041, 0.9352, 0.3386)
            #define FS_N1 float3(0.0885, -0.3304, 0.9397)
            #define FS_C2 float3(0.52, 0.38, 0.14)
            #define FS_X2 float3(0.9853, -0.1611, 0.0567)
            #define FS_Y2 float3(0.1385, 0.9479, 0.2868)
            #define FS_N2 float3(-0.1, -0.2747, 0.9563)
            #define FS_C3 float3(1.30, -0.34, -0.05)
            #define FS_X3 float3(0.992, 0.0975, -0.0805)
            #define FS_Y3 float3(-0.0694, 0.9519, 0.2984)
            #define FS_N3 float3(0.1057, -0.2904, 0.9511)

            #define FS_INV_H2 2.4       // the twirl fades along the axis over about 0.65 m
            #define FS_TW1_A 2.6        // twirl at the eye of vortex 1 (rad, signed), and 1 / sigma^2 (m^-2)
            #define FS_TW1_I 2.0
            #define FS_TW2_A -1.5
            #define FS_TW2_I 2.6
            #define FS_TW3_A 1.3
            #define FS_TW3_I 3.2
            #define FS_ARM_X 0.2        // how much of the other vortices' twirl an arm feels (none of its own)
            #define FS_R1 1.15          // outer radius of the arms of each vortex (m)
            #define FS_R2 0.85
            #define FS_R3 0.72
            #define FS_ARM_U 0.965      // the part of an arm's radius that is used up at the eye
            #define FS_PUSH 0.15        // how far the swell of a kick pushes the storm outward (fraction of the radius, at full swell)
            #define FS_SHOCK 0.12       // m: how far the front of a kick ring pushes the strands it passes, outward
            #define FS_LANE_X 3.1       // a lane runs from -x to +x
            #define FS_EYE_DIST 1.95    // metres from a viewer to the middle of the storm
            #define FS_SLOW 0.62        // m/s: lights faster than this start to fade (all are gone at +0.3)
            #define FS_FOC_MIN 0.42     // brightness far from the heart and the two eyes (1 at the heart)
            #define FS_FOC_I1 0.45      // how fast the light falls away from the heart (1 / m^2)
            #define FS_FOC_I2 1.6
            #define FS_FOC_W2 0.8
            #define FS_FOC_I3 2.0
            #define FS_FOC_W3 0.7
            #define FS_KEEP_MIN 0.55    // share of the strands that stay in the dim parts of the picture

            struct FsOut
            {
                float4 clip;
                float4 uv;      // xy: across or corner, z: profile mode (0 strand, 1 disc, 2 star, 3 head, 4 core, 5 ring), w: its parameter
                float4 tint;    // rgb: light, a: strength
                float4 info;    // for the preview tool: speed (m/s), distance to the eye (m), life, kind
            };

            float4 FsView(float3 p)
            {
                float3 w = mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
                return mul(UNITY_MATRIX_V, float4(w, 1.0));
            }

            float3 FsToneMap(float3 c)
            {
                float m = max(c.x, max(c.y, c.z));
                if (m <= 1.0) return c;
                return lerp(c / m, float3(1.0, 1.0, 1.0), saturate((m - 1.0) * 0.22));
            }

            // Rotates p about an axis through the centre by an angle that fades with distance: a swirl.
            float3 FsTwirl(float3 p, float3 centre, float3 axis, float invR2, float amp)
            {
                float3 d = p - centre;
                float h = dot(d, axis);
                float3 q = d - axis * h;
                float a = amp * exp(-dot(q, q) * invR2 - h * h * FS_INV_H2);
                return centre + axis * h + q * cos(a) + cross(axis, q) * sin(a);
            }

            // Twirl angle of a vortex: its own strength (signed: the sense of the spin), a slow tide, and what the mids add.
            float FsAmp(float basis, float tide, float rate, float shift, float phase, float strength)
            {
                float spin = basis < 0.0 ? -1.0 : 1.0;
                return basis * (0.8 + 0.4 * strength) + spin * tide * sin(FS_TAU * rate * phase + shift);
            }

            // The flow that bends everything. Lanes feel all three vortices; the arms of a vortex feel none of their own
            // twirl and only FS_ARM_X of the others, so a spiral stays a clean spiral.
            float3 FsWarp(float3 p, float phase, float strength, float own)
            {
                float armed = own > 0.5 ? FS_ARM_X : 1.0;
                float k1 = abs(own - 1.0) < 0.5 ? 0.0 : armed;
                float k2 = abs(own - 2.0) < 0.5 ? 0.0 : armed;
                float k3 = abs(own - 3.0) < 0.5 ? 0.0 : armed;
                if (k1 > 0.0) p = FsTwirl(p, FS_C1, FS_N1, FS_TW1_I, k1 * FsAmp(FS_TW1_A, 0.25, 3.0, 0.4, phase, strength));
                if (k2 > 0.0) p = FsTwirl(p, FS_C2, FS_N2, FS_TW2_I, k2 * FsAmp(FS_TW2_A, 0.22, 4.0, 2.1, phase, strength));
                if (k3 > 0.0) p = FsTwirl(p, FS_C3, FS_N3, FS_TW3_I, k3 * FsAmp(FS_TW3_A, 0.18, 5.0, 4.0, phase, strength));
                return p;
            }

            // One spiral arm of a vortex, from its rim (f = 0) into its eye (f = 1). A logarithmic spiral walked at a
            // constant speed: the radius falls linearly with f, the angle is -ln(1 - u) / b. The mids wind it tighter.
            float3 FsArm(float3 centre, float3 ax, float3 ay, float3 axis, float rOut, float spin, float turns,
                float f, float w1, float w2, float arm, float width, float strength)
            {
                float u = clamp(f, -0.25, 1.0) * FS_ARM_U;
                float b = 0.40 - 0.12 * strength;
                float r = rOut * (1.0 - u);
                float theta = FS_TAU * arm + spin * (-log(1.0 - u) / b + FS_TAU * turns);
                float rr = r + w1 * width * pow(r / rOut, 0.6);
                float up = w2 * 0.05 * (0.3 + r / rOut);
                return centre + ax * (rr * cos(theta)) + ay * (rr * sin(theta)) + axis * up;
            }

            // A lane of the streaming current: across the frame, swaying, fanning out and in; far lanes spread wider.
            float3 FsLane(float f, float w1, float w2, float lane, float roll, float width, float zc, float phase)
            {
                float x = lerp(-FS_LANE_X, FS_LANE_X, f);
                float spread = 2.5 + 0.5 * sin(1.35 * x + FS_TAU * 2.0 * phase + 1.1);
                float sway = 0.20 * sin(1.7 * x + FS_TAU * 3.0 * phase + 0.6) + 0.09 * sin(4.3 * x - FS_TAU * 5.0 * phase + 2.0);
                float z = zc + 0.10 * sin(2.1 * x + FS_TAU * 2.0 * phase + lane * 5.0);
                float y = sway + (lane - 0.5) * spread * (1.0 + 0.3 * max(z, 0.0));
                float cr = cos(roll);
                float sr = sin(roll);
                float across = w1 * width;
                float thick = w2 * 0.025;
                return float3(x, y + across * cr - thick * sr, z + across * sr + thick * cr);
            }

            // A few rotating sine waves that push the particles about: curl without the noise.
            float3 FsTurbulence(float3 p, float phase, float amount)
            {
                float a1 = FS_TAU * 3.0 * phase;
                float a2 = FS_TAU * 4.0 * phase;
                float a3 = FS_TAU * 5.0 * phase;
                float s1 = sin(6.3 * p.y + 4.1 * p.z + a1 + 0.4);
                float s2 = sin(5.2 * p.z - 7.4 * p.x - a2 + 2.2);
                float s3 = sin(8.6 * p.x + 5.9 * p.y + a3 + 4.3);
                return float3(s1 + 0.6 * s3, s2 - 0.5 * s1, s3 + 0.4 * s2) * amount;
            }

            // Where a point of a path is at this moment of the flow (storm space), before the kick's swell.
            float3 FsPlace(float kind, float f, float w1, float w2, float pa, float pb, float width, float zc,
                float phase, float swirlPhase, float strength, float turbulence)
            {
                float3 p;
                float own = floor(kind + 0.5);
                float fat = width * (0.85 + 0.5 * turbulence);
                if (own > 0.5 && own < 3.5)
                {
                    if (own < 1.5) p = FsArm(FS_C1, FS_X1, FS_Y1, FS_N1, FS_R1, 1.0, 8.0 * swirlPhase, f, w1, w2, pa, fat, strength);
                    else if (own < 2.5) p = FsArm(FS_C2, FS_X2, FS_Y2, FS_N2, FS_R2, -1.0, 9.0 * swirlPhase, f, w1, w2, pa, fat, strength);
                    else p = FsArm(FS_C3, FS_X3, FS_Y3, FS_N3, FS_R3, 1.0, 7.0 * swirlPhase, f, w1, w2, pa, fat, strength);
                }
                else
                {
                    p = FsLane(f, w1, w2, pa, pb, fat, zc, phase);
                    own = 0.0;
                }

                p = FsWarp(p, phase, strength, own);
                return p + FsTurbulence(p, phase, 0.012 + 0.03 * turbulence);
            }

            // 1 in the eye of a vortex, fading over about 0.3 m: the lights there burn hotter.
            float FsEye(float3 p)
            {
                float3 d1 = p - FS_C1;
                float3 d2 = p - FS_C2;
                float3 d3 = p - FS_C3;
                return max(exp(-dot(d1, d1) * 14.0), max(0.7 * exp(-dot(d2, d2) * 26.0), 0.6 * exp(-dot(d3, d3) * 32.0)));
            }

            // The storm fills the view of a viewer in front of it: fade by the angle from the middle, not by metres.
            float FsEdge(float3 p)
            {
                float d = FS_EYE_DIST + p.z;
                float tx = abs(p.x) / d;
                float ty = abs(p.y) / d;
                return (1.0 - smoothstep(1.05, 1.55, tx)) * (1.0 - smoothstep(0.66, 1.05, ty));
            }

            // 1 at the heart of the picture and a little less at its two eyes, falling to 0 in the far corners.
            float FsHero(float3 p)
            {
                float2 d1 = p.xy - FS_C1.xy;
                float2 d2 = p.xy - FS_C2.xy;
                float2 d3 = p.xy - FS_C3.xy;
                return max(exp(-dot(d1, d1) * FS_FOC_I1), max(FS_FOC_W2 * exp(-dot(d2, d2) * FS_FOC_I2), FS_FOC_W3 * exp(-dot(d3, d3) * FS_FOC_I3)));
            }

            // The kick pushes the storm outward in its own plane, never toward the viewer, and less at the rim.
            float2 FsPush(float2 xy)
            {
                float rim = 1.0 / (1.0 + 0.35 * dot(xy, xy));
                return xy * (FS_PUSH * _FsMusic.x * rim);
            }

            float3 FsRampColor(float t)
            {
                float x = saturate(t) * 7.0;
                float fl = floor(min(x, 6.999));
                int i = (int)fl;
                return lerp(_FsRamp[i].rgb, _FsRamp[i + 1].rgb, x - fl);
            }

            // Dim light on a dark ground looks pastel; push the colours apart so a strand reads as its own hue.
            float3 FsSaturate(float3 c)
            {
                return float3(pow(c.x, 1.8), pow(c.y, 1.8), pow(c.z, 1.8));
            }

            // Gain of the rings of the kick at a point: how close it is to the front of each ring.
            float FsWaveAt(float3 p)
            {
                float3 fromHeart = p - FS_C1;
                float heartDistance = length(fromHeart);
                float wave = 0.0;
                for (int k = 0; k < FS_WAVES; k++)
                {
                    float x = (heartDistance - _FsWave[k].x) * _FsWave[k].z;
                    wave += _FsWave[k].y * exp(-x * x);
                }
                return wave;
            }

            // The front of a ring pushes the strands it passes outward, in the plane of the picture: a shock in the silk.
            float2 FsShock(float3 p)
            {
                float2 d = p.xy - FS_C1.xy;
                float r = length(d);
                return d / max(r, 0.05) * (FS_SHOCK * FsWaveAt(p) * smoothstep(0.0, 0.35, r));
            }

            float FsPixelsPerMetre(float4 view)
            {
                float depthZ = max(-view.z, 0.01);
                return abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / depthZ;
            }

            float FsScale()
            {
                return length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
            }

            // Core: the hot heart of the first vortex, the sharp lights in the eyes of the other two, and their haze.
            // x diameter (m), y strength, z white mix, w sharpness of its gaussian
            float4 FsCoreInfo(float layer)
            {
                if (layer < 0.5) return float4(0.40, 1.30, 0.9, 5.0);
                if (layer < 1.5) return float4(1.05, 0.50, 0.35, 4.6);
                if (layer < 2.5) return float4(1.60, 0.13, 0.0, 3.75);
                if (layer < 3.5) return float4(0.26, 0.85, 0.55, 5.5);
                if (layer < 4.5) return float4(0.24, 0.80, 0.55, 5.5);
                if (layer < 5.5) return float4(0.80, 0.16, 0.0, 3.6);
                return float4(0.70, 0.15, 0.0, 3.6);
            }

            // Where on the palette each core layer sits.
            float FsCoreTone(float layer)
            {
                if (layer < 0.5) return 0.12;
                if (layer < 1.5) return 0.22;
                if (layer < 2.5) return 0.38;
                if (layer < 3.5) return 0.78;
                if (layer < 4.5) return 0.05;
                if (layer < 5.5) return 0.66;
                return 0.14;
            }

            FsOut FsZero()
            {
                FsOut o;
                o.clip = float4(0.0, 0.0, 0.0, 0.0);
                o.uv = float4(0.0, 0.0, 0.0, 0.0);
                o.tint = float4(0.0, 0.0, 0.0, 0.0);
                o.info = float4(0.0, 0.0, 0.0, 0.0);
                return o;
            }

            FsOut FsCoreVertex(float layer, float cx, float cy)
            {
                FsOut o = FsZero();
                float4 info = FsCoreInfo(layer);
                float3 centre = layer < 2.5 ? FS_C1 : ((layer < 3.5 || (layer > 4.5 && layer < 5.5)) ? FS_C2 : FS_C3);
                float glow = _FsMusic.y;
                float surge = _FsExtra.x;
                float body = _FsFlow.w;
                float level = _FsMusic.w;
                centre.xy += FsPush(centre.xy);

                float4 view = FsView(centre);
                float dist = length(view.xyz);
                float diameter = info.x * (1.0 + 0.30 * glow + 0.08 * body + 0.18 * _FsMusic.x);
                float scale = FsScale();
                float halfSize = max(0.5 * diameter * scale, 2.0 / max(FsPixelsPerMetre(view), 0.000001));
                float3 hot = lerp(FsRampColor(FsCoreTone(layer)), float3(1.0, 1.0, 1.0), info.z);
                float gain = info.y * (0.55 + 1.0 * glow + 0.35 * body + 0.3 * surge) * level * smoothstep(1.3, 1.7, dist);
                view.xy += float2(cx, cy) * halfSize;
                o.clip = mul(UNITY_MATRIX_P, view);
                o.uv = float4(cx, cy, 4.0, info.w);
                o.tint = float4(hot, saturate(gain));
                o.info = float4(0.0, dist, 1.0, 13.0);
                return o;
            }

            FsOut FsRingVertex(float k, float along, float side)
            {
                FsOut o = FsZero();
                float4 w = _FsWave[(int)(k + 0.5)];
                if (w.y < 0.01) return o;
                float ang = FS_TAU * along;
                float radius = w.x * (1.0 + 0.05 * sin(3.0 * ang + 2.0 * w.x + w.w) + 0.03 * sin(5.0 * ang - 3.0 * w.x + 1.0 + w.w));
                float3 p = FS_C1 + FS_X1 * (radius * cos(ang)) + FS_Y1 * (radius * sin(ang));
                float4 view = FsView(p);
                float4 viewC = FsView(FS_C1);
                float dist = length(view.xyz);
                float2 sP = view.xy / max(-view.z, 0.01);
                float2 sC = viewC.xy / max(-viewC.z, 0.01);
                float2 dS = sP - sC;
                float dl = length(dS);
                float2 radial = dl > 0.000001 ? dS / dl : float2(1.0, 0.0);
                float scale = FsScale();
                float widthM = 0.035 + 0.04 * radius;
                float halfW = max(0.5 * widthM * scale, 1.3 / max(FsPixelsPerMetre(view), 0.000001));
                float shrink = saturate(0.5 * widthM * scale * FsPixelsPerMetre(view) / 1.3);
                // the front is a silk line of light that breaks into arcs, not a perfect circle
                float lobes = 0.55 + 0.45 * sin(2.0 * ang + 2.5 * w.x + w.w) * sin(3.0 * ang - 1.7 * w.x + 0.7 * w.w + 1.0);
                float fade = FsEdge(p) * smoothstep(1.3, 1.7, dist) * (1.0 - smoothstep(1.7, 3.0, radius));
                float gain = w.y * 2.6 * _FsMusic.w * fade * lerp(0.35, 1.0, lobes) * lerp(0.6, 1.0, shrink);
                float3 colour = lerp(FsSaturate(FsRampColor(0.08)), float3(1.0, 0.93, 0.8), 0.35);
                view.xy += radial * (side * halfW);
                o.clip = mul(UNITY_MATRIX_P, view);
                o.uv = float4(0.0, side, 5.0, 0.0);
                o.tint = float4(colour, saturate(gain));
                o.info = float4(0.0, dist, fade, 14.0);
                return o;
            }

            FsOut FlowVertex(float3 pos, float4 a0, float4 a1, float4 a2, float4 a3)
            {
                float f0 = pos.x;
                float cx = pos.y;
                float cy = pos.z;
                float kind = a0.x;
                if (kind > 13.5) return FsRingVertex(a0.z, cx, cy);
                if (kind > 12.5) return FsCoreVertex(a0.z, cx, cy);

                FsOut o = FsZero();
                float laps = a0.y;
                float pa = a0.z;
                float pb = a0.w;
                float w1 = a1.x;
                float w2 = a1.y;
                float width = a1.z;
                float bright = a1.w;
                float tone = a2.y;
                float zc = a2.z;
                float size = a2.w;
                float4 rnd = a3;

                float phase = _FsFlow.x;
                float rate = _FsFlow.y;
                float body = _FsFlow.w;
                float swirlPhase = _FsSwirl.x;
                float strength = _FsSwirl.y;
                float turbulence = _FsSwirl.z;
                float density = _FsSwirl.w;
                float glow = _FsMusic.y;
                float twinkle = _FsMusic.z;
                float level = _FsMusic.w;
                float surge = _FsExtra.x;
                float hairLevel = _FsExtra.y;
                float midPulse = _FsExtra.z;
                float treblePulse = _FsExtra.w;

                bool strip = kind < 4.5;
                bool hair = kind > 3.5 && kind < 4.5;
                float pathKind = strip ? kind : (kind > 11.5 ? a2.x : 0.0);
                bool arm = pathKind > 0.5 && pathKind < 3.5;

                // Where this strand's head is on its path, and which of its parts exist at this moment.
                float tauA = strip ? cx : 0.0;
                float fHead = frac(f0 + laps * phase);
                float f = fHead - (strip ? a2.x * pow(tauA, 1.3) : 0.0);
                float gate = arm ? 1.0 - smoothstep(0.93, 0.997, fHead) : 1.0 - smoothstep(0.88, 0.99, fHead);
                float seedOn = hair ? 1.0 - smoothstep(hairLevel, hairLevel + 0.1, rnd.w) : 1.0 - smoothstep(density, density + 0.08, rnd.w);
                // stars show up with the treble: the more treble, the more of them
                float glint = kind > 10.5 && kind < 11.5 ? 1.0 : 0.0;
                float glintOn = 1.0 - smoothstep(0.08 + 0.92 * twinkle, 0.2 + 0.92 * twinkle, rnd.w);
                gate *= lerp(seedOn, glintOn, glint);
                // Every vertex of a strand (or sprite) has the same gate, so a hidden one is hidden whole: no triangle is
                // ever half dead. The tail beyond the start of the path only fades (vertexEnv), at the path's start.
                if (gate < 0.003) return o;
                float vertexEnv = arm ? smoothstep(0.0, 0.1, f) : smoothstep(0.0, 0.06, f);
                float life = gate * vertexEnv;

                float dF = arm ? 0.010 : 0.004;
                float fp = max(f, 0.0);
                float3 place = FsPlace(pathKind, fp, w1, w2, pa, pb, width, zc, phase, swirlPhase, strength, turbulence);
                float3 before = FsPlace(pathKind, fp - dF, w1, w2, pa, pb, width, zc, phase, swirlPhase, strength, turbulence);
                float speed = length(place - before) / dF * laps * rate / FS_WRAP;

                place.xy += FsPush(place.xy) + FsShock(place);
                before.xy += FsPush(before.xy) + FsShock(before);

                float edge = FsEdge(place);
                float eye = FsEye(place);
                float hero = FsHero(place);
                float focus = lerp(FS_FOC_MIN, 1.0, hero);
                // away from the heart the ribbons thin out: strands with a high random drop out first
                float keepBelow = density * lerp(FS_KEEP_MIN, 1.0, hero);
                float thinned = (strip && !hair) || kind > 11.5 ? 1.0 - smoothstep(keepBelow, keepBelow + 0.1, rnd.w) : 1.0;
                life *= thinned;
                float depth01 = saturate((place.z + 0.4) / 1.5);     // 0 in front, 1 at the back
                float wave = FsWaveAt(place);
                float heat = saturate((speed - 0.04) / 0.30 + 0.5 * eye);
                float4 view = FsView(place);
                float4 viewB = FsView(before);
                float dist = length(view.xyz);
                float scale = FsScale();
                float pixelsPerMetre = FsPixelsPerMetre(view);
                float depthZ = max(-view.z, 0.01);

                float nearFade = smoothstep(1.3, 1.7, dist);         // nothing nearer than 1.3 m to an eye
                float slow = 1.0 - smoothstep(FS_SLOW, FS_SLOW + 0.3, speed);
                // out of focus: wider and softer, quicker in front of the plane of focus than behind it
                float blur = max(smoothstep(0.1, 0.9, place.z - 0.05), smoothstep(0.1, 0.45, 0.05 - place.z));

                // Colour: the strand's own place on the palette, hotter with speed and in the eyes, cooler far away.
                float tt = saturate(tone + 0.18 * heat + 0.12 * (depth01 - 0.4) + 0.06 * (rnd.x - 0.5) - 0.1 * body - 0.05 * midPulse + 0.1 * tauA);
                float3 colour = FsRampColor(tt);
                colour = FsSaturate(colour);
                // a comet is whitest at its head and drifts toward the cool end of the palette along its tail
                colour = lerp(colour, float3(1.0, 0.93, 0.85), saturate(0.10 * heat * heat + 0.2 * wave + 0.2 * exp(-tauA * 10.0)));

                float gain;
                float halfSize;
                float2 corner;
                float mode;
                float modeParam = 0.0;
                if (strip)
                {
                    float taper = 1.0 - 0.5 * pow(tauA, 0.7);
                    float widthM = size * taper * (1.0 + 1.6 * blur) * (1.0 + 0.35 * body + 0.25 * midPulse) * (1.0 + 0.45 * saturate(wave));
                    // brightest just behind the head, fading to the tail
                    float lengthFade = (1.0 - exp(-tauA * 28.0)) * exp(-1.7 * tauA);
                    gain = 0.6 * bright * life * lengthFade * level;
                    gain *= (0.85 + 0.35 * heat) * lerp(1.25, 0.65, depth01) / (1.0 + 0.9 * blur);
                    gain *= 1.0 + 0.2 * glow + 0.12 * surge + 2.0 * wave + 0.25 * body + 0.25 * midPulse;
                    gain *= (1.0 + 0.15 * eye) * focus;
                    halfSize = 0.5 * widthM * scale;
                    corner = float2(0.0, cy);
                    mode = 0.0;
                    // a hot, narrow core in the strands that are in focus: about two in five, more in the eyes and on a kick
                    float hot = step(0.6, frac(rnd.x * 5.31 + rnd.y * 2.17));
                    modeParam = saturate((0.28 * hot + 0.15 * heat + 0.25 * eye + 0.4 * saturate(wave) + 0.2 * glow * hot) * (1.0 - blur));
                    if (hair)
                    {
                        gain *= (0.8 + 1.0 * hairLevel) * (1.0 + 0.8 * treblePulse);
                        modeParam = 0.7 * (1.0 - blur);
                    }
                }
                else
                {
                    float diameter = size;
                    gain = bright * life * level;
                    mode = 3.0;
                    if (kind < 10.5)
                    {
                        // an out-of-focus light: a soft edged disc, lit a little more at the rim; the quad is wider than the disc
                        gain *= 0.8 * (0.75 + 0.4 * body + 0.7 * glow + 0.3 * surge + 0.3 * treblePulse) / (1.0 + 1.3 * blur);
                        diameter *= (1.0 + 0.12 * glow + 0.08 * body) * 1.28;
                        mode = 1.0;
                        colour = lerp(colour, float3(1.0, 0.96, 0.92), 0.22);   // a lit disc, never a dark navy button
                    }
                    else if (kind < 11.5)
                    {
                        // a star: rises and falls on its own slow sine (under 2.5 Hz), a cross of light when it is bright
                        float rate10 = 8.0 + floor(15.0 * frac(rnd.y * 7.31));
                        float swing = 0.5 + 0.5 * sin(FS_TAU * (rate10 * _FsFlow.z * 0.1 + frac(rnd.z * 13.7)));
                        swing *= swing;
                        float lit = 0.18 + 0.82 * swing;
                        gain *= (0.4 + 0.9 * twinkle) * lit * 1.6 * (1.0 + 0.6 * treblePulse);
                        diameter *= (0.7 + 1.7 * twinkle * swing) * (1.0 + 0.5 * treblePulse);
                        mode = 2.0;
                        modeParam = saturate(0.25 + 0.9 * twinkle * swing);
                        colour = lerp(colour, float3(1.0, 1.0, 1.0), 0.55);
                    }
                    else
                    {
                        // the lit head of a strand; the treble makes it glint
                        gain *= 0.6 * (1.0 + 0.5 * glow + 2.0 * wave) * lerp(1.25, 0.65, depth01) / (1.0 + 0.6 * blur) * focus;
                        diameter *= (1.0 + 0.8 * blur) * (1.0 + 0.2 * glow) * (1.0 + 0.6 * treblePulse * rnd.z);
                        modeParam = saturate(1.1 * treblePulse * rnd.z * (1.0 - blur));
                        colour = lerp(colour, float3(1.0, 0.97, 0.92), 0.4);
                    }

                    halfSize = 0.5 * diameter * scale;
                    corner = float2(cx, cy);
                }

                gain *= nearFade * slow * edge;
                float minHalf = (strip ? 1.0 : 1.4) / max(pixelsPerMetre, 0.000001);
                float shrink = saturate(halfSize / minHalf);
                halfSize = max(halfSize, minHalf);
                gain *= shrink * sqrt(shrink);

                if (strip)
                {
                    float2 sA = view.xy / depthZ;
                    float2 sB = viewB.xy / max(-viewB.z, 0.01);
                    float2 dS = sA - sB;
                    float dl = length(dS);
                    float2 dir = dl > 0.000001 ? dS / dl : float2(1.0, 0.0);
                    view.xy += float2(-dir.y, dir.x) * (cy * halfSize);
                }
                else
                {
                    view.xy += corner * halfSize;
                }

                o.clip = mul(UNITY_MATRIX_P, view);
                o.uv = float4(corner, mode, modeParam);
                o.tint = float4(colour, saturate(gain));
                o.info = float4(speed, dist, life, kind);
                return o;
            }

            // What a light looks like across a strand or inside a sprite; returns light (rgb) and strength (a).
            float4 FsFragment(float4 uv, float4 tint)
            {
                float mode = uv.z;
                float r2 = dot(uv.xy, uv.xy);
                float p;
                float3 col = tint.rgb;
                if (mode < 0.5)
                {
                    // a strand: a coloured body with a narrow hot core (uv.w says how hot)
                    float a2 = uv.y * uv.y;
                    float body = exp(-a2 * 3.4) * saturate(1.0 - a2 * a2);
                    float core = exp(-a2 * 20.0) * uv.w;
                    p = body + core * 0.45;
                    col = lerp(col, float3(1.0, 0.96, 0.9), saturate(core * 1.1));
                }
                else if (mode < 1.5)
                {
                    // an out-of-focus light: a soft edged disc, a little brighter at the rim, a faint haze about it
                    float rr = sqrt(r2) * 1.28;
                    float edge = 1.0 - smoothstep(0.84, 1.0, rr);
                    float rim = smoothstep(0.45, 0.96, rr);
                    p = (0.30 + 0.45 * rim) * edge + 0.18 * exp(-rr * rr * 6.0) + 0.08 * exp(-(rr - 1.0) * (rr - 1.0) * 28.0);
                    p *= saturate(1.0 - r2);
                }
                else if (mode < 2.5)
                {
                    // a star: a hot point, a soft glow, and a cross of fine spikes (and fainter diagonals) that grow with uv.w
                    float rim = saturate(1.0 - r2);
                    float ax = abs(uv.x);
                    float ay = abs(uv.y);
                    float spike = exp(-ax * 4.0 - ay * 34.0) + exp(-ay * 4.0 - ax * 34.0);
                    float du = abs(uv.x + uv.y) * 0.7071;
                    float dv = abs(uv.x - uv.y) * 0.7071;
                    float diag = exp(-du * 5.0 - dv * 40.0) + exp(-dv * 5.0 - du * 40.0);
                    p = (exp(-r2 * 14.0) * 1.0 + exp(-r2 * 3.5) * 0.22 + uv.w * (0.95 * spike + 0.4 * diag)) * rim;
                }
                else if (mode < 3.5)
                {
                    // the head of a strand: a soft glow, with a fine cross when the treble hits
                    float rim = saturate(1.0 - r2);
                    float spike = exp(-abs(uv.x) * 5.0 - abs(uv.y) * 40.0) + exp(-abs(uv.y) * 5.0 - abs(uv.x) * 40.0);
                    p = (exp(-r2 * 3.4) * 0.8 + exp(-r2 * 16.0) * 0.5 + uv.w * 0.9 * spike) * rim;
                }
                else if (mode < 4.5)
                {
                    float rim = saturate(1.0 - r2);
                    p = exp(-r2 * uv.w) * rim * rim;
                }
                else
                {
                    // the front of a kick ring: a hot thin line in a coloured body
                    float a2 = uv.y * uv.y;
                    float core = exp(-a2 * 14.0);
                    p = (exp(-a2 * 2.6) * 0.7 + core * 0.6) * saturate(1.0 - a2 * a2);
                    col = lerp(col, float3(1.0, 0.95, 0.88), core * 0.6);
                }

                float3 light = FsToneMap(col * (1.0 + p * 0.4));
                return float4(light, saturate(tint.a * p));
            }
            //FLOW-END

            struct appdata
            {
                float4 vertex : POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                half4 tint : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                FsOut r = FlowVertex(v.vertex.xyz, v.uv0, v.uv1, v.uv2, v.color);
                o.pos = r.clip;
                o.uv = r.uv;
                o.tint = half4(r.tint);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                return half4(FsFragment(i.uv, i.tint));
            }
            ENDCG
        }
    }
}
