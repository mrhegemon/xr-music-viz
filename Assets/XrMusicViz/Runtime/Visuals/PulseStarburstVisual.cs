using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Radial starburst spikes from an overhead core — beat-reactive chandelier.</summary>
    public sealed class PulseStarburstVisual : VisualBase
    {
        const int Rays = 48;
        const int Points = 2;

        LineRenderer[] _rays;
        Transform _core;
        Renderer _coreRenderer;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        float _spin;

        public override string Name => "Pulse Starburst";

        protected override void OnBuild()
        {
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            VisualUtil.StripCollider(core);
            _core = core.transform;
            _core.SetParent(Root, false);
            _core.localPosition = new Vector3(0f, -0.2f, 0f);
            _coreRenderer = VisualUtil.PrepRenderer(core, Context.BarMaterial);

            _rays = new LineRenderer[Rays];
            for (int i = 0; i < Rays; i++)
            {
                _rays[i] = VisualUtil.MakeLine(Root, $"Ray {i}", Context.BarMaterial, 0.02f, Points);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (25f + 50f * features.Loudness);
            _core.localScale = Vector3.one * (0.12f + 0.25f * features.Pulse + 0.1f * features.Loudness);
            VisualUtil.SetColor(_coreRenderer, _block, VisualUtil.Glow(palette, 0.5f, 0.9f));

            for (int i = 0; i < Rays; i++)
            {
                float a = i / (float)Rays * Mathf.PI * 2f + _spin * Mathf.Deg2Rad;
                int band = i % features.BandCount;
                float level = CoreMath.Clamp01(features.Bands[band]);
                float len = 0.25f + level * 1.3f + features.Pulse * 0.35f;
                // Spikes mostly hang in a cone downward / outward.
                Vector3 dir = new Vector3(Mathf.Sin(a) * 0.85f, -0.55f, Mathf.Cos(a) * 0.85f).normalized;
                Vector3 origin = new Vector3(0f, -0.2f, 0f);
                _rays[i].SetPosition(0, origin);
                _rays[i].SetPosition(1, origin + dir * len);
                Color c = VisualUtil.Glow(palette, i / (float)Rays, level);
                _rays[i].startColor = c;
                _rays[i].endColor = new Color(c.r, c.g, c.b, 0.2f);
                _rays[i].widthMultiplier = 0.01f + 0.03f * level;
            }
        }
    }
}
