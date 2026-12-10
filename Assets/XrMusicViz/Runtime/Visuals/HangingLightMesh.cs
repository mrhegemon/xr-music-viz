using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Writes the one static mesh that a scene using XrHangingLight.cginc is drawn from (Pendulum Crown, Helix
    /// Lanterns). Every vertex carries what its shader needs to place and colour it; the scene then moves all of it
    /// by setting a few uniform arrays, so nothing is rebuilt after the first frame and the whole scene is one draw.
    /// </summary>
    sealed class HangingLightMesh
    {
        readonly List<Vector3> _position = new List<Vector3>();
        readonly List<Vector3> _normal = new List<Vector3>();
        readonly List<Vector4> _uv0 = new List<Vector4>();
        readonly List<Vector4> _uv1 = new List<Vector4>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _position.Count;
        public int TriangleCount => _triangles.Count / 3;

        int Vertex(Vector3 position, Vector3 normal, float a, float b, float kind, int index, float width, float step)
        {
            _position.Add(position);
            _normal.Add(normal);
            _uv0.Add(new Vector4(a, b, kind, index));
            _uv1.Add(new Vector4(width, step, 0f, 0f));
            return _position.Count - 1;
        }

        void Quad(int a, int b, int c, int d)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
            _triangles.Add(b);
            _triangles.Add(d);
            _triangles.Add(c);
        }

        /// <summary>
        /// A piece of ribbon from <paramref name="from"/> to <paramref name="to"/>, two edge vertices at each end.
        /// The vertices carry the anchor position, a direction (the normal), the along value at each end (uv0.x),
        /// 0 or 1 across (uv0.y), the kind and index, the half width and a step (uv1). What they mean is up to the
        /// scene's shader, which usually moves the anchor itself.
        /// </summary>
        public void Strip(float kind, int index, Vector3 from, Vector3 to, Vector3 direction, float along0, float along1,
            float step0, float step1, float halfWidth)
        {
            int a = Vertex(from, direction, along0, 0f, kind, index, halfWidth, step0);
            int b = Vertex(from, direction, along0, 1f, kind, index, halfWidth, step0);
            int c = Vertex(to, direction, along1, 0f, kind, index, halfWidth, step1);
            int d = Vertex(to, direction, along1, 1f, kind, index, halfWidth, step1);
            Quad(a, b, c, d);
        }

        /// <summary>A square that always faces the viewer. Its corner is in uv0.xy.</summary>
        public void Sprite(float kind, int index, Vector3 at)
        {
            int a = Vertex(at, Vector3.zero, 0f, 0f, kind, index, 0f, 0f);
            int b = Vertex(at, Vector3.zero, 1f, 0f, kind, index, 0f, 0f);
            int c = Vertex(at, Vector3.zero, 0f, 1f, kind, index, 0f, 0f);
            int d = Vertex(at, Vector3.zero, 1f, 1f, kind, index, 0f, 0f);
            Quad(a, b, c, d);
        }

        /// <summary>The finished mesh, with bounds that hold everything the shader can move it to.</summary>
        public Mesh Build(string name, Bounds bounds)
        {
            var mesh = new Mesh
            {
                name = name,
                indexFormat = _position.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(_position);
            mesh.SetNormals(_normal);
            mesh.SetUVs(0, _uv0);
            mesh.SetUVs(1, _uv1);
            mesh.SetTriangles(_triangles, 0, false);
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
