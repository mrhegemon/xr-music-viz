using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Comet Halo's one mesh and material (one draw call). Every piece of the piece is built once, as vertices that
    /// only say what they are (a tail, a head layer, a band, a grain of dust, a shock ring, a layer of the sun) and
    /// where on it they sit; XrMusicViz/CometHalo places them each frame from the uniform arrays the visual fills in,
    /// so the CPU never writes a vertex except when it spawns a spark. The sparks are a ring buffer at the end of
    /// the vertex buffer, flown on the GPU like the Canopy's drops. Spawning allocates nothing.
    /// </summary>
    sealed class CometHaloMesh
    {
        public const int Rings = 3;
        public const int PerRing = 4;
        public const int Comets = Rings * PerRing;
        public const int Shocks = 3;
        public const int SunLayers = 6;
        public const int Sparks = 192;

        const int TailPoints = 40;
        const int GasPoints = 12;
        const int GuidePoints = 97;
        const int ShockPoints = 65;
        const int DustPerRing = 28;

        // Kinds of piece, the same numbers as in XrCometHalo.shader.
        const float KindTail = 1f;
        const float KindGas = 2f;
        const float KindHead = 3f;
        const float KindGuide = 4f;
        const float KindDust = 5f;
        const float KindShock = 6f;
        const float KindSun = 7f;
        const float KindSpark = 8f;

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 Position; // spark: where it was born
            public Vector3 Normal;   // spark: its velocity
            public Vector4 Color;    // spark: its light and strength
            public Vector4 A;        // x, y: where on the piece, z: which one, w: kind
            public Vector4 B;        // head: layer; dust: phase, radius, size, speed; spark: birth, life, size, drag
        }

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices |
                                      MeshUpdateFlags.DontNotifyMeshUsers;

        readonly List<Vertex> _build = new List<Vertex>();
        readonly List<ushort> _indices = new List<ushort>();
        Vertex[] _vertices;
        int _sparkFirst;
        int _sparkNext;
        int _dirtyFrom;
        int _dirtyCount;
        Mesh _mesh;
        Material _material;

        /// <summary>The material the visual writes its uniform arrays to.</summary>
        public Material Material => _material;

        public CometHaloMesh(string name, Transform parent, Material fallback, Bounds bounds, uint seed)
        {
            var random = new FlockRandom(seed);

            for (int c = 0; c < Comets; c++) Strip(KindTail, c, TailPoints);
            for (int c = 0; c < Comets; c++) Strip(KindGas, c, GasPoints);
            for (int c = 0; c < Comets; c++)
            {
                for (int layer = 0; layer < 3; layer++) Sprite(KindHead, c, new Vector4(layer, 0f, 0f, 0f));
            }

            for (int r = 0; r < Rings; r++) Strip(KindGuide, r, GuidePoints);
            for (int r = 0; r < Rings; r++)
            {
                for (int n = 0; n < DustPerRing; n++)
                {
                    // Spread round the orbit, a little inside or outside it, each at its own pace.
                    float phase = (n + random.Next()) / DustPerRing * Mathf.PI * 2f;
                    Sprite(KindDust, r, new Vector4(phase, random.Range(-0.05f, 0.05f), random.Range(0.011f, 0.024f),
                        random.Range(0.55f, 1f)));
                }
            }

            for (int s = 0; s < Shocks; s++) Strip(KindShock, s, ShockPoints);
            for (int l = 0; l < SunLayers; l++) Sprite(KindSun, l, Vector4.zero);

            _sparkFirst = _build.Count;
            for (int s = 0; s < Sparks; s++) Sprite(KindSpark, s, Vector4.zero);

            _vertices = _build.ToArray();
            ushort[] indices = _indices.ToArray();
            _build.Clear();
            _indices.Clear();

            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(_vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
            _mesh.SetVertexBufferData(_vertices, 0, 0, _vertices.Length, 0, Quiet);
            _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            _mesh.SetIndexBufferData(indices, 0, 0, indices.Length, Quiet);
            _mesh.subMeshCount = 1;
            // With bounds recalculation off, Unity does not fill in the vertex range either.
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length) { vertexCount = _vertices.Length }, Quiet);
            _mesh.bounds = bounds;

            _material = OrbitalRamp.Create("XrMusicViz/CometHalo", fallback);
            OrbitalRamp.Renderer(name, parent, _mesh, _material);
        }

        // A ribbon: two vertices a point, one on each side.
        void Strip(float kind, float id, int points)
        {
            int first = _build.Count;
            for (int p = 0; p < points; p++)
            {
                float t = p / (float)(points - 1);
                _build.Add(new Vertex { A = new Vector4(t, -1f, id, kind) });
                _build.Add(new Vertex { A = new Vector4(t, 1f, id, kind) });
            }

            for (int p = 0; p < points - 1; p++)
            {
                int v = first + p * 2;
                _indices.Add((ushort)v);
                _indices.Add((ushort)(v + 1));
                _indices.Add((ushort)(v + 2));
                _indices.Add((ushort)(v + 2));
                _indices.Add((ushort)(v + 1));
                _indices.Add((ushort)(v + 3));
            }
        }

        // A square that the shader turns to face the viewer.
        void Sprite(float kind, float id, Vector4 b)
        {
            int first = _build.Count;
            for (int c = 0; c < 4; c++)
                _build.Add(new Vertex { A = new Vector4(c < 2 ? -1f : 1f, (c & 1) == 0 ? -1f : 1f, id, kind), B = b });
            _indices.Add((ushort)first);
            _indices.Add((ushort)(first + 1));
            _indices.Add((ushort)(first + 2));
            _indices.Add((ushort)(first + 2));
            _indices.Add((ushort)(first + 1));
            _indices.Add((ushort)(first + 3));
        }

        /// <summary>
        /// Launches one spark that flies out from <paramref name="origin"/> at <paramref name="velocity"/> and slows
        /// down by <paramref name="drag"/> a second. <paramref name="light"/> is linear and may exceed 1; its alpha
        /// is the strength. <paramref name="birth"/> is on the clock given to <see cref="Flush"/>.
        /// </summary>
        public void Spark(Vector3 origin, Vector3 velocity, Color light, float size, float birth, float life, float drag)
        {
            int slot = _sparkNext;
            _sparkNext = (_sparkNext + 1) % Sparks;
            if (_dirtyCount == 0) _dirtyFrom = slot;
            if (_dirtyCount < Sparks) _dirtyCount++;

            int v = _sparkFirst + slot * 4;
            var color = new Vector4(light.r, light.g, light.b, light.a);
            var b = new Vector4(birth, life, size, drag);
            for (int c = 0; c < 4; c++)
            {
                _vertices[v + c].Position = origin;
                _vertices[v + c].Normal = velocity;
                _vertices[v + c].Color = color;
                _vertices[v + c].B = b;
            }
        }

        /// <summary>Uploads the sparks spawned since the last call.</summary>
        public void Flush()
        {
            if (_dirtyCount == 0 || _mesh == null) return;
            if (_dirtyCount >= Sparks)
            {
                _mesh.SetVertexBufferData(_vertices, _sparkFirst, _sparkFirst, Sparks * 4, 0, Quiet);
            }
            else
            {
                int first = Mathf.Min(_dirtyCount, Sparks - _dirtyFrom);
                int at = _sparkFirst + _dirtyFrom * 4;
                _mesh.SetVertexBufferData(_vertices, at, at, first * 4, 0, Quiet);
                int rest = _dirtyCount - first;
                if (rest > 0) _mesh.SetVertexBufferData(_vertices, _sparkFirst, _sparkFirst, rest * 4, 0, Quiet);
            }

            _dirtyCount = 0;
        }

        public void Destroy()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }
    }
}
