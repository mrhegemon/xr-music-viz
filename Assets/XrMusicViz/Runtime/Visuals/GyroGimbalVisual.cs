using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A real gimbal: three rings nested one inside the next, each pivoting on pins at right angles to its
    /// parent's, around a spinning rotor and a glowing core. The outer ring wears the spectrum as blades of light
    /// (bass at the foot, treble at the crown) and jolts on the bass, the middle ring is driven by the mids and
    /// the inner one by the highs. A kick bursts from the core as a ring of light that flares each gimbal ring as
    /// it passes. In silence the rings settle into one plane. Four solid meshes and one mesh of light.
    /// </summary>
    public sealed class GyroGimbalVisual : VisualBase
    {
        const int Rings = 4;                    // outer, middle, inner, rotor
        const int RingPoints = 97;
        const int Blades = 64;
        const int Chasers = 24;
        const int Sparkles = 36;
        const int Waves = 3;
        const float BladeFoot = 0.045f;
        const float WaveSeconds = 0.62f;
        const float WaveReach = 1.08f;
        const float Turn = Mathf.PI * 2f;

        static readonly float[] Radii = { 0.74f, 0.575f, 0.42f, 0.22f };
        static readonly float[] Tubes = { 0.026f, 0.022f, 0.018f, 0.011f };
        static readonly float[] Tones = { 0.04f, 0.5f, 0.96f, 0.22f };

        readonly Transform[] _ring = new Transform[Rings];
        readonly Renderer[] _body = new Renderer[Rings];
        readonly Mesh[] _meshes = new Mesh[Rings];
        readonly Quaternion[] _pose = new Quaternion[Rings];
        readonly float[] _flare = new float[Rings];
        readonly float[] _cos = new float[RingPoints];
        readonly float[] _sin = new float[RingPoints];
        readonly Vector3[] _path = new Vector3[RingPoints];

        readonly int[] _glow = new int[Rings];
        readonly int[] _blade = new int[Blades];
        readonly int[] _tip = new int[Blades];
        readonly float[] _length = new float[Blades];
        readonly int[] _chaser = new int[Chasers];
        readonly int[] _sparkle = new int[Sparkles];
        readonly int[] _wave = new int[Waves];
        readonly float[] _waveAge = new float[Waves];
        readonly float[] _wavePower = new float[Waves];
        readonly int[] _wavePassed = new int[Waves];

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _gimbal;
        RingLightMesh _light;
        Material _material;
        int _heart;
        int _corona;

        bool _painted;
        float _time;
        float _quiet;
        float _mid;
        float _treble;
        float _energy;
        float _yaw;             // outer ring, degrees
        float _jolt;
        float _joltSpeed;
        float _joltSide;
        float _pitch;           // middle ring
        float _pitchKick;
        float _roll;            // inner ring
        float _rollKick;
        float _rotor;
        float _chase;
        float _idle;

        public override string Name => "Gyro Gimbal";

        // A panel: the rings and the blades round the outer one are meant to be seen face on. Floating would hang
        // them upright over a headset wearer's head, seen almost edge-on.
        public override VisualFraming Framing => new VisualFraming(1.1f, 0f, 8f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = _quiet = _mid = _treble = _energy = _yaw = _jolt = _joltSpeed = _pitchKick = _rollKick = _rotor = _chase = 0f;
            _joltSide = 1f;
            _painted = false;
            _pitch = 35f;
            _roll = 60f;
            _idle = 1.2f;
            System.Array.Clear(_flare, 0, Rings);
            System.Array.Clear(_length, 0, Blades);
            for (int i = 0; i < Waves; i++) _waveAge[i] = -1f;
            for (int i = 0; i < RingPoints; i++)
            {
                float angle = i / (float)(RingPoints - 1) * Turn;
                _cos[i] = Mathf.Cos(angle);
                _sin[i] = Mathf.Sin(angle);
            }

            _gimbal = new GameObject("Gimbal").transform;
            _gimbal.SetParent(Root, false);
            Transform parent = _gimbal;
            for (int r = 0; r < Rings; r++)
            {
                _meshes[r] = BuildRing(r);
                var go = new GameObject("Gimbal Ring " + r);
                _ring[r] = go.transform;
                _ring[r].SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = _meshes[r];
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Context.BarMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.enabled = false;
                _body[r] = renderer;
                parent = _ring[r];
            }

            _material = RingLightMesh.CreateMaterial(Context.BarMaterial, 8f, 0.34f);
            _light = new RingLightMesh();
            for (int r = 0; r < Rings; r++) _glow[r] = _light.AddStrand(RingPoints);
            for (int i = 0; i < Blades; i++)
            {
                _blade[i] = _light.AddStrand(2);
                _tip[i] = _light.AddSpot();
            }

            for (int i = 0; i < Chasers; i++) _chaser[i] = _light.AddSpot();
            for (int i = 0; i < Sparkles; i++) _sparkle[i] = _light.AddSpot(i % 2 == 0);
            for (int i = 0; i < Waves; i++) _wave[i] = _light.AddStrand(RingPoints);
            _corona = _light.AddSpot();
            _heart = _light.AddSpot();
            _light.Create(_gimbal, "Gimbal Light", _material, new Vector3(2.2f, 2.2f, 1.9f));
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
            _quiet = RingLightMesh.Follow(_quiet, silent ? 1f : 0f, dt, 0.8f, 0.2f);
            _mid = RingLightMesh.Follow(_mid, silent ? 0f : features.Mid, dt, 0.1f, 0.4f);
            _treble = RingLightMesh.Follow(_treble, silent ? 0f : features.Treble, dt, 0.06f, 0.3f);
            _energy = RingLightMesh.Follow(_energy, silent ? 0f : features.Energy, dt, 0.5f, 0.8f);

            Burst(features, silent, dt);
            Move(features, silent, dt);
            Paint(palette, bassHit, midHit, trebleHit);

            DrawRingGlow(palette, bassHit, midHit, trebleHit);
            DrawBlades(features, palette, dt);
            DrawBeads(palette, midHit, trebleHit, dt);
            DrawWaves(palette);
            DrawCore(palette, bassHit);
            _light.Upload();
        }

        protected override void OnTeardown()
        {
            _light?.Release();
            CreatureDraw.DestroyOwned(_material);
            for (int r = 0; r < Rings; r++)
            {
                CreatureDraw.DestroyOwned(_meshes[r]);
                _meshes[r] = null;
                _ring[r] = null;
                _body[r] = null;
            }

            _light = null;
            _material = null;
            _gimbal = null;
        }

        // The kick leaves the core as a ring of light; each gimbal ring flares as it goes by.
        void Burst(AudioFeatures features, bool silent, float dt)
        {
            float decay = Mathf.Exp(-dt / 0.24f);
            for (int r = 0; r < Rings; r++) _flare[r] *= decay;
            for (int i = 0; i < Waves; i++)
            {
                if (_waveAge[i] < 0f) continue;
                _waveAge[i] += dt;
                float radius = WaveRadius(_waveAge[i] / WaveSeconds);
                // Innermost first: rotor, inner, middle, outer.
                while (_wavePassed[i] < Rings && radius >= Radii[Rings - 1 - _wavePassed[i]])
                {
                    int r = Rings - 1 - _wavePassed[i];
                    _flare[r] = Mathf.Max(_flare[r], _wavePower[i]);
                    _wavePassed[i]++;
                }

                if (_waveAge[i] >= WaveSeconds) _waveAge[i] = -1f;
            }

            if (features.Beat && !silent)
            {
                Launch(0.55f + 0.45f * features.BeatStrength);
                _joltSpeed += _joltSide * 110f * (0.5f + 0.5f * features.BeatStrength);
                _joltSide = -_joltSide;
            }
            else if (silent)
            {
                _idle -= dt;
                if (_idle <= 0f)
                {
                    _idle = 3.8f;
                    Launch(0.3f);
                }
            }
        }

        static float WaveRadius(float k)
        {
            k = Mathf.Clamp01(k);
            return 0.08f + (WaveReach - 0.08f) * k * (1.6f - 0.6f * k);
        }

        void Launch(float power)
        {
            int slot = 0;
            float oldest = -1f;
            for (int i = 0; i < Waves; i++)
            {
                float age = _waveAge[i] < 0f ? float.MaxValue : _waveAge[i];
                if (age > oldest)
                {
                    oldest = age;
                    slot = i;
                }
            }

            _waveAge[slot] = 0f;
            _wavePower[slot] = power;
            _wavePassed[slot] = 0;
        }

        void Move(AudioFeatures features, bool silent, float dt)
        {
            float active = 1f - _quiet;
            // Kept moderate: even with a push, these are big objects turning right in front of the viewer.
            if (features.MidBeat && !silent) _pitchKick += 12f;
            if (features.TrebleBeat && !silent) _rollKick += 12f;
            float settle = Mathf.Exp(-dt / 0.32f);
            _pitchKick = Mathf.Min(_pitchKick * settle, 14f);
            _rollKick = Mathf.Min(_rollKick * settle, 14f);

            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / steps;
            for (int s = 0; s < steps; s++)
            {
                _joltSpeed += (-300f * _jolt - 9f * _joltSpeed) * h;
                _jolt += _joltSpeed * h;
            }

            // The outer ring only swings, so its blades stay readable; the inner two tumble right round.
            _yaw = 28f * Mathf.Sin(_time * 0.21f) * active + 5f * Mathf.Sin(_time * 0.5f) * _quiet;
            _pitch = Mathf.Repeat(_pitch + dt * ((6f + 6f * _mid) * active + _pitchKick), 360f);
            _roll = Mathf.Repeat(_roll + dt * ((8f + 7f * _treble) * active + _rollKick), 360f);
            _rotor = Mathf.Repeat(_rotor + dt * (35f + 75f * _treble), 360f);
            if (_quiet > 0.01f)
            {
                // Ease to the nearest half turn, where each ring lies in its parent's plane.
                float pull = _quiet * 38f * dt;
                _pitch = Mathf.MoveTowardsAngle(_pitch, Mathf.Round(_pitch / 180f) * 180f, pull);
                _roll = Mathf.MoveTowardsAngle(_roll, Mathf.Round(_roll / 180f) * 180f, pull);
            }

            _gimbal.localRotation = Quaternion.Euler(-6f + 5f * Mathf.Sin(_time * 0.13f), 7f * Mathf.Sin(_time * 0.097f), 0f);
            Quaternion yaw = Quaternion.Euler(0f, _yaw + _jolt, 0f);
            Quaternion pitch = Quaternion.Euler(_pitch, 0f, 0f);
            Quaternion roll = Quaternion.Euler(0f, _roll, 0f);
            Quaternion rotor = Quaternion.Euler(_rotor, 0f, 0f);
            _ring[0].localRotation = yaw;
            _ring[1].localRotation = pitch;
            _ring[2].localRotation = roll;
            _ring[3].localRotation = rotor;
            _pose[0] = yaw;
            _pose[1] = yaw * pitch;
            _pose[2] = _pose[1] * roll;
            _pose[3] = _pose[2] * rotor;
        }

        float Drive(int r, float bassHit, float midHit, float trebleHit)
        {
            return r == 0 ? bassHit : r == 1 ? midHit : r == 2 ? trebleHit : bassHit;
        }

        void Paint(Palette palette, float bassHit, float midHit, float trebleHit)
        {
            for (int r = 0; r < Rings; r++)
            {
                Color c = Solid(palette, Tones[r]);
                // The shockwave is each ring's one flash per kick; its own hit only adds a little on top.
                float gain = 0.8f + 0.1f * Drive(r, bassHit, midHit, trebleHit) + 0.45f * _flare[r];
                c.r *= gain;
                c.g *= gain;
                c.b *= gain;
                if (r == Rings - 1) c = Color.LerpUnclamped(c, Color.white, 0.35f + 0.3f * bassHit);
                VisualUtil.SetColor(_body[r], _block, c);
                if (!_painted) _body[r].enabled = true;
            }

            _painted = true;
        }

        // For the solid bodies: the palette colour, lifted if it is too dark to read as a lit ring.
        static Color Solid(Palette palette, float t)
        {
            Color c = palette.Sample(t);
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float luma = 0.3f * c.r + 0.55f * c.g + 0.15f * c.b;
            if (peak > 1e-3f && luma < 0.55f)
            {
                float boost = Mathf.Min(0.55f / Mathf.Max(luma, 1e-3f), 1f / peak);
                c.r *= boost;
                c.g *= boost;
                c.b *= boost;
            }

            return c;
        }

        // A soft glow hugging each tube. The tube hides the middle of the strand, leaving a halo round it.
        void DrawRingGlow(Palette palette, float bassHit, float midHit, float trebleHit)
        {
            for (int r = 0; r < Rings; r++)
            {
                float drive = Drive(r, bassHit, midHit, trebleHit);
                for (int i = 0; i < RingPoints; i++)
                {
                    _path[i] = _pose[r] * new Vector3(_cos[i] * Radii[r], _sin[i] * Radii[r], 0f);
                }

                Color color = RingLightMesh.Tint(palette, Tones[r]);
                color.a = 0.3f + 0.1f * drive + 0.42f * _flare[r];
                float width = Tubes[r] * 2.6f + 0.004f * drive + 0.028f * _flare[r];
                for (int i = 0; i < RingPoints; i++)
                {
                    _light.Strand(_glow[r], i, _path[i], RingLightMesh.Along(_path, 0, i, RingPoints, true), color, width);
                }
            }
        }

        // Thirty-two bands up each side of the outer ring, mirrored.
        void DrawBlades(AudioFeatures features, Palette palette, float dt)
        {
            const int Side = Blades / 2;
            float ease = 1f - Mathf.Exp(-dt * 26f);
            float foot = Radii[0] + BladeFoot;
            for (int i = 0; i < Blades; i++)
            {
                int k = i < Side ? i : i - Side;
                float s = (k + 0.5f) / Side;                  // 0 at the foot, 1 at the crown
                float angle = (i < Side ? -0.5f + s : 1.5f - s) * Mathf.PI;
                float calm = 0.16f + 0.12f * Mathf.Sin(s * 11f - _time * 1.5f);
                const float Span = RingLightMesh.UsefulSpectrum / Side;
                float music = Mathf.Clamp01(VisualUtil.BandRange(features, k * Span, (k + 1) * Span) * (1f + 0.35f * s));
                _length[i] += (Mathf.Lerp(music, calm, _quiet) - _length[i]) * ease;
                float level = _length[i];

                var out2 = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Vector3 axis = _pose[0] * out2;
                Vector3 a = _pose[0] * (out2 * foot);
                Vector3 b = _pose[0] * (out2 * (foot + 0.022f + 0.18f * level));
                Color color = RingLightMesh.Tint(palette, s);
                _light.Strand(_blade[i], 0, a, axis, RingLightMesh.Fade(color, 0.45f + 0.35f * level), 0.014f);
                _light.Strand(_blade[i], 1, b, axis, RingLightMesh.Fade(color, 0.65f + 0.5f * level), 0.014f);
                _light.Spot(_tip[i], b, RingLightMesh.Fade(Color.LerpUnclamped(color, Color.white, 0.35f), 0.4f + 0.6f * level),
                    0.012f + 0.012f * level);
            }
        }

        // Lights that run round the middle ring with the mids, and glints on the inner ring for the highs.
        void DrawBeads(Palette palette, float midHit, float trebleHit, float dt)
        {
            _chase = Mathf.Repeat(_chase + dt * (0.5f + 3.2f * _mid), Turn);
            Color mids = Color.LerpUnclamped(RingLightMesh.Tint(palette, Tones[1]), Color.white, 0.4f);
            float radius = Radii[1] - Tubes[1] - 0.022f;
            for (int i = 0; i < Chasers; i++)
            {
                float angle = i / (float)Chasers * Turn;
                float run = 0.5f + 0.5f * Mathf.Sin(angle * 3f - _chase * 3f);
                run *= run;
                run *= run;
                float lit = 0.18f + run * (0.3f + 0.9f * _mid + 0.5f * midHit);
                Vector3 at = _pose[1] * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                _light.Spot(_chaser[i], at, RingLightMesh.Fade(mids, lit), 0.012f + 0.016f * run * (_mid + midHit));
            }

            Color highs = Color.LerpUnclamped(RingLightMesh.Tint(palette, Tones[2]), Color.white, 0.5f);
            radius = Radii[2] - Tubes[2] - 0.018f;
            float sparkle = Mathf.Min(1.1f, 0.2f + 1.0f * _treble + 0.8f * trebleHit);
            for (int i = 0; i < Sparkles; i++)
            {
                float angle = i / (float)Sparkles * Turn;
                float phase = i * 0.618034f % 1f;
                float wink = Mathf.Max(0f, Mathf.Sin(_time * (2f + 3f * phase) + phase * 77f));
                wink *= wink;
                wink *= wink;
                wink *= sparkle;
                Vector3 at = _pose[2] * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                _light.Spot(_sparkle[i], at, RingLightMesh.Fade(highs, 0.2f + 0.8f * wink), 0.01f + 0.03f * wink);
            }
        }

        void DrawWaves(Palette palette)
        {
            Color base1 = Color.LerpUnclamped(RingLightMesh.Tint(palette, 0.12f), Color.white, 0.45f);
            for (int w = 0; w < Waves; w++)
            {
                bool live = _waveAge[w] >= 0f;
                float k = live ? Mathf.Clamp01(_waveAge[w] / WaveSeconds) : 1f;
                float radius = WaveRadius(k);
                Color color = base1;
                color.a = live ? _wavePower[w] * (1f - k) * (1f - k) * 1.7f : 0f;
                float width = live ? 0.018f + 0.016f * k : 0f;
                for (int i = 0; i < RingPoints; i++)
                {
                    var at = new Vector3(_cos[i] * radius, _sin[i] * radius, 0f);
                    _light.Strand(_wave[w], i, at, new Vector3(-_sin[i], _cos[i], 0f), color, width);
                }
            }
        }

        void DrawCore(Palette palette, float bassHit)
        {
            Color core = RingLightMesh.Tint(palette, Tones[3], 0.45f);
            float breathe = 0.5f + 0.5f * Mathf.Sin(_time * 1.6f);
            _light.Spot(_corona, Vector3.zero, RingLightMesh.Fade(core, 0.18f + 0.2f * _energy + 0.4f * bassHit),
                0.24f + 0.09f * _energy + 0.1f * bassHit + 0.02f * breathe);
            _light.Spot(_heart, Vector3.zero, RingLightMesh.Fade(Color.LerpUnclamped(core, Color.white, 0.4f), 0.55f + 0.45f * bassHit),
                0.13f + 0.05f * bassHit);
        }

        // One mesh per ring: its torus, and the pins and knobs that are fixed to it.
        static Mesh BuildRing(int r)
        {
            var vertices = new List<Vector3>(2048);
            var normals = new List<Vector3>(2048);
            var triangles = new List<int>(8192);
            float radius = Radii[r];
            float tube = Tubes[r];
            Torus(vertices, normals, triangles, radius, tube, 96, r == Rings - 1 ? 8 : 12);

            if (r == 0)
            {
                // Stub axles of the stand, above and below, and the pins that carry the middle ring.
                Pin(vertices, normals, triangles, new Vector3(0f, radius, 0f), new Vector3(0f, radius + 0.12f, 0f), 0.015f);
                Pin(vertices, normals, triangles, new Vector3(0f, -radius, 0f), new Vector3(0f, -radius - 0.12f, 0f), 0.015f);
                Ball(vertices, normals, triangles, new Vector3(0f, radius + 0.125f, 0f), 0.03f);
                Ball(vertices, normals, triangles, new Vector3(0f, -radius - 0.125f, 0f), 0.03f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Pin(vertices, normals, triangles, new Vector3(side * Radii[1], 0f, 0f), new Vector3(side * radius, 0f, 0f), 0.012f);
                    Ball(vertices, normals, triangles, new Vector3(side * radius, 0f, 0f), 0.04f);
                }
            }
            else if (r == 1)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Pin(vertices, normals, triangles, new Vector3(0f, side * Radii[2], 0f), new Vector3(0f, side * radius, 0f), 0.01f);
                    Ball(vertices, normals, triangles, new Vector3(0f, side * radius, 0f), 0.034f);
                }
            }
            else if (r == 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Pin(vertices, normals, triangles, new Vector3(side * Radii[3], 0f, 0f), new Vector3(side * radius, 0f, 0f), 0.008f);
                    Ball(vertices, normals, triangles, new Vector3(side * radius, 0f, 0f), 0.028f);
                }
            }
            else
            {
                // The rotor carries the core itself.
                Ball(vertices, normals, triangles, Vector3.zero, 0.066f);
                Pin(vertices, normals, triangles, new Vector3(0f, -radius, 0f), new Vector3(0f, radius, 0f), 0.006f);
            }

            var mesh = new Mesh { name = "Gimbal Ring " + r };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Torus(List<Vector3> v, List<Vector3> n, List<int> t, float radius, float tube, int around, int across)
        {
            int first = v.Count;
            for (int i = 0; i <= around; i++)
            {
                float a = i / (float)around * Turn;
                var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= across; j++)
                {
                    float b = j / (float)across * Turn;
                    Vector3 normal = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    v.Add(outward * radius + normal * tube);
                    n.Add(normal);
                }
            }

            int row = across + 1;
            for (int i = 0; i < around; i++)
            {
                for (int j = 0; j < across; j++)
                {
                    int q = first + i * row + j;
                    t.Add(q);
                    t.Add(q + row);
                    t.Add(q + 1);
                    t.Add(q + 1);
                    t.Add(q + row);
                    t.Add(q + row + 1);
                }
            }
        }

        static void Pin(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 from, Vector3 to, float radius)
        {
            const int Sides = 10;
            Vector3 axis = (to - from).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.z) < 0.9f ? Vector3.forward : Vector3.right).normalized;
            Vector3 w = Vector3.Cross(axis, u);
            int first = v.Count;
            for (int i = 0; i <= Sides; i++)
            {
                float a = i / (float)Sides * Turn;
                Vector3 normal = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                v.Add(from + normal * radius);
                n.Add(normal);
                v.Add(to + normal * radius);
                n.Add(normal);
            }

            for (int i = 0; i < Sides; i++)
            {
                int q = first + i * 2;
                t.Add(q);
                t.Add(q + 2);
                t.Add(q + 1);
                t.Add(q + 1);
                t.Add(q + 2);
                t.Add(q + 3);
            }
        }

        static void Ball(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 centre, float radius)
        {
            const int Around = 14;
            const int Up = 10;
            int first = v.Count;
            for (int i = 0; i <= Around; i++)
            {
                float lon = i / (float)Around * Turn;
                for (int j = 0; j <= Up; j++)
                {
                    float lat = (j / (float)Up - 0.5f) * Mathf.PI;
                    var normal = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    v.Add(centre + normal * radius);
                    n.Add(normal);
                }
            }

            int row = Up + 1;
            for (int i = 0; i < Around; i++)
            {
                for (int j = 0; j < Up; j++)
                {
                    int q = first + i * row + j;
                    t.Add(q);
                    t.Add(q + 1);
                    t.Add(q + row);
                    t.Add(q + row);
                    t.Add(q + 1);
                    t.Add(q + row + 1);
                }
            }
        }
    }
}
