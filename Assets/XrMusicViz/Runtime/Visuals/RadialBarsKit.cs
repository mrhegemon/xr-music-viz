using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Everything the Radial Bars sun is made of except its rings, in one mesh and one draw call: soft beams of
    /// bloom, solid tapering rays, round beads (the peak marks and the sparks) and the glowing disc. Each piece is
    /// a quad in the sun's own plane. The shapes are built once; each frame the visual says how long each piece is,
    /// how far it is pushed along its direction and how bright it is, and XrMusicViz/RadialSun does the rest.
    /// Pieces are drawn in the order they were defined, so the back of the sun is defined first.
    /// </summary>
    sealed class RadialSunMesh
    {
        public const float Beam = 0f;
        public const float Body = 1f;
        public const float Bead = 2f;
        public const float Disc = 3f;

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        readonly Vector3[] _vertex;
        readonly Color[] _color;
        readonly Vector2[] _corner;
        readonly Vector4[] _shape;
        readonly Vector4[] _drive;
        readonly Mesh _mesh;
        readonly Bounds _bounds;
        bool _moved = true;

        public RadialSunMesh(string name, int quads, Transform parent, Material material, Bounds bounds)
        {
            int count = quads * 4;
            _bounds = bounds;
            _vertex = new Vector3[count];
            _color = new Color[count];
            _corner = new Vector2[count];
            _shape = new Vector4[count];
            _drive = new Vector4[count];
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
                _corner[v] = new Vector2(-1f, 0f);
                _corner[v + 1] = new Vector2(1f, 0f);
                _corner[v + 2] = new Vector2(1f, 1f);
                _corner[v + 3] = new Vector2(-1f, 1f);
                for (int k = 0; k < 4; k++) _color[v + k] = Color.white;
            }

            _mesh = new Mesh { name = name };
            if (count > 65000) _mesh.indexFormat = IndexFormat.UInt32;
            _mesh.MarkDynamic();
            _mesh.vertices = _vertex;
            _mesh.triangles = index;
            _mesh.SetUVs(0, _corner);
            _mesh.SetUVs(1, _shape);
            _mesh.SetUVs(2, _drive);
            _mesh.colors = _color;
            // The shader moves every piece, so the culling box is given by hand and never recalculated.
            _mesh.bounds = bounds;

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

        /// <summary>
        /// A ray or a beam starts at <paramref name="root"/> and runs along <paramref name="direction"/>; its half width
        /// is <paramref name="widthPerMetre"/> times its distance from the centre, so neighbouring rays of a sun sit
        /// side by side. A bead or the disc is centred on <paramref name="root"/> and moved along its direction.
        /// </summary>
        public void Define(int quad, float kind, Vector3 root, Vector2 direction, float widthPerMetre)
        {
            int v = quad * 4;
            for (int k = 0; k < 4; k++, v++)
            {
                _vertex[v] = root;
                _shape[v] = new Vector4(kind, direction.x, direction.y, widthPerMetre);
            }

            _moved = true;
        }

        /// <summary>The piece's vertex colour: see CreatureDraw.ToVertex.</summary>
        public void Paint(int quad, Color color)
        {
            int v = quad * 4;
            for (int k = 0; k < 4; k++, v++) _color[v] = color;
        }

        /// <summary>Moves a round piece to a new centre (sparks).</summary>
        public void Place(int quad, Vector3 centre)
        {
            int v = quad * 4;
            for (int k = 0; k < 4; k++, v++) _vertex[v] = centre;
            _moved = true;
        }

        /// <summary>
        /// Per frame. Rays and beams: <paramref name="size"/> is their length in metres and <paramref name="push"/> how
        /// far they are moved along their direction; <paramref name="heat"/> whitens the spine of a ray. Beads:
        /// <paramref name="size"/> is the half size of the quad and <paramref name="push"/> the distance along the
        /// direction. The disc: <paramref name="size"/> is the half size of its quad and <paramref name="heat"/> its radius.
        /// </summary>
        public void Drive(int quad, float size, float push, float brightness, float heat = 0f)
        {
            int v = quad * 4;
            var drive = new Vector4(size, push, brightness, heat);
            for (int k = 0; k < 4; k++, v++) _drive[v] = drive;
        }

        /// <summary>A piece with no size draws nothing.</summary>
        public void Hide(int quad)
        {
            int v = quad * 4;
            for (int k = 0; k < 4; k++, v++) _drive[v] = Vector4.zero;
        }

        /// <summary>After <see cref="Define"/> and <see cref="Paint"/>: the parts that rarely change.</summary>
        public void UploadShape()
        {
            _mesh.SetColors(_color, 0, _color.Length, Quiet);
            _mesh.SetUVs(1, _shape, 0, _shape.Length, Quiet);
            _mesh.bounds = _bounds;
        }

        /// <summary>Every frame.</summary>
        public void Upload()
        {
            if (_moved)
            {
                _mesh.SetVertices(_vertex, 0, _vertex.Length, Quiet);
                _moved = false;
            }

            _mesh.SetUVs(2, _drive, 0, _drive.Length, Quiet);
            _mesh.bounds = _bounds;
        }

        public void Release() => CreatureDraw.DestroyOwned(_mesh);
    }
}
