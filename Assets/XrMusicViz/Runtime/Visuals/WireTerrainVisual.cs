using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Triangulated wire sheet. Log bands lift the columns. A pointer pushes a mound;
    /// a pinch pulls the same wires higher.
    /// </summary>
    public sealed class WireTerrainVisual : VisualBase
    {
        readonly WireTerrainSim _sim = new WireTerrainSim();
        readonly Vector3[] _vertices = new Vector3[WireTerrainSim.Vertices];
        readonly Color[] _colors = new Color[WireTerrainSim.Vertices];
        readonly Color[] _haze = new Color[WireTerrainSim.Vertices];

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Mesh _fill;
        MeshRenderer _fillRenderer;
        RibbonMesh _wires;
        Material _ribbonMat;
        Material _fillMat;
        ParticleSystem _sparks;
        Material _particleMat;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.WireTerrain);
        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;

        public float VertexHeight(int x, int z)
        {
            int id = z * WireTerrainSim.Width + x;
            return _vertices[id].y;
        }

        protected override void OnBuild()
        {
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _ribbonMat = CreatureDraw.RibbonMaterial(Context.BarMaterial);
            _wires = new RibbonMesh("Wire Ribbons", _sim.LineIndices.Length / 2, 2, _ribbonMat, Root);

            int cellsX = WireTerrainSim.Width - 1;
            int cellsZ = WireTerrainSim.Height - 1;
            var tris = new int[cellsX * cellsZ * 6];
            int w = 0;
            for (int z = 0; z < cellsZ; z++)
            {
                for (int x = 0; x < cellsX; x++)
                {
                    int i = z * WireTerrainSim.Width + x;
                    tris[w++] = i;
                    tris[w++] = i + WireTerrainSim.Width;
                    tris[w++] = i + 1;
                    tris[w++] = i + 1;
                    tris[w++] = i + WireTerrainSim.Width;
                    tris[w++] = i + WireTerrainSim.Width + 1;
                }
            }

            _fill = new Mesh { name = "Wire Fill", indexFormat = IndexFormat.UInt16 };
            _fill.MarkDynamic();
            _fill.vertices = _vertices;
            _fill.triangles = tris;
            _fill.colors = _colors;
            Material additive = VisualUtil.AdditiveMaterial(Context.BarMaterial);
            _fillMat = additive != null ? new Material(additive) { name = "Wire Fill" } : Context.BarMaterial;
            var sheet = new GameObject("Wire Sheet");
            sheet.transform.SetParent(Root, false);
            sheet.AddComponent<MeshFilter>().sharedMesh = _fill;
            _fillRenderer = sheet.AddComponent<MeshRenderer>();
            _fillRenderer.sharedMaterial = _fillMat;
            // The sheet is only a faint haze under the wires; a lit solid surface reads as a game floor.
            if (_fillMat != Context.BarMaterial && _fillMat.HasProperty("_Color")) _fillMat.color = new Color(0.1f, 0.12f, 0.13f, 0.1f);
            if (_fillMat != Context.BarMaterial && _fillMat.HasProperty("_BaseColor")) _fillMat.SetColor("_BaseColor", new Color(0.1f, 0.12f, 0.13f, 0.1f));
            _fillRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _fillRenderer.receiveShadows = false;

            _sparks = VisualUtil.MakeRichParticles(Root, "Wire Sparks", _particleMat, XrDeviceBudget.WireParticles, trails: true, lifetime: 0.9f);
            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(XrDeviceBudget.WireExtentX, 0.4f, XrDeviceBudget.WireExtentZ);
            _sparks.transform.localPosition = new Vector3(0f, -0.4f, 0f);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            float max = 0.001f;
            for (int i = 0; i < WireTerrainSim.Vertices; i++)
            {
                _vertices[i] = CreatureDraw.Point(_sim.Positions, i);
                float h = _vertices[i].y + 0.55f;
                if (h > max) max = h;
            }

            for (int i = 0; i < WireTerrainSim.Vertices; i++)
            {
                float h = (_vertices[i].y + 0.55f) / max;
                _colors[i] = VisualUtil.Emissive(palette, Mathf.Lerp(0.05f, 0.22f, h), 0.35f + h, 1.8f);
            }

            for (int i = 0; i < _colors.Length; i++) _haze[i] = CreatureDraw.Hush(_colors[i]) * 0.12f;
            _fill.vertices = _vertices;
            _fill.colors = _haze;
            _fill.RecalculateBounds();
            float wireWidth = 0.012f + 0.01f * features.Bass;
            int edges = _sim.LineIndices.Length / 2;
            for (int e = 0; e < edges; e++)
            {
                int a = _sim.LineIndices[e * 2];
                int b = _sim.LineIndices[e * 2 + 1];
                _wires.WriteSegment(e, _vertices[a], _vertices[b], _colors[a], wireWidth);
            }

            _wires.Upload();
            Color wash = VisualUtil.Emissive(palette, 0.08f, 0.3f + features.Bass * 0.3f, 1.1f);
            wash.a = 0.07f;
            VisualUtil.SetColor(_fillRenderer, _block, wash);
            CreatureDraw.SetRate(_sparks, _sim.SparkRate);
            var main = _sparks.main;
            main.startColor = VisualUtil.Emissive(palette, features.Centroid, 0.6f + features.Flux, 2f);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_particleMat);
            CreatureDraw.DestroyOwned(_ribbonMat);
            if (_fillMat != null && (Context == null || _fillMat != Context.BarMaterial)) CreatureDraw.DestroyOwned(_fillMat);
            CreatureDraw.DestroyOwned(_fill);
            CreatureDraw.DestroyOwned(_wires != null ? _wires.Mesh : null);
            _particleMat = null;
            _ribbonMat = null;
            _fillMat = null;
            _fill = null;
        }
    }
}
