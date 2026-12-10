using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Flow Storm: a time-lapse of star trails. Some twelve hundred strands of light, each one a smooth comet with a
    /// bright head and a long fading tail, stream across the frame in ribbons and wind into three spiral vortices;
    /// the big one on the left has four arms and a white-hot heart. Out-of-focus discs sit at several depths, small
    /// stars glint among the strands, and the lights near the viewer are wider and softer than the ones in focus.
    /// One static mesh, one draw call, about 60,000 triangles: the vertex shader works out where every vertex is
    /// from its seed and the clock, so Tick only sends a few vectors.
    /// The kick is a shape: the whole current surges (about half again as fast, settling in half a second), the
    /// heart flares, everything brightens, the storm swells outward a little and a ring runs out of the heart
    /// through the strands. The mids are the body: they wind the spirals tighter, fatten and warm the ribbons and
    /// bring more strands in. The treble is the fine detail: stars glint across the frame and hair-fine lines
    /// appear. Energy sets how fast the flow runs (slow when quiet, a drift in silence). Faster lights run hotter.
    /// Comfort: nothing moves toward the viewer, every light that shows is more than 1.3 m from an eye, lights
    /// faster than about 0.55 m/s fade out, the swell is outward only, and nothing flashes: brightness follows
    /// the hit envelopes, which decay over a quarter of a second or more.
    /// </summary>
    public sealed class FlowStormVisual : VisualBase
    {
        /// <summary>Seconds of flow before the storm repeats. FS_WRAP in XrFlowStorm.shader; every rate there divides it.</summary>
        const double WrapSeconds = 600.0;
        const double SparkleWrap = 10.0;        // the twinkle rates are whole multiples of 1/10 Hz
        const double StartSeconds = 120.0;      // where the flow starts: a composition that reads well at once

        const int WaveCount = 3;                // FS_WAVES
        const int RampSize = 8;                 // FS_RAMP

        // Flow seconds per second. The strand speeds in FlowStormGeometry are quoted at 0.3 of these, so a lane's
        // lights cross the frame at about 0.15 m/s when quiet and 0.33 m/s when loud, plus the kick's surge.
        const float RateSilent = 0.14f;
        const float RateQuiet = 0.2f;
        const float RateLoud = 0.42f;
        const float SurgeGain = 0.5f;           // the kick quickens the flow by up to this fraction

        // The swell of a kick: a hit that dies away in SwellDecay seconds, followed by a critically damped spring.
        // The spring makes it rise over about a quarter of a second without a corner.
        const float SwellDecay = 0.3f;
        const float SwellSmooth = 0.3f;         // s: SmoothDamp time, the swell peaks about 0.35 s after the kick
        const float SwellGain = 1.6f;           // the spring only reaches about 0.4 of the hit; this brings the swell to 0..1
        const float WaveSpeed = 1.3f;           // m/s of the ring that leaves the heart
        const float WaveWidth = 0.30f;          // m, of the gain it gives the strands it passes
        const float WaveLife = 1.8f;            // s
        const float WaveRise = 0.12f;           // s: a ring fades in over this, so it never switches on
        const float WaveGap = 0.4f;             // s between rings: at most two and a half a second

        static readonly int FlowId = Shader.PropertyToID("_FsFlow");
        static readonly int SwirlId = Shader.PropertyToID("_FsSwirl");
        static readonly int MusicId = Shader.PropertyToID("_FsMusic");
        static readonly int ExtraId = Shader.PropertyToID("_FsExtra");
        static readonly int WaveId = Shader.PropertyToID("_FsWave");
        static readonly int RampId = Shader.PropertyToID("_FsRamp");

        readonly Vector4[] _waves = new Vector4[WaveCount];
        readonly float[] _waveAge = new float[WaveCount];
        readonly float[] _waveAmp = new float[WaveCount];
        readonly float[] _waveSeed = new float[WaveCount];
        readonly Vector4[] _ramp = new Vector4[RampSize];

        Mesh _mesh;
        Material _material;

        double _flowClock;
        double _swirlClock;
        double _sparkleClock;
        float _breathClock;
        float _rate;
        float _energy;
        float _mid;
        float _midGoal;
        float _midSlow;
        float _turbulence;
        float _treble;
        float _glow;
        float _surge;
        float _swellHit;
        float _swell;
        float _swellSpeed;
        float _body;
        float _density;
        float _level;
        float _twinkle;
        float _hair;
        float _sinceWave;
        float _midPulse;
        float _treblePulse;
        int _nextWave;
        int _spawned;

        public override string Name => "Flow Storm";

        // A flat picture about 6 m by 3.4 m and 1.5 m deep, whose ribbons run out of the frame on both sides: the flat
        // camera fits the middle of it (2.6 m by 1.76 m) so the picture is full edge to edge. A panel, because under
        // the overhead stage a headset wearer then sees it face on instead of edge on.
        public override VisualFraming Framing => new VisualFraming(1.6f, 0f, 8f, StagePlacement.Panel, 1.3f, 0.88f, 0.3f);

        protected override void OnBuild()
        {
            _flowClock = StartSeconds;
            _swirlClock = StartSeconds;
            _sparkleClock = 0.0;
            _breathClock = 0f;
            _energy = 0.35f;
            _rate = RateQuiet + (RateLoud - RateQuiet) * Mathf.Sqrt(_energy);
            _mid = _midGoal = _midSlow = _turbulence = _treble = _glow = _surge = _body = 0f;
            _swellHit = _swell = _swellSpeed = 0f;
            _density = 1f;
            _level = 0.9f;
            _twinkle = 0.2f;
            _hair = 0.25f;
            _sinceWave = WaveGap;
            _midPulse = _treblePulse = 0f;
            _nextWave = 0;
            _spawned = 0;
            for (int i = 0; i < WaveCount; i++)
            {
                _waveAge[i] = WaveLife;
                _waveAmp[i] = 0f;
                _waveSeed[i] = 0f;
                _waves[i] = new Vector4(0f, 0f, 1f / WaveWidth, 0f);
            }

            Shader shader = Shader.Find("XrMusicViz/FlowStorm"); // in Resources, so builds keep it
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/FlowStorm is missing.");
                return;
            }

            _material = new Material(shader) { name = "Flow Storm" };
            _mesh = BuildMesh();

            var go = new GameObject("Flow Storm Lights");
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _breathClock = Mathf.Repeat(_breathClock + dt * 0.45f, Mathf.PI * 2f);

            bool silent = features.Silent;
            float breath = 0.5f + 0.5f * Mathf.Sin(_breathClock);
            float energy = silent ? 0f : Mathf.Clamp01(features.Energy);
            float midNow = silent ? 0f : Mathf.Clamp01(features.Mid * 1.4f + features.MidHit * 0.3f);
            float trebleNow = silent ? 0f : Mathf.Clamp01(features.Treble * 1.7f + features.TrebleHit * 0.35f);
            float bassHit = silent ? 0f : features.BassHit;

            // Energy sets the speed of the flow; it eases, so a build-up quickens the storm instead of jerking it.
            _energy = Follow(_energy, energy, dt, 1.2f, 2.5f);
            float rateGoal = silent ? RateSilent : RateQuiet + (RateLoud - RateQuiet) * Mathf.Sqrt(_energy);
            _rate = Follow(_rate, rateGoal, dt, 2.5f, 3.5f);

            // The kick quickens the whole current for about half a second. It follows the hit envelope, which
            // rises in a few frames and decays, so it can never flicker.
            _surge = Follow(_surge, bassHit, dt, 0.05f, 0.45f);
            float rateNow = _rate * (1f + SurgeGain * _surge);

            // The mids: the swirl is a big movement, so it follows them slowly and never changes by more than about a
            // fifth in a second; the turbulence is quicker but also limited.
            _mid = Follow(_mid, midNow, dt, 0.25f, 0.7f);
            _midGoal = Follow(_midGoal, _mid, dt, 1.0f, 1.4f);
            _midSlow = Mathf.MoveTowards(_midSlow, _midGoal, 0.3f * dt);
            float turbulenceGoal = silent ? 0.05f : Mathf.Clamp01(0.1f + 0.9f * _mid);
            _turbulence = Mathf.MoveTowards(_turbulence, Follow(_turbulence, turbulenceGoal, dt, 0.5f, 0.9f), 0.9f * dt);
            _body = Mathf.Clamp01(_mid); // already smooth, and it falls to zero by itself in silence

            // Speeds change, phases only ever advance, so nothing jumps when the music does.
            _flowClock = Wrap(_flowClock + dt * rateNow, WrapSeconds);
            _swirlClock = Wrap(_swirlClock + dt * rateNow * (1f + 0.35f * _midSlow), WrapSeconds);
            _sparkleClock = Wrap(_sparkleClock + dt, SparkleWrap);

            // The kick. A beat only starts things; what shows is a swell, a short glow and a ring.
            if (!silent && features.Beat)
            {
                float strength = Mathf.Clamp01(features.BeatStrength);
                _swellHit = Mathf.Max(_swellHit, 0.7f + 0.3f * strength);
                if (_sinceWave >= WaveGap)
                {
                    _waveAge[_nextWave] = 0f;
                    _waveAmp[_nextWave] = 0.55f + 0.45f * strength;
                    _waveSeed[_nextWave] = Mathf.Repeat(_spawned * 2.399f, Mathf.PI * 2f); // each ring breaks into arcs differently
                    _spawned++;
                    _nextWave = (_nextWave + 1) % WaveCount;
                    _sinceWave = 0f;
                }
            }

            _sinceWave += dt;
            float breathFloor = silent ? 0.06f + 0.08f * breath : 0f; // a slow breath when nothing plays
            _swellHit = Mathf.Max(breathFloor, _swellHit * Mathf.Exp(-dt / SwellDecay));
            if (dt > 0.0001f) // SmoothDamp divides by dt when it lands on its target, so a paused frame must not reach it
                _swell = Mathf.SmoothDamp(_swell, _swellHit, ref _swellSpeed, SwellSmooth, Mathf.Infinity, dt);
            _glow = Follow(_glow, silent ? 0.04f + 0.1f * breath : bassHit, dt, 0.06f, 0.24f);

            for (int i = 0; i < WaveCount; i++)
            {
                _waveAge[i] = Mathf.Min(_waveAge[i] + dt, WaveLife);
                float t = _waveAge[i] / WaveLife;
                float rise = Mathf.Clamp01(_waveAge[i] / WaveRise);
                float fade = (1f - t) * (1f - t) * (1f - 0.35f * t) * rise * rise * (3f - 2f * rise);   // never an instant on
                float width = WaveWidth * (0.8f + 0.9f * t);                 // the front spreads as it runs out
                _waves[i] = new Vector4(0.1f + _waveAge[i] * WaveSpeed, _waveAmp[i] * fade, 1f / width, _waveSeed[i]);
            }

            // Treble: stars glint (a hash-chosen set, more of them with more treble) and the hair-fine lines come in;
            // the sines are in the shader and run at under 2.5 Hz.
            // Quick pulses of the mid and treble onsets: ribbons fatten on a snare, stars flare on a hat. They follow
            // the hit envelopes, which are at most three a second and decay in about a fifth of a second.
            _midPulse = Follow(_midPulse, silent ? 0f : features.MidHit, dt, 0.04f, 0.2f);
            _treblePulse = Follow(_treblePulse, silent ? 0f : features.TrebleHit, dt, 0.03f, 0.16f);
            _treble = Follow(_treble, trebleNow, dt, 0.08f, 0.35f);
            _twinkle = Follow(_twinkle, silent ? 0.15f : Mathf.Clamp01(0.12f + 0.95f * _treble), dt, 0.1f, 0.5f);
            _hair = Follow(_hair, silent ? 0.15f : Mathf.Clamp01(0.22f + 0.9f * _treble), dt, 0.15f, 0.6f);

            // Silence thins the storm out and dims it; the mids bring strands back in, and so does the music.
            float densityGoal = silent ? 0.4f : Mathf.Clamp01(0.7f + 0.3f * _body + 0.15f * _energy);
            _density = Follow(_density, densityGoal, dt, 0.8f, 2.0f);
            _level = Follow(_level, silent ? 0.62f : 0.74f + 0.22f * _energy, dt, 1.0f, 1.5f);

            UpdateRamp(palette);
            _material.SetVector(FlowId, new Vector4((float)(_flowClock / WrapSeconds), rateNow, (float)_sparkleClock, _body));
            _material.SetVector(SwirlId, new Vector4((float)(_swirlClock / WrapSeconds), 0.15f + 0.85f * _midSlow, _turbulence, _density));
            _material.SetVector(MusicId, new Vector4(Mathf.Clamp01(_swell * SwellGain), _glow, _twinkle, _level));
            _material.SetVector(ExtraId, new Vector4(_surge, _hair, _midPulse, _treblePulse));
            _material.SetVectorArray(WaveId, _waves);
            _material.SetVectorArray(RampId, _ramp);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        /// <summary>The palette as eight lights, slowest and dimmest first, in linear colour for the shader.</summary>
        void UpdateRamp(Palette palette)
        {
            for (int i = 0; i < RampSize; i++)
            {
                Color c = Brighten(palette.Sample(i / (float)(RampSize - 1)), 0.8f, 2f).linear;
                _ramp[i] = new Vector4(c.r, c.g, c.b, 1f);
            }
        }

        /// <summary>Lifts dim palette stops (deep blue, dark red, grey) until they read as light, by at most a factor.</summary>
        static Color Brighten(Color c, float peak, float maxGain)
        {
            float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (top > 0.001f && top < peak) c *= Mathf.Min(peak / top, maxGain);
            c.a = 1f;
            return c;
        }

        /// <summary>Eases toward a goal, with one time constant for rising and one for falling.</summary>
        static float Follow(float current, float goal, float dt, float rise, float fall)
        {
            float seconds = goal > current ? rise : fall;
            return current + (goal - current) * (1f - Mathf.Exp(-dt / Mathf.Max(seconds, 0.0001f)));
        }

        static double Wrap(double value, double wrap) => value >= wrap ? value - wrap * System.Math.Floor(value / wrap) : value;

        static Mesh BuildMesh()
        {
            var vertices = new List<FlowStormVert>(64000);
            var indices = new List<int>(240000);
            FlowStormGeometry.Build(vertices, indices);

            var mesh = new Mesh { name = "Flow Storm Lights" };
            var layout = new[]
            {
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4)
            };
            FlowStormVert[] vertexArray = vertices.ToArray();
            mesh.SetVertexBufferParams(vertexArray.Length, layout);
            mesh.SetVertexBufferData(vertexArray, 0, 0, vertexArray.Length);
            if (vertexArray.Length <= 65535)
            {
                var small = new ushort[indices.Count];
                for (int i = 0; i < small.Length; i++) small[i] = (ushort)indices[i];
                mesh.SetIndexBufferParams(small.Length, IndexFormat.UInt16);
                mesh.SetIndexBufferData(small, 0, 0, small.Length);
            }
            else
            {
                int[] big = indices.ToArray();
                mesh.SetIndexBufferParams(big.Length, IndexFormat.UInt32);
                mesh.SetIndexBufferData(big, 0, 0, big.Length);
            }

            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Count, MeshTopology.Triangles), MeshUpdateFlags.DontRecalculateBounds);
            // The shader places the lights, so the box is given, not measured. The lights fill a frustum about 6 m by
            // 3.4 m by 1.5 m, fading out well beyond the frame; this box holds the part that shows, so the gallery
            // camera, which frames the bounds, sees the storm edge to edge instead of the empty rim.
            mesh.bounds = new Bounds(new Vector3(0f, 0f, 0.25f), new Vector3(2.3f, 1.45f, 1.0f));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }

    //LAYOUT-BEGIN
    /// <summary>One vertex of the storm mesh; XrFlowStorm.shader says what each field means.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FlowStormVert
    {
        public float F0, Along, Side;               // POSITION
        public byte R0, R1, R2, R3;                 // COLOR (UNorm8)
        public float Kind, Laps, Lane, Roll;        // TEXCOORD0
        public float Across, Thick, Width, Bright;  // TEXCOORD1
        public float Length, Tone, Depth, Size;     // TEXCOORD2
    }

    /// <summary>
    /// Lays out the storm once: every strand (a strip of quads) and every sprite (one quad), with the numbers the
    /// shader turns into positions. Plain arithmetic and no engine types, so a console tool can run it as well.
    /// </summary>
    internal static class FlowStormGeometry
    {
        public const float KindLane = 0f;
        public const float KindArm1 = 1f;
        public const float KindArm2 = 2f;
        public const float KindArm3 = 3f;
        public const float KindHair = 4f;
        public const float KindBokeh = 10f;
        public const float KindGlint = 11f;
        public const float KindHead = 12f;
        public const float KindCore = 13f;
        public const float KindRing = 14f;

        public const int Rings = 3;
        public const int RingSegments = 72;
        public const int CoreLayers = 7;

        const float Wrap = 600f;        // FS_WRAP
        const float RefRate = 0.3f;     // the flow rate the speeds below are quoted at
        const float LanePath = 7.1f;    // metres along a lane: 6.2 m across plus the bends

        // The current: ribbons of strands, each ribbon at its own depth, each wrapped in a few wide soft halo strands.
        const int Ribbons = 12;
        const int RibbonStrandsMin = 20;
        const int RibbonStrandsExtra = 56;
        const int RibbonHaloMin = 3;
        const int RibbonHaloExtra = 5;

        // The vortices: arms of strands. Path lengths are about 0.92 x outer radius x 3.1 (the spiral's stretch).
        const int Arms1 = 4, ArmStrands1 = 68, ArmHalos1 = 6;
        const int Arms2 = 3, ArmStrands2 = 46, ArmHalos2 = 4;
        const int Arms3 = 3, ArmStrands3 = 40, ArmHalos3 = 3;

        // The finest lines, filling what the ribbons leave; the treble brings them in.
        const int Hairs = 260;
        const float HairSegmentMetres = 0.07f;

        const int Bokehs = 72;
        const int Glints = 440;

        // How long a segment of a strand is, at most, so a strand stays smooth: lanes bend slowly, arms bend quickly.
        const float LaneSegmentMetres = 0.05f;
        const float ArmSegmentMetres = 0.03f;

        struct Rng
        {
            uint _s;

            public Rng(uint seed) { _s = seed == 0 ? 0x9E3779B9u : seed; }

            public float Next()
            {
                _s ^= _s << 13;
                _s ^= _s >> 17;
                _s ^= _s << 5;
                return (_s & 0xFFFFFFu) * (1f / 16777216f);
            }

            public float Range(float from, float to) => from + (to - from) * Next();

            /// <summary>-1..1, bunched toward the middle.</summary>
            public float Bell() => Next() + Next() - 1f;

            public byte Byte() => (byte)(Next() * 255.99f);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        static float Frac(float v) => v - (float)Math.Floor(v);

        /// <summary>Laps per wrap that make a light run at this speed (m/s) along a path this long (m) at the reference rate.</summary>
        static int Laps(float speed, float pathMetres) => Math.Max(1, (int)Math.Round(speed * Wrap / (RefRate * pathMetres)));

        /// <summary>Where on the palette a light at this depth sits (0 in front, 1 at the back): warm near, cool far, a short way through purple.</summary>
        static float ToneByDepth(float far01)
        {
            if (far01 < 0.35f) return Lerp(0.02f, 0.34f, far01 / 0.35f);
            if (far01 < 0.55f) return Lerp(0.34f, 0.62f, (far01 - 0.35f) / 0.2f);
            if (far01 < 0.75f) return Lerp(0.62f, 0.9f, (far01 - 0.55f) / 0.2f);
            return Lerp(0.9f, 1f, (far01 - 0.75f) / 0.25f);
        }

        /// <summary>Where on the palette an out-of-focus light sits: warm, pink, violet or cool, in about that order of number.</summary>
        static float BokehTone(ref Rng rng)
        {
            float pick = rng.Next();
            if (pick < 0.34f) return rng.Range(0f, 0.14f);
            if (pick < 0.54f) return rng.Range(0.26f, 0.4f);
            if (pick < 0.76f) return rng.Range(0.58f, 0.72f);
            return rng.Range(0.86f, 1f);
        }

        public static void Build(List<FlowStormVert> vs, List<int> ix)
        {
            var rng = new Rng(0x6D2B79F5u);
            var heads = new List<FlowStormVert>(500);
            var ribbonLane = new float[Ribbons];
            var ribbonDepth = new float[Ribbons];

            // The streaming current: ribbons of strands that run across the frame, wrapped in soft halos.
            for (int r = 0; r < Ribbons; r++)
            {
                float lane = (r + 0.5f + rng.Range(-0.2f, 0.2f)) / Ribbons;           // 0 at the bottom, 1 at the top
                float centre = 1f - Math.Abs(lane - 0.5f) * 2f;                        // 1 in the main current, 0 at the edges
                float depth = Lerp(-0.30f, 1.05f, (float)Math.Pow(Frac(r * 0.618034f + 0.12f), 1.25));
                float far01 = Clamp01((depth + 0.3f) / 1.35f);                         // 0 in front, 1 at the back
                float roll = rng.Range(0.1f, 1.2f);
                float width = rng.Range(0.035f, 0.06f) * (0.75f + 1.0f * centre);
                float tone = ToneByDepth(far01) + 0.08f * (lane - 0.5f);
                float speed = Lerp(0.27f, 0.15f, far01);
                int strands = RibbonStrandsMin + (int)(centre * RibbonStrandsExtra + 0.5f);
                ribbonLane[r] = lane;
                ribbonDepth[r] = depth;
                for (int s = 0; s < strands; s++)
                {
                    float length = rng.Range(0.12f, 0.22f);
                    Strand(vs, ix, ref rng, heads, 0.18f, KindLane, lane, roll, width, Laps(speed * rng.Range(0.85f, 1.15f), LanePath),
                        tone + rng.Range(-0.06f, 0.06f), depth + rng.Range(-0.04f, 0.04f), length,
                        rng.Range(0.008f, 0.013f), rng.Range(0.6f, 1.2f) * (0.65f + 0.5f * centre), Segments(length * LanePath, LaneSegmentMetres, 28));
                }

                int halos = RibbonHaloMin + (int)(centre * RibbonHaloExtra + 0.5f);
                for (int h = 0; h < halos; h++)
                {
                    float length = rng.Range(0.14f, 0.26f);
                    Strand(vs, ix, ref rng, heads, 0f, KindLane, lane, roll, width * 1.25f, Laps(speed * rng.Range(0.85f, 1.15f), LanePath),
                        tone + rng.Range(-0.05f, 0.05f), depth + rng.Range(-0.04f, 0.04f), length,
                        rng.Range(0.05f, 0.1f), rng.Range(0.1f, 0.18f), Segments(length * LanePath, LaneSegmentMetres * 1.5f, 28));
                }
            }

            // The spiral arms into the eyes of the three vortices.
            Arms(vs, ix, ref rng, heads, KindArm1, Arms1, ArmStrands1, ArmHalos1, 0.075f, 0.22f, 3.3f, 0.02f, 0.3f);
            Arms(vs, ix, ref rng, heads, KindArm2, Arms2, ArmStrands2, ArmHalos2, 0.06f, 0.20f, 2.45f, 0.3f, 0.6f);
            Arms(vs, ix, ref rng, heads, KindArm3, Arms3, ArmStrands3, ArmHalos3, 0.055f, 0.20f, 2.05f, 0.6f, 0.95f);

            // Hair: fine, dim, mostly beside the ribbons, at every depth; the treble brings it in.
            for (int h = 0; h < Hairs; h++)
            {
                bool beside = rng.Next() < 0.65f;
                int rb = Math.Min(Ribbons - 1, (int)(rng.Next() * Ribbons));
                float depth = beside ? Clamp(ribbonDepth[rb] + rng.Range(-0.25f, 0.25f), -0.3f, 1.05f) : Lerp(-0.3f, 1.05f, rng.Next());
                float lane = beside ? ribbonLane[rb] + rng.Range(-0.05f, 0.05f) : rng.Range(-0.15f, 1.15f);
                float length = rng.Range(0.07f, 0.15f);
                Strand(vs, ix, ref rng, heads, 0f, KindHair, lane, rng.Range(0f, 3.1f), rng.Range(0.1f, 0.45f),
                    Laps(rng.Range(0.14f, 0.26f), LanePath), ToneByDepth(Clamp01((depth + 0.3f) / 1.35f)) + rng.Range(-0.1f, 0.1f), depth,
                    length, rng.Range(0.007f, 0.011f), rng.Range(0.5f, 0.9f), Segments(length * LanePath, HairSegmentMetres, 28));
            }

            // Out-of-focus lights at several depths, riding the ribbons (so they follow the current) or scattered in
            // the open: the further from the plane of the heart, the bigger and softer.
            for (int b = 0; b < Bokehs; b++)
            {
                bool onRibbon = rng.Next() < 0.7f;
                int rb = Math.Min(Ribbons - 1, (int)(rng.Next() * Ribbons));
                float depth = onRibbon ? Clamp(ribbonDepth[rb] + rng.Range(-0.3f, 0.3f), -0.25f, 1.1f) : Lerp(-0.25f, 1.1f, (float)Math.Pow(rng.Next(), 0.85));
                float lane = onRibbon ? ribbonLane[rb] + rng.Range(-0.05f, 0.05f) : rng.Range(-0.15f, 1.15f);
                float blur = depth < 0.05f ? Clamp01((0.05f - depth) / 0.4f) : Clamp01((depth - 0.05f) / 1.0f);
                var t = new FlowStormVert
                {
                    F0 = rng.Next(), R0 = rng.Byte(), R1 = rng.Byte(), R2 = rng.Byte(), R3 = rng.Byte(),
                    Kind = KindBokeh, Laps = Laps(rng.Range(0.07f, 0.14f), LanePath), Lane = lane, Roll = rng.Range(0f, 3.1f),
                    Across = rng.Bell(), Thick = rng.Bell(), Width = onRibbon ? rng.Range(0.1f, 0.4f) : 0.4f,
                    Bright = 0.55f + 1.1f * (float)Math.Pow(rng.Next(), 2.0),
                    Length = 0f, Tone = BokehTone(ref rng), Depth = depth,
                    Size = (0.03f + 0.12f * blur) * rng.Range(0.7f, 1.3f)
                };
                Sprite(vs, ix, t);
            }

            // Stars: small until the treble wakes them, then a bright point with a cross of spikes. Most sit by a ribbon.
            for (int g = 0; g < Glints; g++)
            {
                bool onRibbon = rng.Next() < 0.75f;
                int rb = Math.Min(Ribbons - 1, (int)(rng.Next() * Ribbons));
                float depth = onRibbon ? Clamp(ribbonDepth[rb] + rng.Range(-0.2f, 0.2f), -0.3f, 1.0f) : Lerp(-0.3f, 1.0f, rng.Next());
                float lane = onRibbon ? ribbonLane[rb] + rng.Range(-0.04f, 0.04f) : rng.Range(-0.15f, 1.15f);
                var t = new FlowStormVert
                {
                    F0 = rng.Next(), R0 = rng.Byte(), R1 = rng.Byte(), R2 = rng.Byte(), R3 = rng.Byte(),
                    Kind = KindGlint, Laps = Laps(rng.Range(0.08f, 0.2f), LanePath), Lane = lane, Roll = rng.Range(0f, 3.1f),
                    Across = rng.Bell(), Thick = rng.Bell(), Width = onRibbon ? rng.Range(0.05f, 0.2f) : 0.45f, Bright = rng.Range(0.6f, 1.0f),
                    Length = 0f, Tone = rng.Next() < 0.3f ? rng.Range(0.05f, 0.4f) : rng.Range(0.6f, 1f), Depth = depth,
                    Size = rng.Range(0.03f, 0.065f)
                };
                Sprite(vs, ix, t);
            }

            // The lit heads of the strands that have one.
            for (int h = 0; h < heads.Count; h++) Sprite(vs, ix, heads[h]);

            // The hot heart of the first vortex (three layers), the sharp lights in the eyes of the other two and their haze.
            for (int c = 0; c < CoreLayers; c++)
                Sprite(vs, ix, new FlowStormVert { Kind = KindCore, Laps = 1f, Lane = c, Bright = 1f });

            // The rings of the kick.
            for (int k = 0; k < Rings; k++)
                Strip(vs, ix, new FlowStormVert { Kind = KindRing, Laps = 1f, Lane = k, Bright = 1f }, RingSegments);
        }

        /// <summary>Segments for a strand this long (m): about this long each, between 8 and max.</summary>
        static int Segments(float lengthMetres, float segmentMetres, int max) => Math.Max(8, Math.Min(max, (int)Math.Round(lengthMetres / segmentMetres)));

        static void Arms(List<FlowStormVert> vs, List<int> ix, ref Rng rng, List<FlowStormVert> heads, float kind, int arms, int strands, int halos,
            float width, float speed, float pathMetres, float toneFrom, float toneTo)
        {
            for (int arm = 0; arm < arms; arm++)
            {
                float turn = (arm + rng.Range(-0.04f, 0.04f)) / arms;
                for (int s = 0; s < strands; s++)
                {
                    float length = rng.Range(0.12f, 0.28f);
                    Strand(vs, ix, ref rng, heads, 0.18f, kind, turn, 0f, width, Laps(speed * rng.Range(0.85f, 1.15f), pathMetres),
                        rng.Range(toneFrom, toneTo), 0f, length, rng.Range(0.008f, 0.013f), rng.Range(0.7f, 1.2f), Segments(length * pathMetres, ArmSegmentMetres, 34));
                }

                for (int h = 0; h < halos; h++)
                {
                    float length = rng.Range(0.16f, 0.3f);
                    Strand(vs, ix, ref rng, heads, 0f, kind, turn, 0f, width * 1.2f, Laps(speed * rng.Range(0.85f, 1.15f), pathMetres),
                        rng.Range(toneFrom, toneTo), 0f, length, rng.Range(0.05f, 0.1f), rng.Range(0.1f, 0.18f), Segments(length * pathMetres, ArmSegmentMetres * 1.5f, 34));
                }
            }
        }

        // One comet: a strip of segments that share a path, a place across the ribbon and a head start. A strand with a
        // head sprite gets a copy of its numbers in "heads" (drawn after the strips).
        static void Strand(List<FlowStormVert> vs, List<int> ix, ref Rng rng, List<FlowStormVert> heads, float headChance, float kind,
            float lane, float roll, float width, int laps, float tone, float depth, float length, float size, float bright, int segments)
        {
            var t = new FlowStormVert
            {
                F0 = rng.Next(), R0 = rng.Byte(), R1 = rng.Byte(), R2 = rng.Byte(), R3 = rng.Byte(),
                Kind = kind, Laps = laps, Lane = lane, Roll = roll,
                Across = rng.Bell(), Thick = rng.Bell(), Width = width, Bright = bright * (kind != KindHair && headChance > 0f && rng.Next() < 0.08f ? 1.6f : 1f),
                Length = length, Tone = Clamp01(tone), Depth = depth, Size = size
            };
            Strip(vs, ix, t, segments);
            if (headChance > 0f && rng.Next() < headChance)
            {
                FlowStormVert h = t;
                h.Kind = KindHead;
                h.Length = kind;                  // sprites keep the kind of the path here
                h.Bright = rng.Range(0.7f, 1.1f);
                h.Size = rng.Range(0.016f, 0.03f);
                heads.Add(h);
            }
        }

        /// <summary>A strip of segments: vertex pairs along (0 = head, 1 = tail) on both sides.</summary>
        static void Strip(List<FlowStormVert> vs, List<int> ix, FlowStormVert template, int segments)
        {
            int first = vs.Count;
            for (int k = 0; k <= segments; k++)
            {
                for (int s = 0; s < 2; s++)
                {
                    FlowStormVert v = template;
                    v.Along = k / (float)segments;
                    v.Side = s == 0 ? -1f : 1f;
                    vs.Add(v);
                }
            }

            for (int k = 0; k < segments; k++)
            {
                int a = first + 2 * k;
                ix.Add(a); ix.Add(a + 1); ix.Add(a + 2);
                ix.Add(a + 1); ix.Add(a + 3); ix.Add(a + 2);
            }
        }

        /// <summary>One quad, corners at (-1,-1), (1,-1), (1,1), (-1,1).</summary>
        static void Sprite(List<FlowStormVert> vs, List<int> ix, FlowStormVert template)
        {
            int first = vs.Count;
            for (int c = 0; c < 4; c++)
            {
                FlowStormVert v = template;
                v.Along = c == 1 || c == 2 ? 1f : -1f;
                v.Side = c >= 2 ? 1f : -1f;
                vs.Add(v);
            }

            ix.Add(first); ix.Add(first + 1); ix.Add(first + 2);
            ix.Add(first); ix.Add(first + 2); ix.Add(first + 3);
        }
    }
    //LAYOUT-END
}
