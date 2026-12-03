using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Overhead synthwave-style canopy: a scrolling mesh whose rows encode band energy with light noise,
    /// inspired by third-octave terrain demos (original mesh path, no copied shaders/jobs code).
    /// </summary>
    public sealed class SynthwaveCanopyVisual : VisualBase
    {
        const int Resolution = 33;
        const float Extent = 2.4f;
        const float MaxRise = 0.55f;

        Mesh _mesh;
        MeshFilter _filter;
        MeshRenderer _renderer;
        Vector3[] _vertices;
        int[] _triangles;
        Color[] _colors;
        float[] _history;
        int _historyWrite;
        float _scroll;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        public override string Name => "Synthwave Canopy";

        protected override void OnBuild()
        {
            int count = Resolution * Resolution;
            _vertices = new Vector3[count];
            _colors = new Color[count];
            _history = new float[Resolution * Context.BandCount];
            _triangles = new int[(Resolution - 1) * (Resolution - 1) * 6];

            int tri = 0;
            for (int z = 0; z < Resolution - 1; z++)
            {
                for (int x = 0; x < Resolution - 1; x++)
                {
                    int i = z * Resolution + x;
                    _triangles[tri++] = i;
                    _triangles[tri++] = i + Resolution;
                    _triangles[tri++] = i + 1;
                    _triangles[tri++] = i + 1;
                    _triangles[tri++] = i + Resolution;
                    _triangles[tri++] = i + Resolution + 1;
                }
            }

            for (int z = 0; z < Resolution; z++)
            {
                for (int x = 0; x < Resolution; x++)
                {
                    float u = x / (float)(Resolution - 1);
                    float v = z / (float)(Resolution - 1);
                    _vertices[z * Resolution + x] = new Vector3(
                        (u - 0.5f) * Extent,
                        -0.05f,
                        (v - 0.5f) * Extent);
                    _colors[z * Resolution + x] = Color.white;
                }
            }

            _mesh = new Mesh { name = "Synthwave Canopy", indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.triangles = _triangles;
            _mesh.colors = _colors;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();

            var go = new GameObject("Canopy Mesh");
            go.transform.SetParent(Root, false);
            go.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            _filter = go.AddComponent<MeshFilter>();
            _filter.sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = Context.BarMaterial;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _scroll += dt * (0.35f + 1.1f * features.Loudness);
            PushHistory(features);

            float half = Extent * 0.5f;
            for (int z = 0; z < Resolution; z++)
            {
                float rowT = z / (float)(Resolution - 1);
                int histRow = (_historyWrite - 1 - z + Resolution) % Resolution;
                for (int x = 0; x < Resolution; x++)
                {
                    float colT = x / (float)(Resolution - 1);
                    float xPos = (colT - 0.5f) * Extent;
                    // Soft middle corridor like synthwave roads, without copying their math.
                    float corridor = Mathf.SmoothStep(0f, 1f, Mathf.Abs(xPos) / (half * 0.28f));
                    int band = Mathf.Clamp(Mathf.FloorToInt(colT * (features.BandCount - 1)), 0, features.BandCount - 1);
                    float energy = _history[histRow * features.BandCount + band];
                    float noise = 0.5f + 0.5f * Mathf.Sin((_scroll * 2f + x * 0.35f + z * 0.2f) * Mathf.PI);
                    float rise = energy * MaxRise * corridor * (0.75f + 0.35f * noise);
                    rise += features.Pulse * 0.06f * (1f - rowT) * corridor;

                    int index = z * Resolution + x;
                    _vertices[index] = new Vector3(xPos, -0.08f - rise, (rowT - 0.5f) * Extent);
                    _colors[index] = VisualUtil.Glow(palette, colT * 0.85f + 0.1f * features.Centroid, 0.35f + energy);
                }
            }

            _mesh.vertices = _vertices;
            _mesh.colors = _colors;
            _mesh.RecalculateNormals();
            VisualUtil.SetColor(_renderer, _block, VisualUtil.Glow(palette, 0.55f, 0.55f + features.Loudness));
        }

        void PushHistory(AudioFeatures features)
        {
            int bands = features.BandCount;
            int offset = _historyWrite * bands;
            for (int b = 0; b < bands; b++)
            {
                _history[offset + b] = CoreMath.Clamp01(features.Bands[b]);
            }
            _historyWrite = (_historyWrite + 1) % Resolution;
        }

        protected override void OnTeardown()
        {
            if (_mesh != null)
            {
                Object.Destroy(_mesh);
                _mesh = null;
            }
        }
    }
}
