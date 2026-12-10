using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A neon mountain range that records the song. Five jagged ridgelines are stacked from front to back, each a
    /// ribbon of light with its body filled in beneath the teeth: the kick at the bottom in hot orange, then the
    /// low mids, the mids, the upper mids and the hats at the top in cool blue. The middle is now: every onset
    /// strikes there, a column of lightning joins the ridges, and the teeth race out to both tips over a second
    /// and a half. The stack opens a little wider in loud sections. In silence the ridges lie low and a soft
    /// heartbeat climbs through them. One draw call.
    /// </summary>
    public sealed class JaggedNeonRibbonVisual : VisualBase
    {
        const float Size = 1.2f;                // drawn this much larger than the numbers below say
        const int Lanes = 5;
        const int Samples = 24;                 // recorded jags on each side of the middle
        const float SampleSeconds = 1f / 15.5f;
        const float History = Samples * SampleSeconds;
        const float HalfLength = 1.2f;
        const int Points = Samples * 2 + 1;
        const int BoltPoints = 21;
        const int Sparks = 56;
        const float MinStrikeGap = 0.34f;       // the kick's lightning: at most 2.9 a second
        const float LaneGap = 0.27f;
        const float LaneDepth = 0.13f;          // each ridge sits this far behind the one in front
        const float Rest = 0.016f;              // a ridge is never a perfectly flat line

        const int Bolt = Lanes, Strands = Lanes + 1;
        const int FirstHead = 0, Aura = Lanes, FirstSpark = Lanes + 1, Sprites = FirstSpark + Sparks;

        // Lane 0 is the kick at the front and bottom, lane 4 the hats at the back and top.
        static readonly float[] Reach = { 0.62f, 0.43f, 0.38f, 0.32f, 0.28f };      // the tallest tooth of each ridge
        static readonly float[] HueFrom = { 0.03f, 0.2f, 0.38f, 0.56f, 0.76f };     // palette stops at the middle ...
        static readonly float[] HueTo = { 0.2f, 0.36f, 0.54f, 0.72f, 0.96f };       // ... and at the tips
        static readonly float[] BandFrom = { 0f, 0.1f, 0.24f, 0.42f, 0.62f };
        static readonly float[] BandTo = { 0.1f, 0.24f, 0.42f, 0.62f, 0.9f };
        static readonly float[] FromBass = { 1f, 0.5f, 0f, 0f, 0f };               // which hits strike each ridge
        static readonly float[] FromMid = { 0f, 0.5f, 1f, 0.5f, 0f };
        static readonly float[] FromTreble = { 0f, 0f, 0f, 0.5f, 1f };

        readonly float[] _level = new float[Lanes * Samples];       // recorded strength of each ridge, newest first
        readonly float[] _toothLeft = new float[Lanes * Samples];   // how much of a tooth each recorded sample is
        readonly float[] _toothRight = new float[Lanes * Samples];
        readonly float[] _live = new float[Lanes];
        readonly float[] _peak = new float[Lanes];
        readonly float[] _headLeft = new float[Lanes];
        readonly float[] _headRight = new float[Lanes];
        readonly float[] _kink = new float[BoltPoints];
        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];
        readonly float[] _sparkAge = new float[Sparks];
        readonly float[] _sparkLife = new float[Sparks];
        readonly Vector3[] _spark = new Vector3[Sparks]; // x: which side, y: height above the ridge, z: which ridge

        WaveNeonMesh _mesh;
        Material _material;
        System.Random _random;
        int _nextSpark, _count;
        float _time, _clock, _energy, _strike, _sinceStrike, _idleClock, _gap;
        bool _struck;

        public override string Name => "Jagged Neon Ribbons";

        // A flat composition: it is turned to face the viewer, also when hung overhead. The sphere is large enough
        // that the box (2.4 m across, 1.6 m tall, 0.8 m deep, before Size) is what the flat camera fits, even on a
        // tall phone.
        public override VisualFraming Framing =>
            new VisualFraming(1.45f * Size, 0.12f * Size, 5f, StagePlacement.Panel, 1.22f * Size, 0.8f * Size, 0.38f * Size);

        protected override void OnBuild()
        {
            _random = new System.Random(5);
            _time = _clock = _energy = _strike = _idleClock = 0f;
            _gap = LaneGap;
            _sinceStrike = 1f;
            _struck = false;
            _nextSpark = _count = 0;
            System.Array.Clear(_level, 0, _level.Length);
            System.Array.Clear(_live, 0, Lanes);
            System.Array.Clear(_peak, 0, Lanes);
            System.Array.Clear(_sparkLife, 0, Sparks);
            for (int j = 0; j < BoltPoints; j++) _kink[j] = 0f;
            for (int i = 0; i < _toothLeft.Length; i++)
            {
                bool even = (i % Samples) % 2 == 0;
                _toothLeft[i] = (even ? 1f : 0.14f) * Range(0.5f, 1f);
                _toothRight[i] = (even ? 0.14f : 1f) * Range(0.5f, 1f);
            }

            for (int lane = 0; lane < Lanes; lane++)
            {
                _headLeft[lane] = 1f;
                _headRight[lane] = 0.14f;
            }

            _material = WaveNeonMesh.CreateMaterial(1.15f, 0.7f, 0.24f);
            if (_material == null) return;
            var strands = new int[Strands];
            var bands = new int[Lanes];
            for (int lane = 0; lane < Lanes; lane++)
            {
                strands[lane] = Points;
                bands[lane] = Points;
            }

            strands[Bolt] = BoltPoints;
            // The ridges reach 1.25 m out, the lowest line and the bolt 0.68 m below the middle, the bolt and the top
            // ridge's tallest tooth 0.92 m above it; the back ridge is 0.52 m behind the front one, the tips wrap
            // 0.22 m toward the viewer.
            var bounds = new Bounds(new Vector3(0f, 0.12f, 0.15f) * Size, new Vector3(2.42f, 1.62f, 0.78f) * Size);
            _mesh = new WaveNeonMesh("Jagged Neon", Root, _material, bounds, strands, bands, Sprites);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_mesh == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;
            bool silent = features.Silent;
            WaveNeonTint.Fill(palette, _ramp);

            // Only the slow trend (Energy) opens the stack and lifts the light; the hits shape single teeth.
            _energy = WaveNeonTint.Follow(_energy, silent ? 0f : features.Energy, dt, 0.8f, 1.2f);
            float e = Mathf.Clamp01((_energy - 0.25f) / 0.6f);

            Strike(features, silent, dt);
            Levels(features, silent, dt);
            Record(dt);
            _gap = LaneGap * (0.92f + 0.16f * e);
            DrawRibbons(0.88f + 0.24f * e);
            DrawCentre(e);
            UpdateSparks(features, silent, dt);
            _mesh.Upload();
        }

        protected override void OnTeardown()
        {
            _mesh?.Release();
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        // The kick's lightning. The detector may fire every 0.32 s; the lightning is held to 0.34 s, so it never
        // flashes more than three times a second.
        void Strike(AudioFeatures features, bool silent, float dt)
        {
            _sinceStrike += dt;
            _strike *= Mathf.Exp(-dt / 0.17f);
            _struck = false;
            if (silent) return;
            if (features.Beat && _sinceStrike >= MinStrikeGap)
            {
                _sinceStrike = 0f;
                _struck = true;
                _strike = Mathf.Max(_strike, 0.6f + 0.4f * Mathf.Clamp01(features.BeatStrength));
                for (int j = 0; j < BoltPoints; j++) _kink[j] = Range(-1f, 1f);
            }
        }

        // How hard each ridge is struck right now.
        void Levels(AudioFeatures features, bool silent, float dt)
        {
            if (silent)
            {
                // A soft heartbeat climbs from the bottom ridge to the top one every few seconds.
                _idleClock += dt;
                float beat = Mathf.Repeat(_idleClock, 3.2f);
                for (int lane = 0; lane < Lanes; lane++)
                {
                    float d = (beat - 0.18f * lane) / 0.3f;
                    _live[lane] = 0.2f * Mathf.Exp(-d * d) * (1f - 0.12f * lane);
                }

                return;
            }

            _idleClock = 0.9f;
            for (int lane = 0; lane < Lanes; lane++)
            {
                float hit = FromBass[lane] * features.BassHit + FromMid[lane] * features.MidHit + FromTreble[lane] * features.TrebleHit;
                float band = VisualUtil.BandRange(features, BandFrom[lane], BandTo[lane]);
                // Squared hits make each onset a narrow spike; the band level keeps a ridge jagged between them.
                _live[lane] = Mathf.Clamp01(hit * hit * 1.05f + 0.34f * band);
            }
        }

        // Keeps the loudest value of each short interval, so no onset slips between two samples.
        void Record(float dt)
        {
            for (int lane = 0; lane < Lanes; lane++) _peak[lane] = Mathf.Max(_peak[lane], _live[lane]);
            _clock += dt;
            while (_clock >= SampleSeconds)
            {
                _clock -= SampleSeconds;
                _count++;
                for (int lane = 0; lane < Lanes; lane++)
                {
                    int row = lane * Samples;
                    Shift(_level, row, _peak[lane]);
                    Shift(_toothLeft, row, _headLeft[lane]);
                    Shift(_toothRight, row, _headRight[lane]);
                    _peak[lane] = _live[lane];

                    // The teeth alternate, and the two sides take opposite turns, so they are not stamped copies.
                    bool leftTurn = ((_count + lane) & 1) == 0;
                    _headLeft[lane] = (leftTurn ? 1f : 0.14f) * Range(0.5f, 1f);
                    _headRight[lane] = (leftTurn ? 0.14f : 1f) * Range(0.5f, 1f);
                }
            }

            // A kick always strikes a full tooth, on both sides.
            if (_struck)
            {
                for (int lane = 0; lane < 2; lane++)
                {
                    _headLeft[lane] = Range(0.9f, 1f);
                    _headRight[lane] = Range(0.9f, 1f);
                }
            }
        }

        // Vertices are the recorded samples themselves, so a tooth keeps its shape while it travels.
        void DrawRibbons(float lift)
        {
            for (int lane = 0; lane < Lanes; lane++)
            {
                float baseY = (lane - 2) * _gap;
                float baseZ = lane * LaneDepth;
                int row = lane * Samples;
                float reach = Reach[lane];
                float live = _peak[lane];
                float head = Mathf.Max(_headLeft[lane], _headRight[lane]);
                float lineWidth = 0.021f - 0.0017f * lane;

                for (int k = 0; k < Points; k++)
                {
                    int offset = k - Samples;
                    bool left = offset < 0;
                    int i = Mathf.Abs(offset) - 1; // -1 is the live head in the middle
                    float age = i < 0 ? 0f : _clock + i * SampleSeconds;
                    float level = i < 0 ? live : _level[row + i];
                    float tooth = i < 0 ? head : (left ? _toothLeft[row + i] : _toothRight[row + i]);

                    float t = Mathf.Clamp01(age / History);
                    float x = (left ? -1f : 1f) * t * HalfLength;
                    float z = baseZ - 0.22f * t * t; // the tips wrap toward the viewer
                    float taper = 1f - WaveNeonTint.Ease(0.72f, 1f, t);
                    float thin = 0.3f + 0.7f * taper;

                    float height = Rest + reach * level * tooth + 0.006f * Mathf.Sin(9f * (_time - age) + lane * 1.7f);
                    float hue = Mathf.Lerp(HueFrom[lane], HueTo[lane], t);
                    float bright = lift * (1f + 0.9f * level);
                    Color line = WaveNeonTint.Light(_ramp, hue, bright, taper);
                    Point(lane, k, new Vector3(x, baseY + height, z), line, lineWidth * (0.7f + 0.5f * level) * thin);

                    // The body: clear at the foot of the ridge, hot along the line.
                    Color foot = WaveNeonTint.Light(_ramp, hue, 0.85f * lift, 0.9f * taper);
                    Color hem = WaveNeonTint.Light(_ramp, hue, lift * (1.15f + 0.7f * level), 1f * taper);
                    Rung(lane, k, new Vector3(x, baseY, z), new Vector3(x, baseY + height, z), foot, hem);
                }
            }
        }

        // Where the strikes land: a bright node on every ridge, a column of lightning and a soft glow behind.
        void DrawCentre(float e)
        {
            for (int lane = 0; lane < Lanes; lane++)
            {
                float top = (lane - 2) * _gap + Rest + Reach[lane] * _peak[lane] * Mathf.Max(_headLeft[lane], _headRight[lane]);
                float hue = HueFrom[lane];
                float glow = Mathf.Clamp01(_peak[lane] * 1.4f);
                Sprite(FirstHead + lane, new Vector3(0f, top, lane * LaneDepth - 0.01f), 0.045f + 0.06f * glow,
                    WaveNeonTint.Light(_ramp, hue, 1.4f + 0.8f * glow, 0.45f + 0.55f * glow));
            }

            Sprite(Aura, new Vector3(0f, 0.04f, 0.3f), 0.62f + 0.14f * _strike,
                WaveNeonTint.Light(_ramp, 0.25f, 0.7f, 0.12f + 0.07f * e + 0.24f * _strike));

            if (_strike < 0.18f)
            {
                _mesh.HideStrand(Bolt);
                return;
            }

            float bottom = -2f * _gap - 0.1f;
            float topY = 2f * _gap + 0.34f;
            for (int j = 0; j < BoltPoints; j++)
            {
                float v = j / (float)(BoltPoints - 1);
                float window = 4f * v * (1f - v);
                Point(Bolt, j, new Vector3(_kink[j] * 0.05f * window, Mathf.Lerp(bottom, topY, v), -0.04f),
                    WaveNeonTint.Light(_ramp, 0.08f + 0.5f * v, 3f, _strike * _strike * (0.3f + 0.7f * window)),
                    (0.008f + 0.034f * _strike) * (0.35f + 0.65f * window));
            }
        }

        // Treble sparks ride outward at the speed of the recording, each along one of the ridges.
        void UpdateSparks(AudioFeatures features, bool silent, float dt)
        {
            if (!silent && features.TrebleBeat)
            {
                for (int n = 0; n < 6; n++)
                {
                    int s = _nextSpark;
                    _nextSpark = (_nextSpark + 1) % Sparks;
                    _spark[s] = new Vector3(n % 2 == 0 ? -1f : 1f, Range(0.03f, 0.16f), Mathf.Floor(Range(1.5f, 5f)));
                    _sparkAge[s] = Range(0f, 0.05f);
                    _sparkLife[s] = Range(0.7f, 1.4f);
                }
            }

            for (int s = 0; s < Sparks; s++)
            {
                float left = 0f;
                if (_sparkLife[s] > 0f)
                {
                    _sparkAge[s] += dt;
                    left = 1f - _sparkAge[s] / _sparkLife[s];
                }

                if (left <= 0f)
                {
                    _sparkLife[s] = 0f;
                    _mesh.HideSprite(FirstSpark + s);
                    continue;
                }

                Vector3 seed = _spark[s];
                int lane = (int)seed.z;
                float t = Mathf.Clamp01(_sparkAge[s] / History);
                var at = new Vector3(
                    seed.x * t * HalfLength,
                    (lane - 2) * _gap + seed.y + 0.025f * Mathf.Sin(_sparkAge[s] * 11f + seed.y * 40f),
                    lane * LaneDepth - 0.22f * t * t);
                Sprite(FirstSpark + s, at, 0.02f + 0.02f * left, WaveNeonTint.Light(_ramp, HueTo[lane], 2f, left));
            }
        }

        float Range(float min, float max) => min + (max - min) * (float)_random.NextDouble();

        // Everything is authored at one metre scale and drawn Size times larger, so the range fills more of a
        // headset wearer's view without a single number above changing.
        void Point(int strand, int i, Vector3 position, Color color, float halfWidth) =>
            _mesh.Point(strand, i, position * Size, color, halfWidth * Size);

        void Sprite(int index, Vector3 centre, float radius, Color color) =>
            _mesh.Sprite(index, centre * Size, radius * Size, color);

        void Rung(int band, int i, Vector3 inner, Vector3 outer, Color innerColor, Color outerColor) =>
            _mesh.Rung(band, i, inner * Size, outer * Size, innerColor, outerColor);

        static void Shift(float[] values, int row, float newest)
        {
            System.Array.Copy(values, row, values, row + 1, Samples - 1);
            values[row] = newest;
        }
    }
}
