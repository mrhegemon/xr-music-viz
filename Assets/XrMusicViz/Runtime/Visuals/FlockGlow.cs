using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// One dynamic mesh (one draw call) of soft light for the comet, rain, constellation and flock visuals:
    /// billboard sprites, camera-facing ribbons and flat quads, shaded by XrMusicViz/FlockGlow.
    /// Reserve the pieces, call <see cref="Create"/>, then write them each frame and <see cref="Upload"/>.
    /// Colours are linear (see <see cref="Ink(Color)"/>), may exceed 1, and alpha is strength.
    /// Writing and uploading allocate nothing.
    /// </summary>
    sealed class FlockGlow
    {
        // Shape codes, the same numbers as in XrFlockGlow.shader.
        public const float SoftDot = 0f;
        public const float Star = 1f;
        public const float Sparkle = 2f;
        public const float Lantern = 3f;
        public const float Spore = 4f;
        public const float SoftRibbon = 10f;
        public const float CoreRibbon = 11f;
        public const float FlatRing = 20f;
        public const float FlatPool = 21f;
        public const float Sail = 22f;
        const float ViewRing = 30f;

        readonly List<int> _spriteStarts = new List<int>();
        readonly List<int> _ribbonStarts = new List<int>();
        readonly List<int> _ribbonLengths = new List<int>();
        readonly List<int> _quadStarts = new List<int>();
        readonly List<int> _indexPlan = new List<int>();
        int _vertexCount;

        int[] _sprites;
        int[] _ribbons;
        int[] _lengths;
        int[] _quads;
        Vector3[] _positions;
        Vector3[] _normals;
        Color[] _colors;
        Vector4[] _uvs;
        Mesh _mesh;
        Material _material;
        Bounds _bounds;

        /// <summary>Reserve round sprites that always face the viewer. Returns the id of the first.</summary>
        public int Sprites(int count)
        {
            int first = _spriteStarts.Count;
            for (int i = 0; i < count; i++) _spriteStarts.Add(AddQuadSlot());
            return first;
        }

        /// <summary>Reserve flat quads whose four corners the caller places. Returns the id of the first.</summary>
        public int Quads(int count)
        {
            int first = _quadStarts.Count;
            for (int i = 0; i < count; i++) _quadStarts.Add(AddQuadSlot());
            return first;
        }

        /// <summary>Reserve camera-facing ribbons of the same length. Returns the id of the first.</summary>
        public int Ribbons(int count, int points)
        {
            points = Mathf.Max(2, points);
            int first = _ribbonStarts.Count;
            for (int r = 0; r < count; r++)
            {
                int start = _vertexCount;
                _ribbonStarts.Add(start);
                _ribbonLengths.Add(points);
                for (int s = 0; s < points - 1; s++)
                {
                    int v = start + s * 2;
                    _indexPlan.Add(v);
                    _indexPlan.Add(v + 1);
                    _indexPlan.Add(v + 2);
                    _indexPlan.Add(v + 2);
                    _indexPlan.Add(v + 1);
                    _indexPlan.Add(v + 3);
                }

                _vertexCount += points * 2;
            }

            return first;
        }

        int AddQuadSlot()
        {
            int v = _vertexCount;
            _indexPlan.Add(v);
            _indexPlan.Add(v + 2);
            _indexPlan.Add(v + 1);
            _indexPlan.Add(v + 1);
            _indexPlan.Add(v + 2);
            _indexPlan.Add(v + 3);
            _vertexCount += 4;
            return v;
        }

        /// <summary>Build the mesh and its renderer under <paramref name="parent"/>.</summary>
        public void Create(string name, Transform parent, Material fallback, Bounds bounds)
        {
            _bounds = bounds;
            _sprites = _spriteStarts.ToArray();
            _ribbons = _ribbonStarts.ToArray();
            _lengths = _ribbonLengths.ToArray();
            _quads = _quadStarts.ToArray();
            _positions = new Vector3[_vertexCount];
            _normals = new Vector3[_vertexCount];
            _colors = new Color[_vertexCount];
            _uvs = new Vector4[_vertexCount];

            Shader shader = Shader.Find("XrMusicViz/FlockGlow");
            if (shader != null)
            {
                _material = new Material(shader) { name = name + " Glow" };
            }
            else
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/FlockGlow is missing.");
                Material line = VisualUtil.LineMaterial(fallback);
                _material = line != null ? new Material(line) { name = name + " Glow" } : null;
            }

            _mesh = new Mesh { name = name };
            _mesh.indexFormat = _vertexCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.MarkDynamic();
            Push();
            _mesh.SetTriangles(_indexPlan.ToArray(), 0, false);
            _mesh.bounds = _bounds;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public void Sprite(int id, Vector3 centre, float radius, Color color, float shape)
        {
            int v = _sprites[id];
            _positions[v] = centre;
            _positions[v + 1] = centre;
            _positions[v + 2] = centre;
            _positions[v + 3] = centre;
            _colors[v] = color;
            _colors[v + 1] = color;
            _colors[v + 2] = color;
            _colors[v + 3] = color;
            _uvs[v] = new Vector4(-1f, -1f, radius, shape);
            _uvs[v + 1] = new Vector4(1f, -1f, radius, shape);
            _uvs[v + 2] = new Vector4(-1f, 1f, radius, shape);
            _uvs[v + 3] = new Vector4(1f, 1f, radius, shape);
        }

        public void HideSprite(int id) => Sprite(id, Vector3.zero, 0f, default, SoftDot);

        /// <summary>One point of a ribbon. <paramref name="direction"/> is the way the ribbon runs there.</summary>
        public void RibbonPoint(int ribbon, int index, Vector3 position, Vector3 direction, float halfWidth, Color color, float shape)
        {
            int v = _ribbons[ribbon] + index * 2;
            float along = index / (float)(_lengths[ribbon] - 1);
            _positions[v] = position;
            _positions[v + 1] = position;
            _normals[v] = direction;
            _normals[v + 1] = direction;
            _colors[v] = color;
            _colors[v + 1] = color;
            _uvs[v] = new Vector4(along, -1f, halfWidth, shape);
            _uvs[v + 1] = new Vector4(along, 1f, halfWidth, shape);
        }

        /// <summary>A two point ribbon from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public void Segment(int ribbon, Vector3 a, Vector3 b, float halfWidth, Color color, float shape)
        {
            Vector3 direction = b - a;
            RibbonPoint(ribbon, 0, a, direction, halfWidth, color, shape);
            RibbonPoint(ribbon, 1, b, direction, halfWidth, color, shape);
        }

        /// <summary>A circle that always faces the viewer, drawn with a ribbon reserved for it.</summary>
        public void Ring(int ribbon, Vector3 centre, float radius, float halfWidth, Color color)
        {
            int v = _ribbons[ribbon];
            int points = _lengths[ribbon];
            for (int k = 0; k < points; k++, v += 2)
            {
                float angle = k * (Mathf.PI * 2f) / (points - 1);
                var spoke = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), radius);
                _positions[v] = centre;
                _positions[v + 1] = centre;
                _normals[v] = spoke;
                _normals[v + 1] = spoke;
                _colors[v] = color;
                _colors[v + 1] = color;
                _uvs[v] = new Vector4(0f, -1f, halfWidth, ViewRing);
                _uvs[v + 1] = new Vector4(0f, 1f, halfWidth, ViewRing);
            }
        }

        public void HideRibbon(int ribbon)
        {
            int v = _ribbons[ribbon];
            int end = v + _lengths[ribbon] * 2;
            for (; v < end; v++) _uvs[v].z = 0f;
        }

        /// <summary>A flat horizontal quad (a pool or ripple on the floor).</summary>
        public void Floor(int id, Vector3 centre, float radius, Color color, float shape)
        {
            Quad(id,
                new Vector3(centre.x - radius, centre.y, centre.z - radius),
                new Vector3(centre.x + radius, centre.y, centre.z - radius),
                new Vector3(centre.x - radius, centre.y, centre.z + radius),
                new Vector3(centre.x + radius, centre.y, centre.z + radius),
                color, shape);
        }

        public void Quad(int id, Vector3 bottomLeft, Vector3 bottomRight, Vector3 topLeft, Vector3 topRight, Color color, float shape)
        {
            int v = _quads[id];
            SetCorner(v, bottomLeft, new Vector4(-1f, -1f, 1f, shape), color, Vector3.zero);
            SetCorner(v + 1, bottomRight, new Vector4(1f, -1f, 1f, shape), color, Vector3.zero);
            SetCorner(v + 2, topLeft, new Vector4(-1f, 1f, 1f, shape), color, Vector3.zero);
            SetCorner(v + 3, topRight, new Vector4(1f, 1f, 1f, shape), color, Vector3.zero);
        }

        /// <summary>A diamond kite sail with its cross spar at <paramref name="spar"/> (-1 foot .. 1 nose).</summary>
        public void Diamond(int id, Vector3 foot, Vector3 left, Vector3 right, Vector3 nose, float spar, Color color, Color second)
        {
            int v = _quads[id];
            var other = new Vector3(second.r, second.g, second.b);
            SetCorner(v, foot, new Vector4(0f, -1f, spar, Sail), color, other);
            SetCorner(v + 1, left, new Vector4(-1f, spar, spar, Sail), color, other);
            SetCorner(v + 2, right, new Vector4(1f, spar, spar, Sail), color, other);
            SetCorner(v + 3, nose, new Vector4(0f, 1f, spar, Sail), color, other);
        }

        void SetCorner(int v, Vector3 position, Vector4 uv, Color color, Vector3 normal)
        {
            _positions[v] = position;
            _uvs[v] = uv;
            _colors[v] = color;
            _normals[v] = normal;
        }

        public void Upload()
        {
            if (_mesh == null) return;
            Push();
            _mesh.bounds = _bounds;
        }

        void Push()
        {
            _mesh.SetVertices(_positions);
            _mesh.SetNormals(_normals);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
        }

        public void Destroy()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        // ---- colour and motion helpers ----

        /// <summary>
        /// A palette colour as a light: dim stops are lifted (keeping their hue) so every element reads,
        /// then converted for the vertex stream.
        /// </summary>
        public static Color Ink(Color srgb)
        {
            float value = Mathf.Max(srgb.r, Mathf.Max(srgb.g, srgb.b));
            float gain = (0.55f + 0.45f * value) / Mathf.Max(value, 0.05f);
            var lifted = new Color(srgb.r * gain, srgb.g * gain, srgb.b * gain, 1f);
            return CreatureDraw.ToVertex(lifted);
        }

        public static Color Ink(Palette palette, float t) => Ink(palette.Sample(t));

        /// <summary>
        /// A palette colour leaning toward a creature's own colour. Grey palettes stay grey.
        /// </summary>
        public static Color Ink(Palette palette, float t, Color species, float weight)
        {
            Color c = palette.Sample(t);
            float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float low = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            float saturation = top > 0.001f ? (top - low) / top : 0f;
            return Ink(Color.Lerp(c, species, weight * saturation));
        }

        /// <summary>The same light, scaled in brightness, with the given strength.</summary>
        public static Color Light(Color c, float brightness, float strength)
        {
            return new Color(c.r * brightness, c.g * brightness, c.b * brightness, strength);
        }

        /// <summary>Move a light toward white.</summary>
        public static Color Whiten(Color c, float amount)
        {
            float k = Mathf.Clamp01(amount);
            return new Color(c.r + (1f - c.r) * k, c.g + (1f - c.g) * k, c.b + (1f - c.b) * k, c.a);
        }

        /// <summary>Frame rate independent smoothing with separate rise and fall times (seconds).</summary>
        public static float Follow(float current, float target, float dt, float rise, float fall)
        {
            float tau = target > current ? rise : fall;
            return current + (target - current) * (1f - Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f)));
        }
    }

    /// <summary>A tiny deterministic random source, so a visual looks the same every time it is built.</summary>
    struct FlockRandom
    {
        uint _state;

        public FlockRandom(uint seed)
        {
            _state = seed * 2654435761u + 1u;
        }

        /// <summary>0..1</summary>
        public float Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0xFFFFFF) / 16777216f;
        }

        public float Range(float from, float to) => from + (to - from) * Next();

        public int Index(int count) => Mathf.Min(count - 1, (int)(Next() * count));
    }
}
