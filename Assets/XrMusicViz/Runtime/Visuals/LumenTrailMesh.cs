using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// The geometry and vertex layout of Lumen Trail's mesh. <see cref="LumenTrailSim"/> writes every vertex that
    /// changes (point, tangent, width, palette position, brightness, kind and the point before) into one float
    /// array, thirteen floats a vertex, and the mesh streams exactly that array as its one dynamic buffer: a tick
    /// moves a run of vertices to the GPU in a single copy instead of converting four channels of six thousand
    /// vertices. What never changes, the coordinate across a strip or the corner of a dot every vertex carries,
    /// lives in a second, static buffer.
    /// </summary>
    static class LumenTrailMesh
    {
        const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        /// <summary>
        /// The triangles, in the order the sim writes its vertices: a three-wide strip for each lumen's trail, a
        /// two-point strand for each segment of a stroke, two dots for each lumen (halo and core), the sparks, then
        /// the beads. Only the coordinate across a strip or the corner of a dot is set here; the rest is the sim's.
        /// </summary>
        public static TonandiMesh Build()
        {
            var mesh = new TonandiMesh();
            for (int i = 0; i < LumenTrailSim.Lumens; i++)
            {
                mesh.Grid(2, LumenTrailSim.TrailPoints, (u, v) => new TonandiVertex { Uv0 = new Float4(v, 2f * u - 1f) });
            }

            var blank = new TonandiVertex();
            for (int p = 0; p < LumenTrailSim.Capacity; p++) mesh.Strand(2, (k, t) => blank);
            int dots = LumenTrailSim.Lumens * 2 + LumenTrailSim.Sparks + LumenTrailSim.Lumens * LumenTrailSim.Beads;
            for (int d = 0; d < dots; d++) mesh.Dot(blank);
            return mesh;
        }

        /// <summary>
        /// Gives a mesh built from <paramref name="topology"/> the two-stream layout. The triangles are kept; the
        /// vertex data is replaced: stream 0 (dynamic) is left for the first upload to fill, stream 1 holds what
        /// the topology says is across each vertex. The attributes are listed in the order Unity lays them out.
        /// </summary>
        public static void Restream(Mesh mesh, TonandiMesh topology)
        {
            int count = topology.Vertices.Count;
            mesh.SetVertexBufferParams(count,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4, 0),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4, 1));

            var across = new float[count * 4];
            for (int i = 0; i < count; i++)
            {
                Float4 uv = topology.Vertices[i].Uv0;
                across[i * 4] = uv.X;
                across[i * 4 + 1] = uv.Y;
                across[i * 4 + 2] = uv.Z;
                across[i * 4 + 3] = uv.W;
            }

            mesh.SetVertexBufferData(across, 0, 0, across.Length, 1, Quick);
            mesh.MarkDynamic();
        }

        /// <summary>Moves vertices [from, to) of the sim's buffer into the dynamic stream.</summary>
        public static void Upload(Mesh mesh, float[] buffer, int from, int to)
        {
            int floats = LumenTrailSim.VertexFloats;
            mesh.SetVertexBufferData(buffer, from * floats, from * floats, (to - from) * floats, 0, Quick);
        }
    }
}
