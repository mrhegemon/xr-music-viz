using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A ring buffer of ballistic light streaks drawn in one call. Each streak is written once, when it is born;
    /// the CascadeStreaks shader then flies it under drag and gravity, stretches it from its tail to its head and
    /// cools its colour. Spawning allocates nothing; <see cref="Flush"/> uploads only the new streaks.
    /// </summary>
    sealed class CascadeStreaks
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 Origin;
            public Vector3 Velocity;
            public Vector4 Hot;
            public Vector4 Corner; // end (0 tail, 1 head), side (-1, 1), birth time, life
            public Vector4 Flight; // half width, tail seconds, drag, gravity
            public Vector4 Cool;
        }

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices |
                                      MeshUpdateFlags.DontNotifyMeshUsers;

        static readonly int ClockId = Shader.PropertyToID("_Clock");

        readonly Vertex[] _vertices;
        readonly int _capacity;
        Mesh _mesh;
        Material _material;
        int _next;
        int _dirtyFrom;
        int _dirtyCount;

        public CascadeStreaks(string name, int capacity, Transform parent, Material fallback, Bounds bounds)
        {
            _capacity = Mathf.Clamp(capacity, 1, 16000);
            _vertices = new Vertex[_capacity * 4];
            for (int i = 0; i < _capacity; i++)
            {
                for (int c = 0; c < 4; c++) _vertices[i * 4 + c].Corner = new Vector4(c < 2 ? 0f : 1f, (c & 1) == 0 ? -1f : 1f, 0f, 0f);
            }

            var indices = new ushort[_capacity * 6];
            for (int i = 0; i < _capacity; i++)
            {
                int v = i * 4;
                int o = i * 6;
                indices[o] = (ushort)v;
                indices[o + 1] = (ushort)(v + 1);
                indices[o + 2] = (ushort)(v + 2);
                indices[o + 3] = (ushort)(v + 2);
                indices[o + 4] = (ushort)(v + 1);
                indices[o + 5] = (ushort)(v + 3);
            }

            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(_vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4));
            _mesh.SetVertexBufferData(_vertices, 0, 0, _vertices.Length, 0, Quiet);
            _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            _mesh.SetIndexBufferData(indices, 0, 0, indices.Length, Quiet);
            _mesh.subMeshCount = 1;
            // With bounds recalculation off, Unity does not fill in the vertex range either.
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length) { vertexCount = _vertices.Length }, Quiet);
            _mesh.bounds = bounds;

            _material = OrbitalRamp.Create("XrMusicViz/CascadeStreaks", fallback);
            OrbitalRamp.Renderer(name, parent, _mesh, _material);
        }

        /// <summary>
        /// Launches one streak. Colours are linear (see <see cref="OrbitalRamp.Linear"/>); hot.w is the opacity.
        /// </summary>
        public void Spawn(Vector3 origin, Vector3 velocity, Vector4 hot, Vector4 cool, float halfWidth, float tailSeconds,
            float birth, float life, float drag, float gravity)
        {
            int slot = _next;
            _next = (_next + 1) % _capacity;
            if (_dirtyCount == 0) _dirtyFrom = slot;
            if (_dirtyCount < _capacity) _dirtyCount++;

            int v = slot * 4;
            var flight = new Vector4(halfWidth, tailSeconds, drag, gravity);
            for (int c = 0; c < 4; c++)
            {
                _vertices[v + c].Origin = origin;
                _vertices[v + c].Velocity = velocity;
                _vertices[v + c].Hot = hot;
                _vertices[v + c].Corner.z = birth;
                _vertices[v + c].Corner.w = life;
                _vertices[v + c].Flight = flight;
                _vertices[v + c].Cool = cool;
            }
        }

        /// <summary>Uploads what was spawned and moves the shader's clock.</summary>
        public void Flush(float clock)
        {
            if (_dirtyCount > 0)
            {
                if (_dirtyCount >= _capacity)
                {
                    _mesh.SetVertexBufferData(_vertices, 0, 0, _vertices.Length, 0, Quiet);
                }
                else
                {
                    int first = Mathf.Min(_dirtyCount, _capacity - _dirtyFrom);
                    _mesh.SetVertexBufferData(_vertices, _dirtyFrom * 4, _dirtyFrom * 4, first * 4, 0, Quiet);
                    int rest = _dirtyCount - first;
                    if (rest > 0) _mesh.SetVertexBufferData(_vertices, 0, 0, rest * 4, 0, Quiet);
                }

                _dirtyCount = 0;
            }

            _material.SetFloat(ClockId, clock);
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
