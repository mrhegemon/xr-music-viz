using UnityEngine;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Palette colours and small helpers for the particle visuals' own shaders. Dark palette stops are lifted so
    /// additive light still reads, and arrays are converted to linear (Material.SetVectorArray does not).
    /// </summary>
    static class OrbitalRamp
    {
        public const int Size = 8;

        /// <summary>The palette at t, lifted to at least <paramref name="floor"/> in its brightest channel.</summary>
        public static Color Sample(Palette palette, float t, float floor = 0.55f)
        {
            Color c = palette.Sample(Mathf.Clamp01(t));
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (peak < floor)
            {
                float k = floor / Mathf.Max(peak, 0.02f);
                c.r *= k;
                c.g *= k;
                c.b *= k;
            }

            c.a = 1f;
            return c;
        }

        /// <summary>A colour ready for a mesh attribute or uniform array.</summary>
        public static Vector4 Linear(Color c)
        {
            Color v = CreatureDraw.ToVertex(c);
            return new Vector4(v.r, v.g, v.b, c.a);
        }

        public static void Fill(Vector4[] ramp, Palette palette)
        {
            for (int i = 0; i < ramp.Length; i++) ramp[i] = Linear(Sample(palette, i / (float)(ramp.Length - 1)));
        }

        /// <summary>The analyzer's bands copied into a fixed 48-entry uniform array.</summary>
        public static void FillBands(float[] destination, float[] bands)
        {
            int n = bands.Length;
            if (n == 0) return;
            for (int i = 0; i < destination.Length; i++) destination[i] = bands[Mathf.Min(n - 1, i * n / destination.Length)];
        }

        /// <summary>The band level at a position 0..1 along the spectrum, interpolated (matches the shaders).</summary>
        public static float BandAt(float[] bands, float t)
        {
            int n = bands.Length;
            if (n == 0) return 0f;
            float x = Mathf.Clamp01(t) * (n - 1);
            int i = Mathf.Min((int)x, n - 2);
            return n == 1 ? bands[0] : Mathf.Lerp(bands[i], bands[i + 1], x - i);
        }

        /// <summary>A new material for one of this project's shaders. The caller owns it.</summary>
        public static Material Create(string shaderName, Material fallback)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null) return new Material(shader) { name = shaderName };
            Debug.LogError($"XrMusicViz: shader {shaderName} is missing.");
            return new Material(VisualUtil.LineMaterial(fallback)) { name = shaderName };
        }

        /// <summary>A mesh renderer under the parent for a mesh whose vertices are shaped on the GPU.</summary>
        public static MeshRenderer Renderer(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return renderer;
        }

        /// <summary>
        /// Advances a damped spring toward zero. An impulse of v0 peaks near v0 / (2.72 * stiffness) when
        /// critically damped.
        /// </summary>
        public static void Spring(ref float x, ref float velocity, float stiffness, float damping, float dt)
        {
            while (dt > 0f)
            {
                float h = Mathf.Min(dt, 1f / 120f);
                velocity += (-stiffness * stiffness * x - 2f * damping * stiffness * velocity) * h;
                x += velocity * h;
                dt -= h;
            }
        }

        /// <summary>Evenly spread points on the unit sphere (golden-angle spiral).</summary>
        public static Vector3 Fibonacci(int i, int count)
        {
            float y = 1f - 2f * (i + 0.5f) / count;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float a = i * 2.39996323f;
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        /// <summary>A repeatable pseudo-random number in 0..1.</summary>
        public static float Hash(int i, int salt = 0)
        {
            unchecked
            {
                uint x = (uint)(i * 374761393 + salt * 668265263 + 1442695041);
                x = (x ^ (x >> 13)) * 1274126177u;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
