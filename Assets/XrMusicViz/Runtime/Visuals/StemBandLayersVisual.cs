using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Three hanging stem layers linked to bass / mid / treble, each with band ribbons, beads, and particles.
    /// </summary>
    public sealed class StemBandLayersVisual : VisualBase
    {
        const int RibbonsPerLayer = 8;
        const int RibbonPoints = 40;
        const int BeadsPerLayer = 12;

        static readonly float[] StemEnergy = new float[3];

        Transform _stem;
        Renderer _stemRenderer;
        Transform[] _layerRoots;
        LineRenderer[][] _ribbons;
        Renderer[][] _beads;
        TrailRenderer[][] _beadTrails;
        ParticleSystem[] _layerParticles;
        Material _particleMat;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _spin;

        public override string Name => "Stem Band Layers";

        protected override void OnBuild()
        {
            _scratch = new Vector3[RibbonPoints];
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);

            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            VisualUtil.StripCollider(stem);
            _stem = stem.transform;
            _stem.SetParent(Root, false);
            _stem.localPosition = new Vector3(0f, -0.55f, 0f);
            _stem.localScale = new Vector3(0.05f, 0.55f, 0.05f);
            _stemRenderer = VisualUtil.PrepRenderer(stem, Context.BarMaterial);

            _layerRoots = new Transform[3];
            _ribbons = new LineRenderer[3][];
            _beads = new Renderer[3][];
            _beadTrails = new TrailRenderer[3][];
            _layerParticles = new ParticleSystem[3];

            for (int layer = 0; layer < 3; layer++)
            {
                var root = new GameObject($"Layer {layer}").transform;
                root.SetParent(Root, false);
                root.localPosition = new Vector3(0f, -0.15f - layer * 0.38f, 0f);
                _layerRoots[layer] = root;

                _ribbons[layer] = new LineRenderer[RibbonsPerLayer];
                for (int r = 0; r < RibbonsPerLayer; r++)
                {
                    _ribbons[layer][r] = VisualUtil.MakeLine(root, $"Ribbon {r}", Context.BarMaterial, 0.02f, RibbonPoints);
                }

                _beads[layer] = new Renderer[BeadsPerLayer];
                _beadTrails[layer] = new TrailRenderer[BeadsPerLayer];
                for (int b = 0; b < BeadsPerLayer; b++)
                {
                    GameObject bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    VisualUtil.StripCollider(bead);
                    Transform t = bead.transform;
                    t.SetParent(root, false);
                    t.localScale = Vector3.one * 0.06f;
                    _beads[layer][b] = VisualUtil.PrepRenderer(bead, Context.BarMaterial);
                    _beadTrails[layer][b] = VisualUtil.MakeMotionTrail(t, "Trail", Context.BarMaterial, 0.02f, 0.45f);
                }

                _layerParticles[layer] = VisualUtil.MakeRichParticles(root, "Layer Particles", _particleMat, 90, trails: true, lifetime: 1.4f);
                var shape = _layerParticles[layer].shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.55f + layer * 0.15f;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (14f + 40f * features.Loudness);
            StemEnergy[0] = features.Bass;
            StemEnergy[1] = features.Mid;
            StemEnergy[2] = features.Treble;

            VisualUtil.SetColor(_stemRenderer, _block, VisualUtil.Emissive(palette, 0.5f, 0.4f + features.Pulse, 1.8f));
            _stem.localScale = new Vector3(0.04f + 0.04f * features.Loudness, 0.55f, 0.04f + 0.04f * features.Loudness);

            for (int layer = 0; layer < 3; layer++)
            {
                float energy = StemEnergy[layer];
                float hueBase = layer / 3f;
                Transform root = _layerRoots[layer];
                float yaw = _spin * (layer % 2 == 0 ? 1f : -1f) * (0.6f + energy);
                root.localRotation = Quaternion.Euler(8f * energy, yaw, 0f);
                float radius = 0.45f + layer * 0.2f + energy * 0.25f;

                for (int r = 0; r < RibbonsPerLayer; r++)
                {
                    float ribbonT = r / (float)RibbonsPerLayer;
                    float a0 = ribbonT * Mathf.PI * 2f;
                    for (int i = 0; i < RibbonPoints; i++)
                    {
                        float u = i / (float)(RibbonPoints - 1);
                        int band = BandForLayer(layer, u, features.BandCount);
                        float level = features.Bands[band];
                        float a = a0 + u * 1.8f + energy * 0.4f;
                        float rad = radius * (0.35f + u) + level * 0.35f;
                        float y = -u * (0.25f + 0.2f * energy) + Mathf.Sin(a * 3f + features.Time * 2f) * 0.04f * features.Flux;
                        _scratch[i] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                    }
                    _ribbons[layer][r].SetPositions(_scratch);
                    Color c = VisualUtil.Glow(palette, hueBase + ribbonT * 0.2f, 0.4f + energy);
                    _ribbons[layer][r].startColor = c;
                    _ribbons[layer][r].endColor = new Color(c.r, c.g, c.b, 0.2f);
                    _ribbons[layer][r].widthMultiplier = 0.01f + 0.03f * energy;
                }

                for (int b = 0; b < BeadsPerLayer; b++)
                {
                    float u = b / (float)BeadsPerLayer;
                    float a = u * Mathf.PI * 2f + yaw * Mathf.Deg2Rad;
                    int band = BandForLayer(layer, u, features.BandCount);
                    float level = features.Bands[band];
                    float rad = radius * (0.7f + 0.4f * level);
                    Transform bead = _beads[layer][b].transform;
                    bead.localPosition = new Vector3(Mathf.Cos(a) * rad, -0.05f - level * 0.2f, Mathf.Sin(a) * rad);
                    bead.localScale = Vector3.one * (0.04f + 0.08f * level);
                    Color c = VisualUtil.Emissive(palette, hueBase + u * 0.15f, level, 2f);
                    VisualUtil.SetColor(_beads[layer][b], _block, c);
                    Gradient g = _beadTrails[layer][b].colorGradient;
                    g.SetKeys(
                        new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                        new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
                    _beadTrails[layer][b].colorGradient = g;
                    _beadTrails[layer][b].widthMultiplier = 0.012f + 0.03f * level;
                }

                var emission = _layerParticles[layer].emission;
                emission.rateOverTime = 12f + 90f * energy + (LayerBeat(features, layer) ? 70f : 0f);
                var main = _layerParticles[layer].main;
                main.startColor = VisualUtil.Emissive(palette, hueBase + 0.1f, energy, 2.1f);
                var shape = _layerParticles[layer].shape;
                shape.radius = radius;
            }
        }

        static int BandForLayer(int layer, float u, int bandCount)
        {
            int third = Mathf.Max(1, bandCount / 3);
            int start = layer * third;
            int end = layer == 2 ? bandCount : start + third;
            int span = Mathf.Max(1, end - start);
            return Mathf.Clamp(start + Mathf.RoundToInt(u * (span - 1)), 0, bandCount - 1);
        }

        static bool LayerBeat(AudioFeatures features, int layer)
        {
            if (layer == 0) return features.Beat;
            if (layer == 1) return features.MidBeat;
            return features.TrebleBeat;
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
        }
    }
}
