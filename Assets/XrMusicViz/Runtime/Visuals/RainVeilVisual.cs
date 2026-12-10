using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A veil of rain hung in soft folds round a wide half circle, like a mirrored equaliser made of rain: the
    /// middle of the curtain is the low end and both wings are the high end, and each part of the spectrum sets
    /// how tall the rain stands there (a line of light rides its top edge), how fast it falls and how long its
    /// streaks are. A kick sends a bright front down the whole curtain that splashes along its foot, a mid hit
    /// drops a heavy shower into one part of it, highs make drops glint and the mids set the folds moving, which
    /// shade the curtain into crests and hollows. In silence it drizzles.
    /// The curtain is one static mesh and the XrRainVeil vertex shader does the falling, so a tick only moves a few
    /// dozen numbers (per-sector clocks, ceilings and levels, and the live events).
    /// </summary>
    public sealed class RainVeilVisual : VisualBase
    {
        const int Drops = 1000;
        const int ShowerGroups = 3;
        const int ShowerSize = 24;
        const int Fronts = 3;
        const int FootArcs = 3;     // arcs that spread along the foot where a front lands
        const int SprayPerFoot = 40;
        const int RippleEvery = 16; // every sixteenth drop owns a ring where it lands
        const int Glints = 3;
        const int ArcPoints = 49;
        const int ArcCount = 8;     // the pool, three foot arcs, three front lines, the top edge of the rain
        const int Sectors = 24;
        const int RampSize = 12;
        const float HalfArc = 108f * Mathf.Deg2Rad;
        const float CentreZ = -0.35f; // the curtain curves round this point
        const float RadiusNear = 1.52f; // the rain is a shell this deep (metres from that point), so there is parallax
        const float RadiusFar = 2.35f;
        const float Top = 0.6f;
        const float Bottom = -1.9f;
        const float Cycle = Top - Bottom + 0.1f;
        const float MinRain = 1.0f;   // the least the rain stands, in metres
        const float RainSpan = 1.55f; // what a full-level band adds to it
        const float FrontSpeed = 4.2f;
        const float FootLife = 0.75f;
        const float ClockWrap = 4096f;
        const float Turn = Mathf.PI * 2f;

        static readonly int SecId = Shader.PropertyToID("_Sec");
        static readonly int RampId = Shader.PropertyToID("_Ramp");
        static readonly int EventId = Shader.PropertyToID("_Ev");
        static readonly int MoodId = Shader.PropertyToID("_Mood");
        static readonly int LookId = Shader.PropertyToID("_Look");

        // Per sector, middle of the curtain (bass) to wing (treble).
        readonly float[] _level = new float[Sectors];
        readonly float[] _clock = new float[Sectors];
        readonly float[] _ceiling = new float[Sectors];
        readonly Vector4[] _sector = new Vector4[Sectors];
        readonly Vector4[] _ramp = new Vector4[RampSize];
        readonly Vector4[] _event = new Vector4[Fronts + FootArcs + ShowerGroups + Glints];

        readonly float[] _frontY = new float[Fronts];
        readonly float[] _frontPower = new float[Fronts];
        readonly bool[] _landed = new bool[Fronts];
        readonly float[] _footAge = new float[FootArcs];
        readonly float[] _footPower = new float[FootArcs];
        readonly float[] _showerAge = new float[ShowerGroups];
        readonly float[] _showerAngle = new float[ShowerGroups];
        readonly float[] _showerY = new float[ShowerGroups];
        readonly float[] _glintAge = new float[Glints];
        readonly float[] _glintSeed = new float[Glints];

        Mesh _mesh;
        Material _material;
        Rng _random;
        int _nextFront, _nextFoot, _nextShower, _nextGlint;
        float _fold, _mid, _energy, _quiet, _idle, _side, _ceilingTop, _clockTime;

        public override string Name => "Rain Veil";

        public override VisualFraming Framing => new VisualFraming(1.7f, -0.62f, 6f, StagePlacement.Room);

        protected override void OnBuild()
        {
            _random = new Rng(35);
            _fold = _mid = _energy = _quiet = _clockTime = 0f;
            _idle = 1f;
            _side = 1f;
            _nextFront = _nextFoot = _nextShower = _nextGlint = 0;
            for (int s = 0; s < Sectors; s++)
            {
                _level[s] = 0f;
                _clock[s] = 0f;
                _ceiling[s] = Bottom + 1.6f;
            }

            _ceilingTop = Bottom + 1.6f;
            for (int f = 0; f < Fronts; f++) _frontPower[f] = 0f;
            for (int f = 0; f < FootArcs; f++) _footAge[f] = 10f;
            for (int g = 0; g < ShowerGroups; g++) _showerAge[g] = 99f;
            for (int g = 0; g < Glints; g++) _glintAge[g] = 99f;

            _mesh = BuildMesh(ref _random);
            Shader shader = Shader.Find("XrMusicViz/RainVeil");
            if (shader != null)
            {
                _material = new Material(shader) { name = "Rain Veil" };
            }
            else
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/RainVeil is missing.");
                Material line = VisualUtil.LineMaterial(Context.BarMaterial);
                _material = line != null ? new Material(line) { name = "Rain Veil" } : null;
            }

            OrbitalRamp.Renderer("Rain Veil", Root, _mesh, _material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_mesh == null || _material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);

            bool silent = features.Silent;
            _mid = Follow(_mid, silent ? 0f : features.Mid, dt, 0.08f, 0.35f);
            _energy = Follow(_energy, silent ? 0f : features.Energy, dt, 0.6f, 0.9f);
            _quiet = Follow(_quiet, silent ? 1f : 0f, dt, 1.2f, 0.3f);
            _fold = (_fold + dt * (0.3f + 1.5f * _mid)) % (Turn * 100f);
            _clockTime = (_clockTime + dt) % 600f;

            UpdateSectors(features, silent, dt);

            if (!silent)
            {
                _idle = 1.5f;
                if (features.Beat) SendFront(0.65f + 0.35f * Mathf.Clamp01(features.BeatStrength));
                if (features.MidBeat) Downpour();
                if (features.TrebleBeat) Glint();
            }
            else
            {
                _idle -= dt;
                if (_idle <= 0f)
                {
                    SendFront(0.35f);
                    _idle = 5f;
                }
            }

            UpdateFronts(dt);
            Age(dt);
            Upload(palette);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        // The spectrum, laid along the curtain: how loud each part is, how fast its rain falls and how tall it stands.
        void UpdateSectors(AudioFeatures features, bool silent, float dt)
        {
            float gain = 0.75f + 0.5f * _energy;
            float highest = Bottom;
            for (int s = 0; s < Sectors; s++)
            {
                float at = s / (Sectors - 1f);
                float target = silent ? 0.12f : VisualUtil.BandRange(features, at * 0.86f, at * 0.86f + 0.14f);
                float level = Follow(_level[s], target, dt, 0.05f, 0.25f);
                _level[s] = level;
                float speed = Mathf.Lerp(0.45f + 1.1f * level + 0.2f * _energy, 0.25f, _quiet);
                _clock[s] = (_clock[s] + speed * dt) % ClockWrap;

                // The rain's height follows the band with a slow rise and a slower fall (never a flash). In
                // silence it stands about 1.35 m and swells slowly along the curtain.
                float rain = Mathf.Min(Top - Bottom, MinRain + RainSpan * gain * target);
                float idle = 1.35f + 0.12f * Mathf.Sin(_clockTime * 0.5f + s * 0.31f);
                rain = Mathf.Lerp(rain, idle, _quiet);
                float ceiling = Follow(_ceiling[s], Bottom + rain, dt, 0.12f, 0.45f);
                _ceiling[s] = ceiling;
                highest = Mathf.Max(highest, ceiling);
                _sector[s] = new Vector4(_clock[s], level, ceiling, speed);
            }

            _ceilingTop = highest;
        }

        void SendFront(float power)
        {
            _frontY[_nextFront] = _ceilingTop + 0.12f;
            _frontPower[_nextFront] = power;
            _landed[_nextFront] = false;
            _nextFront = (_nextFront + 1) % Fronts;
        }

        // A mid hit empties a small cloud over the liveliest part of the middle range.
        void Downpour()
        {
            int loudest = 6;
            for (int s = 7; s < 19; s++)
            {
                if (_level[s] > _level[loudest]) loudest = s;
            }

            _side = -_side; // left wing, then right wing
            int g = _nextShower;
            _nextShower = (_nextShower + 1) % ShowerGroups;
            _showerAge[g] = 0f;
            _showerAngle[g] = _side * (loudest + 0.5f) / Sectors * HalfArc;
            _showerY[g] = _ceiling[loudest];
        }

        void Glint()
        {
            int g = _nextGlint;
            _nextGlint = (_nextGlint + 1) % Glints;
            _glintAge[g] = 0f;
            _glintSeed[g] = _random.Next();
        }

        void UpdateFronts(float dt)
        {
            for (int f = 0; f < Fronts; f++)
            {
                if (_frontPower[f] <= 0f) continue;
                _frontY[f] -= FrontSpeed * dt;
                if (!_landed[f] && _frontY[f] <= Bottom + 0.15f)
                {
                    _landed[f] = true;
                    Splash(_frontPower[f]);
                }

                if (_frontY[f] < Bottom - 0.35f) _frontPower[f] = 0f;
            }
        }

        // The front reaches the foot: a spreading arc and a crown of spray.
        void Splash(float power)
        {
            _footAge[_nextFoot] = 0f;
            _footPower[_nextFoot] = power;
            _nextFoot = (_nextFoot + 1) % FootArcs;
        }

        void Age(float dt)
        {
            for (int g = 0; g < ShowerGroups; g++) _showerAge[g] = Mathf.Min(99f, _showerAge[g] + dt);
            for (int g = 0; g < Glints; g++) _glintAge[g] = Mathf.Min(99f, _glintAge[g] + dt);
            for (int f = 0; f < FootArcs; f++) _footAge[f] = Mathf.Min(10f, _footAge[f] + dt);
        }

        void Upload(Palette palette)
        {
            for (int i = 0; i < RampSize; i++) _ramp[i] = Ink(palette, i / (RampSize - 1f));

            float lit = 0f;
            for (int f = 0; f < FootArcs; f++)
            {
                float left = 1f - _footAge[f] / FootLife;
                if (left > 0f) lit = Mathf.Max(lit, _footPower[f] * left);
            }

            for (int f = 0; f < Fronts; f++) _event[f] = new Vector4(_frontY[f], _frontPower[f], 0f, 0f);
            for (int f = 0; f < FootArcs; f++) _event[Fronts + f] = new Vector4(_footAge[f], _footPower[f], 0f, 0f);
            for (int g = 0; g < ShowerGroups; g++)
                _event[Fronts + FootArcs + g] = new Vector4(_showerAge[g], _showerAngle[g], _showerY[g], 0f);
            for (int g = 0; g < Glints; g++)
                _event[Fronts + FootArcs + ShowerGroups + g] = new Vector4(_glintAge[g], _glintSeed[g], 0f, 0f);

            _material.SetVectorArray(SecId, _sector);
            _material.SetVectorArray(RampId, _ramp);
            _material.SetVectorArray(EventId, _event);
            _material.SetVector(MoodId, new Vector4(_fold, _mid, _energy, _quiet));
            _material.SetVector(LookId, new Vector4(lit, 0f, 0f, 0f));
        }

        /// <summary>A palette colour as light: dim stops are lifted so every part of the ramp reads, in linear space.</summary>
        static Vector4 Ink(Palette palette, float t)
        {
            Color c = palette != null ? palette.Sample(t) : Color.white;
            float value = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float gain = (0.55f + 0.45f * value) / Mathf.Max(value, 0.05f);
            Color v = CreatureDraw.ToVertex(new Color(c.r * gain, c.g * gain, c.b * gain, 1f));
            return new Vector4(v.r, v.g, v.b, 1f);
        }

        /// <summary>Frame rate independent smoothing with separate rise and fall times (seconds).</summary>
        static float Follow(float current, float target, float dt, float rise, float fall)
        {
            float tau = target > current ? rise : fall;
            return current + (target - current) * (1f - Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f)));
        }

        // ---- the mesh ----

        /// <summary>A tiny deterministic random source, so the veil looks the same every time it is built.</summary>
        struct Rng
        {
            uint _state;

            public Rng(uint seed)
            {
                _state = seed * 2654435761u + 1u;
            }

            /// <summary>0..1</summary>
            public float Next()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return (_state & 0xFFFFFF) / 16777216f;
            }

            public float Range(float from, float to) => from + (to - from) * Next();
        }

        /// <summary>Fills the vertex arrays piece by piece. What each channel means is written at the top of XrRainVeil.</summary>
        sealed class Builder
        {
            public readonly Vector3[] Position;
            public readonly Vector3[] Normal;
            public readonly Vector4[] Uv0;
            public readonly Vector4[] Uv1;
            public readonly int[] Indices;
            public int Vertices;
            public int Index;

            public Builder(int vertices, int triangles)
            {
                Position = new Vector3[vertices];
                Normal = new Vector3[vertices];
                Uv0 = new Vector4[vertices];
                Uv1 = new Vector4[vertices];
                Indices = new int[triangles * 3];
            }

            void Set(Vector3 a, Vector3 b, Vector4 uv0, Vector4 uv1)
            {
                Position[Vertices] = a;
                Normal[Vertices] = b;
                Uv0[Vertices] = uv0;
                Uv1[Vertices] = uv1;
                Vertices++;
            }

            void Triangle(int a, int b, int c)
            {
                Indices[Index++] = a;
                Indices[Index++] = b;
                Indices[Index++] = c;
            }

            /// <summary>A streak of three points (tail, middle, head), two vertices each, and a round head sprite.</summary>
            public void Drop(Vector3 a, Vector3 b, float part, float slot)
            {
                // height factor, width factor, alpha factor, brightness
                var points = new[]
                {
                    new Vector4(1f, 0.2f, 0f, 1f),
                    new Vector4(0.4f, 0.7f, 0.65f, 1.2f),
                    new Vector4(0f, 1f, 1f, 1.5f)
                };
                int first = Vertices;
                for (int p = 0; p < 3; p++)
                {
                    Set(a, b, new Vector4(-1f, 0f, part, slot), points[p]);
                    Set(a, b, new Vector4(1f, 0f, part, slot), points[p]);
                }

                for (int s = 0; s < 2; s++)
                {
                    int v = first + s * 2;
                    Triangle(v, v + 1, v + 2);
                    Triangle(v + 2, v + 1, v + 3);
                }

                Sprite(a, b, part + 1f, slot);
            }

            public void Sprite(Vector3 a, Vector3 b, float part, float slot)
            {
                int first = Vertices;
                for (int c = 0; c < 4; c++)
                {
                    Set(a, b, new Vector4((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, part, slot), Vector4.zero);
                }

                Triangle(first, first + 2, first + 1);
                Triangle(first + 1, first + 2, first + 3);
            }

            public void Arc(int slot)
            {
                int first = Vertices;
                for (int k = 0; k < ArcPoints; k++)
                {
                    var a = new Vector3(k / (ArcPoints - 1f), 0f, 0f);
                    Set(a, Vector3.zero, new Vector4(-1f, 0f, 6f, slot), Vector4.zero);
                    Set(a, Vector3.zero, new Vector4(1f, 0f, 6f, slot), Vector4.zero);
                }

                for (int k = 0; k < ArcPoints - 1; k++)
                {
                    int v = first + k * 2;
                    Triangle(v, v + 1, v + 2);
                    Triangle(v + 2, v + 1, v + 3);
                }
            }
        }

        static Mesh BuildMesh(ref Rng random)
        {
            int ripples = (Drops + RippleEvery - 1) / RippleEvery;
            int shower = ShowerGroups * ShowerSize;
            int vertices = (Drops + shower) * 10 + ripples * 4 + FootArcs * SprayPerFoot * 4 + ArcCount * ArcPoints * 2;
            int triangles = (Drops + shower) * 6 + ripples * 2 + FootArcs * SprayPerFoot * 2 + ArcCount * (ArcPoints - 1) * 2;
            var b = new Builder(vertices, triangles);

            // Ambient drops, one per slot of the arc, so the veil has no bald patch.
            var dropA = new Vector3[Drops];
            var dropB = new Vector3[Drops];
            for (int i = 0; i < Drops; i++)
            {
                float angle = HalfArc * (2f * (i + random.Next()) / Drops - 1f);
                dropA[i] = new Vector3(angle, random.Range(RadiusNear, RadiusFar), random.Next());
                dropB[i] = new Vector3(random.Range(0.82f, 1.22f), random.Range(0.55f, 1.4f), random.Next());
                b.Drop(dropA[i], dropB[i], 0f, 0f);
            }

            for (int g = 0; g < ShowerGroups; g++)
            {
                for (int n = 0; n < ShowerSize; n++)
                {
                    var a = new Vector3((random.Next() + random.Next() - 1f) * 0.17f, random.Range(RadiusNear, RadiusFar), random.Range(-0.1f, 0.3f));
                    var c = new Vector3(random.Range(0.82f, 1.22f), random.Range(0.55f, 1.4f), random.Next());
                    b.Drop(a, c, 2f, g);
                }
            }

            // A ring on the pool for some of the drops, where they land.
            for (int i = 0; i < Drops; i += RippleEvery) b.Sprite(dropA[i], dropB[i], 4f, 0f);

            // Spray, a group for each arc that can spread along the foot.
            for (int g = 0; g < FootArcs; g++)
            {
                for (int n = 0; n < SprayPerFoot; n++)
                {
                    var a = new Vector3(random.Range(-HalfArc, HalfArc), random.Range(RadiusNear + 0.03f, RadiusFar - 0.05f), (n + 0.5f) / SprayPerFoot);
                    var c = new Vector3(random.Range(-0.25f, 0.45f), random.Range(0.7f, 1.7f), random.Range(0.3f, 0.6f));
                    b.Sprite(a, c, 5f, g);
                }
            }

            for (int s = 0; s < ArcCount; s++) b.Arc(s);

            var mesh = new Mesh { name = "Rain Veil", indexFormat = IndexFormat.UInt16 };
            mesh.vertices = b.Position;
            mesh.normals = b.Normal;
            mesh.SetUVs(0, b.Uv0);
            mesh.SetUVs(1, b.Uv1);
            mesh.SetTriangles(b.Indices, 0, false);
            // The vertices only describe the pieces, the shader places them, so the box has to be given.
            mesh.bounds = new Bounds(new Vector3(0f, -0.5f, 0.45f), new Vector3(5.2f, 3.3f, 3.7f));
            return mesh;
        }
    }
}
