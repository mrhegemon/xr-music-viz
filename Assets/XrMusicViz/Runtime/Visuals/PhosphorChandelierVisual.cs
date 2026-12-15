using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>A crystal fixture threaded with three-dimensional oscilloscope trails.</summary>
    public sealed class PhosphorChandelierVisual : VisualBase
    {
        const int Echoes = 6;
        const int WaveVectors = 6;
        const int Rings = 3;
        const int Segments = 120;
        const float EchoInterval = 0.058f;

        static readonly int WaveId = Shader.PropertyToID("_Wave");
        static readonly int MotionId = Shader.PropertyToID("_Motion");
        static readonly int ColourId = Shader.PropertyToID("_Palette");

        readonly CrystalDropChandelierVisual _fixture = new CrystalDropChandelierVisual();
        readonly Vector4[] _scope = new Vector4[Echoes * WaveVectors];
        readonly Vector4[] _history = new Vector4[Echoes * WaveVectors];
        readonly Vector4[] _motion = new Vector4[Echoes];
        readonly Vector4[] _motionHistory = new Vector4[Echoes];
        readonly Vector4[] _colours = new Vector4[4];

        Mesh _mesh;
        Material _material;
        Palette _palette;
        int _head;
        float _sinceSample, _phase, _open, _shimmer;
        bool _hasSample;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.PhosphorChandelier);
        public override VisualFraming Framing => new VisualFraming(1.37f, 0.16f, 15f, StagePlacement.Floating, 1.34f, 0.95f, 1.34f);

        protected override void OnBuild()
        {
            _head = 0;
            _sinceSample = _phase = _open = _shimmer = 0f;
            _hasSample = false;
            _palette = null;
            _fixture.Build(Root, Context);

            _material = MobileKit.ShaderMaterial("XrMusicViz/PhosphorChandelier");
            if (_material == null) return;

            _mesh = BuildTrails();
            MobileKit.AddMesh(Root, "Phosphor Trails", _mesh, _material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _fixture.Tick(features, palette, dt);
            if (_material == null) return;

            dt = Mathf.Clamp(dt, 0f, 0.05f);
            float energy = features.Silent ? 0f : features.Energy;
            float bass = features.Silent ? 0f : features.Bass * 0.6f + features.BassHit * 0.4f;
            float highs = features.Silent ? 0f : MobileKit.Heard(features, 0.65f, 1f);
            _open = MobileKit.Follow(_open, bass, dt, 0.095f, 0.45f);
            _shimmer = MobileKit.Follow(_shimmer, highs, dt, 0.16f, 0.35f);
            // A relative phase lets the recorded trails follow the actual speed through a change in energy.
            _phase += dt * (0.54f + 0.95f * energy);
            _motion[0] = new Vector4(_phase, _open, _shimmer, energy);
            ReadWaveform(features);

            if (!_hasSample)
            {
                // Fill the history at the opening pose, so the first frame has no stale echoes.
                for (int i = 0; i < Echoes; i++) Record(i);
                _hasSample = true;
            }

            _sinceSample += dt;
            if (_sinceSample >= EchoInterval)
            {
                _head = (_head + 1) % Echoes;
                _sinceSample -= EchoInterval;
                Record(_head);
            }

            float fraction = _sinceSample / EchoInterval;
            for (int age = 1; age < Echoes; age++)
            {
                int older = (_head + Echoes - age) % Echoes;
                int newer = (older + 1) % Echoes;
                _motion[age] = Vector4.LerpUnclamped(_motionHistory[older], _motionHistory[newer], fraction);

                for (int i = 0; i < WaveVectors; i++)
                {
                    _scope[age * WaveVectors + i] = Vector4.LerpUnclamped(
                        _history[older * WaveVectors + i], _history[newer * WaveVectors + i], fraction);
                }
            }

            if (!ReferenceEquals(_palette, palette))
            {
                _palette = palette;
                for (int i = 0; i < _colours.Length; i++)
                    _colours[i] = MobileKit.Linear(MobileKit.Tone(palette, i / 3f), 1f);
                _material.SetVectorArray(ColourId, _colours);
            }

            _material.SetVectorArray(WaveId, _scope);
            _material.SetVectorArray(MotionId, _motion);
        }

        void ReadWaveform(AudioFeatures features)
        {
            float[] waveform = features.Waveform;
            if (features.Silent || waveform.Length == 0)
            {
                System.Array.Clear(_scope, 0, WaveVectors);
                return;
            }

            int count = WaveVectors * 4;
            for (int i = 0; i < count; i++)
            {
                // Average a narrow section of the trace before reducing it to 24 points.
                int start = i * waveform.Length / count;
                int end = Mathf.Max(start + 1, (i + 1) * waveform.Length / count);
                float sum = 0f;
                for (int s = start; s < end; s++) sum += waveform[s];
                _scope[i / 4][i & 3] = sum / (end - start);
            }
        }

        void Record(int slot)
        {
            _motionHistory[slot] = _motion[0];
            System.Array.Copy(_scope, 0, _history, slot * WaveVectors, WaveVectors);
        }

        static Mesh BuildTrails()
        {
            int pointsPerStrip = (Segments + 1) * 2;
            var vertices = new Vector3[Echoes * Rings * pointsPerStrip];
            var coordinates = new Vector4[vertices.Length];
            var indices = new int[Echoes * Rings * Segments * 6];
            int index = 0;

            // Draw the oldest, dimmest trails first so the present trace sits over them.
            for (int age = Echoes - 1; age >= 0; age--)
            {
                for (int ring = 0; ring < Rings; ring++)
                {
                    int start = ((Echoes - 1 - age) * Rings + ring) * pointsPerStrip;
                    for (int point = 0; point <= Segments; point++)
                    {
                        int v = start + point * 2;
                        float turn = point / (float)Segments;
                        coordinates[v] = new Vector4(turn, 0f, ring, age);
                        coordinates[v + 1] = new Vector4(turn, 1f, ring, age);

                        if (point == Segments) break;
                        indices[index++] = v;
                        indices[index++] = v + 1;
                        indices[index++] = v + 2;
                        indices[index++] = v + 1;
                        indices[index++] = v + 3;
                        indices[index++] = v + 2;
                    }
                }
            }

            var mesh = new Mesh { name = "Phosphor Trails", vertices = vertices };
            mesh.SetUVs(0, coordinates);
            mesh.SetTriangles(indices, 0, false);
            // Vertices are placed in the shader. Bounds cover the loudest pose for either eye.
            mesh.bounds = new Bounds(new Vector3(0f, 0.15f, 0f), new Vector3(3f, 1.9f, 3f));
            mesh.UploadMeshData(true);
            return mesh;
        }

        protected override void OnTeardown()
        {
            _fixture.Teardown();
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
            _palette = null;
        }
    }
}
