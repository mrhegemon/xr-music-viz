using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Soft additive light for Multi-Ring Spectrum, in one mesh and one draw call: glows that sit on the bars, lit
    /// treads and risers of the tiers, the stage and the sparks. Every shape is built once with its anchor, corners
    /// and colour; each frame the visual only says how high to lift a light, how big it is and how bright, and the
    /// XrMusicViz/MultiRingLight shader does the rest, so a tick uploads one small stream and allocates nothing.
    /// (The shared RingLightMesh of the other ring scenes is a different kit; this one is only for Multi-Ring Spectrum.)
    /// </summary>
    sealed class MultiRingLightMesh
    {
        /// <summary>Round glow, bright in the middle; also the fade of a tread or riser away from its lit edge.</summary>
        public const float Round = 0f;

        /// <summary>A tube: soft across, even along, rounded at the ends.</summary>
        public const float Tube = 1f;

        /// <summary>A spark: a small hard bright core with a faint halo.</summary>
        public const float Spark = 2f;

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        readonly List<Vector3> _vertex = new List<Vector3>();
        readonly List<Vector4> _shape = new List<Vector4>();
        readonly List<Vector4> _fall = new List<Vector4>();
        readonly List<int> _index = new List<int>();

        Vector4[] _drive;
        Color[] _color;
        Bounds _bounds;
        Mesh _mesh;
        int _quads;

        public int Quads => _quads;

        /// <summary>
        /// A glow that turns to face the viewer but keeps its long side along the visual's up axis, anchored at
        /// <paramref name="anchor"/>. Its two radii (metres) come with every <see cref="Drive"/>.
        /// </summary>
        public int Billboard(Vector3 anchor, float profile)
        {
            return Add(anchor, anchor, anchor, anchor,
                new Vector4(-1f, -1f, 0f, 1f), new Vector4(1f, -1f, 0f, 1f), new Vector4(1f, 1f, 0f, 1f), new Vector4(-1f, 1f, 0f, 1f),
                new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f), profile);
        }

        /// <summary>A round or tube glow lying flat (horizontal) in the visual's space, centred on <paramref name="centre"/>.</summary>
        public int Floor(Vector3 centre, float profile)
        {
            return Add(centre, centre, centre, centre,
                new Vector4(-1f, 0f, -1f, 0f), new Vector4(1f, 0f, -1f, 0f), new Vector4(1f, 0f, 1f, 0f), new Vector4(-1f, 0f, 1f, 0f),
                new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f), profile);
        }

        /// <summary>
        /// A quad with its corners given in the visual's space. The falloff coordinates say where each corner is in the
        /// glow: (0, 0) is its brightest and (0, 1) gone, so a tread or riser fades away from the edge that is lit.
        /// </summary>
        public int Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 fa, Vector2 fb, Vector2 fc, Vector2 fd, float profile)
        {
            return Add(a, b, c, d, Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, fa, fb, fc, fd, profile);
        }

        int Add(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 sa, Vector4 sb, Vector4 sc, Vector4 sd,
            Vector2 fa, Vector2 fb, Vector2 fc, Vector2 fd, float profile)
        {
            int v = _vertex.Count;
            _vertex.Add(a);
            _vertex.Add(b);
            _vertex.Add(c);
            _vertex.Add(d);
            _shape.Add(sa);
            _shape.Add(sb);
            _shape.Add(sc);
            _shape.Add(sd);
            _fall.Add(new Vector4(fa.x, fa.y, profile, 0f));
            _fall.Add(new Vector4(fb.x, fb.y, profile, 0f));
            _fall.Add(new Vector4(fc.x, fc.y, profile, 0f));
            _fall.Add(new Vector4(fd.x, fd.y, profile, 0f));
            _index.Add(v);
            _index.Add(v + 1);
            _index.Add(v + 2);
            _index.Add(v);
            _index.Add(v + 2);
            _index.Add(v + 3);
            return _quads++;
        }

        /// <summary>Creates the renderer. Call once, after every shape has been added.</summary>
        public void Commit(string name, Transform parent, Material material, Bounds bounds)
        {
            int count = _vertex.Count;
            _bounds = bounds;
            _drive = new Vector4[count];
            _color = new Color[count];
            for (int i = 0; i < count; i++) _color[i] = Color.white;

            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _mesh.SetVertices(_vertex);
            _mesh.SetUVs(0, _shape);
            _mesh.SetUVs(1, _fall);
            _mesh.SetUVs(2, _drive);
            _mesh.colors = _color;
            _mesh.SetTriangles(_index, 0);
            // The shader moves every light, so the culling box is given by hand and never recalculated.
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
        /// Per frame: lifts the light <paramref name="up"/> metres along the visual's up axis, sets its size
        /// (<paramref name="across"/> and <paramref name="along"/> scale a billboard's two radii and a floor glow's
        /// extent) and its strength; above 1 the colour burns toward white.
        /// </summary>
        public void Drive(int quad, float up, float across, float along, float strength)
        {
            var drive = new Vector4(up, across, along, strength);
            int v = quad * 4;
            _drive[v] = drive;
            _drive[v + 1] = drive;
            _drive[v + 2] = drive;
            _drive[v + 3] = drive;
        }

        /// <summary>A light with no strength draws nothing.</summary>
        public void Hide(int quad) => Drive(quad, 0f, 0f, 0f, 0f);

        /// <summary>The light's palette colour: see CreatureDraw.ToVertex.</summary>
        public void Paint(int quad, Color color)
        {
            int v = quad * 4;
            _color[v] = color;
            _color[v + 1] = color;
            _color[v + 2] = color;
            _color[v + 3] = color;
        }

        /// <summary>After <see cref="Paint"/>: the colours rarely change, so they are not sent every frame.</summary>
        public void UploadColors() => _mesh.SetColors(_color, 0, _color.Length, Quiet);

        /// <summary>Every frame.</summary>
        public void Upload()
        {
            _mesh.SetUVs(2, _drive, 0, _drive.Length, Quiet);
            _mesh.bounds = _bounds;
        }

        public void Release() => CreatureDraw.DestroyOwned(_mesh);
    }
}
