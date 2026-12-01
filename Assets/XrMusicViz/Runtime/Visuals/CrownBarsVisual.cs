using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Chandelier ring of spectrum bars hanging downward from above the head.</summary>
    public sealed class CrownBarsVisual : VisualBase
    {
        const float Radius = 1.15f;
        const float MaxLength = 1.1f;
        const float BarWidth = 0.045f;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _ring;
        Transform[] _bars;
        Renderer[] _renderers;
        float _spin;

        public override string Name => "Crown Bars";

        protected override void OnBuild()
        {
            int count = Context.BandCount;
            _ring = new GameObject("Crown").transform;
            _ring.SetParent(Root, false);
            _bars = new Transform[count];
            _renderers = new Renderer[count];

            for (int i = 0; i < count; i++)
            {
                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"Bar {i:00}";
                VisualUtil.StripCollider(bar);
                float angle = i / (float)count * Mathf.PI * 2f;
                Transform t = bar.transform;
                t.SetParent(_ring, false);
                t.localPosition = new Vector3(Mathf.Sin(angle) * Radius, 0f, Mathf.Cos(angle) * Radius);
                t.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                _renderers[i] = VisualUtil.PrepRenderer(bar, Context.BarMaterial);
                _bars[i] = t;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (8f + 35f * features.Loudness) * dt;
            _ring.localRotation = Quaternion.Euler(0f, _spin, 0f);
            _ring.localScale = Vector3.one * (1f + 0.1f * features.Pulse);

            for (int i = 0; i < _bars.Length; i++)
            {
                float level = CoreMath.Clamp01(features.Bands[i]);
                float len = Mathf.Max(0.04f, level * MaxLength);
                Transform t = _bars[i];
                Vector3 p = t.localPosition;
                // Hang down from the crown plane toward the user.
                t.localPosition = new Vector3(p.x, -len * 0.5f, p.z);
                t.localScale = new Vector3(BarWidth, len, BarWidth);
                VisualUtil.SetColor(_renderers[i], _block, VisualUtil.Glow(palette, i / (float)(_bars.Length - 1), level));
            }
        }
    }
}
