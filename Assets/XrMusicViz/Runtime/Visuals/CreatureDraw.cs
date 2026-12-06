using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// One mesh of camera-independent ribbons. LineRenderer-per-strand dies on Quest draw-call
    /// limits once a field is room-sized; a ribbon keeps real width on Aura's 32 ppd panels.
    /// </summary>
    public sealed class RibbonMesh
    {
        public readonly Vector3[] Vertices;
        public readonly Color[] Colors;
        public Mesh Mesh { get; private set; }
        readonly int _points;

        public RibbonMesh(string name, int polylines, int pointsPerLine, Material material, Transform parent)
        {
            _points = pointsPerLine;
            int vcount = polylines * pointsPerLine * 2;
            Vertices = new Vector3[vcount];
            Colors = new Color[vcount];
            int tcount = polylines * (pointsPerLine - 1) * 6;
            var tris = new int[tcount];
            int w = 0;
            for (int p = 0; p < polylines; p++)
            {
                int b = p * pointsPerLine * 2;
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
                int o = (firstPoint + s) * 3;
                float x = src[o];
                float y = src[o + 1];
                float z = src[o + 2];
                Side(src, firstPoint, s, out float nx, out float nz);
                int v = b + s * 2;
                Vertices[v] = new Vector3(x + nx * half, y, z + nz * half);
                Vertices[v + 1] = new Vector3(x - nx * half, y, z - nz * half);
                float fade = _points <= 1 ? 1f : s / (float)(_points - 1);
                Color tint = color;
                tint.a = color.a * (0.45f + 0.55f * fade);
                Colors[v] = tint;
                Colors[v + 1] = tint;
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
                int o = (firstPoint + s) * 3;
                float x = src[o];
                float y = src[o + 1];
                float z = src[o + 2];
                Side(src, firstPoint, s, out float nx, out float nz);
                float t = _points <= 1 ? 1f : s / (float)(_points - 1);
                float k = t * t * t; // light gathers at the tip
                float half = 0.5f * (rootWidth + (tipWidth - rootWidth) * t);
                int v = b + s * 2;
                Vertices[v] = new Vector3(x + nx * half, y, z + nz * half);
                Vertices[v + 1] = new Vector3(x - nx * half, y, z - nz * half);
                Color c = Color.LerpUnclamped(root, tip, k);
                Colors[v] = c;
                Colors[v + 1] = c;
            }
        }

        public void WriteSegment(int polyline, Vector3 a, Vector3 b, Color color, float width)
        {
            color = CreatureDraw.Hush(color);
            int v = polyline * _points * 2;
            float dx = b.x - a.x;
            float dz = b.z - a.z;
            float m = Mathf.Sqrt(dx * dx + dz * dz);
            if (m < 1e-5f)
            {
                dx = 1f;
                dz = 0f;
                m = 1f;
            }

            float half = width * 0.5f;
            float nx = -dz / m * half;
            float nz = dx / m * half;
            Vertices[v] = new Vector3(a.x + nx, a.y, a.z + nz);
            Vertices[v + 1] = new Vector3(a.x - nx, a.y, a.z - nz);
            Vertices[v + 2] = new Vector3(b.x + nx, b.y, b.z + nz);
            Vertices[v + 3] = new Vector3(b.x - nx, b.y, b.z - nz);
            Colors[v] = color;
            Colors[v + 1] = color;
            Colors[v + 2] = color;
            Colors[v + 3] = color;
        }

        public void Upload()
        {
            Mesh.vertices = Vertices;
            Mesh.colors = Colors;
            Mesh.RecalculateBounds();
        }

        void Side(float[] src, int firstPoint, int s, out float nx, out float nz)
        {
            int i0 = s == 0 ? 0 : s - 1;
            int i1 = s >= _points - 1 ? _points - 1 : s + 1;
            int a = (firstPoint + i0) * 3;
            int b = (firstPoint + i1) * 3;
            float dx = src[b] - src[a];
            float dz = src[b + 2] - src[a + 2];
            float m = Mathf.Sqrt(dx * dx + dz * dz);
            if (m < 1e-5f)
            {
                nx = 1f;
                nz = 0f;
                return;
            }

            nx = -dz / m;
            nz = dx / m;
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
        /// Pull a palette colour halfway to a cool, pale grey-teal. Tónandi's light is mostly
        /// desaturated with colour held back for the brightest tips; full palette hues read as neon.
        /// </summary>
        public static Color Hush(Color c)
        {
            float lum = 0.3f * c.r + 0.55f * c.g + 0.15f * c.b;
            var pale = new Color(lum * 0.82f, lum * 1.0f, lum * 0.98f, c.a);
            float keep = Mathf.Clamp01(0.35f + 0.25f * (lum - 1f)); // the hottest light keeps more hue
            return Color.Lerp(pale, c, keep);
        }

        public static void SetHushed(Renderer r, MaterialPropertyBlock block, Color c) => VisualUtil.SetColor(r, block, Hush(c));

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

        public static Material RibbonMaterial(Material fallback)
        {
            Material source = VisualUtil.LineMaterial(fallback);
            if (source == null) return fallback;
            var owned = new Material(source) { name = "Creature Ribbon" };
            if (owned.HasProperty("_Cull")) owned.SetFloat("_Cull", 0f);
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
