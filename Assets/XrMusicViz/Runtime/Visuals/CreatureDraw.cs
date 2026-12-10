using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Many strands in one mesh, so a room-sized field stays one draw call on Quest. Each strand stores
    /// its centre line; the GlowRibbon shader turns it to face the viewer and gives it its width.
    /// </summary>
    public sealed class RibbonMesh
    {
        public readonly Vector3[] Vertices;
        public readonly Color[] Colors;
        public Mesh Mesh { get; private set; }
        readonly Vector3[] _tangents;
        readonly Vector2[] _halfWidths;
        readonly int _points;

        public RibbonMesh(string name, int polylines, int pointsPerLine, Material material, Transform parent)
        {
            _points = pointsPerLine;
            int vcount = polylines * pointsPerLine * 2;
            Vertices = new Vector3[vcount];
            Colors = new Color[vcount];
            _tangents = new Vector3[vcount];
            _halfWidths = new Vector2[vcount];
            var uvs = new Vector2[vcount];
            int tcount = polylines * (pointsPerLine - 1) * 6;
            var tris = new int[tcount];
            int w = 0;
            for (int p = 0; p < polylines; p++)
            {
                int b = p * pointsPerLine * 2;
                for (int s = 0; s < pointsPerLine; s++)
                {
                    float t = pointsPerLine <= 1 ? 1f : s / (float)(pointsPerLine - 1);
                    uvs[b + s * 2] = new Vector2(t, 0f);
                    uvs[b + s * 2 + 1] = new Vector2(t, 1f);
                }

                for (int s = 0; s < pointsPerLine - 1; s++)
                {
                    int i = b + s * 2;
                    tris[w++] = i;
                    tris[w++] = i + 1;
                    tris[w++] = i + 2;
                    tris[w++] = i + 2;
                    tris[w++] = i + 1;
                    tris[w++] = i + 3;
                }
            }

            Mesh = new Mesh { name = name };
            Mesh.indexFormat = vcount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            Mesh.MarkDynamic();
            Mesh.vertices = Vertices;
            Mesh.colors = Colors;
            Mesh.normals = _tangents;
            Mesh.uv = uvs;
            Mesh.uv2 = _halfWidths;
            Mesh.triangles = tris;
            Mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = Mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Write(int polyline, float[] src, int firstPoint, Color color, float width)
        {
            color = CreatureDraw.Hush(color);
            int b = polyline * _points * 2;
            float half = width * 0.5f;
            for (int s = 0; s < _points; s++)
            {
                float fade = _points <= 1 ? 1f : s / (float)(_points - 1);
                Color tint = color;
                tint.a = color.a * (0.45f + 0.55f * fade);
                Set(b + s * 2, Point(src, firstPoint + s), Tangent(src, firstPoint, s), tint, half);
            }
        }

        /// <summary>
        /// Tapered ribbon with a colour ramp from root to tip, so a strand reads as a thin dark stem
        /// that ends in a lit bud instead of a flat uniform bar.
        /// </summary>
        public void WriteGradient(int polyline, float[] src, int firstPoint, Color root, Color tip, float rootWidth, float tipWidth)
        {
            root = CreatureDraw.Hush(root);
            tip = CreatureDraw.Hush(tip);
            int b = polyline * _points * 2;
            for (int s = 0; s < _points; s++)
            {
                float t = _points <= 1 ? 1f : s / (float)(_points - 1);
                float k = t * t * t; // light gathers at the tip
                float half = 0.5f * (rootWidth + (tipWidth - rootWidth) * t);
                Set(b + s * 2, Point(src, firstPoint + s), Tangent(src, firstPoint, s), Color.LerpUnclamped(root, tip, k), half);
            }
        }

        public void WriteSegment(int polyline, Vector3 a, Vector3 b, Color color, float width)
        {
            color = CreatureDraw.Hush(color);
            int v = polyline * _points * 2;
            float half = width * 0.5f;
            Set(v, a, b - a, color, half);
            Set(v + 2, b, b - a, color, half);
        }

        public void Upload()
        {
            Mesh.vertices = Vertices;
            Mesh.colors = Colors;
            Mesh.normals = _tangents;
            Mesh.uv2 = _halfWidths;
            Mesh.RecalculateBounds();
            Bounds bounds = Mesh.bounds;
            bounds.Expand(0.12f); // the strand width is added on the GPU
            Mesh.bounds = bounds;
        }

        void Set(int v, Vector3 point, Vector3 tangent, Color color, float half)
        {
            Color tint = CreatureDraw.ToVertex(color);
            var width = new Vector2(Mathf.Max(half, 1e-5f), 0f);
            for (int i = v; i < v + 2; i++)
            {
                Vertices[i] = point;
                _tangents[i] = tangent;
                Colors[i] = tint;
                _halfWidths[i] = width;
            }
        }

        static Vector3 Point(float[] src, int point)
        {
            int o = point * 3;
            return new Vector3(src[o], src[o + 1], src[o + 2]);
        }

        Vector3 Tangent(float[] src, int firstPoint, int s)
        {
            int i0 = s == 0 ? 0 : s - 1;
            int i1 = s >= _points - 1 ? _points - 1 : s + 1;
            return Point(src, firstPoint + i1) - Point(src, firstPoint + i0);
        }
    }

    static class CreatureDraw
    {
        public static void Paint(LineRenderer line, Color color, float width)
        {
            line.startColor = color;
            line.endColor = color;
            line.widthMultiplier = width;
        }

        public static void PaintEnds(LineRenderer line, Color start, Color end, float width)
        {
            line.startColor = start;
            line.endColor = end;
            line.widthMultiplier = width;
        }

        public static void Polyline(LineRenderer line, float[] src, int firstPoint, int count, Vector3[] scratch)
        {
            for (int i = 0; i < count; i++)
            {
                int o = (firstPoint + i) * 3;
                scratch[i].x = src[o];
                scratch[i].y = src[o + 1];
                scratch[i].z = src[o + 2];
            }

            line.SetPositions(scratch);
        }

        public static Vector3 Point(float[] src, int point)
        {
            int o = point * 3;
            return new Vector3(src[o], src[o + 1], src[o + 2]);
        }

        public static void Place(Transform transform, float[] src, int point)
        {
            transform.localPosition = Point(src, point);
        }

        /// <summary>
        /// Soften a palette colour a little toward a cool, pale light, keeping enough of its hue
        /// that switching palettes still changes the picture.
        /// </summary>
        public static Color Hush(Color c)
        {
            float lum = 0.3f * c.r + 0.55f * c.g + 0.15f * c.b;
            var pale = new Color(lum * 0.82f, lum * 1.0f, lum * 0.98f, c.a);
            float keep = Mathf.Clamp01(0.74f + 0.2f * (lum - 1f)); // the hottest light keeps more hue
            return Color.Lerp(pale, c, keep);
        }

        public static void SetHushed(Renderer r, MaterialPropertyBlock block, Color c) => VisualUtil.SetColor(r, block, Hush(c));

        /// <summary>Mesh vertex colours reach the shader unconverted, unlike material colours.</summary>
        public static Color ToVertex(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        /// <summary>Colour an orb and give it a soft halo about 2.6x its width.</summary>
        public static void SetHushed(Renderer r, MaterialPropertyBlock block, Color c, GlowHalos glow, float strength = 0.4f)
        {
            SetHushed(r, block, c);
            if (glow == null || r == null) return;
            Color g = c;
            g.a = strength;
            glow.Add(r.transform.position, r.transform.lossyScale.x * 2.6f, g);
        }

        static Mesh _orbMesh;

        /// <summary>Open wire orb (unit diameter) to stand in for a solid sphere primitive.</summary>
        public static GameObject Orb()
        {
            if (_orbMesh == null) _orbMesh = LatticePod.Build(6, 8, 0.45f);
            var go = new GameObject("Orb");
            go.AddComponent<MeshFilter>().sharedMesh = _orbMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>Material for <see cref="RibbonMesh"/>. The caller owns it.</summary>
        public static Material RibbonMaterial(Material fallback)
        {
            Shader shader = Shader.Find("XrMusicViz/GlowRibbon");
            Material source = shader != null ? null : VisualUtil.LineMaterial(fallback);
            Material owned = shader != null ? new Material(shader) : new Material(source);
            owned.name = "Creature Ribbon";
            return owned;
        }

        public static void DestroyOwned(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        public static void SetRate(ParticleSystem particles, float rate)
        {
            if (particles == null) return;
            var emission = particles.emission;
            emission.rateOverTime = rate;
        }
    }
}
