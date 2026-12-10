using System;
using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A field of light pillars in concentric rings, a round city seen from above. Around each ring runs the
    /// whole spectrum, mirrored (bass at the far side, treble in front); each ring outward is a moment older,
    /// so the music flows from the centre to the rim and a kick rolls across the field as a swell. A beacon at
    /// the middle flares with the bass and highs lift sparks off the front rows.
    /// </summary>
    public sealed class PillarFieldVisual : VisualBase
    {
        const int Rings = 10;
        const float InnerRadius = 0.18f;
        const float RingStep = 0.112f;
        const float Spacing = 0.098f;
        const float Width = 0.05f;
        const float Stub = 0.022f;
        const float Reach = 0.5f;
        const float RingSeconds = 0.06f;
        const float Hop = 1f / 60f;
        const int History = 48;
        const int Waves = 4;
        const int Lines = 3;
        const int Points = 129;
        const int Sparks = 48;
        const int BeaconGlow = Sparks;
        const int GlowSlots = BeaconGlow + 1;

        readonly BarsWaves _waves = new BarsWaves(Waves);
        readonly Vector3[] _sparkAt = new Vector3[Sparks];
        readonly float[] _sparkRise = new float[Sparks];
        readonly float[] _sparkLife = new float[Sparks];
        readonly Color[] _sparkColor = new Color[Sparks];
        readonly float[] _path = new float[Points * 3];
        readonly Color[] _lineBase = new Color[Lines * Points * 2];

        float[][] _past;
        float[][] _ringBands;
        int[] _ring;
        readonly int[] _ringStart = new int[Rings];
        float[] _from;
        float[] _to;
        Vector3[] _foot;
        int[] _pillar;
        float[] _height;
        int _beacon;
        int _head;
        int _nextSpark;
        int _sparkRound;
        float _clock;
        float _time;
        float _idle;

        Transform _field;
        BarsMesh _solid;
        BarsGlow _glow;
        RibbonMesh _floor;
        Material _solidMaterial;
        Material _glowMaterial;
        Material _lineMaterial;
        Palette _painted;
        Color _beaconColor;
        Color _trebleColor;

        public override string Name => "Pillar Field";

        public override VisualFraming Framing => new VisualFraming(1.27f, 0.12f, -28f, StagePlacement.Ground);

        protected override void OnBuild()
        {
            _time = 0f;
            _idle = 0f;
            _clock = 0f;
            _head = 0;
            _nextSpark = 0;
            _painted = null;
            _waves.Clear();
            for (int s = 0; s < Sparks; s++) _sparkLife[s] = 0f;

            int bands = Context.BandCount;
            _past = new float[History][];
            for (int h = 0; h < History; h++) _past[h] = new float[bands];
            _ringBands = new float[Rings][];
            for (int r = 0; r < Rings; r++) _ringBands[r] = new float[bands];

            int total = 0;
            for (int r = 0; r < Rings; r++) total += CountOnRing(r);
            _ring = new int[total];
            _from = new float[total];
            _to = new float[total];
            _foot = new Vector3[total];
            _pillar = new int[total];
            _height = new float[total];

            _field = new GameObject("Pillar Disc").transform;
            _field.SetParent(Root, false);
            var bounds = new Bounds(new Vector3(0f, 0.33f, 0f), new Vector3(2.55f, 0.85f, 2.55f));

            _solidMaterial = BarsKit.Owned("XrMusicViz/Bars", Context.BarMaterial);
            _solidMaterial.SetFloat("_Root", 0.22f);
            _solidMaterial.SetFloat("_Cap", 0.9f);
            _glowMaterial = BarsKit.Owned("XrMusicViz/BarsGlow", Context.BarMaterial);
            _lineMaterial = CreatureDraw.RibbonMaterial(Context.BarMaterial);

            _solid = new BarsMesh();
            int i = 0;
            for (int r = 0; r < Rings; r++)
            {
                _ringStart[r] = i;
                int count = CountOnRing(r);
                int side = count / 2;
                float radius = InnerRadius + r * RingStep;
                for (int k = 0; k < count; k++, i++)
                {
                    float angle = (k + 0.5f) / count * Mathf.PI * 2f;
                    int mirrored = k < side ? k : count - 1 - k;
                    _ring[i] = r;
                    _from[i] = mirrored / (float)side;
                    _to[i] = (mirrored + 1) / (float)side;
                    _foot[i] = new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
                    var tangent = new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle));
                    _pillar[i] = _solid.Bar(_foot[i], Vector3.up, tangent, Width, Width * 0.86f, 0.9f, 0f);
                }
            }

            _beacon = _solid.Gem(Vector3.zero, Vector3.up, Vector3.right, 0.045f, 0.085f);
            _solid.Commit("Pillars", _field, _solidMaterial, bounds);
            _glow = new BarsGlow("Pillar Sparks", GlowSlots, _field, _glowMaterial, bounds);
            _floor = new RibbonMesh("Pillar Floor", Lines, Points, _lineMaterial, _field);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (!ReferenceEquals(palette, _painted)) Paint(palette);

            _time += dt;
            _idle = BarsKit.Idle(_idle, features.Silent, dt);
            if (features.Beat) _waves.Start(0.6f + 0.4f * features.BeatStrength);
            _waves.Step(dt, Rings * RingSeconds + 0.2f);

            Remember(features, dt);
            TickPillars();
            if (features.TrebleBeat) Throw();
            TickSparks(dt);
            TickFloor(features);

            _field.localRotation = Quaternion.Euler(0f, 14f * Mathf.Sin(_time * 0.17f), 0f);

            _solid.Upload();
            _glow.Upload();
            _floor.Upload();
        }

        // Keeps the recent spectra at a fixed rate, then reads each ring's spectrum from its own moment.
        void Remember(AudioFeatures features, float dt)
        {
            // A long stall only needs to refill the memory once.
            _clock = Mathf.Min(_clock + dt, Hop * History);
            while (_clock >= Hop)
            {
                _clock -= Hop;
                _head = (_head + 1) % History;
                Array.Copy(features.Bands, _past[_head], _past[_head].Length);
            }

            Array.Copy(features.Bands, _ringBands[0], _ringBands[0].Length);
            for (int r = 1; r < Rings; r++)
            {
                float back = r * RingSeconds / Hop;
                int whole = (int)back;
                float f = back - whole;
                float[] newer = _past[(_head - whole + History * 2) % History];
                float[] older = _past[(_head - whole - 1 + History * 2) % History];
                float[] into = _ringBands[r];
                for (int b = 0; b < into.Length; b++) into[b] = Mathf.Lerp(newer[b], older[b], f);
            }
        }

        void TickPillars()
        {
            for (int i = 0; i < _pillar.Length; i++)
            {
                int r = _ring[i];
                float age = r / (float)(Rings - 1);
                float level = Mathf.Clamp01(BarsKit.Slice(_ringBands[r], _from[i], _to[i]));
                float shaped = level * Mathf.Pow(level, 0.8f);
                float rest = 0.2f + 0.17f * Mathf.Sin(_time * 1.8f - r * 0.75f + _from[i] * 3.2f);
                shaped = Mathf.Lerp(shaped, rest, _idle);
                float wave = WaveAt(r);

                // A quiet range keeps a slow ripple running through it, so no part of the field lies dead.
                float ripple = 0.5f + 0.5f * Mathf.Sin(_time * 2.2f - r * 0.95f + _from[i] * 6.5f);
                ripple *= ripple * ripple;
                float height = Mathf.Max(0.07f * ripple, Reach * shaped * (1f - 0.24f * age));
                _height[i] = Stub + height + 0.11f * wave;
                float light = (0.5f + Mathf.Max(0.3f * ripple, 0.7f * shaped)) * (1f - 0.3f * age) + 0.9f * wave;
                _solid.Set(_pillar[i], _height[i], 0f, light);
            }
        }

        float WaveAt(int ring)
        {
            float sum = 0f;
            for (int w = 0; w < Waves; w++)
            {
                float strength = _waves.Strength(w);
                if (strength <= 0f) continue;
                float d = (ring - _waves.Age(w) / RingSeconds) / 0.8f;
                sum += strength * Mathf.Exp(-d * d);
            }

            return Mathf.Min(1.2f, sum);
        }

        // Highs lift sparks off the pillars at the front, where the treble lives.
        void Throw()
        {
            _sparkRound++;
            for (int n = 0; n < 12; n++)
            {
                int r = (int)(BarsKit.Hash(n, _sparkRound) * Rings);
                int count = CountOnRing(r);
                // The middle half of each ring faces the viewer.
                int i = _ringStart[r] + count / 4 + (int)(BarsKit.Hash(n + 59, _sparkRound) * (count / 2));
                int s = _nextSpark;
                _nextSpark = (_nextSpark + 1) % Sparks;
                _sparkAt[s] = _foot[i] + Vector3.up * (_height[i] + 0.02f);
                _sparkRise[s] = 0.22f + 0.3f * BarsKit.Hash(n + 17, _sparkRound);
                _sparkLife[s] = 0.7f;
                _sparkColor[s] = _trebleColor;
            }
        }

        void TickSparks(float dt)
        {
            for (int s = 0; s < Sparks; s++)
            {
                if (_sparkLife[s] <= 0f)
                {
                    _glow.Hide(s);
                    continue;
                }

                _sparkLife[s] -= dt;
                _sparkAt[s] += Vector3.up * (_sparkRise[s] * dt);
                float life = Mathf.Clamp01(_sparkLife[s] / 0.7f);
                _glow.Dot(s, _sparkAt[s], 0.018f + 0.018f * life, _sparkColor[s], life);
            }
        }

        // The floor circles and the beacon: where each kick starts and, a moment later, where it lands.
        void TickFloor(AudioFeatures features)
        {
            float bass = Mathf.Lerp(features.Bass, 0.3f + 0.18f * Mathf.Sin(_time * 1.8f), _idle);
            float kick = features.BassHit;
            Color[] colors = _floor.Colors;
            for (int line = 0; line < Lines; line++)
            {
                float glow = line == 0 ? 0.55f + 0.5f * bass + 1.2f * kick
                    : line == 1 ? 0.35f + 0.5f * WaveAt(Rings / 2) + 0.3f * features.MidHit
                    : 0.45f + 0.6f * features.Mid + 0.5f * features.MidHit + 1.2f * WaveAt(Rings - 1);
                for (int s = 0; s < Points; s++)
                {
                    int v = (line * Points + s) * 2;
                    Color c = _lineBase[v];
                    c.r *= glow;
                    c.g *= glow;
                    c.b *= glow;
                    colors[v] = c;
                    colors[v + 1] = c;
                }
            }

            float height = 0.13f + 0.05f * bass + 0.07f * kick + 0.012f * Mathf.Sin(_time * 1.3f);
            _solid.Set(_beacon, 0f, height, 0.9f + 0.5f * bass + 0.7f * kick);
            _glow.Dot(BeaconGlow, Vector3.up * height, 0.14f + 0.06f * bass + 0.1f * kick, _beaconColor, 0.25f + 0.2f * bass + 0.5f * kick);
        }

        void Paint(Palette palette)
        {
            _painted = palette;
            for (int i = 0; i < _pillar.Length; i++)
            {
                float position = (_from[i] + _to[i]) * 0.5f;
                _solid.Paint(_pillar[i], BarsKit.Lit(palette, position, 0.82f));
            }

            _beaconColor = BarsKit.Pale(BarsKit.Lit(palette, 0f), 0.3f);
            _trebleColor = BarsKit.Pale(BarsKit.Lit(palette, 1f), 0.4f);
            _solid.Paint(_beacon, _beaconColor);
            _solid.UploadColors();

            for (int line = 0; line < Lines; line++)
            {
                float radius = line == 0 ? 0.095f : line == 1 ? InnerRadius + (Rings * 0.5f - 0.5f) * RingStep
                    : InnerRadius + (Rings - 0.4f) * RingStep;
                for (int s = 0; s < Points; s++)
                {
                    float angle = s / (float)(Points - 1) * Mathf.PI * 2f;
                    _path[s * 3] = Mathf.Sin(angle) * radius;
                    _path[s * 3 + 1] = 0.002f;
                    _path[s * 3 + 2] = Mathf.Cos(angle) * radius;
                }

                Color c = BarsKit.Lit(palette, line == 0 ? 0f : line == 1 ? 0.35f : 0.7f);
                float width = line == 1 ? 0.008f : 0.014f;
                _floor.WriteGradient(line, _path, 0, c, c, width, width);
            }

            Array.Copy(_floor.Colors, _lineBase, _lineBase.Length);
        }

        protected override void OnTeardown()
        {
            _solid?.Release();
            _glow?.Release();
            if (_floor != null) CreatureDraw.DestroyOwned(_floor.Mesh);
            CreatureDraw.DestroyOwned(_solidMaterial);
            CreatureDraw.DestroyOwned(_glowMaterial);
            CreatureDraw.DestroyOwned(_lineMaterial);
            _solid = null;
            _glow = null;
            _floor = null;
            _field = null;
        }

        static int CountOnRing(int ring)
        {
            int count = Mathf.RoundToInt(Mathf.PI * 2f * (InnerRadius + ring * RingStep) / Spacing);
            return count - (count & 1);
        }
    }
}
