using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A wire globe whose meridians and latitudes are one welded skin: the spectrum pushes it out by latitude
    /// (bass at the equator, treble at both poles), the mids roll six lobes round it, and every kick sends a
    /// bright bulge climbing from the south pole to the north. A waveform belt rides the equator, the knots of
    /// the cage glint with the highs, and a small crystal core turns the other way. The far side is dimmed so the
    /// globe reads as a solid shape. One mesh, one draw call.
    /// </summary>
    public sealed class SphereWaveCageVisual : VisualBase
    {
        const int Rows = 61;                    // latitude samples, 3 degrees apart
        const int Columns = 96;                 // longitude samples
        const int Meridians = 16;               // every sixth column
        const int Latitudes = 11;               // every fifth row, 15 degrees apart
        const int RingPoints = Columns + 1;
        const int BeltPoints = 193;
        const int BeltSamples = 49;             // one mirrored quarter of the belt
        const int CoreVertices = 12;
        const int CoreEdges = 30;
        const int Bulges = 4;
        const float Radius = 0.7f;
        const float ClimbSeconds = 0.62f;
        const float Turn = Mathf.PI * 2f;

        readonly float[] _sinLat = new float[Rows];
        readonly float[] _cosLat = new float[Rows];
        readonly float[] _sinLon = new float[Columns];
        readonly float[] _cosLon = new float[Columns];
        readonly float[] _level = new float[Rows];      // spectrum at this latitude
        readonly float[] _target = new float[Rows];
        readonly float[] _scratch = new float[Rows];
        readonly float[] _swellRow = new float[Rows];   // radius factor
        readonly float[] _lobeRow = new float[Rows];    // depth of the six lobes
        readonly float[] _surge = new float[Rows];      // light of a passing bulge
        readonly float[] _lobe = new float[Columns];
        readonly Color[] _rowTint = new Color[Rows];
        readonly Vector3[] _path = new Vector3[BeltPoints];
        readonly float[] _belt = new float[BeltPoints];
        readonly float[] _quarter = new float[BeltSamples];
        readonly float[] _quarterScratch = new float[BeltSamples];

        readonly int[] _meridian = new int[Meridians];
        readonly int[] _latitude = new int[Latitudes];
        readonly int[] _knot = new int[Meridians * Latitudes];
        readonly float[] _knotPhase = new float[Meridians * Latitudes];
        readonly int[] _coreEdge = new int[CoreEdges];
        readonly int[] _edgeFrom = new int[CoreEdges];
        readonly int[] _edgeTo = new int[CoreEdges];
        readonly Vector3[] _coreShape = new Vector3[CoreVertices];
        readonly Vector3[] _corePoint = new Vector3[CoreVertices];

        readonly float[] _bulgeAge = new float[Bulges];
        readonly float[] _bulgePower = new float[Bulges];

        RingLightMesh _light;
        Material _material;
        int _beltStrand;
        int _heartGlow;
        int _heartStar;

        float _time;
        float _quiet;
        float _loud;
        float _mid;
        float _treble;
        float _swell;
        float _hue;
        float _spin;
        float _coreSpin;
        float _lobePhase;
        float _idle;

        public override string Name => "Sphere Wave Cage";

        public override VisualFraming Framing => new VisualFraming(1.05f, 0f, 12f);

        protected override void OnBuild()
        {
            _time = _quiet = _loud = _mid = _treble = _swell = _spin = _coreSpin = _lobePhase = 0f;
            _hue = 0.5f;
            _idle = 1f;
            for (int i = 0; i < Bulges; i++) _bulgeAge[i] = -1f;
            System.Array.Clear(_level, 0, Rows);
            System.Array.Clear(_belt, 0, BeltPoints);
            for (int i = 0; i < Rows; i++)
            {
                float latitude = Mathf.Lerp(-0.5f, 0.5f, i / (float)(Rows - 1)) * Mathf.PI;
                _sinLat[i] = Mathf.Sin(latitude);
                _cosLat[i] = Mathf.Cos(latitude);
            }

            for (int c = 0; c < Columns; c++)
            {
                float longitude = c / (float)Columns * Turn;
                _sinLon[c] = Mathf.Sin(longitude);
                _cosLon[c] = Mathf.Cos(longitude);
            }

            var random = new System.Random(13);
            for (int i = 0; i < _knotPhase.Length; i++) _knotPhase[i] = (float)random.NextDouble();
            BuildCore();

            _material = RingLightMesh.CreateMaterial(Context.BarMaterial, 9f, 0.3f, 0.17f, Radius);
            _light = new RingLightMesh();
            for (int m = 0; m < Meridians; m++) _meridian[m] = _light.AddStrand(Rows);
            for (int l = 0; l < Latitudes; l++) _latitude[l] = _light.AddStrand(RingPoints);
            for (int i = 0; i < _knot.Length; i++) _knot[i] = _light.AddSpot(i % 7 == 0);
            _beltStrand = _light.AddStrand(BeltPoints);
            _heartGlow = _light.AddSpot();
            for (int e = 0; e < CoreEdges; e++) _coreEdge[e] = _light.AddStrand(2);
            _heartStar = _light.AddSpot(true);
            _light.Create(Root, "Wave Cage", _material, new Vector3(2.2f, 2.2f, 2.2f));
        }

        // The twelve corners of an icosahedron and the thirty edges between neighbours.
        void BuildCore()
        {
            const float G = 1.618034f;
            int v = 0;
            for (int a = -1; a <= 1; a += 2)
            {
                for (int b = -1; b <= 1; b += 2)
                {
                    _coreShape[v++] = new Vector3(0f, a, b * G).normalized;
                    _coreShape[v++] = new Vector3(a, b * G, 0f).normalized;
                    _coreShape[v++] = new Vector3(a * G, 0f, b).normalized;
                }
            }

            int edges = 0;
            for (int i = 0; i < CoreVertices && edges < CoreEdges; i++)
            {
                for (int j = i + 1; j < CoreVertices && edges < CoreEdges; j++)
                {
                    if (Vector3.Distance(_coreShape[i], _coreShape[j]) > 1.1f) continue;
                    _edgeFrom[edges] = i;
                    _edgeTo[edges] = j;
                    edges++;
                }
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_light == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;

            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _quiet = RingLightMesh.Follow(_quiet, silent ? 1f : 0f, dt, 0.7f, 0.15f);
            _loud = RingLightMesh.Follow(_loud, silent ? 0f : features.Loudness, dt, 0.05f, 0.3f);
            _mid = RingLightMesh.Follow(_mid, silent ? 0f : features.Mid, dt, 0.08f, 0.35f);
            _treble = RingLightMesh.Follow(_treble, silent ? 0f : features.Treble, dt, 0.04f, 0.25f);
            _swell = RingLightMesh.Follow(_swell, bassHit, dt, 0.03f, 0.2f);
            _hue = RingLightMesh.Follow(_hue, silent ? 0.5f : Mathf.Clamp01((features.Centroid - 0.3f) * 1.9f), dt, 0.3f, 0.3f);
            _spin = Mathf.Repeat(_spin + dt * (8f + 5f * _loud), 360f);
            _coreSpin = Mathf.Repeat(_coreSpin + dt * (22f + 40f * _treble), 360f);
            _lobePhase = Mathf.Repeat(_lobePhase + dt * (0.5f + 2.6f * _mid), Turn);

            Bulge(features, silent, dt);
            ShapeRows(features, palette, midHit, dt);

            float pump = 1f + 0.07f * _swell;
            DrawCage(pump);
            DrawKnots(pump, trebleHit);
            DrawBelt(features, palette, pump, dt);
            DrawCore(palette, bassHit);
            _light.Upload();

            // The axis leans so the poles can be seen, and the globe turns round it.
            _light.Pose(Quaternion.Euler(-31f, 0f, 11f) * Quaternion.Euler(0f, -_spin, 0f));
        }

        protected override void OnTeardown()
        {
            _light?.Release();
            CreatureDraw.DestroyOwned(_material);
            _light = null;
            _material = null;
        }

        void Bulge(AudioFeatures features, bool silent, float dt)
        {
            for (int i = 0; i < Bulges; i++)
            {
                if (_bulgeAge[i] < 0f) continue;
                _bulgeAge[i] += dt;
                if (_bulgeAge[i] > ClimbSeconds) _bulgeAge[i] = -1f;
            }

            if (features.Beat && !silent) Launch(0.55f + 0.45f * features.BeatStrength);
            else if (silent)
            {
                _idle -= dt;
                if (_idle <= 0f)
                {
                    _idle = 3.6f;
                    Launch(0.28f);
                }
            }
        }

        void Launch(float power)
        {
            int slot = 0;
            float oldest = -1f;
            for (int i = 0; i < Bulges; i++)
            {
                float age = _bulgeAge[i] < 0f ? float.MaxValue : _bulgeAge[i];
                if (age > oldest)
                {
                    oldest = age;
                    slot = i;
                }
            }

            _bulgeAge[slot] = 0f;
            _bulgePower[slot] = power;
        }

        // Everything that depends only on latitude is worked out once per row.
        void ShapeRows(AudioFeatures features, Palette palette, float midHit, float dt)
        {
            float ease = 1f - Mathf.Exp(-dt * 22f);
            for (int i = 0; i < Rows; i++)
            {
                float latitude = Mathf.Lerp(-90f, 90f, i / (float)(Rows - 1));
                float s = Mathf.Abs(latitude) / 90f;        // 0 at the equator, 1 at a pole
                // Eased at both ends, so the equator and the poles curve smoothly instead of coming to an edge.
                float at = s * s * (3f - 2f * s) * (RingLightMesh.UsefulSpectrum - 0.04f);
                float music = Mathf.Clamp01(VisualUtil.BandRange(features, at - 0.07f, at + 0.07f) * (1f + 0.3f * s));
                float calm = 0.16f + 0.12f * Mathf.Sin(latitude * 0.07f - _time * 1.2f);
                _target[i] = Mathf.Lerp(music, calm, _quiet);
            }

            // Blurred down the latitudes, so the skin curves instead of showing every band as a step.
            for (int pass = 0; pass < 3; pass++)
            {
                Blur(_target, _scratch, Rows);
                Blur(_scratch, _target, Rows);
            }

            for (int i = 0; i < Rows; i++)
            {
                float latitude = Mathf.Lerp(-90f, 90f, i / (float)(Rows - 1));
                float s = Mathf.Abs(latitude) / 90f;
                _level[i] += (_target[i] - _level[i]) * ease;

                float surge = 0f;
                for (int b = 0; b < Bulges; b++)
                {
                    if (_bulgeAge[b] < 0f) continue;
                    // Measured along the axis, not in degrees: the bulge then leaves a pole as a dome, not a spike.
                    float at = Mathf.Lerp(-1.3f, 1.3f, _bulgeAge[b] / ClimbSeconds);
                    float d = (_sinLat[i] - at) / 0.22f;
                    surge += _bulgePower[b] * Mathf.Exp(-d * d);
                }

                _surge[i] = surge;
                _swellRow[i] = 1f + 0.2f * _level[i] + 0.2f * Mathf.Min(1.2f, surge);
                float across = _cosLat[i] * _cosLat[i];
                _lobeRow[i] = (0.008f + 0.036f * _mid + 0.028f * midHit) * across * across;
                _rowTint[i] = RingLightMesh.Tint(palette, s);
            }

            for (int c = 0; c < Columns; c++) _lobe[c] = Mathf.Cos(6f * c / Columns * Turn - _lobePhase);
        }

        // Reflected at the ends, which flattens the curve there (both the poles and the belt's mirror seams).
        static void Blur(float[] from, float[] to, int count)
        {
            for (int i = 0; i < count; i++)
            {
                to[i] = 0.25f * from[i > 0 ? i - 1 : 1] + 0.5f * from[i] + 0.25f * from[i < count - 1 ? i + 1 : count - 2];
            }
        }

        // The one radius function that both families of lines are drawn from.
        Vector3 Skin(int row, int column, float pump)
        {
            float r = Radius * pump * (_swellRow[row] + _lobeRow[row] * _lobe[column]);
            float ring = _cosLat[row] * r;
            return new Vector3(_cosLon[column] * ring, _sinLat[row] * r, _sinLon[column] * ring);
        }

        Color Lit(int row, float strength)
        {
            float surge = Mathf.Min(1.2f, _surge[row]);
            Color color = Color.LerpUnclamped(_rowTint[row], Color.white, 0.32f * surge);
            color.a = strength * (0.5f + 0.45f * _level[row] + 0.8f * surge);
            return color;
        }

        void DrawCage(float pump)
        {
            for (int m = 0; m < Meridians; m++)
            {
                int column = m * (Columns / Meridians);
                for (int i = 0; i < Rows; i++) _path[i] = Skin(i, column, pump);
                for (int i = 0; i < Rows; i++)
                {
                    // Dimmed toward the poles, where sixteen lines would pile into a hot spot.
                    _light.Strand(_meridian[m], i, _path[i], RingLightMesh.Along(_path, 0, i, Rows, false),
                        Lit(i, 0.14f + 0.72f * _cosLat[i]), 0.0105f + 0.007f * _surge[i]);
                }
            }

            for (int l = 0; l < Latitudes; l++)
            {
                int row = (l + 1) * 5;
                bool equator = l == Latitudes / 2;
                Color color = Lit(row, equator ? 1f : 0.5f + 0.4f * _cosLat[row]);
                float width = (equator ? 0.016f : 0.011f) + 0.01f * _surge[row];
                for (int c = 0; c < RingPoints; c++) _path[c] = Skin(row, c % Columns, pump);
                for (int c = 0; c < RingPoints; c++)
                {
                    _light.Strand(_latitude[l], c, _path[c], RingLightMesh.Along(_path, 0, c, RingPoints, true), color, width);
                }
            }
        }

        void DrawKnots(float pump, float trebleHit)
        {
            float sparkle = Mathf.Min(1.2f, 0.15f + 1.1f * _treble + 0.9f * trebleHit);
            int knot = 0;
            for (int l = 0; l < Latitudes; l++)
            {
                int row = (l + 1) * 5;
                float surge = Mathf.Min(1.2f, _surge[row]);
                for (int m = 0; m < Meridians; m++, knot++)
                {
                    float phase = _knotPhase[knot];
                    float wink = Mathf.Max(0f, Mathf.Sin(_time * (1.8f + 2.6f * phase) + phase * 83f));
                    wink *= wink;
                    wink *= wink;
                    wink *= wink;
                    wink *= sparkle;
                    Color color = Color.LerpUnclamped(_rowTint[row], Color.white, Mathf.Min(0.7f, 0.2f + 0.4f * wink + 0.2f * surge));
                    color.a = 0.55f + 0.35f * _level[row] + 0.5f * surge + 0.6f * wink;
                    _light.Spot(_knot[knot], Skin(row, m * (Columns / Meridians), pump), color,
                        0.015f + 0.006f * _level[row] + 0.022f * surge + 0.024f * wink);
                }
            }
        }

        // The sound itself, wrapped round the equator: mirrored twice, so it has no seam.
        void DrawBelt(AudioFeatures features, Palette palette, float pump, float dt)
        {
            float[] samples = features.Waveform;
            int last = samples.Length - 1;
            float ease = 1f - Mathf.Exp(-dt * 8f);
            float amplitude = 0.08f + 0.12f * _loud;
            // Averaged and blurred, so the belt is a wave rather than a saw blade.
            for (int i = 0; i < BeltSamples; i++)
            {
                int a = i * last / (BeltSamples - 1);
                float sum = 0f;
                for (int o = -2; o <= 2; o++) sum += samples[Mathf.Clamp(a + o, 0, last)];
                _quarter[i] = sum * 0.2f;
            }

            Blur(_quarter, _quarterScratch, BeltSamples);
            Blur(_quarterScratch, _quarter, BeltSamples);

            for (int i = 0; i < BeltPoints; i++)
            {
                float u = i / (float)(BeltPoints - 1);
                float x = Mathf.Abs(Mathf.Repeat(u * 2f, 1f) * 2f - 1f) * (BeltSamples - 1);
                int a = Mathf.Min((int)x, BeltSamples - 2);
                float music = Mathf.Clamp(Mathf.Lerp(_quarter[a], _quarter[a + 1], x - a) * 3.2f, -1f, 1f);
                float calm = 0.3f * Mathf.Sin(u * Turn * 6f - _time * 1.6f);
                _belt[i] += (Mathf.Lerp(music, calm, _quiet) - _belt[i]) * ease;
            }

            float radius = Radius * pump * _swellRow[Rows / 2] + 0.085f;
            for (int i = 0; i < BeltPoints; i++)
            {
                // Against the globe's turn, at the same pace.
                float angle = i / (float)(BeltPoints - 1) * Turn - _spin * Mathf.Deg2Rad * 2f;
                _path[i] = new Vector3(Mathf.Cos(angle) * radius, _belt[i] * amplitude, Mathf.Sin(angle) * radius);
            }

            Color color = Color.LerpUnclamped(RingLightMesh.Tint(palette, _hue, 0.45f), Color.white, 0.12f);
            color.a = 0.6f + 0.35f * _loud;
            for (int i = 0; i < BeltPoints; i++)
            {
                _light.Strand(_beltStrand, i, _path[i], RingLightMesh.Along(_path, 0, i, BeltPoints, true), color, 0.012f + 0.006f * _loud);
            }
        }

        void DrawCore(Palette palette, float bassHit)
        {
            // Turning against the globe: undo its spin and add the core's own.
            Quaternion turn = Quaternion.Euler(0f, _spin + _coreSpin, 0f) * Quaternion.Euler(28f, 0f, 17f);
            float radius = 0.17f + 0.07f * _swell + 0.008f * Mathf.Sin(_time * 1.8f);
            for (int v = 0; v < CoreVertices; v++) _corePoint[v] = turn * _coreShape[v] * radius;

            Color heart = RingLightMesh.Tint(palette, 0f, 0.45f);
            _light.Spot(_heartGlow, Vector3.zero, RingLightMesh.Fade(heart, 0.24f + 0.5f * bassHit), 0.15f + 0.19f * _swell);
            Color edge = Color.LerpUnclamped(heart, Color.white, 0.2f);
            edge.a = 0.8f + 0.5f * bassHit;
            for (int e = 0; e < CoreEdges; e++)
            {
                Vector3 a = _corePoint[_edgeFrom[e]];
                Vector3 b = _corePoint[_edgeTo[e]];
                _light.Strand(_coreEdge[e], 0, a, b - a, edge, 0.0075f);
                _light.Strand(_coreEdge[e], 1, b, b - a, edge, 0.0075f);
            }

            _light.Spot(_heartStar, Vector3.zero, RingLightMesh.Fade(Color.white, 0.4f + 0.5f * bassHit), 0.045f + 0.05f * _swell);
        }
    }
}
