using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A living sphere that resonates. The spectrum pushes its surface out by latitude (bass at the bottom, treble
    /// at the top), snares and other mid hits raise broad petals around its middle, the highs send fine ripples
    /// flowing over it, the bass swells the whole body, and every kick strikes the shell and surges round an orbit
    /// of motes. Three draw calls: the shell, its bright heart, and one mesh for the corona, heart light, orbit
    /// and motes. All deformation happens in the vertex shaders; Tick only smooths a few numbers and hands them
    /// over.
    /// </summary>
    public sealed class ResonanceOrbVisual : VisualBase
    {
        const float Radius = 0.76f;
        const float HeartRadius = 0.18f;
        const float OrbitRadius = 1.22f;
        const int Slots = 32;              // XR_ORB_SLOTS in XrResonanceOrbField.cginc
        const int Strikes = 3;             // size of _Waves and _Kicks
        const float StrikeSpeed = 3.6f;    // radians a second across the shell
        const float StrikeLife = 0.95f;
        const int Motes = 360;
        const int Segments = 128;
        const float Turn = Mathf.PI * 2f;

        static readonly int SlotsId = Shader.PropertyToID("_Slots");
        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int LobesId = Shader.PropertyToID("_Lobes");
        static readonly int PetalsId = Shader.PropertyToID("_Petals");
        static readonly int FlowAId = Shader.PropertyToID("_FlowA");
        static readonly int FlowBId = Shader.PropertyToID("_FlowB");
        static readonly int WavesId = Shader.PropertyToID("_Waves");
        static readonly int WaveGainId = Shader.PropertyToID("_WaveGain");
        static readonly int OrbRadiusId = Shader.PropertyToID("_OrbRadius");
        static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
        static readonly int Ramp0Id = Shader.PropertyToID("_Ramp0");
        static readonly int Ramp1Id = Shader.PropertyToID("_Ramp1");
        static readonly int Ramp2Id = Shader.PropertyToID("_Ramp2");
        static readonly int Ramp3Id = Shader.PropertyToID("_Ramp3");
        static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        static readonly int ContoursId = Shader.PropertyToID("_Contours");
        static readonly int GainsId = Shader.PropertyToID("_Gains");
        static readonly int SparkleId = Shader.PropertyToID("_Sparkle");
        static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        static readonly int CoronaColorId = Shader.PropertyToID("_CoronaColor");
        static readonly int RingId = Shader.PropertyToID("_Ring");
        static readonly int HaloId = Shader.PropertyToID("_Halo");
        static readonly int RingTiltId = Shader.PropertyToID("_RingTilt");
        static readonly int KicksId = Shader.PropertyToID("_Kicks");

        Mesh _shellMesh;
        Mesh _heartMesh;
        Mesh _glowMesh;
        Material _shell;
        Material _heart;
        Material _glow;
        Quaternion _tilt;
        Quaternion _lean;

        readonly float[] _slots = new float[Slots];
        readonly float[] _shaped = new float[Slots];
        readonly float[] _still = new float[Slots];  // the heart takes no spectrum
        readonly Vector4[] _waves = new Vector4[Strikes];
        readonly Vector4[] _kicks = new Vector4[Strikes];
        readonly Vector3[] _strikeAt = new Vector3[Strikes];
        readonly float[] _strikeAge = new float[Strikes];
        readonly float[] _strikePower = new float[Strikes];
        int _strikeNext;
        int _strikeCount;
        float _idleTimer;

        float _clock;
        float _quiet;
        float _bass, _mid, _treble, _midHit, _trebleHit, _hue;
        float _swell, _swellSpeed;
        float _droplet, _dropletSpeed;
        float _lift, _liftSpeed;
        float _flowA, _flowB, _lobe3, _lobe6, _drift, _orbit;

        public override string Name => "Resonance Orb";

        public override VisualFraming Framing => new VisualFraming(1.3f, 0f, 16f);

        protected override void OnBuild()
        {
            ResetState();
            _tilt = Quaternion.Euler(14f, 0f, -13f);
            _lean = Quaternion.Euler(5f, 0f, 8f);

            _shell = MakeMaterial("XrMusicViz/ResonanceOrb", "Resonance Shell");
            _heart = MakeMaterial("XrMusicViz/ResonanceOrb", "Resonance Heart");
            _glow = MakeMaterial("XrMusicViz/ResonanceGlow", "Resonance Glow");
            if (_shell == null || _heart == null || _glow == null) return;

            // 10 242 vertices for the shell, 2 562 for the heart.
            _shellMesh = BuildGeosphere("Resonance Shell", 5, 1.1f);
            _heartMesh = BuildGeosphere("Resonance Heart", 4, 0.42f);
            _glowMesh = BuildGlow();

            _shell.SetFloat(OrbRadiusId, Radius);
            _shell.SetFloat(NoiseScaleId, 5.5f);
            _heart.SetFloat(NoiseScaleId, 2.4f);
            // Set here as well as every Tick: the app can draw a frame between Build and the first Tick, and the
            // shader's default radius would draw the heart as large as the shell.
            _heart.SetFloat(OrbRadiusId, HeartRadius);
            _heart.SetFloatArray(SlotsId, _still);
            _glow.SetFloat(OrbRadiusId, Radius);
            _glow.SetFloat(NoiseScaleId, 5.5f);
            _glow.SetMatrix(RingTiltId, Matrix4x4.Rotate(_lean));

            Place("Shell", _shellMesh, _shell);
            Place("Heart", _heartMesh, _heart);
            Place("Glow", _glowMesh, _glow);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_shellMesh == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            // Every sine fed by the clock has a rate in whole twentieths, so it wraps here without a jump.
            _clock = Mathf.Repeat(_clock + dt, Turn * 20f);
            _quiet = Mathf.MoveTowards(_quiet, features.Silent ? 1f : 0f, dt * 0.8f);

            _bass = Follow(_bass, features.Bass, dt, 18f, 7f);
            _mid = Follow(_mid, features.Mid, dt, 14f, 6f);
            _treble = Follow(_treble, features.Treble, dt, 18f, 7f);
            _midHit = Follow(_midHit, features.MidHit, dt, 28f, 10f);
            _trebleHit = Follow(_trebleHit, features.TrebleHit, dt, 28f, 12f);
            _hue = Follow(_hue, 0.15f + 0.7f * features.Centroid, dt, 1.5f, 1.5f);

            UpdateSlots(features, dt);
            UpdateStrikes(features, dt);
            UpdateMotion(features, dt);
            Paint(features, palette);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_shellMesh);
            CreatureDraw.DestroyOwned(_heartMesh);
            CreatureDraw.DestroyOwned(_glowMesh);
            CreatureDraw.DestroyOwned(_shell);
            CreatureDraw.DestroyOwned(_heart);
            CreatureDraw.DestroyOwned(_glow);
            _shellMesh = _heartMesh = _glowMesh = null;
            _shell = _heart = _glow = null;
        }

        void ResetState()
        {
            System.Array.Clear(_slots, 0, Slots);
            for (int k = 0; k < Strikes; k++)
            {
                _strikeAt[k] = Vector3.up;
                _strikeAge[k] = 10f;
                _strikePower[k] = 0f;
            }

            _strikeNext = _strikeCount = 0;
            _idleTimer = 3f;
            _clock = _quiet = 0f;
            _bass = _mid = _treble = _midHit = _trebleHit = 0f;
            _hue = 0.5f;
            _swell = _swellSpeed = _droplet = _dropletSpeed = _lift = _liftSpeed = 0f;
            _flowA = _flowB = _lobe3 = _lobe6 = _drift = _orbit = 0f;
        }

        /// <summary>
        /// The 48 bands become 32 latitudes. Each is compared with its neighbourhood, so ridges and valleys show
        /// everywhere on the body, and the quieter top end is given more reach.
        /// </summary>
        void UpdateSlots(AudioFeatures f, float dt)
        {
            int count = f.BandCount;
            if (count <= 0) return;

            float rise = 1f - Mathf.Exp(-26f * dt);
            float fall = 1f - Mathf.Exp(-7f * dt);
            for (int i = 0; i < Slots; i++)
            {
                float height = i / (float)(Slots - 1);
                float at = height * (count - 1);
                int b = Mathf.Min((int)at, count - 1);
                float here = Mathf.Lerp(f.Bands[b], f.Bands[Mathf.Min(b + 1, count - 1)], at - b);
                float around = f.Bands[Mathf.Max(b - 1, 0)] + f.Bands[Mathf.Min(b + 2, count - 1)];
                float level = Mathf.Clamp01(here * 0.65f + around * 0.175f);

                float near = 0f;
                for (int n = b - 5; n <= b + 5; n++) near += f.Bands[Mathf.Clamp(n, 0, count - 1)];
                near /= 11f;
                _shaped[i] = Mathf.Clamp01(
                    level * Mathf.Sqrt(level) * (0.75f + 0.55f * height) + 1.2f * (level - near));
            }

            for (int i = 0; i < Slots; i++)
            {
                // Round the ridges, so they swell like liquid instead of folding the contours.
                float round = 0.375f * _shaped[i]
                    + 0.25f * (_shaped[Mathf.Max(i - 1, 0)] + _shaped[Mathf.Min(i + 1, Slots - 1)])
                    + 0.0625f * (_shaped[Mathf.Max(i - 2, 0)] + _shaped[Mathf.Min(i + 2, Slots - 1)]);
                // In silence a slow wave climbs the orb, so it keeps breathing.
                float idle = 0.2f + 0.17f * Mathf.Sin(_clock * 1.15f - i * 0.36f);
                float target = Mathf.Lerp(round, idle, _quiet);
                _slots[i] += (target - _slots[i]) * (target > _slots[i] ? rise : fall);
            }
        }

        void UpdateStrikes(AudioFeatures f, float dt)
        {
            for (int k = 0; k < Strikes; k++) _strikeAge[k] = Mathf.Min(_strikeAge[k] + dt, 10f);

            bool strike = f.Beat;
            float power = 0.45f + 0.55f * Mathf.Clamp01(f.BeatStrength);
            if (_quiet > 0.9f)
            {
                // An occasional soft drop on the still surface.
                _idleTimer += dt;
                if (_idleTimer > 4.5f)
                {
                    strike = true;
                    power = 0.22f;
                    _idleTimer = 0f;
                }
            }
            else _idleTimer = 3f;

            if (!strike) return;
            int slot = _strikeNext;
            _strikeNext = (slot + 1) % Strikes;
            _strikeAt[slot] = NextStrikePoint();
            _strikeAge[slot] = 0f;
            _strikePower[slot] = power;
            _dropletSpeed += 0.95f * power;
            _liftSpeed += 0.7f * power;
        }

        /// <summary>Beats land all over the side facing the viewer, never twice in the same place.</summary>
        Vector3 NextStrikePoint()
        {
            _strikeCount = (_strikeCount + 1) % 4096;
            float a = Mathf.Repeat(_strikeCount * 0.618034f, 1f);
            float b = Mathf.Repeat(_strikeCount * 0.754878f, 1f);
            Vector3 front = Quaternion.Euler((b - 0.5f) * 60f, (a - 0.5f) * 90f, 0f) * Vector3.back;
            return Quaternion.Inverse(_tilt) * front;  // into the shell's own space
        }

        void UpdateMotion(AudioFeatures f, float dt)
        {
            float breath = 0.015f + 0.028f * Mathf.Sin(_clock * 0.9f);
            float swell = Mathf.Lerp(0.065f * _bass + 0.125f * f.BassHit - 0.025f, breath, _quiet);
            Spring(ref _swell, ref _swellSpeed, swell, 520f, 25f, dt);  // stiff, so the punch lands with the kick
            Spring(ref _droplet, ref _dropletSpeed, 0f, 300f, 5.6f, dt);  // rings on like a struck drop
            Spring(ref _lift, ref _liftSpeed, 0f, 150f, 8.5f, dt);

            _flowA = Mathf.Repeat(_flowA + dt * (0.08f + 0.28f * _treble + 0.15f * _trebleHit), Turn);
            _flowB = Mathf.Repeat(_flowB - dt * (0.11f + 0.38f * _treble), Turn);
            _lobe3 = Mathf.Repeat(_lobe3 + dt * (0.14f + 0.14f * _mid), Turn);
            _lobe6 = Mathf.Repeat(_lobe6 - dt * (0.17f + 0.13f * _mid), Turn);
            // Every fourth contour is a heavy one, so the drift repeats every four lines.
            _drift = Mathf.Repeat(_drift + dt * (0.15f + 0.4f * f.Energy + 0.3f * f.Loudness), 4f);
            // Mote speeds are whole tenths, so ten turns wrap without a jump.
            _orbit = Mathf.Repeat(_orbit + dt * (0.11f + 0.13f * f.Energy + 0.05f * f.Loudness), Turn * 10f);
        }

        void Paint(AudioFeatures f, Palette palette)
        {
            Color c0 = Lift(palette.Sample(0f));
            Color c1 = Lift(palette.Sample(0.3333f));
            Color c2 = Lift(palette.Sample(0.6667f));
            Color c3 = Lift(palette.Sample(1f));
            Color edge = Lift(palette.Sample(_hue));
            Color heartColor = Color.Lerp(Lift(palette.Sample(0.18f)), Color.white, 0.5f);

            Vector4 lobes = new Vector4(Mathf.Cos(_lobe3), Mathf.Sin(_lobe3), Mathf.Cos(_lobe6), Mathf.Sin(_lobe6));
            Matrix4x4 flowA = Matrix4x4.Rotate(Quaternion.AngleAxis(_flowA * Mathf.Rad2Deg, new Vector3(0.28f, 0.94f, 0.19f)));
            Matrix4x4 flowB = Matrix4x4.Rotate(Quaternion.AngleAxis(_flowB * Mathf.Rad2Deg, new Vector3(-0.6f, 0.25f, 0.76f)));

            Vector4 gains = Vector4.zero;
            Quaternion toOrbit = Quaternion.Inverse(_lean);
            for (int k = 0; k < Strikes; k++)
            {
                float age = _strikeAge[k];
                float life = Mathf.Clamp01(1f - age / StrikeLife);
                Vector3 at = _strikeAt[k];
                _waves[k] = new Vector4(at.x, at.y, at.z, age * StrikeSpeed);
                gains[k] = _strikePower[k] * life * Mathf.Sqrt(life) * Mathf.Clamp01(age * 25f);

                Vector3 onOrbit = toOrbit * at;
                Vector2 side = new Vector2(onOrbit.x, onOrbit.z);
                side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector2.right;
                _kicks[k] = new Vector4(side.x, side.y, age, _strikePower[k]);
            }

            float kick = f.BassHit;
            float rippleDepth = Mathf.Lerp(0.012f + 0.05f * _treble + 0.045f * _trebleHit, 0.02f, _quiet);
            float petals = Mathf.Lerp(0.022f * _mid + 0.06f * _midHit, 0.008f, _quiet);
            Vector4 shape = new Vector4(_swell, rippleDepth, _droplet, 1f);

            // The shell.
            SetField(_shell, shape, petals, lobes, flowA, flowB, gains);
            _shell.SetFloatArray(SlotsId, _slots);
            SetRamp(_shell, c0, c1, c2, c3);
            _shell.SetColor(RimColorId, edge);
            _shell.SetVector(ContoursId, new Vector4(24f, 10f, _drift, 0.3f));
            _shell.SetVector(GainsId, new Vector4(
                Mathf.Lerp(0.55f + 0.3f * f.Loudness + 0.15f * _mid, 0.62f, _quiet),
                0.4f + 0.16f * _bass + 0.28f * kick,
                0.007f + 0.007f * f.Energy,
                0f));
            _shell.SetVector(SparkleId, new Vector4(
                Mathf.Lerp(0.02f + 0.22f * _treble + 0.1f * _trebleHit, 0.035f, _quiet),
                Mathf.Lerp(0.3f + 1.1f * _treble + 2.2f * _trebleHit, 0.5f, _quiet),
                _clock,
                0f));

            // The heart: a small bright body inside, swelling with the low end.
            Vector4 heartShape = new Vector4(_swell, 0.09f + 0.16f * _treble, _droplet * 2.5f, 0f);
            SetField(_heart, heartShape, 0f, lobes, flowB, flowA, Vector4.zero);
            _heart.SetFloat(OrbRadiusId, HeartRadius * (1f + 0.22f * _bass + 0.3f * kick));
            SetRamp(_heart, heartColor, heartColor, c1, c0);
            _heart.SetColor(RimColorId, heartColor);
            _heart.SetVector(ContoursId, new Vector4(8f, 12f, 4f - _drift, 0.5f));
            _heart.SetVector(GainsId, new Vector4(0.9f, 0.05f, 0.006f, 0.5f + 0.2f * f.Loudness + 0.5f * kick));
            _heart.SetVector(SparkleId, new Vector4(0.12f, 0f, 0f, 0f));

            // Corona, heart light, orbit and motes.
            SetField(_glow, shape, petals, lobes, flowA, flowB, gains);
            _glow.SetFloatArray(SlotsId, _slots);
            SetRamp(_glow, c0, c1, c2, c3);
            heartColor.a = Mathf.Lerp(0.4f + 0.18f * f.Loudness + 0.4f * kick, 0.4f, _quiet);
            _glow.SetColor(CoreColorId, heartColor);
            edge.a = Mathf.Lerp(0.13f + 0.08f * f.Loudness + 0.2f * kick, 0.15f, _quiet);
            _glow.SetColor(CoronaColorId, edge);
            _glow.SetVector(RingId, new Vector4(OrbitRadius, _orbit, _lift, 0.2f + 0.9f * f.Energy + 1.0f * kick));
            _glow.SetVector(HaloId, new Vector4(
                0.58f + 0.16f * _bass + 0.12f * kick,
                0.72f + 0.28f * f.Loudness,
                _trebleHit,
                _clock));
            _glow.SetVectorArray(KicksId, _kicks);
        }

        void SetField(Material material, Vector4 shape, float petals, Vector4 lobes, Matrix4x4 flowA, Matrix4x4 flowB,
            Vector4 gains)
        {
            material.SetVector(ShapeId, shape);
            material.SetFloat(PetalsId, petals);
            material.SetVector(LobesId, lobes);
            material.SetMatrix(FlowAId, flowA);
            material.SetMatrix(FlowBId, flowB);
            material.SetVectorArray(WavesId, _waves);
            material.SetVector(WaveGainId, gains);
        }

        static void SetRamp(Material material, Color c0, Color c1, Color c2, Color c3)
        {
            material.SetColor(Ramp0Id, c0);
            material.SetColor(Ramp1Id, c1);
            material.SetColor(Ramp2Id, c2);
            material.SetColor(Ramp3Id, c3);
        }

        /// <summary>Dark palette ends are raised, keeping their hue: this is a body of light.</summary>
        static Color Lift(Color c)
        {
            float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (top > 0.001f && top < 0.66f) c *= 0.66f / top;
            c.a = 1f;
            return c;
        }

        static float Follow(float now, float target, float dt, float up, float down)
        {
            return now + (target - now) * (1f - Mathf.Exp(-(target > now ? up : down) * dt));
        }

        static void Spring(ref float x, ref float speed, float target, float stiffness, float damping, float dt)
        {
            int steps = Mathf.CeilToInt(dt * 120f);
            if (steps <= 0) return;
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                speed += ((target - x) * stiffness - speed * damping) * h;
                x += speed * h;
            }
        }

        static Material MakeMaterial(string shaderName, string materialName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null) return new Material(shader) { name = materialName };
            Debug.LogError($"XrMusicViz: shader {shaderName} is missing.");
            return null;
        }

        void Place(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            go.transform.localRotation = _tilt;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>A unit icosahedron split <paramref name="splits"/> times: 10 * 4^splits + 2 even vertices.</summary>
        static Mesh BuildGeosphere(string name, int splits, float reach)
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var vertices = new List<Vector3>
            {
                new Vector3(-1f, g, 0f), new Vector3(1f, g, 0f), new Vector3(-1f, -g, 0f), new Vector3(1f, -g, 0f),
                new Vector3(0f, -1f, g), new Vector3(0f, 1f, g), new Vector3(0f, -1f, -g), new Vector3(0f, 1f, -g),
                new Vector3(g, 0f, -1f), new Vector3(g, 0f, 1f), new Vector3(-g, 0f, -1f), new Vector3(-g, 0f, 1f)
            };
            for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized;

            var triangles = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };

            var middles = new Dictionary<long, int>();
            int Middle(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (middles.TryGetValue(key, out int index)) return index;
                index = vertices.Count;
                vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
                middles.Add(key, index);
                return index;
            }

            for (int split = 0; split < splits; split++)
            {
                var finer = new List<int>(triangles.Count * 4);
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                    finer.Add(a); finer.Add(ab); finer.Add(ca);
                    finer.Add(b); finer.Add(bc); finer.Add(ab);
                    finer.Add(c); finer.Add(ca); finer.Add(bc);
                    finer.Add(ab); finer.Add(bc); finer.Add(ca);
                }

                triangles = finer;
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0, false);
            // The shader moves the vertices, so the bounds are set by hand.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (reach * 2f));
            return mesh;
        }

        /// <summary>The corona, heart billboard, orbit line and motes as one mesh. See XrResonanceGlow.shader.</summary>
        static Mesh BuildGlow()
        {
            var points = new List<Vector3>();
            var corners = new List<Vector4>();
            var extras = new List<Vector4>();
            var triangles = new List<int>();
            var random = new System.Random(11);
            float Next() => (float)random.NextDouble();

            void Vertex(Vector3 point, float x, float y, float kind, float rnd, Vector4 extra)
            {
                points.Add(point);
                corners.Add(new Vector4(x, y, kind, rnd));
                extras.Add(extra);
            }

            void Quad(int a, int b, int c, int d)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(c); triangles.Add(b); triangles.Add(d);
            }

            // Corona (kind 2): a band from just inside the outline (reach 1) to well outside it.
            int first = points.Count;
            for (int s = 0; s <= Segments; s++)
            {
                float angle = s / (float)Segments * Turn;
                Vertex(new Vector3(angle, 0.86f, 0f), 0f, 0f, 2f, 0f, Vector4.zero);
                Vertex(new Vector3(angle, 1.32f, 0f), 0f, 0f, 2f, 0f, Vector4.zero);
                if (s > 0) Quad(first + s * 2 - 2, first + s * 2 - 1, first + s * 2, first + s * 2 + 1);
            }

            // Heart light (kind 1).
            first = points.Count;
            for (int i = 0; i < 4; i++)
            {
                Vertex(Vector3.zero, (i & 1) * 2f - 1f, (i >> 1) * 2f - 1f, 1f, 0f, Vector4.zero);
            }

            Quad(first, first + 1, first + 2, first + 3);

            // Orbit line (kind 3).
            first = points.Count;
            for (int s = 0; s <= Segments; s++)
            {
                float angle = s / (float)Segments * Turn;
                Vertex(new Vector3(angle, 0f, 0f), 0f, -1f, 3f, 0f, Vector4.zero);
                Vertex(new Vector3(angle, 0f, 0f), 0f, 1f, 3f, 0f, Vector4.zero);
                if (s > 0) Quad(first + s * 2 - 2, first + s * 2 - 1, first + s * 2, first + s * 2 + 1);
            }

            // Motes (kind 0): a loose belt, the inner ones a little faster, a few of them bright.
            for (int m = 0; m < Motes; m++)
            {
                float angle = (m + Next() * 0.9f) / Motes * Turn;
                float spread = (Next() + Next() + Next() - 1.5f) * 0.1f;
                float height = (Next() + Next() - 1f) * 0.04f;
                bool bright = m % 15 == 7;
                // Not under 9 mm: smaller motes fall below a few pixels in the headset and shimmer.
                float size = bright ? 0.019f + 0.007f * Next() : 0.009f + 0.01f * Next() * Next();
                float speed = Mathf.Clamp(10 - Mathf.RoundToInt(spread * 22f), 8, 12) * 0.1f;
                float hue = Mathf.Abs(angle / Turn * 2f - 1f);
                var extra = new Vector4(size, speed, hue, Next() * Turn);
                float rnd = Next();
                var point = new Vector3(angle, spread, height);

                first = points.Count;
                for (int i = 0; i < 4; i++) Vertex(point, (i & 1) * 2f - 1f, (i >> 1) * 2f - 1f, 0f, rnd, extra);
                Quad(first, first + 1, first + 2, first + 3);
            }

            var mesh = new Mesh { name = "Resonance Glow" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, extras);
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3.6f);  // corona and surging motes included
            return mesh;
        }
    }
}
