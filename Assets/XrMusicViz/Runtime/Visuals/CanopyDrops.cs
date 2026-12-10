using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Particle Cascade Canopy's own copy of <see cref="CascadeStreaks"/>: a ring buffer of ballistic streaks drawn in
    /// one call, each written once at birth and flown on the GPU. It differs from the shared one in what a streak
    /// carries: a hem (a height in the visual's own space at which it has faded out, so a pour can end at one soft
    /// lower edge), a place on the app palette at launch and at the end (it cools as it falls), a whiteness at
    /// launch and a weight for the soft halo round it. Spawning allocates nothing; <see cref="Flush"/> uploads only
    /// the new streaks.
    /// </summary>
    sealed class CanopyDrops
    {
        /// <summary>Hem value for a streak that fades by age only.</summary>
        public const float NoHem = -100f;

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 Origin;
            public Vector3 Velocity;
            public Vector4 Hot;    // palette position at launch, at the end, whiteness at launch, opacity
            public Vector4 Corner; // end (0 tail, 1 head), side (-1, 1), birth time, life
            public Vector4 Flight; // half width, tail seconds, drag, gravity
            public Vector4 Extra;  // weight of the halo, -, -, hem height
        }

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices |
                                      MeshUpdateFlags.DontNotifyMeshUsers;

        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int RiseId = Shader.PropertyToID("_Rise");
        static readonly int HemSoftId = Shader.PropertyToID("_HemSoft");
        static readonly int BloomId = Shader.PropertyToID("_Bloom");
        static readonly int SpreadId = Shader.PropertyToID("_Spread");
        static readonly int CueFarId = Shader.PropertyToID("_CueFar");
        static readonly int CueNearId = Shader.PropertyToID("_CueNear");
        static readonly int RampId = Shader.PropertyToID("_Ramp");

        readonly Vertex[] _vertices;
        readonly int _capacity;
        Mesh _mesh;
        Material _material;
        int _next;
        int _dirtyFrom;
        int _dirtyCount;

        /// <param name="riseSeconds">How long a new streak takes to reach full brightness.</param>
        /// <param name="hemSoft">Metres above its hem over which a streak fades out.</param>
        /// <param name="bloom">Strength of the halo round a streak, relative to the streak.</param>
        /// <param name="spread">Reach of that halo in half widths of the streak.</param>
        /// <param name="cueFar">Brightness of the far side of the piece.</param>
        /// <param name="cueNear">Brightness of the near side.</param>
        public CanopyDrops(string name, int capacity, Transform parent, Material fallback, Bounds bounds,
            float riseSeconds, float hemSoft, float bloom, float spread, float cueFar, float cueNear)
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

            _material = OrbitalRamp.Create("XrMusicViz/CanopyDrops", fallback);
            _material.SetFloat(RiseId, riseSeconds);
            _material.SetFloat(HemSoftId, hemSoft);
            _material.SetFloat(BloomId, bloom);
            _material.SetFloat(SpreadId, spread);
            _material.SetFloat(CueFarId, cueFar);
            _material.SetFloat(CueNearId, cueNear);
            OrbitalRamp.Renderer(name, parent, _mesh, _material);
        }

        /// <summary>The app palette as <see cref="OrbitalRamp.Size"/> linear colours (see <see cref="OrbitalRamp.Fill"/>).</summary>
        public void SetRamp(Vector4[] ramp)
        {
            if (_material != null) _material.SetVectorArray(RampId, ramp);
        }

        /// <summary>
        /// Launches one streak. <paramref name="rampFrom"/> and <paramref name="rampTo"/> are places on the palette (0..1)
        /// at launch and at the end of the fall, <paramref name="white"/> how much white it starts with, and
        /// <paramref name="halo"/> the weight of the soft glow round it (0 for none). <paramref name="hem"/> is the
        /// height (object space) at which the streak has faded out, or <see cref="NoHem"/>.
        /// </summary>
        public void Spawn(Vector3 origin, Vector3 velocity, float rampFrom, float rampTo, float white, float opacity, float halo,
            float halfWidth, float tailSeconds, float birth, float life, float drag, float gravity, float hem = NoHem)
        {
            int slot = _next;
            _next = (_next + 1) % _capacity;
            if (_dirtyCount == 0) _dirtyFrom = slot;
            if (_dirtyCount < _capacity) _dirtyCount++;

            int v = slot * 4;
            var hot = new Vector4(rampFrom, rampTo, white, opacity);
            var flight = new Vector4(halfWidth, tailSeconds, drag, gravity);
            var extra = new Vector4(halo, 0f, 0f, hem);
            for (int c = 0; c < 4; c++)
            {
                _vertices[v + c].Origin = origin;
                _vertices[v + c].Velocity = velocity;
                _vertices[v + c].Hot = hot;
                _vertices[v + c].Corner.z = birth;
                _vertices[v + c].Corner.w = life;
                _vertices[v + c].Flight = flight;
                _vertices[v + c].Extra = extra;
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
