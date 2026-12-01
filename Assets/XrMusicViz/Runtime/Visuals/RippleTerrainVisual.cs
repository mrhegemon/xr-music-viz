using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Concentric wireframe rings deformed into an overhead ripple terrain.</summary>
    public sealed class RippleTerrainVisual : VisualBase
    {
        const int RingCount = 18;
        const int Segments = 48;
        const float MaxRadius = 1.7f;
        const float MaxDisplace = 0.55f;

        LineRenderer[] _rings;
        Vector3[] _scratch;
        float _phase;

        public override string Name => "Ripple Terrain";

        protected override void OnBuild()
        {
            _rings = new LineRenderer[RingCount];
            _scratch = new Vector3[Segments + 1];
            for (int i = 0; i < RingCount; i++)
            {
                LineRenderer lr = VisualUtil.MakeLine(Root, $"Ring {i:00}", Context.BarMaterial, 0.012f, Segments + 1);
                lr.loop = true;
                _rings[i] = lr;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _phase += dt * (0.6f + 1.8f * features.Loudness);
            int bands = features.BandCount;

            for (int r = 0; r < RingCount; r++)
            {
                float t = r / (float)(RingCount - 1);
                float radius = Mathf.Lerp(0.12f, MaxRadius, t);
                int band = Mathf.Clamp(Mathf.RoundToInt(t * (bands - 1)), 0, bands - 1);
                float level = CoreMath.Clamp01(features.Bands[band]);
                // Center rings get bass; outer rings get treble energy.
                float energy = Mathf.Lerp(features.Bass, features.Treble, t) * 0.65f + level * 0.35f;

                for (int s = 0; s <= Segments; s++)
                {
                    float a = s / (float)Segments * Mathf.PI * 2f;
                    float wave = Mathf.Sin(a * 3f + _phase * 2f + r * 0.35f) * energy
                                 + Mathf.Sin(a * 7f - _phase * 3f) * features.Mid * 0.35f;
                    float y = -0.05f - wave * MaxDisplace * (1f - t * 0.35f) - features.Pulse * 0.08f * (1f - t);
                    _scratch[s] = new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
                }

                _rings[r].SetPositions(_scratch);
                Color c = VisualUtil.Glow(palette, t, 0.4f + energy);
                _rings[r].startColor = c;
                _rings[r].endColor = c;
                _rings[r].widthMultiplier = 0.008f + 0.02f * energy;
            }
        }
    }
}
