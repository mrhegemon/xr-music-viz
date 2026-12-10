Shader "XrMusicViz/NeuralVeil"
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

            // Parts (uv0.w): 0 link or dendrite, 1 axon, 2 cell body, 3 synapse spark, 4 axon tip, 5 bloom behind a hub,
            // 6 membrane (the sheet the net is draped on).
            // vertex/normal = rest shape, uv0.z = radius, uv1 = path length from the 4 sources,
            // uv2 = (colour position, seed, brightness or hub or axon, along the axon).
            // uv3.x = 1 marks the second, deeper layer of lace (its links and beads: parts 0 and 2).
            // Axon tip: vertex, uv1.xyz, uv3.xyz = the axon's curve.
            // Bloom: uv0.z = its radius, uv2.z = how strong. Membrane: uv0.xy = where it is on the ellipse (-1..1),
            // normal = the slope of the dish (viewer facing).
            float4 _Clock;    // time, spark counter, kick swell 0..1, energy 0..1
            float4 _Audio;    // bass, mid, treble, treble hit
            float4 _Center;   // offset, ripple depth
            float4 _Pulse[8]; // age, strength, source
            float4 _Touch;    // where the net was last touched, seconds since
            float4 _Axon[3];  // how far each of the 12 axons has grown, 0..1

            // Must match NeuralVeilSim.Pose for the front layer (back = 0). The deeper layer swells a little less on
            // a kick and drifts slowly against the front one, so the two layers part as the net moves.
            float3 Pose(float3 p, float back)
            {
                p.z += _Center.w * sin(p.x * 3.0 + _Clock.x * 1.2) * cos(p.y * 2.4 - _Clock.x * 0.8);
                p.xy *= 1.0 + (0.035 - 0.012 * back) * _Clock.z;
                p.xy += back * float2(0.035 * sin(_Clock.x * 0.4 + 1.0), 0.02 * sin(_Clock.x * 0.3));
                return p + _Center.xyz;
            }

            // Signals running along the links: a bright front with a fading wake. soft widens the front for the
            // sheet and the blooms, which are too coarse to carry a thin one.
            float Signal(float4 reach, float3 rest, float soft)
            {
                float glow = 0.0;
                for (int k = 0; k < 8; k++)
                {
                    float strength = _Pulse[k].y;
                    if (strength <= 0.0) continue;
                    float age = _Pulse[k].x;
                    float d = reach[(int)(_Pulse[k].z + 0.5)];
                    float front = age * 1.9;
                    float q = (d - front) / (0.09 * soft);
                    float wake = d < front ? exp((d - front) / (0.3 * soft)) * 0.55 : 0.0;
                    glow = max(glow, (exp(-q * q) + wake) * strength * exp(-age * 0.55));
                }
                float ring = (length(rest - _Touch.xyz) - _Touch.w * 1.2) / (0.07 * soft);
                return max(glow, exp(-ring * ring) * exp(-_Touch.w * 2.2));
            }

            // A soft shoulder for the light a signal adds: it keeps the start of the rise and flattens the top, so the
            // cells nearest a kick flare in their own colour and only the very centre goes to white.
            float Shoulder(float s)
            {
                return s / (1.0 + 0.55 * s);
            }

            float Grown(int axon)
            {
                int group = axon / 4;
                return _Axon[group][axon - group * 4];
            }

            TnVaryings vert(TnAttributes v)
            {
                TnVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(TnVaryings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                int part = (int)(v.uv0.w + 0.5);
                float cover = 0.0;
                float3 white = float3(1.0, 1.0, 1.0);
                // The deeper layer is only marked on links and beads: an axon tip keeps its curve in uv3.
                float back = (part == 0 || part == 2) ? v.uv3.x : 0.0;
                // Deeper lace leans toward the rim colours, so the two layers read apart.
                float3 hue = TnRamp(0.06 + 0.9 * saturate(v.uv2.x + 0.3 * back));
                float seed = v.uv2.y;
                float thump = _Clock.z;
                // Energy makes builds and drops visible: the whole net brightens a little as the track swells.
                float lively = 0.8 + 0.4 * _Clock.w;
                // Near cells read a little brighter than the rim that curves away: a free depth cue.
                float depthLift = lerp(1.18, 0.78, saturate((v.vertex.z + 0.22) / 0.46));
                float dim = 1.0 - 0.38 * back;

                if (part == 0)
                {
                    float signal = Signal(v.uv1, v.vertex.xyz, 1.0);
                    float sig = Shoulder(signal);
                    float idle = (0.38 + 0.07 * sin(_Clock.x * 1.3 + seed * 40.0) + 0.14 * _Audio.y) * lively + 0.2 * thump;
                    float steady = idle * v.uv2.z * depthLift * dim;
                    float light = steady + sig * 1.1 * dim;
                    // A signal adds light, not width and not cover: a burst stays a bright thread and does not become ink.
                    o.pos = TnStrand(Pose(v.vertex.xyz, back), v.normal, v.uv0.y, v.uv0.z * (1.0 - 0.2 * back) * (1.0 + 0.5 * sig), cover);
                    o.color = float4(lerp(hue, white, saturate(0.1 + sig * 0.32)) * (light * cover), saturate(steady) * 0.75 * cover);
                    o.shape = float4(v.uv0.y, 0.0, 0.0, 0.8);
                }
                else if (part == 1)
                {
                    int axon = (int)(v.uv2.z + 0.5);
                    float grown = Grown(axon);
                    float along = v.uv2.w;
                    float body = saturate((grown - along) * 7.0);
                    float signal = Signal(v.uv1, v.vertex.xyz, 1.0);
                    float sig = Shoulder(signal);
                    float steady = (0.5 + 0.25 * _Audio.z) * lively + 0.15 * thump;
                    float light = steady + sig * 0.85;
                    o.pos = TnStrand(Pose(v.vertex.xyz, 0.0), v.normal, v.uv0.y, v.uv0.z * body * (1.0 + 0.25 * sig), cover);
                    o.color = float4(lerp(hue, white, saturate(0.1 + sig * 0.3)) * (light * cover), saturate(steady) * 0.8 * cover);
                    o.shape = float4(v.uv0.y, 0.0, 0.0, 0.7);
                }
                else if (part == 2)
                {
                    float hub = v.uv2.z;
                    float signal = Signal(v.uv1, v.vertex.xyz, 1.0);
                    float sig = Shoulder(signal);
                    float radius = v.uv0.z * (1.0 + 0.3 * hub * _Audio.x + 0.4 * hub * thump + 0.2 * thump + 0.3 * sig)
                        * lerp(1.1, 0.92, saturate((v.vertex.z + 0.22) / 0.46));
                    float steady = (0.5 + 0.25 * hub + 0.07 * sin(_Clock.x * 1.7 + seed * 30.0)) * lively * depthLift * (1.0 - 0.45 * back);
                    float light = steady + 0.25 * thump * dim + 1.1 * sig * dim;
                    o.pos = TnDot(Pose(v.vertex.xyz, back), v.uv0.xy, radius * 1.45, cover);
                    o.color = float4(lerp(hue, white, saturate(0.08 + 0.28 * sig)) * (light * 0.7 * cover), saturate(steady) * 0.6 * cover);
                    // Hubs get a hot pinpoint core instead of a blurry disc.
                    o.shape = float4(v.uv0.xy, 1.0, 1.5 + 0.7 * hub);
                }
                else if (part == 3)
                {
                    // A different few synapses fire on each treble hit: a white pinpoint in a halo of the cell's colour,
                    // added to the light behind it (no cover), so it never greys the lace.
                    float fire = TnHash(seed * 91.7 + _Clock.y * 17.31) > 0.84 ? _Audio.w : 0.0;
                    o.pos = TnDot(Pose(v.vertex.xyz, 0.0), v.uv0.xy, v.uv0.z * (0.7 + 1.0 * fire), cover);
                    o.color = float4(lerp(hue, white, 0.2) * (1.5 * fire * cover), 0.0);
                    o.shape = float4(v.uv0.xy, 3.0, 1.0);
                    if (fire < 0.02) o.pos = float4(0.0, 0.0, 0.0, 1.0);
                }
                else if (part == 4)
                {
                    int axon = (int)(v.uv2.z + 0.5);
                    float t = Grown(axon);
                    float u = 1.0 - t;
                    float3 p = v.vertex.xyz * (u * u) + v.uv1.xyz * (2.0 * u * t) + v.uv3.xyz * (t * t);
                    float radius = v.uv0.z * (0.55 + 0.4 * t + 0.9 * _Audio.w);
                    float light = 0.65 + 0.7 * _Audio.z + 0.6 * _Audio.w;
                    // A bead in its own colour with a white-hot pinpoint, added to the light behind it (no cover): the
                    // growth tip glows instead of greying the lace under it.
                    o.pos = TnDot(Pose(p, 0.0), v.uv0.xy, radius * 1.1, cover);
                    o.color = float4(hue * (light * cover), 0.0);
                    o.shape = float4(v.uv0.xy, 3.0, 2.0);
                }
                else if (part == 5)
                {
                    // A soft bloom behind the nucleus and each hub: where the kick lands. Alpha 0 makes it purely additive.
                    float signal = Signal(v.uv1, v.vertex.xyz, 2.0);
                    float radius = v.uv0.z * (1.0 + 0.35 * thump);
                    float light = (0.05 * lively + 0.3 * thump + 0.34 * signal) * v.uv2.z;
                    o.pos = TnDot(Pose(v.vertex.xyz, 0.0), v.uv0.xy, radius, cover);
                    o.color = float4(lerp(hue, white, 0.2) * (light * cover), 0.0);
                    o.shape = float4(v.uv0.xy, 1.0, 0.0);
                }
                else
                {
                    // The sheet: a faint light that is brighter toward the rim and shaded by its own slope, so the
                    // dish reads as a curved surface, with the kick rings running across it. Alpha 0: purely additive.
                    float3 rest = v.vertex.xyz;
                    float signal = Signal(v.uv1, rest, 2.2);
                    // The slope of the kick ripple (see Pose) is added to the slope of the dish.
                    float waveX = rest.x * 3.0 + _Clock.x * 1.2;
                    float waveY = rest.y * 2.4 - _Clock.x * 0.8;
                    float3 n = normalize(float3(v.normal.x + _Center.w * 3.0 * cos(waveX) * cos(waveY),
                                                v.normal.y - _Center.w * 2.4 * sin(waveX) * sin(waveY), -1.0));
                    float relief = 0.55 + 0.7 * saturate(dot(n, normalize(float3(0.45, 0.6, -0.66))));
                    float glowBase = (0.02 + 0.014 * _Audio.y + 0.018 * _Audio.x) * lively * relief * depthLift + 0.035 * thump;
                    o.pos = mul(UNITY_MATRIX_VP, float4(TnToWorld(Pose(rest, 0.0)), 1.0));
                    // The colour of the cells it holds, not a milky white: glass lit from inside.
                    o.color = float4(hue, signal * 0.26);
                    o.shape = float4(v.uv0.xy, 2.0, glowBase);
                }

                return o;
            }

            float4 frag(TnVaryings i) : SV_Target
            {
                if (i.shape.z > 2.5)
                {
                    // A synapse firing: a white pinpoint, a thin four-point glint and a faint halo in the cell's colour.
                    float2 p = i.shape.xy;
                    float r2 = dot(p, p);
                    float edge = saturate(1.0 - r2);
                    float3 glow;
                    if (i.shape.w > 1.5)
                    {
                        // An axon tip: a bead in its own colour with a white-hot pinpoint in the middle.
                        float peak = max(i.color.r, max(i.color.g, i.color.b));
                        glow = i.color.rgb * (edge * edge * 0.85 + exp(-r2 * 6.0) * 0.35) + peak * (exp(-r2 * 26.0) * 1.2);
                    }
                    else
                    {
                        float arms = exp(-abs(p.x) * 30.0 - abs(p.y) * 2.5) + exp(-abs(p.y) * 30.0 - abs(p.x) * 2.5);
                        glow = i.color.rgb * ((exp(-r2 * 46.0) * 2.4 + exp(-r2 * 7.0) * 0.28 + arms * 0.55) * edge);
                    }
                    return float4(XrToneMap(glow), 0.0);
                }

                if (i.shape.z > 1.5)
                {
                    // The sheet: soft elliptical edge, about four times as bright at the rim as in the middle, and a
                    // thin lit edge like the rim of a glass dish. The kick rings (colour alpha) are not dimmed toward
                    // the middle.
                    float r2 = dot(i.shape.xy, i.shape.xy);
                    float radial = sqrt(r2);
                    float edge = saturate((1.0 - r2) * 3.0);
                    float rim = 0.4 + 1.8 * r2 * r2;
                    float q = (radial - 0.965) / 0.03;
                    float lip = exp(-q * q) * (1.0 - smoothstep(0.985, 1.0, radial));
                    float3 light = i.color.rgb * ((i.shape.w * rim + i.color.a) * edge + i.shape.w * 5.0 * lip);
                    return float4(XrToneMap(light), 0.0);
                }
                return TnFrag(i);
            }
            ENDCG
        }
    }
}
