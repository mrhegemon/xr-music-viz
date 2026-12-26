using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Scrolling spectrum history shared by the ridge-based visuals (Pulsar Ridge, Mobius Ridge,
    /// Vinyl Grooves, Spectral Totem, Wave Ducks). Resamples the 48 log bands along a bass-weighted
    /// curve with smooth attack/decay and time-driven row cuts so motion is independent of frame rate.
    /// </summary>
    sealed class RidgeHistory
    {
        readonly int _rows;
        readonly int _cols;
        readonly float _edgeTaper;
        readonly float _axisCurve;
        readonly float[] _smoothed;
        readonly float[] _spread;
        readonly float[] _history;
        readonly float[] _taper;
        readonly float[] _axis;
        int _head;
        float _accum;
        float _idle;
        float _clock;

        public RidgeHistory(int rows, int cols, float edgeTaper = 0.14f, float axisCurve = 0.84f)
        {
            _rows = rows;
            _cols = cols;
            _edgeTaper = edgeTaper;
            _axisCurve = axisCurve;
            _smoothed = new float[cols];
            _spread = new float[cols];
            _history = new float[rows * cols];
            _taper = new float[cols];
            _axis = new float[cols];

            for (int c = 0; c < cols; c++)
            {
                float u = c / (float)(cols - 1);
                _axis[c] = Mathf.Pow(u, 1f / Mathf.Max(0.25f, _axisCurve));
                float fromEdge = Mathf.Min(u, 1f - u);
                if (_edgeTaper <= 0f || fromEdge >= _edgeTaper)
                {
                    _taper[c] = 1f;
                }
                else
                {
                    float t = fromEdge / _edgeTaper;
                    _taper[c] = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t);
                }
            }
        }

        public int Rows => _rows;
        public int Cols => _cols;
        public float Phase { get; private set; }
        public float Clock => _clock;

        public void Step(AudioFeatures features, float dt, float baseRowSeconds = 0.075f)
        {
            float stepDt = Mathf.Clamp(dt, 0f, 0.1f);
            _clock += stepDt;
            _idle = BarsKit.Idle(_idle, features.Silent, stepDt);

            float[] bands = features.Bands;
            bool hasBands = bands != null && bands.Length > 0;
            for (int c = 0; c < _cols; c++)
            {
                float raw = hasBands ? BarsKit.At(bands, _axis[c]) : 0f;
                float shaped = Mathf.Pow(Mathf.Clamp01(raw), 1.15f);
                if (_idle > 0.001f)
                {
                    float u = c / (float)(_cols - 1);
                    float wave = 0.22f + 0.18f * Mathf.Sin(u * 14f - _clock * 2.1f)
                                       + 0.12f * Mathf.Cos(u * 23f + _clock * 1.4f);
                    shaped = Mathf.Lerp(shaped, Mathf.Max(0f, wave), _idle * 0.85f);
                }

                _spread[c] = shaped * _taper[c];
            }

            // Widen peaks lightly so narrow notes read as sculptural crests instead of needles.
            for (int c = 0; c < _cols; c++)
            {
                float l = _spread[Mathf.Max(c - 1, 0)];
                float m = _spread[c];
                float r = _spread[Mathf.Min(c + 1, _cols - 1)];
                float target = Mathf.Max(m, Mathf.Max(l, r) * 0.72f) * 0.65f + (0.25f * l + 0.5f * m + 0.25f * r) * 0.35f;
                _smoothed[c] = WaveNeonTint.Follow(_smoothed[c], target, stepDt, 0.035f, 0.19f);
            }

            float period = Mathf.Max(0.025f, baseRowSeconds * Mathf.Lerp(1.15f, 0.75f, features.Energy));
            _accum += stepDt;
            int guard = 0;
            while (_accum >= period && guard++ < 4)
            {
                _accum -= period;
                int rowOffset = _head * _cols;
                for (int c = 0; c < _cols; c++) _history[rowOffset + c] = _smoothed[c];
                _head = (_head + 1) % _rows;
            }

            Phase = Mathf.Clamp01(_accum / period);
        }

        /// <summary>Height at column <paramref name="col"/>, <paramref name="age"/> rows back (0 = live front).</summary>
        public float Sample(int age, int col)
        {
            if (age <= 0) return _smoothed[col];
            int idx = (_head - age + _rows * 4) % _rows;
            return _history[idx * _cols + col];
        }

        /// <summary>Smoothly interpolated height for continuous scrolling between rows.</summary>
        public float SampleSmooth(int rowIndex, int col)
        {
            float newer = Sample(rowIndex, col);
            float older = Sample(Mathf.Min(rowIndex + 1, _rows - 1), col);
            return Mathf.Lerp(newer, older, Phase);
        }
    }

    /// <summary>
    /// Stacked 3D pulsar ridgeline inspired by CP 1919 plots and Pulsr's scrolling ridge engine.
    /// Each past spectrum slice glides back with an opaque midnight skirt that masks the ridges
    /// behind it, topped by a luminous camera-facing neon line and beat sparks on the peaks.
    /// </summary>
    public sealed class PulsarRidgeVisual : VisualBase
    {
        const int Rows = 24;
        const int Cols = 52;
        const int Sparks = 18;
        const float Width = 2.1f;
        const float Depth = 1.65f;
        const float PeakHeight = 0.56f;

        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];
        RidgeHistory _ridge;
        WaveNeonMesh _neon;
        Material _neonMat;
        Material _skirtMat;
        Mesh _skirtMesh;
        Vector3[] _skirtVerts;
        Vector3[] _skirtNormals;
        Renderer _skirtRenderer;
        MaterialPropertyBlock _skirtBlock;
        float _pulse;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.PulsarRidge);
        public override VisualFraming Framing => new VisualFraming(1.42f, 0.06f, -14f, StagePlacement.Floating, 1.25f, 0.78f, 0.85f);

        protected override void OnBuild()
        {
            _ridge = new RidgeHistory(Rows, Cols, edgeTaper: 0.16f, axisCurve: 0.82f);
            _neonMat = WaveNeonMesh.CreateMaterial(1.15f, 0.65f, 0.34f);

            var strandCounts = new int[Rows];
            for (int r = 0; r < Rows; r++) strandCounts[r] = Cols;
            _neon = new WaveNeonMesh("PulsarRidges", Root, _neonMat,
                new Bounds(Vector3.zero, new Vector3(Width + 0.4f, 1.6f, Depth + 0.6f)),
                strandCounts, System.Array.Empty<int>(), Sparks);

            // Opaque occlusion skirts behind every ridge row so closer peaks cleanly hide farther lines.
            int vertsPerRow = Cols * 2;
            int totalVerts = Rows * vertsPerRow;
            _skirtVerts = new Vector3[totalVerts];
            _skirtNormals = new Vector3[totalVerts];
            var tris = new int[Rows * (Cols - 1) * 12];
            int t = 0;
            for (int r = 0; r < Rows; r++)
            {
                int rowBase = r * vertsPerRow;
                for (int c = 0; c < Cols - 1; c++)
                {
                    int a = rowBase + c * 2;
                    int b = a + 1;
                    int d = a + 2;
                    int e = a + 3;
                    // Front-facing and back-facing so occlusion works from every XR viewing angle.
                    tris[t++] = a; tris[t++] = d; tris[t++] = b;
                    tris[t++] = b; tris[t++] = d; tris[t++] = e;
                    tris[t++] = a; tris[t++] = b; tris[t++] = d;
                    tris[t++] = b; tris[t++] = e; tris[t++] = d;
                }
            }

            _skirtMesh = new Mesh { name = "PulsarSkirts" };
            _skirtMesh.MarkDynamic();
            _skirtMesh.vertices = _skirtVerts;
            _skirtMesh.normals = _skirtNormals;
            _skirtMesh.triangles = tris;
            _skirtMesh.bounds = new Bounds(Vector3.zero, new Vector3(Width + 0.4f, 1.6f, Depth + 0.6f));

            _skirtMat = new Material(Context.BarMaterial) { name = "PulsarSkirtMat" };
            _skirtBlock = new MaterialPropertyBlock();

            var skirtGo = new GameObject("PulsarSkirts");
            skirtGo.transform.SetParent(Root, false);
            skirtGo.AddComponent<MeshFilter>().sharedMesh = _skirtMesh;
            skirtGo.AddComponent<MeshRenderer>();
            _skirtRenderer = VisualUtil.PrepRenderer(skirtGo, _skirtMat);
        }

        protected override void OnTeardown()
        {
            _neon?.Release();
            _neon = null;
            if (_skirtMesh != null) CreatureDraw.DestroyOwned(_skirtMesh);
            _skirtMesh = null;
            if (_neonMat != null) CreatureDraw.DestroyOwned(_neonMat);
            _neonMat = null;
            if (_skirtMat != null) CreatureDraw.DestroyOwned(_skirtMat);
            _skirtMat = null;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _ridge.Step(features, dt, 0.072f);
            _pulse = Mathf.Max(features.Pulse, _pulse * Mathf.Exp(-dt * 5f));
            WaveNeonTint.Fill(palette, _ramp);

            // Midnight ink tinted softly toward the palette's shadow stop.
            Color dark = palette.Sample(0.08f) * 0.11f;
            dark.a = 1f;
            VisualUtil.SetColor(_skirtRenderer, _skirtBlock, dark);

            int sparkIdx = 0;
            float beatLift = 1f + _pulse * 0.28f;
            int vertsPerRow = Cols * 2;

            for (int r = 0; r < Rows; r++)
            {
                float rowT = (r + _ridge.Phase) / Rows;
                float z = Mathf.Lerp(-Depth * 0.5f, Depth * 0.5f, rowT);
                float baseY = -0.34f + rowT * 0.44f;
                float fade = Mathf.Lerp(1.25f, 0.28f, rowT * rowT);
                float lineHalf = Mathf.Lerp(0.0115f, 0.0055f, rowT) * (1f + _pulse * 0.22f);
                int rowBase = r * vertsPerRow;

                for (int c = 0; c < Cols; c++)
                {
                    float u = c / (float)(Cols - 1);
                    float x = (u - 0.5f) * Width;
                    float amp = _ridge.SampleSmooth(r, c);
                    float y = baseY + amp * PeakHeight * beatLift;

                    Color lineColor = WaveNeonTint.Light(_ramp,
                        Mathf.Clamp01(u * 0.65f + amp * 0.55f - rowT * 0.18f),
                        fade * (0.72f + amp * 1.15f),
                        Mathf.Lerp(0.95f, 0.45f, rowT));

                    _neon.Point(r, c, new Vector3(x, y, z), lineColor, lineHalf);

                    int vTop = rowBase + c * 2;
                    int vBot = vTop + 1;
                    _skirtVerts[vTop] = new Vector3(x, y - 0.006f, z + 0.006f);
                    _skirtVerts[vBot] = new Vector3(x, baseY - 0.18f, z + 0.006f);
                    _skirtNormals[vTop] = Vector3.zero;
                    _skirtNormals[vBot] = Vector3.zero;

                    if (sparkIdx < Sparks && r < 4 && c > 6 && c < Cols - 6 && c % 4 == 0 && amp > 0.48f)
                    {
                        Color sp = WaveNeonTint.Light(_ramp, u, 1.5f + _pulse * 0.8f, 0.85f);
                        _neon.Sprite(sparkIdx++, new Vector3(x, y + 0.03f, z), 0.035f + amp * 0.035f, sp);
                    }
                }
            }

            while (sparkIdx < Sparks) _neon.HideSprite(sparkIdx++);

            _skirtMesh.vertices = _skirtVerts;
            _skirtMesh.normals = _skirtNormals;
            _neon.Upload();
        }
    }

    /// <summary>
    /// Single-sided 3D Möbius spectrum ribbon inspired by Pulsr's mobius ridge shape.
    /// Twelve scrolling spectrum history strands trace a continuous half-twisted loop in space,
    /// displacing along the surface normal while orbiting highlight beads trace the single edge.
    /// </summary>
    public sealed class MobiusRidgeVisual : VisualBase
    {
        const int Strands = 12;
        const int Steps = 72;
        const int Beads = 16;

        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];
        RidgeHistory _ridge;
        WaveNeonMesh _neon;
        Material _neonMat;
        float _spin;
        float _pulse;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.MobiusRidge);
        public override VisualFraming Framing => new VisualFraming(1.38f, 0f, 16f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _ridge = new RidgeHistory(Strands, Steps, edgeTaper: 0.08f, axisCurve: 0.85f);
            _neonMat = WaveNeonMesh.CreateMaterial(1.1f, 0.7f, 0.34f);

            var strandCounts = new int[Strands];
            for (int s = 0; s < Strands; s++) strandCounts[s] = Steps + 1;
            // Two translucent edge bands give the twisted topology unmistakable volume.
            var bandCounts = new[] { Steps + 1, Steps + 1 };
            _neon = new WaveNeonMesh("MobiusRidge", Root, _neonMat,
                new Bounds(Vector3.zero, Vector3.one * 3.2f),
                strandCounts, bandCounts, Beads);
        }

        protected override void OnTeardown()
        {
            _neon?.Release();
            _neon = null;
            if (_neonMat != null) CreatureDraw.DestroyOwned(_neonMat);
            _neonMat = null;
        }

        static void MobiusPoint(float theta, float v, float majorR, out Vector3 pos, out Vector3 normal)
        {
            float half = theta * 0.5f;
            float ch = Mathf.Cos(half);
            float sh = Mathf.Sin(half);
            float ct = Mathf.Cos(theta);
            float st = Mathf.Sin(theta);
            float r = majorR + v * ch;
            pos = new Vector3(r * ct, v * sh, r * st);

            // Tangent along theta and across v give a smooth outward surface normal for ridge lift.
            Vector3 dTheta = new Vector3(
                -0.5f * v * sh * ct - r * st,
                0.5f * v * ch,
                -0.5f * v * sh * st + r * ct);
            Vector3 dV = new Vector3(ch * ct, sh, ch * st);
            normal = Vector3.Cross(dTheta, dV).normalized;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _ridge.Step(features, dt, 0.068f);
            _pulse = Mathf.Max(features.Pulse, _pulse * Mathf.Exp(-dt * 4.5f));
            _spin += dt * (0.28f + features.Mid * 0.45f + features.Centroid * 0.15f);
            WaveNeonTint.Fill(palette, _ramp);

            float majorR = 0.72f + features.Bass * 0.14f + _pulse * 0.06f;
            float halfWidth = 0.36f + features.Energy * 0.08f;
            Quaternion rot = Quaternion.Euler(22f + Mathf.Sin(_spin * 0.6f) * 14f, _spin * 36f, Mathf.Cos(_spin * 0.45f) * 10f);

            for (int s = 0; s < Strands; s++)
            {
                float frac = s / (float)(Strands - 1);
                float v = (frac - 0.5f) * 2f * halfWidth;
                float edgeBoost = 1f + 0.55f * Mathf.Abs(frac * 2f - 1f);
                float lineW = Mathf.Lerp(0.0065f, 0.011f, Mathf.Abs(frac * 2f - 1f)) * (1f + _pulse * 0.25f);

                for (int i = 0; i <= Steps; i++)
                {
                    int col = i % Steps;
                    float u = i / (float)Steps;
                    // Span 0..2pi; a mirrored spectrum wraps seamlessly where the half-twist meets itself.
                    float theta = u * Mathf.PI * 2f;
                    int mirrorCol = col < Steps / 2 ? col * 2 : (Steps - 1 - col) * 2;
                    mirrorCol = Mathf.Clamp(mirrorCol, 0, Steps - 1);
                    float amp = _ridge.SampleSmooth(s, mirrorCol);

                    MobiusPoint(theta, v, majorR, out Vector3 p, out Vector3 n);
                    float lift = amp * (0.24f + _pulse * 0.08f);
                    Vector3 world = rot * (p + n * lift);

                    Color colr = WaveNeonTint.Light(_ramp,
                        Mathf.Repeat(frac * 0.55f + u * 0.45f + amp * 0.3f, 1f),
                        (0.65f + amp * 1.15f) * edgeBoost,
                        0.88f);
                    _neon.Point(s, i, world, colr, lineW);
                }
            }

            // Two translucent ribbons along the outer edges of the Möbius strip.
            for (int b = 0; b < 2; b++)
            {
                float sign = b == 0 ? -1f : 1f;
                for (int i = 0; i <= Steps; i++)
                {
                    float u = i / (float)Steps;
                    float theta = u * Mathf.PI * 2f;
                    MobiusPoint(theta, sign * halfWidth * 0.62f, majorR, out Vector3 pIn, out _);
                    MobiusPoint(theta, sign * halfWidth * 1.02f, majorR, out Vector3 pOut, out _);
                    Color cIn = WaveNeonTint.Light(_ramp, b == 0 ? 0.15f : 0.85f, 0.35f, 0.12f);
                    Color cOut = WaveNeonTint.Light(_ramp, Mathf.Repeat(u + b * 0.5f, 1f), 0.9f + _pulse * 0.4f, 0.32f);
                    _neon.Rung(b, i, rot * pIn, rot * pOut, cIn, cOut);
                }
            }

            // Orbiting beads riding the continuous 720-degree Möbius boundary.
            for (int k = 0; k < Beads; k++)
            {
                float t = Mathf.Repeat(_spin * 0.35f + k / (float)Beads, 1f);
                float theta = t * Mathf.PI * 4f; // 4pi traverses the entire single edge!
                MobiusPoint(theta, halfWidth * 1.03f, majorR, out Vector3 p, out Vector3 n);
                float bAmp = features.Bands != null && features.Bands.Length > 0
                    ? features.Bands[(k * features.Bands.Length) / Beads]
                    : 0.4f;
                Vector3 wp = rot * (p + n * (0.04f + bAmp * 0.12f));
                Color c = WaveNeonTint.Light(_ramp, k / (float)Beads, 1.35f + _pulse * 0.7f, 0.9f);
                _neon.Sprite(k, wp, 0.028f + bAmp * 0.032f + _pulse * 0.014f, c);
            }

            _neon.Upload();
        }
    }

    /// <summary>
    /// Spinning 3D audiophile vinyl platter inspired by Pulsr's vinyl shape.
    /// Twenty concentric glowing grooves scroll radial spectrum history across the record while
    /// a reactive tonearm tracks the centroid and rim strobe dots pulse on beats.
    /// </summary>
    public sealed class VinylGroovesVisual : VisualBase
    {
        const int Rings = 20;
        const int Segments = 64;
        const int StrobeDots = 24;
        const float InnerRadius = 0.28f;
        const float OuterRadius = 1.02f;

        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];
        RidgeHistory _ridge;
        WaveNeonMesh _neon;
        Material _neonMat;
        Material _discMat;
        Renderer _platterRenderer;
        Renderer _labelRenderer;
        Renderer _spindleRenderer;
        Renderer _armRenderer;
        Transform _armPivot;
        MaterialPropertyBlock _platterBlock;
        MaterialPropertyBlock _labelBlock;
        MaterialPropertyBlock _armBlock;
        float _spin;
        float _pulse;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.VinylGrooves);
        public override VisualFraming Framing => new VisualFraming(1.38f, 0f, -24f, StagePlacement.Ground);

        protected override void OnBuild()
        {
            _ridge = new RidgeHistory(Rings, Segments, edgeTaper: 0f, axisCurve: 0.88f);
            _neonMat = WaveNeonMesh.CreateMaterial(1.1f, 0.65f, 0.34f);

            var strandCounts = new int[Rings];
            for (int r = 0; r < Rings; r++) strandCounts[r] = Segments + 1;
            _neon = new WaveNeonMesh("VinylGrooves", Root, _neonMat,
                new Bounds(Vector3.zero, new Vector3(2.8f, 1.2f, 2.8f)),
                strandCounts, System.Array.Empty<int>(), StrobeDots + 1);

            _discMat = new Material(Context.BarMaterial) { name = "VinylDiscMat" };
            _platterBlock = new MaterialPropertyBlock();
            _labelBlock = new MaterialPropertyBlock();
            _armBlock = new MaterialPropertyBlock();

            var platter = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            platter.name = "VinylPlatter";
            VisualUtil.StripCollider(platter);
            platter.transform.SetParent(Root, false);
            platter.transform.localPosition = new Vector3(0f, -0.025f, 0f);
            platter.transform.localScale = new Vector3(OuterRadius * 2.08f, 0.018f, OuterRadius * 2.08f);
            _platterRenderer = VisualUtil.PrepRenderer(platter, _discMat);

            var label = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            label.name = "VinylLabel";
            VisualUtil.StripCollider(label);
            label.transform.SetParent(Root, false);
            label.transform.localPosition = new Vector3(0f, -0.004f, 0f);
            label.transform.localScale = new Vector3(InnerRadius * 1.88f, 0.02f, InnerRadius * 1.88f);
            _labelRenderer = VisualUtil.PrepRenderer(label, _discMat);

            var spindle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spindle.name = "VinylSpindle";
            VisualUtil.StripCollider(spindle);
            spindle.transform.SetParent(Root, false);
            spindle.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            spindle.transform.localScale = new Vector3(0.035f, 0.045f, 0.035f);
            _spindleRenderer = VisualUtil.PrepRenderer(spindle, _discMat);

            var pivotGo = new GameObject("TonearmPivot");
            pivotGo.transform.SetParent(Root, false);
            pivotGo.transform.localPosition = new Vector3(OuterRadius * 0.96f, 0.08f, -OuterRadius * 0.56f);
            _armPivot = pivotGo.transform;

            var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = "Tonearm";
            VisualUtil.StripCollider(arm);
            arm.transform.SetParent(_armPivot, false);
            arm.transform.localPosition = new Vector3(-0.34f, 0f, 0.44f);
            arm.transform.localRotation = Quaternion.Euler(0f, 38f, 0f);
            arm.transform.localScale = new Vector3(0.028f, 0.022f, 1.08f);
            _armRenderer = VisualUtil.PrepRenderer(arm, _discMat);
        }

        protected override void OnTeardown()
        {
            _neon?.Release();
            _neon = null;
            if (_neonMat != null) CreatureDraw.DestroyOwned(_neonMat);
            _neonMat = null;
            if (_discMat != null) CreatureDraw.DestroyOwned(_discMat);
            _discMat = null;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _ridge.Step(features, dt, 0.075f);
            _pulse = Mathf.Max(features.Pulse, _pulse * Mathf.Exp(-dt * 5.5f));
            // 33.3 RPM ~ 3.49 rad/s; keep visually hypnotic and smooth.
            _spin += dt * (1.15f + features.Mid * 0.45f);
            WaveNeonTint.Fill(palette, _ramp);

            Color discInk = palette.Sample(0.05f) * 0.14f;
            discInk.a = 1f;
            VisualUtil.SetColor(_platterRenderer, _platterBlock, discInk);
            VisualUtil.SetColor(_labelRenderer, _labelBlock, BarsKit.Lit(palette, 0.65f, 0.72f) * (0.85f + _pulse * 0.45f));
            VisualUtil.SetColor(_spindleRenderer, _armBlock, Color.white * 0.9f);
            VisualUtil.SetColor(_armRenderer, _armBlock, BarsKit.Lit(palette, 0.25f, 0.78f));

            // Tonearm sweeps gently between outer and inner grooves with spectral centroid.
            float armYaw = Mathf.Lerp(-8f, 24f, features.Centroid) + Mathf.Sin(_ridge.Clock * 0.7f) * 2.5f;
            _armPivot.localRotation = Quaternion.Euler(0f, armYaw, 0f);

            for (int r = 0; r < Rings; r++)
            {
                float ringT = (r + _ridge.Phase) / Rings;
                float radius = Mathf.Lerp(OuterRadius, InnerRadius, ringT);
                float lineW = Mathf.Lerp(0.0085f, 0.0055f, ringT) * (1f + _pulse * 0.2f);
                float fade = Mathf.Lerp(1.2f, 0.45f, ringT * ringT);

                for (int s = 0; s <= Segments; s++)
                {
                    int col = s % Segments;
                    float u = s / (float)Segments;
                    float ang = u * Mathf.PI * 2f + _spin;
                    int mirror = col < Segments / 2 ? col * 2 : (Segments - 1 - col) * 2;
                    mirror = Mathf.Clamp(mirror, 0, Segments - 1);
                    float amp = _ridge.SampleSmooth(r, mirror);

                    float radialBump = radius + (amp - 0.15f) * 0.03f;
                    float y = 0.015f + amp * (0.22f + _pulse * 0.06f) * Mathf.Lerp(1.1f, 0.65f, ringT);
                    Vector3 pos = new Vector3(Mathf.Cos(ang) * radialBump, y, Mathf.Sin(ang) * radialBump);

                    Color c = WaveNeonTint.Light(_ramp,
                        Mathf.Clamp01(ringT * 0.55f + amp * 0.55f),
                        fade * (0.6f + amp * 1.25f),
                        0.9f);
                    _neon.Point(r, s, pos, c, lineW);
                }
            }

            // Platter rim strobe dots pulsing on kicks.
            for (int d = 0; d < StrobeDots; d++)
            {
                float ang = (d / (float)StrobeDots) * Mathf.PI * 2f + _spin * 0.5f;
                float strobeR = OuterRadius * 1.03f;
                bool accent = (d & 1) == 0;
                float glow = (accent ? 0.7f : 0.35f) + _pulse * 1.2f;
                Color sc = WaveNeonTint.Light(_ramp, accent ? 0.9f : 0.2f, glow, 0.9f);
                _neon.Sprite(d, new Vector3(Mathf.Cos(ang) * strobeR, 0.012f, Mathf.Sin(ang) * strobeR),
                    0.016f + _pulse * 0.014f, sc);
            }

            // Glowing stylus contact point where the needle reads the groove.
            Vector3 stylusPos = _armPivot.TransformPoint(new Vector3(-0.68f, -0.04f, 0.88f));
            stylusPos = Root.InverseTransformPoint(stylusPos);
            stylusPos.y = 0.04f + features.Treble * 0.08f;
            _neon.Sprite(StrobeDots, stylusPos, 0.045f + _pulse * 0.03f,
                WaveNeonTint.Light(_ramp, 0.95f, 1.8f + _pulse, 0.95f));

            _neon.Upload();
        }
    }

    /// <summary>
    /// 3D P7-phosphor polar sonar / radar spectrum dish inspired by Pulsr's radar shape and sonar tint.
    /// A sweeping beam stamps the live 48-band spectrum across 36 angular wedges that glow hot on contact
    /// and decay into long-persistence phosphor trails, punctuated by beat-triggered target blips.
    /// </summary>
    public sealed class RadarSweepVisual : VisualBase
    {
        const int Spokes = 36;
        const int RadialSamples = 24;
        const int RangeRings = 4;
        const int RingSteps = 64;
        const int Blips = 12;
        const float MaxRadius = 1.12f;

        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];
        readonly float[] _grid = new float[Spokes * RadialSamples];
        readonly float[] _age = new float[Spokes];
        readonly Vector3[] _blipPos = new Vector3[Blips];
        readonly float[] _blipLife = new float[Blips];
        WaveNeonMesh _neon;
        Material _neonMat;
        float _sweepAngle;
        int _lastSpoke = -1;
        int _nextBlip;
        float _pulse;
        float _idle;
        float _clock;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.RadarSweep);
        public override VisualFraming Framing => new VisualFraming(1.38f, 0f, -20f, StagePlacement.Ground);

        protected override void OnBuild()
        {
            _neonMat = WaveNeonMesh.CreateMaterial(1.15f, 0.72f, 0.34f);

            // Strands: Spokes radial traces + RangeRings concentric graticule rings + 1 sweep needle.
            var strandCounts = new int[Spokes + RangeRings + 1];
            for (int i = 0; i < Spokes; i++) strandCounts[i] = RadialSamples;
            for (int r = 0; r < RangeRings; r++) strandCounts[Spokes + r] = RingSteps + 1;
            strandCounts[Spokes + RangeRings] = 2;

            // One luminous fan band trailing behind the rotating sweep arm.
            var bandCounts = new[] { 14 };

            _neon = new WaveNeonMesh("RadarSweep", Root, _neonMat,
                new Bounds(Vector3.zero, new Vector3(2.8f, 1.4f, 2.8f)),
                strandCounts, bandCounts, Blips + 1);

            for (int i = 0; i < Spokes; i++) _age[i] = 1f;
        }

        protected override void OnTeardown()
        {
            _neon?.Release();
            _neon = null;
            if (_neonMat != null) CreatureDraw.DestroyOwned(_neonMat);
            _neonMat = null;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            float stepDt = Mathf.Clamp(dt, 0f, 0.1f);
            _clock += stepDt;
            _idle = BarsKit.Idle(_idle, features.Silent, stepDt);
            _pulse = Mathf.Max(features.Pulse, _pulse * Mathf.Exp(-stepDt * 5f));
            WaveNeonTint.Fill(palette, _ramp);

            float sweepSpeed = 1.45f + features.Energy * 0.85f;
            _sweepAngle = Mathf.Repeat(_sweepAngle + stepDt * sweepSpeed, Mathf.PI * 2f);
            int spokeNow = Mathf.FloorToInt((_sweepAngle / (Mathf.PI * 2f)) * Spokes) % Spokes;

            // Stamp live spectrum whenever the sweep crosses into a spoke (and keep current spoke fresh).
            float[] bands = features.Bands;
            bool hasBands = bands != null && bands.Length > 0;
            int stampCount = _lastSpoke < 0 ? 1 : ((spokeNow - _lastSpoke + Spokes) % Spokes);
            if (stampCount == 0) stampCount = 1;
            if (stampCount > 4) stampCount = 4;

            for (int step = 0; step < stampCount; step++)
            {
                int idx = (spokeNow - step + Spokes) % Spokes;
                _age[idx] = 0f;
                int row = idx * RadialSamples;
                for (int j = 0; j < RadialSamples; j++)
                {
                    float u = j / (float)(RadialSamples - 1);
                    float v = hasBands ? BarsKit.At(bands, u) : 0f;
                    if (_idle > 0.001f)
                    {
                        float idleV = 0.18f + 0.16f * Mathf.Sin(u * 10f - _clock * 2.4f + idx * 0.25f);
                        v = Mathf.Lerp(v, Mathf.Max(0f, idleV), _idle * 0.85f);
                    }

                    _grid[row + j] = Mathf.Clamp01(v);
                }
            }

            _lastSpoke = spokeNow;

            // Beat-dropped radar target blips along the current sweep vector.
            if (features.Beat || (features.TrebleBeat && features.Treble > 0.45f))
            {
                float r = Mathf.Lerp(0.24f, MaxRadius * 0.92f, Mathf.Clamp01(features.Centroid * 0.8f + 0.15f));
                _blipPos[_nextBlip] = new Vector3(Mathf.Cos(_sweepAngle) * r, 0.08f + features.Bass * 0.25f, Mathf.Sin(_sweepAngle) * r);
                _blipLife[_nextBlip] = 1f;
                _nextBlip = (_nextBlip + 1) % Blips;
            }

            // Age spokes with classic P7 two-stage phosphor decay.
            for (int s = 0; s < Spokes; s++)
            {
                _age[s] = Mathf.Min(1f, _age[s] + stepDt * 0.34f);
                float fresh = 1f - _age[s];
                float phosphor = fresh * fresh;
                float ang = (s / (float)Spokes) * Mathf.PI * 2f;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);
                int row = s * RadialSamples;
                float lineW = Mathf.Lerp(0.004f, 0.011f, phosphor);

                for (int j = 0; j < RadialSamples; j++)
                {
                    float u = j / (float)(RadialSamples - 1);
                    float rad = Mathf.Lerp(0.08f, MaxRadius, u);
                    float amp = _grid[row + j] * (0.25f + 0.75f * fresh);
                    float y = amp * (0.42f + _pulse * 0.1f) * (0.35f + 0.65f * Mathf.Sin(u * Mathf.PI));
                    // Hot pale core right behind the sweep, cooling into the palette's primary hue.
                    Color c = WaveNeonTint.Light(_ramp,
                        Mathf.Clamp01(u * 0.6f + phosphor * 0.4f),
                        (0.25f + phosphor * 1.15f) * (0.45f + amp * 1.15f),
                        Mathf.Lerp(0.18f, 0.95f, fresh));
                    if (fresh > 0.88f) c = Color.Lerp(c, Color.white * 1.4f, (fresh - 0.88f) * 6f);
                    _neon.Point(s, j, new Vector3(ca * rad, y, sa * rad), c, lineW);
                }
            }

            // Concentric range rings.
            for (int r = 0; r < RangeRings; r++)
            {
                float ringU = (r + 1f) / RangeRings;
                float rad = ringU * MaxRadius;
                float ringY = -0.01f + _pulse * 0.025f * ringU;
                Color rc = WaveNeonTint.Light(_ramp, 0.2f + ringU * 0.4f, 0.42f + _pulse * 0.35f, 0.55f);
                for (int k = 0; k <= RingSteps; k++)
                {
                    float ang = (k / (float)RingSteps) * Mathf.PI * 2f;
                    _neon.Point(Spokes + r, k, new Vector3(Mathf.Cos(ang) * rad, ringY, Mathf.Sin(ang) * rad), rc, 0.0045f);
                }
            }

            // Active sweep arm + trailing phosphor fan wedge.
            Vector3 sweepTip = new Vector3(Mathf.Cos(_sweepAngle) * MaxRadius, 0.03f, Mathf.Sin(_sweepAngle) * MaxRadius);
            Color needleColor = WaveNeonTint.Light(_ramp, 0.95f, 1.85f + _pulse * 0.6f, 0.98f);
            _neon.Point(Spokes + RangeRings, 0, new Vector3(0f, 0.02f, 0f), needleColor, 0.011f);
            _neon.Point(Spokes + RangeRings, 1, sweepTip, needleColor, 0.011f);

            const int fanSteps = 14;
            for (int f = 0; f < fanSteps; f++)
            {
                float u = f / (float)(fanSteps - 1);
                float ang = _sweepAngle - u * 0.85f;
                float alpha = (1f - u) * (1f - u) * 0.38f;
                Color innerC = WaveNeonTint.Light(_ramp, 0.75f, 0.6f, alpha * 0.45f);
                Color outerC = WaveNeonTint.Light(_ramp, 0.9f, 1.1f, alpha);
                _neon.Rung(0, f,
                    new Vector3(Mathf.Cos(ang) * 0.06f, 0.015f, Mathf.Sin(ang) * 0.06f),
                    new Vector3(Mathf.Cos(ang) * MaxRadius, 0.015f, Mathf.Sin(ang) * MaxRadius),
                    innerC, outerC);
            }

            // Center beacon + decaying target blips.
            _neon.Sprite(Blips, new Vector3(0f, 0.03f, 0f), 0.048f + _pulse * 0.025f, needleColor);
            for (int b = 0; b < Blips; b++)
            {
                _blipLife[b] = Mathf.Max(0f, _blipLife[b] - stepDt * 0.38f);
                if (_blipLife[b] <= 0.01f)
                {
                    _neon.HideSprite(b);
                }
                else
                {
                    float life = _blipLife[b];
                    Color bc = WaveNeonTint.Light(_ramp, 0.85f, 1.6f * life, life);
                    _neon.Sprite(b, _blipPos[b], 0.022f + life * 0.045f, bc);
                }
            }

            _neon.Upload();
        }
    }

    /// <summary>
    /// Rotating stacked-ring audio totem column inspired by Pulsr's totem shape.
    /// Twenty-four contour rings rise continuously up a vertical central spine, sculpting a living
    /// carved tower of bass swells and treble flutes that stands cleanly in XR space.
    /// </summary>
    public sealed class SpectralTotemVisual : VisualBase
    {
        const int Rings = 24;
        const int Sides = 48;
        const int Guides = 4;
        const int Sparks = 16;
        const float Height = 1.85f;

        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];
        RidgeHistory _ridge;
        WaveNeonMesh _neon;
        Material _neonMat;
        Material _spineMat;
        Renderer _spineRenderer;
        Renderer _capTopRenderer;
        Renderer _capBotRenderer;
        MaterialPropertyBlock _spineBlock;
        float _spin;
        float _pulse;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.SpectralTotem);
        public override VisualFraming Framing => new VisualFraming(1.38f, 0f, 8f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _ridge = new RidgeHistory(Rings, Sides, edgeTaper: 0f, axisCurve: 0.86f);
            _neonMat = WaveNeonMesh.CreateMaterial(1.1f, 0.68f, 0.35f);

            var strandCounts = new int[Rings + Guides];
            for (int r = 0; r < Rings; r++) strandCounts[r] = Sides + 1;
            for (int g = 0; g < Guides; g++) strandCounts[Rings + g] = Rings;

            _neon = new WaveNeonMesh("SpectralTotem", Root, _neonMat,
                new Bounds(Vector3.zero, new Vector3(2.2f, Height + 0.8f, 2.2f)),
                strandCounts, System.Array.Empty<int>(), Sparks);

            _spineMat = new Material(Context.BarMaterial) { name = "TotemSpineMat" };
            _spineBlock = new MaterialPropertyBlock();

            var spine = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spine.name = "TotemSpine";
            VisualUtil.StripCollider(spine);
            spine.transform.SetParent(Root, false);
            spine.transform.localScale = new Vector3(0.08f, Height * 0.5f, 0.08f);
            _spineRenderer = VisualUtil.PrepRenderer(spine, _spineMat);

            var topCap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            topCap.name = "TotemCrown";
            VisualUtil.StripCollider(topCap);
            topCap.transform.SetParent(Root, false);
            topCap.transform.localPosition = new Vector3(0f, Height * 0.52f, 0f);
            topCap.transform.localScale = Vector3.one * 0.16f;
            _capTopRenderer = VisualUtil.PrepRenderer(topCap, _spineMat);

            var botCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            botCap.name = "TotemBase";
            VisualUtil.StripCollider(botCap);
            botCap.transform.SetParent(Root, false);
            botCap.transform.localPosition = new Vector3(0f, -Height * 0.52f, 0f);
            botCap.transform.localScale = new Vector3(0.42f, 0.03f, 0.42f);
            _capBotRenderer = VisualUtil.PrepRenderer(botCap, _spineMat);
        }

        protected override void OnTeardown()
        {
            _neon?.Release();
            _neon = null;
            if (_neonMat != null) CreatureDraw.DestroyOwned(_neonMat);
            _neonMat = null;
            if (_spineMat != null) CreatureDraw.DestroyOwned(_spineMat);
            _spineMat = null;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _ridge.Step(features, dt, 0.072f);
            _pulse = Mathf.Max(features.Pulse, _pulse * Mathf.Exp(-dt * 4.8f));
            _spin += dt * (0.36f + features.Mid * 0.5f);
            WaveNeonTint.Fill(palette, _ramp);

            Color spineColor = BarsKit.Lit(palette, 0.18f, 0.52f) * (0.75f + _pulse * 0.5f);
            VisualUtil.SetColor(_spineRenderer, _spineBlock, spineColor);
            VisualUtil.SetColor(_capTopRenderer, _spineBlock, BarsKit.Lit(palette, 0.9f, 0.85f) * (0.9f + _pulse * 0.6f));
            VisualUtil.SetColor(_capBotRenderer, _spineBlock, spineColor * 0.85f);

            int sparkIdx = 0;

            for (int r = 0; r < Rings; r++)
            {
                float hFrac = (r + _ridge.Phase) / Rings;
                float y = Mathf.Lerp(-Height * 0.48f, Height * 0.48f, hFrac);
                // Graceful amphora silhouette that swells at mid-height and tapers at the crown.
                float silhouette = 0.24f + 0.18f * Mathf.Sin(hFrac * Mathf.PI);
                float twist = _spin + hFrac * 1.15f;
                float lineW = Mathf.Lerp(0.0115f, 0.006f, hFrac) * (1f + _pulse * 0.22f);
                float fade = Mathf.Lerp(1.25f, 0.42f, hFrac * hFrac);

                for (int s = 0; s <= Sides; s++)
                {
                    int col = s % Sides;
                    float u = s / (float)Sides;
                    float ang = u * Mathf.PI * 2f + twist;
                    // Four-fold symmetry around the column carves crisp totem flutes.
                    int sym = (col * 4) % Sides;
                    int mirror = sym < Sides / 2 ? sym * 2 : (Sides - 1 - sym) * 2;
                    mirror = Mathf.Clamp(mirror, 0, Sides - 1);
                    float amp = _ridge.SampleSmooth(r, mirror);

                    float rad = silhouette + amp * (0.44f + _pulse * 0.12f);
                    Vector3 p = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                    Color c = WaveNeonTint.Light(_ramp,
                        Mathf.Clamp01(hFrac * 0.65f + amp * 0.45f),
                        fade * (0.65f + amp * 1.25f),
                        Mathf.Lerp(0.95f, 0.55f, hFrac));
                    _neon.Point(r, s, p, c, lineW);
                }

                // Four vertical guide filaments track the cardinal lobes up the tower.
                for (int g = 0; g < Guides; g++)
                {
                    float gAng = (g / (float)Guides) * Mathf.PI * 2f + twist;
                    float gAmp = _ridge.SampleSmooth(r, (g * Sides / Guides) % Sides);
                    float gRad = silhouette + gAmp * (0.46f + _pulse * 0.12f) + 0.02f;
                    Vector3 gp = new Vector3(Mathf.Cos(gAng) * gRad, y, Mathf.Sin(gAng) * gRad);
                    Color gc = WaveNeonTint.Light(_ramp, g / (float)Guides, 0.85f * fade, 0.72f);
                    _neon.Point(Rings + g, r, gp, gc, 0.0055f);

                    if (sparkIdx < Sparks && r % 6 == 0 && gAmp > 0.35f)
                    {
                        _neon.Sprite(sparkIdx++, gp, 0.026f + gAmp * 0.032f,
                            WaveNeonTint.Light(_ramp, hFrac, 1.45f + _pulse * 0.6f, 0.88f));
                    }
                }
            }

            while (sparkIdx < Sparks) _neon.HideSprite(sparkIdx++);
            _neon.Upload();
        }
    }

    /// <summary>
    /// Buoyant procedural rubber ducks riding an audio-reactive luminous wave sea, inspired by
    /// Pulsr's crowd-favourite bathtime diorama. Ducks pitch and roll with the live wave slope,
    /// hop on bass beats, and react to your hand/mouse ripple wake in Creature touch mode.
    /// </summary>
    public sealed class WaveDucksVisual : VisualBase
    {
        const int WaveRows = 16;
        const int WaveCols = 32;
        const int DuckCount = 7;
        const int FoamSprites = 20;
        const float SeaWidth = 2.15f;
        const float SeaDepth = 1.75f;

        struct Duck
        {
            public Transform Root;
            public Transform LeftWing;
            public Transform RightWing;
            public Vector2 BasePos;
            public float Heading;
            public float Phase;
            public float Scale;
            public float Hop;
            public float HopVel;
        }

        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];
        readonly Duck[] _ducks = new Duck[DuckCount];
        RidgeHistory _ridge;
        WaveNeonMesh _neon;
        Material _neonMat;
        Material _duckMat;
        MaterialPropertyBlock _bodyBlock;
        MaterialPropertyBlock _beakBlock;
        MaterialPropertyBlock _eyeBlock;
        float _pulse;
        float _touchRing;
        Vector2 _touchPos;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.WaveDucks);
        public override VisualFraming Framing => new VisualFraming(1.42f, -0.05f, -20f, StagePlacement.Ground);

        protected override void OnBuild()
        {
            _ridge = new RidgeHistory(WaveRows, WaveCols, edgeTaper: 0.06f, axisCurve: 0.85f);
            _neonMat = WaveNeonMesh.CreateMaterial(1.05f, 0.72f, 0.36f);

            var strandCounts = new int[WaveRows];
            for (int r = 0; r < WaveRows; r++) strandCounts[r] = WaveCols;
            // Subtle shimmering water bands across alternate rows.
            var bandCounts = new int[WaveRows / 2];
            for (int b = 0; b < bandCounts.Length; b++) bandCounts[b] = WaveCols;

            _neon = new WaveNeonMesh("WaveDuckSea", Root, _neonMat,
                new Bounds(Vector3.zero, new Vector3(SeaWidth + 0.6f, 1.4f, SeaDepth + 0.6f)),
                strandCounts, bandCounts, FoamSprites);

            _duckMat = new Material(Context.BarMaterial) { name = "WaveDuckMat" };
            _bodyBlock = new MaterialPropertyBlock();
            _beakBlock = new MaterialPropertyBlock();
            _eyeBlock = new MaterialPropertyBlock();

            VisualUtil.SetColor(BuildDucks(), _eyeBlock, new Color(0.05f, 0.06f, 0.09f, 1f));
        }

        Renderer BuildDucks()
        {
            Color duckYellow = new Color(1.0f, 0.84f, 0.14f, 1f);
            Color beakOrange = new Color(1.0f, 0.44f, 0.08f, 1f);
            Color eyeDark = new Color(0.05f, 0.06f, 0.09f, 1f);
            Renderer lastEye = null;

            for (int i = 0; i < DuckCount; i++)
            {
                float ringAng = (i / (float)DuckCount) * Mathf.PI * 2f + 0.35f;
                float ringDist = i == 0 ? 0.05f : Mathf.Lerp(0.42f, 0.78f, BarsKit.Hash(i, 7));
                Vector2 bp = new Vector2(Mathf.Cos(ringAng) * ringDist * 1.05f, Mathf.Sin(ringAng) * ringDist * 0.78f);
                float scale = i == 0 ? 1.18f : Mathf.Lerp(0.76f, 1.02f, BarsKit.Hash(i, 13));

                var duckRoot = new GameObject("WaveDuck_" + i).transform;
                duckRoot.SetParent(Root, false);
                duckRoot.localScale = Vector3.one * scale;

                // Buoyant rounded body.
                var body = MakePart("Body", PrimitiveType.Sphere, duckRoot,
                    new Vector3(0f, 0.045f, 0f), new Vector3(0.145f, 0.095f, 0.185f), Quaternion.identity);
                VisualUtil.SetColor(body, _bodyBlock, duckYellow);

                // Cheerful upturned tail.
                var tail = MakePart("Tail", PrimitiveType.Cube, duckRoot,
                    new Vector3(0f, 0.08f, -0.09f), new Vector3(0.055f, 0.048f, 0.065f), Quaternion.Euler(-28f, 0f, 0f));
                VisualUtil.SetColor(tail, _bodyBlock, duckYellow);

                // Round head.
                var head = MakePart("Head", PrimitiveType.Sphere, duckRoot,
                    new Vector3(0f, 0.135f, 0.068f), new Vector3(0.105f, 0.102f, 0.105f), Quaternion.identity);
                VisualUtil.SetColor(head, _bodyBlock, duckYellow);

                // Flat orange bill.
                var beak = MakePart("Beak", PrimitiveType.Sphere, duckRoot,
                    new Vector3(0f, 0.125f, 0.125f), new Vector3(0.058f, 0.026f, 0.056f), Quaternion.identity);
                VisualUtil.SetColor(beak, _beakBlock, beakOrange);

                // Twin wings that flutter slightly on beats.
                var lw = MakePart("LeftWing", PrimitiveType.Sphere, duckRoot,
                    new Vector3(-0.072f, 0.058f, -0.005f), new Vector3(0.032f, 0.052f, 0.105f), Quaternion.Euler(0f, 0f, 18f));
                VisualUtil.SetColor(lw, _bodyBlock, duckYellow);
                var rw = MakePart("RightWing", PrimitiveType.Sphere, duckRoot,
                    new Vector3(0.072f, 0.058f, -0.005f), new Vector3(0.032f, 0.052f, 0.105f), Quaternion.Euler(0f, 0f, -18f));
                VisualUtil.SetColor(rw, _bodyBlock, duckYellow);

                // Glossy dark eyes.
                var le = MakePart("LeftEye", PrimitiveType.Sphere, duckRoot,
                    new Vector3(-0.036f, 0.152f, 0.104f), Vector3.one * 0.017f, Quaternion.identity);
                VisualUtil.SetColor(le, _eyeBlock, eyeDark);
                var re = MakePart("RightEye", PrimitiveType.Sphere, duckRoot,
                    new Vector3(0.036f, 0.152f, 0.104f), Vector3.one * 0.017f, Quaternion.identity);
                VisualUtil.SetColor(re, _eyeBlock, eyeDark);
                lastEye = re;

                _ducks[i] = new Duck
                {
                    Root = duckRoot,
                    LeftWing = lw.transform,
                    RightWing = rw.transform,
                    BasePos = bp,
                    Heading = BarsKit.Hash(i, 31) * Mathf.PI * 2f,
                    Phase = BarsKit.Hash(i, 47) * Mathf.PI * 2f,
                    Scale = scale
                };
            }

            return lastEye;
        }

        Renderer MakePart(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            VisualUtil.StripCollider(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            return VisualUtil.PrepRenderer(go, _duckMat);
        }

        protected override void OnTeardown()
        {
            _neon?.Release();
            _neon = null;
            if (_neonMat != null) CreatureDraw.DestroyOwned(_neonMat);
            _neonMat = null;
            if (_duckMat != null) CreatureDraw.DestroyOwned(_duckMat);
            _duckMat = null;
        }

        float SeaHeight(float x, float z)
        {
            float u = Mathf.Clamp01(x / SeaWidth + 0.5f);
            float v = Mathf.Clamp01(z / SeaDepth + 0.5f);
            float cf = u * (WaveCols - 1);
            float rf = v * (WaveRows - 1);
            int c0 = Mathf.Clamp(Mathf.FloorToInt(cf), 0, WaveCols - 1);
            int c1 = Mathf.Min(c0 + 1, WaveCols - 1);
            int r0 = Mathf.Clamp(Mathf.FloorToInt(rf), 0, WaveRows - 1);
            int r1 = Mathf.Min(r0 + 1, WaveRows - 1);
            float tx = cf - c0;
            float tz = rf - r0;

            float h00 = _ridge.SampleSmooth(r0, c0);
            float h10 = _ridge.SampleSmooth(r0, c1);
            float h01 = _ridge.SampleSmooth(r1, c0);
            float h11 = _ridge.SampleSmooth(r1, c1);
            float ridgeH = Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);

            float swell = 0.045f * Mathf.Sin(x * 3.1f + _ridge.Clock * 1.9f)
                        + 0.035f * Mathf.Cos(z * 3.6f - _ridge.Clock * 1.5f);

            // Expanding circular touch wake when the user's hand/mouse touches the water.
            float ripple = 0f;
            if (_touchRing > 0.01f)
            {
                float d = Vector2.Distance(new Vector2(x, z), _touchPos);
                ripple = Mathf.Sin(d * 18f - _ridge.Clock * 9f) * Mathf.Exp(-d * 2.4f) * _touchRing * 0.14f;
            }

            return -0.22f + ridgeH * (0.36f + _pulse * 0.12f) + swell + ripple;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            float stepDt = Mathf.Clamp(dt, 0f, 0.1f);
            _ridge.Step(features, stepDt, 0.082f);
            _pulse = Mathf.Max(features.Pulse, _pulse * Mathf.Exp(-stepDt * 4.5f));
            WaveNeonTint.Fill(palette, _ramp);

            VisualHandPoint hand = PrimaryHand.Active ? PrimaryHand : SecondaryHand;
            if (hand.Active)
            {
                Vector2 target = new Vector2(
                    Mathf.Clamp(hand.LocalPosition.x, -SeaWidth * 0.45f, SeaWidth * 0.45f),
                    Mathf.Clamp(hand.LocalPosition.z, -SeaDepth * 0.45f, SeaDepth * 0.45f));
                _touchPos = Vector2.Lerp(_touchPos, target, 1f - Mathf.Exp(-stepDt * 10f));
                _touchRing = Mathf.MoveTowards(_touchRing, hand.Pinching ? 1.35f : 0.75f, stepDt * 4f);
            }
            else
            {
                _touchRing = Mathf.MoveTowards(_touchRing, 0f, stepDt * 1.8f);
            }

            // Luminous wave sea lines + shimmering bands.
            int foamIdx = 0;
            for (int r = 0; r < WaveRows; r++)
            {
                float v = r / (float)(WaveRows - 1);
                float z = (v - 0.5f) * SeaDepth;
                float lineW = Mathf.Lerp(0.01f, 0.0065f, v) * (1f + _pulse * 0.18f);
                bool hasBand = (r & 1) == 0 && (r / 2) < WaveRows / 2;

                for (int c = 0; c < WaveCols; c++)
                {
                    float u = c / (float)(WaveCols - 1);
                    float x = (u - 0.5f) * SeaWidth;
                    float y = SeaHeight(x, z);
                    float amp = _ridge.SampleSmooth(r, c);

                    Color wc = WaveNeonTint.Light(_ramp,
                        Mathf.Clamp01(0.15f + u * 0.35f + amp * 0.45f),
                        0.55f + amp * 1.15f,
                        0.85f);
                    _neon.Point(r, c, new Vector3(x, y, z), wc, lineW);

                    if (hasBand)
                    {
                        float zNext = z + SeaDepth / (WaveRows - 1);
                        float yNext = SeaHeight(x, zNext);
                        Color b0 = WaveNeonTint.Light(_ramp, 0.25f + amp * 0.3f, 0.45f, 0.16f + amp * 0.16f);
                        Color b1 = WaveNeonTint.Light(_ramp, 0.45f + amp * 0.35f, 0.35f, 0.10f);
                        _neon.Rung(r / 2, c, new Vector3(x, y - 0.008f, z), new Vector3(x, yNext - 0.008f, zNext), b0, b1);
                    }

                    if (foamIdx < FoamSprites && amp > 0.52f && (c + r) % 5 == 0)
                    {
                        _neon.Sprite(foamIdx++, new Vector3(x, y + 0.02f, z), 0.024f + amp * 0.026f,
                            WaveNeonTint.Light(_ramp, 0.85f, 1.35f, 0.72f));
                    }
                }
            }

            while (foamIdx < FoamSprites) _neon.HideSprite(foamIdx++);

            // Update buoyant rubber ducks with wave-normal pitch/roll, beat hops, and hand curiosity.
            for (int i = 0; i < DuckCount; i++)
            {
                ref Duck d = ref _ducks[i];
                float t = _ridge.Clock;
                float driftX = d.BasePos.x + Mathf.Sin(t * 0.42f + d.Phase) * 0.14f;
                float driftZ = d.BasePos.y + Mathf.Cos(t * 0.36f + d.Phase * 1.3f) * 0.12f;

                if (features.Beat && i % 2 == (int)(t * 3f) % 2)
                {
                    d.HopVel = Mathf.Max(d.HopVel, 0.65f + features.Bass * 0.55f);
                }

                d.HopVel -= 3.8f * stepDt;
                d.Hop += d.HopVel * stepDt;
                if (d.Hop < 0f)
                {
                    d.Hop = 0f;
                    d.HopVel = 0f;
                }

                float hCenter = SeaHeight(driftX, driftZ);
                float hX = SeaHeight(driftX + 0.08f, driftZ);
                float hZ = SeaHeight(driftX, driftZ + 0.08f);
                Vector3 normal = Vector3.Cross(
                    new Vector3(0f, hZ - hCenter, 0.08f),
                    new Vector3(0.08f, hX - hCenter, 0f)).normalized;
                if (normal.y < 0f) normal = -normal;

                // Slowly turn as they paddle, or face the user's hand when touched.
                float targetHeading = d.Heading + Mathf.Sin(t * 0.5f + d.Phase) * 0.45f;
                if (_touchRing > 0.15f)
                {
                    Vector2 toHand = _touchPos - new Vector2(driftX, driftZ);
                    if (toHand.sqrMagnitude > 0.002f && toHand.sqrMagnitude < 0.85f)
                    {
                        targetHeading = Mathf.Atan2(toHand.x, toHand.y);
                    }
                }

                Vector3 forward = new Vector3(Mathf.Sin(targetHeading), 0f, Mathf.Cos(targetHeading));
                Vector3 tangentFwd = Vector3.ProjectOnPlane(forward, normal);
                if (tangentFwd.sqrMagnitude < 1e-4f) tangentFwd = Vector3.forward;

                d.Root.localPosition = new Vector3(driftX, hCenter + d.Hop + 0.01f, driftZ);
                d.Root.localRotation = Quaternion.LookRotation(tangentFwd.normalized, Vector3.Slerp(Vector3.up, normal, 0.72f));

                float wingFlap = 18f + (d.Hop * 95f + _pulse * 22f) * Mathf.Sin(t * 14f + d.Phase);
                d.LeftWing.localRotation = Quaternion.Euler(0f, 0f, wingFlap);
                d.RightWing.localRotation = Quaternion.Euler(0f, 0f, -wingFlap);
            }

            _neon.Upload();
        }
    }
}
