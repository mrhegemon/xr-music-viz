using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Neon ribbons spiraling down a central chandelier stem.</summary>
    public sealed class SpiralRibbonVisual : VisualBase
    {
        const int Ribbons = 5;
        const int Points = 80;
        const float Height = 1.4f;

        LineRenderer[] _ribbons;
        Transform _stem;
        Renderer _stemRenderer;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _spin;

        public override string Name => "Spiral Ribbons";

        protected override void OnBuild()
        {
            _scratch = new Vector3[Points];
            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            VisualUtil.StripCollider(stem);
            _stem = stem.transform;
            _stem.SetParent(Root, false);
            _stem.localPosition = new Vector3(0f, -Height * 0.5f, 0f);
            _stem.localScale = new Vector3(0.04f, Height * 0.5f, 0.04f);
            _stemRenderer = VisualUtil.PrepRenderer(stem, Context.BarMaterial);

            _ribbons = new LineRenderer[Ribbons];
            for (int i = 0; i < Ribbons; i++)
            {
                _ribbons[i] = VisualUtil.MakeLine(Root, $"Spiral {i}", Context.BarMaterial, 0.025f, Points);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (40f + 90f * features.Loudness);
            VisualUtil.SetColor(_stemRenderer, _block, VisualUtil.Glow(palette, 0.5f, 0.4f + features.Pulse));

            for (int r = 0; r < Ribbons; r++)
            {
                float offset = r / (float)Ribbons * Mathf.PI * 2f;
                float bandT = r / (float)Mathf.Max(1, Ribbons - 1);
                int band = Mathf.Clamp(Mathf.RoundToInt(bandT * (features.BandCount - 1)), 0, features.BandCount - 1);
                float level = CoreMath.Clamp01(features.Bands[band]);
                float radius = 0.25f + 0.55f * level + 0.15f * features.Loudness;

                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)(Points - 1);
                    float a = u * Mathf.PI * 6f + offset + _spin * Mathf.Deg2Rad;
                    float y = -u * Height;
                    float rad = radius * (0.4f + 0.6f * u);
                    _scratch[i] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                }
                _ribbons[r].SetPositions(_scratch);
                Color c = VisualUtil.Glow(palette, bandT, 0.45f + level);
                _ribbons[r].startColor = c;
                _ribbons[r].endColor = c;
                _ribbons[r].widthMultiplier = 0.012f + 0.03f * level;
            }
        }
    }
}
