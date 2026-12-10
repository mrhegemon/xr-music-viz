using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A glowing orb made of orbits: a shell of particles around a hot core, three inclined belts, a halo of treble
    /// dust and two comets. Bass lights the shell's equator and treble its poles; each belt carries its own slice of
    /// the spectrum as a ripple; a kick springs the orb open and sends a wave of light out through every layer.
    /// One draw call, animated on the GPU (XrMusicViz/OrbitalOrb).
    /// </summary>
    public sealed class OrbitalParticleOrbVisual : VisualBase
    {
        const int ShellCount = 760;
        const int BeltCount = 3;
        const int PerBelt = 330;
        const int SparkCount = 240;
        const int CometCount = 2;
        const int TailDots = 84;
        const int Glows = 3;
        const int Quads = ShellCount + BeltCount * PerBelt + SparkCount + CometCount * TailDots + Glows;

        static readonly float[] BeltRadius = { 0.53f, 0.65f, 0.77f };
        static readonly float[] BeltColor = { 0.12f, 0.5f, 0.9f };
        static readonly float[] BeltLow = { 0.06f, 0.28f, 0.52f };
        static readonly float[] BeltHigh = { 0.46f, 0.72f, 0.98f };
        static readonly float[] BeltDirection = { 1f, -1f, 1f };
        static readonly float[] BeltRate = { 1f, 0.8f, 0.62f };
        static readonly Vector3[] BeltTilt = { new Vector3(-24f, 0f, 36f), new Vector3(-20f, 0f, -42f), new Vector3(-34f, 0f, -3f) };
        static readonly float[] CometRadius = { 0.6f, 0.84f };
        static readonly float[] CometColor = { 0.72f, 0.22f };
        static readonly Vector3[] CometTilt = { new Vector3(52f, 40f, -24f), new Vector3(-66f, -25f, 22f) };

        static readonly int ShellId = Shader.PropertyToID("_Shell");
        static readonly int BeltUId = Shader.PropertyToID("_BeltU");
        static readonly int BeltVId = Shader.PropertyToID("_BeltV");
        static readonly int CometUId = Shader.PropertyToID("_CometU");
        static readonly int CometVId = Shader.PropertyToID("_CometV");
        static readonly int AnglesId = Shader.PropertyToID("_Angles");
        static readonly int CometsId = Shader.PropertyToID("_Comets");
        static readonly int BandId = Shader.PropertyToID("_Band");
        static readonly int WavesId = Shader.PropertyToID("_Waves");
        static readonly int DriveId = Shader.PropertyToID("_Drive");
        static readonly int HitsId = Shader.PropertyToID("_Hits");
        static readonly int RampId = Shader.PropertyToID("_Ramp");

        readonly float[] _band = new float[48];
        readonly Vector4[] _ramp = new Vector4[OrbitalRamp.Size];
        readonly Vector4[] _beltU = new Vector4[BeltCount];
        readonly Vector4[] _beltV = new Vector4[BeltCount];
        readonly Vector4[] _cometU = new Vector4[CometCount];
        readonly Vector4[] _cometV = new Vector4[CometCount];
        readonly Vector4[] _waves = new Vector4[4];
        readonly float[] _waveRadius = new float[4];
        readonly float[] _waveStrength = new float[4];
        readonly float[] _beltAngle = new float[BeltCount];
        readonly float[] _cometAngle = new float[CometCount];

        Mesh _mesh;
        Material _material;
        float _clock;
        float _shellYaw;
        float _precess;
        float _spring;
        float _springVelocity;
        float _cometBoost;
        int _nextWave;
        int _trebleCount;

        public override string Name => "Orbital Particle Orb";

        public override VisualFraming Framing => new VisualFraming(1.0f, 0f, 10f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _clock = 0f;
            _shellYaw = 0f;
            _precess = 0f;
            _spring = 0f;
            _springVelocity = 0f;
            _cometBoost = 0f;
            _nextWave = 0;
            _trebleCount = 0;
            for (int k = 0; k < 4; k++)
            {
                _waveRadius[k] = 9f;
                _waveStrength[k] = 0f;
            }

            for (int k = 0; k < BeltCount; k++) _beltAngle[k] = k * 2.1f;
            _cometAngle[0] = 0f;
            _cometAngle[1] = 2.6f;

            BuildMesh();
            _material = OrbitalRamp.Create("XrMusicViz/OrbitalOrb", Context.BarMaterial);
            OrbitalRamp.Renderer("Orb", Root, _mesh, _material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _clock += dt;
            float energy = features.Energy;

            if (features.Beat)
            {
                float strength = 0.55f + 0.45f * features.BeatStrength;
                _springVelocity += 34f * strength;
                _waveRadius[_nextWave] = 0.1f;
                _waveStrength[_nextWave] = strength;
                _nextWave = (_nextWave + 1) % 4;
                _cometBoost = 1f;
            }

            if (features.TrebleBeat) _trebleCount = (_trebleCount + 1) % 1024;

            OrbitalRamp.Spring(ref _spring, ref _springVelocity, 13f, 0.85f, dt);
            _cometBoost *= Mathf.Exp(-3f * dt);
            for (int k = 0; k < 4; k++)
            {
                _waveRadius[k] = Mathf.Min(9f, _waveRadius[k] + 1.7f * dt);
                _waveStrength[k] *= Mathf.Exp(-1.8f * dt);
                _waves[k] = new Vector4(_waveRadius[k], _waveStrength[k], 0f, 0f);
            }

            _shellYaw = Mathf.Repeat(_shellYaw + dt * (6f + 11f * energy), 360f);
            _precess = Mathf.Repeat(_precess + dt * (2.5f + 4f * energy), 360f);

            const float Turn = Mathf.PI * 2f;
            float beltSpeed = 0.22f + 0.6f * energy + 0.8f * features.MidHit;
            for (int k = 0; k < BeltCount; k++)
            {
                _beltAngle[k] = Mathf.Repeat(_beltAngle[k] + dt * BeltDirection[k] * BeltRate[k] * beltSpeed, Turn);
                Quaternion q = Quaternion.AngleAxis(_precess * BeltDirection[k], Vector3.up) * Quaternion.Euler(BeltTilt[k]);
                _beltU[k] = q * Vector3.right;
                _beltV[k] = q * Vector3.forward;
            }

            float cometSpeed = 0.75f + 0.9f * energy + 2.2f * _cometBoost;
            for (int c = 0; c < CometCount; c++)
            {
                _cometAngle[c] = Mathf.Repeat(_cometAngle[c] + dt * cometSpeed * (c == 0 ? 1f : 0.7f), Turn);
                Quaternion q = Quaternion.AngleAxis(_precess * (c == 0 ? -1f : 1f), Vector3.up) * Quaternion.Euler(CometTilt[c]);
                _cometU[c] = q * Vector3.right;
                _cometV[c] = q * (c == 0 ? Vector3.forward : Vector3.back); // the second one runs the other way
            }

            OrbitalRamp.FillBands(_band, features.Bands);
            OrbitalRamp.Fill(_ramp, palette);

            Quaternion shell = Quaternion.Euler(-22f, 0f, 14f) * Quaternion.AngleAxis(_shellYaw, Vector3.up);
            _material.SetMatrix(ShellId, Matrix4x4.Rotate(shell));
            _material.SetVectorArray(BeltUId, _beltU);
            _material.SetVectorArray(BeltVId, _beltV);
            _material.SetVectorArray(CometUId, _cometU);
            _material.SetVectorArray(CometVId, _cometV);
            _material.SetVector(AnglesId, new Vector4(_beltAngle[0], _beltAngle[1], _beltAngle[2], _clock));
            _material.SetVector(CometsId, new Vector4(_cometAngle[0], _cometAngle[1], 0f, 0f));
            _material.SetFloatArray(BandId, _band);
            _material.SetVectorArray(WavesId, _waves);
            _material.SetVector(DriveId, new Vector4(_spring, features.Bass, features.Loudness, features.Treble));
            _material.SetVector(HitsId, new Vector4(features.BassHit, features.MidHit, features.TrebleHit, _trebleCount));
            _material.SetVectorArray(RampId, _ramp);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        void BuildMesh()
        {
            var positions = new Vector3[Quads * 4];
            var a = new Vector4[Quads * 4];
            var b = new Vector4[Quads * 4];
            var c = new Vector4[Quads * 4];
            int q = 0;

            for (int i = 0; i < ShellCount; i++)
            {
                float radius = 0.36f + (OrbitalRamp.Hash(i, 1) - 0.5f) * 0.024f;
                float size = 0.026f * (0.75f + 0.5f * OrbitalRamp.Hash(i, 2));
                Quad(positions, a, b, c, q++, OrbitalRamp.Fibonacci(i, ShellCount), 0f, 0, radius, 0f, size,
                    OrbitalRamp.Hash(i, 3), Vector4.zero);
            }

            for (int k = 0; k < BeltCount; k++)
            {
                for (int i = 0; i < PerBelt; i++)
                {
                    int n = k * PerBelt + i;
                    float phase = (i + OrbitalRamp.Hash(n, 4) * 0.9f) / PerBelt * Mathf.PI * 2f;
                    var jitter = new Vector3((OrbitalRamp.Hash(n, 5) + OrbitalRamp.Hash(n, 6) - 1f) * 0.026f,
                        (OrbitalRamp.Hash(n, 7) + OrbitalRamp.Hash(n, 8) - 1f) * 0.013f, 0f);
                    float size = 0.026f * (0.65f + 0.7f * OrbitalRamp.Hash(n, 9));
                    Quad(positions, a, b, c, q++, jitter, 1f, k, BeltRadius[k], phase, size, OrbitalRamp.Hash(n, 10),
                        new Vector4(BeltColor[k], 0f, BeltLow[k], BeltHigh[k]));
                }
            }

            for (int i = 0; i < SparkCount; i++)
            {
                float radius = 0.86f + 0.17f * OrbitalRamp.Hash(i, 11);
                float size = 0.021f * (0.7f + 0.7f * OrbitalRamp.Hash(i, 12));
                Quad(positions, a, b, c, q++, OrbitalRamp.Fibonacci(i, SparkCount), 2f, 0, radius, 0f, size,
                    OrbitalRamp.Hash(i, 13), Vector4.zero);
            }

            for (int comet = 0; comet < CometCount; comet++)
            {
                for (int i = 0; i < TailDots; i++)
                {
                    var tail = new Vector3(i / (float)(TailDots - 1), 0f, 0f);
                    Quad(positions, a, b, c, q++, tail, 3f, comet, CometRadius[comet], 0f, 0.044f, 0f,
                        new Vector4(CometColor[comet], 0f, 0f, 0f));
                }
            }

            Quad(positions, a, b, c, q++, Vector3.zero, 4f, 0, 0f, 0f, 0.24f, 0f, Vector4.zero);
            Quad(positions, a, b, c, q++, Vector3.zero, 4f, 1, 0f, 0f, 0.56f, 0f, Vector4.zero);
            Quad(positions, a, b, c, q, Vector3.zero, 4f, 2, 0f, 0f, 1.25f, 0f, Vector4.zero);

            var triangles = new int[Quads * 6];
            for (int i = 0; i < Quads; i++)
            {
                int v = i * 4;
                int o = i * 6;
                triangles[o] = v;
                triangles[o + 1] = v + 2;
                triangles[o + 2] = v + 1;
                triangles[o + 3] = v + 1;
                triangles[o + 4] = v + 2;
                triangles[o + 5] = v + 3;
            }

            _mesh = new Mesh { name = "Orbital Orb" };
            _mesh.vertices = positions;
            _mesh.SetUVs(0, a);
            _mesh.SetUVs(1, b);
            _mesh.SetUVs(2, c);
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.8f);
        }

        static void Quad(Vector3[] positions, Vector4[] a, Vector4[] b, Vector4[] c, int quad, Vector3 position, float kind,
            int group, float radius, float phase, float size, float seed, Vector4 extra)
        {
            for (int k = 0; k < 4; k++)
            {
                int v = quad * 4 + k;
                positions[v] = position;
                a[v] = new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? -1f : 1f, kind, group);
                b[v] = new Vector4(radius, phase, size, seed);
                c[v] = extra;
            }
        }
    }
}
