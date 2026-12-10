using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Three ribbons of light wound into an hourglass. Each one is a waterfall of its own recent past (bass,
    /// mids, treble): what happens now starts at the head and slides down the spiral as a bulge, so every hit
    /// can be followed for a second and a half. A kick also drops a ring of light through the waist, which
    /// flares as it passes, and treble shakes sparks off the lower coils. One draw call.
    /// </summary>
    public sealed class SpiralRibbonVisual : VisualBase
    {
        const int Ribbons = 3;
        const int Points = 150;
        const float Top = 0.74f;
        const float Bottom = -0.74f;
        const float Turns = 2.2f;
        const float TravelSeconds = 1.45f; // head to tail
        const float HistoryRate = 60f;
        const int HistoryLength = 120;
        const int Rings = 4;
        const int RingPoints = 61;
        const int Motes = 96;
        const float Waist = 0.46f; // how far down the narrowest turn sits

        const int FirstRing = Ribbons;
        const int Strands = FirstRing + Rings;
        const int WaistGlow = Ribbons * 2; // after a halo and a core at the head of each ribbon
        const int FirstMote = WaistGlow + 1;
        const int Sprites = FirstMote + Motes;

        static readonly float[] Tone = { 0.08f, 0.5f, 0.92f };
        static readonly float[] Bulge = { 0.26f, 0.2f, 0.15f };

        readonly float[] _current = new float[Ribbons];
        readonly float[] _history = new float[Ribbons * HistoryLength];
        readonly float[] _ringAge = new float[Rings];
        readonly float[] _ringPower = new float[Rings];
        readonly Vector3[] _moteAt = new Vector3[Motes];
        readonly Vector3[] _moteMove = new Vector3[Motes];
        readonly float[] _moteAge = new float[Motes];
        readonly float[] _moteLife = new float[Motes];
        readonly int[] _moteRibbon = new int[Motes];
        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];

        WaveNeonMesh _mesh;
        Material _material;
        System.Random _random;
        int _head, _nextMote;
        float _time, _clock, _spin, _energy, _bass, _idleWait, _trickle;

        public override string Name => "Spiral Ribbons";

        public override VisualFraming Framing => new VisualFraming(1.0f, 0f, 10f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _random = new System.Random(3);
            _head = _nextMote = 0;
            _time = _clock = _spin = _energy = _bass = _trickle = 0f;
            _idleWait = 1f;
            System.Array.Clear(_current, 0, _current.Length);
            System.Array.Clear(_history, 0, _history.Length);
            System.Array.Clear(_ringPower, 0, Rings);
            System.Array.Clear(_moteLife, 0, Motes);

            _material = WaveNeonMesh.CreateMaterial(1f, 0.55f, 0.36f);
            if (_material == null) return;
            var strands = new int[Strands];
            for (int k = 0; k < Ribbons; k++) strands[k] = Points;
            for (int n = 0; n < Rings; n++) strands[FirstRing + n] = RingPoints;
            var bands = new int[Ribbons];
            for (int k = 0; k < Ribbons; k++) bands[k] = Points;
            // The widest coil on a loud beat reaches about 1 m out and 0.9 m down (it never rises past 0.8).
            var bounds = new Bounds(new Vector3(0f, -0.05f, 0f), new Vector3(2.1f, 1.9f, 2.1f));
            _mesh = new WaveNeonMesh("Spiral Ribbons", Root, _material, bounds, strands, bands, Sprites);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_mesh == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;
            bool silent = features.Silent;
            _energy = WaveNeonTint.Follow(_energy, silent ? 0f : features.Energy, dt, 0.8f, 1.2f);
            _bass = WaveNeonTint.Follow(_bass, silent ? 0f : features.Bass, dt, 0.04f, 0.25f);
            // At most 19 degrees a second. The turn is signed so the winding seems to flow downward.
            _spin = Mathf.Repeat(_spin + dt * (7f + 12f * Mathf.Clamp01(_energy)) * Mathf.Deg2Rad, Mathf.PI * 2f);
            WaveNeonTint.Fill(palette, _ramp);

            Record(features, silent, dt);
            UpdateRings(features, silent, dt);
            DrawRibbons();
            DrawWaist();
            UpdateMotes(features, silent, dt);
            _mesh.Upload();
        }

        protected override void OnTeardown()
        {
            _mesh?.Release();
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        void Record(AudioFeatures features, bool silent, float dt)
        {
            for (int k = 0; k < Ribbons; k++)
            {
                float target;
                if (silent) target = 0.22f + 0.2f * Mathf.Sin(_time * 1.7f - k * 2.1f);
                else if (k == 0) target = 0.3f * VisualUtil.BandRange(features, 0f, 0.2f) + 0.75f * features.BassHit;
                else if (k == 1) target = 0.4f * VisualUtil.BandRange(features, 0.3f, 0.65f) + 0.65f * features.MidHit;
                else target = 0.45f * VisualUtil.BandRange(features, 0.66f, 1f) + 0.6f * features.TrebleHit;
                _current[k] = WaveNeonTint.Follow(_current[k], Mathf.Clamp01(target), dt, 0.015f, 0.09f);
            }

            _clock += dt;
            while (_clock >= 1f / HistoryRate)
            {
                _clock -= 1f / HistoryRate;
                _head = (_head + 1) % HistoryLength;
                for (int k = 0; k < Ribbons; k++) _history[k * HistoryLength + _head] = _current[k];
            }
        }

        // Level of ribbon k, delay seconds ago.
        float Past(int k, float delay)
        {
            float back = (delay - _clock) * HistoryRate;
            if (back <= 0f) return _current[k];
            int whole = (int)back;
            if (whole > HistoryLength - 2) whole = HistoryLength - 2;
            float a = _history[k * HistoryLength + (_head - whole + HistoryLength) % HistoryLength];
            float b = _history[k * HistoryLength + (_head - whole - 1 + HistoryLength) % HistoryLength];
            return a + (b - a) * Mathf.Clamp01(back - whole);
        }

        float Angle(int k, float u) => k * Mathf.PI * 2f / Ribbons + u * Turns * Mathf.PI * 2f - _spin;

        static float Taper(float u) => WaveNeonTint.Ease(0f, 0.08f, u) * (1f - WaveNeonTint.Ease(0.84f, 1f, u));

        // Radius of the bare winding, before the music pushes it out: wide, a waist, wide again.
        static float Profile(float u)
        {
            float d = u < Waist ? (Waist - u) / Waist : Mathf.Min((u - Waist) / 0.4f, 1.15f);
            return 0.15f + 0.31f * d * d + 0.05f * u;
        }

        void DrawRibbons()
        {
            for (int k = 0; k < Ribbons; k++)
            {
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)(Points - 1);
                    float level = Past(k, u * TravelSeconds);
                    float radius = Profile(u) + Bulge[k] * level;
                    float angle = Angle(k, u);
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);
                    float y = Mathf.Lerp(Top, Bottom, u);
                    float taper = Taper(u);
                    float height = (0.055f + 0.13f * level) * taper;
                    float inner = radius - 0.035f - 0.05f * level;
                    var hem = new Vector3(cos * radius, y - height * 0.5f, sin * radius);
                    var root = new Vector3(cos * inner, y + height * 0.5f, sin * inner);

                    float depth = 0.82f - 0.18f * sin; // the far side (+z) sits back
                    float hue = Mathf.Clamp01(Tone[k] + 0.2f * (u - 0.5f));
                    float light = (0.55f + 1.1f * level) * depth;
                    _mesh.Rung(k, i, root, hem,
                        WaveNeonTint.Light(_ramp, hue, light * 0.45f, 0.75f * taper),
                        WaveNeonTint.Light(_ramp, hue, light, 0.75f * taper));
                    _mesh.Point(k, i, hem, WaveNeonTint.Light(_ramp, hue, (0.85f + 1.3f * level) * depth, taper),
                        (0.0085f + 0.011f * level) * taper);

                    if (i != 4) continue;
                    // A bright bead at the head, where the sound enters.
                    _mesh.Sprite(k * 2, hem, 0.06f + 0.07f * _current[k], WaveNeonTint.Light(_ramp, hue, 0.8f + _current[k], 0.6f));
                    _mesh.Sprite(k * 2 + 1, hem, 0.022f + 0.012f * _current[k], WaveNeonTint.Light(_ramp, hue, 2f, 1f));
                }
            }
        }

        void UpdateRings(AudioFeatures features, bool silent, float dt)
        {
            if (!silent)
            {
                _idleWait = 1f;
                if (features.Beat) Drop(0.6f + 0.4f * Mathf.Clamp01(features.BeatStrength));
            }
            else
            {
                _idleWait -= dt;
                if (_idleWait <= 0f)
                {
                    Drop(0.3f);
                    _idleWait = 3.2f;
                }
            }

            for (int n = 0; n < Rings; n++)
            {
                if (_ringPower[n] > 0f)
                {
                    _ringAge[n] += dt;
                    if (_ringAge[n] >= TravelSeconds) _ringPower[n] = 0f;
                }

                if (_ringPower[n] <= 0f)
                {
                    _mesh.HideStrand(FirstRing + n);
                    continue;
                }

                // It falls beside the bulge the same kick made in the bass ribbon.
                float fall = _ringAge[n] / TravelSeconds;
                float radius = Profile(fall) * 0.78f;
                float y = Mathf.Lerp(Top, Bottom, fall);
                float fade = _ringPower[n] * Mathf.Min(1f, _ringAge[n] * 14f) * (1f - fall * fall);
                Color color = WaveNeonTint.Light(_ramp, 0.14f, 1.7f, fade);
                for (int j = 0; j < RingPoints; j++)
                {
                    float phi = j / (float)(RingPoints - 1) * Mathf.PI * 2f;
                    _mesh.Point(FirstRing + n, j, new Vector3(Mathf.Cos(phi) * radius, y, Mathf.Sin(phi) * radius), color, 0.011f);
                }
            }
        }

        void Drop(float power)
        {
            int slot = 0;
            for (int n = 0; n < Rings; n++)
            {
                if (_ringPower[n] <= 0f)
                {
                    slot = n;
                    break;
                }

                if (_ringAge[n] > _ringAge[slot]) slot = n;
            }

            _ringPower[slot] = power;
            _ringAge[slot] = 0f;
        }

        // A soft light in the waist; it flares as a ring squeezes through.
        void DrawWaist()
        {
            float passing = 0f;
            for (int n = 0; n < Rings; n++)
            {
                if (_ringPower[n] <= 0f) continue;
                float d = (_ringAge[n] / TravelSeconds - Waist) / 0.11f;
                if (d * d < 6f) passing += _ringPower[n] * Mathf.Exp(-d * d);
            }

            passing = Mathf.Min(passing, 1.2f);
            _mesh.Sprite(WaistGlow, new Vector3(0f, Mathf.Lerp(Top, Bottom, Waist), 0f),
                0.17f + 0.07f * _bass + 0.09f * passing,
                WaveNeonTint.Light(_ramp, 0.3f, 0.5f + 0.35f * _energy + 0.7f * passing, 0.22f + 0.1f * _bass + 0.25f * passing));
        }

        void UpdateMotes(AudioFeatures features, bool silent, float dt)
        {
            _trickle += dt * (silent ? 4f : 6f + 26f * Mathf.Clamp01(features.Treble));
            int due = !silent && features.TrebleBeat ? 12 : 0;
            while (_trickle >= 1f)
            {
                _trickle -= 1f;
                due++;
            }

            for (int n = 0; n < due; n++)
            {
                int m = _nextMote;
                _nextMote = (_nextMote + 1) % Motes;
                int k = _random.Next(Ribbons);
                float u = Range(0.55f, 0.94f);
                float radius = Profile(u) + Bulge[k] * Past(k, u * TravelSeconds);
                float angle = Angle(k, u);
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _moteAt[m] = outward * radius + new Vector3(0f, Mathf.Lerp(Top, Bottom, u), 0f);
                _moteMove[m] = outward * Range(0.02f, 0.14f) + new Vector3(0f, Range(-0.22f, -0.05f), 0f);
                _moteAge[m] = 0f;
                _moteLife[m] = Range(0.6f, 1.3f);
                _moteRibbon[m] = k;
            }

            for (int m = 0; m < Motes; m++)
            {
                float left = 0f;
                if (_moteLife[m] > 0f)
                {
                    _moteAge[m] += dt;
                    left = 1f - _moteAge[m] / _moteLife[m];
                }

                if (left <= 0f)
                {
                    _moteLife[m] = 0f;
                    _mesh.HideSprite(FirstMote + m);
                    continue;
                }

                _moteAt[m] += _moteMove[m] * dt;
                float rise = Mathf.Min(1f, _moteAge[m] * 8f);
                _mesh.Sprite(FirstMote + m, _moteAt[m], 0.01f + 0.01f * left,
                    WaveNeonTint.Light(_ramp, Mathf.Lerp(Tone[_moteRibbon[m]], 0.95f, 0.5f), 1.5f, left * rise));
            }
        }

        float Range(float min, float max) => min + (max - min) * (float)_random.NextDouble();
    }
}
