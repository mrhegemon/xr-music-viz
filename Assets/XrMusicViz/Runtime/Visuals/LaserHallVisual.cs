using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A concert-hall laser show hung round the room. Three emitters, one low at each back corner and one high at the
    /// back, each fire a fan of twelve long beams, a very thin near white core in a saturated halo that ends in a small
    /// hot dot where it meets the far wall or the ceiling. The two low fans lean in and cross each other, so the
    /// middle of the picture is a lattice of bright flares that follows the beams as they swing. The fans sweep slowly
    /// through the space and every eight seconds or so the beams ease into a new pattern (together, in a wave, in
    /// pairs, in halves).
    /// The audio plays in layers. Each beam belongs to a slice of the spectrum: the bass on the lowest beam of each low
    /// fan and in the middle of the high one, the mids on the upper beams, the highs between. How bright a beam is and
    /// how far it reaches (2.5 to 5.5 metres) follow its slice, rising in about 0.05 s and falling in about a quarter of
    /// a second, and each slice is scaled to its own recent peak so the quiet highs of a dull track still play.
    /// The kick opens all three fans by a quarter (a little less on the high fan, which is the widest), surges every beam's
    /// reach by 15 percent, lifts its brightness and sends a ring of dots out across the back wall and a swell through the
    /// pool of light on the floor. The mids light the haze between the beams and the flares where beams cross. The highs
    /// light dust motes along the beams, set the treble lift of the outer beams and send pearls of light running out
    /// along single beams (on a rotating beam and no more than six a second). Each emitter has its own colour and drifts
    /// along the palette. In silence the fans keep sweeping slowly at about a third of full brightness.
    /// Nothing flashes: every change goes through a smoothing envelope, no beam is made to blink by a beat flag and a
    /// beam that would pass within a metre of the viewer's head fades out. Between its beams each fan holds a faint wedge
    /// of haze that thins out as the viewer comes close to the plane of the fan, so it never fills a headset view.
    /// Beams, dots, dust, glares, haze, crossings, wall rings and the floor pool are one static mesh of 1024 quads and 39
    /// triangles and the XrLaserHall vertex shader places them, so a tick only moves the 120 vectors it uploads. One
    /// draw call.
    /// </summary>
    public sealed class LaserHallVisual : VisualBase
    {
        const int Hubs = 3;
        const int PerHub = 12;
        const int Beams = Hubs * PerHub;
        const int Motes = 5;      // dust motes per beam
        const int Patterns = 4;
        const int Rings = 6;      // rings of dots on the back wall at once
        const int RingDots = 56;
        const int WedgeTriangles = PerHub + 1; // between neighbouring beams of a fan, and out to an edge on each side
        const float Turn = Mathf.PI * 2f;

        const float MinLength = 2.5f;     // metres: a beam with nothing in its slice
        const float LengthSpan = 3.0f;    // and how much further a full slice reaches
        const float Surge = 0.15f;        // a kick lengthens every beam by this much
        const float OscAmplitude = 8f;    // degrees: how far the pattern moves a beam off its place in the fan
        const float OscPeriod = 14f;
        const float PatternEvery = 8f;    // seconds from one pattern to the next
        const float PatternFade = 2.4f;   // seconds the change itself takes
        const float DustPeriod = 120f;    // the dust clock runs through whole turns of this
        const float QuietDust = 0.2f;     // how many dust motes are lit in silence: a few, drifting
        const float SparkLife = 0.38f;    // seconds a pearl takes to run out along its beam
        const float SparkGap = 0.16f;     // never more than six pearls a second
        const float RingLife = 3.8f;      // seconds a wall ring takes to grow and fade
        const float RingGap = 0.65f;      // never more than one and a half rings a second, and never more than six alive
        const float RingStart = 1.2f;     // metres: radius a ring starts at, and where it ends
        const float RingEnd = 6.2f;

        static readonly int BeamId = Shader.PropertyToID("_Beam");
        static readonly int HubId = Shader.PropertyToID("_Hub");
        static readonly int PlaneId = Shader.PropertyToID("_Plane");
        static readonly int RingId = Shader.PropertyToID("_Ring");
        static readonly int MoodId = Shader.PropertyToID("_Mood");
        static readonly int Mood2Id = Shader.PropertyToID("_Mood2");

        /// <summary>Where an emitter is, how its fan lies and how it moves and is coloured.</summary>
        struct HubSpec
        {
            public Vector3 Origin;
            public Vector3 First;      // direction of the first beam of the fan, at rest
            public Vector3 Last;       // and of the last
            public float Sweep;        // degrees the whole fan swings each way
            public float SweepPeriod;
            public float SweepPhase;   // radians
            public float Ramp;         // where on the palette
            public float DriftPeriod;
            public float Side;         // which way the colour changes across the fan
            public float Widen;        // how much a kick opens the fan
            public int Order;          // how the spectrum is laid along the fan, an index into Orders
        }

        /// <summary>A direction in the picture plane (degrees from +x, 90 is up) that leans lean toward the back wall.</summary>
        static Vector3 Dir(float degrees, float lean) =>
            new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad), lean);

        // The two low emitters stand in the lower corners of the hall and throw their fans up and across it, leaning
        // in so that the two cross in the middle. The high one hangs at the top back and throws its fan down and out
        // to both sides. Together they fill a flat window, corner to corner, and the planes stay two metres or more
        // from the head of a wearer in the middle of the room. The sweeps are set so that the fans are mirror images
        // of each other near the start of a show.
        static readonly HubSpec[] Specs =
        {
            new HubSpec { Origin = new Vector3(-3.2f, -3.0f, -2.3f), First = Dir(12f, 0.15f), Last = Dir(108f, 0.55f), Sweep = 12f, SweepPeriod = 26f, SweepPhase = -1.09f, Ramp = 0.04f, DriftPeriod = 47f, Side = 1f, Widen = 0.25f, Order = 0 },
            new HubSpec { Origin = new Vector3(3.2f, -3.0f, -2.3f), First = Dir(168f, 0.15f), Last = Dir(72f, 0.55f), Sweep = 12f, SweepPeriod = 26f, SweepPhase = -0.79f, Ramp = 0.92f, DriftPeriod = 59f, Side = -1f, Widen = 0.25f, Order = 1 },
            new HubSpec { Origin = new Vector3(0f, 2.3f, -2.6f), First = Dir(198f, 0.40f), Last = Dir(342f, 0.40f), Sweep = 12f, SweepPeriod = 31f, SweepPhase = -1.09f, Ramp = 0.34f, DriftPeriod = 71f, Side = 1f, Widen = 0.20f, Order = 2 }
        };

        // Which slice of the spectrum (0 is the lowest) beam i of a fan carries. The low fans carry the bass on their
        // lowest beams and the mids on their highest, with the highs between; the high fan carries the bass in its
        // middle and the highs on its edges.
        static readonly int[][] Orders =
        {
            new[] { 0, 1, 8, 2, 9, 3, 10, 4, 11, 5, 6, 7 },
            new[] { 1, 0, 2, 8, 3, 9, 4, 10, 5, 11, 7, 6 },
            new[] { 7, 11, 4, 9, 2, 0, 1, 3, 8, 5, 10, 6 }
        };

        static readonly int[] Sequence = { 0, 2, 1, 3 }; // together, pairs, wave, halves

        readonly Vector4[] _beam = new Vector4[Beams * 3];
        readonly Vector4[] _hub = new Vector4[Hubs];
        readonly Vector4[] _plane = new Vector4[Hubs];
        readonly Vector4[] _ring = new Vector4[Rings];
        readonly float[] _level = new float[Beams];
        readonly float[] _strength = new float[Beams];
        readonly float[] _spark = new float[Beams];
        readonly float[] _peak = new float[PerHub];
        readonly float[] _norm = new float[PerHub];
        readonly float[] _phaseCos = new float[Patterns * PerHub];
        readonly float[] _phaseSin = new float[Patterns * PerHub];
        readonly float[] _weight = new float[Patterns];
        readonly float[] _ringAge = new float[Rings];
        readonly float[] _ringStrength = new float[Rings];
        readonly float[] _ringTurn = new float[Rings];
        readonly Vector3[] _axis = new Vector3[Hubs];
        readonly Vector3[] _open = new Vector3[Hubs];
        readonly float[] _span = new float[Hubs];

        Mesh _mesh;
        Material _material;
        double _clock;
        float _quiet, _hitA, _punch, _surge, _openA, _openEnv, _mid, _treble, _energy;
        float _sinceSpark, _sinceRing, _prevHit, _ringSpin;
        int _sparkPtr;

        public override string Name => "Laser Hall";

        // The box a flat window is fitted to. The two low emitters sit in its lower corners and the high one at the top
        // middle, all clear of the edge of a window from 3:2 to 16:9 with room for a kick to open the fans.
        public override VisualFraming Framing => new VisualFraming(9f, -0.1f, 3f, StagePlacement.Room, 4.2f, 3.2f, 2.0f);

        protected override void OnBuild()
        {
            _clock = 0.0;
            _quiet = 1f;
            _hitA = _punch = _surge = _openA = _openEnv = _mid = _energy = 0f;
            _treble = QuietDust;
            _sinceSpark = _sinceRing = 0f;
            _prevHit = 0f;
            _ringSpin = 0f;
            _sparkPtr = 0;
            for (int b = 0; b < Beams; b++)
            {
                _level[b] = 0.3f;
                _strength[b] = 0.2f;
                _spark[b] = 0f;
                _beam[b * 3] = new Vector4(0f, 1f, 0f, MinLength); // a valid direction until the first tick
                _beam[b * 3 + 1] = Vector4.zero;
                _beam[b * 3 + 2] = Vector4.zero;
            }

            for (int g = 0; g < PerHub; g++)
            {
                _peak[g] = 0.35f;
                _norm[g] = 0f;
            }

            for (int r = 0; r < Rings; r++)
            {
                _ringAge[r] = 99f;
                _ringStrength[r] = 0f;
                _ringTurn[r] = 0f;
                _ring[r] = Vector4.zero;
            }

            for (int k = 0; k < Patterns; k++) _weight[k] = k == 0 ? 1f : 0f;

            // How each pattern offsets each beam of a fan: all the same, a wave along the fan, odd against even, one
            // half against the other.
            for (int i = 0; i < PerHub; i++)
            {
                for (int k = 0; k < Patterns; k++)
                {
                    float phase = 0f;
                    if (k == 1) phase = i * 0.62f;
                    else if (k == 2) phase = (i & 1) * Mathf.PI;
                    else if (k == 3) phase = i >= PerHub / 2 ? Mathf.PI : 0f;
                    _phaseCos[k * PerHub + i] = Mathf.Cos(phase);
                    _phaseSin[k * PerHub + i] = Mathf.Sin(phase);
                }
            }

            // The plane each fan opens in: its axis, the direction its beams spread along and the half angle between
            // its first and last beam.
            for (int h = 0; h < Hubs; h++)
            {
                HubSpec s = Specs[h];
                Vector3 first = s.First.normalized;
                Vector3 last = s.Last.normalized;
                Vector3 axis = (first + last).normalized;
                Vector3 open = (last - Vector3.Dot(last, axis) * axis).normalized;
                _axis[h] = axis;
                _open[h] = open;
                _span[h] = 0.5f * Mathf.Acos(Mathf.Clamp(Vector3.Dot(first, last), -1f, 1f)) * Mathf.Rad2Deg;

                // The shader thins the haze of a fan as the viewer nears the fan's plane, so it needs the plane's normal.
                Vector3 normal = Vector3.Cross(axis, open).normalized;
                _plane[h] = new Vector4(normal.x, normal.y, normal.z, 0f);
            }

            _mesh = BuildMesh();
            _material = OrbitalRamp.Create("XrMusicViz/LaserHall", Context != null ? Context.BarMaterial : null);
            _material.SetVectorArray(PlaneId, _plane);
            OrbitalRamp.Renderer("Laser Hall", Root, _mesh, _material);
            Upload(null);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_mesh == null || _material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            bool silent = features.Silent;
            float hit = silent ? 0f : features.BassHit;

            // Silence slows the whole show a little instead of freezing it.
            _quiet = Follow(_quiet, silent ? 1f : 0f, dt, 1.5f, 0.6f);
            _clock += dt * (1f - 0.4f * _quiet);

            // The kick. One quick envelope lifts the brightness, the glare and the pool of light and surges the
            // beams' reach; a second, slower pair of stages opens the fans, so a hit opens them over about a quarter of a
            // second and lets them close again over a few tenths, never as a flash.
            _hitA = Follow(_hitA, hit, dt, 0.04f, 0.22f);
            _punch = Follow(_punch, Mathf.Min(1f, 1.35f * _hitA), dt, 0.09f, 0.28f);
            _surge = Follow(_surge, Mathf.Min(1f, 1.3f * _hitA), dt, 0.07f, 0.30f);
            _openA = Follow(_openA, hit, dt, 0.10f, 0.26f);
            _openEnv = Follow(_openEnv, Mathf.Min(1f, 2f * _openA), dt, 0.16f, 0.32f);
            _mid = Follow(_mid, silent ? 0f : Mathf.Min(1f, 0.7f * features.Mid + 0.8f * features.MidHit), dt, 0.06f, 0.30f);
            _treble = Follow(_treble, silent ? QuietDust : Mathf.Min(1f, 0.15f + 1.3f * features.Treble + 0.9f * features.TrebleHit), dt, 0.05f, 0.30f);
            _energy = Follow(_energy, silent ? 0f : Mathf.Clamp01(features.Energy), dt, 0.6f, 0.9f);

            UpdatePearls(features, dt, silent);
            UpdateRings(hit, dt, silent);

            // The spectrum in twelve slices, low to high, each scaled to its own recent peak (the peak falls back by a
            // tenth a second) so a slice that is always quiet, like the top of most tracks, still moves its beams.
            int bandCount = features.BandCount;
            for (int g = 0; g < PerHub; g++)
            {
                float raw = SliceLevel(features, bandCount, g);
                if (!silent) _peak[g] = Mathf.Max(raw, _peak[g] - 0.10f * dt);
                _norm[g] = Mathf.Min(1f, Mathf.Pow(raw / Mathf.Max(_peak[g], 0.16f), 0.8f));
            }

            // Which pattern the beams are in: one for eight seconds or so, then eased into the next.
            int slot = (int)(_clock / PatternEvery);
            float within = (float)(_clock - slot * (double)PatternEvery);
            float mix = Smooth(PatternEvery - PatternFade, PatternEvery, within);
            for (int k = 0; k < Patterns; k++) _weight[k] = 0f;
            _weight[Sequence[slot % Patterns]] += 1f - mix;
            _weight[Sequence[(slot + 1) % Patterns]] += mix;

            float oscTurn = Turn * (float)((_clock % OscPeriod) / OscPeriod);
            float oscSin = Mathf.Sin(oscTurn);
            float oscCos = Mathf.Cos(oscTurn);
            float idleTurn = Turn * (float)((_clock % 16.0) / 16.0);
            float lift = 1f + 0.45f * _punch;
            float reach = 1f + Surge * _surge;

            for (int h = 0; h < Hubs; h++)
            {
                HubSpec spec = Specs[h];
                Vector3 axis = _axis[h];
                Vector3 open = _open[h];
                int[] order = Orders[spec.Order];
                float widen = 1f + spec.Widen * _openEnv;
                float sweepTurn = Turn * (float)((_clock % spec.SweepPeriod) / spec.SweepPeriod);
                float sweep = spec.Sweep * Mathf.Sin(sweepTurn + spec.SweepPhase);

                for (int i = 0; i < PerHub; i++)
                {
                    int b = h * PerHub + i;
                    float f = (i - (PerHub - 1) * 0.5f) / ((PerHub - 1) * 0.5f);

                    float oc = 0f;
                    float os = 0f;
                    for (int k = 0; k < Patterns; k++)
                    {
                        oc += _weight[k] * _phaseCos[k * PerHub + i];
                        os += _weight[k] * _phaseSin[k * PerHub + i];
                    }

                    // Where the beam points: in the plane of its fan, off the axis by the sweep, its place in the
                    // fan (opened a little wider by a kick) and the pattern.
                    float osc = OscAmplitude * (oscSin * oc + oscCos * os);
                    float psi = (sweep + (_span[h] * f + osc) * widen) * Mathf.Deg2Rad;
                    Vector3 d = axis * Mathf.Cos(psi) + open * Mathf.Sin(psi);

                    // The slice of the spectrum it belongs to sets how bright it is and how far it reaches. Each kind
                    // of hit adds to the slices it belongs to: the kick to the low ones, the mids to the middle ones and
                    // the treble to the top ones.
                    int slice = order[i];
                    float u = slice / (PerHub - 1f);
                    float mu = (u - 0.5f) / 0.25f;
                    float target;
                    if (silent)
                    {
                        target = 0.30f + 0.05f * Mathf.Sin(idleTurn + b * 0.9f);
                    }
                    else
                    {
                        float boost = 0.45f * hit * (1f - u) * (1f - u)
                            + 0.35f * features.MidHit * Mathf.Exp(-mu * mu)
                            + 0.55f * features.TrebleHit * Smooth(0.5f, 0.9f, u);
                        target = Mathf.Min(1f, _norm[slice] + boost);
                    }

                    float level = Follow(_level[b], target, dt, 0.04f, 0.20f + 0.10f * u);
                    _level[b] = level;
                    float shaped = Mathf.Clamp01(level) * (0.6f + 0.4f * Mathf.Clamp01(level));
                    float floor = 0.10f + 0.14f * u;
                    float spark = _spark[b];

                    float strength = (floor + (1f - floor) * shaped) * lift * (1f + 0.5f * spark);
                    float tip = Smooth(0.30f, 0.85f, shaped) * (1f + 0.8f * spark);
                    _strength[b] = strength;
                    _beam[b * 3] = new Vector4(d.x, d.y, d.z, (MinLength + LengthSpan * shaped) * reach);
                    _beam[b * 3 + 2] = new Vector4(tip * Mathf.Min(strength, 1.3f), spark, 0f, 0f);
                }
            }

            Upload(palette);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        /// <summary>The mean of slice g of twelve over the lower 84 percent of the bands.</summary>
        static float SliceLevel(AudioFeatures features, int bandCount, int g)
        {
            float from = g / (float)PerHub * 0.84f * bandCount;
            float to = (g + 1f) / PerHub * 0.84f * bandCount;
            int first = Mathf.Clamp(Mathf.FloorToInt(from), 0, bandCount - 1);
            int last = Mathf.Max(first + 1, Mathf.Min(bandCount, Mathf.CeilToInt(to)));
            float sum = 0f;
            for (int n = first; n < last; n++) sum += features.Bands[n];
            return sum / (last - first);
        }

        /// <summary>
        /// Pearls of light that run out along a beam. A treble beat starts one on the next beam of a rotating order
        /// that visits every beam before it comes back (the beat only starts a pearl, it never makes a beam blink),
        /// and in silence one starts now and then.
        /// </summary>
        void UpdatePearls(AudioFeatures features, float dt, bool silent)
        {
            for (int b = 0; b < Beams; b++) _spark[b] = Mathf.Max(0f, _spark[b] - dt / SparkLife);
            _sinceSpark += dt;
            bool start = silent ? _sinceSpark > 2.2f : features.TrebleBeat && _sinceSpark > SparkGap;
            if (!start) return;
            _spark[_sparkPtr] = 1f;
            _sparkPtr = (_sparkPtr + 13) % Beams;
            _sinceSpark = 0f;
        }

        /// <summary>
        /// The rings of dots on the back wall. A kick (the rise of the kick envelope) sends a ring out from the middle,
        /// growing over a couple of seconds and thinning out as it goes; in silence one goes out every few seconds.
        /// </summary>
        void UpdateRings(float hit, float dt, bool silent)
        {
            _sinceRing += dt;
            bool rose = hit > _prevHit + 0.2f && hit > 0.5f;
            _prevHit = hit;
            int oldest = 0;
            for (int r = 0; r < Rings; r++)
            {
                _ringAge[r] += dt;
                if (_ringAge[r] > _ringAge[oldest]) oldest = r;
            }

            float spawn = 0f;
            if (rose && _sinceRing > RingGap) spawn = 0.55f + 0.45f * hit;
            else if (silent && _sinceRing > 3.4f) spawn = 0.45f;
            if (spawn > 0f)
            {
                _ringAge[oldest] = 0f;
                _ringStrength[oldest] = spawn;
                _ringSpin += 0.7f;
                _ringTurn[oldest] = _ringSpin;
                _sinceRing = 0f;
            }

            for (int r = 0; r < Rings; r++)
            {
                float a = _ringAge[r] / RingLife;
                if (a >= 1f)
                {
                    _ring[r] = Vector4.zero;
                    continue;
                }

                float e = a * a * (3f - 2f * a);
                float strength = _ringStrength[r] * Smooth(0f, 0.08f, a) * (1f - Smooth(0.45f, 1f, a));
                _ring[r] = new Vector4(Mathf.Lerp(RingStart, RingEnd, e), strength, _ringTurn[r] + 0.12f * _ringAge[r], 0f);
            }
        }

        void Upload(Palette palette)
        {
            for (int h = 0; h < Hubs; h++)
            {
                HubSpec spec = Specs[h];
                float drift = 0.08f * Mathf.Sin(Turn * (float)((_clock % spec.DriftPeriod) / spec.DriftPeriod) + h * 2.1f);
                for (int i = 0; i < PerHub; i++)
                {
                    int b = h * PerHub + i;
                    float f = (i - (PerHub - 1) * 0.5f) / ((PerHub - 1) * 0.5f);
                    Vector4 ink = Ink(palette, spec.Ramp + drift + 0.07f * spec.Side * f);
                    _beam[b * 3 + 1] = new Vector4(ink.x, ink.y, ink.z, _strength[b]);
                }

                Vector3 o = spec.Origin;
                _hub[h] = new Vector4(o.x, o.y, o.z, 0.85f + 0.35f * _punch + 0.1f * _energy);
            }

            _material.SetVectorArray(BeamId, _beam);
            _material.SetVectorArray(HubId, _hub);
            _material.SetVectorArray(RingId, _ring);
            _material.SetVector(MoodId, new Vector4((float)((_clock % DustPeriod) / DustPeriod), _treble, _punch, _quiet));
            _material.SetVector(Mood2Id, new Vector4(_mid, 0f, 0f, 0f));
        }

        /// <summary>
        /// A palette colour as laser light: its hue pushed to the most saturated it will go and its strength lifted
        /// so every stop of the ramp reads, in linear space.
        /// </summary>
        static Vector4 Ink(Palette palette, float t)
        {
            Color c = palette != null ? palette.Sample(t) : new Color(0.55f, 0.2f, 1f);
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (peak < 1e-4f) return new Vector4(1f, 1f, 1f, 1f);
            float r = Mathf.Max(0f, peak + (c.r - peak) * 1.12f);
            float g = Mathf.Max(0f, peak + (c.g - peak) * 1.12f);
            float b = Mathf.Max(0f, peak + (c.b - peak) * 1.12f);
            float gain = (0.7f + 0.3f * peak) / Mathf.Max(r, Mathf.Max(g, b));
            Color v = CreatureDraw.ToVertex(new Color(r * gain, g * gain, b * gain, 1f));
            return new Vector4(v.r, v.g, v.b, 1f);
        }

        /// <summary>Frame rate independent smoothing with separate rise and fall times (seconds).</summary>
        static float Follow(float current, float target, float dt, float rise, float fall)
        {
            float tau = target > current ? rise : fall;
            return current + (target - current) * (1f - Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f)));
        }

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        // ---- the mesh ----

        /// <summary>A tiny deterministic random source, so the dust is the same every time the hall is built.</summary>
        struct Rng
        {
            uint _state;

            public Rng(uint seed)
            {
                _state = seed == 0 ? 1u : seed;
            }

            public float Next()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return (_state & 0xFFFFFFu) / 16777216f;
            }
        }

        /// <summary>
        /// The vertices only say what each piece is, the shader places them. Per vertex, uv0 is (x, y, kind, id) and
        /// uv1 is (seed, speed, gate, size) for a mote, (second beam) for a crossing, (share of the ring) for a wall
        /// dot and (second barycentric, edge) for a corner of the haze. Kinds: 0 beam strip, 1 hot dot, 2 dust mote,
        /// 3 emitter glare, 4 haze, 5 crossing flare, 6 wall ring dot, 7 pool of light on the floor.
        /// </summary>
        static Mesh BuildMesh()
        {
            const int crossings = 3 * PerHub * PerHub;
            int quads = Beams * 2 + Beams * Motes + Hubs + crossings + Rings * RingDots + 1;
            int triangles = Hubs * WedgeTriangles;
            int vertexCount = quads * 4 + triangles * 3;
            var position = new Vector3[vertexCount];
            var uv0 = new Vector4[vertexCount];
            var uv1 = new Vector4[vertexCount];
            var indices = new int[quads * 6 + triangles * 3];
            var random = new Rng(55);

            int q = 0;
            for (int b = 0; b < Beams; b++) AddQuad(uv0, uv1, indices, q++, 0f, b, Vector4.zero);
            for (int b = 0; b < Beams; b++) AddQuad(uv0, uv1, indices, q++, 1f, b, Vector4.zero);
            for (int b = 0; b < Beams; b++)
            {
                for (int j = 0; j < Motes; j++)
                {
                    float seed = (j + random.Next()) / Motes;
                    float speed = 4f + Mathf.Floor(random.Next() * 6f);   // whole turns of the dust clock, so it loops
                    float gate = 0.03f + 0.85f * (j + random.Next()) / Motes;
                    float size = random.Next();
                    AddQuad(uv0, uv1, indices, q++, 2f, b, new Vector4(seed, speed, gate, size));
                }
            }

            for (int h = 0; h < Hubs; h++) AddQuad(uv0, uv1, indices, q++, 3f, h, Vector4.zero);

            // Every pair of beams from two different fans: the shader finds where the two come closest and lights a
            // flare there if they pass near each other.
            for (int ha = 0; ha < Hubs - 1; ha++)
            {
                for (int hb = ha + 1; hb < Hubs; hb++)
                {
                    for (int i = 0; i < PerHub; i++)
                        for (int j = 0; j < PerHub; j++)
                            AddQuad(uv0, uv1, indices, q++, 5f, ha * PerHub + i, new Vector4(hb * PerHub + j, 0f, 0f, 0f));
                }
            }

            for (int r = 0; r < Rings; r++)
                for (int j = 0; j < RingDots; j++)
                    AddQuad(uv0, uv1, indices, q++, 6f, r, new Vector4(j / (float)RingDots, 0f, 0f, 0f));

            AddQuad(uv0, uv1, indices, q++, 7f, 0, Vector4.zero);

            // The haze of each fan, a triangle fan from the emitter: one triangle between each pair of neighbouring
            // beams, and one more at each end that runs out to an invisible beam beyond the last. A corner says in
            // uv0.x whether it is the emitter (0) or the end of a beam (1), in uv0.y which beam beyond the fan it is
            // (-1 and 1 are the invisible ones), in uv1.x how much of the triangle is toward its second beam (that is
            // what the shader needs to give each beam a bright core of haze) and in uv1.y whether the triangle is the
            // first (-1) or the last (1) of the fan, which the shader fades out toward the invisible beam.
            int firstVertex = quads * 4;
            int firstIndex = quads * 6;
            for (int h = 0; h < Hubs; h++)
            {
                for (int n = 0; n < WedgeTriangles; n++)
                {
                    int low = n - 1;
                    int high = n;
                    float edge = n == 0 ? -1f : (n == WedgeTriangles - 1 ? 1f : 0f);
                    int v = firstVertex;
                    uv0[v] = new Vector4(0f, 0f, 4f, h * PerHub);
                    uv0[v + 1] = WedgeTail(h, low);
                    uv0[v + 2] = WedgeTail(h, high);
                    uv1[v] = new Vector4(0f, edge, 0f, 0f);
                    uv1[v + 1] = new Vector4(0f, edge, 0f, 0f);
                    uv1[v + 2] = new Vector4(1f, edge, 0f, 0f);
                    for (int c = 0; c < 3; c++) indices[firstIndex + c] = v + c;
                    firstVertex += 3;
                    firstIndex += 3;
                }
            }

            var mesh = new Mesh { name = "Laser Hall", indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = position;
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(indices, 0, false);
            // The vertices only describe the pieces, the shader places them, so the box has to be given. It holds the
            // beams at their full length and the haze beyond the edge beams at any moment of the show. Its middle is
            // where the gallery stills point their camera, so the hall fills them.
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0.5f), new Vector3(11.4f, 13.6f, 13f));
            return mesh;
        }

        /// <summary>The end of beam i of a fan as a corner of its haze. Beam -1 and beam PerHub are the edges beyond the fan.</summary>
        static Vector4 WedgeTail(int hub, int i)
        {
            if (i < 0) return new Vector4(1f, -1f, 4f, hub * PerHub);
            if (i >= PerHub) return new Vector4(1f, 1f, 4f, hub * PerHub + PerHub - 1);
            return new Vector4(1f, 0f, 4f, hub * PerHub + i);
        }

        static void AddQuad(Vector4[] uv0, Vector4[] uv1, int[] indices, int quad, float kind, int id, Vector4 extra)
        {
            int v = quad * 4;
            for (int c = 0; c < 4; c++)
            {
                float x = (c & 1) == 0 ? -1f : 1f;
                float y = (c & 2) == 0 ? -1f : 1f;
                // A strip's y is which end it is at: 0 at the emitter, 1 at the far end.
                if (kind == 0f) y = (c & 2) == 0 ? 0f : 1f;
                uv0[v + c] = new Vector4(x, y, kind, id);
                uv1[v + c] = extra;
            }

            int t = quad * 6;
            indices[t] = v;
            indices[t + 1] = v + 2;
            indices[t + 2] = v + 1;
            indices[t + 3] = v + 1;
            indices[t + 4] = v + 2;
            indices[t + 5] = v + 3;
        }
    }
}
