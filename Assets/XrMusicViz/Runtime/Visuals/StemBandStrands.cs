using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Many strands of light in one mesh for the GlowRibbon shader (or one with the same vertex layout), with a
    /// colour and a width of its own at every point (RibbonMesh only fades along a strand, which leaves a seam on
    /// closed loops). Write points with <see cref="Set"/>, then <see cref="Upload"/> once per frame. A width of zero
    /// hides a point.
    /// </summary>
    sealed class StemBandStrands
    {
        readonly int[] _first;
        readonly int[] _count;
        readonly bool[] _closed;
        readonly Vector3[] _centres;
        readonly Vector3[] _vertices;
        readonly Vector3[] _tangents;
        readonly Color[] _colors;
        readonly Vector2[] _widths;
        readonly Bounds _bounds;
        Mesh _mesh;
        Material _material;

        /// <param name="counts">Points per strand. A closed strand repeats its first point at the end.</param>
        /// <param name="shaderName">Null for the GlowRibbon shader.</param>
        public StemBandStrands(string name, int[] counts, bool[] closed, Transform parent, Material fallback, Bounds bounds,
            string shaderName = null)
        {
            int strands = counts.Length;
            _first = new int[strands];
            _count = (int[])counts.Clone();
            _closed = (bool[])closed.Clone();
            int points = 0;
            int segments = 0;
            for (int s = 0; s < strands; s++)
            {
                _first[s] = points;
                points += counts[s];
                segments += counts[s] - 1;
            }

            _centres = new Vector3[points];
            _vertices = new Vector3[points * 2];
            _tangents = new Vector3[points * 2];
            _colors = new Color[points * 2];
            _widths = new Vector2[points * 2];
            var uvs = new Vector2[points * 2];
            var triangles = new int[segments * 6];
            int w = 0;
            for (int s = 0; s < strands; s++)
            {
                for (int p = 0; p < counts[s]; p++)
                {
                    int v = (_first[s] + p) * 2;
                    float along = counts[s] > 1 ? p / (float)(counts[s] - 1) : 0f;
                    uvs[v] = new Vector2(along, 0f);
                    uvs[v + 1] = new Vector2(along, 1f);
                    if (p == counts[s] - 1) continue;
                    triangles[w++] = v;
                    triangles[w++] = v + 1;
                    triangles[w++] = v + 2;
                    triangles[w++] = v + 2;
                    triangles[w++] = v + 1;
                    triangles[w++] = v + 3;
                }
            }

            _mesh = new Mesh { name = name };
            _mesh.indexFormat = points * 2 > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.normals = _tangents;
            _mesh.colors = _colors;
            _mesh.uv = uvs;
            _mesh.uv2 = _widths;
            _mesh.triangles = triangles;
            _bounds = bounds;
            _mesh.bounds = bounds;

            _material = shaderName == null ? CreatureDraw.RibbonMaterial(fallback) : OrbitalRamp.Create(shaderName, fallback);
            OrbitalRamp.Renderer(name, parent, _mesh, _material);
        }

        public Material Material => _material;

        /// <summary>One point of a strand. The colour is authored (sRGB); alpha is opacity.</summary>
        public void Set(int strand, int point, Vector3 position, Color color, float halfWidth) =>
            SetVertexColor(strand, point, position, CreatureDraw.ToVertex(color), halfWidth);

        /// <summary>
        /// One point of a strand with a colour already converted by <see cref="CreatureDraw.ToVertex"/>, for callers
        /// that convert a few palette colours once and mix them.
        /// </summary>
        public void SetVertexColor(int strand, int point, Vector3 position, Color vertexColor, float halfWidth)
        {
            int i = _first[strand] + point;
            _centres[i] = position;
            var width = new Vector2(halfWidth > 0f ? halfWidth : 0f, 0f);
            int v = i * 2;
            _colors[v] = vertexColor;
            _colors[v + 1] = vertexColor;
            _widths[v] = width;
            _widths[v + 1] = width;
        }

        public void Upload()
        {
            for (int s = 0; s < _count.Length; s++)
            {
                int first = _first[s];
                int n = _count[s];
                for (int p = 0; p < n; p++)
                {
                    Vector3 before = _centres[first + (p > 0 ? p - 1 : _closed[s] ? n - 2 : 0)];
                    Vector3 after = _centres[first + (p < n - 1 ? p + 1 : _closed[s] ? 1 : n - 1)];
                    Vector3 tangent = after - before;
                    int v = (first + p) * 2;
                    _vertices[v] = _centres[first + p];
                    _vertices[v + 1] = _centres[first + p];
                    _tangents[v] = tangent;
                    _tangents[v + 1] = tangent;
                }
            }

            _mesh.SetVertices(_vertices);
            _mesh.SetNormals(_tangents);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(1, _widths);
            _mesh.bounds = _bounds; // the strand width is added on the GPU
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
