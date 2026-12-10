using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A crown of light. Sixty-four gem-pointed spikes stand on a jewelled circlet and carry the spectrum
    /// mirrored, bass at the far side and treble meeting at the front, with a jewel floating at each spike's
    /// peak. Arches meet over the middle under an orb. A kick sends two sparks racing round the band from the
    /// bass to the front while the crown dips and springs back; mids run beads up the arches; highs glint in
    /// the jewels and pendants.
    /// </summary>
    public sealed class CrownBarsVisual : VisualBase
    {
        const int Spikes = 64;
        const int Half = Spikes / 2;
        const float Radius = 0.84f;
        const float RimTop = -0.1f;
        const float RimBottom = -0.22f;
        const float Flare = 10f;
        const float Stub = 0.05f;
        const float Reach = 0.48f;
        const float Point = 0.06f;
        const float OrbHeight = 0.455f;
        const float ArchTop = 0.47f;
        const int Jewels = 32;
        const int Drops = 16;
        const int Arches = 4;
        const int Pearls = 5;
        const int Points = 97;
        const int Lines = 4 + Arches;
        const int Waves = 4;
        const float WaveSeconds = 0.34f;

        // Glow slots.
        const int CrestGlow = 0;
        const int JewelGlow = CrestGlow + Spikes;
        const int SparkGlow = JewelGlow + Jewels;
        const int BeadGlow = SparkGlow + Waves * 2;
        const int OrbGlow = BeadGlow + Arches;
        const int GlowSlots = OrbGlow + 1;

        readonly float[] _level = new float[Half];
        readonly float[] _hold = new float[Half];
        readonly Vector3[] _foot = new Vector3[Spikes];
        readonly Vector3[] _lean = new Vector3[Spikes];
        readonly Vector3[] _jewelAt = new Vector3[Jewels];
        readonly int[] _spike = new int[Spikes];
        readonly int[] _crest = new int[Spikes];
        readonly int[] _jewel = new int[Jewels];
        readonly int[] _string = new int[Drops];
        readonly int[] _drop = new int[Drops];
        readonly int[] _pearl = new int[Arches * Pearls];
        readonly Color[] _crestColor = new Color[Half];
        readonly Color[] _jewelColor = new Color[2];
        readonly BarsWaves _waves = new BarsWaves(Waves);
        readonly float[] _path = new float[Points * 3];
        readonly Color[] _lineBase = new Color[Lines * Points * 2];

        Transform _crown;
        BarsMesh _solid;
        BarsGlow _glow;
        RibbonMesh _lines;
        Material _solidMaterial;
        Material _glowMaterial;
        Material _lineMaterial;
        BarsSpring _bob;
        Palette _painted;
        Color _sparkColor;
        Color _orbColor;
        int _orb;
        int _finial;
        int _glintRound;
        float _bead;
        float _beadStrength;
        float _time;
        float _idle;

        public override string Name => "Crown Bars";

        // Ground, not Floating: under the overhead stage a Floating crown hangs upright and is seen straight up
        // its axis, so only the circlet shows. Ground tips it to the three-quarter view it was composed for.
        public override VisualFraming Framing => new VisualFraming(1.04f, 0.06f, -16f, StagePlacement.Ground);

        protected override void OnBuild()
        {
            _time = 0f;
            _idle = 0f;
            _bead = 2f;
            _glintRound = 0;
            _bob = default;
            _waves.Clear();
            _painted = null;

            _crown = new GameObject("Crown").transform;
            _crown.SetParent(Root, false);
            var bounds = new Bounds(new Vector3(0f, 0.12f, 0f), new Vector3(2.05f, 1.02f, 2.05f));

            _solidMaterial = BarsKit.Owned("XrMusicViz/Bars", Context.BarMaterial);
            _solidMaterial.SetFloat("_Root", 0.42f);
            _solidMaterial.SetFloat("_Cap", 0.7f);
            _glowMaterial = BarsKit.Owned("XrMusicViz/BarsGlow", Context.BarMaterial);
            _lineMaterial = CreatureDraw.RibbonMaterial(Context.BarMaterial);

            BuildSolids();
            _solid.Commit("Crown Stones", _crown, _solidMaterial, bounds);
            _glow = new BarsGlow("Crown Glow", GlowSlots, _crown, _glowMaterial, bounds);
            _lines = new RibbonMesh("Crown Gold", Lines, Points, _lineMaterial, _crown);
        }

        void BuildSolids()
        {
            _solid = new BarsMesh();
            float lean = Flare * Mathf.Deg2Rad;
            for (int k = 0; k < Spikes; k++)
            {
                float angle = (k + 0.5f) / Spikes * Mathf.PI * 2f;
                Vector3 outward = Around(angle);
                Vector3 tangent = Tangent(angle);
                _foot[k] = outward * Radius + Vector3.up * RimTop;
                _lean[k] = outward * Mathf.Sin(lean) + Vector3.up * Mathf.Cos(lean);
                _spike[k] = _solid.Bar(_foot[k], _lean[k], tangent, 0.05f, 0.032f, 0.6f, Point);
                _crest[k] = _solid.Gem(_foot[k], _lean[k], tangent, 0.016f, 0.028f);
            }

            for (int j = 0; j < Jewels; j++)
            {
                float angle = j / (float)Jewels * Mathf.PI * 2f;
                float size = (j & 1) == 0 ? 0.027f : 0.017f;
                _jewelAt[j] = Around(angle) * (Radius + 0.008f) + Vector3.up * ((RimTop + RimBottom) * 0.5f);
                _jewel[j] = _solid.Gem(_jewelAt[j], Around(angle), Tangent(angle), size, size * 0.65f);
            }

            for (int d = 0; d < Drops; d++)
            {
                float angle = (d + 0.5f) / Drops * Mathf.PI * 2f;
                Vector3 hang = Around(angle) * (Radius - 0.012f) + Vector3.up * RimBottom;
                _string[d] = _solid.Bar(hang, Vector3.down, Tangent(angle), 0.005f, 0.005f, 1f, 0f);
                _drop[d] = _solid.Gem(hang, Vector3.down, Tangent(angle), 0.015f, 0.029f);
            }

            for (int a = 0; a < Arches; a++)
            {
                for (int p = 0; p < Pearls; p++)
                {
                    float angle = ArchAngle(a);
                    _pearl[a * Pearls + p] = _solid.Gem(ArchPoint(a, PearlPlace(p)), Vector3.up, Tangent(angle), 0.018f, 0.018f);
                }
            }

            _orb = _solid.Gem(Vector3.up * OrbHeight, Vector3.up, Vector3.right, 0.062f, 0.062f);
            _finial = _solid.Gem(Vector3.up * (OrbHeight + 0.095f), Vector3.up, Vector3.right, 0.015f, 0.045f);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (!ReferenceEquals(palette, _painted)) Paint(palette);

            _time += dt;
            _idle = BarsKit.Idle(_idle, features.Silent, dt);

            if (features.Beat)
            {
                float hit = 0.6f + 0.4f * features.BeatStrength;
                _waves.Start(hit);
                _bob.V -= 1.25f * hit;
            }

            if (features.MidBeat && _bead > 0.6f)
            {
                _bead = 0f;
                _beadStrength = 0.6f + 0.4f * features.MidHit;
            }

            if (features.TrebleBeat) _glintRound++;

            _waves.Step(dt, WaveSeconds * 1.6f);
            _bob.Step(160f, 14f, dt);
            _bead = Mathf.Min(2f, _bead + dt / 0.45f);

            for (int u = 0; u < Half; u++)
            {
                float from = u / (float)Half;
                float to = (u + 1) / (float)Half;
                float rest = 0.24f + 0.16f * Mathf.Sin(_time * 1.6f - u * 0.32f);
                _level[u] = Mathf.Lerp(Shape(BarsKit.Slice(features.Bands, from, to)), rest, _idle);
                _hold[u] = Mathf.Lerp(Shape(BarsKit.Slice(features.Peaks, from, to)), rest, _idle);
            }

            TickSpikes(features);
            TickJewels(features);
            TickCentre(features);
            TickSparks();
            TickLines(features);

            _crown.localPosition = new Vector3(0f, _bob.X, 0f);
            _crown.localRotation = Quaternion.Euler(0f, 11f * Mathf.Sin(_time * 0.23f), 0f);

            _solid.Upload();
            _glow.Upload();
            _lines.Upload();
        }

        void TickSpikes(AudioFeatures features)
        {
            for (int k = 0; k < Spikes; k++)
            {
                int u = k < Half ? k : Spikes - 1 - k;
                float place = (u + 0.5f) / Half;
                float wave = WaveAt(place);
                float length = Stub + Reach * _level[u] + 0.07f * wave;
                float crest = Stub + Reach * Mathf.Max(_hold[u], _level[u]) + 0.07f * wave + Point + 0.045f;
                float glint = features.TrebleHit * (BarsKit.Hash(k, _glintRound) > 0.7f ? 1f : 0.12f) * Mathf.Clamp01(place * 1.7f - 0.35f);

                _solid.Set(_spike[k], length, 0f, 0.68f + 0.55f * _level[u] + 1.1f * wave);
                _solid.Set(_crest[k], 0f, crest, 0.85f + 0.6f * wave + 1.1f * glint);
                _glow.Dot(CrestGlow + k, _foot[k], _lean[k], crest, 0.042f + 0.045f * glint, _crestColor[u],
                    0.1f + 0.28f * _level[u] + 0.6f * glint + 0.35f * wave);
            }
        }

        void TickJewels(AudioFeatures features)
        {
            for (int j = 0; j < Jewels; j++)
            {
                float wave = WaveAt(Mirrored(j / (float)Jewels * Mathf.PI * 2f));
                float glint = features.TrebleHit * (BarsKit.Hash(j + 101, _glintRound) > 0.6f ? 1f : 0.1f);
                float breathe = 0.1f * Mathf.Sin(_time * 1.3f + j * 1.9f);
                _solid.Set(_jewel[j], 0f, 0f, 0.85f + breathe + 1.2f * glint + 0.8f * wave);
                _glow.Dot(JewelGlow + j, _jewelAt[j], 0.04f + 0.035f * glint, _jewelColor[j & 1],
                    0.14f + 0.75f * glint + 0.3f * wave);
            }

            for (int d = 0; d < Drops; d++)
            {
                float length = ((d & 1) == 0 ? 0.042f : 0.078f) + 0.006f * Mathf.Sin(_time * 2.1f + d * 2.4f);
                float glint = features.TrebleHit * (BarsKit.Hash(d + 211, _glintRound) > 0.55f ? 1f : 0.15f);
                _solid.Set(_string[d], length, 0f, 0.65f);
                _solid.Set(_drop[d], 0f, length + 0.027f, 0.85f + 1.2f * glint);
            }
        }

        void TickCentre(AudioFeatures features)
        {
            float mid = Mathf.Lerp(features.Mid, 0.3f + 0.12f * Mathf.Sin(_time * 1.1f), _idle);
            float bass = Mathf.Lerp(features.Bass, 0.3f + 0.15f * Mathf.Sin(_time * 1.4f), _idle);

            for (int a = 0; a < Arches; a++)
            {
                for (int p = 0; p < Pearls; p++)
                {
                    _solid.Set(_pearl[a * Pearls + p], 0f, 0f, 0.72f + 0.55f * mid + 1.2f * BeadAt(PearlPlace(p)));
                }

                if (_bead <= 1f)
                {
                    _glow.Dot(BeadGlow + a, ArchPoint(a, _bead), 0.085f, _sparkColor,
                        _beadStrength * Mathf.Clamp01((1f - _bead) * 6f));
                }
                else
                {
                    _glow.Hide(BeadGlow + a);
                }
            }

            _solid.Set(_orb, 0f, 0f, 0.85f + 0.45f * bass + 0.7f * features.BassHit);
            _solid.Set(_finial, 0f, 0f, 1f + 0.8f * features.TrebleHit);
            _glow.Dot(OrbGlow, Vector3.up * OrbHeight, 0.15f + 0.08f * bass + 0.08f * features.BassHit, _orbColor,
                0.24f + 0.26f * bass + 0.42f * features.BassHit);
        }

        // Each kick: two sparks leave the bass at the back and meet at the front.
        void TickSparks()
        {
            float height = (RimTop + RimBottom) * 0.5f;
            for (int w = 0; w < Waves; w++)
            {
                float strength = _waves.Strength(w);
                float head = _waves.Age(w) / WaveSeconds;
                for (int side = 0; side < 2; side++)
                {
                    int slot = SparkGlow + w * 2 + side;
                    if (strength <= 0f || head > 1.08f)
                    {
                        _glow.Hide(slot);
                        continue;
                    }

                    float angle = Mathf.PI * Mathf.Min(1f, head) * (side == 0 ? 1f : -1f);
                    Vector3 at = Around(angle) * (Radius + 0.03f) + Vector3.up * height;
                    _glow.Dot(slot, at, 0.13f, _sparkColor, strength * Mathf.Clamp01((1.08f - head) * 5f));
                }
            }
        }

        // The circlet and arches keep their shape; only the light on them moves.
        void TickLines(AudioFeatures features)
        {
            float mid = Mathf.Lerp(features.Mid, 0.3f, _idle);
            Color[] colors = _lines.Colors;
            for (int s = 0; s < Points; s++)
            {
                float t = s / (float)(Points - 1);
                float rim = 0.78f + 0.22f * features.BassHit + 1.6f * WaveAt(Mirrored(t * Mathf.PI * 2f));
                float arch = 0.5f + 0.75f * mid + 1.8f * BeadAt(t);
                for (int line = 0; line < Lines; line++)
                {
                    float k = line < 4 ? rim : arch;
                    int v = (line * Points + s) * 2;
                    Color c = _lineBase[v];
                    c.r *= k;
                    c.g *= k;
                    c.b *= k;
                    colors[v] = c;
                    colors[v + 1] = c;
                }
            }
        }

        float WaveAt(float place)
        {
            float sum = 0f;
            for (int w = 0; w < Waves; w++)
            {
                float strength = _waves.Strength(w);
                if (strength <= 0f) continue;
                float head = _waves.Age(w) / WaveSeconds;
                float d = (place - Mathf.Min(head, 1f)) / 0.12f;
                float fade = head <= 1f ? 1f : Mathf.Clamp01(1f - (head - 1f) / 0.6f);
                sum += strength * fade * Mathf.Exp(-d * d);
            }

            return Mathf.Min(1.2f, sum);
        }

        float BeadAt(float t)
        {
            if (_bead > 1.2f) return 0f;
            float d = (t - Mathf.Min(_bead, 1f)) / 0.11f;
            return _beadStrength * Mathf.Exp(-d * d) * Mathf.Clamp01((1.2f - _bead) * 5f);
        }

        void Paint(Palette palette)
        {
            _painted = palette;
            for (int u = 0; u < Half; u++)
            {
                _crestColor[u] = BarsKit.Pale(BarsKit.Lit(palette, u / (float)(Half - 1)), 0.4f);
            }

            for (int k = 0; k < Spikes; k++)
            {
                int u = k < Half ? k : Spikes - 1 - k;
                _solid.Paint(_spike[k], BarsKit.Lit(palette, u / (float)(Half - 1)));
                _solid.Paint(_crest[k], _crestColor[u]);
            }

            _jewelColor[0] = BarsKit.Pale(BarsKit.Lit(palette, 0.98f), 0.15f);
            _jewelColor[1] = BarsKit.Lit(palette, 0.4f);
            for (int j = 0; j < Jewels; j++) _solid.Paint(_jewel[j], _jewelColor[j & 1]);

            Color gold = BarsKit.Lit(palette, 0.08f);
            for (int d = 0; d < Drops; d++)
            {
                _solid.Paint(_string[d], gold);
                _solid.Paint(_drop[d], BarsKit.Pale(BarsKit.Lit(palette, 0.85f), 0.2f));
            }

            Color pearl = BarsKit.Pale(BarsKit.Lit(palette, 0.72f), 0.35f);
            for (int p = 0; p < _pearl.Length; p++) _solid.Paint(_pearl[p], pearl);
            _orbColor = BarsKit.Pale(BarsKit.Lit(palette, 0.3f), 0.12f);
            _sparkColor = BarsKit.Pale(BarsKit.Lit(palette, 0.1f), 0.55f);
            _solid.Paint(_orb, _orbColor);
            _solid.Paint(_finial, BarsKit.Pale(BarsKit.Lit(palette, 1f), 0.5f));
            _solid.UploadColors();

            PaintLines(palette, gold);
        }

        // Writes the circlet (two rims and a diamond lattice between them) and the arches, and keeps their
        // colours so the light on them can be scaled every frame.
        void PaintLines(Palette palette, Color gold)
        {
            for (int s = 0; s < Points; s++) Store(s, Around(s / (float)(Points - 1) * Mathf.PI * 2f) * Radius + Vector3.up * RimTop);
            _lines.WriteGradient(0, _path, 0, gold, gold, 0.024f, 0.024f);

            for (int s = 0; s < Points; s++) Store(s, Around(s / (float)(Points - 1) * Mathf.PI * 2f) * (Radius - 0.012f) + Vector3.up * RimBottom);
            Color lower = BarsKit.Lit(palette, 0.9f);
            _lines.WriteGradient(1, _path, 0, lower, lower, 0.022f, 0.022f);

            // Two zigzags, half a step apart, cross into diamonds; a jewel sits in each.
            Color lace = BarsKit.Lit(palette, 0.55f);
            lace.a = 0.75f;
            for (int z = 0; z < 2; z++)
            {
                for (int s = 0; s < Points; s++)
                {
                    int segment = s / 3;
                    float f = (s % 3) / 3f;
                    Vector3 a = Lattice(segment, z);
                    Vector3 b = Lattice(segment + 1, z);
                    Store(s, Vector3.Lerp(a, b, f));
                }

                _lines.WriteGradient(2 + z, _path, 0, lace, lace, 0.01f, 0.01f);
            }

            Color arch = BarsKit.Lit(palette, 0.62f);
            for (int a = 0; a < Arches; a++)
            {
                for (int s = 0; s < Points; s++) Store(s, ArchPoint(a, s / (float)(Points - 1)));
                _lines.WriteGradient(4 + a, _path, 0, arch, arch, 0.027f, 0.019f);
            }

            System.Array.Copy(_lines.Colors, _lineBase, _lineBase.Length);
        }

        static Vector3 Lattice(int step, int z)
        {
            float angle = step / (float)Jewels * Mathf.PI * 2f;
            bool top = ((step + z) & 1) == 0;
            return Around(angle) * (top ? Radius : Radius - 0.012f) + Vector3.up * (top ? RimTop : RimBottom);
        }

        void Store(int s, Vector3 p)
        {
            _path[s * 3] = p.x;
            _path[s * 3 + 1] = p.y;
            _path[s * 3 + 2] = p.z;
        }

        protected override void OnTeardown()
        {
            _solid?.Release();
            _glow?.Release();
            if (_lines != null) CreatureDraw.DestroyOwned(_lines.Mesh);
            CreatureDraw.DestroyOwned(_solidMaterial);
            CreatureDraw.DestroyOwned(_glowMaterial);
            CreatureDraw.DestroyOwned(_lineMaterial);
            _solid = null;
            _glow = null;
            _lines = null;
            _crown = null;
        }

        static float Shape(float level) => Mathf.Pow(Mathf.Clamp01(level), 1.4f);

        /// <summary>Angle 0 is the far side of the crown, pi is the front, nearest the viewer.</summary>
        static Vector3 Around(float angle) => new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

        static Vector3 Tangent(float angle) => new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle));

        static float Mirrored(float angle) => Mathf.Abs(Mathf.Repeat(angle + Mathf.PI, Mathf.PI * 2f) - Mathf.PI) / Mathf.PI;

        static float ArchAngle(int arch) => Mathf.PI * (0.25f + 0.5f * arch);

        static float PearlPlace(int pearl) => 0.17f + pearl * 0.16f;

        static Vector3 ArchPoint(int arch, float t)
        {
            float a = Mathf.Clamp01(t) * Mathf.PI * 0.5f;
            float r = Radius * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.85f) + 0.07f * Mathf.Sin(Mathf.PI * t) * (1f - t);
            float y = RimTop + (ArchTop - RimTop) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.8f) - 0.075f * Mathf.Pow(t, 6f);
            return Around(ArchAngle(arch)) * r + Vector3.up * y;
        }
    }
}
