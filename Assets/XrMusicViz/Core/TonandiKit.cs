using System;
using System.Collections.Generic;

namespace XrMusicViz.Core
{
    /// <summary>Four floats; the engine-free stand-in for a Vector4.</summary>
    public struct Float4
    {
        public float X, Y, Z, W;

        public Float4(float x, float y = 0f, float z = 0f, float w = 0f)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }
    }

    /// <summary>
    /// One vertex of a Tónandi creature. Each shader decides what the channels hold, with one convention:
    /// Uv0 is (along a strand or corner x, side or corner y, free, which part of the creature).
    /// </summary>
    public struct TonandiVertex
    {
        public Float4 Position;
        public Float4 Normal;
        public Float4 Uv0;
        public Float4 Uv1;
        public Float4 Uv2;
        public Float4 Uv3;
    }

    /// <summary>Geometry of a creature, built once and then posed by its vertex shader.</summary>
    public sealed class TonandiMesh
    {
        public readonly List<TonandiVertex> Vertices = new List<TonandiVertex>(4096);
        public readonly List<int> Indices = new List<int>(8192);

        /// <summary>A strip along a line, two vertices per point (Uv0.y = -1 and +1, Uv0.x = 0..1 along it).</summary>
        public void Strand(int points, Func<int, float, TonandiVertex> at)
        {
            int first = Vertices.Count;
            for (int i = 0; i < points; i++)
            {
                float t = points <= 1 ? 1f : i / (float)(points - 1);
                TonandiVertex v = at(i, t);
                v.Uv0.X = t;
                v.Uv0.Y = -1f;
                Vertices.Add(v);
                v.Uv0.Y = 1f;
                Vertices.Add(v);
            }

            for (int i = 0; i < points - 1; i++)
            {
                int a = first + i * 2;
                Triangle(a, a + 1, a + 2);
                Triangle(a + 2, a + 1, a + 3);
            }
        }

        /// <summary>A quad the shader turns to face the viewer: Uv0.xy is the corner, -1..1.</summary>
        public void Dot(TonandiVertex v)
        {
            int first = Vertices.Count;
            for (int c = 0; c < 4; c++)
            {
                v.Uv0.X = (c & 1) == 0 ? -1f : 1f;
                v.Uv0.Y = (c & 2) == 0 ? -1f : 1f;
                Vertices.Add(v);
            }

            Triangle(first, first + 2, first + 1);
            Triangle(first + 1, first + 2, first + 3);
        }

        /// <summary>A surface of (columns+1) x (rows+1) points; the factory gets (u, v) in 0..1.</summary>
        public void Grid(int columns, int rows, Func<float, float, TonandiVertex> at)
        {
            int first = Vertices.Count;
            for (int r = 0; r <= rows; r++)
            {
                for (int c = 0; c <= columns; c++) Vertices.Add(at(c / (float)columns, r / (float)rows));
            }

            int stride = columns + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int a = first + r * stride + c;
                    Triangle(a, a + stride, a + 1);
                    Triangle(a + 1, a + stride, a + stride + 1);
                }
            }
        }

        void Triangle(int a, int b, int c)
        {
            Indices.Add(a);
            Indices.Add(b);
            Indices.Add(c);
        }
    }

    /// <summary>A shader vector (or vector array) that a sim fills each tick and its visual uploads.</summary>
    public sealed class TonandiUniform
    {
        public readonly string Name;
        public readonly float[] Values;
        public readonly int Count;

        /// <summary>True when the shader declares an array.</summary>
        public readonly bool IsArray;

        public TonandiUniform(string name, int arraySize = 0)
        {
            Name = name;
            IsArray = arraySize > 0;
            Count = Math.Max(1, arraySize);
            Values = new float[Count * 4];
        }

        public void Set(int index, float x, float y, float z, float w)
        {
            int o = index * 4;
            Values[o] = x;
            Values[o + 1] = y;
            Values[o + 2] = z;
            Values[o + 3] = w;
        }

        public void Set(float x, float y, float z, float w) => Set(0, x, y, z, w);

        /// <summary>Writes the n-th single value of an array packed four to a vector.</summary>
        public void Pack(int n, float value) => Values[n] = value;
    }

    /// <summary>The last few one-off events (kicks, hits), each remembered by its age and strength.</summary>
    public sealed class TonandiEvents
    {
        public readonly float[] Age;
        public readonly float[] Strength;
        public readonly int[] Tag;
        int _next;

        public TonandiEvents(int slots)
        {
            Age = new float[slots];
            Strength = new float[slots];
            Tag = new int[slots];
            for (int i = 0; i < slots; i++) Age[i] = 100f;
        }

        public void Advance(float dt)
        {
            for (int i = 0; i < Age.Length; i++)
            {
                Age[i] += dt;
                if (Age[i] > 20f) Strength[i] = 0f;
            }
        }

        public void Add(float strength, int tag = 0)
        {
            Age[_next] = 0f;
            Strength[_next] = strength;
            Tag[_next] = tag;
            _next = (_next + 1) % Age.Length;
        }

        /// <summary>(age, strength, tag, 0) per slot.</summary>
        public void Write(TonandiUniform uniform)
        {
            for (int i = 0; i < Age.Length && i < uniform.Count; i++) uniform.Set(i, Age[i], Strength[i], Tag[i], 0f);
        }
    }

    /// <summary>Colour ramps the creature shaders read, so a palette change never rebuilds a mesh.</summary>
    public static class TonandiColor
    {
        public const int RampSize = 12;
        public const int CoralSize = 4;

        /// <summary>sRGB to linear, the curve Unity uses.</summary>
        public static float Linear(float c)
        {
            return c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055f) / 1.055f, 2.4);
        }

        /// <summary>
        /// Writes a palette (sRGB triplets) into <paramref name="ramp"/>, lifting dark stops toward full
        /// brightness so every part of the ramp reads as light on black and on passthrough.
        /// </summary>
        public static void FillRamp(float[] stops, int stopCount, bool linear, TonandiUniform ramp)
        {
            for (int i = 0; i < ramp.Count; i++)
            {
                float t = ramp.Count <= 1 ? 0f : i / (float)(ramp.Count - 1);
                Sample(stops, stopCount, t, out float r, out float g, out float b);
                float v = Math.Max(r, Math.Max(g, b));
                float gain = (0.62f + 0.38f * v) / Math.Max(v, 0.05f);
                Store(ramp, i, r * gain, g * gain, b * gain, linear);
            }
        }

        /// <summary>
        /// Crimson Branch's own ramp: deep crimson at the root through coral to a warm tip, with a trace of
        /// the palette in it. A colourless palette turns the coral to bone.
        /// </summary>
        public static void FillCoral(float[] stops, int stopCount, bool linear, TonandiUniform coral)
        {
            float saturation = 0f;
            for (int i = 0; i < stopCount; i++)
            {
                float r = stops[i * 3], g = stops[i * 3 + 1], b = stops[i * 3 + 2];
                float hi = Math.Max(r, Math.Max(g, b));
                float lo = Math.Min(r, Math.Min(g, b));
                saturation += hi > 0.01f ? (hi - lo) / hi : 0f;
            }

            saturation = stopCount > 0 ? CoreMath.Clamp01(saturation / stopCount * 2f) : 1f;
            Coral(coral, 0, 0.40f, 0.015f, 0.075f, stops, stopCount, saturation, linear);
            Coral(coral, 1, 0.74f, 0.035f, 0.11f, stops, stopCount, saturation, linear);
            Coral(coral, 2, 1.00f, 0.16f, 0.17f, stops, stopCount, saturation, linear);
            Coral(coral, 3, 1.00f, 0.55f, 0.42f, stops, stopCount, saturation, linear);
        }

        static void Coral(TonandiUniform coral, int i, float r, float g, float b, float[] stops, int stopCount,
            float saturation, bool linear)
        {
            Sample(stops, stopCount, 0.1f + 0.25f * i, out float pr, out float pg, out float pb);
            const float tint = 0.1f;
            r = CoreMath.Lerp(r, pr, tint);
            g = CoreMath.Lerp(g, pg, tint);
            b = CoreMath.Lerp(b, pb, tint);
            float grey = 0.3f * r + 0.5f * g + 0.2f * b;
            float bone = 0.22f + 0.24f * i;
            r = CoreMath.Lerp(Math.Max(grey, bone), r, saturation);
            g = CoreMath.Lerp(Math.Max(grey, bone), g, saturation);
            b = CoreMath.Lerp(Math.Max(grey, bone), b, saturation);
            Store(coral, i, r, g, b, linear);
        }

        static void Store(TonandiUniform u, int i, float r, float g, float b, bool linear)
        {
            r = CoreMath.Clamp01(r);
            g = CoreMath.Clamp01(g);
            b = CoreMath.Clamp01(b);
            if (linear)
            {
                r = Linear(r);
                g = Linear(g);
                b = Linear(b);
            }

            u.Set(i, r, g, b, 1f);
        }

        static void Sample(float[] stops, int count, float t, out float r, out float g, out float b)
        {
            if (count <= 0)
            {
                r = g = b = 1f;
                return;
            }

            float position = CoreMath.Clamp01(t) * (count - 1);
            int i = (int)position;
            int j = Math.Min(count - 1, i + 1);
            float f = position - i;
            r = CoreMath.Lerp(stops[i * 3], stops[j * 3], f);
            g = CoreMath.Lerp(stops[i * 3 + 1], stops[j * 3 + 1], f);
            b = CoreMath.Lerp(stops[i * 3 + 2], stops[j * 3 + 2], f);
        }
    }

    /// <summary>Small deterministic helpers shared by the Tónandi sims and their geometry.</summary>
    public static class TonandiMath
    {
        public const float Tau = 6.2831853f;
        public const float Golden = 2.3999632f;

        public static float Hash(int n)
        {
            unchecked
            {
                uint h = (uint)n * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        public static float Sin(float a) => (float)Math.Sin(a);

        public static float Cos(float a) => (float)Math.Cos(a);

        public static float Sqrt(float a) => (float)Math.Sqrt(a);

        public static float Exp(float a) => (float)Math.Exp(a);

        public static float Smooth(float t)
        {
            t = CoreMath.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static float Follow(float value, float target, float dt, float tau)
        {
            return value + (target - value) * CoreMath.SmoothingFactor(dt, tau);
        }

        /// <summary>Keeps an ever-growing phase small. Exact for sines whose rate is a multiple of 0.1.</summary>
        public static float Wrap(float phase)
        {
            const float period = 20f * 3.14159265f;
            return phase >= period ? phase - period : phase;
        }

        /// <summary>Point and tangent of a quadratic Bezier curve.</summary>
        public static void Bezier(float[] a, float[] b, float[] c, int index, float t,
            out float x, out float y, out float z, out float tx, out float ty, out float tz)
        {
            int o = index * 3;
            float u = 1f - t;
            x = u * u * a[o] + 2f * u * t * b[o] + t * t * c[o];
            y = u * u * a[o + 1] + 2f * u * t * b[o + 1] + t * t * c[o + 1];
            z = u * u * a[o + 2] + 2f * u * t * b[o + 2] + t * t * c[o + 2];
            tx = 2f * u * (b[o] - a[o]) + 2f * t * (c[o] - b[o]);
            ty = 2f * u * (b[o + 1] - a[o + 1]) + 2f * t * (c[o + 1] - b[o + 1]);
            tz = 2f * u * (b[o + 2] - a[o + 2]) + 2f * t * (c[o + 2] - b[o + 2]);
        }
    }
}
