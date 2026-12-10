using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A sun made of sound facing the viewer. A glowing disc breathes with the bass; forty-eight bands are mirrored
    /// into ninety-six tapering rays that touch at the rim and carry a bloom of their own, bass at the bottom and
    /// treble at the top, each with a bead that holds its peak and falls. The waveform circles the disc as a smooth,
    /// glowing loop. Every kick (at most about three a second) sends a ring of light from the heart of the disc out
    /// through the rays, a wave of extra length up both sides of the crown, and a shock ring; highs spray sparks from
    /// the top. Rays, beams, beads, sparks and disc are one mesh and one draw call, the rings one more.
    /// </summary>
    public sealed class RadialBarsVisual : VisualBase
    {
        const int Rays = 96;
        const int Bands = Rays / 2;
        const float Inner = 0.6f;
        const float Wedge = 0.5f * Mathf.PI / Bands;   // half the width of a ray's wedge, per metre of radius
        const float BeamWidth = 2.45f;                 // how much wider than its wedge a ray's bloom is
        const float RestBass = 0.14f;                  // the shortest a ray gets at the bottom of the sun
        const float RestCrown = 0.33f;                 // and at the top: the crown never collapses to a stub
        const float ReachBass = 0.54f;                 // what a full-level ray adds
        const float ReachCrown = 0.46f;
        const float MaxLength = 0.64f;
        const float BeadLift = 0.02f;
        const float BeadSize = 0.03f;
        const float DiscRadius = 0.42f;
        const float DiscQuad = 0.74f;
        const float WaveRing = 0.3f;
        const float KickGap = 0.36f;                   // never more than three kicks a second
        const float RingSeconds = 0.34f;               // the ring a kick sends out through the disc
        const float ShockSeconds = 0.6f;
        const float ShockReach = 1.12f;                // how far the visible shock ring is drawn
        const float FrontReach = 1.32f;                // how far the light it carries goes, beyond the longest rays
        const int Shocks = 3;
        const int Sparks = 40;
        const int Points = 129;
        const int Harmonics = 10;

        // Layers, in metres behind (+) or in front of (-) the rays, so a headset sees real depth and the sway shows parallax.
        const float BeamZ = 0.07f;
        const float DiscZ = 0.035f;
        const float BodyZ = 0f;
        const float BeadZ = -0.03f;
        const float SparkZ = -0.08f;
        const float RimZ = 0.012f;
        const float WaveZ = -0.05f;
        const float ShockZ = -0.09f;

        const int RimLine = 0;
        const int HaloLine = 1;
        const int BloomLine = 2;
        const int CoreLine = 3;
        const int ShockLine = 4;
        const int Lines = ShockLine + Shocks;
        const int DiscPiece = 0;
        const int BeamPiece = 1;
        const int BodyPiece = BeamPiece + Rays;
        const int BeadPiece = BodyPiece + Rays;
        const int SparkPiece = BeadPiece + Rays;
        const int Pieces = SparkPiece + Sparks;

        static readonly int HeartId = Shader.PropertyToID("_Heart");
        static readonly int LimbId = Shader.PropertyToID("_Limb");
        static readonly int SunId = Shader.PropertyToID("_Sun");

        readonly Vector2[] _out = new Vector2[Rays];
        readonly float[] _crown = new float[Bands];
        readonly float[] _run = new float[Bands];
        readonly float[] _bead = new float[Bands];
        readonly float[] _beadAge = new float[Bands];
        readonly float[] _path = new float[Points * 3];
        readonly float[] _ringX = new float[Points];
        readonly float[] _ringY = new float[Points];
        readonly float[] _ringCos = new float[Harmonics * Points];
        readonly float[] _coef = new float[Harmonics];
        readonly float[] _roll = new float[Harmonics];
        readonly float[] _shockFront = new float[Shocks];
        readonly float[] _shockFade = new float[Shocks];
        readonly bool[] _shockDrawn = new bool[Shocks];
        readonly BarsWaves _shocks = new BarsWaves(Shocks);
        readonly Vector3[] _sparkAt = new Vector3[Sparks];
        readonly Vector3[] _sparkSpeed = new Vector3[Sparks];
        readonly float[] _sparkLife = new float[Sparks];

        // The waveform is read through a cosine for every harmonic of the loop; built when its length is known.
        float[] _waveCos;
        int _waveLength;

        Transform _sun;
        RadialSunMesh _pieces;
        RibbonMesh _lines;
        Material _sunMaterial;
        Material _lineMaterial;
        BarsSpring _bump;
        Palette _painted;
        Color _limbColor;
        Color _waveColor;
        Color _shockColor;
        int _nextSpark;
        int _sparkRound;
        float _time;
        float _idle;
        float _kick;
        float _hit;
        float _midHit;
        float _trebleHit;
        float _sinceKick;
        float _sinceMid;
        float _sinceSpark;
        float _ringAge;
        float _peakRun;
        float _energy;

        public override string Name => "Radial Bars";

        // The sun is round and fills its sphere; the box (1.2 m each way: the rays reach about 1.0 m at the crown and
        // 1.15 m at the bass) lets the flat camera come in until the sun fills four fifths of a landscape window.
        public override VisualFraming Framing => new VisualFraming(1.2f, 0f, 0f, StagePlacement.Panel, 1.2f, 1.2f, 0.1f);

        protected override void OnBuild()
        {
            _time = 0f;
            _idle = 0f;
            _kick = 0f;
            _hit = 0f;
            _midHit = 0f;
            _trebleHit = 0f;
            _sinceKick = KickGap;
            _sinceMid = KickGap;
            _sinceSpark = KickGap;
            _ringAge = RingSeconds;
            _peakRun = 0.3f;
            _energy = 0f;
            _nextSpark = 0;
            _painted = null;
            _bump = default;
            _shocks.Clear();
            _waveCos = null;
            _waveLength = 0;
            EnsureWaveTable(SpectrumAnalyzer.DefaultWaveformSamples);
            for (int s = 0; s < Sparks; s++) _sparkLife[s] = 0f;
            for (int n = 0; n < Shocks; n++) _shockDrawn[n] = false;
            for (int n = 0; n < Harmonics; n++)
            {
                _coef[n] = 0f;
                _roll[n] = 1f / (1f + 0.2f * n);
            }

            for (int k = 0; k < Bands; k++)
            {
                _run[k] = 0.3f;
                _bead[k] = RestBass;
                _beadAge[k] = 0f;
                // The top of the spectrum, where the music is quietest, is the part that gets lifted.
                _crown[k] = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k / (Bands - 1f) - 0.3f) / 0.7f));
            }

            // A circle's worth of directions, and each point's cosines, made once so no tick has to ask for a sine.
            for (int s = 0; s < Points; s++)
            {
                float turn = s / (Points - 1f);
                float angle = turn * Mathf.PI * 2f;
                _ringX[s] = Mathf.Sin(angle);
                _ringY[s] = -Mathf.Cos(angle);
                // Mirrored like the rays, so the loop always closes and is smooth where it meets itself.
                float along = turn <= 0.5f ? turn * 2f : (1f - turn) * 2f;
                for (int n = 1; n < Harmonics; n++) _ringCos[n * Points + s] = Mathf.Cos(n * Mathf.PI * along);
            }

            _sun = new GameObject("Spectrum Sun").transform;
            _sun.SetParent(Root, false);
            var bounds = new Bounds(Vector3.zero, new Vector3(2.3f, 2.3f, 0.3f));

            _sunMaterial = BarsKit.Owned("XrMusicViz/RadialSun", Context.BarMaterial);
            _lineMaterial = CreatureDraw.RibbonMaterial(Context.BarMaterial);

            _pieces = new RadialSunMesh("Sun", Pieces, _sun, _sunMaterial, bounds);
            _pieces.Define(DiscPiece, RadialSunMesh.Disc, new Vector3(0f, 0f, DiscZ), Vector2.zero, 0f);
            for (int i = 0; i < Rays; i++)
            {
                // Pairs mirrored about the vertical: ray 2k on the right, 2k+1 on the left, both showing band k.
                float angle = (i / 2 + 0.5f) / Bands * Mathf.PI;
                float hand = (i & 1) == 0 ? 1f : -1f;
                _out[i] = new Vector2(hand * Mathf.Sin(angle), -Mathf.Cos(angle));
                Vector2 root = _out[i] * Inner;
                _pieces.Define(BeamPiece + i, RadialSunMesh.Beam, new Vector3(root.x, root.y, BeamZ), _out[i], Wedge * BeamWidth);
                _pieces.Define(BodyPiece + i, RadialSunMesh.Body, new Vector3(root.x, root.y, BodyZ), _out[i], Wedge);
                _pieces.Define(BeadPiece + i, RadialSunMesh.Bead, new Vector3(root.x, root.y, BeadZ), _out[i], 0f);
            }

            for (int s = 0; s < Sparks; s++) _pieces.Define(SparkPiece + s, RadialSunMesh.Bead, new Vector3(0f, 0f, SparkZ), Vector2.zero, 0f);
            _pieces.UploadShape();
            _lines = new RibbonMesh("Sun Rings", Lines, Points, _lineMaterial, _sun);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_pieces == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            if (!ReferenceEquals(palette, _painted)) Paint(palette);

            _time += dt;
            _idle = BarsKit.Idle(_idle, features.Silent, dt);
            _sinceKick += dt;
            _sinceMid += dt;
            _sinceSpark += dt;
            _ringAge += dt;
            _hit *= Mathf.Exp(-dt / 0.17f);
            _midHit *= Mathf.Exp(-dt / 0.17f);
            _trebleHit *= Mathf.Exp(-dt / 0.14f);

            // The beat flags only start the motion; size and colour follow this scene's own envelopes, each fed at most
            // every KickGap, so nothing here flashes more than three times a second whatever the analyzer reports.
            if (features.Beat && _sinceKick >= KickGap)
            {
                _sinceKick = 0f;
                float hit = 0.6f + 0.4f * features.BeatStrength;
                _hit = Mathf.Max(_hit, hit);
                _ringAge = 0f;
                _shocks.Start(hit);
                _bump.V += 1.45f * hit;
            }

            if (features.MidBeat && _sinceMid >= KickGap)
            {
                _sinceMid = 0f;
                _midHit = 0.85f;
            }

            bool treble = features.TrebleBeat && _sinceSpark >= KickGap;
            if (treble)
            {
                _sinceSpark = 0f;
                _trebleHit = 0.85f;
            }

            _shocks.Step(dt, ShockSeconds);
            _bump.Step(230f, 19f, dt);

            // A kick swells in a frame or two instead of in one.
            float kickTarget = _hit * (1f - _idle);
            _kick += (kickTarget - _kick) * (kickTarget > _kick ? 1f - Mathf.Exp(-dt * 40f) : 1f);
            float bass = Mathf.Lerp(features.Bass, 0.3f + 0.2f * Mathf.Sin(_time * 1.6f), _idle);
            _energy += (features.Energy * (1f - _idle) - _energy) * (1f - Mathf.Exp(-dt * 3f));
            float push = Mathf.Clamp(_bump.X, -0.03f, 0.1f);

            PrepareShocks();
            TickRays(features, push, dt);
            TickDisc(bass);
            TickRings(features, push, bass, dt);
            if (treble && !features.Silent) Throw();
            TickSparks(dt);

            _sunMaterial.SetVector(SunId, new Vector4(_energy, 0f, 0f, 0f));
            _sun.localRotation = Quaternion.Euler(3.5f * Mathf.Sin(_time * 0.17f), 9f * Mathf.Sin(_time * 0.23f), 0f);

            _pieces.Upload();
            _lines.Upload();
        }

        // Where each live shock's front of light is and how much of it is left, once per frame.
        void PrepareShocks()
        {
            for (int n = 0; n < Shocks; n++)
            {
                float strength = _shocks.Strength(n);
                if (strength <= 0f)
                {
                    _shockFront[n] = 0f;
                    _shockFade[n] = 0f;
                    continue;
                }

                float t = Mathf.Clamp01(_shocks.Age(n) / ShockSeconds);
                float ease = 1f - (1f - t) * (1f - t);
                _shockFront[n] = Mathf.Lerp(Inner, FrontReach, ease);
                _shockFade[n] = strength * (1f - t);
            }
        }

        void TickRays(AudioFeatures features, float push, float dt)
        {
            float decay = Mathf.Exp(-dt / 5f);
            float attack = 1f - Mathf.Exp(-dt / 0.4f);
            float live = 1f - _idle;
            float treble = features.Treble * live;
            float trebleHit = _trebleHit * live;
            for (int k = 0; k < Bands; k++)
            {
                int band = k * features.BandCount / Bands;
                float level = features.Bands[band];
                // The highest bands are the quietest; each is lifted toward how loud it has been lately (it rises over
                // about half a second, so one stray transient does not quieten a ray for long), and the crown of the
                // sun keeps up with the bass.
                float held = _run[k] * decay;
                if (level > held) held += (level - held) * attack;
                _run[k] = held;
                float crown = _crown[k];
                float gain = 1f + (Mathf.Clamp(0.85f / Mathf.Max(Around(_run, k), 0.12f), 1f, 6f) - 1f) * crown;
                float shaped = Shape(level * (1f + 0.18f * crown) * gain, 1.2f - 0.45f * crown);
                shaped = Mathf.Min(shaped, 1f - 0.2f * crown);

                // A kick's wave runs up both sides of the sun from the bass at the bottom to the treble at the top.
                float place = (k + 0.5f) / Bands;
                float wave = 0f;
                for (int n = 0; n < Shocks; n++)
                {
                    float strength = _shocks.Strength(n);
                    if (strength <= 0f) continue;
                    float away = (place - (_shocks.Age(n) / 0.55f * 1.3f - 0.1f)) / 0.13f;
                    wave += strength * Mathf.Exp(-away * away);
                }

                wave *= 0.12f * live;

                // A quiet stretch of the spectrum still breathes, so no part of the sun goes dead; the crown rests longer.
                float ripple = 0.5f + 0.5f * Mathf.Sin(_time * 2.4f - k * 0.5f);
                float rest = Mathf.Lerp(RestBass, RestCrown, crown);
                float reach = Mathf.Lerp(ReachBass, ReachCrown, crown);
                float length = rest + 0.03f * ripple * ripple + reach * shaped + wave + crown * (0.05f * treble + 0.04f * trebleHit);
                float swell = 0.5f + 0.5f * Mathf.Sin(_time * 1.3f - k * 0.28f);
                float slow = 0.5f + 0.5f * Mathf.Sin(_time * 0.7f + k * 0.11f);
                length = Mathf.Lerp(Mathf.Min(length, MaxLength), 0.2f + 0.08f * swell + 0.03f * slow + 0.05f * crown, _idle);

                // The bead holds the highest the ray has been, then drops faster the longer it hangs.
                if (length >= _bead[k])
                {
                    _bead[k] = length;
                    _beadAge[k] = 0f;
                }
                else
                {
                    _beadAge[k] += dt;
                    _bead[k] = Mathf.Max(length, _bead[k] - (0.35f + 6f * _beadAge[k]) * dt);
                }

                // The light of a kick's ring passes through each ray as the front crosses its tip.
                float pass = 0f;
                float tip = Inner + length;
                for (int n = 0; n < Shocks; n++)
                {
                    if (_shockFade[n] <= 0f) continue;
                    float d = (tip - _shockFront[n]) / 0.14f;
                    pass += _shockFade[n] * Mathf.Exp(-d * d);
                }

                pass *= live;

                float lit = Mathf.Min(1f, shaped + 2f * wave + pass);
                float beam = (0.24f + 0.36f * lit + 0.1f * _energy + 0.22f * crown * trebleHit + 0.2f * pass) * (1f - 0.35f * _idle);
                float bright = 0.9f + 0.5f * shaped + 3f * wave + 1.5f * Mathf.Max(0f, push) + 1.1f * pass;
                float hot = Mathf.Min(1f, shaped * 1.2f + 3f * wave + 0.8f * pass) * live;
                float bead = 0.55f + 0.45f * shaped + 0.5f * pass;
                for (int hand = 0; hand < 2; hand++)
                {
                    int i = k * 2 + hand;
                    _pieces.Drive(BeamPiece + i, length, push, beam);
                    _pieces.Drive(BodyPiece + i, length, push, bright, hot);
                    _pieces.Drive(BeadPiece + i, BeadSize, push + _bead[k] + BeadLift, bead);
                }
            }
        }

        // The glowing disc in the middle, with the ring of light a kick sends from its heart to its limb.
        void TickDisc(float bass)
        {
            float radius = DiscRadius + 0.03f * bass + 0.035f * _kick + 0.015f * _energy;
            float ring = _ringAge < RingSeconds ? _ringAge / RingSeconds : -1f;
            _pieces.Drive(DiscPiece, DiscQuad, ring, 1f + 0.25f * bass + 0.2f * _kick + 0.08f * _energy, radius);
        }

        // The inner rim, the waveform circling the disc, and a ring of light thrown off the rays by each kick.
        void TickRings(AudioFeatures features, float push, float bass, float dt)
        {
            Circle(Inner - 0.017f + push, RimZ);
            Color rim = _limbColor * (0.8f + 0.35f * bass + 0.8f * _kick);
            rim.a = 1f;
            _lines.WriteGradient(RimLine, _path, 0, rim, rim, 0.02f, 0.02f);

            ShapeWave(features, dt);
            float swing = 0.2f + 0.05f * _kick;
            float reach = 0.085f + 0.015f * _kick;
            float radius0 = WaveRing + 0.012f * _kick + 0.012f * features.Mid * (1f - _idle);
            for (int s = 0; s < Points; s++)
            {
                float sum = 0f;
                for (int n = 1; n < Harmonics; n++) sum += _coef[n] * _ringCos[n * Points + s];
                sum *= swing;
                // A soft limit: the loop never leaves the disc, however loud the signal.
                float radius = radius0 + reach * sum / Mathf.Sqrt(reach * reach + sum * sum);
                _path[s * 3] = _ringX[s] * radius;
                _path[s * 3 + 1] = _ringY[s] * radius;
                _path[s * 3 + 2] = WaveZ;
            }

            // Three strands on one path: a wide soft halo, a bloom and a bright core, so the loop glows instead of being a thin line.
            float loud = 0.85f + 0.3f * features.Mid * (1f - _idle) + 0.2f * _midHit * (1f - _idle);
            Color halo = _waveColor * (0.6f * loud);
            halo.a = 0.3f;
            _lines.WriteGradient(HaloLine, _path, 0, halo, halo, 0.17f, 0.17f);
            Color bloom = _waveColor * loud;
            bloom.a = 0.62f;
            _lines.WriteGradient(BloomLine, _path, 0, bloom, bloom, 0.065f, 0.065f);
            Color core = BarsKit.Pale(_waveColor, 0.55f);
            core.a = 1f;
            _lines.WriteGradient(CoreLine, _path, 0, core, core, 0.024f, 0.024f);

            for (int n = 0; n < Shocks; n++)
            {
                float strength = _shocks.Strength(n);
                if (strength <= 0f)
                {
                    // A finished ring waits at the rim, invisible, and is written once, not every frame.
                    if (_shockDrawn[n])
                    {
                        Circle(Inner, ShockZ);
                        Color gone = _shockColor;
                        gone.a = 0f;
                        _lines.WriteGradient(ShockLine + n, _path, 0, gone, gone, 0f, 0f);
                        _shockDrawn[n] = false;
                    }

                    continue;
                }

                float t = Mathf.Clamp01(_shocks.Age(n) / ShockSeconds);
                float fade = strength * Mathf.Pow(1f - t, 2.2f);
                // The ring is drawn only as far as the rays' bounds; the light it carries goes on without it.
                Circle(Mathf.Min(_shockFront[n], ShockReach), ShockZ);
                Color c = _shockColor;
                c.a = Mathf.Clamp01(fade * 1.1f);
                float width = 0.012f + 0.05f * fade;
                _lines.WriteGradient(ShockLine + n, _path, 0, c, c, width, width);
                _shockDrawn[n] = true;
            }
        }

        // The waveform, read as a few smooth harmonics instead of 128 jittery samples: the loop is calm, never kinked.
        void ShapeWave(AudioFeatures features, float dt)
        {
            float[] wave = features.Waveform;
            EnsureWaveTable(wave.Length);

            // Quiet passages still draw a clear loop: scale to the loudest of the last few seconds.
            float peak = 0f;
            for (int j = 0; j < _waveLength; j++) peak = Mathf.Max(peak, Mathf.Abs(wave[j]));
            _peakRun = Mathf.Max(peak, Mathf.Max(0.15f, _peakRun * Mathf.Exp(-dt / 3f)));
            float scale = Mathf.Clamp(0.6f / _peakRun, 1f, 3f) * (2f / _waveLength);
            float follow = 1f - Mathf.Exp(-dt / 0.05f);
            for (int n = 1; n < Harmonics; n++)
            {
                float sum = 0f;
                int o = n * _waveLength;
                for (int j = 0; j < _waveLength; j++) sum += wave[j] * _waveCos[o + j];
                // At rest the loop slowly changes shape by itself.
                float rest = 0.3f * Mathf.Sin(_time * (0.45f + 0.11f * n) + n * 1.7f) / n;
                float target = Mathf.Lerp(sum * scale, rest, _idle) * _roll[n];
                _coef[n] += (target - _coef[n]) * follow;
            }
        }

        void EnsureWaveTable(int length)
        {
            if (_waveCos != null && _waveLength == length) return;
            _waveLength = length;
            _waveCos = new float[Harmonics * length];
            for (int n = 1; n < Harmonics; n++)
            {
                for (int j = 0; j < length; j++) _waveCos[n * length + j] = Mathf.Cos(n * Mathf.PI * (j + 0.5f) / length);
            }
        }

        void Throw()
        {
            _sparkRound++;
            for (int n = 0; n < 14; n++)
            {
                // The top two fifths of the sun, where the treble rays are.
                int i = Rays - 1 - (int)(BarsKit.Hash(n, _sparkRound) * (Rays * 2 / 5));
                int s = _nextSpark;
                _nextSpark = (_nextSpark + 1) % Sparks;
                Vector2 dir = _out[i];
                float reach = Inner + _bead[i / 2] + BeadLift + 0.04f;
                _sparkAt[s] = new Vector3(dir.x * reach, dir.y * reach, SparkZ);
                float speed = 0.25f + 0.4f * BarsKit.Hash(n + 7, _sparkRound);
                // A little sideways drift, so a burst fans out instead of marching in lines.
                float drift = (BarsKit.Hash(n + 19, _sparkRound) - 0.5f) * 0.3f;
                _sparkSpeed[s] = new Vector3(dir.x * speed - dir.y * drift, dir.y * speed + dir.x * drift, 0f);
                _sparkLife[s] = 0.9f;
            }
        }

        void TickSparks(float dt)
        {
            for (int s = 0; s < Sparks; s++)
            {
                if (_sparkLife[s] <= 0f)
                {
                    _pieces.Hide(SparkPiece + s);
                    continue;
                }

                _sparkLife[s] -= dt;
                _sparkAt[s] += _sparkSpeed[s] * dt;
                float life = Mathf.Clamp01(_sparkLife[s] / 0.9f);
                _pieces.Place(SparkPiece + s, _sparkAt[s]);
                _pieces.Drive(SparkPiece + s, 0.03f + 0.03f * life, 0f, 0.25f + 1.6f * life);
            }
        }

        void Circle(float radius, float depth)
        {
            for (int s = 0; s < Points; s++)
            {
                _path[s * 3] = _ringX[s] * radius;
                _path[s * 3 + 1] = _ringY[s] * radius;
                _path[s * 3 + 2] = depth;
            }
        }

        void Paint(Palette palette)
        {
            _painted = palette;
            for (int k = 0; k < Bands; k++)
            {
                Color vertex = CreatureDraw.ToVertex(BarsKit.Lit(palette, k / (Bands - 1f), 0.85f));
                for (int hand = 0; hand < 2; hand++)
                {
                    int i = k * 2 + hand;
                    _pieces.Paint(BeamPiece + i, vertex);
                    _pieces.Paint(BodyPiece + i, vertex);
                    _pieces.Paint(BeadPiece + i, vertex);
                }
            }

            Color heart = BarsKit.Pale(BarsKit.Lit(palette, 0f, 0.9f), 0.52f);
            Color middle = BarsKit.Lit(palette, 0.03f, 0.9f);
            _limbColor = BarsKit.Lit(palette, 0.2f, 0.85f);
            _waveColor = BarsKit.Pale(BarsKit.Lit(palette, 0.9f), 0.25f);
            _shockColor = BarsKit.Pale(BarsKit.Lit(palette, 0.25f), 0.4f);

            _pieces.Paint(DiscPiece, CreatureDraw.ToVertex(middle));
            // Sparks are the highs thrown off the cyan end of the sun: pale and bright so they read on any backdrop.
            Color spark = CreatureDraw.ToVertex(BarsKit.Pale(BarsKit.Lit(palette, 0.85f), 0.45f));
            for (int s = 0; s < Sparks; s++) _pieces.Paint(SparkPiece + s, spark);
            _pieces.UploadShape();

            Color h = CreatureDraw.ToVertex(heart);
            Color l = CreatureDraw.ToVertex(_limbColor);
            _sunMaterial.SetVector(HeartId, new Vector4(h.r, h.g, h.b, 1f));
            _sunMaterial.SetVector(LimbId, new Vector4(l.r, l.g, l.b, 1f));
        }

        protected override void OnTeardown()
        {
            _pieces?.Release();
            if (_lines != null) CreatureDraw.DestroyOwned(_lines.Mesh);
            CreatureDraw.DestroyOwned(_sunMaterial);
            CreatureDraw.DestroyOwned(_lineMaterial);
            _pieces = null;
            _lines = null;
            _sunMaterial = null;
            _lineMaterial = null;
            _sun = null;
            _painted = null;
            _waveCos = null;
        }

        static float Shape(float level, float bend) => Mathf.Pow(Mathf.Clamp01((level - 0.04f) / 0.94f), bend);

        /// <summary>
        /// A band's recent loudness blended with its neighbours' (weights 1 2 3 2 1), so a single quiet band between
        /// louder ones is not lifted on its own into a lone spike.
        /// </summary>
        static float Around(float[] run, int k)
        {
            int last = run.Length - 1;
            float sum = run[Mathf.Max(k - 2, 0)] + 2f * run[Mathf.Max(k - 1, 0)] + 3f * run[k]
                + 2f * run[Mathf.Min(k + 1, last)] + run[Mathf.Min(k + 2, last)];
            return sum / 9f;
        }
    }
}
