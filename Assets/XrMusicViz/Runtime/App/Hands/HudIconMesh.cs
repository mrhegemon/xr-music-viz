using System.Collections.Generic;
using UnityEngine;
using XrMusicViz.App.Ui;

namespace XrMusicViz.App.Hands
{
    /// <summary>Turn the same vector paths as the dock into one mesh per icon at panel creation.</summary>
    sealed class HudIconMesh : UiIcon.Drawing
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<int> _triangles = new List<int>();

        public Mesh Build(UiIcon.Kind kind)
        {
            _vertices.Clear();
            _triangles.Clear();
            Draw(kind);
            var mesh = new Mesh { name = "HUD " + kind };
            mesh.SetVertices(_vertices);
            mesh.SetTriangles(_triangles, 0);
            return mesh;
        }

        void Vertex(float x, float y) => _vertices.Add(new Vector3((x - 12) / 24, (12 - y) / 24, 0));

        void Triangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        protected override void Polygon(params float[] points)
        {
            int first = _vertices.Count;
            for (int i = 0; i < points.Length; i += 2)
            {
                Vertex(points[i], points[i + 1]);
                if (i >= 4) Triangle(first, _vertices.Count - 2, _vertices.Count - 1);
            }
        }

        protected override void Line(params float[] points)
        {
            for (int i = 0; i < points.Length; i += 2)
            {
                float x = points[i], y = points[i + 1];
                Disc(x, y, 1);
                if (i == 0) continue;
                float a = points[i - 2], b = points[i - 1];
                Vector2 n = new Vector2(b - y, x - a).normalized;
                Polygon(a + n.x, b + n.y, a - n.x, b - n.y, x - n.x, y - n.y, x + n.x, y + n.y);
            }
        }

        protected override void Disc(float x, float y, float r) => Arc(x, y, 0, r, 0, 360);

        protected override void Ring(float x, float y, float r, float from, float to) =>
            Arc(x, y, r - 1, r + 1, from, to);

        void Arc(float x, float y, float inner, float outer, float from, float to)
        {
            int steps = Mathf.Max(8, Mathf.CeilToInt((to - from) * Mathf.Sqrt(outer) / 32));
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Lerp(from, to, (float)i / steps) * Mathf.Deg2Rad;
                float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
                int v = _vertices.Count;
                Vertex(x + inner * dx, y + inner * dy);
                Vertex(x + outer * dx, y + outer * dy);
                if (i == 0) continue;
                Triangle(v - 2, v - 1, v + 1);
                if (inner > 0) Triangle(v - 2, v + 1, v);
            }
        }
    }
}
