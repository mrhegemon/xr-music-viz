using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A cascade chandelier of seven halos, widest (bass) at the bottom, smallest (treble) at the top, hung in a
    /// bell. Each halo wears a veil and a fringe of crystal threads whose hem is its own slice of the spectrum,
    /// and swags of beads tie the tiers together. The mids set the rims rippling, the highs make the crystals
    /// glint, and a kick drops in at the crown and runs down the tiers one by one: each halo swells, flashes and
    /// bounces as it arrives. The side away from the viewer is dimmed, so the rings have depth.
    /// One static mesh, one draw call: XrTieredHalos.shader builds every ring, thread, bead and swag from a few
    /// dozen numbers a frame, and only the central stem is written by the CPU.
    /// </summary>
    public sealed class TieredHaloVisual : VisualBase
    {
        const int Tiers = 7;            // TH_TIERS in XrTieredHalos.shader
        const int RimPoints = 97;       // 96 segments, the first point repeated (the shader steps by 1/96 of a turn)
        const int VeilColumns = 73;
        const int VeilRows = 3;
        const int Swags = 8;            // the shader steps by 1/8 of a turn
        const int SwagPoints = 9;       // beads sit on the inner seven
        const int Beads = SwagPoints - 2;
        const int Chains = 6;
        const int ChainPoints = 7;
        const int StemPoints = 40;
        const int Pulses = 5;
        const int BandSlots = 48;       // TH_BANDS
        const float TierDelay = 0.07f;
        const float CascadeSeconds = Tiers * TierDelay;
        const float BottomRadius = 0.96f;
        const float TopRadius = 0.27f;
        const float BottomY = -0.5f;
        const float Spacing = 0.19f;
        const float CrownY = 0.86f;
        const float FinialY = -0.78f;
        const float Turn = Mathf.PI * 2f;
        const float UsefulSpectrum = 0.92f;

        // The families of light in the mesh (uv1.x), as XrTieredHalos.shader reads them.
        const float FamilyRim = 0f;
        const float FamilyVeil = 1f;
        const float FamilyThread = 2f;
        const float FamilyDrop = 3f;
        const float FamilySwag = 4f;
        const float FamilyBead = 5f;
        const float FamilyStem = 9f;
        const float StrandKind = 0f;
        const float DotKind = 1f;
        const float GlintKind = 2f;
        const float SheetKind = 3f;

        // Crystal threads per tier, bottom first.
        static readonly int[] Fringe = { 72, 64, 56, 48, 36, 28, 20 };

        // The bell: the tiers keep their width low down and close in towards the crown.
        static readonly float[] Radii = MakeRadii();

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 Position;    // the stem, chains, crown and finial only: where they are
            public Vector3 Direction;   // their strands: which way they run
            public Color Color;         // their light, with its strength in alpha
            public Vector4 Uv;          // profile x, profile y, phase of a winking light or half width of a stem strand, kind
            public Vector4 Slot;        // family, tier, turn, step
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4)
        };

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        static readonly int TierId = Shader.PropertyToID("_ThTier");
        static readonly int BandsId = Shader.PropertyToID("_ThBands");
        static readonly int ClockId = Shader.PropertyToID("_ThClock");
        static readonly int MoodId = Shader.PropertyToID("_ThMood");
        static readonly int PoseId = Shader.PropertyToID("_Pose");

        readonly int[] _chain = new int[Chains];
        readonly int[] _pulseSpot = new int[Pulses];

        readonly float[] _level = new float[Tiers];
        readonly float[] _offset = new float[Tiers];     // bounce, metres
        readonly float[] _speed = new float[Tiers];
        readonly float[] _flash = new float[Tiers];
        readonly float[] _spin = new float[Tiers];
        readonly float[] _pulseAge = new float[Pulses];  // below zero: free
        readonly float[] _pulsePower = new float[Pulses];
        readonly int[] _pulseNext = new int[Pulses];
        readonly float[] _bandEase = new float[BandSlots];
        readonly Color[] _tint = new Color[Tiers];
        readonly Vector3[] _path = new Vector3[ChainPoints];
        readonly Vector4[] _tierData = new Vector4[Tiers * 3];
        readonly Vector4[] _bandData = new Vector4[BandSlots];

        // Only used while the mesh is built.
        List<Vertex> _pending;
        List<int> _indices;

        Vertex[] _vertices;
        int _stemStart;
        int _stem;
        int _crown;
        int _finial;
        int _finialGlow;

        Mesh _mesh;
        Material _material;
        MeshRenderer _renderer;

        float _time;
        float _quiet;
        float _bass;
        float _mid;
        float _treble;
        float _swell;
        float _ripple;
        float _idle;
        float _finialFlash;

        public override string Name => "Tiered Halos";

        // The chandelier is about 2.1 m across and 1.9 m tall, so a flat screen fits that box, not the sphere round it.
        public override VisualFraming Framing => new VisualFraming(1.2f, -0.02f, 14f, StagePlacement.Floating, 1.05f, 1.0f, 0.38f);

        protected override void OnBuild()
        {
            _time = _quiet = _bass = _mid = _treble = _swell = _ripple = _finialFlash = 0f;
            _idle = 0.6f;
            System.Array.Clear(_level, 0, Tiers);
            System.Array.Clear(_offset, 0, Tiers);
            System.Array.Clear(_speed, 0, Tiers);
            System.Array.Clear(_flash, 0, Tiers);
            System.Array.Clear(_spin, 0, Tiers);
            System.Array.Clear(_bandEase, 0, BandSlots);
            System.Array.Clear(_tierData, 0, _tierData.Length);
            System.Array.Clear(_bandData, 0, _bandData.Length);
            for (int i = 0; i < Pulses; i++) _pulseAge[i] = -1f;

            Shader shader = Shader.Find("XrMusicViz/TieredHalos");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/TieredHalos is missing.");
                return;
            }

            _material = new Material(shader) { name = "Tiered Halos" };
            _material.SetFloat("_Core", 9f);
            _material.SetFloat("_Surround", 0.3f);
            _material.SetFloat("_FarFade", 0.5f);
            _material.SetFloat("_FarRadius", 1f);
            _mesh = BuildMesh();

            var go = new GameObject("Tiered Halos");
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // Hidden until the first Tick has told the shader where the tiers are.
            _renderer.enabled = false;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_mesh == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;

            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _quiet = Follow(_quiet, silent ? 1f : 0f, dt, 0.7f, 0.15f);
            _bass = Follow(_bass, silent ? 0f : features.Bass, dt, 0.05f, 0.3f);
            _mid = Follow(_mid, silent ? 0f : features.Mid, dt, 0.06f, 0.35f);
            _treble = Follow(_treble, silent ? 0f : features.Treble, dt, 0.03f, 0.2f);
            _swell = Follow(_swell, bassHit, dt, 0.025f, 0.16f);
            _ripple = Mathf.Repeat(_ripple + dt * (1.8f + 4.5f * _mid), Turn);

            Cascade(features, silent, dt);
            Springs(dt);
            EaseBands(features, dt);

            for (int k = 0; k < Tiers; k++)
            {
                float tier = k / (float)(Tiers - 1);
                const float Span = UsefulSpectrum / Tiers;
                float music = Mathf.Clamp01(VisualUtil.BandRange(features, k * Span, (k + 1) * Span) * (1f + 0.45f * tier));
                float calm = 0.26f + 0.12f * Mathf.Sin(_time * 1.2f - k * 0.7f);
                _level[k] = Follow(_level[k], Mathf.Lerp(music, calm, _quiet), dt, 0.03f, 0.18f);
                _tint[k] = Tint(palette, tier);
                // Neighbouring fringes turn against each other.
                _spin[k] = Mathf.Repeat(_spin[k] + dt * (k % 2 == 0 ? 8f : -8f) * Mathf.Deg2Rad * (1f - 0.5f * _quiet), Turn);

                // A kick swells the whole bell a little, and most on the tier it is passing through.
                float radius = Radii[k] * (1f + 0.045f * _swell + 0.035f * _flash[k]);
                Color tint = _tint[k];
                _tierData[k * 3] = new Vector4(radius, Height(k), _flash[k], _level[k]);
                _tierData[k * 3 + 1] = new Vector4(tint.r, tint.g, tint.b, _spin[k]);
                _tierData[k * 3 + 2] = new Vector4(Mathf.Clamp(-_speed[k] * 0.035f, -0.03f, 0.055f), 0f, 0f, 0f);
            }

            float ripple = 0.004f + 0.011f * _mid + 0.011f * midHit;
            float fringeSparkle = Mathf.Min(1.1f, 0.2f + 1.0f * _treble + 0.7f * trebleHit);
            float swagSparkle = Mathf.Min(1.1f, 0.15f + 0.9f * _treble + 0.8f * trebleHit);
            Quaternion pose = Quaternion.Euler(
                1.6f * Mathf.Sin(_time * 0.37f), Mathf.Repeat(_time * 5f, 360f), 1.6f * Mathf.Sin(_time * 0.29f));

            _material.SetVectorArray(TierId, _tierData);
            _material.SetVectorArray(BandsId, _bandData);
            _material.SetVector(ClockId, new Vector4(_time, _ripple, ripple, _quiet));
            _material.SetVector(MoodId, new Vector4(_bass, fringeSparkle, swagSparkle, 0f));
            _material.SetVector(PoseId, new Vector4(pose.x, pose.y, pose.z, pose.w));

            DrawStem(ripple);
            _mesh.SetVertexBufferData(_vertices, _stemStart, _stemStart, _vertices.Length - _stemStart, 0, Quiet);
            if (!_renderer.enabled) _renderer.enabled = true;
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
            _renderer = null;
            _vertices = null;
            _pending = null;
            _indices = null;
        }

        // The spectrum the shader reads, at 48 evenly spaced positions, eased so the hems flow instead of flickering.
        void EaseBands(AudioFeatures features, float dt)
        {
            float ease = 1f - Mathf.Exp(-dt * 18f);
            for (int i = 0; i < BandSlots; i++)
            {
                float target = BandAt(features, i / (float)(BandSlots - 1));
                _bandEase[i] += (target - _bandEase[i]) * ease;
                _bandData[i] = new Vector4(_bandEase[i], 0f, 0f, 0f);
            }
        }

        // A kick enters at the top tier and reaches each lower one a moment later.
        void Cascade(AudioFeatures features, bool silent, float dt)
        {
            if (features.Beat && !silent) Spawn(0.4f + 0.6f * Mathf.InverseLerp(0.35f, 1f, features.BeatStrength));
            else if (silent)
            {
                _idle -= dt;
                if (_idle <= 0f)
                {
                    _idle = 3.4f;
                    Spawn(0.28f);
                }
            }

            _finialFlash *= Mathf.Exp(-dt / 0.3f);
            for (int i = 0; i < Pulses; i++)
            {
                if (_pulseAge[i] < 0f) continue;
                _pulseAge[i] += dt;
                while (_pulseNext[i] < Tiers && _pulseAge[i] >= _pulseNext[i] * TierDelay)
                {
                    int k = Tiers - 1 - _pulseNext[i];
                    _speed[k] -= 2.6f * _pulsePower[i];
                    _flash[k] = Mathf.Max(_flash[k], _pulsePower[i]);
                    _pulseNext[i]++;
                }

                if (_pulseAge[i] >= CascadeSeconds)
                {
                    _finialFlash = Mathf.Max(_finialFlash, _pulsePower[i]);
                    _pulseAge[i] = -1f;
                }
            }
        }

        void Spawn(float power)
        {
            int slot = 0;
            float oldest = -2f;
            for (int i = 0; i < Pulses; i++)
            {
                if (_pulseAge[i] < 0f)
                {
                    slot = i;
                    break;
                }

                if (_pulseAge[i] > oldest)
                {
                    oldest = _pulseAge[i];
                    slot = i;
                }
            }

            _pulseAge[slot] = 0f;
            _pulsePower[slot] = power;
            _pulseNext[slot] = 0;
        }

        void Springs(float dt)
        {
            const float Stiffness = 380f;   // about 3 Hz
            const float Damping = 9f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / steps;
            float decay = Mathf.Exp(-dt / 0.22f);
            for (int k = 0; k < Tiers; k++)
            {
                for (int s = 0; s < steps; s++)
                {
                    _speed[k] += (-Stiffness * _offset[k] - Damping * _speed[k]) * h;
                    _offset[k] += _speed[k] * h;
                }

                _offset[k] = Mathf.Clamp(_offset[k], -0.12f, 0.08f);
                _flash[k] *= decay;
            }
        }

        static float[] MakeRadii()
        {
            var radii = new float[Tiers];
            for (int k = 0; k < Tiers; k++)
            {
                float t = k / (float)(Tiers - 1);
                radii[k] = Mathf.Lerp(BottomRadius, TopRadius, Mathf.Pow(t, 1.8f));
            }

            return radii;
        }

        float Height(int k) => BottomY + k * Spacing + _offset[k];

        // A point on a tier's rim, with the ripple the mids put on it (the shader does the same for every other ring).
        Vector3 Rim(int k, float angle, float radius, float height, float ripple)
        {
            return new Vector3(
                Mathf.Cos(angle) * radius,
                height + ripple * (0.35f + 0.65f * radius) * Mathf.Sin(5f * angle - _ripple + k * 1.3f),
                Mathf.Sin(angle) * radius);
        }

        // Crown, hanging chains, the central stem with the falling lights, and the finial that catches them.
        void DrawStem(float ripple)
        {
            Color white = Color.white;
            const int top = Tiers - 1;
            var crown = new Vector3(0f, CrownY, 0f);
            float topRadius = _tierData[top * 3].x;
            float topHeight = _tierData[top * 3].y;
            for (int j = 0; j < Chains; j++)
            {
                Vector3 hook = Rim(top, j * Turn / Chains, topRadius, topHeight, ripple);
                for (int p = 0; p < ChainPoints; p++)
                {
                    float s = p / (float)(ChainPoints - 1);
                    Vector3 at = Vector3.LerpUnclamped(crown, hook, s);
                    at.y -= 0.05f * 4f * s * (1f - s);
                    _path[p] = at;
                }

                for (int p = 0; p < ChainPoints; p++)
                {
                    Strand(_chain[j], p, _path[p], Along(_path, p, ChainPoints),
                        Fade(_tint[top], 0.34f + 0.3f * _flash[top]), 0.004f);
                }
            }

            float finialY = FinialY + _offset[0] * 0.8f;
            for (int p = 0; p < StemPoints; p++)
            {
                float s = p / (float)(StemPoints - 1);
                float y = Mathf.Lerp(CrownY, finialY, s);
                float glow = 0f;
                for (int i = 0; i < Pulses; i++)
                {
                    if (_pulseAge[i] < 0f) continue;
                    float d = (y - Mathf.Lerp(CrownY, finialY, _pulseAge[i] / CascadeSeconds)) / 0.11f;
                    glow += _pulsePower[i] * Mathf.Exp(-d * d);
                }

                Color color = Color.LerpUnclamped(_tint[top], _tint[0], s);
                color = Color.LerpUnclamped(color, white, Mathf.Min(0.6f, glow * 0.6f));
                color.a = 0.3f + 0.8f * glow;
                Strand(_stem, p, new Vector3(0f, y, 0f), Vector3.down, color, 0.0065f + 0.016f * glow);
            }

            for (int i = 0; i < Pulses; i++)
            {
                bool live = _pulseAge[i] >= 0f;
                float s = live ? _pulseAge[i] / CascadeSeconds : 0f;
                Color color = Color.LerpUnclamped(Color.LerpUnclamped(_tint[top], _tint[0], s), white, 0.4f);
                color.a = live ? 0.9f * _pulsePower[i] : 0f;
                Spot(_pulseSpot[i], new Vector3(0f, Mathf.Lerp(CrownY, finialY, s), 0f), color, live ? 0.085f : 0f);
            }

            // A soft jewel at the crown rather than a star, so the cone does not read as a tree.
            Spot(_crown, crown, Fade(Color.LerpUnclamped(_tint[top], white, 0.3f), 0.95f + 0.5f * _flash[top]),
                0.085f + 0.03f * _treble + 0.03f * _flash[top]);
            var end = new Vector3(0f, finialY, 0f);
            Spot(_finialGlow, end, Fade(_tint[0], 0.12f + 0.45f * _finialFlash), 0.14f + 0.13f * _finialFlash);
            Spot(_finial, end, Fade(Color.LerpUnclamped(_tint[0], white, 0.25f), 0.85f + 0.6f * _finialFlash),
                0.075f + 0.055f * _finialFlash);
        }

        // One point of a stem strand. The direction need not be normalised.
        void Strand(int strand, int index, Vector3 position, Vector3 direction, Color color, float halfWidth)
        {
            int v = strand + index * 2;
            for (int edge = 0; edge < 2; edge++, v++)
            {
                _vertices[v].Position = position;
                _vertices[v].Direction = direction;
                _vertices[v].Color = color;
                _vertices[v].Uv.z = halfWidth;
            }
        }

        void Spot(int spot, Vector3 position, Color color, float radius)
        {
            for (int v = spot; v < spot + 4; v++)
            {
                _vertices[v].Position = position;
                _vertices[v].Color = color;
                _vertices[v].Uv.z = radius;
            }
        }

        // Direction of an open polyline at point i.
        static Vector3 Along(Vector3[] points, int i, int count)
        {
            int before = Mathf.Max(i - 1, 0);
            int after = Mathf.Min(i + 1, count - 1);
            return points[after] - points[before];
        }

        // ---- mesh: built once, never rebuilt ----

        Mesh BuildMesh()
        {
            _pending = new List<Vertex>(8192);
            _indices = new List<int>(16384);
            var random = new System.Random(7);

            for (int k = 0; k < Tiers; k++)
            {
                AddVeil(k);
                int previous = -1;
                for (int i = 0; i < RimPoints; i++)
                {
                    int point = AddStrandPoint(FamilyRim, k, i / (float)(RimPoints - 1), 0f, 0f);
                    if (i > 0) Link(previous, point);
                    previous = point;
                }
            }

            int needle = 0;
            for (int k = 0; k < Tiers; k++)
            {
                for (int j = 0; j < Fringe[k]; j++, needle++)
                {
                    float turn = j / (float)Fringe[k];
                    float phase = (float)random.NextDouble();
                    int top = AddStrandPoint(FamilyThread, k, turn, 0f, phase);
                    Link(top, AddStrandPoint(FamilyThread, k, turn, 1f, phase));
                    AddSpot(FamilyDrop, k, turn, 0f, phase, needle % 3 == 0);
                }
            }

            for (int g = 0; g < Tiers - 1; g++)
            {
                for (int j = 0; j < Swags; j++)
                {
                    int previous = -1;
                    for (int p = 0; p < SwagPoints; p++)
                    {
                        int point = AddStrandPoint(FamilySwag, g, j, p, 0f);
                        if (p > 0) Link(previous, point);
                        previous = point;
                    }
                }
            }

            for (int g = 0; g < Tiers - 1; g++)
            {
                for (int j = 0; j < Swags; j++)
                {
                    for (int p = 1; p < SwagPoints - 1; p++)
                    {
                        float phase = (float)random.NextDouble();
                        AddSpot(FamilyBead, g, j, p, phase, p - 1 == Beads / 2);
                    }
                }
            }

            // From here on the CPU writes the vertices every frame.
            _stemStart = _pending.Count;
            for (int i = 0; i < Chains; i++) _chain[i] = AddStemStrand(ChainPoints);
            _stem = AddStemStrand(StemPoints);
            _crown = AddSpot(FamilyStem, 0, 0f, 0f, 0f, false);
            _finialGlow = AddSpot(FamilyStem, 0, 0f, 0f, 0f, false);
            _finial = AddSpot(FamilyStem, 0, 0f, 0f, 0f, true);
            for (int i = 0; i < Pulses; i++) _pulseSpot[i] = AddSpot(FamilyStem, 0, 0f, 0f, 0f, false);

            _vertices = _pending.ToArray();
            var mesh = new Mesh { name = "Tiered Halos" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(_vertices.Length, Layout);
            mesh.SetVertexBufferData(_vertices, 0, 0, _vertices.Length, 0, Quiet);
            mesh.indexFormat = _vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetIndices(_indices.ToArray(), MeshTopology.Triangles, 0, false);
            // Fixed, snug bounds: the shader moves everything, so nothing is ever recalculated. The widest ring
            // swells to about 1.04, the hem hangs to about -0.98 and the crown glow reaches about +1.0.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2.16f, 2.06f, 2.16f));
            _pending = null;
            _indices = null;
            return mesh;
        }

        // A point of a strand: two vertices, one for each edge.
        int AddStrandPoint(float family, int tier, float turn, float step, float phase)
        {
            int first = _pending.Count;
            var slot = new Vector4(family, tier, turn, step);
            _pending.Add(new Vertex { Uv = new Vector4(-1f, 0f, phase, StrandKind), Slot = slot });
            _pending.Add(new Vertex { Uv = new Vector4(1f, 0f, phase, StrandKind), Slot = slot });
            return first;
        }

        // The quad between two consecutive points of a strand.
        void Link(int previous, int point)
        {
            _indices.Add(previous);
            _indices.Add(previous + 1);
            _indices.Add(point);
            _indices.Add(point);
            _indices.Add(previous + 1);
            _indices.Add(point + 1);
        }

        int AddStemStrand(int points)
        {
            int first = _pending.Count;
            for (int i = 0; i < points; i++)
            {
                int point = AddStrandPoint(FamilyStem, 0, 0f, 0f, 0f);
                if (i > 0) Link(point - 2, point);
            }

            return first;
        }

        // A soft round light, or a four-pointed glint: four corners.
        int AddSpot(float family, int tier, float turn, float step, float phase, bool glint)
        {
            int first = _pending.Count;
            float kind = glint ? GlintKind : DotKind;
            var slot = new Vector4(family, tier, turn, step);
            _pending.Add(new Vertex { Uv = new Vector4(-1f, -1f, phase, kind), Slot = slot });
            _pending.Add(new Vertex { Uv = new Vector4(1f, -1f, phase, kind), Slot = slot });
            _pending.Add(new Vertex { Uv = new Vector4(1f, 1f, phase, kind), Slot = slot });
            _pending.Add(new Vertex { Uv = new Vector4(-1f, 1f, phase, kind), Slot = slot });
            _indices.Add(first);
            _indices.Add(first + 2);
            _indices.Add(first + 1);
            _indices.Add(first);
            _indices.Add(first + 3);
            _indices.Add(first + 2);
            return first;
        }

        // The veil under a rim: a grid of columns round the tier by rows down the hem.
        void AddVeil(int tier)
        {
            int first = _pending.Count;
            for (int c = 0; c < VeilColumns; c++)
            {
                float turn = c / (float)(VeilColumns - 1);
                for (int r = 0; r < VeilRows; r++)
                {
                    _pending.Add(new Vertex
                    {
                        Uv = new Vector4(0f, 0f, 0f, SheetKind),
                        Slot = new Vector4(FamilyVeil, tier, turn, r)
                    });
                }
            }

            for (int c = 0; c < VeilColumns - 1; c++)
            {
                for (int r = 0; r < VeilRows - 1; r++)
                {
                    int v = first + c * VeilRows + r;
                    _indices.Add(v);
                    _indices.Add(v + 1);
                    _indices.Add(v + VeilRows);
                    _indices.Add(v + VeilRows);
                    _indices.Add(v + 1);
                    _indices.Add(v + VeilRows + 1);
                }
            }
        }

        // ---- small helpers (the same as the ring visuals use, kept here so this scene stands alone) ----

        static float Follow(float current, float target, float dt, float rise, float fall)
        {
            float tau = target > current ? rise : fall;
            return current + (target - current) * (1f - Mathf.Exp(-dt / tau));
        }

        static Color Fade(Color c, float strength)
        {
            c.a = strength;
            return c;
        }

        // The spectrum read at a continuous position (0 = lowest band, 1 = highest).
        static float BandAt(AudioFeatures features, float position)
        {
            int n = features.BandCount;
            if (n <= 0) return 0f;
            float x = Mathf.Clamp01(position) * (n - 1);
            int i = Mathf.Min((int)x, n - 1);
            int j = Mathf.Min(i + 1, n - 1);
            return Mathf.Lerp(features.Bands[i], features.Bands[j], x - i);
        }

        // Palette colour as linear light, with the darkest stops lifted (hue kept) so that no part of the
        // chandelier turns into an invisible dark sector in palettes such as Mono or Ember.
        static Color Tint(Palette palette, float t)
        {
            const float MinLuma = 0.4f;
            Color c = palette.Sample(Mathf.Clamp01(t));
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float luma = 0.3f * c.r + 0.55f * c.g + 0.15f * c.b;
            if (peak > 1e-3f && luma < MinLuma)
            {
                float boost = Mathf.Min(MinLuma / Mathf.Max(luma, 1e-3f), 1f / peak);
                c.r *= boost;
                c.g *= boost;
                c.b *= boost;
            }

            c.a = 1f;
            return CreatureDraw.ToVertex(c);
        }
    }
}
