using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A blossom of coloured glass facing the viewer: three whorls of twelve spoon-shaped petals (lows outside,
    /// mids between, highs inside) around a domed disc of florets, with the palette wheeling round it. Each petal
    /// lengthens and brightens with its slice of the spectrum, mirrored so the flower stays symmetric. It opens
    /// from bud to bloom with the energy of the song; a kick claps the outer petals forward and sends light out
    /// from the centre; mids run a wave round the middle whorl; highs puff pollen.
    /// </summary>
    public sealed class ChromaFlowerVisual : VisualBase
    {
        const int PerWhorl = 12;
        const int Petals = PerWhorl * 3;     // CHROMA_PETALS in XrChromaFlower.shader
        const int Rows = 16;
        const int Columns = 9;
        const int Florets = 120;
        const int Ripples = 3;               // CHROMA_RIPPLES in the shader
        const int Pollen = 220;
        const float RippleSeconds = 0.4f;

        // Outer, middle and inner whorl, drawn in this order (back to front).
        static readonly float[] Length = { 0.70f, 0.51f, 0.34f };
        static readonly float[] Width = { 0.250f, 0.200f, 0.150f };
        static readonly float[] BaseRadius = { 0.115f, 0.095f, 0.075f };
        static readonly float[] Depth = { 0.06f, 0f, -0.05f };       // metres behind the middle whorl
        static readonly float[] Cup = { 0.30f, 0.36f, 0.42f };
        static readonly float[] Stagger = { 0f, 0.5f, 0f };
        static readonly float[] BudAngle = { 54f, 62f, 70f };        // degrees the petal leans toward the viewer
        static readonly float[] OpenAngle = { 2f, 14f, 30f };
        static readonly float[] BudCurl = { 26f, 22f, 16f };
        static readonly float[] OpenCurl = { 24f, 24f, 24f };
        static readonly float[] Low = { 0f, 0.30f, 0.62f };
        static readonly float[] High = { 0.34f, 0.66f, 1f };
        static readonly float[] HueFrom = { 0.0f, 0.18f, 0.38f };
        static readonly float[] TurnRate = { 4.5f, -3.5f, 5.5f };     // degrees a second, in the flower's plane

        static readonly int PetalId = Shader.PropertyToID("_Petal");
        static readonly int PetalTintId = Shader.PropertyToID("_PetalTint");
        static readonly int RippleId = Shader.PropertyToID("_Ripple");
        static readonly int DiscId = Shader.PropertyToID("_Disc");
        static readonly int FloretAId = Shader.PropertyToID("_FloretA");
        static readonly int FloretBId = Shader.PropertyToID("_FloretB");

        struct Ripple
        {
            public float At, Strength;
        }

        readonly Vector4[] _petal = new Vector4[Petals];
        readonly Vector4[] _petalTint = new Vector4[Petals];
        readonly Vector4[] _ripple = new Vector4[Ripples];
        readonly Ripple[] _ripples = new Ripple[Ripples];
        readonly float[] _level = new float[Petals];
        readonly float[] _spin = new float[3];
        readonly float[] _flex = new float[3];
        readonly float[] _flexSpeed = new float[3];

        Transform _flower;
        Mesh _mesh;
        Material _material;
        GlowHalos _halos;
        MoteField _pollen;
        MobileRandom _random;
        BloomMeter _meter;
        float _time, _open, _hueTurn, _wavePhase, _runAt, _runStrength, _pollenClock, _bass, _idle;
        int _rippleNext;

        public override string Name => "Chroma Flower";

        public override VisualFraming Framing => new VisualFraming(0.92f, 0f, 0f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = _hueTurn = _wavePhase = _runStrength = _pollenClock = _bass = 0f;
            _open = 0.5f;
            _idle = 2f;
            _runAt = -10f;
            _rippleNext = 0;
            _random = new MobileRandom(0xF10F3EEDu);
            _meter = default;
            System.Array.Clear(_level, 0, Petals);
            System.Array.Clear(_spin, 0, 3);
            System.Array.Clear(_flex, 0, 3);
            System.Array.Clear(_flexSpeed, 0, 3);
            for (int i = 0; i < Ripples; i++) _ripples[i] = new Ripple { At = -10f };

            _flower = new GameObject("Chroma Blossom").transform;
            _flower.SetParent(Root, false);

            _material = MobileKit.ShaderMaterial("XrMusicViz/ChromaFlower");
            if (_material != null)
            {
                _mesh = BuildBlossom();
                MobileKit.AddMesh(_flower, "Blossom", _mesh, _material);
            }

            _halos = new GlowHalos(_flower, "Pollen", Context.BarMaterial, Pollen + 2);
            _pollen = new MoteField(Pollen);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_flower == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _time += dt;
            bool silent = features.Silent;

            // A slow lean from side to side shows that it has depth.
            _flower.localRotation = Quaternion.Euler(7f * Mathf.Sin(_time * 0.17f), 14f * Mathf.Sin(_time * 0.11f), 0f);

            float pace = silent ? 0.6f : 0.85f + 0.7f * features.Energy;
            for (int w = 0; w < 3; w++)
            {
                _spin[w] = Mathf.Repeat(_spin[w] + dt * TurnRate[w] * pace * Mathf.Deg2Rad, MobileKit.Turn);
            }

            float target = _meter.Read(features, dt);
            if (silent) target = 0.55f + 0.14f * Mathf.Sin(_time * 0.5f);
            _open = MobileKit.Follow(_open, target, dt, 0.55f, 0.8f);
            _hueTurn = Mathf.Repeat(_hueTurn + dt * (silent ? 0.015f : 0.012f + 0.05f * features.Centroid), 1f);
            _bass = MobileKit.Follow(_bass, silent ? 0.2f : features.Bass, dt, 0.04f, 0.2f);

            if (features.Beat && !silent)
            {
                float strength = 0.55f + 0.45f * features.BeatStrength;
                _flexSpeed[0] += 3.4f * strength;
                _flexSpeed[1] += 1.3f * strength;
                Launch(strength);
            }

            if (silent)
            {
                _idle += dt;
                if (_idle > 3.5f)
                {
                    _idle = 0f;
                    Launch(0.35f);
                }
            }

            if (features.MidBeat && !silent && _time - _runAt > 0.5f)
            {
                _runAt = _time;
                _runStrength = 0.6f + 0.4f * features.MidHit;
            }

            for (int w = 0; w < 3; w++) MobileKit.Spring(ref _flex[w], ref _flexSpeed[w], 1.9f, 0.3f, dt);

            UpdatePetals(features, palette, dt, silent);
            for (int i = 0; i < Ripples; i++)
            {
                float age = _time - _ripples[i].At;
                _ripple[i] = new Vector4(age / RippleSeconds * 1.15f,
                    _ripples[i].Strength * Mathf.Clamp01(1.7f - age / RippleSeconds), 0f, 0f);
            }

            if (_material != null)
            {
                _wavePhase = Mathf.Repeat(_wavePhase + dt * (silent ? 1.6f : 2.5f + 7f * features.Treble), MobileKit.Turn);
                _material.SetVectorArray(PetalId, _petal);
                _material.SetVectorArray(PetalTintId, _petalTint);
                _material.SetVectorArray(RippleId, _ripple);
                _material.SetVector(DiscId, new Vector4(_spin[2], _wavePhase, silent ? 0f : features.Treble,
                    0.35f * features.BassHit + 0.3f * features.TrebleHit));
                _material.SetVector(FloretAId, MobileKit.Linear(MobileKit.Pale(MobileKit.Tone(palette, 0.95f), 0.2f), 1f));
                _material.SetVector(FloretBId, MobileKit.Linear(MobileKit.Tone(palette, 0.1f), 1f));
            }

            _halos.Begin();
            Color core = MobileKit.Tone(palette, 0.9f);
            core.a = 0.22f + 0.3f * features.BassHit;
            _halos.Add(_flower.TransformPoint(new Vector3(0f, 0f, -0.1f)), 0.26f + 0.12f * _bass, core);
            core.a = 0.05f + 0.1f * _bass;
            _halos.Add(_flower.TransformPoint(new Vector3(0f, 0f, 0.08f)), 0.8f, core);
            SpawnPollen(features, palette, dt, silent);
            _pollen.Step(dt, 1.5f, new Vector3(0f, 0.03f, 0f), _flower, _halos, 0.95f);
            _halos.End();
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _halos?.Teardown();
            _mesh = null;
            _material = null;
            _halos = null;
            _pollen = null;
            _flower = null;
        }

        void Launch(float strength)
        {
            _ripples[_rippleNext] = new Ripple { At = _time, Strength = strength };
            _rippleNext = (_rippleNext + 1) % Ripples;
        }

        void UpdatePetals(AudioFeatures features, Palette palette, float dt, bool silent)
        {
            float runAge = _time - _runAt;
            float runHead = Mathf.Repeat(runAge * 1.8f, 1f);
            float runPower = _runStrength * Mathf.Clamp01(1.7f - runAge * 2f);
            if (silent)
            {
                runHead = Mathf.Repeat(_time * 0.13f, 1f);
                runPower = 0.4f;
            }

            for (int w = 0; w < 3; w++)
            {
                for (int j = 0; j < PerWhorl; j++)
                {
                    int k = w * PerWhorl + j;
                    float turn = (j + Stagger[w]) / PerWhorl;
                    float mirror = MobileKit.Mirror(turn);
                    float span = High[w] - Low[w];
                    float from = Low[w] + span * mirror * 0.75f;
                    float level = silent
                        ? 0.3f + 0.1f * Mathf.Sin(_time * 1.2f + mirror * 3f + w)
                        : MobileKit.Heard(features, from, from + span * 0.25f);
                    _level[k] = MobileKit.Follow(_level[k], level, dt, 0.035f, 0.16f);
                    level = _level[k];

                    float wave = 0f;
                    if (w == 1) wave = runPower * MobileKit.Bell(Mathf.Repeat(turn - runHead + 0.5f, 1f) - 0.5f, 0.09f);

                    float angle = Mathf.Lerp(BudAngle[w], OpenAngle[w], _open) * Mathf.Deg2Rad + _flex[w] + wave * 0.3f;
                    float curl = Mathf.Lerp(BudCurl[w], OpenCurl[w], _open) * Mathf.Deg2Rad;
                    float length = 0.8f + 0.28f * level + 0.06f * wave;
                    _petal[k] = new Vector4(turn * MobileKit.Turn + _spin[w], angle, curl, length);

                    float glow = 0.5f + 0.65f * level + 0.6f * wave;
                    if (w == 0) glow += 0.2f * features.BassHit;
                    if (w == 2) glow += 0.3f * features.TrebleHit;
                    float hue = HueFrom[w] + 0.62f * MobileKit.Mirror(turn + _hueTurn);
                    _petalTint[k] = MobileKit.Linear(MobileKit.Tone(palette, hue), glow);
                }
            }
        }

        void SpawnPollen(AudioFeatures features, Palette palette, float dt, bool silent)
        {
            _pollenClock += dt * (silent ? 3f : 1.5f + 8f * features.Treble);
            // A puff of about forty. Three beats a second at this size just fills the pool, so nothing is cut short.
            if (features.TrebleBeat && !silent) _pollenClock += 44f;
            while (_pollenClock >= 1f)
            {
                _pollenClock -= 1f;
                float angle = _random.Range(0f, MobileKit.Turn);
                var outward = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                var at = outward * (Mathf.Sqrt(_random.Next()) * 0.11f) + new Vector3(0f, 0f, -0.12f);
                // Fast enough that a puff carries out past the petals, where it shows against the dark.
                Vector3 velocity = outward * _random.Range(0.4f, 1.3f) + new Vector3(0f, 0f, -_random.Range(0.05f, 0.25f));
                Color mote = MobileKit.Pale(MobileKit.Tone(palette, _random.Next()), 0.5f);
                _pollen.Spawn(at, velocity, mote, _random.Range(0.024f, 0.05f), _random.Range(1.2f, 2.2f));
            }
        }

        // The petals (shaped on the GPU from flat grids), then the florets of the central disc.
        // Petals: uv0 = (petal, whorl, length, width), uv1 = (base radius, depth, cup, 0).
        // Florets: vertex = place on the dome, uv0 = (index, distance out, size, 0), uv1 = (corner, 0, 1).
        Mesh BuildBlossom()
        {
            var positions = new List<Vector3>();
            var a = new List<Vector4>();
            var b = new List<Vector4>();
            var triangles = new List<int>();

            for (int w = 0; w < 3; w++)
            {
                for (int j = 0; j < PerWhorl; j++)
                {
                    int first = positions.Count;
                    for (int r = 0; r < Rows; r++)
                    {
                        // Rows crowd toward the tip, where the outline turns fastest.
                        float along = 1f - Mathf.Pow(1f - r / (float)(Rows - 1), 1.5f);
                        for (int c = 0; c < Columns; c++)
                        {
                            positions.Add(new Vector3(c / (float)(Columns - 1) * 2f - 1f, along, 0f));
                            a.Add(new Vector4(w * PerWhorl + j, w, Length[w], Width[w]));
                            b.Add(new Vector4(BaseRadius[w], Depth[w], Cup[w], 0f));
                        }
                    }

                    for (int r = 0; r < Rows - 1; r++)
                    {
                        for (int c = 0; c < Columns - 1; c++)
                        {
                            int v = first + r * Columns + c;
                            triangles.Add(v);
                            triangles.Add(v + Columns);
                            triangles.Add(v + 1);
                            triangles.Add(v + 1);
                            triangles.Add(v + Columns);
                            triangles.Add(v + Columns + 1);
                        }
                    }
                }
            }

            // Florets in a golden-angle spiral over a low dome, outermost (and furthest back) drawn first.
            for (int n = Florets - 1; n >= 0; n--)
            {
                float out01 = Mathf.Sqrt((n + 0.5f) / Florets);
                float angle = n * 2.399963f;
                var at = new Vector3(Mathf.Sin(angle) * out01 * 0.135f, Mathf.Cos(angle) * out01 * 0.135f,
                    -0.065f - 0.06f * (1f - out01 * out01));
                float size = 0.0105f + 0.0055f * out01;
                int first = positions.Count;
                for (int c = 0; c < 4; c++)
                {
                    positions.Add(at);
                    a.Add(new Vector4(n / (float)Florets, out01, size, 0f));
                    b.Add(new Vector4((c & 1) == 0 ? -1f : 1f, c < 2 ? -1f : 1f, 0f, 1f));
                }

                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 1);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
            }

            var mesh = new Mesh { name = "Chroma Blossom", indexFormat = IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, a);
            mesh.SetUVs(1, b);
            mesh.SetTriangles(triangles, 0);
            // Buds lean up to 0.7 m toward the viewer (-z), and the whorls sit up to 0.06 m behind the middle one.
            mesh.bounds = new Bounds(new Vector3(0f, 0f, -0.32f), new Vector3(1.9f, 1.9f, 1.4f));
            return mesh;
        }
    }
}
