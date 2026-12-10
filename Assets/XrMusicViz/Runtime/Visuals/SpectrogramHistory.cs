using System;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A visual's recent past as a small data texture that its shader reads: row 0 is the live row (the
    /// highest values since the last push) and every row above it is one step older. Rows are pushed on a
    /// clock, so history scrolls at the same speed at any frame rate. Allocation-free after construction.
    /// Every channel keeps its highest value, so a signed signal goes into two channels (up and down).
    /// Used by the spectrograms, Wave Curtain and Synthwave Canopy (Hard-Cut Burst shares the mesh helpers).
    /// </summary>
    sealed class SpectrogramHistory
    {
        public readonly int Width;
        public readonly int Rows;
        readonly float _rowsPerSecond;
        readonly Color32[] _pixels;
        float _phase;

        /// <summary>This frame's values, one per column. Fill it, then call <see cref="Advance"/>.</summary>
        public readonly Color32[] Frame;

        public Texture2D Texture { get; private set; }

        /// <summary>How far we are from the last push to the next one, 0..1.</summary>
        public float Phase => _phase;

        /// <summary>Rows pushed so far.</summary>
        public int Pushed { get; private set; }

        public SpectrogramHistory(string name, int width, int rows, float rowsPerSecond)
        {
            Width = width;
            Rows = rows;
            _rowsPerSecond = rowsPerSecond;
            _pixels = new Color32[width * rows];
            Frame = new Color32[width];
            // Linear: the texels are numbers, not colours. Bilinear, so the shader can read between rows.
            Texture = new Texture2D(width, rows, TextureFormat.RGBA32, false, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Texture.SetPixels32(_pixels);
            Texture.Apply(false);
        }

        public void Advance(float dt)
        {
            // The live row holds the highest value seen since it started, so a short hit is never skipped.
            for (int x = 0; x < Width; x++)
            {
                Color32 a = _pixels[x];
                Color32 b = Frame[x];
                a.r = a.r > b.r ? a.r : b.r;
                a.g = a.g > b.g ? a.g : b.g;
                a.b = a.b > b.b ? a.b : b.b;
                a.a = a.a > b.a ? a.a : b.a;
                _pixels[x] = a;
            }

            _phase += Mathf.Max(0f, dt) * _rowsPerSecond;
            int pushes = 0;
            while (_phase >= 1f && pushes < 4)
            {
                _phase -= 1f;
                Array.Copy(_pixels, 0, _pixels, Width, Width * (Rows - 1));
                Array.Copy(Frame, 0, _pixels, 0, Width);
                Pushed++;
                pushes++;
            }

            if (_phase >= 1f) _phase = 0f; // after a long stall, do not try to catch up
            Texture.SetPixels32(_pixels);
            Texture.Apply(false);
        }

        public void Destroy()
        {
            CreatureDraw.DestroyOwned(Texture);
            Texture = null;
        }

        public static byte Byte(float value) => (byte)(CoreMath.Clamp01(value) * 255f + 0.5f);

        /// <summary>Adds a mesh renderer for one of these visuals' own GPU-animated meshes.</summary>
        public static GameObject Attach(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
    }

    /// <summary>
    /// Builds the static meshes of these visuals: each vertex carries a layout in its position and
    /// one extra four-component channel, and the vertex shader places it.
    /// </summary>
    sealed class SpectrogramMesh
    {
        readonly Vector3[] _vertices;
        readonly Vector4[] _extra;
        readonly int[] _triangles;
        int _v;
        int _t;

        public SpectrogramMesh(int quads)
        {
            _vertices = new Vector3[quads * 4];
            _extra = new Vector4[quads * 4];
            _triangles = new int[quads * 6];
        }

        /// <summary>A quad given by four corners in strip order: 0-1 one edge, 2-3 the opposite edge.</summary>
        public void Quad(Vector3 v0, Vector4 e0, Vector3 v1, Vector4 e1, Vector3 v2, Vector4 e2, Vector3 v3, Vector4 e3)
        {
            _vertices[_v] = v0;
            _vertices[_v + 1] = v1;
            _vertices[_v + 2] = v2;
            _vertices[_v + 3] = v3;
            _extra[_v] = e0;
            _extra[_v + 1] = e1;
            _extra[_v + 2] = e2;
            _extra[_v + 3] = e3;
            _triangles[_t++] = _v;
            _triangles[_t++] = _v + 2;
            _triangles[_t++] = _v + 1;
            _triangles[_t++] = _v + 1;
            _triangles[_t++] = _v + 2;
            _triangles[_t++] = _v + 3;
            _v += 4;
        }

        /// <summary>The finished mesh. Bounds are given by hand because the shader moves the vertices.</summary>
        public Mesh Build(string name, Bounds bounds)
        {
            var mesh = new Mesh { name = name };
            mesh.indexFormat = _v > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = _vertices;
            mesh.SetUVs(0, _extra);
            mesh.triangles = _triangles;
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
