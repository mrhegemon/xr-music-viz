// Laser Hall: three fans of twelve laser beams, the hot dots where they land, the haze the beams are seen in, the
// flares where beams from different fans cross, the dust and pearls of light that travel along the beams, faint gobo
// rings on an implied back wall, a pool of light on the floor and the glare at each emitter, all in one static mesh
// whose vertices only say what each piece is. Where a beam points, how long and bright it is, which crossings are lit
// and how the rings and dust move is worked out here from the few dozen numbers the visual sends each frame (_Beam,
// _Hub, _Plane, _Ring, _Mood), so the CPU never touches a vertex.
// A beam is one strip that is opened across the screen in the vertex shader (perpendicular to the beam as it lies on
// the screen, so it is the same thin line in the middle of a wide view and at its edge). Its width follows the
// distance (a beam is a little wider near the viewer) between a floor and a ceiling in screen terms, so far beams stay
// fine lines of light and near ones never turn into slabs. The profile is a very thin near white core in a saturated
// halo, and the beams dim a little with distance. Beams are cut at the near plane and fade out before they come
// closer than about a metre of the viewer.
// Between its beams each fan holds a faint wedge of haze, thickest at the emitter and around each beam; the mids lift
// it and it thins out as the viewer comes close to the plane of the fan, so it never fills a headset view with a wash.
// Where two beams of different fans pass close to each other a flare opens at the crossing; the vertex shader finds
// the closest approach of every pair of rays itself, so the lattice of flares follows the beams as they swing.
// Light is additive with coverage kept in alpha, so it still reads over passthrough.
//
// Per vertex (the position is unused and is zero):
//   uv0  (x, y, kind, id)  a beam strip: x is the side (-1, 1) and y the end (0 at the emitter, 1 at the far end);
//                          a sprite: x, y is its corner; a haze corner: x is 0 at the emitter and 1 at a beam end, y is
//                          0 for a beam and -1 or 1 for the invisible edge beam beyond the first or last. id is the beam
//                          (the emitter for a glare, the ring for a wall dot)
//   uv1  (seed, speed, gate, size) of a dust mote; (second beam) of a crossing flare; (angle share) of a wall dot;
//        (second barycentric, edge mode) of a haze corner
// Kinds: 0 beam strip, 1 hot dot where a beam lands, 2 dust mote, 3 glare at an emitter, 4 haze wedge, 5 crossing
// flare, 6 dot of a wall ring, 7 pool of light on the floor.
Shader "XrMusicViz/LaserHall"
{
    SubShader
    {
        Tags { "Queue"="Transparent+11" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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

            // Must match LaserHallVisual.
            #define PER_HUB 12.0
            #define NEAR_CUT 0.3

            // Metres of the viewer's head that a beam may not come closer than, and where it starts to fade.
            #define CLEAR_NEAR 1.2
            #define CLEAR_FAR 2.1

            // The beam: world half width of its glow in metres, the screen limits it is held between (as a share of
            // half the screen height, so the lines look the same at any resolution), how hot the core is, and how
            // much the beam dims between FOG_NEAR and FOG_FAR metres from the viewer.
            #define STRIP_HALF 0.17
            #define STRIP_MIN 0.016
            #define STRIP_MAX 0.052
            #define CORE_GAIN 1.7
            #define FOG_NEAR 5.5
            #define FOG_FAR 12.0
            #define FOG_AMOUNT 0.6
            #define PEARL_WIDTH 0.06

            // World size in metres and screen limits of the round pieces.
            #define TIP_SIZE 0.05
            #define TIP_MIN 0.006
            #define TIP_MAX 0.020
            #define MOTE_BASE 0.03
            #define MOTE_SPREAD 0.03
            #define MOTE_MIN 0.0035
            #define MOTE_MAX 0.010
            #define WALL_DOT 0.06
            #define WALL_DOT_MIN 0.004
            #define WALL_DOT_MAX 0.011
            #define WALL_GAIN 0.38
            #define GLARE_SIZE 0.46
            #define GLARE_MIN 0.030
            #define GLARE_MAX 0.095
            #define CROSS_RADIUS 0.22
            #define CROSS_MIN 0.010
            #define CROSS_MAX 0.032
            #define CROSS_TOL 0.42
            #define CROSS_GAIN 1.0

            // The haze: how bright it is, how much the mids add, and the distance in metres from the plane of a fan
            // inside which the viewer starts to lose it (gone at WEDGE_NEAR). The wedge ends at WEDGE_REACH of a beam.
            #define WEDGE_GAIN 2.8
            #define WEDGE_REACH 0.95
            #define WEDGE_NEAR 1.8
            #define WEDGE_FAR 3.2

            // The implied back wall the rings are thrown on, and the pool of light on the floor, in the visual's own space.
            #define WALL_Y 0.6
            #define WALL_Z 3.4
            #define WASH_Y -3.5
            #define WASH_CX 0.0
            #define WASH_CZ 0.4
            #define WASH_RX 5.0
            #define WASH_RZ 2.6
            #define WASH_GAIN 0.22

            float4 _Beam[108]; // per beam: (direction xyz, length), (colour rgb in linear light, strength), (hot dot strength, pearl 0..1, 0, 0)
            float4 _Hub[3];    // per emitter: (position xyz, glare strength)
            float4 _Plane[3];  // per emitter: (normal of the plane its fan opens in, xyz)
            float4 _Ring[6];   // per wall ring: (radius, strength, turn in radians, 0)
            float4 _Mood;      // x: dust clock 0..1, y: treble 0..1, z: kick 0..1, w: quiet 0..1
            float4 _Mood2;     // x: mid 0..1

            struct appdata
            {
                float4 vertex : POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : TEXCOORD0; // rgb: tint (linear), a: strength
                float4 shape : TEXCOORD1; // xy: across and along a strip, the corner of a sprite, or the haze position; z: kind; w: see each kind
                float4 aux : TEXCOORD2;   // a strip: clip w (turns shape.x, across times w, back into a plain screen-linear across), the pearl and where it is
                UNITY_VERTEX_OUTPUT_STEREO
            };

            struct BeamData
            {
                float3 head;   // the emitter, in the world
                float3 dirW;   // the way the beam points, in the world
                float len;     // its length in metres
                float4 cl;     // colour and strength
                float4 el;     // hot dot strength and pearl
                float clear;   // 0..1: how far it keeps from the viewer's head
            };

            float Hash(float n)
            {
                return frac(sin(n * 12.9898 + 4.1414) * 43758.5453);
            }

            float Peak(float3 c)
            {
                return max(c.r, max(c.g, c.b));
            }

            // Distance in front of the camera, in metres (negative behind it).
            float DepthOf(float3 world)
            {
                return -mul(UNITY_MATRIX_V, float4(world, 1.0)).z;
            }

            // 0 where a beam passes closer than CLEAR_NEAR to the viewer, 1 beyond CLEAR_FAR.
            float Clearance(float3 start, float3 dirW, float lenW, float3 cam)
            {
                float reach = clamp(dot(cam - start, dirW), 0.0, lenW);
                return smoothstep(CLEAR_NEAR, CLEAR_FAR, length(start + dirW * reach - cam));
            }

            float3 HubWorld(int hub)
            {
                return mul(unity_ObjectToWorld, float4(_Hub[hub].xyz, 1.0)).xyz;
            }

            // The colour of an emitter: the middle beam of its fan.
            float3 HubTint(int hub)
            {
                return _Beam[(hub * 12 + 6) * 3 + 1].rgb;
            }

            BeamData GetBeam(int id, float scale, float3 cam)
            {
                BeamData bm;
                int hub = (int)floor((id + 0.5) / PER_HUB);
                float4 dl = _Beam[id * 3];
                bm.cl = _Beam[id * 3 + 1];
                bm.el = _Beam[id * 3 + 2];
                bm.head = HubWorld(hub);
                bm.dirW = normalize(mul((float3x3)unity_ObjectToWorld, dl.xyz));
                bm.len = dl.w * scale;
                bm.clear = Clearance(bm.head, bm.dirW, bm.len, cam);
                return bm;
            }

            // The screen-plane axes of a sprite: along the way a line in the world points on the screen.
            void SpriteAxes(float3 worldDir, out float2 axisA, out float2 axisB)
            {
                float2 onScreen = mul((float3x3)UNITY_MATRIX_V, worldDir).xy;
                float l = length(onScreen);
                axisA = l > 1e-3 ? onScreen / l : float2(1.0, 0.0);
                axisB = float2(-axisA.y, axisA.x);
            }

            // A corner of a round sprite of the given world radius around a view space point, its size held between a
            // floor and a ceiling in screen terms. The quad reaches extent times the radius of the bright part.
            float4 SpriteClip(float3 pv, float2 corner, float worldRadius, float minSize, float maxSize, float extent, float p11)
            {
                float sc = p11 / -pv.z;
                float radius = clamp(worldRadius * sc, minSize, maxSize) / sc;
                pv.xy += corner * (radius * extent);
                return mul(UNITY_MATRIX_P, float4(pv, 1.0));
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Hidden unless a branch below places it: every corner of a hidden piece lands on one point.
                o.pos = float4(0.0, 0.0, 0.0, 1.0);

                int kind = (int)(v.uv0.z + 0.5);
                int id = (int)(v.uv0.w + 0.5);
                float scale = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float p11 = abs(UNITY_MATRIX_P[1][1]);
                float3 cam = _WorldSpaceCameraPos;

                if (kind == 3)
                {
                    // The glare at an emitter: a hot point, a soft glow and a thin flare along the horizon.
                    float3 centre = HubWorld(id);
                    float3 pv = mul(UNITY_MATRIX_V, float4(centre, 1.0)).xyz;
                    if (pv.z < -NEAR_CUT)
                    {
                        float sc = p11 / -pv.z;
                        float radius = clamp(GLARE_SIZE * scale * sc, GLARE_MIN, GLARE_MAX) / sc;
                        float2 axisA;
                        float2 axisB;
                        SpriteAxes(float3(1.0, 0.0, 0.0), axisA, axisB);
                        pv.xy += (axisA * v.uv0.x + axisB * v.uv0.y) * (radius * 3.2);
                        o.pos = mul(UNITY_MATRIX_P, float4(pv, 1.0));
                        o.color = float4(HubTint(id), _Hub[id].w * smoothstep(CLEAR_NEAR, CLEAR_FAR, length(centre - cam)));
                        o.shape = float4(v.uv0.xy, 3.0, 0.0);
                    }
                }
                else if (kind == 4)
                {
                    // The haze of a fan: a triangle from the emitter to the ends of two neighbouring beams. Beyond the
                    // first and last beam the wedge runs on to an invisible edge beam, so it fades out there. Colour and
                    // strength are given at the three corners and the hardware blends them across the triangle.
                    float wing = v.uv0.y;
                    int fan = (int)floor((id + 0.5) / PER_HUB);
                    float3 headA = HubWorld(fan);
                    float3 corner = headA;
                    float4 ink = float4(HubTint(fan), 0.0);
                    if (v.uv0.x < 0.5)
                    {
                        float sum = 0.0;
                        for (int k = 0; k < 12; k++) sum += _Beam[(fan * 12 + k) * 3 + 1].w;
                        ink.w = sum * (1.0 / 12.0);
                    }
                    else
                    {
                        float4 dl = _Beam[id * 3];
                        float4 cl = _Beam[id * 3 + 1];
                        float3 d = dl.xyz;
                        float tailLight = cl.w;
                        if (wing != 0.0)
                        {
                            int neighbour = wing < 0.0 ? id + 1 : id - 1;
                            d = normalize(2.0 * d - _Beam[neighbour * 3].xyz);
                            tailLight = 0.0;
                        }

                        float3 dirW = normalize(mul((float3x3)unity_ObjectToWorld, d));
                        float lenW = dl.w * scale * WEDGE_REACH;
                        corner = headA + dirW * lenW;
                        ink = float4(cl.rgb, tailLight * Clearance(headA, dirW, lenW, cam));
                    }

                    // The haze is thin from close to the plane of its fan, where it would be a flat wash across the view:
                    // it is only drawn once the viewer is some way off the plane, and the mids lift it.
                    float3 planeN = normalize(mul((float3x3)unity_ObjectToWorld, _Plane[fan].xyz));
                    float away = smoothstep(WEDGE_NEAR, WEDGE_FAR, abs(dot(cam - headA, planeN)));
                    float gain = WEDGE_GAIN * (0.55 + 0.9 * _Mood2.x) * away;
                    if (gain > 0.002)
                    {
                        o.pos = mul(UNITY_MATRIX_VP, float4(corner, 1.0));
                        o.color = float4(ink.rgb, ink.w * gain);
                        o.shape = float4(v.uv0.x, v.uv1.x, 4.0, v.uv1.y);
                    }
                }
                else if (kind == 5)
                {
                    // Where two beams of different fans pass close to each other: the closest approach of the two rays.
                    int idB = (int)(v.uv1.x + 0.5);
                    BeamData ba = GetBeam(id, scale, cam);
                    BeamData bb = GetBeam(idB, scale, cam);
                    float3 w0 = ba.head - bb.head;
                    float cosAB = dot(ba.dirW, bb.dirW);
                    float dA = dot(ba.dirW, w0);
                    float dB = dot(bb.dirW, w0);
                    float den = 1.0 - cosAB * cosAB;
                    if (den > 0.02)
                    {
                        float t1 = (cosAB * dB - dA) / den;
                        float t2 = (dB - cosAB * dA) / den;
                        float3 c1 = ba.head + ba.dirW * t1;
                        float3 c2 = bb.head + bb.dirW * t2;
                        float gap = length(c1 - c2);
                        float tol = CROSS_TOL * scale;
                        float f1 = t1 / max(ba.len, 1e-3);
                        float f2 = t2 / max(bb.len, 1e-3);
                        if (t1 > 0.4 * scale && t2 > 0.4 * scale && f1 < 0.92 && f2 < 0.92 && gap < tol)
                        {
                            float prox = 1.0 - gap / tol;
                            prox *= prox;
                            float e1 = smoothstep(0.0, 0.15, f1) * (1.0 - smoothstep(0.6, 0.95, f1));
                            float e2 = smoothstep(0.0, 0.15, f2) * (1.0 - smoothstep(0.6, 0.95, f2));
                            float inten = prox * sqrt(min(ba.cl.w, 1.2) * min(bb.cl.w, 1.2) * e1 * e2 * ba.clear * bb.clear) * (0.35 + 0.9 * _Mood2.x) * CROSS_GAIN;
                            float3 pv = mul(UNITY_MATRIX_V, float4(0.5 * (c1 + c2), 1.0)).xyz;
                            if (inten > 0.03 && pv.z < -NEAR_CUT)
                            {
                                float3 col = 0.5 * (ba.cl.rgb + bb.cl.rgb);
                                col /= max(Peak(col), 1e-3);
                                o.pos = SpriteClip(pv, v.uv0.xy, CROSS_RADIUS * scale, CROSS_MIN, CROSS_MAX, 6.0, p11);
                                o.color = float4(col, inten);
                                o.shape = float4(v.uv0.xy, 5.0, 0.0);
                            }
                        }
                    }
                }
                else if (kind == 6)
                {
                    // One dot of a ring thrown on the back wall. A kick sends a ring out from the middle of the wall, it
                    // grows and thins out as it goes; its colour runs from one low emitter to the other.
                    float4 ring = _Ring[id];
                    if (ring.y > 0.01)
                    {
                        float turn = 6.2831853 * v.uv1.x + ring.z;
                        float sa = sin(turn);
                        float ca = cos(turn);
                        float3 local = float3(ca * ring.x, WALL_Y + sa * ring.x * 0.85, WALL_Z);
                        float3 centre = mul(unity_ObjectToWorld, float4(local, 1.0)).xyz;
                        float3 pv = mul(UNITY_MATRIX_V, float4(centre, 1.0)).xyz;
                        if (pv.z < -NEAR_CUT)
                        {
                            float3 col = lerp(HubTint(0), HubTint(1), 0.5 + 0.5 * ca);
                            col = col * 0.7 + HubTint(2) * (0.3 * (0.5 + 0.5 * sa));
                            col /= max(Peak(col), 1e-3);
                            o.pos = SpriteClip(pv, v.uv0.xy, WALL_DOT * scale, WALL_DOT_MIN, WALL_DOT_MAX, 3.5, p11);
                            o.color = float4(col, ring.y * WALL_GAIN);
                            o.shape = float4(v.uv0.xy, 6.0, 0.0);
                        }
                    }
                }
                else if (kind == 7)
                {
                    // The pool of light the beams throw on the floor: a soft ellipse on a horizontal plane, in the
                    // colours of the two low emitters, swelling with the kick and the mids.
                    float3 local = float3(WASH_CX + v.uv0.x * WASH_RX, WASH_Y, WASH_CZ + v.uv0.y * WASH_RZ);
                    float3 world = mul(unity_ObjectToWorld, float4(local, 1.0)).xyz;
                    float3 col = lerp(HubTint(0), HubTint(1), 0.5 + 0.5 * v.uv0.x) * 0.8 + HubTint(2) * 0.25;
                    col /= max(Peak(col), 1e-3);
                    o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                    o.color = float4(col, WASH_GAIN * (0.5 + 0.8 * _Mood.z + 0.5 * _Mood2.x));
                    o.shape = float4(v.uv0.xy, 7.0, 0.0);
                }
                else
                {
                    BeamData bm = GetBeam(id, scale, cam);
                    float3 tailB = bm.head + bm.dirW * bm.len;

                    // A beam that passes close to the viewer fades out whole, so nothing ever sweeps past the head.
                    float strength = bm.cl.w * bm.clear;

                    if (strength > 0.002)
                    {
                        if (kind == 0)
                        {
                            // The strip, cut where it would cross the near plane, opened across the screen: each corner
                            // moves sideways in clip space, square to the way the beam lies on the screen, by a width
                            // in screen terms. A beam far off to the side of a wide view stays as thin as one in the middle.
                            float zA = DepthOf(bm.head);
                            float zB = DepthOf(tailB);
                            if (max(zA, zB) > NEAR_CUT)
                            {
                                float cutAt = (NEAR_CUT - zA) / (zB - zA);
                                float t0 = zA < NEAR_CUT ? cutAt : 0.0;
                                float t1 = zB < NEAR_CUT ? cutAt : 1.0;
                                float t = lerp(t0, t1, v.uv0.y);
                                float3 p = bm.head + bm.dirW * (bm.len * t);
                                float4 clipP = mul(UNITY_MATRIX_VP, float4(p, 1.0));
                                float4 clipA = mul(UNITY_MATRIX_VP, float4(bm.head + bm.dirW * (bm.len * t0), 1.0));
                                float4 clipB = mul(UNITY_MATRIX_VP, float4(bm.head + bm.dirW * (bm.len * t1), 1.0));
                                float aspect = _ScreenParams.x / _ScreenParams.y;
                                float2 onScreen = clipB.xy / clipB.w - clipA.xy / clipA.w;
                                onScreen.x *= aspect;
                                float l = length(onScreen);
                                onScreen = l > 1e-5 ? onScreen / l : float2(0.0, 1.0);
                                float depthP = max(DepthOf(p), NEAR_CUT);
                                float sc = p11 / depthP;
                                float halfN = clamp(STRIP_HALF * scale * (0.7 + 0.6 * t) * sc, STRIP_MIN, STRIP_MAX);
                                float2 across = float2(-onScreen.y, onScreen.x) * (v.uv0.x * halfN);
                                o.pos = float4(clipP.xy + float2(across.x / aspect, across.y) * clipP.w, clipP.z, clipP.w);
                                float fog = 1.0 - FOG_AMOUNT * smoothstep(FOG_NEAR, FOG_FAR, depthP);
                                o.color = float4(bm.cl.rgb, strength * fog);
                                // The two ends of a strip can be at very different depths (a beam that passes by the
                                // head runs from a few tenths of a metre to several metres), and the usual
                                // perspective-correct interpolation of "which side" would then slide the bright core to
                                // one edge. Across the strip it must be plain screen-linear, so the vertex sends
                                // across times w and w, and the fragment divides the two (see frag).
                                o.shape = float4(v.uv0.x * clipP.w, t, 0.0, halfN * _ScreenParams.y * 0.5);
                                o.aux = float4(clipP.w, bm.el.y, 1.0 - bm.el.y, 0.0);
                            }
                        }
                        else if (kind == 1)
                        {
                            // The hot dot where the beam meets the far wall or ceiling.
                            float3 pv = mul(UNITY_MATRIX_V, float4(tailB, 1.0)).xyz;
                            float tip = bm.el.x * bm.clear;
                            if (pv.z < -NEAR_CUT && tip > 0.01)
                            {
                                o.pos = SpriteClip(pv, v.uv0.xy, TIP_SIZE * scale, TIP_MIN, TIP_MAX, 4.0, p11);
                                o.color = float4(bm.cl.rgb, tip);
                                o.shape = float4(v.uv0.xy, 1.0, 0.0);
                            }
                        }
                        else
                        {
                            // A dust mote drifting out along its beam. The treble opens them one by one: a mote is lit
                            // once the treble passes its own gate. The clock only ever runs through whole turns.
                            float seed = v.uv1.x;
                            float speed = v.uv1.y;
                            float gate = v.uv1.z;
                            float phase = _Mood.x;
                            float along = frac(seed + speed * phase);
                            float angle = 6.2831853 * frac(seed * 13.0 + (speed - 6.0) * phase);
                            float orbit = (0.04 + 0.22 * Hash(seed * 17.0)) * scale;
                            float3 helper = abs(bm.dirW.y) < 0.95 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                            float3 axisU = normalize(cross(bm.dirW, helper));
                            float3 axisV = cross(bm.dirW, axisU);
                            float3 centre = bm.head + bm.dirW * (bm.len * along) + (axisU * cos(angle) + axisV * sin(angle)) * orbit;
                            float fade = smoothstep(0.0, 0.18, along) * (1.0 - smoothstep(0.72, 1.0, along));
                            float twinkle = 0.72 + 0.28 * sin(6.2831853 * frac(seed * 29.0 + 40.0 * phase));
                            float glimmer = smoothstep(gate, gate + 0.3, _Mood.y) * fade * twinkle;
                            float3 pv = mul(UNITY_MATRIX_V, float4(centre, 1.0)).xyz;
                            if (pv.z < -NEAR_CUT && glimmer > 0.002)
                            {
                                float lift = smoothstep(CLEAR_NEAR, CLEAR_FAR, length(centre - cam));
                                o.pos = SpriteClip(pv, v.uv0.xy, (MOTE_BASE + MOTE_SPREAD * v.uv1.w) * scale, MOTE_MIN, MOTE_MAX, 3.0, p11);
                                o.color = float4(bm.cl.rgb * 0.4 + 0.6, glimmer * lift * (0.6 + 0.4 * saturate(bm.cl.w)));
                                o.shape = float4(v.uv0.xy, 2.0, 0.0);
                            }
                        }
                    }
                }

                return o;
            }

            // Light of any strength as colour and coverage: dim light stays as it is, light above 1 keeps its hue and
            // whitens instead of clipping channel by channel.
            float4 Light(float3 val)
            {
                float m = Peak(val);
                float3 hue = val / max(m, 1e-4);
                hue = lerp(hue, float3(1.0, 1.0, 1.0), saturate((m - 1.0) * 0.55));
                return float4(hue, saturate(m));
            }

            float4 frag(v2f i) : SV_Target
            {
                int kind = (int)(i.shape.z + 0.5);
                float3 tint = i.color.rgb;
                float strength = i.color.a;
                float3 val;

                if (kind == 0)
                {
                    // A very thin white core in a saturated halo that stays close to the line, and a faint haze round
                    // both. The distances are in pixels from the line, so the core is a fixed fine line however wide the
                    // strip is. Fades in off the emitter and away toward the dot at the far end; a pearl of light can
                    // run out along it.
                    float across = i.shape.x / max(i.aux.x, 1e-4);
                    float x2 = across * across;
                    float hp = max(i.shape.w, 1.0);
                    float d = abs(across) * hp;
                    float res = _ScreenParams.y * (1.0 / 600.0);
                    float sig = max(0.62 * sqrt(res), 0.040 * hp);
                    float core = exp(-d * d / (2.0 * sig * sig));
                    float g1 = exp(-d / (0.15 * hp + 0.5));
                    float g2 = exp(-d / (0.42 * hp));
                    float g3 = exp(-x2 * 2.4);
                    float edge = saturate(1.0 - x2);
                    edge *= edge;
                    float u = i.shape.y;
                    float along = smoothstep(0.0, 0.04, u) * (1.0 - 0.9 * smoothstep(0.62, 1.0, u)) * (1.0 - 0.25 * u);
                    float pr = (u - i.aux.z) * (1.0 / PEARL_WIDTH);
                    float pearl = i.aux.y * exp(-pr * pr);
                    float k = edge * along * strength * (1.0 + 1.8 * pearl);
                    val = (float3(1.0, 1.0, 1.0) * (core * CORE_GAIN) + tint * (0.80 * g1 + 0.28 * g2 + 0.12 * g3)) * k;
                }
                else if (kind == 1 || kind == 2 || kind == 6)
                {
                    // A hot tight dot with a short glow: where a beam lands, a speck of dust, a dot of a wall ring.
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float edge = saturate(1.0 - r2);
                    edge *= edge;
                    float extent = 3.5;
                    float coreK = 1.3;
                    float glowK = 0.5;
                    float washK = 0.05;
                    float whiteK = 0.5;
                    if (kind == 1)
                    {
                        extent = 4.0;
                        coreK = 1.6;
                        glowK = 0.7;
                        washK = 0.12;
                        whiteK = 0.85;
                    }
                    else if (kind == 2)
                    {
                        extent = 3.0;
                        glowK = 0.6;
                        washK = 0.0;
                        whiteK = 0.8;
                    }

                    float q = sqrt(r2) * extent;
                    float cc = exp(-q * q * 4.5914);
                    float gg = exp(-q * 1.17647);
                    float ww = exp(-q * q * 0.11111);
                    float3 hot = lerp(tint, float3(1.0, 1.0, 1.0), whiteK);
                    val = (hot * (coreK * cc) + tint * (glowK * gg + washK * ww)) * (edge * strength);
                }
                else if (kind == 4)
                {
                    // The haze wedge. shape.x is how far along the beams a point is (0 at the emitter, 1 at the ends) and
                    // shape.y how much of it is toward the second beam, so the share between the two beams is their
                    // ratio. It is brightest at the emitter and around each beam, and on the two edge wedges (shape.w is
                    // -1 or 1) it dies away smoothly toward the invisible beam.
                    float r = i.shape.x;
                    float s = saturate(i.shape.y / max(r, 1e-4));
                    float scallop = exp(-(s * 3.2) * (s * 3.2)) + exp(-((1.0 - s) * 3.2) * ((1.0 - s) * 3.2));
                    float body = 0.30 + 0.70 * scallop;
                    float fall = pow(saturate(1.0 - r), 1.3) / (1.0 + 3.0 * r);
                    float ang = 1.0;
                    if (i.shape.w < -0.5) ang = s * s * (3.0 - 2.0 * s);
                    else if (i.shape.w > 0.5) ang = (1.0 - s) * (1.0 - s) * (3.0 - 2.0 * (1.0 - s));
                    val = tint * (strength * body * fall * ang);
                }
                else if (kind == 3)
                {
                    float2 c = i.shape.xy * 3.2;
                    float r2 = dot(c, c);
                    float core = exp(-r2 * 38.0);
                    float glow = exp(-r2 * 3.2) * 0.5;
                    float wide = exp(-r2 * 0.55) * 0.08;
                    float streak = exp(-abs(c.y) * 22.0) * exp(-abs(c.x) * 0.55) * 0.45;
                    float tall = exp(-abs(c.x) * 30.0) * exp(-abs(c.y) * 1.6) * 0.16;
                    float edge = 1.0 - smoothstep(0.7, 1.0, max(abs(i.shape.x), abs(i.shape.y)));
                    float3 hotColour = tint * 0.3 + 0.7;
                    val = (tint * (glow + wide + streak + tall) + hotColour * (core * 1.5)) * (edge * strength);
                }
                else if (kind == 5)
                {
                    // The flare where two beams cross: a bright hot centre, a glow and a short cross of light.
                    float2 c = i.shape.xy * 6.0;
                    float2 ac = abs(c);
                    float r2 = dot(c, c);
                    float edge = saturate(1.0 - dot(i.shape.xy, i.shape.xy));
                    edge *= edge;
                    float core = exp(-r2 * 1.6);
                    float glow = exp(-sqrt(r2) * 1.1) * 0.55;
                    float spike = (exp(-ac.y * 7.0) * exp(-ac.x * 0.55) + exp(-ac.x * 7.0) * exp(-ac.y * 0.55)) * 0.35;
                    float3 hotColour = tint * 0.25 + 0.75;
                    val = (hotColour * (core * 1.5) + tint * (glow + spike)) * (edge * strength);
                }
                else
                {
                    float q2 = dot(i.shape.xy, i.shape.xy);
                    float a = exp(-q2 * 2.2) * saturate(1.0 - q2);
                    val = tint * (strength * a);
                }

                return Light(val);
            }
            ENDCG
        }
    }
}
