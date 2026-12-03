using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Two counter-rotating helices of lanterns around a dim stem.</summary>
    public sealed class HelixLanternVisual : VisualBase
    {
        const int PerHelix = 18;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _rootSpin;
        Transform[] _lanterns;
        Renderer[] _renderers;
        float _spin;

        public override string Name => "Helix Lanterns";

        protected override void OnBuild()
        {
            _rootSpin = new GameObject("Helix").transform;
            _rootSpin.SetParent(Root, false);
            _lanterns = new Transform[PerHelix * 2];
            _renderers = new Renderer[PerHelix * 2];

            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "Stem";
            VisualUtil.StripCollider(stem);
            stem.transform.SetParent(_rootSpin, false);
            stem.transform.localScale = new Vector3(0.04f, 0.85f, 0.04f);
            stem.transform.localPosition = new Vector3(0f, -0.7f, 0f);
            Renderer stemRenderer = VisualUtil.PrepRenderer(stem, Context.BarMaterial);
            VisualUtil.SetColor(stemRenderer, _block, new Color(0.12f, 0.14f, 0.2f));

            for (int h = 0; h < 2; h++)
            {
                for (int i = 0; i < PerHelix; i++)
                {
                    int idx = h * PerHelix + i;
                    GameObject lantern = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    lantern.name = $"Lantern {idx:00}";
                    VisualUtil.StripCollider(lantern);
                    lantern.transform.SetParent(_rootSpin, false);
                    _renderers[idx] = VisualUtil.PrepRenderer(lantern, Context.BarMaterial);
                    _lanterns[idx] = lantern.transform;
                }
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (12f + 40f * features.Mid) * dt;
            float breathe = 1f + 0.12f * features.Pulse;

            for (int h = 0; h < 2; h++)
            {
                float direction = h == 0 ? 1f : -1f;
                for (int i = 0; i < PerHelix; i++)
                {
                    int idx = h * PerHelix + i;
                    float u = i / (float)(PerHelix - 1);
                    float y = -u * 1.45f;
                    float angle = direction * (u * Mathf.PI * 4f + _spin * Mathf.Deg2Rad) + h * Mathf.PI;
                    float radius = (0.35f + 0.25f * features.Bass) * breathe;
                    float level = VisualUtil.SampleBand(features, i + h * 3, PerHelix);
                    Transform t = _lanterns[idx];
                    t.localPosition = new Vector3(Mathf.Sin(angle) * radius, y, Mathf.Cos(angle) * radius);
                    float s = 0.045f + level * 0.09f;
                    t.localScale = new Vector3(s, s * 1.35f, s);
                    t.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                    VisualUtil.SetColor(_renderers[idx], _block, VisualUtil.Glow(palette, u, level));
                }
            }
        }
    }
}
