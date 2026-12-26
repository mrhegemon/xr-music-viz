using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// One dynamic mesh of light shared by Dual-Hub Wave Bridge, Jagged Neon Ribbons and Spiral Ribbons:
    /// camera-facing neon strands with mitred joints, flat bands and soft round sprites, drawn by
    /// XrMusicViz/WaveNeon in a single call. Positions are local; colours are linear and may exceed 1 (the
    /// shader tone maps them). Nothing allocates after construction.
    /// </summary>
    sealed class WaveNeonMesh
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 Position;
            public Vector3 Into;    // strand direction arriving at the point
            public Color Color;
            public Vector2 Uv;      // strand and band: (along, across 0..1); sprite: corner 0..1
            public Vector2 Shape;   // (half width or radius in metres, kind)
            public Vector3 Away;    // strand direction leaving the point
        }

        const float StrandKind = 0f;
        const float BandKind = 1f;
        const float SpriteKind = 2f;
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        readonly Vertex[] _vertices;
        readonly int[] _strandStart;
        readonly int[] _strandPoints;
        readonly int[] _bandStart;
        readonly int _spriteStart;
        Mesh _mesh;

        /// <summary>A material for XrMusicViz/WaveNeon, or null if the shader is missing. The caller owns it.</summary>
        public static Material CreateMaterial(float core, float halo, float coreSize)
        {
            Shader shader = Shader.Find("XrMusicViz/WaveNeon");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/WaveNeon is missing.");
                return null;
            }

            var material = new Material(shader) { name = "Wave Neon" };
            material.SetFloat("_Core", core);
            material.SetFloat("_Halo", halo);
            material.SetFloat("_CoreSize", coreSize);
            return material;
        }

        public WaveNeonMesh(string name, Transform parent, Material material, Bounds bounds,
            int[] strandPoints, int[] bandPoints, int sprites)
        {
            _strandPoints = (int[])strandPoints.Clone();
            _strandStart = new int[strandPoints.Length];
            _bandStart = new int[bandPoints.Length];
            int count = 0;
            int quads = sprites;
            for (int i = 0; i < strandPoints.Length; i++)
            {
                _strandStart[i] = count;
                count += strandPoints[i] * 2;
                quads += strandPoints[i] - 1;
            }

            for (int i = 0; i < bandPoints.Length; i++)
            {
                _bandStart[i] = count;
                count += bandPoints[i] * 2;
                quads += bandPoints[i] - 1;
            }

            _spriteStart = count;
            count += sprites * 4;

            _vertices = new Vertex[count];
            var triangles = new int[quads * 6];
            int t = 0;
            for (int i = 0; i < strandPoints.Length; i++) Strip(_strandStart[i], strandPoints[i], StrandKind, triangles, ref t);
            for (int i = 0; i < bandPoints.Length; i++) Strip(_bandStart[i], bandPoints[i], BandKind, triangles, ref t);
            for (int i = 0; i < sprites; i++)
            {
                int v = _spriteStart + i * 4;
                for (int c = 0; c < 4; c++)
                {
                    _vertices[v + c].Uv = new Vector2(c & 1, c >> 1);
                    _vertices[v + c].Shape = new Vector2(0f, SpriteKind);
                }

                Quad(triangles, ref t, v, v + 1, v + 2, v + 3);
            }

            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(count,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 3));
            _mesh.SetVertexBufferData(_vertices, 0, 0, count, 0, Quiet);
            _mesh.indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.SetTriangles(triangles, 0, false);
            _mesh.bounds = bounds; // fixed: the visuals know how far they reach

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

        /// <summary>Point i of a strand. A half width of zero hides it.</summary>
        public void Point(int strand, int i, Vector3 position, Color color, float halfWidth)
        {
            int v = _strandStart[strand] + i * 2;
            for (int e = v; e < v + 2; e++)
            {
                _vertices[e].Position = position;
                _vertices[e].Color = color;
                _vertices[e].Shape.x = halfWidth;
            }
        }

        public void HideStrand(int strand)
        {
            int first = _strandStart[strand];
            for (int v = first; v < first + _strandPoints[strand] * 2; v++) _vertices[v].Shape.x = 0f;
        }

        /// <summary>Row i of a band: the thin inner edge and the bright outer hem.</summary>
        public void Rung(int band, int i, Vector3 inner, Vector3 outer, Color innerColor, Color outerColor)
        {
            int v = _bandStart[band] + i * 2;
            _vertices[v].Position = inner;
            _vertices[v].Color = innerColor;
            _vertices[v + 1].Position = outer;
            _vertices[v + 1].Color = outerColor;
        }

        public void Sprite(int index, Vector3 centre, float radius, Color color)
        {
            int v = _spriteStart + index * 4;
            for (int e = v; e < v + 4; e++)
            {
                _vertices[e].Position = centre;
                _vertices[e].Color = color;
                _vertices[e].Shape.x = radius;
            }
        }

        public void HideSprite(int index)
        {
            int v = _spriteStart + index * 4;
            for (int e = v; e < v + 4; e++) _vertices[e].Shape.x = 0f;
        }

        public void Upload()
        {
            for (int s = 0; s < _strandStart.Length; s++) Direct(_strandStart[s], _strandPoints[s]);
            _mesh.SetVertexBufferData(_vertices, 0, 0, _vertices.Length, 0, Quiet);
        }

        public void RecalculateBounds() => _mesh.RecalculateBounds();

        public void Release()
        {
            CreatureDraw.DestroyOwned(_mesh);
            _mesh = null;
        }

        // Every point carries the directions into and out of it, which the shader turns into a mitred joint.
        void Direct(int first, int points)
        {
            for (int i = 0; i < points; i++)
            {
                int v = first + i * 2;
                Vector3 here = _vertices[v].Position;
                Vector3 into = i > 0 ? here - _vertices[v - 2].Position : Vector3.zero;
                Vector3 away = i < points - 1 ? _vertices[v + 2].Position - here : Vector3.zero;
                if (into.sqrMagnitude < 1e-10f) into = away;
                if (away.sqrMagnitude < 1e-10f) away = into;
                _vertices[v].Into = into;
                _vertices[v].Away = away;
                _vertices[v + 1].Into = into;
                _vertices[v + 1].Away = away;
            }
        }

        void Strip(int first, int points, float kind, int[] triangles, ref int t)
        {
            for (int i = 0; i < points; i++)
            {
                float along = i / (float)Mathf.Max(1, points - 1);
                for (int e = 0; e < 2; e++)
                {
                    _vertices[first + i * 2 + e].Uv = new Vector2(along, e);
                    _vertices[first + i * 2 + e].Shape = new Vector2(0f, kind);
                }

                if (i == 0) continue;
                int v = first + i * 2;
                Quad(triangles, ref t, v - 2, v - 1, v, v + 1);
            }
        }

        static void Quad(int[] triangles, ref int t, int a, int b, int c, int d)
        {
            triangles[t++] = a;
            triangles[t++] = c;
            triangles[t++] = b;
            triangles[t++] = b;
            triangles[t++] = c;
            triangles[t++] = d;
        }
    }

    /// <summary>Colour and smoothing helpers for the wave visuals.</summary>
    static class WaveNeonTint
    {
        public const int Stops = 16;

        /// <summary>The palette as linear light, with dark stops lifted so every element reads as light.</summary>
        public static void Fill(Palette palette, Color[] ramp)
        {
            for (int i = 0; i < ramp.Length; i++)
            {
                ramp[i] = CreatureDraw.ToVertex(Lift(palette.Sample(i / (float)(ramp.Length - 1))));
            }
        }

        public static Color At(Color[] ramp, float t)
        {
            float f = Mathf.Clamp01(t) * (ramp.Length - 1);
            int i = (int)f;
            if (i >= ramp.Length - 1) return ramp[ramp.Length - 1];
            return Color.LerpUnclamped(ramp[i], ramp[i + 1], f - i);
        }

        /// <summary>A ramp colour with a linear brightness (may exceed 1) and an opacity.</summary>
        public static Color Light(Color[] ramp, float t, float brightness, float alpha)
        {
            Color c = At(ramp, t);
            c.r *= brightness;
            c.g *= brightness;
            c.b *= brightness;
            c.a = alpha;
            return c;
        }

        // Keeps the hue of a palette stop and lifts the dark ones.
        public static Color Lift(Color c)
        {
            float value = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float gain = (0.55f + 0.45f * value) / Mathf.Max(value, 0.05f);
            return new Color(c.r * gain, c.g * gain, c.b * gain, 1f);
        }

        public static float Follow(float current, float target, float dt, float attack, float release)
        {
            float tau = target > current ? attack : release;
            return current + (target - current) * (1f - Mathf.Exp(-dt / tau));
        }

        /// <summary>Shader-style smoothstep: 0 below a, 1 above b.</summary>
        public static float Ease(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
