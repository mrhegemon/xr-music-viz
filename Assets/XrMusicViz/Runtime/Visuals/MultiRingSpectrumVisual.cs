using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A spectrum amphitheatre: four curved tiers rising away from the viewer, one colour each, from bass in
    /// front to treble at the back. Every tier is a lit terrace (a glowing tread and a glowing riser under a bright
    /// lip) with 32 bars standing on it, each wrapped in its own bloom and crowned with a peak marker. Each bar
    /// listens to its own slice of the spectrum, and the upper tiers are lifted toward what their loudest moment of the
    /// last few seconds would have given them, so highs move with the same weight as the bass. A kick leaves the
    /// stage at the centre and climbs the tiers one after another; the lip of each tier flashes with the hits in its
    /// own range, and highs throw sparks off the upper rows.
    /// </summary>
    public sealed class MultiRingSpectrumVisual : VisualBase
    {
        const int Rows = 4;
        const int PerRow = 32;
        const int Side = PerRow / 2;
        const int Bars = Rows * PerRow;
        const float FirstY = -0.39f;
        const float StepY = 0.23f;
        const float CentreZ = -0.56f;
        const float HalfSpan = 90f * Mathf.Deg2Rad;
        const float Stub = 0.03f;
        const float Tread = 0.245f;        // how far back from its lip a tier's lit floor runs
        const float KickGap = 0.34f;       // never more than three kicks a second
        const float SparkLife = 0.9f;
        const float SparkCeiling = 1f;     // sparks stop climbing here, inside the declared bounds
        const float EndSegments = 5f;      // the lit floor of a tier fades out over this many bars at each end
        const float GainFloor = 0.07f;     // the quietest recent peak a bar is lifted from
        const float GainCap = 9f;          // and the most it is lifted by
        const int Arcs = Rows + 2;
        const int Points = 65;
        const int Waves = 4;
        const int Sparks = 40;

        static readonly float[] Radius = { 0.46f, 0.72f, 0.99f, 1.26f };
        // How tall a full-level bar gets: the farther tiers stand higher, so they are taller.
        static readonly float[] Reach = { 0.30f, 0.36f, 0.42f, 0.48f };
        // Where each tier's range starts in the spectrum: 40 Hz, 150 Hz, 600 Hz, 2.5 kHz, and the top tier stops near 12 kHz,
        // because music has little above that and the last bars of the tier would never move.
        static readonly float[] Edge = { 0f, 0.22f, 0.452f, 0.69f, 0.95f };
        // How much of its auto-gain each tier gets (the quietest range gets all of it), and how its levels are bent.
        static readonly float[] Lift = { 0f, 0.5f, 0.7f, 1f };
        static readonly float[] Bend = { 1.4f, 1.25f, 1.05f, 0.9f };

        readonly float[] _level = new float[Bars];
        readonly float[] _hold = new float[Bars];
        readonly float[] _run = new float[Bars];
        readonly float[] _position = new float[Bars];
        readonly float[] _jitter = new float[Bars];
        readonly float[] _capNow = new float[Bars];
        readonly float[] _waveRow = new float[Rows * Side];
        readonly float[] _barWidth = new float[Rows];
        readonly Vector3[] _foot = new Vector3[Bars];
        readonly int[] _bar = new int[Bars];
        readonly int[] _cap = new int[Bars];
        readonly int[] _bloom = new int[Bars];
        readonly int[] _glow = new int[Bars];
        readonly int[] _tread = new int[Bars];
        readonly int[] _riser = new int[Bars];
        readonly Color[] _rowColor = new Color[Rows];
        readonly Color[] _capColor = new Color[Rows];
        readonly float[] _rowMean = new float[Rows];
        readonly float[] _rowHit = new float[Rows];
        readonly float[] _path = new float[Points * 3];
        readonly Color[] _arcBase = new Color[Arcs * Points * 2];
        readonly BarsWaves _waves = new BarsWaves(Waves);
        readonly int[] _spark = new int[Sparks];
        readonly int[] _sparkBar = new int[Sparks];
        readonly float[] _sparkBase = new float[Sparks];
        readonly float[] _sparkRise = new float[Sparks];
        readonly float[] _sparkLife = new float[Sparks];
        readonly bool[] _sparkShown = new bool[Sparks];

        Transform _stage;
        BarsMesh _solid;
        MultiRingLightMesh _light;
        RibbonMesh _lips;
        Material _solidMaterial;
        Material _lightMaterial;
        Material _lineMaterial;
        Palette _painted;
        int _hubFloor;
        int _hubGlow;
        int _hubBeam;
        int _nextSpark;
        int _sparkRound;
        float _time;
        float _idle;
        float _hit;
        float _kick;
        float _midHit;
        float _trebleHit;
        float _sinceKick;
        float _sinceMid;
        float _sinceTreble;
        float _energy;

        public override string Name => "Multi-Ring Spectrum";

        // The tiers are about 2.6 m wide and 1.4 m tall; the box lets the flat camera come in until they fill a landscape
        // window (the depth is how far the front ends of the tiers stand toward the camera).
        public override VisualFraming Framing => new VisualFraming(1.25f, 0.2f, -22f, StagePlacement.Ground, 1.5f, 0.8f, 0.56f);

        protected override void OnBuild()
        {
            _time = 0f;
            _idle = 0f;
            _hit = 0f;
            _kick = 0f;
            _midHit = 0f;
            _trebleHit = 0f;
            _sinceKick = KickGap;
            _sinceMid = KickGap;
            _sinceTreble = KickGap;
            _energy = 0f;
            _painted = null;
            _nextSpark = 0;
            _waves.Clear();
            for (int i = 0; i < Bars; i++) _run[i] = 0.35f;
            for (int s = 0; s < Sparks; s++)
            {
                _sparkLife[s] = 0f;
                _sparkShown[s] = false;
            }

            _stage = new GameObject("Amphitheatre").transform;
            _stage.SetParent(Root, false);

            _solidMaterial = BarsKit.Owned("XrMusicViz/Bars", Context.BarMaterial);
            _solidMaterial.SetFloat("_Root", 0.36f);
            _solidMaterial.SetFloat("_Cap", 0.55f);
            _lightMaterial = BarsKit.Owned("XrMusicViz/MultiRingLight", Context.BarMaterial);
            _lineMaterial = CreatureDraw.RibbonMaterial(Context.BarMaterial);

            _solid = new BarsMesh();
            _light = new MultiRingLightMesh();
            float step = HalfSpan * 2f / PerRow;
            for (int row = 0; row < Rows; row++)
            {
                float width = Mathf.Min(0.058f, Radius[row] * 2f * HalfSpan / PerRow * 0.58f);
                _barWidth[row] = width;
                float span = Edge[row + 1] - Edge[row];
                float y = RowY(row);
                float lip = LipRadius(row);
                float drop = row == 0 ? 0.17f : StepY;
                for (int k = 0; k < PerRow; k++)
                {
                    int i = row * PerRow + k;
                    float angle = Angle(k);
                    Vector3 tangent = new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle));
                    _foot[i] = OnArc(Radius[row], angle, y);
                    _bar[i] = _solid.Bar(_foot[i], Vector3.up, tangent, width, width, 0.7f, 0f);
                    _cap[i] = _solid.Tile(_foot[i], Vector3.up, tangent, width * 1.08f, width * 0.78f, 0.01f);

                    // Each bar listens a little to one side of its mirror image, so twins are alike but never identical.
                    int u = Mirror(k);
                    _position[i] = Edge[row] + (u + 0.25f + (k >= Side ? 0.5f : 0f)) / Side * span;
                    _jitter[i] = 0.92f + 0.16f * BarsKit.Hash(i, 3);

                    _bloom[i] = _light.Billboard(_foot[i], MultiRingLightMesh.Tube);
                    _glow[i] = _light.Billboard(_foot[i], MultiRingLightMesh.Round);

                    // The tier's floor and the face under its lip, lit from the lip.
                    float a = -HalfSpan + k * step;
                    float b = a + step;
                    float edgeY = y - 0.004f;
                    Vector3 la = OnArc(lip, a, edgeY);
                    Vector3 lb = OnArc(lip, b, edgeY);
                    Vector3 ba = OnArc(lip + Tread, a, edgeY);
                    Vector3 bb = OnArc(lip + Tread, b, edgeY);
                    // Away from the lip the light fades (y), and toward both ends of the tier it fades too (x), so a
                    // terrace glows softly out of the dark instead of stopping at a hard edge.
                    Vector2 near0 = new Vector2(EndFade(k), 0f);
                    Vector2 near1 = new Vector2(EndFade(k + 1), 0f);
                    Vector2 far0 = new Vector2(EndFade(k), 1f);
                    Vector2 far1 = new Vector2(EndFade(k + 1), 1f);
                    _tread[i] = _light.Panel(la, lb, bb, ba, near0, near1, far1, far0, MultiRingLightMesh.Round);
                    Vector3 down = Vector3.down * drop;
                    _riser[i] = _light.Panel(la, lb, lb + down, la + down, near0, near1, far1, far0, MultiRingLightMesh.Round);
                }
            }

            // Sparks rise off fixed bars of the two upper tiers; a slot is lifted from the bar it belongs to.
            for (int s = 0; s < Sparks; s++)
            {
                int row = Rows - 1 - (s % 3 == 2 ? 1 : 0);
                _sparkBar[s] = row * PerRow + (int)(BarsKit.Hash(s, 7) * PerRow);
                _spark[s] = _light.Billboard(_foot[_sparkBar[s]], MultiRingLightMesh.Spark);
            }

            // The stage at the centre, where each kick starts: a pool of light on the floor, a glow and a column.
            Vector3 hub = new Vector3(0f, FirstY, CentreZ);
            _hubFloor = _light.Floor(hub + Vector3.down * 0.004f, MultiRingLightMesh.Round);
            _hubGlow = _light.Billboard(hub + Vector3.up * 0.02f, MultiRingLightMesh.Round);
            _hubBeam = _light.Billboard(hub, MultiRingLightMesh.Tube);

            // The boxes are as tight as the geometry allows (the flat gallery view frames a scene on them), with room for
            // the sparks to climb to SparkCeiling and for the stage's slow sway.
            _solid.Commit("Amphitheatre Bars", _stage, _solidMaterial, new Bounds(new Vector3(0f, 0.28f, 0.1f), new Vector3(2.64f, 1.4f, 1.35f)));
            _light.Commit("Amphitheatre Light", _stage, _lightMaterial, new Bounds(new Vector3(0f, 0.25f, -0.06f), new Vector3(2.72f, 1.68f, 1.7f)));
            _lips = new RibbonMesh("Amphitheatre Tiers", Arcs, Points, _lineMaterial, _stage);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_solid == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            bool repainted = !ReferenceEquals(palette, _painted);
            if (repainted) Paint(palette);

            _time += dt;
            _idle = BarsKit.Idle(_idle, features.Silent, dt);
            _sinceKick += dt;
            _sinceMid += dt;
            _sinceTreble += dt;
            _hit *= Mathf.Exp(-dt / 0.17f);
            _midHit *= Mathf.Exp(-dt / 0.17f);
            _trebleHit *= Mathf.Exp(-dt / 0.14f);

            // The beat flags only start the motion. Every flash follows this scene's own envelope, fed at most once per
            // KickGap, so nothing here can flash more than three times a second whatever the analyzer reports.
            if (features.Beat && _sinceKick >= KickGap)
            {
                _sinceKick = 0f;
                float hit = 0.6f + 0.4f * features.BeatStrength;
                _hit = Mathf.Max(_hit, hit);
                _waves.Start(hit);
            }

            if (features.MidBeat && _sinceMid >= KickGap)
            {
                _sinceMid = 0f;
                _midHit = 0.85f;
            }

            bool treble = features.TrebleBeat && _sinceTreble >= KickGap;
            if (treble)
            {
                _sinceTreble = 0f;
                _trebleHit = 0.85f;
            }

            _waves.Step(dt, 1.1f);
            float live = 1f - _idle;
            float kickTarget = _hit * live;
            _kick += (kickTarget - _kick) * (kickTarget > _kick ? 1f - Mathf.Exp(-dt * 40f) : 1f);
            _rowHit[0] = _kick;
            _rowHit[1] = _midHit * live;
            _rowHit[2] = _midHit * live;
            _rowHit[3] = _trebleHit * live;
            _energy += (features.Energy * live - _energy) * (1f - Mathf.Exp(-dt * 3f));

            TickLevels(features, dt);
            if (treble && !features.Silent) Throw();

            TickBars();
            TickLips();
            TickStage(features);
            TickSparks(dt);

            _stage.localRotation = Quaternion.Euler(0f, 7f * Mathf.Sin(_time * 0.19f), 0f);

            _solid.Upload();
            _light.Upload();
            // The lips never move, only their colour does; their positions go up once, when they are painted.
            if (repainted) _lips.Upload();
            else _lips.Mesh.SetColors(_lips.Colors);
        }

        // What every bar shows: its slice of the spectrum, lifted toward its own recent peak on the quiet tiers.
        void TickLevels(AudioFeatures features, float dt)
        {
            // Each bar remembers how loud its slice has been lately: it rises over about half a second, so one stray
            // transient does not quieten the bar for long, and it fades over several seconds.
            float decay = Mathf.Exp(-dt / 6f);
            float attack = 1f - Mathf.Exp(-dt / 0.4f);
            for (int row = 0; row < Rows; row++)
            {
                float sum = 0f;
                for (int k = 0; k < PerRow; k++)
                {
                    int i = row * PerRow + k;
                    float raw = BarsKit.At(features.Bands, _position[i]);
                    float peak = BarsKit.At(features.Peaks, _position[i]);
                    float held = _run[i] * decay;
                    if (raw > held) held += (raw - held) * attack;
                    _run[i] = held;
                    float gain = 1f + (Mathf.Clamp(0.85f / Mathf.Max(Around(_run, row * PerRow, k), GainFloor), 1f, GainCap) - 1f) * Lift[row];
                    gain *= _jitter[i];
                    float rest = 0.22f + 0.2f * Mathf.Sin(_time * 1.7f - row * 1.15f - Mirror(k) * 0.24f);
                    _level[i] = Mathf.Lerp(Shape(raw * gain, Bend[row]), rest, _idle);
                    _hold[i] = Mathf.Lerp(Shape(peak * gain, Bend[row]), rest, _idle);
                    sum += _level[i];
                }

                _rowMean[row] = sum / PerRow;
                for (int u = 0; u < Side; u++) _waveRow[row * Side + u] = WaveAt(row, u);
            }
        }

        void TickBars()
        {
            float scale = 0.92f + 0.16f * _energy;
            for (int row = 0; row < Rows; row++)
            {
                float hit = _rowHit[row];
                float mean = _rowMean[row];
                float bloomWide = Mathf.Max(0.035f, _barWidth[row] * 1.2f);
                float capRadius = 0.05f + 0.008f * row;
                float treadBase = 0.1f + 0.24f * hit + 0.12f * _energy;
                float riserBase = 0.12f + 0.2f * hit + 0.08f * _energy;
                for (int k = 0; k < PerRow; k++)
                {
                    int i = row * PerRow + k;
                    float wave = _waveRow[row * Side + Mirror(k)];
                    float level = _level[i];
                    // A quiet range still shimmers a little, so no tier ever lies flat.
                    float shimmer = 0.5f + 0.5f * Mathf.Sin(_time * 2.3f + k * 0.7f + row * 1.9f);
                    float floor = Stub + 0.014f * shimmer * shimmer;
                    float length = Mathf.Max(floor, Stub + Reach[row] * level * scale) + 0.05f * wave;
                    float cap = Mathf.Max(floor, Stub + Reach[row] * Mathf.Max(_hold[i], level) * scale) + 0.05f * wave + 0.024f;
                    _capNow[i] = cap;

                    _solid.Set(_bar[i], length, 0f, 0.72f + 0.8f * level + 1.1f * wave);
                    _solid.Set(_cap[i], 0f, cap, 1f + 0.5f * level + 0.9f * wave);

                    // The bloom wraps the bar from its foot to just past its cap; the glow sits on the cap.
                    float half = 0.5f * length;
                    _light.Drive(_bloom[i], half + 0.005f, bloomWide, half + 0.05f, 0.12f + 0.6f * level + 0.55f * wave);
                    _light.Drive(_glow[i], cap, capRadius, capRadius, 0.18f + 0.55f * level + 0.8f * wave);

                    // The floor and the face of the terrace under each bar carry its range's level and hits.
                    float here = 0.5f * mean + 0.5f * level;
                    _light.Drive(_tread[i], 0f, 1f, 1f, treadBase + 0.34f * here + 0.35f * wave);
                    _light.Drive(_riser[i], 0f, 1f, 1f, riserBase + 0.3f * here + 0.45f * wave);
                }
            }
        }

        // The lip of each tier is a bright line that carries that range's hits and the kick as it climbs.
        void TickLips()
        {
            Color[] colors = _lips.Colors;
            for (int row = 0; row < Rows; row++)
            {
                float hit = _rowHit[row];
                for (int s = 0; s < Points; s++)
                {
                    int u = Mirror(Mathf.Min(PerRow - 1, s * PerRow / (Points - 1)));
                    float glow = 0.55f + 0.45f * _rowMean[row] + 1.1f * hit + 1.3f * _waveRow[row * Side + u] + 0.25f * _energy;
                    Scale(colors, row, s, glow);
                }
            }
        }

        void TickStage(AudioFeatures features)
        {
            float kick = _kick;
            float breathe = Mathf.Lerp(features.Bass, 0.3f + 0.2f * Mathf.Sin(_time * 1.7f), _idle);
            for (int ring = 0; ring < 2; ring++)
            {
                float glow = 0.4f + 0.5f * breathe + (ring == 0 ? 1.6f : 1f) * kick;
                for (int s = 0; s < Points; s++) Scale(_lips.Colors, Rows + ring, s, glow);
            }

            float radius = 0.2f + 0.05f * breathe + 0.07f * kick + 0.02f * _energy;
            _light.Drive(_hubFloor, 0f, radius, 1f, 0.3f + 0.35f * breathe + 0.7f * kick);
            float core = 0.13f + 0.04f * breathe + 0.1f * kick;
            _light.Drive(_hubGlow, 0f, core, core, 0.32f + 0.35f * breathe + 0.8f * kick);
            // A kick lifts a short column of light off the stage.
            float height = 0.1f + 0.45f * kick;
            _light.Drive(_hubBeam, 0.5f * height, 0.03f + 0.05f * kick, 0.5f * height + 0.04f, 0.75f * kick);
        }

        // Highs fling sparks up off the peak markers of the two upper tiers.
        void Throw()
        {
            _sparkRound++;
            for (int n = 0; n < 8; n++)
            {
                int s = _nextSpark;
                _nextSpark = (_nextSpark + 1) % Sparks;
                _sparkBase[s] = _capNow[_sparkBar[s]] + 0.04f;
                _sparkRise[s] = Mathf.Min(0.22f + 0.28f * BarsKit.Hash(n + 31, _sparkRound), Mathf.Max(0.1f, SparkCeiling - _sparkBase[s]));
                _sparkLife[s] = SparkLife;
            }
        }

        void TickSparks(float dt)
        {
            for (int s = 0; s < Sparks; s++)
            {
                if (_sparkLife[s] <= 0f)
                {
                    if (_sparkShown[s])
                    {
                        _light.Hide(_spark[s]);
                        _sparkShown[s] = false;
                    }

                    continue;
                }

                _sparkLife[s] -= dt;
                float life = Mathf.Clamp01(_sparkLife[s] / SparkLife);
                float age = 1f - life;
                float size = 0.08f + 0.06f * life;   // the quad is large and mostly clear: the core is a fifth of it
                // Rises fast and slows, and goes out smoothly rather than vanishing.
                float rise = 1f - (1f - age) * (1f - age);
                _light.Drive(_spark[s], _sparkBase[s] + _sparkRise[s] * rise, size, size, life * (0.5f + 1.9f * life));
                _sparkShown[s] = true;
            }
        }

        float WaveAt(int row, int u)
        {
            float sum = 0f;
            for (int w = 0; w < Waves; w++)
            {
                float strength = _waves.Strength(w);
                if (strength <= 0f) continue;
                // Out from the middle of the first tier, then up to the next, and the next.
                float t = _waves.Age(w) - (row * 0.085f + u / (float)Side * 0.13f);
                if (t < 0f) continue;
                sum += strength * Mathf.Clamp01(t / 0.025f) * Mathf.Exp(-t / 0.12f);
            }

            return Mathf.Min(1.2f, sum);
        }

        void Scale(Color[] colors, int arc, int s, float k)
        {
            int v = (arc * Points + s) * 2;
            Color c = _arcBase[v];
            c.r *= k;
            c.g *= k;
            c.b *= k;
            colors[v] = c;
            colors[v + 1] = c;
        }

        void Paint(Palette palette)
        {
            _painted = palette;
            for (int row = 0; row < Rows; row++)
            {
                _rowColor[row] = BarsKit.Lit(palette, row / (Rows - 1f), 0.85f);
                _capColor[row] = BarsKit.Pale(_rowColor[row], 0.35f);
                Color tint = CreatureDraw.ToVertex(_rowColor[row]);
                Color pale = CreatureDraw.ToVertex(_capColor[row]);
                for (int k = 0; k < PerRow; k++)
                {
                    int i = row * PerRow + k;
                    _solid.Paint(_bar[i], _rowColor[row]);
                    _solid.Paint(_cap[i], _capColor[row]);
                    _light.Paint(_bloom[i], tint);
                    _light.Paint(_glow[i], pale);
                    _light.Paint(_tread[i], tint);
                    _light.Paint(_riser[i], tint);
                }
            }

            _solid.UploadColors();

            for (int s = 0; s < Sparks; s++) _light.Paint(_spark[s], CreatureDraw.ToVertex(BarsKit.Pale(_rowColor[_sparkBar[s] / PerRow], 0.62f)));
            _light.Paint(_hubFloor, CreatureDraw.ToVertex(BarsKit.Pale(_rowColor[0], 0.2f)));
            _light.Paint(_hubGlow, CreatureDraw.ToVertex(BarsKit.Pale(_rowColor[0], 0.55f)));
            _light.Paint(_hubBeam, CreatureDraw.ToVertex(_capColor[0]));
            _light.UploadColors();

            for (int arc = 0; arc < Arcs; arc++)
            {
                bool tier = arc < Rows;
                float radius = tier ? LipRadius(arc) : arc == Rows ? 0.15f : 0.25f;
                float y = tier ? RowY(arc) - 0.006f : FirstY - 0.006f;
                float span = tier ? HalfSpan : HalfSpan * 1.15f;
                for (int s = 0; s < Points; s++)
                {
                    Vector3 p = OnArc(radius, -span + s / (float)(Points - 1) * span * 2f, y);
                    _path[s * 3] = p.x;
                    _path[s * 3 + 1] = p.y;
                    _path[s * 3 + 2] = p.z;
                }

                Color c = tier ? _rowColor[arc] : _rowColor[0];
                float width = tier ? 0.018f : 0.012f;
                _lips.WriteGradient(arc, _path, 0, c, c, width, width);
            }

            System.Array.Copy(_lips.Colors, _arcBase, _arcBase.Length);
        }

        protected override void OnTeardown()
        {
            _solid?.Release();
            _light?.Release();
            if (_lips != null) CreatureDraw.DestroyOwned(_lips.Mesh);
            CreatureDraw.DestroyOwned(_solidMaterial);
            CreatureDraw.DestroyOwned(_lightMaterial);
            CreatureDraw.DestroyOwned(_lineMaterial);
            _solid = null;
            _light = null;
            _lips = null;
            _solidMaterial = null;
            _lightMaterial = null;
            _lineMaterial = null;
            _stage = null;
            _painted = null;
        }

        static float Shape(float level, float bend) => Mathf.Pow(Mathf.Clamp01(level), bend);

        /// <summary>
        /// How loud bar <paramref name="k"/> of a tier has been lately, blended with its neighbours' (weights 1 2 3 2 1),
        /// so a single quiet band between louder ones is not lifted on its own into a lone spike.
        /// </summary>
        static float Around(float[] run, int first, int k)
        {
            int last = PerRow - 1;
            float sum = run[first + Mathf.Max(k - 2, 0)] + 2f * run[first + Mathf.Max(k - 1, 0)] + 3f * run[first + k]
                + 2f * run[first + Mathf.Min(k + 1, last)] + run[first + Mathf.Min(k + 2, last)];
            return sum / 9f;
        }

        /// <summary>
        /// How far toward dark a point on a tier's floor is: 0 along the middle, 1 at the very ends. Squared in the shader,
        /// so the glow comes up smoothly over the last few bars.
        /// </summary>
        static float EndFade(int point)
        {
            float t = Mathf.Clamp01(Mathf.Min(point, PerRow - point) / EndSegments);
            return (1f - t) * (1f - t);
        }

        /// <summary>0 in the middle of a tier, counting out toward its ends.</summary>
        static int Mirror(int k) => k < Side ? Side - 1 - k : k - Side;

        static float RowY(int row) => FirstY + row * StepY;

        static float Angle(int k) => -HalfSpan + (k + 0.5f) * (HalfSpan * 2f / PerRow);

        static float LipRadius(int row) => Radius[row] - 0.045f;

        /// <summary>A point on a tier: angle 0 is straight ahead (far side), plus or minus 90 degrees the ends.</summary>
        static Vector3 OnArc(float radius, float angle, float y) => new Vector3(Mathf.Sin(angle) * radius, y, CentreZ + Mathf.Cos(angle) * radius);
    }
}
