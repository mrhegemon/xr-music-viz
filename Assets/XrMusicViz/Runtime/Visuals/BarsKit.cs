using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Colour and level helpers shared by the spectrum bar visuals and the kaleidoscope.</summary>
    static class BarsKit
    {
        /// <summary>A palette colour with its brightest channel lifted to at least <paramref name="floor"/>.</summary>
        public static Color Lit(Palette palette, float t, float floor = 0.8f)
        {
            Color c = palette.Sample(t);
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (max > 0.001f && max < floor)
            {
                float k = floor / max;
                c.r *= k;
                c.g *= k;
                c.b *= k;
            }

            c.a = 1f;
            return c;
        }

        public static Color Pale(Color c, float white) => Color.Lerp(c, Color.white, white);

        /// <summary>Mean level between two positions in the spectrum (0 lowest, 1 highest), weighting part bands.</summary>
        public static float Slice(float[] bands, float from, float to)
        {
            int n = bands.Length;
            float a = Mathf.Clamp01(from) * n;
            float b = Mathf.Clamp01(to) * n;
            float sum = 0f;
            float weight = 0f;
            for (int i = (int)a; i < n && i < b; i++)
            {
                float w = Mathf.Min(b, i + 1f) - Mathf.Max(a, i);
                if (w <= 0f) continue;
                sum += bands[i] * w;
                weight += w;
            }

            return weight > 0f ? sum / weight : 0f;
        }

        /// <summary>Level at a position in the spectrum, interpolated between neighbouring band centres.</summary>
        public static float At(float[] bands, float position)
        {
            int n = bands.Length;
            float x = Mathf.Clamp(position * n - 0.5f, 0f, n - 1f);
            int i = (int)x;
            return Mathf.Lerp(bands[i], bands[Mathf.Min(i + 1, n - 1)], x - i);
        }

        /// <summary>0 while music plays, 1 after a moment of silence; cross-fades into the idle animation.</summary>
        public static float Idle(float idle, bool silent, float dt)
        {
            return Mathf.MoveTowards(idle, silent ? 1f : 0f, dt / (silent ? 1.2f : 0.2f));
        }

        /// <summary>A repeatable value in 0..1 for element <paramref name="a"/> in round <paramref name="b"/>.</summary>
        public static float Hash(int a, int b = 0)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u + 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>A material for one of the shaders in Resources. The caller destroys it.</summary>
        public static Material Owned(string shader, Material fallback)
        {
            Shader found = Shader.Find(shader);
            if (found != null) return new Material(found) { name = shader };
            Debug.LogError("XrMusicViz: shader " + shader + " is missing.");
            return new Material(fallback) { name = shader };
        }
    }

    /// <summary>A damped spring resting at zero, for kicks that dip and settle.</summary>
    struct BarsSpring
    {
        public float X;
        public float V;

        public void Step(float stiffness, float damping, float dt)
        {
            for (float left = dt; left > 1e-5f; left -= 0.008f)
            {
                float h = Mathf.Min(left, 0.008f);
                V += (-stiffness * X - damping * V) * h;
                X += V * h;
            }
        }
    }

    /// <summary>The last few kicks, each remembering how long ago it hit, so its light can travel.</summary>
    sealed class BarsWaves
    {
        readonly float[] _age;
        readonly float[] _strength;
        int _next;

        public BarsWaves(int count)
        {
            _age = new float[count];
            _strength = new float[count];
        }

        public int Count => _age.Length;
        public float Age(int i) => _age[i];
        public float Strength(int i) => _strength[i];

        public void Start(float strength)
        {
            _age[_next] = 0f;
            _strength[_next] = strength;
            _next = (_next + 1) % _age.Length;
        }

        public void Step(float dt, float life)
        {
            for (int i = 0; i < _age.Length; i++)
            {
                if (_strength[i] <= 0f) continue;
                _age[i] += dt;
                if (_age[i] > life) _strength[i] = 0f;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _strength.Length; i++) _strength[i] = 0f;
            _next = 0;
        }
    }

    /// <summary>
    /// Solid pieces (bars, tiles, gems) merged into one mesh. The shapes are built once; each frame the visual
    /// says how far each piece has grown or moved along its own axis and how bright it is, and the
    /// XrMusicViz/Bars shader does the rest: one draw call and no allocations after Commit.
    /// </summary>
    sealed class BarsMesh
    {
        readonly List<Vector3> _vertex = new List<Vector3>();
        readonly List<Vector3> _normal = new List<Vector3>();
        readonly List<Vector2> _shade = new List<Vector2>();
        readonly List<Vector3> _axis = new List<Vector3>();
        readonly List<float> _lift = new List<float>();
        readonly List<int> _index = new List<int>();
        readonly List<int> _first = new List<int>();

        float[] _lifts;
        int[] _starts;
        Vector2[] _drive;
        Color[] _color;
        Mesh _mesh;

        public int Pieces => _first.Count;

        /// <summary>
        /// A bar growing from <paramref name="root"/> along <paramref name="axis"/>. Its far end moves with the
        /// length given to <see cref="Set"/>; a positive <paramref name="point"/> closes it with a pointed tip.
        /// </summary>
        public int Bar(Vector3 root, Vector3 axis, Vector3 side, float rootWidth, float tipWidth, float depthRatio, float point, float capShade = 2f)
        {
            int piece = Begin();
            Vector3 a = axis.normalized;
            Vector3 s = Vector3.ProjectOnPlane(side, a).normalized;
            Vector3 d = Vector3.Cross(a, s);
            for (int k = 0; k < 4; k++)
            {
                Vector3 c0 = Corner(s, d, k, rootWidth, rootWidth * depthRatio);
                Vector3 c1 = Corner(s, d, k + 1, rootWidth, rootWidth * depthRatio);
                Vector3 t0 = Corner(s, d, k, tipWidth, tipWidth * depthRatio);
                Vector3 t1 = Corner(s, d, k + 1, tipWidth, tipWidth * depthRatio);
                Vector3 n = (c0 + c1).normalized;
                int v0 = Add(root + c0, n, a, 0f, 0f);
                int v1 = Add(root + c1, n, a, 0f, 0f);
                int v2 = Add(root + t1, n, a, 1f, 1f);
                int v3 = Add(root + t0, n, a, 1f, 1f);
                Triangle(v0, v1, v2);
                Triangle(v0, v2, v3);
            }

            if (point > 0f)
            {
                Vector3 apex = a * point;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 t0 = Corner(s, d, k, tipWidth, tipWidth * depthRatio);
                    Vector3 t1 = Corner(s, d, k + 1, tipWidth, tipWidth * depthRatio);
                    Vector3 n = Vector3.Cross(t1 - t0, apex - t0).normalized;
                    if (Vector3.Dot(n, t0 + t1) < 0f) n = -n;
                    int v0 = Add(root + t0, n, a, 1f, 1f);
                    int v1 = Add(root + t1, n, a, 1f, 1f);
                    int v2 = Add(root + apex, n, a, 1f, capShade);
                    Triangle(v0, v1, v2);
                }
            }
            else
            {
                int v0 = Add(root + Corner(s, d, 0, tipWidth, tipWidth * depthRatio), a, a, 1f, capShade);
                int v1 = Add(root + Corner(s, d, 1, tipWidth, tipWidth * depthRatio), a, a, 1f, capShade);
                int v2 = Add(root + Corner(s, d, 2, tipWidth, tipWidth * depthRatio), a, a, 1f, capShade);
                int v3 = Add(root + Corner(s, d, 3, tipWidth, tipWidth * depthRatio), a, a, 1f, capShade);
                Triangle(v0, v1, v2);
                Triangle(v0, v2, v3);
            }

            return piece;
        }

        /// <summary>A small box that slides along its axis, for peak markers.</summary>
        public int Tile(Vector3 centre, Vector3 axis, Vector3 side, float width, float depth, float thickness)
        {
            int piece = Begin();
            Vector3 a = axis.normalized;
            Vector3 s = Vector3.ProjectOnPlane(side, a).normalized;
            Vector3 d = Vector3.Cross(a, s);
            Vector3 x = s * (width * 0.5f);
            Vector3 y = a * (thickness * 0.5f);
            Vector3 z = d * (depth * 0.5f);
            Box(centre, a, y, x, z);
            Box(centre, a, -y, z, x);
            Box(centre, a, x, z, y);
            Box(centre, a, -x, y, z);
            Box(centre, a, z, y, x);
            Box(centre, a, -z, x, y);
            return piece;
        }

        /// <summary>A faceted octahedron that slides along its axis.</summary>
        public int Gem(Vector3 centre, Vector3 axis, Vector3 side, float radius, float halfHeight)
        {
            int piece = Begin();
            Vector3 a = axis.normalized;
            Vector3 s = Vector3.ProjectOnPlane(side, a).normalized;
            Vector3 d = Vector3.Cross(a, s);
            for (int k = 0; k < 4; k++)
            {
                Vector3 e0 = Equator(s, d, k) * radius;
                Vector3 e1 = Equator(s, d, k + 1) * radius;
                for (int end = -1; end <= 1; end += 2)
                {
                    Vector3 apex = a * (halfHeight * end);
                    Vector3 n = Vector3.Cross(e1 - e0, apex - e0).normalized;
                    if (Vector3.Dot(n, e0 + e1 + apex) < 0f) n = -n;
                    int v0 = Add(centre + e0, n, a, 0f, 1f);
                    int v1 = Add(centre + e1, n, a, 0f, 1f);
                    int v2 = Add(centre + apex, n, a, 0f, 1f);
                    Triangle(v0, v1, v2);
                }
            }

            return piece;
        }

        /// <summary>Creates the renderer. Call once, after every piece has been added.</summary>
        public void Commit(string name, Transform parent, Material material, Bounds bounds)
        {
            int count = _vertex.Count;
            _lifts = _lift.ToArray();
            _starts = _first.ToArray();
            _drive = new Vector2[count];
            _color = new Color[count];
            for (int i = 0; i < count; i++)
            {
                _drive[i] = new Vector2(0f, 1f);
                _color[i] = Color.white;
            }

            _mesh = new Mesh { name = name };
            if (count > 65000) _mesh.indexFormat = IndexFormat.UInt32;
            _mesh.MarkDynamic();
            _mesh.SetVertices(_vertex);
            _mesh.SetNormals(_normal);
            _mesh.SetUVs(0, _shade);
            _mesh.SetUVs(1, _axis);
            _mesh.SetUVs(2, _drive);
            _mesh.colors = _color;
            _mesh.SetTriangles(_index, 0);
            _mesh.bounds = bounds;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Piece grows to <paramref name="length"/> and slides <paramref name="offset"/> metres along its axis.</summary>
        public void Set(int piece, float length, float offset, float brightness)
        {
            int end = piece + 1 < _starts.Length ? _starts[piece + 1] : _drive.Length;
            for (int v = _starts[piece]; v < end; v++) _drive[v] = new Vector2(offset + _lifts[v] * length, brightness);
        }

        public void Paint(int piece, Color color)
        {
            Color c = CreatureDraw.ToVertex(color);
            int end = piece + 1 < _starts.Length ? _starts[piece + 1] : _color.Length;
            for (int v = _starts[piece]; v < end; v++) _color[v] = c;
        }

        public void Upload() => _mesh.SetUVs(2, _drive);

        public void UploadColors() => _mesh.colors = _color;

        public void Release() => CreatureDraw.DestroyOwned(_mesh);

        static Vector3 Corner(Vector3 s, Vector3 d, int k, float width, float depth)
        {
            int c = k & 3;
            float x = c == 0 || c == 3 ? 0.5f : -0.5f;
            float z = c < 2 ? 0.5f : -0.5f;
            return s * (x * width) + d * (z * depth);
        }

        static Vector3 Equator(Vector3 s, Vector3 d, int k)
        {
            int c = k & 3;
            return c == 0 ? s : c == 1 ? d : c == 2 ? -s : -d;
        }

        int Begin()
        {
            _first.Add(_vertex.Count);
            return _first.Count - 1;
        }

        void Box(Vector3 centre, Vector3 axis, Vector3 face, Vector3 u, Vector3 v)
        {
            Vector3 n = face.normalized;
            int v0 = Add(centre + face + u + v, n, axis, 0f, 1f);
            int v1 = Add(centre + face - u + v, n, axis, 0f, 1f);
            int v2 = Add(centre + face - u - v, n, axis, 0f, 1f);
            int v3 = Add(centre + face + u - v, n, axis, 0f, 1f);
            Triangle(v0, v1, v2);
            Triangle(v0, v2, v3);
        }

        int Add(Vector3 position, Vector3 normal, Vector3 axis, float lift, float along)
        {
            _vertex.Add(position);
            _normal.Add(normal);
            _axis.Add(axis);
            _lift.Add(lift);
            _shade.Add(new Vector2(0f, along));
            return _vertex.Count - 1;
        }

        // Winds each triangle to face the way its normal points, judged with the bar partly grown.
        void Triangle(int a, int b, int c)
        {
            Vector3 pa = _vertex[a] + _axis[a] * (_lift[a] * 0.1f);
            Vector3 pb = _vertex[b] + _axis[b] * (_lift[b] * 0.1f);
            Vector3 pc = _vertex[c] + _axis[c] * (_lift[c] * 0.1f);
            bool flip = Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), _normal[a]) < 0f;
            _index.Add(a);
            _index.Add(flip ? c : b);
            _index.Add(flip ? b : c);
        }
    }

    /// <summary>
    /// Soft additive glows and strips in the visual's own space, one draw call. Each slot is a quad: either a
    /// round glow facing the viewer, or a strip along a segment that fades away from it.
    /// </summary>
    sealed class BarsGlow
    {
        readonly Vector3[] _vertex;
        readonly Color[] _color;
        readonly Vector2[] _corner;
        readonly Vector3[] _axis;
        readonly Vector3[] _drive;
        readonly Vector2[] _fall;
        readonly Mesh _mesh;
        readonly Bounds _bounds;

        public BarsGlow(string name, int quads, Transform parent, Material material, Bounds bounds)
        {
            int count = quads * 4;
            _vertex = new Vector3[count];
            _color = new Color[count];
            _corner = new Vector2[count];
            _axis = new Vector3[count];
            _drive = new Vector3[count];
            _fall = new Vector2[count];
            var index = new int[quads * 6];
            for (int q = 0; q < quads; q++)
            {
                int v = q * 4;
                int i = q * 6;
                index[i] = v;
                index[i + 1] = v + 1;
                index[i + 2] = v + 2;
                index[i + 3] = v;
                index[i + 4] = v + 2;
                index[i + 5] = v + 3;
            }

            // Glows are drawn larger than the points they sit on (a kick halo reaches a third of a metre past
            // the tallest bar), so the culling box gets a margin that the callers' solid bounds do not have.
            bounds.Expand(0.8f);
            _bounds = bounds;
            _mesh = new Mesh { name = name };
            if (count > 65000) _mesh.indexFormat = IndexFormat.UInt32;
            _mesh.MarkDynamic();
            _mesh.vertices = _vertex;
            _mesh.triangles = index;
            _mesh.bounds = bounds;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>A round glow at <paramref name="centre"/> pushed <paramref name="push"/> metres along <paramref name="axis"/>.</summary>
        public void Dot(int slot, Vector3 centre, Vector3 axis, float push, float radius, Color color, float strength)
        {
            Color c = CreatureDraw.ToVertex(color);
            int v = slot * 4;
            for (int k = 0; k < 4; k++, v++)
            {
                var corner = new Vector2(k == 1 || k == 2 ? 1f : -1f, k >= 2 ? 1f : -1f);
                _vertex[v] = centre;
                _axis[v] = axis;
                _corner[v] = corner;
                _fall[v] = corner;
                _drive[v] = new Vector3(push, radius, strength);
                _color[v] = c;
            }
        }

        public void Dot(int slot, Vector3 centre, float radius, Color color, float strength)
        {
            Dot(slot, centre, Vector3.zero, 0f, radius, color, strength);
        }

        /// <summary>A strip from the edge <paramref name="a"/>-<paramref name="b"/> fading out toward <paramref name="drop"/>.</summary>
        public void Strip(int slot, Vector3 a, Vector3 b, Vector3 drop, Color color, float strength)
        {
            Color c = CreatureDraw.ToVertex(color);
            int v = slot * 4;
            for (int k = 0; k < 4; k++, v++)
            {
                bool far = k >= 2;
                Vector3 edge = k == 0 || k == 3 ? a : b;
                _vertex[v] = far ? edge + drop : edge;
                _axis[v] = Vector3.zero;
                _corner[v] = Vector2.zero;
                _fall[v] = new Vector2(0f, far ? 1f : 0f);
                _drive[v] = new Vector3(0f, 0f, strength);
                _color[v] = c;
            }
        }

        public void Hide(int slot)
        {
            int v = slot * 4;
            for (int k = 0; k < 4; k++, v++)
            {
                _vertex[v] = Vector3.zero;
                _corner[v] = Vector2.zero;
                _drive[v] = Vector3.zero;
            }
        }

        public void Upload()
        {
            _mesh.vertices = _vertex;
            _mesh.colors = _color;
            _mesh.SetUVs(0, _corner);
            _mesh.SetUVs(1, _axis);
            _mesh.SetUVs(2, _drive);
            _mesh.SetUVs(3, _fall);
            _mesh.bounds = _bounds;
        }

        public void Release() => CreatureDraw.DestroyOwned(_mesh);
    }
}
