using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// One dynamic mesh (one draw call) for Spore Flock, shaded by XrMusicViz/SporeCell: billboard sprites (soft
    /// dots, glints and living cells) and one ring that always faces the viewer. Reserve the pieces, call
    /// <see cref="Create"/>, then write them each frame and <see cref="Upload"/>. Colours are linear (see
    /// <see cref="FlockGlow.Ink(UnityEngine.Color)"/>), may exceed 1, and alpha is strength.
    /// Writing and uploading allocate nothing.
    /// </summary>
    sealed class SporeGlow
    {
        // Shape codes, the same numbers as in XrSporeCell.shader.
        public const float SoftDot = 0f;
        public const float Star = 1f;
        public const float Sparkle = 2f;
        public const float Echo = 3f;
        public const float CellCode = 4f;
        const float ViewRing = 30f;
        const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices
                                     | MeshUpdateFlags.DontNotifyMeshUsers;

        readonly List<int> _spriteStarts = new List<int>();
        readonly List<int> _ringStarts = new List<int>();
        readonly List<int> _ringLengths = new List<int>();
        readonly List<int> _indexPlan = new List<int>();
        int _vertexCount;

        int[] _sprites;
        int[] _rings;
        int[] _lengths;
        Vector3[] _positions;
        Vector3[] _normals;
        Color[] _colors;
        Vector4[] _uvs;
        Mesh _mesh;
        Material _material;
        Bounds _bounds;

        /// <summary>Reserve sprites that always face the viewer. Returns the id of the first.</summary>
        public int Sprites(int count)
        {
            int first = _spriteStarts.Count;
            for (int i = 0; i < count; i++)
            {
                int v = _vertexCount;
                _spriteStarts.Add(v);
                _indexPlan.Add(v);
                _indexPlan.Add(v + 2);
                _indexPlan.Add(v + 1);
                _indexPlan.Add(v + 1);
                _indexPlan.Add(v + 2);
                _indexPlan.Add(v + 3);
                _vertexCount += 4;
            }

            return first;
        }

        /// <summary>Reserve circles that always face the viewer, each drawn with this many points. Returns the id of the first.</summary>
        public int Rings(int count, int points)
        {
            points = Mathf.Max(8, points);
            int first = _ringStarts.Count;
            for (int r = 0; r < count; r++)
            {
                int start = _vertexCount;
                _ringStarts.Add(start);
                _ringLengths.Add(points);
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

        /// <summary>
        /// Build the mesh and its renderer under <paramref name="parent"/>. Cells are brighter by <paramref name="near"/>
        /// on the side of the flock facing the viewer and by <paramref name="far"/> on the far side, measured over
        /// <paramref name="span"/> metres either side of the middle of the mesh's transform.
        /// </summary>
        public void Create(string name, Transform parent, Bounds bounds, float near, float far, float span)
        {
            _bounds = bounds;
            _sprites = _spriteStarts.ToArray();
            _rings = _ringStarts.ToArray();
            _lengths = _ringLengths.ToArray();
            _positions = new Vector3[_vertexCount];
            _normals = new Vector3[_vertexCount];
            _colors = new Color[_vertexCount];
            _uvs = new Vector4[_vertexCount];

            Shader shader = Shader.Find("XrMusicViz/SporeCell");
            if (shader == null)
            {
                // The stock flock shader draws every code from 3.5 up as a spore, so the flock still shows.
                Debug.LogError("XrMusicViz: shader XrMusicViz/SporeCell is missing.");
                shader = Shader.Find("XrMusicViz/FlockGlow");
            }

            if (shader != null)
            {
                _material = new Material(shader) { name = name + " Cells" };
                if (_material.HasProperty("_DepthNear")) _material.SetFloat("_DepthNear", near);
                if (_material.HasProperty("_DepthFar")) _material.SetFloat("_DepthFar", far);
                if (_material.HasProperty("_DepthSpan")) _material.SetFloat("_DepthSpan", span);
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

        /// <summary>A round sprite of the given shape (<see cref="SoftDot"/>, <see cref="Star"/>, <see cref="Sparkle"/>, <see cref="Echo"/>).</summary>
        public void Sprite(int id, Vector3 centre, float radius, Color color, float shape)
        {
            Write(_sprites[id], centre, radius, color, shape, Vector3.zero);
        }

        /// <summary>
        /// A living cell. <paramref name="seed"/> (0..1) makes each one different, <paramref name="wobble"/> is how far the
        /// membrane bulges (0.05 is a breath, 0.15 is a jelly), <paramref name="glint"/> is a sparkle running round the
        /// membrane and <paramref name="flash"/> thickens the membrane and flares the nucleus (all 0..1).
        /// </summary>
        public void Cell(int id, Vector3 centre, float radius, Color color, float seed, float wobble, float glint, float flash)
        {
            Write(_sprites[id], centre, radius, color, CellCode + Mathf.Clamp(seed, 0f, 0.97f), new Vector3(wobble, glint, flash));
        }

        public void HideSprite(int id) => Write(_sprites[id], Vector3.zero, 0f, default, SoftDot, Vector3.zero);

        void Write(int v, Vector3 centre, float radius, Color color, float shape, Vector3 extra)
        {
            _positions[v] = centre;
            _positions[v + 1] = centre;
            _positions[v + 2] = centre;
            _positions[v + 3] = centre;
            _colors[v] = color;
            _colors[v + 1] = color;
            _colors[v + 2] = color;
            _colors[v + 3] = color;
            _normals[v] = extra;
            _normals[v + 1] = extra;
            _normals[v + 2] = extra;
            _normals[v + 3] = extra;
            _uvs[v] = new Vector4(-1f, -1f, radius, shape);
            _uvs[v + 1] = new Vector4(1f, -1f, radius, shape);
            _uvs[v + 2] = new Vector4(-1f, 1f, radius, shape);
            _uvs[v + 3] = new Vector4(1f, 1f, radius, shape);
        }

        /// <summary>A circle that always faces the viewer, drawn with a ring reserved for it.</summary>
        public void Ring(int ring, Vector3 centre, float radius, float halfWidth, Color color)
        {
            int v = _rings[ring];
            int points = _lengths[ring];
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

        public void HideRing(int ring)
        {
            int v = _rings[ring];
            int end = v + _lengths[ring] * 2;
            for (; v < end; v++) _uvs[v].z = 0f;
        }

        public void Upload()
        {
            if (_mesh == null) return;
            Push();
        }

        void Push()
        {
            _mesh.SetVertices(_positions, 0, _positions.Length, Fast);
            _mesh.SetNormals(_normals, 0, _normals.Length, Fast);
            _mesh.SetColors(_colors, 0, _colors.Length, Fast);
            _mesh.SetUVs(0, _uvs, 0, _uvs.Length, Fast);
        }

        public void Destroy()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }
    }
}
