using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// The Unity side of a Tónandi creature: one mesh from <see cref="TonandiGeometry"/> and one material, with
    /// the sim's uniforms and the palette ramp uploaded each tick. The vertex shader does the posing, so a
    /// tick allocates nothing. Owns the mesh and the material; call <see cref="Release"/> on teardown.
    /// </summary>
    sealed class TonandiDraw
    {
        static readonly int RampId = Shader.PropertyToID("_Ramp");
        static readonly int CoralId = Shader.PropertyToID("_Coral");

        readonly TonandiUniform[] _uniforms;
        readonly int[] _ids;
        readonly Vector4[][] _vectors;
        readonly float[] _stops = new float[TonandiColor.RampSize * 3];
        readonly TonandiUniform _ramp = new TonandiUniform("_Ramp", TonandiColor.RampSize);
        readonly Vector4[] _rampVectors = new Vector4[TonandiColor.RampSize];
        TonandiUniform _coral;
        Vector4[] _coralVectors;

        public Mesh Mesh { get; private set; }
        public Material Material { get; private set; }

        public TonandiDraw(Transform parent, string name, string shaderName, TonandiMesh data,
            TonandiUniform[] uniforms, Bounds bounds, Material fallback)
        {
            _uniforms = uniforms;
            _ids = new int[uniforms.Length];
            _vectors = new Vector4[uniforms.Length][];
            for (int i = 0; i < uniforms.Length; i++)
            {
                _ids[i] = Shader.PropertyToID(uniforms[i].Name);
                _vectors[i] = new Vector4[uniforms[i].Count];
            }

            Mesh = BuildMesh(name, data, bounds);
            Material = BuildMaterial(shaderName, name, fallback);
            AddRenderer(parent, name, Mesh, Material);
        }

        /// <summary>Adds the coral ramp Crimson Branch's shader reads.</summary>
        public void UseCoral()
        {
            _coral = new TonandiUniform("_Coral", TonandiColor.CoralSize);
            _coralVectors = new Vector4[TonandiColor.CoralSize];
        }

        public void Apply(Palette palette)
        {
            if (Material == null) return;
            for (int i = 0; i < _uniforms.Length; i++)
            {
                Copy(_uniforms[i], _vectors[i]);
                if (_uniforms[i].IsArray) Material.SetVectorArray(_ids[i], _vectors[i]);
                else Material.SetVector(_ids[i], _vectors[i][0]);
            }

            for (int i = 0; i < TonandiColor.RampSize; i++)
            {
                Color c = palette != null ? palette.Sample(i / (float)(TonandiColor.RampSize - 1)) : Color.white;
                _stops[i * 3] = c.r;
                _stops[i * 3 + 1] = c.g;
                _stops[i * 3 + 2] = c.b;
            }

            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            TonandiColor.FillRamp(_stops, TonandiColor.RampSize, linear, _ramp);
            Copy(_ramp, _rampVectors);
            Material.SetVectorArray(RampId, _rampVectors);
            if (_coral == null) return;
            TonandiColor.FillCoral(_stops, TonandiColor.RampSize, linear, _coral);
            Copy(_coral, _coralVectors);
            Material.SetVectorArray(CoralId, _coralVectors);
        }

        public void Release()
        {
            CreatureDraw.DestroyOwned(Mesh);
            CreatureDraw.DestroyOwned(Material);
            Mesh = null;
            Material = null;
        }

        static void Copy(TonandiUniform from, Vector4[] to)
        {
            float[] v = from.Values;
            for (int i = 0; i < to.Length; i++) to[i] = new Vector4(v[i * 4], v[i * 4 + 1], v[i * 4 + 2], v[i * 4 + 3]);
        }

        /// <summary>A renderer that neither casts nor takes light: these creatures are their own light.</summary>
        public static MeshRenderer AddRenderer(Transform parent, string name, Mesh mesh, Material material)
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
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        public static Material BuildMaterial(string shaderName, string name, Material fallback)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null) return new Material(shader) { name = name };
            Debug.LogError($"XrMusicViz: shader {shaderName} is missing.");
            return fallback != null ? new Material(fallback) { name = name } : null;
        }

        /// <summary>The bounds are given because the shader moves the vertices after culling has looked.</summary>
        public static Mesh BuildMesh(string name, TonandiMesh data, Bounds bounds)
        {
            int count = data.Vertices.Count;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv0 = new Vector4[count];
            var uv1 = new Vector4[count];
            var uv2 = new Vector4[count];
            var uv3 = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                TonandiVertex v = data.Vertices[i];
                positions[i] = new Vector3(v.Position.X, v.Position.Y, v.Position.Z);
                normals[i] = new Vector3(v.Normal.X, v.Normal.Y, v.Normal.Z);
                uv0[i] = new Vector4(v.Uv0.X, v.Uv0.Y, v.Uv0.Z, v.Uv0.W);
                uv1[i] = new Vector4(v.Uv1.X, v.Uv1.Y, v.Uv1.Z, v.Uv1.W);
                uv2[i] = new Vector4(v.Uv2.X, v.Uv2.Y, v.Uv2.Z, v.Uv2.W);
                uv3[i] = new Vector4(v.Uv3.X, v.Uv3.Y, v.Uv3.Z, v.Uv3.W);
            }

            var mesh = new Mesh { name = name, indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetUVs(3, uv3);
            mesh.SetTriangles(data.Indices, 0, false);
            mesh.bounds = bounds;
            return mesh;
        }
    }

    /// <summary>
    /// Where a mouse or a finger on a screen is really pointing. The app hands such a pointer over as a point on
    /// the plane through the stage that faces the camera: right for a creature that hangs on that plane, wrong for
    /// one that stands on a floor or lives at another depth. The line of sight, from the camera through that
    /// point, says what is pointed at. Fingertips and controllers are already where they are, and so is every
    /// hand in edit mode, where there is no viewer to aim from.
    /// </summary>
    static class TonandiAim
    {
        /// <summary>The camera a screen pointer was cast from, or null for anything that is not one.</summary>
        public static Camera SightOf(VisualHandPoint hand)
        {
            if (!hand.Active || hand.Direct || !Application.isPlaying) return null;
            Camera cam = Camera.main;
            return cam != null && !cam.stereoEnabled ? cam : null;
        }

        /// <summary>
        /// The point on the floor <c>y = floorY</c> of <paramref name="holder"/> that the line of sight through
        /// <paramref name="pointer"/> (in the holder's space) meets, in the holder's space. False when it is
        /// pointed at the sky, or from below the floor.
        /// </summary>
        public static bool OnFloor(Camera cam, Transform holder, Vector3 pointer, float floorY, out Vector3 at)
        {
            Vector3 eye = holder.InverseTransformPoint(cam.transform.position);
            Vector3 toward = pointer - eye;
            float above = eye.y - floorY;
            at = default;
            if (above <= 0.02f || toward.y >= -1e-4f) return false;
            float t = above / -toward.y;
            at = new Vector3(eye.x + toward.x * t, floorY, eye.z + toward.z * t);
            return true;
        }
    }
}
