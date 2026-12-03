using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Layered petals that open with loudness and tilt with the spectral centroid.</summary>
    public sealed class LotusCanopyVisual : VisualBase
    {
        const int Layers = 3;
        const int Petals = 12;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _bloom;
        Transform[] _petals;
        Renderer[] _renderers;
        float _spin;

        public override string Name => "Lotus Canopy";

        protected override void OnBuild()
        {
            _bloom = new GameObject("Lotus").transform;
            _bloom.SetParent(Root, false);
            _petals = new Transform[Layers * Petals];
            _renderers = new Renderer[Layers * Petals];

            GameObject heart = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            heart.name = "Heart";
            VisualUtil.StripCollider(heart);
            heart.transform.SetParent(_bloom, false);
            heart.transform.localScale = Vector3.one * 0.16f;
            VisualUtil.PrepRenderer(heart, Context.BarMaterial);

            for (int layer = 0; layer < Layers; layer++)
            {
                for (int i = 0; i < Petals; i++)
                {
                    int idx = layer * Petals + i;
                    GameObject petal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    petal.name = $"Petal {idx:00}";
                    VisualUtil.StripCollider(petal);
                    petal.transform.SetParent(_bloom, false);
                    _renderers[idx] = VisualUtil.PrepRenderer(petal, Context.BarMaterial);
                    _petals[idx] = petal.transform;
                }
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (8f + 20f * features.Mid) * dt;
            _bloom.localRotation = Quaternion.Euler(0f, _spin, 0f);
            float open = Mathf.Lerp(62f, 12f, features.Loudness);
            open -= features.Pulse * 10f;

            for (int layer = 0; layer < Layers; layer++)
            {
                float radius = 0.28f + layer * 0.22f;
                float length = 0.22f + layer * 0.08f + features.Bass * 0.12f;
                for (int i = 0; i < Petals; i++)
                {
                    int idx = layer * Petals + i;
                    float yaw = (i + layer * 0.5f) / Petals * 360f;
                    float level = VisualUtil.SampleBand(features, i + layer, Petals);
                    Transform t = _petals[idx];
                    t.localRotation = Quaternion.Euler(open + layer * 8f - features.Centroid * 18f, yaw, 0f);
                    t.localPosition = t.localRotation * new Vector3(0f, 0f, radius);
                    t.localScale = new Vector3(0.045f + level * 0.04f, 0.02f, length);
                    VisualUtil.SetColor(_renderers[idx], _block, VisualUtil.Glow(palette, (i + layer) / (float)(Petals + Layers), level));
                }
            }
        }
    }
}
