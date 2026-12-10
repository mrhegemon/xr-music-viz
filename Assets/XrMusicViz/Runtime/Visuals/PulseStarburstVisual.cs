using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A three-dimensional starburst: needles of light on every side of a hot core, bass around the equator and
    /// treble toward the poles. A kick springs the equator needles outward, throws a shock ring past the star that
    /// lights each needle as it crosses, and sheds sparks from the tips; snares and hats jab the middle and polar
    /// needles. Needles, rings and glint are one draw call (XrMusicViz/PulseStarburst), sparks a second.
    /// </summary>
    public sealed class PulseStarburstVisual : VisualBase
    {
        const int Rays = 150;
        const int Rings = 4;
        const int RingSegments = 72;
        const float Inner = 0.08f;
        const float RingLife = 0.62f;

        static readonly int SpinId = Shader.PropertyToID("_Spin");
        static readonly int BandId = Shader.PropertyToID("_Band");
        static readonly int JabId = Shader.PropertyToID("_Jab");
        static readonly int DriveId = Shader.PropertyToID("_Drive");
        static readonly int HitsId = Shader.PropertyToID("_Hits");
        static readonly int RingsId = Shader.PropertyToID("_Rings");
        static readonly int RampId = Shader.PropertyToID("_Ramp");

        readonly float[] _band = new float[48];
        readonly Vector4[] _ramp = new Vector4[OrbitalRamp.Size];
        readonly Vector4[] _rings = new Vector4[Rings];
        readonly float[] _ringAge = new float[Rings];
        readonly float[] _ringStrength = new float[Rings];
        readonly float[] _ringColor = new float[Rings];
        readonly Vector3[] _directions = new Vector3[Rays];

        Mesh _mesh;
        Material _material;
        CascadeStreaks _sparks;
        System.Random _random;
        float _clock;
        float _yaw;
        float _bass, _bassVelocity;
        float _mid, _midVelocity;
        float _treble, _trebleVelocity;
        int _nextRing;
        int _kicks;
        int _trebleCount;

        public override string Name => "Pulse Starburst";

        public override VisualFraming Framing => new VisualFraming(1.08f, 0f, 10f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _random = new System.Random(808);
            _clock = 0f;
            _yaw = 0f;
            _bass = _bassVelocity = 0f;
            _mid = _midVelocity = 0f;
            _treble = _trebleVelocity = 0f;
            _nextRing = 0;
            _kicks = 0;
            _trebleCount = 0;
            for (int k = 0; k < Rings; k++)
            {
                _ringAge[k] = RingLife;
                _ringStrength[k] = 0f;
                _ringColor[k] = 0f;
            }

            for (int i = 0; i < Rays; i++) _directions[i] = OrbitalRamp.Fibonacci(i, Rays);

            BuildMesh();
            _material = OrbitalRamp.Create("XrMusicViz/PulseStarburst", Context.BarMaterial);
            OrbitalRamp.Renderer("Starburst", Root, _mesh, _material);
            _sparks = new CascadeStreaks("Starburst Sparks", 700, Root, Context.BarMaterial,
                new Bounds(Vector3.zero, Vector3.one * 4f));
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _clock += dt;
            _yaw = Mathf.Repeat(_yaw + dt * (5f + 10f * features.Energy), 360f);
            Quaternion spin = Quaternion.Euler(-28f, 0f, 10f) * Quaternion.AngleAxis(_yaw, Vector3.up);

            OrbitalRamp.FillBands(_band, features.Bands);
            OrbitalRamp.Fill(_ramp, palette);

            if (features.Beat)
            {
                float strength = 0.55f + 0.45f * features.BeatStrength;
                _bassVelocity += 38f * strength;
                _kicks = (_kicks + 1) % 1000;
                _ringAge[_nextRing] = 0f;
                _ringStrength[_nextRing] = strength;
                _ringColor[_nextRing] = Mathf.Repeat(0.12f + _kicks * 0.31f, 1f);
                _nextRing = (_nextRing + 1) % Rings;
                ShedSparks(palette, spin, strength);
            }

            if (features.MidBeat) _midVelocity += 34f;
            if (features.TrebleBeat)
            {
                _trebleVelocity += 34f;
                _trebleCount = (_trebleCount + 1) % 1024;
                PolarSpray(palette, spin);
            }

            OrbitalRamp.Spring(ref _bass, ref _bassVelocity, 14f, 0.8f, dt);
            OrbitalRamp.Spring(ref _mid, ref _midVelocity, 17f, 0.8f, dt);
            OrbitalRamp.Spring(ref _treble, ref _trebleVelocity, 22f, 0.75f, dt);

            for (int k = 0; k < Rings; k++)
            {
                _ringAge[k] = Mathf.Min(RingLife, _ringAge[k] + dt);
                float t = _ringAge[k] / RingLife;
                float fade = Mathf.Pow(Mathf.Max(0f, 1f - t), 1.4f);
                float radius = 0.14f + 1.05f * (1f - Mathf.Pow(1f - t, 2.2f));
                float width = t < 1f ? 0.022f * (1f - 0.55f * t) : 0f;
                _rings[k] = new Vector4(radius, _ringStrength[k] * fade * 0.9f, width, _ringColor[k]);
            }

            _material.SetMatrix(SpinId, Matrix4x4.Rotate(spin));
            _material.SetFloatArray(BandId, _band);
            _material.SetVector(JabId, new Vector4(_bass, _mid, _treble, _clock));
            _material.SetVector(DriveId, new Vector4(features.Loudness, features.Energy, features.Bass, features.Treble));
            _material.SetVector(HitsId, new Vector4(features.BassHit, features.MidHit, features.TrebleHit, _trebleCount));
            _material.SetVectorArray(RingsId, _rings);
            _material.SetVectorArray(RampId, _ramp);
            _sparks.Flush(_clock);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _sparks?.Destroy();
            _sparks = null;
            _mesh = null;
            _material = null;
        }

        /// <summary>The shader's needle length, for launching sparks from the tips.</summary>
        float NeedleLength(Vector3 rest, float major)
        {
            float lat = Mathf.Abs(rest.y);
            float level = OrbitalRamp.BandAt(_band, lat * 0.96f);
            float bass = 1f - Smooth(0.22f, 0.42f, lat);
            float treble = Smooth(0.58f, 0.8f, lat);
            float mid = Mathf.Clamp01(1f - bass - treble);
            float jab = bass * _bass + mid * _mid + treble * _treble;
            float idle = 0.06f * (0.5f + 0.5f * Mathf.Sin(_clock * 1.6f + Vector3.Dot(rest, new Vector3(3.1f, 4.7f, 2.3f))));
            float len = 0.17f + idle + level * (0.56f + 0.14f * major) + major * 0.11f;
            return len * (1f + 0.32f * jab);
        }

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        void ShedSparks(Palette palette, Quaternion spin, float strength)
        {
            for (int i = 0; i < Rays; i += 3)
            {
                Vector3 rest = _directions[i];
                float length = NeedleLength(rest, 1f);
                Vector3 direction = spin * rest;
                Color color = OrbitalRamp.Sample(palette, 0.04f + 0.92f * Mathf.Abs(rest.y));
                float speed = (0.65f + 0.75f * Next()) * strength;
                _sparks.Spawn(direction * (Inner + length), direction * speed,
                    OrbitalRamp.Linear(Color.Lerp(color, Color.white, 0.55f)), OrbitalRamp.Linear(color),
                    0.0065f, 0.075f, _clock, 0.55f + 0.3f * Next(), 2.4f, 0f);
            }
        }

        void PolarSpray(Palette palette, Quaternion spin)
        {
            Color color = OrbitalRamp.Sample(palette, 0.96f);
            Vector4 hot = OrbitalRamp.Linear(Color.Lerp(color, Color.white, 0.65f));
            Vector4 cool = OrbitalRamp.Linear(color);
            for (int i = 0; i < 28; i++)
            {
                float pole = (i & 1) == 0 ? 1f : -1f;
                var rest = new Vector3((Next() - 0.5f) * 0.9f, pole, (Next() - 0.5f) * 0.9f);
                Vector3 direction = spin * rest.normalized;
                _sparks.Spawn(direction * (0.32f + 0.25f * Next()), direction * (0.5f + 0.7f * Next()), hot, cool,
                    0.0042f, 0.07f, _clock, 0.4f + 0.3f * Next(), 2f, 0f);
            }
        }

        float Next() => (float)_random.NextDouble();

        void BuildMesh()
        {
            const int RingVertices = (RingSegments + 1) * 2;
            int vertexCount = Rays * 8 + Rings * RingVertices + 4 * 4;
            var positions = new Vector3[vertexCount];
            var a = new Vector4[vertexCount];
            var b = new Vector4[vertexCount];
            var triangles = new int[(Rays * 2 + Rings * RingSegments + 4) * 6];
            int v = 0;
            int t = 0;

            for (int i = 0; i < Rays; i++)
            {
                Vector3 rest = _directions[i];
                float lat = Mathf.Abs(rest.y);
                float major = i % 3 == 0 ? 1f : 0f;
                float seed = OrbitalRamp.Hash(i, 21);
                float width = major > 0.5f ? 0.0155f : 0.0085f;
                float color = 0.04f + 0.92f * lat;
                for (int k = 0; k < 4; k++)
                {
                    // The needle: root and tip, one on each side.
                    positions[v + k] = rest;
                    a[v + k] = new Vector4(k < 2 ? 0f : 1f, (k & 1) == 0 ? -1f : 1f, 0f, seed);
                    b[v + k] = new Vector4(lat, major, width, color);
                    // The bud at its tip.
                    positions[v + 4 + k] = rest;
                    a[v + 4 + k] = new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? -1f : 1f, 1f, seed);
                    b[v + 4 + k] = new Vector4(lat, major, 0f, color);
                }

                t = Quad(triangles, t, v);
                t = Quad(triangles, t, v + 4);
                v += 8;
            }

            for (int r = 0; r < Rings; r++)
            {
                for (int s = 0; s <= RingSegments; s++)
                {
                    float angle = s / (float)RingSegments * Mathf.PI * 2f;
                    for (int edge = 0; edge < 2; edge++)
                    {
                        positions[v + s * 2 + edge] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), edge == 0 ? -1f : 1f);
                        a[v + s * 2 + edge] = new Vector4(0f, 0f, 2f, r);
                    }

                    if (s < RingSegments) t = Quad(triangles, t, v + s * 2);
                }

                v += RingVertices;
            }

            // Three core glows, then the glint.
            float[] sizes = { 0.2f, 0.5f, 1.15f, 1.05f };
            for (int g = 0; g < 4; g++)
            {
                for (int k = 0; k < 4; k++)
                {
                    a[v + k] = new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? -1f : 1f, g < 3 ? 3f : 4f, g);
                    b[v + k] = new Vector4(0f, 0f, sizes[g], 0f);
                }

                t = Quad(triangles, t, v);
                v += 4;
            }

            _mesh = new Mesh { name = "Starburst" };
            _mesh.vertices = positions;
            _mesh.SetUVs(0, a);
            _mesh.SetUVs(1, b);
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.8f);
        }

        // Two triangles for vertices v, v+1, v+2, v+3 laid out as a 2 x 2 grid.
        static int Quad(int[] triangles, int t, int v)
        {
            triangles[t] = v;
            triangles[t + 1] = v + 2;
            triangles[t + 2] = v + 1;
            triangles[t + 3] = v + 1;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
            return t + 6;
        }
    }
}
