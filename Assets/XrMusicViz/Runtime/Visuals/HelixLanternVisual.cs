using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A true double helix of light hung with paper lanterns. Sixteen rungs between the two strands carry the
    /// spectrum (lows at the foot, highs at the top): each is two bars that grow out of the strands toward each
    /// other as far as the band's level, ending in a bright tip, and they meet when the band is full. The lanterns
    /// burn with the band at their height. Every kick sends a bright pulse climbing both strands, lighting and
    /// swinging the lanterns as it passes, and the whole sculpture lifts with it; mids swell the coil and set the
    /// lanterns swaying; highs shake sparks loose.
    /// The light (strands, rungs, blooms, pulses, sparks) is one mesh moved on the GPU (XrHelixGlow.shader) and the
    /// lanterns are another (XrHelixLantern.shader): two draws, and the CPU only fills a few small arrays.
    /// </summary>
    public sealed class HelixLanternVisual : VisualBase
    {
        const int Points = 96;             // per strand
        const int Rungs = 16;
        const int PerStrand = 8;           // a lantern every quarter turn
        const int Lanterns = PerStrand * 2;  // HELIX_LANTERNS in XrHelixLantern.shader, LANTERNS in XrHelixGlow.shader
        const int Pulses = 4;
        const int Sparks = 48;
        const float Height = 1.7f;
        const float Radius = 0.52f;
        const float Turns = 2f;
        const float SwellGain = 0.12f;
        const float Drop = 0.133f;         // lantern centre below the strand it hangs from
        const float LanternWidth = 0.140f;
        const float LanternHeight = 0.180f;
        const float Climb = 0.6f;          // seconds for a kick to run from the foot to the top
        const float LaunchGap = 0.34f;     // at most three kicks a second, whatever the analyzer allows

        // Kinds of vertex in the light mesh, the same numbers as in XrHelixGlow.shader.
        const float KindStrand = 0f;
        const float KindAura = 1f;
        const float KindRung = 2f;
        const float KindBloom = 3f;
        const float KindTip = 4f;
        const float KindPulse = 5f;
        const float KindSpark = 6f;

        static readonly int LanternId = Shader.PropertyToID("_Lantern");
        static readonly int DownId = Shader.PropertyToID("_LanternDown");
        static readonly int TintId = Shader.PropertyToID("_LanternTint");
        static readonly int SizeId = Shader.PropertyToID("_LanternSize");
        static readonly int CoilId = Shader.PropertyToID("_Coil");
        static readonly int MusicId = Shader.PropertyToID("_Music");
        static readonly int StrandId = Shader.PropertyToID("_Strand");
        static readonly int RungId = Shader.PropertyToID("_Rung");
        static readonly int HaloId = Shader.PropertyToID("_Halo");
        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        static readonly int SparkId = Shader.PropertyToID("_Spark");
        static readonly int SparkTintId = Shader.PropertyToID("_SparkTint");
        static readonly int LookId = Shader.PropertyToID("_Look");

        struct Lantern
        {
            public float H;                // height along the helix, 0 foot to 1 top
            public int Strand;
            public float Out, OutSpeed, Side, SideSpeed, Flash;
        }

        struct Pulse
        {
            public float At, Strength;
        }

        struct Spark
        {
            public Vector3 At, Velocity;
            public Vector4 Tint;
            public float Age, Life, Size;
        }

        readonly Lantern[] _lanterns = new Lantern[Lanterns];
        readonly Pulse[] _pulses = new Pulse[Pulses];
        readonly Spark[] _motes = new Spark[Sparks];
        readonly float[] _rung = new float[Rungs];

        // For the lantern shader.
        readonly Vector4[] _lantern = new Vector4[Lanterns];
        readonly Vector4[] _down = new Vector4[Lanterns];
        readonly Vector4[] _tint = new Vector4[Lanterns];

        // For the light shader.
        readonly Vector4[] _strand = new Vector4[18];
        readonly Vector4[] _rungData = new Vector4[Rungs];
        readonly Vector4[] _halo = new Vector4[Lanterns];
        readonly Vector4[] _pulseData = new Vector4[Pulses];
        readonly Vector4[] _sparkAt = new Vector4[Sparks];
        readonly Vector4[] _sparkTint = new Vector4[Sparks];

        Transform _helix;
        Mesh _paperMesh, _glowMesh;
        Material _paper, _glow;
        MobileRandom _random;
        float _time, _phase, _swell, _sparkClock, _idle, _lastLaunch, _lastSpark, _thump;
        int _pulseNext, _nextSpark;

        public override string Name => "Helix Lanterns";

        // Panel placement turns the coil to face the viewer under an overhead stage. Hung upright it would be seen
        // end-on from underneath, a small wheel with the lanterns on its rim.
        public override VisualFraming Framing => new VisualFraming(1.04f, -0.05f, 8f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = _phase = _swell = _sparkClock = _thump = 0f;
            _idle = 1f;
            _lastLaunch = _lastSpark = -10f;
            _pulseNext = _nextSpark = 0;
            _random = new MobileRandom(0x51ED270Bu);
            System.Array.Clear(_rung, 0, _rung.Length);
            System.Array.Clear(_motes, 0, _motes.Length);
            for (int i = 0; i < Pulses; i++) _pulses[i] = new Pulse { At = -10f };
            for (int k = 0; k < Lanterns; k++)
            {
                int strand = k / PerStrand;
                // The two strands' lanterns take turns up the coil.
                _lanterns[k] = new Lantern { Strand = strand, H = (k % PerStrand + 0.28f + 0.44f * strand) / PerStrand };
            }

            _helix = new GameObject("Double Helix").transform;
            _helix.SetParent(Root, false);

            _paper = MobileKit.ShaderMaterial("XrMusicViz/HelixLantern");
            if (_paper != null)
            {
                _paperMesh = BuildLanterns();
                MobileKit.AddMesh(_helix, "Paper Lanterns", _paperMesh, _paper);
                _paper.SetVector(SizeId, new Vector4(LanternWidth, LanternHeight, Drop / LanternHeight, 0.78f));
            }

            _glow = MobileKit.ShaderMaterial("XrMusicViz/HelixGlow");
            if (_glow != null)
            {
                _glowMesh = BuildGlow();
                MobileKit.AddMesh(_helix, "Helix Light", _glowMesh, _glow);
                _glow.SetVector(LookId, new Vector4(0.9f, 0.72f, 0f, 0f));
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_helix == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _time += dt;
            _thump = Mathf.Max(0f, _thump - dt / 0.25f);
            bool silent = features.Silent;

            // The coil turns so that its curves seem to rise, the way the pulses go.
            _phase = Mathf.Repeat(_phase + dt * (silent ? 5f : 7f + 11f * features.Energy) * Mathf.Deg2Rad, MobileKit.Turn);
            _swell = MobileKit.Follow(_swell, silent ? 0f : features.Mid * 0.5f + features.MidHit * 0.9f, dt, 0.06f, 0.35f);

            if (features.Beat && !silent) Launch(0.55f + 0.45f * features.BeatStrength);
            else if (features.MidBeat && !silent && _time - _lastLaunch > 0.9f) Launch(0.35f);
            if (silent)
            {
                _idle += dt;
                if (_idle > 3f)
                {
                    _idle = 0f;
                    Launch(0.35f);
                }
            }

            if (features.MidBeat && !silent)
            {
                // The two strands' lanterns swing against each other, about 20 degrees at most.
                for (int k = 0; k < Lanterns; k++) _lanterns[k].SideSpeed += (_lanterns[k].Strand == 0 ? 1f : -1f) * 3f;
            }

            for (int i = 0; i < Pulses; i++)
            {
                float age = _time - _pulses[i].At;
                _pulseData[i] = age <= Climb * 1.3f
                    ? new Vector4(Head(age), _pulses[i].Strength, 0f, 0f)
                    : new Vector4(-1f, 0f, 0f, 0f);
            }

            UpdateRungs(features, dt, silent);
            UpdateLanterns(features, palette, dt, silent);
            SpawnSparks(features, palette, dt, silent);
            StepSparks(dt);

            if (_paper != null)
            {
                _paper.SetVectorArray(LanternId, _lantern);
                _paper.SetVectorArray(DownId, _down);
                _paper.SetVectorArray(TintId, _tint);
            }

            if (_glow != null)
            {
                for (int strand = 0; strand < 2; strand++)
                {
                    for (int s = 0; s <= 8; s++) _strand[strand * 9 + s] = MobileKit.Linear(StrandColor(palette, s / 8f, strand), 1f);
                }

                _glow.SetVector(CoilId, new Vector4(_phase, _swell, 0.62f + 0.2f * features.Loudness, _thump));
                _glow.SetVector(MusicId, new Vector4(features.Treble, _time, 0f, 0f));
                _glow.SetVectorArray(StrandId, _strand);
                _glow.SetVectorArray(RungId, _rungData);
                _glow.SetVectorArray(HaloId, _halo);
                _glow.SetVectorArray(PulseId, _pulseData);
                _glow.SetVectorArray(SparkId, _sparkAt);
                _glow.SetVectorArray(SparkTintId, _sparkTint);
            }
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_paperMesh);
            CreatureDraw.DestroyOwned(_glowMesh);
            CreatureDraw.DestroyOwned(_paper);
            CreatureDraw.DestroyOwned(_glow);
            _paperMesh = _glowMesh = null;
            _paper = _glow = null;
            _helix = null;
        }

        // The same formula as Coil in XrHelixGlow.shader.
        Vector3 At(float h, int strand)
        {
            float angle = h * Turns * MobileKit.Turn - _phase + strand * Mathf.PI;
            float radius = Radius * (0.82f + 0.18f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(h))) * (1f + SwellGain * _swell);
            return new Vector3(Mathf.Sin(angle) * radius, (h - 0.5f) * Height, Mathf.Cos(angle) * radius);
        }

        // Each strand keeps its own end of the palette, meeting in the middle at the top.
        static Color StrandColor(Palette palette, float h, int strand)
        {
            return MobileKit.Tone(palette, strand == 0 ? Mathf.Lerp(0.06f, 0.5f, h) : Mathf.Lerp(0.98f, 0.56f, h));
        }

        void Launch(float strength)
        {
            if (_time - _lastLaunch < LaunchGap) return;
            _lastLaunch = _time;
            _thump = strength;
            _pulses[_pulseNext] = new Pulse { At = _time, Strength = strength };
            _pulseNext = (_pulseNext + 1) % Pulses;
        }

        static float Head(float age) => age / Climb * 1.2f - 0.1f;

        // A sharp front with a short tail, about 30 cm of strand (the same as PulseAt in the shader).
        float PulseAt(float h)
        {
            float sum = 0f;
            for (int i = 0; i < Pulses; i++)
            {
                float age = _time - _pulses[i].At;
                if (age > Climb * 1.3f) continue;
                float d = h - Head(age);
                sum += _pulses[i].Strength * MobileKit.Bell(d, d > 0f ? 0.03f : 0.11f);
            }

            return sum;
        }

        // Each rung is two bars growing out of the strands toward the middle: as far as the band's level reaches,
        // and closed by a passing pulse.
        void UpdateRungs(AudioFeatures features, float dt, bool silent)
        {
            for (int k = 0; k < Rungs; k++)
            {
                float h = (k + 0.5f) / Rungs;
                float level = silent
                    ? 0.3f + 0.24f * Mathf.Sin(_time * 1.3f - k * 0.45f)
                    : MobileKit.Heard(features, k / (float)Rungs, (k + 1f) / Rungs);
                _rung[k] = MobileKit.Follow(_rung[k], level, dt, 0.05f, 0.20f);   // about 3 Hz or slower, never a flicker
                float pulse = PulseAt(h);
                float reach = Mathf.Clamp01(0.10f + 1.15f * _rung[k] + 0.5f * pulse);
                _rungData[k] = new Vector4(_rung[k], reach, pulse, 0f);
            }
        }

        void UpdateLanterns(AudioFeatures features, Palette palette, float dt, bool silent)
        {
            for (int k = 0; k < Lanterns; k++)
            {
                ref Lantern lantern = ref _lanterns[k];

                // A passing pulse flares the lantern and knocks it outward.
                float flash = lantern.Flash * Mathf.Exp(-dt / 0.22f);
                for (int i = 0; i < Pulses; i++)
                {
                    float age = _time - _pulses[i].At;
                    if (age > Climb * 1.3f || Head(age) < lantern.H || Head(age - dt) >= lantern.H) continue;
                    lantern.OutSpeed += 3f * _pulses[i].Strength;   // swings out about 14 degrees at full strength
                    flash = Mathf.Max(flash, _pulses[i].Strength);
                }

                lantern.Flash = flash;
                MobileKit.Spring(ref lantern.Out, ref lantern.OutSpeed, 1.6f, 0.12f, dt);
                MobileKit.Spring(ref lantern.Side, ref lantern.SideSpeed, 1.5f, 0.12f, dt);
                lantern.Out = Mathf.Clamp(lantern.Out, -0.35f, 0.35f);
                lantern.Side = Mathf.Clamp(lantern.Side, -0.35f, 0.35f);

                Vector3 hook = At(lantern.H, lantern.Strand);
                var outward = new Vector3(hook.x, 0f, hook.z).normalized;
                var onward = new Vector3(outward.z, 0f, -outward.x);
                float idle = 0.05f * Mathf.Sin(_time * 1.2f + k * 1.7f);
                Vector3 down = (Vector3.down + outward * lantern.Out + onward * (lantern.Side + idle)).normalized;
                Vector3 centre = hook + down * Drop;

                // Each lantern burns with the band at its height.
                float level = _rung[Mathf.Clamp((int)(lantern.H * Rungs), 0, Rungs - 1)];
                float breathe = silent ? 0.1f * Mathf.Sin(_time * 1.1f + k * 0.8f) : 0f;
                float glow = 0.62f + 1.0f * level + 0.25f * _thump + 0.5f * flash + breathe;
                Color color = StrandColor(palette, lantern.H, lantern.Strand);

                _lantern[k] = new Vector4(centre.x, centre.y, centre.z, flash);
                _down[k] = new Vector4(down.x, down.y, down.z, glow);
                _tint[k] = MobileKit.Linear(color, 1f);
                _halo[k] = new Vector4(centre.x, centre.y, centre.z, 0.3f + 0.5f * level + 0.7f * flash);
            }
        }

        void SpawnSparks(AudioFeatures features, Palette palette, float dt, bool silent)
        {
            _sparkClock += dt * (silent ? 3f : 3f + 26f * features.Treble);
            if (features.TrebleBeat && !silent && _time - _lastSpark >= LaunchGap)
            {
                _lastSpark = _time;
                _sparkClock += 14f;
            }

            while (_sparkClock >= 1f)
            {
                _sparkClock -= 1f;
                float h = _random.Range(0.2f, 1f);
                int strand = _random.Index(2);
                Vector3 at = At(h, strand);
                var drift = new Vector3(_random.Range(-0.08f, 0.08f), _random.Range(0.02f, 0.16f), _random.Range(-0.08f, 0.08f));
                ref Spark spark = ref _motes[_nextSpark];
                _nextSpark = (_nextSpark + 1) % Sparks;
                spark.At = at;
                spark.Velocity = drift + new Vector3(at.x, 0f, at.z) * _random.Range(0f, 0.25f);
                spark.Tint = MobileKit.Linear(MobileKit.Pale(StrandColor(palette, h, strand), 0.45f), 1f);
                spark.Size = _random.Range(0.04f, 0.07f);
                spark.Life = _random.Range(0.8f, 1.5f);
                spark.Age = 0f;
            }
        }

        void StepSparks(float dt)
        {
            float keep = Mathf.Exp(-0.6f * dt);
            for (int i = 0; i < Sparks; i++)
            {
                ref Spark spark = ref _motes[i];
                if (spark.Age >= spark.Life)
                {
                    _sparkAt[i] = Vector4.zero;
                    continue;
                }

                spark.Age += dt;
                spark.Velocity.x *= keep;
                spark.Velocity.y = spark.Velocity.y * keep + 0.12f * dt;
                spark.Velocity.z *= keep;
                spark.At += spark.Velocity * dt;
                float k = Mathf.Clamp01(spark.Age / spark.Life);
                _sparkAt[i] = new Vector4(spark.At.x, spark.At.y, spark.At.z, spark.Size * (1f - 0.35f * k));
                Vector4 tint = spark.Tint;
                tint.w = 0.9f * Mathf.Min(1f, k * 8f) * (1f - k * k);
                _sparkTint[i] = tint;
            }
        }

        // The light in one mesh, in the order it is drawn (the dimmest first). The shader places everything from
        // the arrays; what is stored here is a kind, an index and a width.
        static Mesh BuildGlow()
        {
            var mesh = new HangingLightMesh();

            for (int strand = 0; strand < 2; strand++)
            {
                for (int p = 0; p < Points - 1; p++)
                {
                    mesh.Strip(KindAura, strand, Vector3.zero, Vector3.zero, Vector3.zero, p / (Points - 1f), (p + 1) / (Points - 1f), 0f, 0f, 0.05f);
                }
            }

            for (int strand = 0; strand < 2; strand++)
            {
                for (int p = 0; p < Points - 1; p++)
                {
                    mesh.Strip(KindStrand, strand, Vector3.zero, Vector3.zero, Vector3.zero, p / (Points - 1f), (p + 1) / (Points - 1f), 0f, 0f, 0.015f);
                }
            }

            for (int half = 0; half < Rungs * 2; half++) mesh.Strip(KindRung, half, Vector3.zero, Vector3.zero, Vector3.zero, 0f, 1f, 0f, 0f, 0.0105f);
            for (int k = 0; k < Lanterns; k++) mesh.Sprite(KindBloom, k, Vector3.zero);
            for (int half = 0; half < Rungs * 2; half++) mesh.Sprite(KindTip, half, Vector3.zero);
            for (int i = 0; i < Pulses * 2; i++) mesh.Sprite(KindPulse, i, Vector3.zero);
            for (int i = 0; i < Sparks; i++) mesh.Sprite(KindSpark, i, Vector3.zero);

            return mesh.Build("Helix Light", new Bounds(new Vector3(0f, -0.05f, 0f), new Vector3(1.5f, 2.2f, 1.5f)));
        }

        // Sixteen lanterns in one mesh. Vertex data: position in lantern units (1 wide, 1 tall, centre at the
        // origin), uv0 = (lantern, height up the paper, part 0 paper / 1 cap / 2 cord / 3 tassel, turn).
        static Mesh BuildLanterns()
        {
            const int Segments = 16;
            const int PaperRows = 9;
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var data = new List<Vector4>();
            var triangles = new List<int>();

            for (int k = 0; k < Lanterns; k++)
            {
                // The paper: a barrel between two small wooden caps.
                var paper = new Vector2[PaperRows];
                for (int r = 0; r < PaperRows; r++)
                {
                    float v = r / (float)(PaperRows - 1);
                    paper[r] = new Vector2(0.22f + 0.28f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * v)), 0.6f), -0.41f + 0.82f * v);
                }

                Lathe(paper, Segments, k, 0f, positions, normals, data, triangles);
                Lathe(new[] { new Vector2(0f, -0.5f), new Vector2(0.19f, -0.5f), new Vector2(0.23f, -0.41f) },
                    Segments, k, 1f, positions, normals, data, triangles);
                Lathe(new[] { new Vector2(0.23f, 0.41f), new Vector2(0.19f, 0.5f), new Vector2(0f, 0.5f) },
                    Segments, k, 1f, positions, normals, data, triangles);

                // The cord up to the strand (its top is moved there by the shader) and a tassel below.
                for (int c = 0; c < 2; c++)
                {
                    Vector3 side = c == 0 ? Vector3.right : Vector3.forward;
                    Strip(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1f, 0f), side * 0.012f, k, 2f,
                        positions, normals, data, triangles);
                }

                for (int t = 0; t < 7; t++)
                {
                    float angle = t / 7f * MobileKit.Turn;
                    var out3 = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    var side = new Vector3(out3.z, 0f, -out3.x);
                    Strip(new Vector3(0f, -0.5f, 0f), new Vector3(out3.x * 0.16f, -0.84f, out3.z * 0.16f), side * 0.014f, k, 3f,
                        positions, normals, data, triangles);
                }
            }

            var mesh = new Mesh { name = "Paper Lanterns", indexFormat = IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, data);
            mesh.SetTriangles(triangles, 0);
            // The wider coil with a swell puts the outermost lantern about 0.72 m from the axis.
            mesh.bounds = new Bounds(new Vector3(0f, -0.08f, 0f), new Vector3(1.5f, 2.1f, 1.5f));
            return mesh;
        }

        // Spins a profile of (radius, height) points round the lantern's axis.
        static void Lathe(Vector2[] profile, int segments, int lantern, float part,
            List<Vector3> positions, List<Vector3> normals, List<Vector4> data, List<int> triangles)
        {
            int first = positions.Count;
            int rows = profile.Length;
            for (int r = 0; r < rows; r++)
            {
                Vector2 slope = profile[Mathf.Min(rows - 1, r + 1)] - profile[Mathf.Max(0, r - 1)];
                var outward = new Vector2(slope.y, -slope.x).normalized;
                for (int s = 0; s <= segments; s++)
                {
                    float turn = s / (float)segments;
                    float sin = Mathf.Sin(turn * MobileKit.Turn);
                    float cos = Mathf.Cos(turn * MobileKit.Turn);
                    positions.Add(new Vector3(sin * profile[r].x, profile[r].y, cos * profile[r].x));
                    normals.Add(new Vector3(sin * outward.x, outward.y, cos * outward.x));
                    data.Add(new Vector4(lantern, r / (float)(rows - 1), part, turn));
                }
            }

            for (int r = 0; r < rows - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = first + r * (segments + 1) + s;
                    int b = a + segments + 1;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
            }
        }

        static void Strip(Vector3 from, Vector3 to, Vector3 halfWidth, int lantern, float part,
            List<Vector3> positions, List<Vector3> normals, List<Vector4> data, List<int> triangles)
        {
            int first = positions.Count;
            Vector3 normal = Vector3.Cross(to - from, halfWidth).normalized;
            for (int c = 0; c < 4; c++)
            {
                positions.Add((c < 2 ? from : to) + ((c & 1) == 0 ? -halfWidth : halfWidth));
                normals.Add(normal);
                data.Add(new Vector4(lantern, c < 2 ? 0f : 1f, part, 0f));
            }

            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 1);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }
    }
}
