using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A pendulum wave hung from a jewelled crown. Twenty-four pendulums swing in and out, each a shade faster
    /// than the last (long and slow at the back, short and quick in front, matched left and right), so waves,
    /// splits and crosses travel round the ring and line up again every thirty seconds. A glowing thread runs
    /// through the beads and burns brightest where they are swung out, so the wave shows as light travelling round
    /// the hem. A kick throws every bead outward and sends a light down the rods; mids run a flare round the crown's
    /// jewels; highs shed sparks from the beads. Each bead follows its own slice of the spectrum (lows on the long ones).
    /// The whole piece is one mesh in one draw (XrPendulumCrown.shader): the rods, hem, trails, beads, jewels and
    /// sparks are all moved on the GPU from a few small arrays.
    /// </summary>
    public sealed class PendulumCrownVisual : VisualBase
    {
        const int Count = 24;
        const int Pairs = Count / 2 + 1;     // 0 at the back to 12 in front
        const float Ring = 0.74f;
        const float PivotY = 0.45f;
        const float Longest = 1.02f;
        const float Limit = 0.55f;           // radians; the shader has the same number
        const float KickSeconds = 2f;        // a kick's swing dies away over this
        const float ThrowMeters = 0.07f;     // how far a beat throws every bead outward
        const float PulseSeconds = 0.2f;     // for the light to run down a rod
        const float BeatGap = 0.34f;         // at most three beats a second, whatever the analyzer allows
        const float ApexY = PivotY + 0.55f;
        const float VeilStrength = 0.8f;     // 0 leaves the skirt of light out
        const float TrailSeconds = 0.22f;    // how far back a bead's comet tail reaches
        const int Slots = Count + 1;         // the beads, then the jewel at the top
        const int FramePoints = 49;
        const int ArchPoints = 17;
        const int HemSteps = 6;
        const int TrailPoints = 8;
        const int Sparks = 32;

        // Kinds of vertex, the same numbers as in the shader.
        const float KindFrame = 0f;
        const float KindRod = 1f;
        const float KindHem = 2f;
        const float KindTrail = 3f;
        const float KindBead = 4f;
        const float KindJewel = 5f;
        const float KindSpark = 6f;
        const float KindVeil = 7f;

        static readonly int BobId = Shader.PropertyToID("_Bob");
        static readonly int HueId = Shader.PropertyToID("_Hue");
        static readonly int LiveId = Shader.PropertyToID("_Live");
        static readonly int SparkId = Shader.PropertyToID("_Spark");
        static readonly int SparkTintId = Shader.PropertyToID("_SparkTint");
        static readonly int RunId = Shader.PropertyToID("_Run");
        static readonly int GoldId = Shader.PropertyToID("_Gold");
        static readonly int BandId = Shader.PropertyToID("_Band");
        static readonly int RodId = Shader.PropertyToID("_Rod");
        static readonly int LookId = Shader.PropertyToID("_Look");
        static readonly int TurnId = Shader.PropertyToID("_Turn");

        struct Pendulum
        {
            public Vector3 Pivot, Out, Bob;
            public float Length, Hz, Kick, KickSpeed, Level, Flash, Angle, Swing, Speed;
            public int Pair;
            public Color Color;
        }

        struct Spark
        {
            public Vector3 At, Velocity;
            public Vector4 Tint;
            public float Age, Life, Size;
        }

        readonly Pendulum[] _pendulums = new Pendulum[Count];
        readonly Spark[] _motes = new Spark[Sparks];
        readonly Vector4[] _bob = new Vector4[Slots];
        readonly Vector4[] _hue = new Vector4[Slots];
        readonly Vector4[] _live = new Vector4[Slots];
        readonly Vector4[] _sparkAt = new Vector4[Sparks];
        readonly Vector4[] _sparkTint = new Vector4[Sparks];

        Transform _crown;
        Material _material;
        Mesh _mesh;
        MobileRandom _random;
        float _time, _wave, _amplitude, _sparkClock, _lastSpark, _runAt, _runStrength, _head;
        float _lastBeat, _hit, _throw, _pulseAt, _pulseStrength, _pulseHead;
        int _nextSpark;
        bool _reverse, _pulseLanded;

        public override string Name => "Pendulum Crown";

        // The box is what the flat-screen camera fits, so the crown fills the screen instead of being fitted by the
        // sphere around its widest swing. The sphere still places it for the headset and phone.
        public override VisualFraming Framing =>
            new VisualFraming(1.25f, 0.3f, 13f, StagePlacement.Floating, 1.2f, 0.92f, 0.4f);

        protected override void OnBuild()
        {
            _time = _wave = _sparkClock = _runStrength = _head = _hit = _throw = _pulseStrength = 0f;
            _amplitude = 0.2f;
            _runAt = _lastBeat = _pulseAt = _lastSpark = -10f;
            _nextSpark = 0;
            _reverse = false;
            _pulseLanded = true;
            _random = new MobileRandom(0xC0FFEE11u);
            System.Array.Clear(_motes, 0, Sparks);

            _crown = new GameObject("Pendulum Crown").transform;
            _crown.SetParent(Root, false);

            for (int i = 0; i < Count; i++)
            {
                float angle = i / (float)Count * MobileKit.Turn;   // 0 is at the back
                int pair = Mathf.Min(i, Count - i);
                // A real pendulum wave: pair k swings 20 + k times in thirty seconds, its length set to match.
                float ratio = 20f / (20f + pair);
                var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var pendulum = new Pendulum
                {
                    Out = outward,
                    Pivot = outward * Ring + Vector3.up * PivotY,
                    Pair = pair,
                    Hz = (20f + pair) / 30f,
                    Length = Longest * ratio * ratio
                };
                pendulum.Bob = pendulum.Pivot + Vector3.down * pendulum.Length;
                _pendulums[i] = pendulum;
            }

            _material = MobileKit.ShaderMaterial("XrMusicViz/PendulumCrown");
            _mesh = BuildMesh();
            MobileKit.AddMesh(_crown, "Pendulum Crown Light", _mesh, _material);
            if (_material != null) _material.SetVector(TurnId, new Vector4(0f, 1f, 0f, 0f));
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_crown == null || _material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _time += dt;
            _wave = Mathf.Repeat(_wave + dt, 30f);   // every pendulum is back in step after thirty seconds
            bool silent = features.Silent;

            float sway = 24f * Mathf.Deg2Rad * Mathf.Sin(_time * 0.12f);   // the shader turns the crown, so its bounds stay tight
            _amplitude = MobileKit.Follow(_amplitude,
                silent ? 0.2f : 0.18f + 0.17f * features.Energy + 0.06f * features.Loudness, dt, 0.5f, 0.9f);

            if (features.Beat && !silent && _time - _lastBeat >= BeatGap)
            {
                _lastBeat = _time;
                _hit = Mathf.Max(0.55f, features.BassHit);
                Kick(0.55f + 0.45f * features.BeatStrength);
            }

            _hit *= Mathf.Exp(-dt / 0.18f);
            _throw = MobileKit.Follow(_throw, silent ? 0f : _hit, dt, 0.05f, 0.12f);

            if (features.MidBeat && !silent && _time - _runAt > 0.5f)
            {
                _runAt = _time;
                _runStrength = 0.6f + 0.4f * features.MidHit;
                _reverse = !_reverse;
            }

            _pulseHead = (_time - _pulseAt) / PulseSeconds;
            if (!_pulseLanded && _pulseHead >= 1f)
            {
                _pulseLanded = true;
                for (int p = 0; p < Count; p++) _pendulums[p].Flash = Mathf.Max(_pendulums[p].Flash, _pulseStrength);
            }

            for (int i = 0; i < Count; i++) Swing(features, palette, i, dt, silent);

            Sparkle(features, dt, silent);
            StepSparks(dt);

            // The light running round the crown never jumps: a mid onset only changes how bright it is and which
            // way it goes.
            _head = Mathf.Repeat(_head + (silent ? 0.09f : _reverse ? -1.4f : 1.4f) * dt, 1f);
            float runAge = _time - _runAt;
            float power = silent ? 0.4f : _runStrength * Mathf.Clamp01(1.6f - runAge * 1.8f);

            Color gold = MobileKit.Tone(palette, 0.9f);
            Color band = MobileKit.Tone(palette, 0.72f);
            float shine = 0.72f + 0.2f * features.Mid + 0.15f * features.MidHit;

            _bob[Count] = new Vector4(0f, ApexY, 0f, 0.052f + 0.014f * _hit);
            _hue[Count] = MobileKit.Linear(gold, _hit);
            _live[Count] = new Vector4(0.45f + 0.35f * features.Mid, 0f, 0f, 0f);

            _material.SetVectorArray(BobId, _bob);
            _material.SetVectorArray(HueId, _hue);
            _material.SetVectorArray(LiveId, _live);
            _material.SetVectorArray(SparkId, _sparkAt);
            _material.SetVectorArray(SparkTintId, _sparkTint);
            _material.SetVector(RunId, new Vector4(_head, power, shine, _hit));
            _material.SetVector(GoldId, MobileKit.Linear(gold, 1f));
            _material.SetVector(BandId, MobileKit.Linear(band, 1f));
            _material.SetVector(RodId, new Vector4(_pulseHead, _pulseHead < 1.4f ? _pulseStrength : 0f,
                0.5f + 0.2f * features.Mid, 0f));
            _material.SetVector(LookId, new Vector4(VeilStrength, TrailSeconds, 0.9f, 0.62f));
            _material.SetVector(TurnId, new Vector4(Mathf.Sin(sway), Mathf.Cos(sway), 0f, 0f));
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
            _crown = null;
        }

        void Kick(float strength)
        {
            for (int i = 0; i < Count; i++)
            {
                _pendulums[i].KickSpeed += MobileKit.Turn * _pendulums[i].Hz * (0.035f + 0.05f * strength);
            }

            _pulseAt = _time;
            _pulseStrength = strength;
            _pulseLanded = false;
        }

        // The rod angle is a spring about straight down, plus the throw of the last beat. The soft limit lets a big
        // swing slow into the end instead of stopping dead.
        static float Soft(float swing)
        {
            float over = swing / Limit;
            return swing / Mathf.Sqrt(Mathf.Sqrt(1f + over * over * over * over));
        }

        void Swing(AudioFeatures features, Palette palette, int i, float dt, bool silent)
        {
            ref Pendulum p = ref _pendulums[i];
            float w = MobileKit.Turn * p.Hz;
            MobileKit.Spring(ref p.Kick, ref p.KickSpeed, p.Hz, 1f / (KickSeconds * w), dt);
            float reach = w * 0.3f;
            p.KickSpeed = Mathf.Clamp(p.KickSpeed, -reach, reach);
            p.Kick = Mathf.Clamp(p.Kick, -0.3f, 0.3f);

            // Positive angles swing outward. The rod is always exactly as long as the bead is far. The throw comes
            // after the limit, so a beat is never squashed away.
            float phase = w * _wave;
            p.Swing = _amplitude * Mathf.Cos(phase) + p.Kick;
            p.Speed = -_amplitude * w * Mathf.Sin(phase) + p.KickSpeed;
            p.Angle = Soft(p.Swing) + ThrowMeters / p.Length * _throw;
            p.Bob = p.Pivot + p.Out * (Mathf.Sin(p.Angle) * p.Length) + Vector3.down * (Mathf.Cos(p.Angle) * p.Length);

            float level = silent
                ? 0.25f + 0.15f * Mathf.Sin(_time * 1.2f - p.Pair * 0.5f)
                : MobileKit.Heard(features, p.Pair / (float)Pairs, (p.Pair + 1f) / Pairs);
            p.Level = MobileKit.Follow(p.Level, level, dt, 0.04f, 0.18f);
            p.Flash *= Mathf.Exp(-dt / 0.2f);
            p.Color = MobileKit.Tone(palette, 0.04f + 0.92f * p.Pair / (Pairs - 1f));

            float radius = 0.042f + 0.018f * p.Level + 0.008f * p.Flash;
            _bob[i] = new Vector4(p.Bob.x, p.Bob.y, p.Bob.z, radius);
            _hue[i] = MobileKit.Linear(p.Color, p.Flash);
            _live[i] = new Vector4(p.Level, p.Angle, p.Swing, p.Speed);
        }

        void Sparkle(AudioFeatures features, float dt, bool silent)
        {
            _sparkClock += dt * (silent ? 1.5f : 1f + 14f * features.Treble);
            if (features.TrebleBeat && !silent && _time - _lastSpark >= BeatGap)
            {
                _lastSpark = _time;
                _sparkClock += 8f;
            }

            while (_sparkClock >= 1f)
            {
                _sparkClock -= 1f;
                Pendulum p = _pendulums[_random.Index(Count)];
                ref Spark spark = ref _motes[_nextSpark];
                _nextSpark = (_nextSpark + 1) % Sparks;
                spark.At = p.Bob;
                spark.Velocity = new Vector3(_random.Range(-0.18f, 0.18f), _random.Range(-0.06f, 0.2f), _random.Range(-0.18f, 0.18f));
                spark.Tint = MobileKit.Linear(MobileKit.Pale(p.Color, 0.55f), 1f);
                spark.Size = _random.Range(0.06f, 0.1f);
                spark.Life = _random.Range(0.4f, 0.8f);
                spark.Age = 0f;
            }
        }

        void StepSparks(float dt)
        {
            float keep = Mathf.Exp(-1.4f * dt);
            for (int i = 0; i < Sparks; i++)
            {
                ref Spark spark = ref _motes[i];
                if (spark.Age >= spark.Life)
                {
                    _sparkAt[i] = Vector4.zero;
                    continue;
                }

                spark.Age += dt;
                spark.Velocity.x *= keep;
                spark.Velocity.y = spark.Velocity.y * keep - 0.15f * dt;
                spark.Velocity.z *= keep;
                spark.At += spark.Velocity * dt;
                float k = Mathf.Clamp01(spark.Age / spark.Life);
                _sparkAt[i] = new Vector4(spark.At.x, spark.At.y, spark.At.z, spark.Size * (1f - 0.35f * k));
                Vector4 tint = spark.Tint;
                tint.w = Mathf.Min(1f, k * 8f) * (1f - k * k);
                _sparkTint[i] = tint;
            }
        }

        // Where the pivots hang: a point on the ring, fractional for a point between two pivots.
        static Vector3 RingPoint(float k)
        {
            float angle = k / Count * MobileKit.Turn;
            return new Vector3(Mathf.Sin(angle) * Ring, PivotY, Mathf.Cos(angle) * Ring);
        }

        // The crown's rings: a double band and a row of points between the pivots.
        static Vector3 BandPoint(int line, int n)
        {
            float angle = n / (float)(FramePoints - 1) * MobileKit.Turn;
            float y = line == 0 ? PivotY : line == 1 ? PivotY + 0.065f : (n & 1) == 1 ? PivotY + 0.19f : PivotY + 0.065f;
            return new Vector3(Mathf.Sin(angle) * Ring, y, Mathf.Cos(angle) * Ring);
        }

        // Four arches rising from the band to the jewel at the top.
        static Vector3 ArchPoint(int arch, int n)
        {
            float angle = (arch + 0.5f) / 4f * MobileKit.Turn;
            float rise = n / (float)(ArchPoints - 1) * Mathf.PI * 0.5f;
            float radius = Ring * Mathf.Cos(rise);
            return new Vector3(Mathf.Sin(angle) * radius, PivotY + 0.065f + 0.46f * Mathf.Sin(rise), Mathf.Cos(angle) * radius);
        }

        // Everything is in the one mesh, in the order it is drawn (roughly back to front, the brightest last).
        // The shader places the moving parts from the arrays; what is stored here is only a fixed anchor, an index
        // and a size.
        Mesh BuildMesh()
        {
            var mesh = new HangingLightMesh();

            // A faint skirt of light from the pivots to the hem.
            for (int i = 0; i < Count; i++)
            {
                for (int s = 0; s < HemSteps; s++)
                {
                    float s0 = s / (float)HemSteps;
                    float s1 = (s + 1) / (float)HemSteps;
                    mesh.Strip(KindVeil, i, RingPoint(i + s0), RingPoint(i + s1), Vector3.zero, 0f, 0f, s0, s1, 0f);
                }
            }

            // Comet tails: where each bead has just been.
            for (int i = 0; i < Count; i++)
            {
                Vector3 pivot = _pendulums[i].Pivot;
                Vector3 reach = _pendulums[i].Out * _pendulums[i].Length;
                for (int n = 0; n < TrailPoints - 1; n++)
                {
                    mesh.Strip(KindTrail, i, pivot, pivot, reach, n / (TrailPoints - 1f), (n + 1) / (TrailPoints - 1f), 0f, 0f, 0.014f);
                }
            }

            // The hem: one thread through all the beads, so the wave shows as a line of light.
            for (int i = 0; i < Count; i++)
            {
                for (int s = 0; s < HemSteps; s++)
                {
                    mesh.Strip(KindHem, i, Vector3.zero, Vector3.zero, Vector3.zero, 0f, 0f, s / (float)HemSteps, (s + 1) / (float)HemSteps, 0.0105f);
                }
            }

            for (int i = 0; i < Count; i++)
            {
                mesh.Strip(KindRod, i, _pendulums[i].Pivot, _pendulums[i].Pivot, Vector3.zero, 0f, 1f, 0f, 0f, 0.0055f);
            }

            // The beads go in before the crown, so the near side of the band passes in front of the beads at the back.
            for (int i = 0; i < Count; i++) mesh.Sprite(KindBead, i, Vector3.zero);

            // The crown: a double band, a row of points between the pivots, and four arches to the top jewel.
            float[] widths = { 0.013f, 0.0085f, 0.006f };
            for (int line = 0; line < 3; line++)
            {
                for (int n = 0; n < FramePoints - 1; n++)
                {
                    Vector3 a = BandPoint(line, n);
                    Vector3 b = BandPoint(line, n + 1);
                    mesh.Strip(KindFrame, line, a, b, (b - a).normalized, n / (FramePoints - 1f), (n + 1) / (FramePoints - 1f), 0f, 0f, widths[line]);
                }
            }

            for (int arch = 0; arch < 4; arch++)
            {
                for (int n = 0; n < ArchPoints - 1; n++)
                {
                    Vector3 a = ArchPoint(arch, n);
                    Vector3 b = ArchPoint(arch, n + 1);
                    mesh.Strip(KindFrame, 3 + arch, a, b, (b - a).normalized, n / (ArchPoints - 1f), (n + 1) / (ArchPoints - 1f), 0f, 0f, 0.006f);
                }
            }

            // Jewels on the points of the crown.
            for (int i = 0; i < Count; i++)
            {
                float angle = (i + 0.5f) / Count * MobileKit.Turn;
                mesh.Sprite(KindJewel, i, new Vector3(Mathf.Sin(angle) * Ring, PivotY + 0.19f, Mathf.Cos(angle) * Ring));
            }

            mesh.Sprite(KindBead, Count, Vector3.zero);   // the jewel at the top
            for (int i = 0; i < Sparks; i++) mesh.Sprite(KindSpark, i, Vector3.zero);

            return mesh.Build("Pendulum Crown", new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(2.3f, 2.1f, 2.3f)));
        }
    }
}
