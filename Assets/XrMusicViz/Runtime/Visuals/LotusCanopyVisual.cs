using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A great lotus, tipped toward the viewer: three whorls of cupped petals (16, 12 and 8) around a glowing
    /// seed pod and its stamens, over a canopy of leaves drawn in light. It opens from bud to full bloom with
    /// the energy of the song, the outer petals first. Outer petals hear the lows, middle the mids, inner the
    /// highs. A kick flexes the petals and sends a ring of light from the heart to the tips and leaves; mids run
    /// a wave round the middle whorl; highs lift pollen from the heart.
    /// </summary>
    public sealed class LotusCanopyVisual : VisualBase
    {
        const int Petals = 36;               // LOTUS_PETALS in XrLotusCanopy.shader
        const int Rows = 16;
        const int Columns = 9;
        const int Ripples = 3;               // LOTUS_RIPPLES in the shader
        const int Stamens = 28;
        const int StamenPoints = 7;
        const int Leaves = 8;
        const int LeafPoints = 20;
        const int Pollen = 96;
        const float Tilt = 52f;              // degrees the face tips toward the viewer, enough to see the seed pod
        const float RippleSeconds = 0.35f;
        const float Reach = 0.9f;            // the distance the ripple is measured against, as in the shader

        // Outer, middle and inner whorl.
        static readonly int[] Count = { 16, 12, 8 };
        static readonly float[] Length = { 0.80f, 0.64f, 0.47f };
        static readonly float[] Width = { 0.27f, 0.26f, 0.215f };
        static readonly float[] BaseRadius = { 0.095f, 0.077f, 0.062f };
        static readonly float[] BaseLift = { -0.025f, 0.002f, 0.03f };
        static readonly float[] Stagger = { 0f, 0.5f, 0.25f };       // petals turned, so whorls interleave
        static readonly float[] BudAngle = { 67f, 76f, 83f };        // degrees above the flower's own plane
        static readonly float[] OpenAngle = { 6f, 24f, 46f };
        static readonly float[] BudCurl = { 26f, 22f, 14f };         // degrees the petal turns up along its length
        static readonly float[] OpenCurl = { 30f, 28f, 22f };
        static readonly float[] BudCup = { 0.62f, 0.68f, 0.74f };
        static readonly float[] OpenCup = { 0.38f, 0.46f, 0.56f };
        static readonly float[] Low = { 0f, 0.30f, 0.62f };
        static readonly float[] High = { 0.34f, 0.66f, 1f };
        static readonly float[] Hue = { 0.30f, 0.46f, 0.62f };

        static readonly int PetalId = Shader.PropertyToID("_Petal");
        static readonly int PetalTintId = Shader.PropertyToID("_PetalTint");
        static readonly int RippleId = Shader.PropertyToID("_Ripple");
        static readonly int CupId = Shader.PropertyToID("_Cup");
        static readonly int RootId = Shader.PropertyToID("_Root");
        static readonly int HeartId = Shader.PropertyToID("_Heart");

        struct Ripple
        {
            public float At, Strength;
        }

        readonly Vector4[] _petal = new Vector4[Petals];
        readonly Vector4[] _petalTint = new Vector4[Petals];
        readonly Vector4[] _ripple = new Vector4[Ripples];
        readonly Ripple[] _ripples = new Ripple[Ripples];
        readonly float[] _level = new float[Petals];
        readonly float[] _open = new float[3];
        readonly float[] _flex = new float[3];
        readonly float[] _flexSpeed = new float[3];
        readonly float[] _stamenBuffer = new float[StamenPoints * 3];
        readonly float[] _leafBuffer = new float[LeafPoints * 3];
        readonly float[] _leafRipple = new float[LeafPoints];

        Transform _bloom;
        Mesh _mesh;
        Material _material, _ribbonMaterial;
        RibbonMesh _stamens, _leaves;
        GlowHalos _halos;
        MoteField _pollen;
        MobileRandom _random;
        BloomMeter _meter;
        float _time, _spin, _heart, _runAt, _runStrength, _pollenClock, _idle;
        int _rippleNext;

        public override string Name => "Lotus Canopy";

        // Panel placement turns the bloom to the viewer on every kind of screen, so it is never seen from underneath.
        public override VisualFraming Framing => new VisualFraming(1.02f, 0.02f, 0f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = _spin = _heart = _runStrength = _pollenClock = 0f;
            _idle = 2f;
            _runAt = -10f;
            _rippleNext = 0;
            _random = new MobileRandom(0x1070511Du);
            _meter = default;
            System.Array.Clear(_level, 0, Petals);
            System.Array.Clear(_flex, 0, 3);
            System.Array.Clear(_flexSpeed, 0, 3);
            for (int w = 0; w < 3; w++) _open[w] = 0.45f;
            for (int i = 0; i < Ripples; i++) _ripples[i] = new Ripple { At = -10f };

            _bloom = new GameObject("Lotus").transform;
            _bloom.SetParent(Root, false);
            _bloom.localRotation = Quaternion.Euler(-Tilt, 0f, 0f);

            _material = MobileKit.ShaderMaterial("XrMusicViz/LotusCanopy");
            if (_material != null)
            {
                _mesh = BuildFlower();
                MobileKit.AddMesh(_bloom, "Lotus Petals", _mesh, _material);
            }

            _ribbonMaterial = CreatureDraw.RibbonMaterial(Context.BarMaterial);
            _stamens = new RibbonMesh("Lotus Stamens", Stamens, StamenPoints, _ribbonMaterial, _bloom);
            _leaves = new RibbonMesh("Lotus Leaves", Leaves * 3, LeafPoints, _ribbonMaterial, _bloom);
            BuildLeaves();
            _halos = new GlowHalos(_bloom, "Lotus Glow", Context.BarMaterial, Stamens + 2 + Pollen);
            _pollen = new MoteField(Pollen);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_bloom == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _time += dt;
            bool silent = features.Silent;

            _spin = Mathf.Repeat(_spin + dt * (silent ? 2.5f : 3f + 4f * features.Mid), 360f);
            _bloom.localRotation = Quaternion.Euler(-Tilt, 0f, 0f) * Quaternion.Euler(0f, _spin, 0f);

            // Outer petals lead; the middle and inner whorls follow about 150 ms apart.
            float target = _meter.Read(features, dt);
            if (silent) target = 0.46f + 0.1f * Mathf.Sin(_time * 0.55f);
            _open[0] = MobileKit.Follow(_open[0], target, dt, 0.55f, 0.8f);
            _open[1] = MobileKit.Follow(_open[1], _open[0], dt, 0.15f, 0.15f);
            _open[2] = MobileKit.Follow(_open[2], _open[1], dt, 0.15f, 0.15f);

            if (features.Beat && !silent)
            {
                float strength = 0.55f + 0.45f * features.BeatStrength;
                _flexSpeed[0] += 2f * strength;
                _flexSpeed[1] += 1.1f * strength;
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

            for (int w = 0; w < 3; w++) MobileKit.Spring(ref _flex[w], ref _flexSpeed[w], 2f, 0.28f, dt);
            _heart = MobileKit.Follow(_heart, silent ? 0.25f + 0.08f * Mathf.Sin(_time * 1.1f) : features.Bass, dt, 0.04f, 0.2f);

            UpdatePetals(features, palette, dt, silent);
            UpdateRipples();

            Color heart = MobileKit.Pale(MobileKit.Tone(palette, 0.95f), 0.12f);
            if (_material != null)
            {
                _material.SetVectorArray(PetalId, _petal);
                _material.SetVectorArray(PetalTintId, _petalTint);
                _material.SetVectorArray(RippleId, _ripple);
                _material.SetVector(CupId, new Vector4(Mathf.Lerp(BudCup[0], OpenCup[0], _open[0]),
                    Mathf.Lerp(BudCup[1], OpenCup[1], _open[1]), Mathf.Lerp(BudCup[2], OpenCup[2], _open[2]), 0f));
                _material.SetVector(RootId, MobileKit.Linear(MobileKit.Tone(palette, 0.04f), 1f));
                _material.SetVector(HeartId, MobileKit.Linear(heart, 0.3f + 0.6f * _heart + 0.35f * features.BassHit));
            }

            _halos.Begin();
            DrawStamens(features, heart, silent);
            DrawLeaves(features, palette);
            DrawHeart(features, heart);
            SpawnPollen(features, heart, palette, dt, silent);
            _pollen.Step(dt, 0.55f, new Vector3(0f, 0.03f, 0f), _bloom, _halos, 0.95f);
            _halos.End();
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            if (_stamens != null) CreatureDraw.DestroyOwned(_stamens.Mesh);
            if (_leaves != null) CreatureDraw.DestroyOwned(_leaves.Mesh);
            CreatureDraw.DestroyOwned(_ribbonMaterial);
            _halos?.Teardown();
            _mesh = null;
            _material = _ribbonMaterial = null;
            _stamens = _leaves = null;
            _halos = null;
            _pollen = null;
            _bloom = null;
        }

        void Launch(float strength)
        {
            _ripples[_rippleNext] = new Ripple { At = _time, Strength = strength };
            _rippleNext = (_rippleNext + 1) % Ripples;
        }

        void UpdatePetals(AudioFeatures features, Palette palette, float dt, bool silent)
        {
            float runAge = _time - _runAt;
            float runHead = Mathf.Repeat(runAge * 1.7f, 1f);
            float runPower = _runStrength * Mathf.Clamp01(1.7f - runAge * 2f);
            if (silent)
            {
                runHead = Mathf.Repeat(_time * 0.12f, 1f);
                runPower = 0.35f;
            }

            int k = 0;
            for (int w = 0; w < 3; w++)
            {
                float open = _open[w];
                for (int j = 0; j < Count[w]; j++, k++)
                {
                    float turn = (j + Stagger[w]) / Count[w];
                    // Mirrored left and right: petals facing the viewer start each whorl's slice.
                    float mirror = MobileKit.Mirror(turn + 0.5f);
                    float span = High[w] - Low[w];
                    float from = Low[w] + span * mirror * 0.75f;
                    float level = silent ? 0.3f : MobileKit.Heard(features, from, from + span * 0.25f);
                    _level[k] = MobileKit.Follow(_level[k], level, dt, 0.04f, 0.18f);
                    level = _level[k];

                    float wave = 0f;
                    if (w == 1) wave = runPower * MobileKit.Bell(Mathf.Repeat(turn - runHead + 0.5f, 1f) - 0.5f, 0.09f);

                    float angle = Mathf.Lerp(BudAngle[w], OpenAngle[w], open) * Mathf.Deg2Rad
                                  - _flex[w] - level * 0.09f * (0.3f + 0.7f * open) + wave * 0.2f;
                    float curl = Mathf.Lerp(BudCurl[w], OpenCurl[w], open) * Mathf.Deg2Rad;
                    float length = 0.9f + 0.06f * open + 0.1f * level;
                    _petal[k] = new Vector4(turn * MobileKit.Turn, angle, curl, length);

                    float glow = 0.6f + 0.55f * level + 0.7f * wave;
                    if (w == 2) glow += 0.35f * features.TrebleHit;
                    if (w == 0) glow += 0.15f * features.BassHit;
                    _petalTint[k] = MobileKit.Linear(MobileKit.Tone(palette, Hue[w] + 0.2f * (mirror - 0.35f)), glow);
                }
            }
        }

        void UpdateRipples()
        {
            for (int i = 0; i < Ripples; i++)
            {
                float age = _time - _ripples[i].At;
                float strength = _ripples[i].Strength * Mathf.Clamp01(1.6f - age / RippleSeconds);
                _ripple[i] = new Vector4(age / RippleSeconds * 1.1f, strength, 0f, 0f);
            }
        }

        float RippleAt(float distance)
        {
            float sum = 0f;
            for (int i = 0; i < Ripples; i++)
            {
                if (_ripple[i].y <= 0f) continue;
                sum += _ripple[i].y * MobileKit.Bell(distance / Reach - _ripple[i].x, 0.1f);
            }

            return sum;
        }

        void DrawStamens(AudioFeatures features, Color heart, bool silent)
        {
            float open = _open[2];
            float sway = silent ? 0.008f : 0.006f + 0.022f * features.Mid;
            for (int i = 0; i < Stamens; i++)
            {
                float angle = (i + 0.5f) / Stamens * MobileKit.Turn;
                var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var onward = new Vector3(outward.z, 0f, -outward.x);
                float tall = (i & 1) == 0 ? 1f : 0.74f;
                float spread = 0.45f + 0.55f * open;
                float wobble = Mathf.Sin(_time * 2.2f + i * 1.7f) * sway;
                Vector3 tip = Vector3.zero;
                for (int n = 0; n < StamenPoints; n++)
                {
                    float q = n / (float)(StamenPoints - 1);
                    float radius = 0.062f + 0.125f * spread * q * tall;
                    float y = 0.035f + (0.19f * q - 0.06f * spread * q * q) * tall;
                    tip = outward * radius + Vector3.up * y + onward * (wobble * q * q);
                    MobileKit.Put(_stamenBuffer, n, tip);
                }

                _stamens.Write(i, _stamenBuffer, 0, heart, 0.0055f);
                for (int n = 0; n < StamenPoints; n++)
                {
                    float q = n / (float)(StamenPoints - 1);
                    Color c = MobileKit.Lit(heart, 0.35f + 0.65f * q);
                    c.a = 0.9f;
                    MobileKit.Tint(_stamens, StamenPoints, i, n, c);
                }

                Color bead = heart;
                bead.a = 0.65f + 0.35f * features.TrebleHit;
                _halos.Add(_bloom.TransformPoint(tip), 0.03f + 0.02f * features.TrebleHit, bead);
            }

            _stamens.Upload();
        }

        // Eight leaves beneath the bloom, drawn as outline and midrib. Their shape never changes.
        void BuildLeaves()
        {
            for (int leaf = 0; leaf < Leaves; leaf++)
            {
                for (int part = 0; part < 3; part++)
                {
                    float side = part - 1f;   // -1 left edge, 0 midrib, 1 right edge
                    for (int n = 0; n < LeafPoints; n++)
                    {
                        MobileKit.Put(_leafBuffer, n, LeafPoint(leaf, side, n / (float)(LeafPoints - 1)));
                    }

                    _leaves.Write(leaf * 3 + part, _leafBuffer, 0, Color.white, part == 1 ? 0.0065f : 0.011f);
                }
            }
        }

        static Vector3 LeafPoint(int leaf, float side, float q)
        {
            float angle = (leaf + 0.27f) / Leaves * MobileKit.Turn;
            var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            var onward = new Vector3(outward.z, 0f, -outward.x);
            float length = (leaf & 1) == 0 ? 1.0f : 0.86f;
            float half = 0.19f * length * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(q, 0.78f))), 0.85f);
            float radius = 0.1f + (length - 0.1f) * q;
            float y = -0.05f - 0.15f * q + 0.17f * q * q * q + Mathf.Abs(side) * half * 0.22f;
            return outward * radius + onward * (side * half) + Vector3.up * y;
        }

        void DrawLeaves(AudioFeatures features, Palette palette)
        {
            Color color = MobileKit.Tone(palette, 0.86f);
            float level = VisualUtil.BandRange(features, 0f, 0.2f);
            for (int n = 0; n < LeafPoints; n++) _leafRipple[n] = RippleAt(0.1f + 0.85f * n / (LeafPoints - 1f));

            for (int leaf = 0; leaf < Leaves; leaf++)
            {
                for (int part = 0; part < 3; part++)
                {
                    for (int n = 0; n < LeafPoints; n++)
                    {
                        float q = n / (float)(LeafPoints - 1);
                        Color c = MobileKit.Lit(color, 0.5f + 0.25f * level + 1.1f * _leafRipple[n]);
                        c.a = (part == 1 ? 0.6f : 0.85f) * Mathf.Clamp01(q * 2.4f + 0.1f);
                        MobileKit.Tint(_leaves, LeafPoints, leaf * 3 + part, n, c);
                    }
                }
            }

            _leaves.Upload();
        }

        void DrawHeart(AudioFeatures features, Color heart)
        {
            Vector3 at = _bloom.TransformPoint(new Vector3(0f, 0.1f, 0f));
            Color core = heart;
            core.a = 0.35f + 0.3f * features.BassHit;
            _halos.Add(at, 0.2f + 0.16f * _heart + 0.05f * features.BassHit, core);
            Color wide = heart;
            wide.a = 0.07f + 0.16f * _heart;
            _halos.Add(at, 0.62f, wide);
        }

        void SpawnPollen(AudioFeatures features, Color heart, Palette palette, float dt, bool silent)
        {
            _pollenClock += dt * (silent ? 3f : 2f + 18f * features.Treble);
            // A puff of twelve: the pool holds ninety-six, and these live for about two seconds.
            if (features.TrebleBeat && !silent) _pollenClock += 12f;
            while (_pollenClock >= 1f)
            {
                _pollenClock -= 1f;
                float angle = _random.Range(0f, MobileKit.Turn);
                float radius = Mathf.Sqrt(_random.Next()) * 0.13f;
                var at = new Vector3(Mathf.Sin(angle) * radius, _random.Range(0.1f, 0.2f), Mathf.Cos(angle) * radius);
                var velocity = new Vector3(Mathf.Sin(angle) * _random.Range(0.02f, 0.16f), _random.Range(0.1f, 0.34f),
                    Mathf.Cos(angle) * _random.Range(0.02f, 0.16f));
                Color mote = _random.Next() < 0.6f ? heart : MobileKit.Pale(MobileKit.Tone(palette, 0.35f), 0.3f);
                _pollen.Spawn(at, velocity, mote, _random.Range(0.018f, 0.034f), _random.Range(1.4f, 2.6f));
            }
        }

        // The petals (shaped on the GPU from a flat grid) and the seed pod at the heart.
        // uv0 = (petal, whorl, length, width), uv1 = (base radius, base height, seed, kind 0 petal, 1 pod side,
        // 2 pod top, 3 seed).
        Mesh BuildFlower()
        {
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var a = new List<Vector4>();
            var b = new List<Vector4>();
            var triangles = new List<int>();

            int k = 0;
            for (int w = 0; w < 3; w++)
            {
                for (int j = 0; j < Count[w]; j++, k++)
                {
                    int first = positions.Count;
                    for (int r = 0; r < Rows; r++)
                    {
                        for (int c = 0; c < Columns; c++)
                        {
                            positions.Add(new Vector3(c / (float)(Columns - 1) * 2f - 1f, r / (float)(Rows - 1), 0f));
                            normals.Add(Vector3.up);
                            a.Add(new Vector4(k, w, Length[w], Width[w]));
                            b.Add(new Vector4(BaseRadius[w], BaseLift[w], 0f, 0f));
                        }
                    }

                    for (int r = 0; r < Rows - 1; r++)
                    {
                        for (int c = 0; c < Columns - 1; c++)
                        {
                            int v = first + r * Columns + c;
                            Quad(triangles, v, v + 1, v + Columns, v + Columns + 1);
                        }
                    }
                }
            }

            BuildPod(positions, normals, a, b, triangles);
            var mesh = new Mesh { name = "Lotus", indexFormat = IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, a);
            mesh.SetUVs(1, b);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(new Vector3(0f, 0.36f, 0f), new Vector3(1.95f, 1.1f, 1.95f));
            return mesh;
        }

        static void Quad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(b);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(d);
        }

        // The lotus seed pod: an upturned cone with a flat top set with seeds.
        static void BuildPod(List<Vector3> positions, List<Vector3> normals, List<Vector4> a, List<Vector4> b,
            List<int> triangles)
        {
            const int Segments = 20;
            const float Foot = 0f;
            const float Top = 0.082f;
            const float Narrow = 0.042f;
            const float Wide = 0.078f;

            void Add(Vector3 position, Vector3 normal, float kind)
            {
                positions.Add(position);
                normals.Add(normal);
                a.Add(Vector4.zero);
                b.Add(new Vector4(0f, 0f, 0f, kind));
            }

            int side = positions.Count;
            for (int s = 0; s <= Segments; s++)
            {
                float angle = s / (float)Segments * MobileKit.Turn;
                var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var normal = (outward * (Top - Foot) + Vector3.down * (Wide - Narrow)).normalized;
                Add(outward * Narrow + Vector3.up * Foot, normal, 1f);
                Add(outward * Wide + Vector3.up * Top, normal, 1f);
            }

            for (int s = 0; s < Segments; s++) Quad(triangles, side + s * 2, side + s * 2 + 2, side + s * 2 + 1, side + s * 2 + 3);

            int centre = positions.Count;
            Add(new Vector3(0f, Top + 0.006f, 0f), Vector3.up, 2f);
            for (int s = 0; s <= Segments; s++)
            {
                float angle = s / (float)Segments * MobileKit.Turn;
                Add(new Vector3(Mathf.Sin(angle) * Wide, Top, Mathf.Cos(angle) * Wide), Vector3.up, 2f);
            }

            for (int s = 0; s < Segments; s++)
            {
                triangles.Add(centre);
                triangles.Add(centre + 1 + s);
                triangles.Add(centre + 2 + s);
            }

            // One seed in the middle, six round it, twelve outside those.
            for (int i = 0; i < 19; i++)
            {
                float radius = i == 0 ? 0f : i < 7 ? 0.028f : 0.056f;
                float angle = i == 0 ? 0f : i < 7 ? (i - 1) / 6f * MobileKit.Turn : (i - 7 + 0.5f) / 12f * MobileKit.Turn;
                var at = new Vector3(Mathf.Sin(angle) * radius, Top + 0.0075f - radius * 0.05f, Mathf.Cos(angle) * radius);
                int hub = positions.Count;
                Add(at + Vector3.up * 0.004f, Vector3.up, 3f);
                for (int s = 0; s <= 6; s++)
                {
                    float round = s / 6f * MobileKit.Turn;
                    Add(at + new Vector3(Mathf.Sin(round), 0f, Mathf.Cos(round)) * 0.0095f, Vector3.up, 3f);
                }

                for (int s = 0; s < 6; s++)
                {
                    triangles.Add(hub);
                    triangles.Add(hub + 1 + s);
                    triangles.Add(hub + 2 + s);
                }
            }
        }
    }
}
