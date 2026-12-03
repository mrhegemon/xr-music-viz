using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Twelve petals folded from the log bands, a stand-in for a pitch-class flower.</summary>
    public sealed class ChromaFlowerVisual : VisualBase
    {
        const int Petals = 12;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _flower;
        Transform[] _petals;
        Renderer[] _renderers;
        Transform _core;
        Renderer _coreRenderer;
        float _spin;

        public override string Name => "Chroma Flower";

        protected override void OnBuild()
        {
            _flower = new GameObject("Chroma Flower").transform;
            _flower.SetParent(Root, false);
            _petals = new Transform[Petals];
            _renderers = new Renderer[Petals];

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core";
            VisualUtil.StripCollider(core);
            core.transform.SetParent(_flower, false);
            _coreRenderer = VisualUtil.PrepRenderer(core, Context.BarMaterial);
            _core = core.transform;

            for (int i = 0; i < Petals; i++)
            {
                GameObject petal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                petal.name = $"Petal {i:00}";
                VisualUtil.StripCollider(petal);
                petal.transform.SetParent(_flower, false);
                _renderers[i] = VisualUtil.PrepRenderer(petal, Context.BarMaterial);
                _petals[i] = petal.transform;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (10f + 30f * features.Centroid) * dt;
            _flower.localRotation = Quaternion.Euler(90f, _spin, 0f);
            _core.localScale = Vector3.one * (0.1f + features.Pulse * 0.12f + features.Bass * 0.08f);
            VisualUtil.SetColor(_coreRenderer, _block, VisualUtil.Emissive(palette, features.Centroid, features.Loudness, 1.8f));

            for (int petal = 0; petal < Petals; petal++)
            {
                float level = Fold(features, petal);
                float yaw = petal / (float)Petals * 360f;
                float length = 0.12f + level * 0.7f;
                Transform t = _petals[petal];
                t.localRotation = Quaternion.Euler(0f, yaw, 0f);
                t.localPosition = t.localRotation * new Vector3(0f, 0f, 0.12f + length * 0.5f);
                t.localScale = new Vector3(0.05f + (features.TrebleBeat ? 0.02f : 0f), 0.02f, length);
                VisualUtil.SetColor(_renderers[petal], _block, VisualUtil.Glow(palette, petal / (float)(Petals - 1), level));
            }
        }

        static float Fold(AudioFeatures features, int petal)
        {
            int n = features.BandCount;
            if (n <= 0) return 0f;
            int start = (petal * n) / Petals;
            int end = ((petal + 1) * n) / Petals;
            if (end <= start) end = Mathf.Min(n, start + 1);
            float sum = 0f;
            int count = 0;
            for (int i = start; i < end && i < n; i++)
            {
                sum += features.Bands[i];
                count++;
            }

            return count == 0 ? 0f : sum / count;
        }
    }
}
