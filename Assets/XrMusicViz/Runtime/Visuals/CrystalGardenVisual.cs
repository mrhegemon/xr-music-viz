using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Crystal Garden: a cluster of cut-glass crystals growing out of a pool of light. Forty-eight main crystals stand
    /// in a sunflower spiral, crystal i is band i (bass in the middle, treble at the rim), and around them grow small
    /// satellite crystals and a scatter of shards. No two crystals are alike: a hash gives each its own thickness, taper,
    /// lean, tip and termination (the six sides of the tip each hang at their own height, and the apex is off the axis),
    /// so the garden reads as a mineral cluster and not as a bouquet. Each crystal is a dark jewel lit from inside: a
    /// glow rises from its foot with the level and the mids, whole facets flash as they catch a softbox and a slowly
    /// swinging key light, a fresnel rim and bevelled edges pick out the cut, and the sides that face the heart of the
    /// garden sit in shade. The pyramid tip hovers above the body on the peak hold, with light leaking out between.
    /// A kick sends a bright ring out through the garden and over the floor; the mids lift the glow inside; the
    /// treble flares the tips and lifts motes of light off them. One opaque mesh and one additive light mesh, both
    /// built once: the vertex shaders make the heights, the taper, the hover and the turn from uniform arrays.
    /// </summary>
    public sealed class CrystalGardenVisual : VisualBase
    {
        const int Crystals = 48;
        const int GravelPieces = 64;
        const int MaxShards = Crystals * 3 + GravelPieces;      // the mains, up to two satellites each, the gravel
        const int RampStops = 6;
        const int Waves = 4;
        const int MotesEach = 3;
        const float GardenRadius = 1.22f;
        const float DiscRadius = 1.60f;
        const float RingRadius = 1.40f;       // the glow shader's RING: keep them in step
        const float GoldenAngle = 2.3999632f;
        const float TurnSpeed = 0.072f;       // radians a second: about four degrees
        const float WaveSpeed = 2.1f;
        const float WaveLife = 0.9f;          // a ring has left the garden (radius 1.40) after 0.67 s: it fades out by 0.9 s
        const float WaveGap = 0.34f;          // at most three kick rings a second
        const float IdleWaveSeconds = 4.6f;
        const float Turn = Mathf.PI * 2f;

        // The scene clock wraps here, so a float never loses its fraction after hours of play. Every frequency the
        // scene (and both shaders) takes the sine of is a multiple of 0.05 radians a second, and the motes cycle a whole
        // number of times (38) in the period, so nothing jumps when the clock wraps. The turn of the garden wraps at
        // two full turns: the floor spokes turn at half its rate and so come round exactly once.
        const double ClockPeriod = 125.66370614359172;      // 40 pi seconds

        static readonly int StateId = Shader.PropertyToID("_State");
        static readonly int TintsId = Shader.PropertyToID("_Tints");
        static readonly int InnerId = Shader.PropertyToID("_Inner");
        static readonly int RimsId = Shader.PropertyToID("_Rims");
        static readonly int RampId = Shader.PropertyToID("_Ramp");
        static readonly int SpinId = Shader.PropertyToID("_Spin");
        static readonly int DriveId = Shader.PropertyToID("_Drive");
        static readonly int WaveId = Shader.PropertyToID("_Wave");
        static readonly int WaveAmpId = Shader.PropertyToID("_WaveAmp");
        static readonly int MoodId = Shader.PropertyToID("_Mood");
        static readonly int KeyId = Shader.PropertyToID("_Key");

        // One crystal of the garden: a main one (kind 0), a satellite that grows at its foot (1) or a shard of gravel (2).
        struct Shard
        {
            public int Kind;
            public int Level;             // which band moves it
            public int Tint;              // which palette slot colours it
            public Vector2 Centre;
            public Vector2 Lean;          // how far its axis shifts per metre of height
            public Vector2 Apex;          // where the apex sits over the top of the body, as a fraction of the top radius
            public float R0;
            public float Size;
            public float Taper;
            public float Tip;             // length of the tip in metres, at the most
            public float Yaw;
            public float Rnd;
        }

        readonly Shard[] _shards = new Shard[MaxShards];
        readonly float[] _cap = new float[MaxShards * 6];       // how far each of the six sides of a tip hangs below the top
        readonly Vector4[] _state = new Vector4[Crystals];      // x: level, y: peak hold, z: glint
        readonly Vector4[] _tints = new Vector4[Crystals];
        readonly Vector4[] _inner = new Vector4[Crystals];
        readonly Vector4[] _rims = new Vector4[Crystals];
        readonly Vector4[] _ramp = new Vector4[RampStops];
        readonly float[] _grown = new float[Crystals];
        readonly float[] _range = new float[Crystals];
        readonly float[] _waveAge = new float[Waves];
        readonly float[] _waveStrength = new float[Waves];

        Mesh _crystalMesh;
        Mesh _glowMesh;
        Material _crystalMaterial;
        Material _glowMaterial;
        Vector4 _spin;
        Vector4 _drive;
        Vector4 _waveRadius;
        Vector4 _waveAmp;
        Vector4 _mood;
        Vector4 _key;
        double _clock;
        float _turn;
        float _calm;
        float _mid;
        float _bass;
        float _treble;
        float _bassHit;
        float _trebleHit;
        float _idleWave;
        float _waveCool;
        int _waveNext;
        int _shardCount;

        // The palette the colour arrays were last made from: a palette is rebuilt only when it changes.
        Palette _paletteSeen;
        int _stopCount;
        Color _stopFirst;
        Color _stopMiddle;
        Color _stopLast;

        public override string Name => "Crystal Garden";

        // Ground: the garden has a floor of its own and is looked down on at about twenty-eight degrees, steep enough
        // to see between the crystals. The box is what the flat camera sees of it from the front, so the garden
        // fills the window instead of the sphere around it.
        public override VisualFraming Framing => new VisualFraming(1.6f, 0.16f, -28f, StagePlacement.Ground, 1.62f, 1.24f, 0.30f);

        protected override void OnBuild()
        {
            // Build may run again on this same object after Teardown: every piece of state starts over here.
            _clock = 0.0;
            _turn = 0.4f;
            _calm = 0f;
            _mid = 0f;
            _bass = 0f;
            _treble = 0f;
            _bassHit = 0f;
            _trebleHit = 0f;
            _idleWave = 1.5f;
            _waveCool = 0f;
            _waveNext = 0;
            _shardCount = 0;
            _paletteSeen = null;
            _stopCount = 0;
            for (int w = 0; w < Waves; w++)
            {
                _waveAge[w] = 0f;
                _waveStrength[w] = 0f;
            }

            for (int i = 0; i < Crystals; i++)
            {
                _grown[i] = 0.25f;
                _range[i] = 0.3f;
                _state[i] = new Vector4(0.25f, 0.25f, 0f, 0f);
            }

            _spin = new Vector4(Mathf.Cos(_turn), Mathf.Sin(_turn), 0f, _turn);
            _drive = Vector4.zero;
            _mood = new Vector4(0.12f, 0f, 0f, 0f);
            _waveRadius = Vector4.zero;
            _waveAmp = Vector4.zero;
            _key = KeyLight(0f);
            BuildColours(Palette.Presets()[0]);

            Place();
            _crystalMesh = BuildCrystals();
            _glowMesh = BuildGlow();
            _crystalMaterial = NewMaterial("XrMusicViz/CrystalGarden", "Crystal Garden Crystals");
            _glowMaterial = NewMaterial("XrMusicViz/CrystalGardenGlow", "Crystal Garden Light");

            var holder = new GameObject("Crystal Garden");
            holder.transform.SetParent(Root, false);
            AddRenderer(holder.transform, "Crystals", _crystalMesh, _crystalMaterial);
            AddRenderer(holder.transform, "Garden Light", _glowMesh, _glowMaterial);

            // A frame can be drawn before the first Tick: give the new materials sane values (a zero spin would collapse the garden).
            Upload(_crystalMaterial, true);
            Upload(_glowMaterial, false);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_crystalMaterial == null || _glowMaterial == null) return;
            if (!(dt >= 0f)) dt = 0f;
            dt = Mathf.Min(dt, 0.1f);
            _clock += dt;
            if (_clock >= ClockPeriod) _clock -= ClockPeriod;
            float clock = (float)_clock;
            _turn += dt * TurnSpeed;
            if (_turn > Turn * 2f) _turn -= Turn * 2f;
            if (palette != null && PaletteChanged(palette)) BuildColours(palette);

            bool silent = features.Silent;
            _calm = Mathf.MoveTowards(_calm, silent ? 1f : 0f, dt / (silent ? 1.2f : 0.25f));
            float bassHit = silent ? 0f : Sane(features.BassHit);
            float midHit = silent ? 0f : Sane(features.MidHit);
            float trebleHit = silent ? 0f : Sane(features.TrebleHit);
            _mid = Follow(_mid, silent ? 0.1f : Sane(features.Mid) + 0.3f * midHit, dt, 0.08f, 0.35f);
            _bass = Follow(_bass, silent ? 0.12f : Sane(features.Bass), dt, 0.05f, 0.3f);
            _treble = Follow(_treble, silent ? 0f : Sane(features.Treble), dt, 0.05f, 0.25f);
            // The hit envelopes get a short attack of their own, so a flash never snaps on.
            _bassHit = Follow(_bassHit, bassHit, dt, 0.04f, 0.2f);
            _trebleHit = Follow(_trebleHit, trebleHit, dt, 0.04f, 0.14f);

            StepWaves(features, silent, dt);

            int bands = features.Bands != null ? features.Bands.Length : 0;
            int peakCount = features.Peaks != null ? features.Peaks.Length : 0;
            float fall = 1f - Mathf.Exp(-dt / 7f);
            float rise = 1f - Mathf.Exp(-dt / 0.35f);
            for (int i = 0; i < Crystals; i++)
            {
                float t = i / (float)(Crystals - 1);
                int band = bands > 0 ? Mathf.Min(bands - 1, i * bands / Crystals) : 0;
                float heard = bands > 0 ? Mathf.Clamp01(Sane(features.Bands[band])) : 0f;
                float held = band < peakCount ? Mathf.Clamp01(Sane(features.Peaks[band])) : heard;
                held = Mathf.Max(held, heard);

                // Auto-range: every band is measured against its own recent loudest, so the treble crystals use their
                // whole range even when the music is mostly bass. The range rises quickly and falls over seconds.
                float run = _range[i];
                run += (heard - run) * (heard > run ? rise : fall);
                _range[i] = run;
                float span = Mathf.Max(run, Mathf.Lerp(0.2f, 0.07f, t)) - 0.012f;
                float norm = Mathf.Clamp01((heard - 0.012f) / span);
                float normPeak = Mathf.Clamp01((held - 0.012f) / span);
                float shaped = Shape(norm, t);
                float shapedPeak = Shape(normPeak, t);
                // The heart of the garden swells with every kick.
                float heart = Mathf.Clamp01(1f - i / 9f) * 0.1f * _bassHit;
                shaped = Mathf.Min(1.05f, shaped + heart);
                shapedPeak = Mathf.Min(1.05f, shapedPeak + heart);

                float breathe = 0.21f + 0.1f * Mathf.Sin(clock * 0.65f - i * 0.39f) + 0.04f * Mathf.Sin(clock * 1.15f + i * 1.7f);
                // The crystals grow quickly and settle gently, so the garden never flickers.
                float grown = Follow(_grown[i], shaped, dt, 0.035f, 0.16f);
                _grown[i] = grown;
                float level = Mathf.Lerp(grown, breathe, _calm);
                float peak = Mathf.Lerp(Mathf.Max(level, shapedPeak), level, _calm);

                // The tips flash with the treble, each on its own phase; the rim crystals most.
                float twinkle = 0.5f + 0.5f * Mathf.Sin(clock * 2.1f + i * GoldenAngle);
                twinkle *= twinkle * twinkle;
                float weight = 0.45f + 0.55f * t;
                float glint = Mathf.Clamp01(0.2f * _treble + _trebleHit * (0.3f + 0.7f * twinkle)) * weight;
                _state[i] = new Vector4(level, peak, glint, 0f);
            }

            _spin = new Vector4(Mathf.Cos(_turn), Mathf.Sin(_turn), clock, _turn);
            _drive = new Vector4(_mid, _bassHit, _treble, _trebleHit);
            _mood = new Vector4(_bass, _calm, 0f, 0f);
            _key = KeyLight(clock);

            Upload(_crystalMaterial, true);
            Upload(_glowMaterial, false);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_crystalMesh);
            CreatureDraw.DestroyOwned(_glowMesh);
            CreatureDraw.DestroyOwned(_crystalMaterial);
            CreatureDraw.DestroyOwned(_glowMaterial);
            _crystalMesh = null;
            _glowMesh = null;
            _crystalMaterial = null;
            _glowMaterial = null;
            _paletteSeen = null;
        }

        // Each kick starts a ring at the middle that runs out through the garden; a quiet garden sends a faint one now and then.
        void StepWaves(AudioFeatures features, bool silent, float dt)
        {
            _waveCool = Mathf.Max(0f, _waveCool - dt);
            if (features.Beat && !silent && _waveCool <= 0f)
            {
                StartWave(0.55f + 0.45f * Mathf.Clamp01(Sane(features.BeatStrength)));
                _waveCool = WaveGap;
            }

            if (_calm > 0.5f)
            {
                _idleWave -= dt;
                if (_idleWave <= 0f)
                {
                    StartWave(0.35f);
                    _idleWave = IdleWaveSeconds;
                }
            }

            for (int w = 0; w < Waves; w++)
            {
                float radius = 0f;
                float amp = 0f;
                if (_waveStrength[w] > 0f)
                {
                    _waveAge[w] += dt;
                    float age = _waveAge[w];
                    if (age >= WaveLife)
                    {
                        _waveStrength[w] = 0f;
                    }
                    else
                    {
                        // Fades in over a few frames, so the light never snaps on.
                        float ramp = Mathf.Clamp01(age / 0.06f);
                        ramp = ramp * ramp * (3f - 2f * ramp);
                        radius = 0.05f + WaveSpeed * age;
                        amp = _waveStrength[w] * ramp * Mathf.Pow(1f - age / WaveLife, 0.8f);
                    }
                }

                _waveRadius[w] = radius;
                _waveAmp[w] = amp;
            }
        }

        void StartWave(float strength)
        {
            _waveAge[_waveNext] = 0f;
            _waveStrength[_waveNext] = strength;
            _waveNext = (_waveNext + 1) % Waves;
        }

        void Upload(Material material, bool crystals)
        {
            material.SetVectorArray(StateId, _state);
            material.SetVectorArray(TintsId, _tints);
            if (crystals)
            {
                material.SetVectorArray(InnerId, _inner);
                material.SetVectorArray(RimsId, _rims);
                material.SetVector(KeyId, _key);
            }
            else
            {
                material.SetVectorArray(RampId, _ramp);
                material.SetVector(MoodId, _mood);
            }

            material.SetVector(SpinId, _spin);
            material.SetVector(DriveId, _drive);
            material.SetVector(WaveId, _waveRadius);
            material.SetVector(WaveAmpId, _waveAmp);
        }

        // ---- Colour ----

        // A palette is the same palette until its stops change: compare the cheap things.
        bool PaletteChanged(Palette palette)
        {
            int count = palette.Stops != null ? palette.Stops.Length : 0;
            Color first = count > 0 ? palette.Stops[0] : Color.white;
            Color middle = count > 0 ? palette.Stops[count / 2] : Color.white;
            Color last = count > 0 ? palette.Stops[count - 1] : Color.white;
            if (ReferenceEquals(palette, _paletteSeen) && count == _stopCount && first == _stopFirst && middle == _stopMiddle && last == _stopLast) return false;
            _paletteSeen = palette;
            _stopCount = count;
            _stopFirst = first;
            _stopMiddle = middle;
            _stopLast = last;
            return true;
        }

        // Every crystal gets its own hue, a little either side of its band's place on the palette, and its own
        // brightness; an inner colour (earlier on the palette) lights its core, a rim colour (later) its edges.
        void BuildColours(Palette palette)
        {
            for (int i = 0; i < Crystals; i++)
            {
                float t = i / (float)(Crystals - 1);
                float jitter = (Hash(i * 64 + 18) - 0.5f) * 0.26f;
                float value = 0.70f + 0.42f * Hash(i * 64 + 19);
                float tj = Mathf.Clamp01(t + jitter);
                Color body = Lit(palette, tj, 0.9f);
                body.r *= value;
                body.g *= value;
                body.b *= value;
                _tints[i] = Linear(body);
                _inner[i] = Linear(Lit(palette, Mathf.Clamp01(tj - 0.20f), 0.9f));
                _rims[i] = Linear(Lit(palette, Mathf.Clamp01(tj + 0.22f), 0.9f));
            }

            for (int k = 0; k < RampStops; k++) _ramp[k] = Linear(Lit(palette, k / (RampStops - 1f), 0.9f));
        }

        static Vector4 Linear(Color c)
        {
            Color l = c.linear;
            return new Vector4(l.r, l.g, l.b, 1f);
        }

        // ---- Layout ----

        // The sunflower: crystal i at the golden angle times i, at a radius that keeps the spacing even. Every
        // crystal's shape comes from a hash of its number, so it is the same every time.
        void Place()
        {
            _shardCount = 0;
            for (int i = 0; i < Crystals; i++)
            {
                float H0 = Hash(i * 64);
                float angle = i * GoldenAngle;
                float radius = GardenRadius * Mathf.Sqrt((i + 0.5f) / Crystals);
                var centre = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                float t = i / (float)(Crystals - 1);
                float rim = radius / GardenRadius;
                Vector2 outward = radius > 1e-3f ? centre / radius : Vector2.zero;
                var perp = new Vector2(-outward.y, outward.x);

                var m = new Shard();
                m.Kind = 0;
                m.Level = i;
                m.Tint = i;
                m.Centre = centre;
                // A few fat ones among the slim: the thickness is skewed toward the slim end.
                float thick = 0.62f + 0.95f * Mathf.Pow(H0, 2.2f);
                m.R0 = (0.083f + 0.03f * (1f - t)) * thick;
                // The garden is a dome: the nearer the rim, the shorter the crystal can grow.
                float envelope = 1f - 0.42f * Mathf.Pow(rim, 1.6f);
                m.Size = Mathf.Lerp(0.74f, 1.08f, Hash(i * 64 + 1)) * envelope;
                m.Taper = Mathf.Lerp(0.08f, 0.30f, Hash(i * 64 + 2));
                m.Tip = m.R0 * (1f - m.Taper) * Mathf.Lerp(1.5f, 4.8f, Mathf.Pow(Hash(i * 64 + 3), 1.1f));
                float apexAngle = Hash(i * 64 + 4) * Turn;
                float apexOff = 0.62f * Mathf.Pow(Hash(i * 64 + 5), 1.5f);
                m.Apex = new Vector2(Mathf.Cos(apexAngle) * apexOff, Mathf.Sin(apexAngle) * apexOff);
                for (int k = 0; k < 6; k++) _cap[_shardCount * 6 + k] = 0.22f * Mathf.Pow(Hash(i * 64 + 6 + k), 1.5f);
                m.Yaw = Hash(i * 64 + 12) * Mathf.PI / 3f;
                m.Rnd = Hash(i * 64 + 13);
                // The garden flares like a bloom: the nearer the rim, the more a crystal leans outward.
                float flare = 0.02f + 0.16f * rim * rim * (0.8f + 0.4f * Hash(i * 64 + 14));
                float side = (Hash(i * 64 + 15) - 0.5f) * 0.12f;
                float leanAngle = Hash(i * 64 + 16) * Turn;
                float leanMag = 0.07f * Hash(i * 64 + 17);
                m.Lean = outward * flare + perp * side + new Vector2(Mathf.Cos(leanAngle), Mathf.Sin(leanAngle)) * leanMag;
                _shards[_shardCount++] = m;
            }

            // Satellites: small crystals that grow out of the foot of a main one, leaning away from it.
            for (int i = 0; i < Crystals; i++)
            {
                Shard p = _shards[i];
                float hs = Hash(i * 64 + 20);
                int count = hs < 0.30f ? 2 : (hs < 0.62f ? 1 : 0);
                float radius = p.Centre.magnitude;
                float rim = radius / GardenRadius;
                Vector2 outward = radius > 1e-3f ? p.Centre / radius : Vector2.zero;
                for (int s = 0; s < count; s++)
                {
                    int k = 24 + 8 * s;
                    float phi = Hash(i * 64 + k) * Turn;
                    // On the rim the satellites grow on the inside, where the garden has room for them.
                    if (rim > 0.7f) phi = Mathf.Atan2(-outward.y, -outward.x) + (Hash(i * 64 + k) - 0.5f) * 2.4f;
                    float rs = p.R0 * Mathf.Lerp(0.45f, 0.7f, Hash(i * 64 + k + 2));
                    float dist = (p.R0 + rs) * Mathf.Lerp(0.95f, 1.45f, Hash(i * 64 + k + 1));
                    var d = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
                    var q = new Shard();
                    q.Kind = 1;
                    int shift = 3 + (int)(Hash(i * 64 + k + 5) * 6f);
                    q.Level = Hash(i * 64 + k + 6) < 0.5f ? (i + shift) % Crystals : (i - shift + Crystals) % Crystals;
                    q.Tint = i;
                    q.Centre = p.Centre + d * dist;
                    q.R0 = rs;
                    q.Size = p.Size * Mathf.Lerp(0.26f, 0.48f, Hash(i * 64 + k + 3));
                    q.Taper = Mathf.Lerp(0.08f, 0.30f, Hash(i * 64 + k + 7));
                    q.Tip = rs * (1f - q.Taper) * Mathf.Lerp(1.6f, 4.0f, Hash(i * 64 + k + 4));
                    float apexAngle = Hash(i * 64 + k + 3) * Turn;
                    q.Apex = new Vector2(Mathf.Cos(apexAngle), Mathf.Sin(apexAngle)) * (0.5f * Hash(i * 64 + k + 4));
                    for (int j = 0; j < 6; j++) _cap[_shardCount * 6 + j] = 0.15f * Hash(i * 977 + s * 31 + j);
                    q.Yaw = Hash(i * 64 + k + 5) * Mathf.PI / 3f;
                    q.Rnd = Hash(i * 64 + k + 6);
                    q.Lean = d * Mathf.Lerp(0.28f, 0.55f, Hash(i * 64 + k + 4)) + outward * 0.05f;
                    _shards[_shardCount++] = q;
                }
            }

            // Gravel: small shards between the crystals, each where no other crystal stands.
            int placed = _shardCount;
            int gravel = 0;
            for (int c = 0; c < 4000 && gravel < GravelPieces && _shardCount < MaxShards; c++)
            {
                float a = Hash(20000 + c * 24) * Turn;
                float r = Mathf.Lerp(0.30f, 1.32f, Mathf.Pow(Hash(20000 + c * 24 + 1), 0.55f));
                var cc = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                float r0 = Mathf.Lerp(0.022f, 0.040f, Hash(20000 + c * 24 + 2));
                bool free = true;
                for (int j = 0; j < placed; j++)
                {
                    if (Vector2.Distance(cc, _shards[j].Centre) < _shards[j].R0 + r0 + 0.06f)
                    {
                        free = false;
                        break;
                    }
                }

                if (!free) continue;
                var q = new Shard();
                q.Kind = 2;
                float rf = Mathf.Clamp01(r / GardenRadius);
                int idx = (int)(Mathf.Clamp01(rf * rf) * (Crystals - 1));
                int jit = (int)((Hash(20000 + c * 24 + 3) - 0.5f) * 6f);
                q.Level = Mathf.Clamp(idx + jit, 0, Crystals - 1);
                q.Tint = idx;
                q.Centre = cc;
                q.R0 = r0;
                q.Size = Mathf.Lerp(0.20f, 0.52f, Hash(20000 + c * 24 + 4)) * (1f - 0.35f * Mathf.Clamp01(rf - 0.55f));
                q.Taper = Mathf.Lerp(0.10f, 0.30f, Hash(20000 + c * 24 + 5));
                q.Tip = r0 * (1f - q.Taper) * Mathf.Lerp(2.4f, 6.0f, Hash(20000 + c * 24 + 6));
                float apexAngle = Hash(20000 + c * 24 + 7) * Turn;
                q.Apex = new Vector2(Mathf.Cos(apexAngle), Mathf.Sin(apexAngle)) * (0.4f * Hash(20000 + c * 24 + 8));
                for (int j = 0; j < 6; j++) _cap[_shardCount * 6 + j] = 0.12f * Hash(20000 + c * 24 + 9 + j);
                q.Yaw = Hash(20000 + c * 24 + 15) * Mathf.PI / 3f;
                q.Rnd = Hash(20000 + c * 24 + 16);
                Vector2 outward = cc / Mathf.Max(cc.magnitude, 1e-3f);
                float leanAngle = Hash(20000 + c * 24 + 17) * Turn;
                q.Lean = outward * 0.12f + new Vector2(Mathf.Cos(leanAngle), Mathf.Sin(leanAngle)) * (0.40f * Hash(20000 + c * 24 + 18));
                _shards[_shardCount++] = q;
                gravel++;
            }
        }

        // ---- Meshes ----

        Mesh BuildCrystals()
        {
            var data = new GardenMesh(_shardCount * 63);
            for (int s = 0; s < _shardCount; s++) AddCrystal(data, s);
            // The shader moves the vertices after culling has looked, so the bounds are given. They are deliberately a
            // little inside the garden (2.4 m across, where the rim crystals and the floor reach 2.6 to 3.2 m): the
            // gallery frames its stills on the bounds, and a box that holds the whole floor leaves the garden small in
            // them. The app and the headset do not use the bounds to frame; only the outer edge could be culled early.
            return data.ToMesh("Crystal Garden Crystals", new Bounds(new Vector3(0f, 0.58f, 0f), new Vector3(2.4f, 1.24f, 2.4f)), 6);
        }

        // The corners of one crystal. The vertex is the offset of the corner from the crystal's axis, in the floor plane,
        // at the base radius; the shader places it. Triangles are wound by the crystal's nominal shape, so they face
        // outward whatever the heights turn out to be.
        void AddCrystal(GardenMesh m, int s)
        {
            Shard q = _shards[s];
            float r0 = q.R0;
            float keep = 1f - q.Taper;
            float rt = r0 * keep;
            float step = Mathf.PI / 3f;
            var apexNominal = new Vector3(q.Apex.x * rt, 0.76f, q.Apex.y * rt);
            for (int k = 0; k < 6; k++)
            {
                float a0 = q.Yaw + k * step;
                float a1 = a0 + step;
                var o0 = new Vector3(Mathf.Cos(a0) * r0, 0f, Mathf.Sin(a0) * r0);
                var o1 = new Vector3(Mathf.Cos(a1) * r0, 0f, Mathf.Sin(a1) * r0);
                float face = a0 + step * 0.5f;
                var dir = new Vector3(Mathf.Cos(face), 0f, Mathf.Sin(face));
                var t0 = new Vector3(o0.x * keep, 0.5f, o0.z * keep);
                var t1 = new Vector3(o1.x * keep, 0.5f, o1.z * keep);

                // A side of the prism: the corners at the foot and at the top of the body. The edge distances (left,
                // right and top edge of the side) let the shader draw the bevel.
                int bl = Corner(m, q, o0, o0, 0f, 0f, k, 0f, face, 0f, 1f, 1f);
                int br = Corner(m, q, o1, o1, 0f, 0f, k, 0f, face, 1f, 0f, 1f);
                int tr = Corner(m, q, o1, t1, 1f, 0f, k, 0f, face, 1f, 0f, 0f);
                int tl = Corner(m, q, o0, t0, 1f, 0f, k, 0f, face, 0f, 1f, 0f);
                m.Triangle(bl, br, tr, dir);
                m.Triangle(bl, tr, tl, dir);

                // A facet of the tip. Each of its six sides hangs its own distance below the top of the tip's base,
                // so the termination is irregular.
                float d0 = _cap[s * 6 + k];
                float d1 = _cap[s * 6 + (k + 1) % 6];
                var n0 = new Vector3(o0.x * keep, 0.56f + d0 * 0.2f, o0.z * keep);
                var n1 = new Vector3(o1.x * keep, 0.56f + d1 * 0.2f, o1.z * keep);
                Vector3 tn = Vector3.Cross(n1 - n0, apexNominal - n0).normalized;
                if (tn.y < 0f) tn = -tn;
                int ta = Corner(m, q, o0, n0, 2f, 1f, k, d0, face, 1f, 0f, 0f);
                int tb = Corner(m, q, o1, n1, 2f, 1f, k, d1, face, 0f, 1f, 0f);
                int apex = Corner(m, q, Vector3.zero, apexNominal, 3f, 1f, k, 0f, face, 0f, 0f, 1f);
                m.Triangle(ta, tb, apex, tn);
            }

            // Plates that close the shapes: over the body, under the body and under the tip.
            AddPlate(m, s, 1f, 2f, 1f);
            AddPlate(m, s, 0f, 3f, -1f);
            AddPlate(m, s, 2f, 4f, -1f);
        }

        void AddPlate(GardenMesh m, int s, float role, float kind, float normalY)
        {
            Shard q = _shards[s];
            float y = role < 0.5f ? 0f : (role < 1.5f ? 0.5f : 0.56f);
            float ring = role < 0.5f ? 1f : 1f - q.Taper;
            Vector3 outward = new Vector3(0f, normalY, 0f);
            int hub = Corner(m, q, Vector3.zero, new Vector3(0f, y, 0f), role, kind, 0, 0f, 0f, 1f, 1f, 1f);
            int first = -1;
            int previous = -1;
            for (int k = 0; k <= 6; k++)
            {
                int rim;
                if (k == 6)
                {
                    rim = first;
                }
                else
                {
                    float a = q.Yaw + k * Mathf.PI / 3f;
                    var off = new Vector3(Mathf.Cos(a) * q.R0, 0f, Mathf.Sin(a) * q.R0);
                    float delta = role > 1.5f ? _cap[s * 6 + k] : 0f;
                    rim = Corner(m, q, off, new Vector3(off.x * ring, y, off.z * ring), role, kind, k, delta, 0f, 0f, 1f, 1f);
                    if (k == 0) first = rim;
                }

                if (previous >= 0) m.Triangle(hub, previous, rim, outward);
                previous = rim;
            }
        }

        // One corner of a crystal, with everything the shader needs to place and light it.
        static int Corner(GardenMesh m, Shard q, Vector3 offset, Vector3 nominal, float role, float kind, int facet, float delta, float angle,
            float e0, float e1, float e2)
        {
            return m.Vertex(offset, nominal,
                new Vector4(q.Level, role, kind, q.Tint),
                new Vector4(q.Centre.x, q.Centre.y, q.Lean.x, q.Lean.y),
                new Vector4(facet, q.Rnd, delta, angle),
                new Vector4(q.R0, q.Size, q.Taper, q.Tip),
                new Vector4(q.Apex.x, q.Apex.y, 0f, 0f),
                new Vector4(e0, e1, e2, 0f));
        }

        // The disc of floor light; for every main crystal an aura, a footing and a tip glint; and the motes that drift off the tips.
        Mesh BuildGlow()
        {
            var m = new GardenMesh(4096);
            const int segments = 96;
            int centreVertex = m.Disc(new Vector3(0f, -0.006f, 0f));
            int previous = -1;
            int first = -1;
            for (int s = 0; s <= segments; s++)
            {
                int rim;
                if (s == segments)
                {
                    rim = first;
                }
                else
                {
                    float a = s / (float)segments * Turn;
                    rim = m.Disc(new Vector3(Mathf.Cos(a) * DiscRadius, -0.006f, Mathf.Sin(a) * DiscRadius));
                    if (s == 0) first = rim;
                }

                if (previous >= 0) m.Raw(centreVertex, previous, rim);
                previous = rim;
            }

            for (int id = 0; id < Crystals; id++)
            {
                AddQuad(m, id, 4f, Vector2.zero);
                AddQuad(m, id, 1f, Vector2.zero);
                AddQuad(m, id, 2f, Vector2.zero);
                for (int n = 0; n < MotesEach; n++)
                {
                    float share = Hash(id * 7 + n + 400);
                    float phase = Hash(id * 11 + n + 500);
                    AddQuad(m, id, 3f, new Vector2(share, phase));
                }
            }

            // The same box as the crystals, so the two never frame differently: the ring (2.8 m across) and the faint
            // outer edge of the disc lie a little outside it, and so do the motes that rise above the tallest tips.
            return m.ToMesh("Crystal Garden Light", new Bounds(new Vector3(0f, 0.58f, 0f), new Vector3(2.4f, 1.24f, 2.4f)), 5);
        }

        void AddQuad(GardenMesh m, int id, float kind, Vector2 mote)
        {
            int a = AddCorner(m, id, kind, -1f, -1f, mote);
            int b = AddCorner(m, id, kind, 1f, -1f, mote);
            int c = AddCorner(m, id, kind, 1f, 1f, mote);
            int d = AddCorner(m, id, kind, -1f, 1f, mote);
            m.Raw(a, b, c);
            m.Raw(a, c, d);
        }

        int AddCorner(GardenMesh m, int id, float kind, float u, float v, Vector2 mote)
        {
            Shard q = _shards[id];
            float rt = q.R0 * (1f - q.Taper);
            return m.Light(
                new Vector4(id, kind, u, v),
                new Vector4(q.Centre.x, q.Centre.y, q.R0, q.Rnd),
                new Vector4(q.Yaw, q.Size, q.Lean.x, q.Lean.y),
                new Vector4(mote.x, mote.y, q.Tip, q.Tint),
                new Vector4(q.Apex.x * rt, q.Apex.y * rt, 0f, 0f));
        }

        // ---- Helpers ----

        void AddRenderer(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        Material NewMaterial(string shaderName, string name)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null) return new Material(shader) { name = name };
            Debug.LogError("XrMusicViz: shader " + shaderName + " is missing.");
            return new Material(Context.BarMaterial) { name = name };
        }

        // The key light, in the garden's own frame, so it stays put as the garden turns under it and as the viewer
        // moves about it: from the viewer's side and above, swinging slowly from side to side.
        static Vector4 KeyLight(float clock)
        {
            float a = -0.45f + 0.9f * Mathf.Sin(0.10f * clock + 0.6f);
            const float elevation = 0.60f;
            float ce = Mathf.Cos(elevation);
            return new Vector4(Mathf.Sin(a) * ce, Mathf.Sin(elevation), -Mathf.Cos(a) * ce, 0f);
        }

        static float Follow(float value, float target, float dt, float rise, float fall)
        {
            float tau = Mathf.Max(target > value ? rise : fall, 1e-4f);
            return value + (target - value) * (1f - Mathf.Exp(-dt / tau));
        }

        /// <summary>A band, measured against its own loudest (0..1), as a crystal level: a gentle curve, never a stub.</summary>
        static float Shape(float norm, float t)
        {
            return Mathf.Min(1.05f, Mathf.Max(Mathf.Pow(norm, 0.88f), 0.06f + 0.06f * t));
        }

        /// <summary>Zero for NaN or anything absurd, so one bad sample can never stick in a smoothed value.</summary>
        static float Sane(float v)
        {
            return v >= -1e6f && v <= 1e6f ? v : 0f;
        }

        /// <summary>The palette colour, its brightest channel lifted toward a floor so no crystal is dull.</summary>
        static Color Lit(Palette palette, float t, float floor)
        {
            Color c = palette.Sample(t);
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (max > 0.001f && max < floor)
            {
                float k = Mathf.Lerp(1f, floor / max, 0.8f);
                c.r *= k;
                c.g *= k;
                c.b *= k;
            }

            c.a = 1f;
            return c;
        }

        static float Hash(int a)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Vertex lists for one of the garden's meshes, built once.</summary>
        sealed class GardenMesh
        {
            readonly List<Vector3> _position;
            readonly List<Vector3> _nominal;
            readonly List<Vector4>[] _uv = new List<Vector4>[6];
            readonly List<int> _index;

            public GardenMesh(int capacity)
            {
                _position = new List<Vector3>(capacity);
                _nominal = new List<Vector3>(capacity);
                for (int k = 0; k < _uv.Length; k++) _uv[k] = new List<Vector4>(capacity);
                _index = new List<int>(capacity * 3);
            }

            // A crystal corner: its offset from the axis at the base radius, its place on a crystal of nominal height,
            // and what the shader needs (six vectors).
            public int Vertex(Vector3 offset, Vector3 nominal, Vector4 a, Vector4 b, Vector4 c, Vector4 d, Vector4 e, Vector4 f)
            {
                _position.Add(offset);
                _nominal.Add(nominal);
                _uv[0].Add(a);
                _uv[1].Add(b);
                _uv[2].Add(c);
                _uv[3].Add(d);
                _uv[4].Add(e);
                _uv[5].Add(f);
                return _position.Count - 1;
            }

            // A corner of the light mesh.
            public int Light(Vector4 a, Vector4 b, Vector4 c, Vector4 d, Vector4 e)
            {
                _position.Add(Vector3.zero);
                _nominal.Add(Vector3.zero);
                _uv[0].Add(a);
                _uv[1].Add(b);
                _uv[2].Add(c);
                _uv[3].Add(d);
                _uv[4].Add(e);
                return _position.Count - 1;
            }

            // A corner of the floor disc.
            public int Disc(Vector3 position)
            {
                int v = Light(Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero);
                _position[v] = position;
                return v;
            }

            public void Raw(int a, int b, int c)
            {
                _index.Add(a);
                _index.Add(b);
                _index.Add(c);
            }

            // Winds the triangle so it faces the way the facet's normal points, judged on the crystal at a nominal height.
            public void Triangle(int a, int b, int c, Vector3 outward)
            {
                Vector3 pa = _nominal[a];
                Vector3 pb = _nominal[b];
                Vector3 pc = _nominal[c];
                bool flip = Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), outward) < 0f;
                _index.Add(a);
                _index.Add(flip ? c : b);
                _index.Add(flip ? b : c);
            }

            public Mesh ToMesh(string name, Bounds bounds, int channels)
            {
                var mesh = new Mesh { name = name, indexFormat = _position.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(_position);
                for (int k = 0; k < channels; k++) mesh.SetUVs(k, _uv[k]);
                mesh.SetTriangles(_index, 0, false);
                mesh.bounds = bounds;
                return mesh;
            }
        }
    }
}
