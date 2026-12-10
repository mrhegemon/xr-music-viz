using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A lantern woven from arcs: two rings joined by two families of arcs that twist against each other. The
    /// spectrum and the mids push the weave out from a narrow waist into a full barrel, every kick swells the
    /// lantern, lights a broad glow in its body and fires bright packets that spiral down all the arcs at once
    /// and kick the lower ring wide when they land, and the highs throw jagged sparks across the mouth of the
    /// lantern from bead to bead. One static mesh, one draw call: the weave itself is worked out in the vertex
    /// shader (XrMusicViz/ArcLattice) from a few uniforms, so a tick only writes a handful of vectors.
    /// </summary>
    public sealed class ArcLatticeVisual : VisualBase
    {
        const int Nodes = 16;
        const int Arcs = Nodes * 2;
        const int ArcPoints = 37;               // 36 steps, so the crossings fall exactly on points
        const int Crossings = 5;
        const int RingPoints = 97;
        const int Spokes = 8;
        const int SpokePoints = 9;
        const int Packets = 4;
        const int Sparks = 5;
        const int SparkPoints = 14;
        const int Levels = 25;                  // the music from the lowest note to the highest; the shader wraps it round
        const int LevelVectors = 7;             // four levels to a vector
        const int RampStops = 13;
        const int Slots = 13;
        const float Twist = 3f * Mathf.PI * 2f / Nodes;
        const float TopRadius = 0.7f;
        const float BottomRadius = 0.55f;
        const float TopY = 0.56f;
        const float BottomY = -0.58f;
        const float RunSeconds = 0.28f;
        const float Turn = Mathf.PI * 2f;

        // What a vertex of the mesh is, and the shader's way of reading it (see XrArcLattice.shader).
        const float StrandKind = 0f;
        const float DotKind = 1f;
        const float GlintKind = 2f;
        const float BodyKind = 3f;
        const float RoleArc = 0f;
        const float RoleRing = 1f;
        const float RoleRib = 2f;
        const float RoleSpark = 3f;
        const float RoleKnot = 4f;
        const float RoleTopBead = 5f;
        const float RoleLowBead = 6f;
        const float RoleSlot = 7f;

        const int SlotTopRing = 0;
        const int SlotTopEdge = 1;
        const int SlotLowRing = 2;
        const int SlotLowEdge = 3;
        const int SlotCap = 4;
        const int SlotKeel = 5;
        const int SlotTopBead = 6;
        const int SlotLowBead = 7;
        const int SlotApex = 8;
        const int SlotFinialGlow = 9;
        const int SlotFinial = 10;
        const int SlotBody = 11;
        const int SlotSpark = 12;

        static readonly int YawId = Shader.PropertyToID("_Yaw");
        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int MoodId = Shader.PropertyToID("_Mood");
        static readonly int SpectrumId = Shader.PropertyToID("_Spectrum");
        static readonly int PacketId = Shader.PropertyToID("_Packet");
        static readonly int RampId = Shader.PropertyToID("_Ramp");
        static readonly int ChargeId = Shader.PropertyToID("_Charge");
        static readonly int SparkId = Shader.PropertyToID("_Spark");
        static readonly int SlotId = Shader.PropertyToID("_Slot");
        static readonly int SlotColorId = Shader.PropertyToID("_SlotColor");

        [StructLayout(LayoutKind.Sequential)]
        struct LatticeVertex
        {
            public Vector3 A;           // parameters a, b, c
            public Vector4 Corner;      // corner x, corner y, kind, role
            public Vector4 B;           // parameters d, e, f, g
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4)
        };

        readonly float[] _levels = new float[LevelVectors * 4];     // eased, zero past the last level
        readonly float[] _target = new float[Levels];
        readonly float[] _scratch = new float[Levels];
        readonly float[] _knotPhase = new float[Nodes * Crossings];
        readonly float[] _charge = new float[Nodes];                // a bead lights while a spark touches it
        readonly int[] _sparkFrom = new int[Sparks];
        readonly int[] _sparkStep = new int[Sparks];
        readonly float[] _sparkLife = new float[Sparks];
        readonly float[] _packetAge = new float[Packets];
        readonly float[] _packetPower = new float[Packets];
        readonly bool[] _packetLanded = new bool[Packets];

        readonly Vector4[] _levelVectors = new Vector4[LevelVectors];
        readonly Vector4[] _packetVectors = new Vector4[Packets];
        readonly Vector4[] _ramp = new Vector4[RampStops];
        readonly Vector4[] _chargeVectors = new Vector4[Nodes / 4];
        readonly Vector4[] _sparkVectors = new Vector4[Sparks];
        readonly Vector4[] _slot = new Vector4[Slots];
        readonly Vector4[] _slotColor = new Vector4[Slots];

        Mesh _mesh;
        Material _material;
        System.Random _random;
        Palette _palette;
        Color _top, _low, _body, _sparkTint;

        float _time;
        float _quiet;
        float _bass;
        float _mid;
        float _treble;
        float _energy;
        float _swell;
        float _spin;
        float _kick;            // how far the lower ring is flung out, as a fraction of its radius
        float _kickSpeed;
        float _landing;
        float _idle;
        float _calm;            // phase of the slow ripple the silhouette settles into when it is quiet

        public override string Name => "Arc Lattice";

        public override VisualFraming Framing => new VisualFraming(1.1f, 0f, 20f);

        protected override void OnBuild()
        {
            _time = _quiet = _bass = _mid = _treble = _energy = _swell = _spin = _kick = _kickSpeed = _landing = _calm = 0f;
            _idle = 0.8f;
            _palette = null;
            System.Array.Clear(_levels, 0, _levels.Length);
            System.Array.Clear(_sparkLife, 0, Sparks);
            System.Array.Clear(_charge, 0, Nodes);
            for (int i = 0; i < Packets; i++) _packetAge[i] = -1f;
            _random = new System.Random(32);
            for (int i = 0; i < _knotPhase.Length; i++) _knotPhase[i] = (float)_random.NextDouble();

            Shader shader = Shader.Find("XrMusicViz/ArcLattice");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/ArcLattice is missing.");
                return;
            }

            _material = new Material(shader) { name = "Arc Lattice" };
            _mesh = BuildMesh();
            var go = new GameObject("Arc Lattice");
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
            _calm = Mathf.Repeat(_calm + dt * 0.9f, Turn);

            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _quiet = RingLightMesh.Follow(_quiet, silent ? 1f : 0f, dt, 0.7f, 0.15f);
            _bass = RingLightMesh.Follow(_bass, silent ? 0f : features.Bass, dt, 0.05f, 0.3f);
            _mid = RingLightMesh.Follow(_mid, silent ? 0f : features.Mid, dt, 0.06f, 0.3f);
            _treble = RingLightMesh.Follow(_treble, silent ? 0f : features.Treble, dt, 0.04f, 0.25f);
            _energy = RingLightMesh.Follow(_energy, silent ? 0f : features.Energy, dt, 0.5f, 1.2f);
            _swell = RingLightMesh.Follow(_swell, bassHit, dt, 0.03f, 0.2f);
            _spin = Mathf.Repeat(_spin + dt * (8f + 4f * _bass), 360f);

            if (!ReferenceEquals(palette, _palette)) Recolour(palette);
            ShapeSpectrum(features, dt);
            Packet(features, silent, dt);
            Spring(dt);
            UpdateSparks(features, silent, trebleHit, dt);

            // The belly swells on every kick, straight away; the packets bring the lower ring's answer a moment later.
            float push = -0.12f + 0.1f * _mid + 0.07f * midHit + 0.11f * _swell + 0.03f * Mathf.Sin(_time * 1.1f) * _quiet;
            float lowRadius = BottomRadius * (1f + _kick);
            float lowY = BottomY - 0.05f * _bass;
            float sparkle = Mathf.Min(1.2f, 0.15f + 1.1f * _treble + 0.9f * trebleHit);
            float gain = 0.85f + 0.3f * _energy;
            FillSlots(lowRadius, lowY);

            float yaw = _spin * Mathf.Deg2Rad;
            _material.SetVector(YawId, new Vector4(Mathf.Sin(yaw), Mathf.Cos(yaw), 0f, 0f));
            _material.SetVector(ShapeId, new Vector4(push, lowRadius, lowY, _quiet));
            _material.SetVector(MoodId, new Vector4(Mathf.Repeat(_time, 600f), sparkle, gain, _calm));
            _material.SetVectorArray(SpectrumId, _levelVectors);
            _material.SetVectorArray(PacketId, _packetVectors);
            _material.SetVectorArray(RampId, _ramp);
            _material.SetVectorArray(ChargeId, _chargeVectors);
            _material.SetVectorArray(SparkId, _sparkVectors);
            _material.SetVectorArray(SlotId, _slot);
            _material.SetVectorArray(SlotColorId, _slotColor);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
            _random = null;
            _palette = null;
        }

        // The palette as linear light, sampled often enough that every stop of every palette lands on a sample.
        void Recolour(Palette palette)
        {
            _palette = palette;
            for (int i = 0; i < RampStops; i++)
            {
                Color c = RingLightMesh.Tint(palette, i / (float)(RampStops - 1));
                _ramp[i] = new Vector4(c.r, c.g, c.b, 1f);
            }

            _top = RingLightMesh.Tint(palette, 1f);
            _low = RingLightMesh.Tint(palette, 0.08f);
            _body = RingLightMesh.Tint(palette, 0.55f);
            _sparkTint = Color.LerpUnclamped(_top, Color.white, 0.55f);
        }

        // The spectrum wrapped twice round the lantern and mirrored (so every side has lows and highs) only has
        // 25 distinct levels; they are blurred and eased here and the shader lays them round the lantern.
        void ShapeSpectrum(AudioFeatures features, float dt)
        {
            float ease = 1f - Mathf.Exp(-dt * 18f);
            for (int i = 0; i < Levels; i++)
            {
                float s = i / (float)(Levels - 1);
                float at = s * (RingLightMesh.UsefulSpectrum - 0.04f);
                _target[i] = Mathf.Clamp01(VisualUtil.BandRange(features, at - 0.03f, at + 0.05f) * (1f + 0.35f * s));
            }

            // Blurred, so the arcs bend smoothly instead of kinking at every band. The ends mirror.
            for (int pass = 0; pass < 5; pass++)
            {
                Blur(_target, _scratch);
                Blur(_scratch, _target);
            }

            for (int i = 0; i < Levels; i++) _levels[i] += (_target[i] - _levels[i]) * ease;
            for (int v = 0; v < LevelVectors; v++)
            {
                int i = v * 4;
                _levelVectors[v] = new Vector4(_levels[i], _levels[i + 1], _levels[i + 2], _levels[i + 3]);
            }
        }

        static void Blur(float[] from, float[] to)
        {
            const int Last = Levels - 1;
            to[0] = 0.5f * from[0] + 0.5f * from[1];
            for (int i = 1; i < Last; i++) to[i] = 0.25f * from[i - 1] + 0.5f * from[i] + 0.25f * from[i + 1];
            to[Last] = 0.5f * from[Last] + 0.5f * from[Last - 1];
        }

        void Packet(AudioFeatures features, bool silent, float dt)
        {
            _landing *= Mathf.Exp(-dt / 0.22f);
            for (int i = 0; i < Packets; i++)
            {
                if (_packetAge[i] < 0f) continue;
                _packetAge[i] += dt;
                if (!_packetLanded[i] && _packetAge[i] >= RunSeconds)
                {
                    _packetLanded[i] = true;
                    _kickSpeed += 3.4f * _packetPower[i];
                    _landing = Mathf.Max(_landing, _packetPower[i]);
                }

                if (_packetAge[i] > RunSeconds * 1.5f) _packetAge[i] = -1f;
            }

            if (features.Beat && !silent) Fire(0.55f + 0.45f * features.BeatStrength);
            else if (silent)
            {
                _idle -= dt;
                if (_idle <= 0f)
                {
                    _idle = 3.2f;
                    Fire(0.28f);
                }
            }

            for (int i = 0; i < Packets; i++)
            {
                _packetVectors[i] = _packetAge[i] < 0f
                    ? Vector4.zero
                    : new Vector4(_packetAge[i] / RunSeconds, _packetPower[i], 0f, 0f);
            }
        }

        void Fire(float power)
        {
            int slot = 0;
            float oldest = -1f;
            for (int i = 0; i < Packets; i++)
            {
                float age = _packetAge[i] < 0f ? float.MaxValue : _packetAge[i];
                if (age > oldest)
                {
                    oldest = age;
                    slot = i;
                }
            }

            _packetAge[slot] = 0f;
            _packetPower[slot] = power;
            _packetLanded[slot] = false;

            // The lower ring answers a little at once, and again, harder, when the packet lands.
            _kickSpeed += 1.3f * power;
            _landing = Mathf.Max(_landing, 0.4f * power);
        }

        void Spring(float dt)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / steps;
            for (int s = 0; s < steps; s++)
            {
                _kickSpeed += (-340f * _kick - 11f * _kickSpeed) * h;
                _kick += _kickSpeed * h;
            }

            _kick = Mathf.Clamp(_kick, -0.12f, 0.24f);
        }

        // Treble: jagged bolts of light that leap across the mouth of the lantern from bead to bead.
        void UpdateSparks(AudioFeatures features, bool silent, float trebleHit, float dt)
        {
            if (features.TrebleBeat && !silent)
            {
                int wanted = 2 + (_treble > 0.35f ? 1 : 0);
                for (int i = 0; i < Sparks && wanted > 0; i++)
                {
                    if (_sparkLife[i] > 0f) continue;
                    _sparkLife[i] = 0.2f;
                    _sparkFrom[i] = _random.Next(Nodes);
                    _sparkStep[i] = 4 + _random.Next(7);
                    wanted--;
                }
            }

            float fall = Mathf.Exp(-dt / 0.12f);
            for (int n = 0; n < Nodes; n++) _charge[n] *= fall;
            for (int i = 0; i < Sparks; i++)
            {
                _sparkLife[i] -= dt;
                bool live = _sparkLife[i] > 0f;
                float strength = live ? Mathf.Sqrt(Mathf.Clamp01(_sparkLife[i] / 0.2f)) : 0f;
                int start = _sparkFrom[i];
                int end = (start + _sparkStep[i]) % Nodes;
                if (live)
                {
                    _charge[start] = Mathf.Max(_charge[start], strength);
                    _charge[end] = Mathf.Max(_charge[end], strength);
                }

                _sparkVectors[i] = new Vector4(start * Turn / Nodes, end * Turn / Nodes, strength * (1.3f + 0.5f * trebleHit), 0f);
            }

            for (int v = 0; v < Nodes / 4; v++)
            {
                int n = v * 4;
                _chargeVectors[v] = new Vector4(_charge[n], _charge[n + 1], _charge[n + 2], _charge[n + 3]);
            }
        }

        void SetSlot(int i, float x, float y, float z, Color color, float strength)
        {
            _slot[i] = new Vector4(x, y, z, 0f);
            _slotColor[i] = new Vector4(color.r, color.g, color.b, strength);
        }

        // The look of the rings, rib and single lights, which the shader reads as slots.
        void FillSlots(float lowRadius, float lowY)
        {
            Color white = Color.white;
            float flare = Mathf.Min(1f, _landing);
            SetSlot(SlotTopRing, TopRadius, TopY, 0.018f, _top, 0.75f + 0.25f * _treble);
            SetSlot(SlotTopEdge, TopRadius + 0.045f, TopY + 0.035f, 0.0075f, _top, 0.3f + 0.25f * _treble);
            SetSlot(SlotLowRing, lowRadius, lowY, 0.019f + 0.022f * flare, Color.LerpUnclamped(_low, white, 0.3f * flare),
                0.75f + 0.6f * flare);
            SetSlot(SlotLowEdge, lowRadius * (1f + 0.08f + 0.16f * flare), lowY - 0.03f, 0.0075f, _low, 0.25f + 0.5f * flare);
            SetSlot(SlotCap, 0f, 0f, 0f, _top, 0.28f);
            SetSlot(SlotKeel, 0f, 0f, 0f, _low, 0.28f + 0.4f * flare);
            SetSlot(SlotTopBead, 0f, 0f, 0f, _top, 1f);
            SetSlot(SlotLowBead, 0f, 0f, 0.028f + 0.03f * flare, Color.LerpUnclamped(_low, white, 0.2f + 0.4f * flare), 0.65f + 0.5f * flare);
            SetSlot(SlotApex, 0f, TopY + 0.31f, 0.07f + 0.03f * _treble, Color.LerpUnclamped(_top, white, 0.3f), 0.75f + 0.3f * _treble);
            SetSlot(SlotFinialGlow, 0f, lowY - 0.27f, 0.13f + 0.13f * flare, _low, 0.12f + 0.45f * flare);
            SetSlot(SlotFinial, 0f, lowY - 0.27f, 0.065f + 0.055f * flare, Color.LerpUnclamped(_low, white, 0.25f), 0.75f + 0.5f * flare);
            // A broad soft body of light for the wire to hang in: faint at rest, and every kick lights it.
            SetSlot(SlotBody, 0f, 0f, 0.6f, _body, 0.045f + 0.15f * _bass + 0.22f * _swell);
            SetSlot(SlotSpark, 0f, 0f, 0.016f, _sparkTint, 1f);
        }

        // The mesh never changes after this: every point says what it is and the shader places and lights it.
        Mesh BuildMesh()
        {
            var vertices = new List<LatticeVertex>(4096);
            var indices = new List<int>(12288);

            for (int a = 0; a < Arcs; a++)
            {
                bool first = a < Nodes;
                float start = a % Nodes * Turn / Nodes;
                float twist = first ? Twist : -Twist;
                int from = vertices.Count;
                for (int p = 0; p < ArcPoints; p++)
                {
                    float u = p / (float)(ArcPoints - 1);
                    float before = Mathf.Max(0f, (p - 1) / (float)(ArcPoints - 1));
                    float after = Mathf.Min(1f, (p + 1) / (float)(ArcPoints - 1));
                    AddStrandPoint(vertices, RoleArc, new Vector3(start, twist, u), new Vector4(before, after, first ? 0f : 1f, 0f));
                }

                CloseStrand(indices, from, ArcPoints);
            }

            for (int slot = SlotTopRing; slot <= SlotLowEdge; slot++)
            {
                int from = vertices.Count;
                for (int i = 0; i < RingPoints; i++)
                {
                    float angle = i / (float)(RingPoints - 1) * Turn;
                    AddStrandPoint(vertices, RoleRing, new Vector3(slot, angle, 0f), Vector4.zero);
                }

                CloseStrand(indices, from, RingPoints);
            }

            for (int i = 0; i < Spokes; i++)
            {
                for (int keel = 0; keel < 2; keel++)
                {
                    float angle = i * Turn / Spokes + keel * (Turn / Nodes);
                    int from = vertices.Count;
                    for (int p = 0; p < SpokePoints; p++)
                    {
                        AddStrandPoint(vertices, RoleRib, new Vector3(keel, angle, p / (float)(SpokePoints - 1)), Vector4.zero);
                    }

                    CloseStrand(indices, from, SpokePoints);
                }
            }

            for (int i = 0; i < Sparks; i++)
            {
                // Two strands to a bolt: its thin white-hot core, then a wider fainter glow along the same path.
                for (int aura = 0; aura < 2; aura++)
                {
                    int from = vertices.Count;
                    for (int p = 0; p < SparkPoints; p++)
                    {
                        AddStrandPoint(vertices, RoleSpark, new Vector3(i, p, 0f), new Vector4(aura, 0f, 0f, 0f));
                    }

                    CloseStrand(indices, from, SparkPoints);
                }
            }

            // Knots where the two families cross.
            int knot = 0;
            for (int n = 0; n < Nodes; n++)
            {
                for (int k = 1; k <= Crossings; k++, knot++)
                {
                    float u = k / (float)(Crossings + 1);
                    AddSpot(vertices, indices, DotKind, RoleKnot, new Vector3(n * Turn / Nodes + Twist * u, u, _knotPhase[knot]));
                }
            }

            for (int n = 0; n < Nodes; n++)
            {
                AddSpot(vertices, indices, GlintKind, RoleTopBead, new Vector3(n * Turn / Nodes, n, 0f));
                AddSpot(vertices, indices, DotKind, RoleLowBead, new Vector3(n * Turn / Nodes + Twist, 0f, 0f));
            }

            AddSpot(vertices, indices, GlintKind, RoleSlot, new Vector3(SlotApex, 0f, 0f));
            AddSpot(vertices, indices, DotKind, RoleSlot, new Vector3(SlotFinialGlow, 0f, 0f));
            AddSpot(vertices, indices, GlintKind, RoleSlot, new Vector3(SlotFinial, 0f, 0f));
            AddSpot(vertices, indices, BodyKind, RoleSlot, new Vector3(SlotBody, 0f, 0f));

            var mesh = new Mesh { name = "Arc Lattice" };
            LatticeVertex[] data = vertices.ToArray();
            mesh.indexFormat = data.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertexBufferParams(data.Length, Layout);
            mesh.SetVertexBufferData(data, 0, 0, data.Length);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            // Fixed, snug bounds: the lantern is turned by the shader, so nothing moves outside them.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2.1f, 2.1f, 2.1f));
            return mesh;
        }

        static void AddStrandPoint(List<LatticeVertex> vertices, float role, Vector3 a, Vector4 b)
        {
            vertices.Add(new LatticeVertex { A = a, Corner = new Vector4(-1f, 0f, StrandKind, role), B = b });
            vertices.Add(new LatticeVertex { A = a, Corner = new Vector4(1f, 0f, StrandKind, role), B = b });
        }

        static void CloseStrand(List<int> indices, int first, int points)
        {
            for (int i = 1; i < points; i++)
            {
                int v = first + (i - 1) * 2;
                indices.Add(v);
                indices.Add(v + 1);
                indices.Add(v + 2);
                indices.Add(v + 2);
                indices.Add(v + 1);
                indices.Add(v + 3);
            }
        }

        static void AddSpot(List<LatticeVertex> vertices, List<int> indices, float kind, float role, Vector3 a)
        {
            int first = vertices.Count;
            vertices.Add(new LatticeVertex { A = a, Corner = new Vector4(-1f, -1f, kind, role) });
            vertices.Add(new LatticeVertex { A = a, Corner = new Vector4(1f, -1f, kind, role) });
            vertices.Add(new LatticeVertex { A = a, Corner = new Vector4(1f, 1f, kind, role) });
            vertices.Add(new LatticeVertex { A = a, Corner = new Vector4(-1f, 1f, kind, role) });
            indices.Add(first);
            indices.Add(first + 2);
            indices.Add(first + 1);
            indices.Add(first);
            indices.Add(first + 3);
            indices.Add(first + 2);
        }
    }
}
