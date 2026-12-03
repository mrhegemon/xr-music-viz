using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>A hanging mobile of stars. Neighbour lines breathe, and beats brighten the web.</summary>
    public sealed class ConstellationMobileVisual : VisualBase
    {
        const int Stars = 20;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        readonly Vector3[] _base = new Vector3[Stars];
        Transform _mobile;
        Transform[] _stars;
        Renderer[] _renderers;
        LineRenderer[] _links;
        float _sway;

        public override string Name => "Constellation Mobile";

        protected override void OnBuild()
        {
            _mobile = new GameObject("Constellation").transform;
            _mobile.SetParent(Root, false);
            _stars = new Transform[Stars];
            _renderers = new Renderer[Stars];
            _links = new LineRenderer[Stars];

            for (int i = 0; i < Stars; i++)
            {
                float y = -0.15f - (i % 5) * 0.28f;
                float radius = 0.25f + (i % 5) * 0.22f;
                float a = i * 2.399963f;
                _base[i] = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);

                GameObject star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                star.name = $"Star {i:00}";
                VisualUtil.StripCollider(star);
                star.transform.SetParent(_mobile, false);
                _renderers[i] = VisualUtil.PrepRenderer(star, Context.BarMaterial);
                _stars[i] = star.transform;
                _links[i] = VisualUtil.MakeLine(_mobile, $"Link {i:00}", Context.BarMaterial, 0.01f, 2);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sway += dt;
            _mobile.localRotation = Quaternion.Euler(0f, _sway * 10f, Mathf.Sin(_sway * 0.6f) * 8f * features.Bass);
            float kick = features.Beat ? 1f : features.Pulse;

            for (int i = 0; i < Stars; i++)
            {
                float level = VisualUtil.SampleBand(features, i, Stars);
                Vector3 n = _base[i].sqrMagnitude > 1e-4f ? _base[i].normalized : Vector3.forward;
                Vector3 pos = _base[i] + n * (level * 0.22f) + Vector3.up * Mathf.Sin(_sway * 1.4f + i) * 0.04f * features.Mid;
                _stars[i].localPosition = pos;
                _stars[i].localScale = Vector3.one * (0.035f + level * 0.07f + kick * 0.02f);
                VisualUtil.SetColor(_renderers[i], _block, VisualUtil.GlowByLevel(palette, level));

                int other = (i + 3) % Stars;
                _links[i].SetPosition(0, pos);
                _links[i].SetPosition(1, _stars[other].localPosition);
                Color c = palette.Sample(i / (float)(Stars - 1));
                c.a = 0.35f + 0.65f * level;
                _links[i].startColor = c;
                _links[i].endColor = c;
                _links[i].widthMultiplier = 0.006f + 0.02f * kick;
            }
        }
    }
}
