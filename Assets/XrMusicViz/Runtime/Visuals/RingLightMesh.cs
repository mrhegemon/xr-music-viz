using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Light drawn as one mesh (one draw call) with XrMusicViz/RingLight, for the ring visuals: camera-facing
    /// strands, soft dots, star glints and flat sheets. Add every piece, call <see cref="Create"/> once, then
    /// only write and <see cref="Upload"/>; nothing allocates after Create. Colours are linear (see
    /// <see cref="Tint"/>) and their alpha is the strength of the light.
    /// </summary>
    internal sealed class RingLightMesh
    {
        const float StrandKind = 0f;
        const float DotKind = 1f;
        const float GlintKind = 2f;
        const float SheetKind = 3f;

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 Position;
            public Vector3 Direction;
            public Color Color;
            public Vector4 Uv;
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4)
        };

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        static readonly int PoseId = Shader.PropertyToID("_Pose");

        List<Vertex> _pending = new List<Vertex>(4096);
        List<int> _indices = new List<int>(8192);
        Vertex[] _vertices;
        Mesh _mesh;
        Material _material;

        /// <summary>A strand of <paramref name="points"/> points. Returns its handle.</summary>
        public int AddStrand(int points)
        {
            int first = _pending.Count;
            for (int i = 0; i < points; i++)
            {
                _pending.Add(new Vertex { Uv = new Vector4(-1f, 0f, 0f, StrandKind) });
                _pending.Add(new Vertex { Uv = new Vector4(1f, 0f, 0f, StrandKind) });
                if (i == 0) continue;
                int v = first + (i - 1) * 2;
                _indices.Add(v);
                _indices.Add(v + 1);
                _indices.Add(v + 2);
                _indices.Add(v + 2);
                _indices.Add(v + 1);
                _indices.Add(v + 3);
            }

            return first;
        }

        /// <summary>A soft round light, or a four-pointed glint. Returns its handle.</summary>
        public int AddSpot(bool glint = false)
        {
            int first = _pending.Count;
            float kind = glint ? GlintKind : DotKind;
            _pending.Add(new Vertex { Uv = new Vector4(-1f, -1f, 0f, kind) });
            _pending.Add(new Vertex { Uv = new Vector4(1f, -1f, 0f, kind) });
            _pending.Add(new Vertex { Uv = new Vector4(1f, 1f, 0f, kind) });
            _pending.Add(new Vertex { Uv = new Vector4(-1f, 1f, 0f, kind) });
            _indices.Add(first);
            _indices.Add(first + 2);
            _indices.Add(first + 1);
            _indices.Add(first);
            _indices.Add(first + 3);
            _indices.Add(first + 2);
            return first;
        }

        /// <summary>A grid of flat light, <paramref name="columns"/> by <paramref name="rows"/> vertices.</summary>
        public int AddSheet(int columns, int rows)
        {
            int first = _pending.Count;
            for (int i = 0; i < columns * rows; i++) _pending.Add(new Vertex { Uv = new Vector4(0f, 0f, 0f, SheetKind) });
            for (int c = 0; c < columns - 1; c++)
            {
                for (int r = 0; r < rows - 1; r++)
                {
                    int v = first + c * rows + r;
                    _indices.Add(v);
                    _indices.Add(v + 1);
                    _indices.Add(v + rows);
                    _indices.Add(v + rows);
                    _indices.Add(v + 1);
                    _indices.Add(v + rows + 1);
                }
            }

            return first;
        }

        /// <summary>
        /// Builds the mesh and its renderer under <paramref name="parent"/>. <paramref name="boundsSize"/> is a
        /// fixed box about the origin that holds the light however it is posed.
        /// </summary>
        public void Create(Transform parent, string name, Material material, Vector3 boundsSize)
        {
            _material = material;
            _vertices = _pending.ToArray();
            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(_vertices.Length, Layout);
            _mesh.SetVertexBufferData(_vertices, 0, 0, _vertices.Length, 0, Quiet);
            _mesh.indexFormat = _vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.SetIndices(_indices.ToArray(), MeshTopology.Triangles, 0, false);
            // Fixed, snug bounds: nothing is recalculated as the light moves.
            _mesh.bounds = new Bounds(Vector3.zero, boundsSize);
            _pending = null;
            _indices = null;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>One point of a strand. <paramref name="direction"/> need not be normalised.</summary>
        public void Strand(int strand, int index, Vector3 position, Vector3 direction, Color color, float halfWidth)
        {
            int v = strand + index * 2;
            _vertices[v].Position = position;
            _vertices[v].Direction = direction;
            _vertices[v].Color = color;
            _vertices[v].Uv.z = halfWidth;
            v++;
            _vertices[v].Position = position;
            _vertices[v].Direction = direction;
            _vertices[v].Color = color;
            _vertices[v].Uv.z = halfWidth;
        }

        public void Spot(int spot, Vector3 position, Color color, float radius)
        {
            for (int v = spot; v < spot + 4; v++)
            {
                _vertices[v].Position = position;
                _vertices[v].Color = color;
                _vertices[v].Uv.z = radius;
            }
        }

        public void Sheet(int sheet, int rows, int column, int row, Vector3 position, Color color)
        {
            int v = sheet + column * rows + row;
            _vertices[v].Position = position;
            _vertices[v].Color = color;
        }

        /// <summary>Turns the whole light about the origin. The shader does it, so no vertex is rewritten.</summary>
        public void Pose(Quaternion rotation)
        {
            _material.SetVector(PoseId, new Vector4(rotation.x, rotation.y, rotation.z, rotation.w));
        }

        public void Upload()
        {
            _mesh.SetVertexBufferData(_vertices, 0, 0, _vertices.Length, 0, Quiet);
        }

        public void Release()
        {
            CreatureDraw.DestroyOwned(_mesh);
            _mesh = null;
            _vertices = null;
            _material = null;
        }

        /// <summary>A material the caller owns and destroys.</summary>
        public static Material CreateMaterial(Material fallback, float core, float surround, float farFade = 1f, float farRadius = 1f)
        {
            Shader shader = Shader.Find("XrMusicViz/RingLight");
            Material material;
            if (shader != null) material = new Material(shader);
            else
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/RingLight is missing.");
                material = new Material(VisualUtil.LineMaterial(fallback));
            }

            material.name = "Ring Light";
            material.SetFloat("_Core", core);
            material.SetFloat("_Surround", surround);
            material.SetFloat("_FarFade", farFade);
            material.SetFloat("_FarRadius", farRadius);
            return material;
        }

        /// <summary>
        /// Palette colour as linear light, with the darkest stops lifted (hue kept) so that no part of a
        /// visual turns into an invisible dark sector in palettes such as Mono or Ember.
        /// </summary>
        public static Color Tint(Palette palette, float t, float minLuma = 0.4f)
        {
            Color c = palette.Sample(Mathf.Clamp01(t));
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float luma = 0.3f * c.r + 0.55f * c.g + 0.15f * c.b;
            if (peak > 1e-3f && luma < minLuma)
            {
                float boost = Mathf.Min(minLuma / Mathf.Max(luma, 1e-3f), 1f / peak);
                c.r *= boost;
                c.g *= boost;
                c.b *= boost;
            }

            c.a = 1f;
            return CreatureDraw.ToVertex(c);
        }

        /// <summary>The same colour with a given strength.</summary>
        public static Color Fade(Color c, float strength)
        {
            c.a = strength;
            return c;
        }

        /// <summary>Direction of a polyline at point i, for strands.</summary>
        public static Vector3 Along(Vector3[] points, int first, int i, int count, bool closed)
        {
            int before = i - 1;
            int after = i + 1;
            if (closed)
            {
                // A closed polyline repeats its first point at the end.
                if (before < 0) before = count - 2;
                if (after > count - 1) after = 1;
            }
            else
            {
                if (before < 0) before = 0;
                if (after > count - 1) after = count - 1;
            }

            return points[first + after] - points[first + before];
        }

        /// <summary>One-pole follower with separate rise and fall times.</summary>
        public static float Follow(float current, float target, float dt, float rise, float fall)
        {
            float tau = target > current ? rise : fall;
            return current + (target - current) * (1f - Mathf.Exp(-dt / tau));
        }

        /// <summary>
        /// Share of the spectrum the ring visuals spread over their geometry. The very top bands are nearly
        /// always faint and would leave a dead patch if they had a place of their own.
        /// </summary>
        public const float UsefulSpectrum = 0.92f;

        /// <summary>The spectrum read at a continuous position (0 = lowest band, 1 = highest).</summary>
        public static float BandAt(AudioFeatures features, float position)
        {
            int n = features.BandCount;
            if (n <= 0) return 0f;
            float x = Mathf.Clamp01(position) * (n - 1);
            int i = Mathf.Min((int)x, n - 1);
            int j = Mathf.Min(i + 1, n - 1);
            return Mathf.Lerp(features.Bands[i], features.Bands[j], x - i);
        }
    }
}
