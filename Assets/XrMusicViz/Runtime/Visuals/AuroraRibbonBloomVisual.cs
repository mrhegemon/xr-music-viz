using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A flower of aurora: fourteen veils of light rise from a glowing heart, curl outward and sway. The eight
    /// outer veils carry the low half of the spectrum and the six inner ones the high half, mirrored left and
    /// right. The bloom opens as the music builds; each kick flashes the heart and sends a pulse of light out
    /// along every veil, mids stir the sway and treble sets the rays shimmering. One static mesh shaped by
    /// XrMusicViz/AuroraRibbonBloom: one draw call.
    /// </summary>
    public sealed class AuroraRibbonBloomVisual : VisualBase
    {
        const int Outer = 8;
        const int Inner = 6;
        const int Ribbons = Outer + Inner;
        const int Along = 61;
        const int Across = 6;
        const int Motes = 168; // a dozen on each ribbon
        const int Pulses = 4;
        const int Stops = 8;
        const float HeartY = -0.3f;
        const float PulseSpeed = 1.45f; // ribbon lengths per second

        static readonly int ShapeId = Shader.PropertyToID("_AbShape");
        static readonly int MotionId = Shader.PropertyToID("_AbMotion");
        static readonly int PulseId = Shader.PropertyToID("_AbPulse");
        static readonly int RampId = Shader.PropertyToID("_AbRamp");
        static readonly int PhaseId = Shader.PropertyToID("_AbPhase");
        static readonly int ToneId = Shader.PropertyToID("_AbTone");
        static readonly int HeartId = Shader.PropertyToID("_AbHeart");

        readonly Vector4[] _shape = new Vector4[Ribbons];
        readonly Vector4[] _motion = new Vector4[Ribbons];
        readonly Vector4[] _pulse = new Vector4[Pulses];
        readonly Vector4[] _ramp = new Vector4[Stops];
        readonly float[] _level = new float[Ribbons];
        readonly float[] _pulseAt = new float[Pulses];
        readonly float[] _pulsePower = new float[Pulses];

        Mesh _mesh;
        Material _material;
        float _time, _spin, _energy, _bass, _mid, _treble, _open, _swayClock, _rippleClock, _rayClock, _moteClock, _idleWait;

        public override string Name => "Aurora Ribbon Bloom";

        public override VisualFraming Framing => new VisualFraming(1.02f, -0.02f, -6f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _time = _spin = _energy = _bass = _mid = _treble = _swayClock = _rippleClock = _rayClock = _moteClock = 0f;
            _open = 0.45f;
            _idleWait = 0.6f;
            System.Array.Clear(_level, 0, Ribbons);
            System.Array.Clear(_pulsePower, 0, Pulses);
            System.Array.Clear(_pulseAt, 0, Pulses);

            Shader shader = Shader.Find("XrMusicViz/AuroraRibbonBloom");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/AuroraRibbonBloom is missing.");
                return;
            }

            _material = new Material(shader) { name = "Aurora Ribbon Bloom" };
            _mesh = BuildMesh();
            var go = new GameObject("Aurora Bloom");
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;
            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _energy = WaveNeonTint.Follow(_energy, silent ? 0f : features.Energy, dt, 0.6f, 1.2f);
            _bass = WaveNeonTint.Follow(_bass, silent ? 0f : features.Bass, dt, 0.05f, 0.3f);
            _mid = WaveNeonTint.Follow(_mid, silent ? 0f : features.Mid, dt, 0.08f, 0.35f);
            _treble = WaveNeonTint.Follow(_treble, silent ? 0f : features.Treble, dt, 0.05f, 0.25f);

            // The bloom breathes on its own in silence and opens as the music builds.
            float open = silent ? 0.42f + 0.16f * Mathf.Sin(_time * 0.5f) : Mathf.Clamp01(0.22f + 0.55f * _energy + 0.35f * _bass);
            _open = WaveNeonTint.Follow(_open, open, dt, 0.45f, 0.9f);

            // Slow turn (8 degrees a second at most); the clocks wrap where every use of them repeats.
            _spin = Mathf.Repeat(_spin + dt * (3f + 5f * Mathf.Clamp01(_energy)) * Mathf.Deg2Rad, Mathf.PI * 2f);
            _swayClock = Mathf.Repeat(_swayClock + dt * (1.1f + 2.2f * _mid), Mathf.PI * 40f);
            _rippleClock = Mathf.Repeat(_rippleClock + dt * (1.7f + 3f * _mid + 2f * midHit), Mathf.PI * 2f);
            _rayClock = Mathf.Repeat(_rayClock + dt * (0.8f + 2f * _treble), Mathf.PI * 20f);
            _moteClock += dt * (0.1f + 0.3f * _treble);

            ShapeRibbons(features, silent, bassHit, midHit, dt);
            MovePulses(features, silent, dt);
            for (int i = 0; i < Stops; i++)
            {
                _ramp[i] = CreatureDraw.ToVertex(WaveNeonTint.Lift(palette.Sample(i / (float)(Stops - 1))));
            }

            _material.SetVectorArray(ShapeId, _shape);
            _material.SetVectorArray(MotionId, _motion);
            _material.SetVectorArray(PulseId, _pulse);
            _material.SetVectorArray(RampId, _ramp);
            _material.SetVector(PhaseId, new Vector4(_swayClock, _rippleClock, _rayClock, _moteClock));
            _material.SetVector(ToneId, new Vector4(bassHit, midHit, trebleHit, _treble));
            _material.SetVector(HeartId, new Vector4(HeartY, 0.92f + 0.16f * Mathf.Clamp01(_energy), 0f, 0f));
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        void ShapeRibbons(AudioFeatures features, bool silent, float bassHit, float midHit, float dt)
        {
            for (int i = 0; i < Ribbons; i++)
            {
                bool outer = i < Outer;
                int j = outer ? i : i - Outer;
                // Outer veils sit between the cardinal directions, inner ones start at the front.
                float turn = (j + (outer ? 0.5f : 0f)) / (outer ? Outer : Inner) * Mathf.PI * 2f;
                // 0 at the front, 1 at the back, the same on the left and the right.
                float mirrored = turn <= Mathf.PI ? turn / Mathf.PI : 2f - turn / Mathf.PI;

                float target;
                if (silent)
                {
                    target = 0.26f + 0.12f * Mathf.Sin(_time * 0.9f + i * 1.3f);
                }
                else
                {
                    float from = outer ? 0.4f * mirrored : 0.46f + 0.44f * mirrored;
                    float band = VisualUtil.BandRange(features, from, from + 0.1f);
                    if (!outer) band = Mathf.Clamp01(band * (1f + 0.9f * mirrored));
                    target = Mathf.Clamp01(0.8f * band + 0.25f * (outer ? bassHit : midHit));
                }

                _level[i] = WaveNeonTint.Follow(_level[i], target, dt, 0.04f, 0.3f);
                float level = _level[i];
                float variation = Mathf.Sin(i * 2.4f);

                float lean = outer
                    ? Mathf.Lerp(0.32f, 0.72f, _open) + 0.1f * bassHit + 0.05f * variation
                    : Mathf.Lerp(0.1f, 0.36f, _open) + 0.04f * variation;
                float bend = outer ? 1.46f + 0.14f * variation : 0.82f + 0.2f * variation;
                float length = outer ? 0.86f + 0.3f * level : 0.8f + 0.32f * level;
                float sway = 0.025f + 0.065f * _mid + 0.035f * midHit + 0.02f * level;
                float twist = 0.7f * variation;
                float width = (outer ? 0.28f : 0.2f) * (0.85f + 0.35f * level);

                _shape[i] = new Vector4(turn + _spin, lean, bend, length);
                _motion[i] = new Vector4(sway, twist, level, width);
            }
        }

        // Each kick sends a band of light from the heart to every tip.
        void MovePulses(AudioFeatures features, bool silent, float dt)
        {
            if (!silent)
            {
                _idleWait = 1.5f;
                if (features.Beat) Send(0.65f + 0.35f * Mathf.Clamp01(features.BeatStrength));
            }
            else
            {
                _idleWait -= dt;
                if (_idleWait <= 0f)
                {
                    Send(0.4f);
                    _idleWait = 3.5f;
                }
            }

            for (int n = 0; n < Pulses; n++)
            {
                if (_pulsePower[n] > 0f)
                {
                    _pulseAt[n] += dt * PulseSpeed;
                    if (_pulseAt[n] > 1.15f) _pulsePower[n] = 0f;
                }

                _pulse[n] = new Vector4(_pulseAt[n], _pulsePower[n], 0f, 0f);
            }
        }

        void Send(float power)
        {
            int slot = 0;
            for (int n = 0; n < Pulses; n++)
            {
                if (_pulsePower[n] <= 0f)
                {
                    slot = n;
                    break;
                }

                if (_pulseAt[n] > _pulseAt[slot]) slot = n;
            }

            _pulsePower[slot] = power;
            _pulseAt[slot] = 0f;
        }

        static Mesh BuildMesh()
        {
            int sprites = Motes + 2;
            int count = Ribbons * Along * Across + sprites * 4;
            int quads = Ribbons * (Along - 1) * (Across - 1) + sprites;
            var positions = new Vector3[count];
            var data = new Vector4[count];
            var extra = new Vector4[count];
            var triangles = new int[quads * 6];
            int v = 0;
            int t = 0;

            var random = new System.Random(17);
            for (int i = 0; i < Ribbons; i++)
            {
                float seed = (float)random.NextDouble();
                for (int a = 0; a < Along; a++)
                {
                    float s = a / (float)(Along - 1);
                    for (int c = 0; c < Across; c++, v++)
                    {
                        positions[v] = new Vector3(s, c / (float)(Across - 1) * 2f - 1f, i);
                        data[v] = new Vector4(0f, 0f, 0f, seed);
                        if (a == 0 || c == 0) continue;
                        Quad(triangles, ref t, v - Across - 1, v - Across, v - 1, v);
                    }
                }
            }

            for (int m = 0; m < sprites; m++, v += 4)
            {
                bool heart = m >= Motes;
                int ribbon = heart ? 0 : m % Ribbons;
                float seed = heart ? m - Motes : (float)random.NextDouble();
                float speed = (float)random.NextDouble();
                float phase = (float)random.NextDouble();
                for (int c = 0; c < 4; c++)
                {
                    positions[v + c] = new Vector3(0f, 0f, ribbon);
                    data[v + c] = new Vector4(heart ? 2f : 1f, (c & 1) * 2 - 1, (c >> 1) * 2 - 1, seed);
                    extra[v + c] = new Vector4(speed, phase, 0f, 0f);
                }

                Quad(triangles, ref t, v, v + 1, v + 2, v + 3);
            }

            var mesh = new Mesh { name = "Aurora Bloom" };
            mesh.vertices = positions;
            mesh.SetUVs(0, data);
            mesh.SetUVs(1, extra);
            mesh.triangles = triangles;
            // The shader moves everything, so the mesh's own bounds mean nothing; this box holds all it can reach.
            // The longest veils on a loud passage, motes included, reach about 1.2 m out and from 0.9 m below the
            // origin to 1.05 m above it.
            mesh.bounds = new Bounds(new Vector3(0f, 0.07f, -0.03f), new Vector3(2.5f, 2f, 2.4f));
            return mesh;
        }

        static void Quad(int[] triangles, ref int t, int a, int b, int c, int d)
        {
            triangles[t++] = a;
            triangles[t++] = c;
            triangles[t++] = b;
            triangles[t++] = b;
            triangles[t++] = c;
            triangles[t++] = d;
        }
    }
}
