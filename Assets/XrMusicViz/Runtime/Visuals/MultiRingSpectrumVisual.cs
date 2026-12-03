using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Several concentric hanging rings of spectrum bars (multi-ring chandelier).</summary>
    public sealed class MultiRingSpectrumVisual : VisualBase
    {
        static readonly float[] Radii = { 0.55f, 0.9f, 1.25f, 1.6f };
        const int BarsPerRing = 36;
        const float MaxLen = 0.85f;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _root;
        Transform[] _bars;
        Renderer[] _renderers;
        int[] _bandMap;
        float _spin;

        public override string Name => "Multi-Ring Spectrum";

        protected override void OnBuild()
        {
            _root = new GameObject("MultiRing").transform;
            _root.SetParent(Root, false);
            int total = Radii.Length * BarsPerRing;
            _bars = new Transform[total];
            _renderers = new Renderer[total];
            _bandMap = new int[total];
            int n = 0;
            for (int r = 0; r < Radii.Length; r++)
            {
                float y = -0.15f * r;
                for (int i = 0; i < BarsPerRing; i++)
                {
                    GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    VisualUtil.StripCollider(bar);
                    float angle = i / (float)BarsPerRing * Mathf.PI * 2f + r * 0.08f;
                    Transform t = bar.transform;
                    t.SetParent(_root, false);
                    t.localPosition = new Vector3(Mathf.Sin(angle) * Radii[r], y, Mathf.Cos(angle) * Radii[r]);
                    t.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                    _renderers[n] = VisualUtil.PrepRenderer(bar, Context.BarMaterial);
                    _bars[n] = t;
                    _bandMap[n] = (i * Context.BandCount / BarsPerRing + r * 3) % Context.BandCount;
                    n++;
                }
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (6f + 28f * features.Loudness) * dt;
            _root.localRotation = Quaternion.Euler(12f + 8f * features.Bass, _spin, 0f);
            float pulse = 1f + 0.12f * features.Pulse;
            _root.localScale = new Vector3(pulse, 1f, pulse);

            for (int i = 0; i < _bars.Length; i++)
            {
                float level = CoreMath.Clamp01(features.Bands[_bandMap[i]]);
                float len = Mathf.Max(0.03f, level * MaxLen * (0.7f + 0.3f * (i % Radii.Length) / (Radii.Length - 1f)));
                Transform t = _bars[i];
                Vector3 p = t.localPosition;
                t.localPosition = new Vector3(p.x, p.y - (len * 0.5f - Mathf.Abs(p.y) * 0f), p.z);
                // Reset Y relative to ring shelf then hang.
                float shelf = -0.15f * ((i / BarsPerRing) % Radii.Length);
                t.localPosition = new Vector3(p.x, shelf - len * 0.5f, p.z);
                t.localScale = new Vector3(0.035f, len, 0.035f);
                float hue = (i % BarsPerRing) / (float)BarsPerRing;
                VisualUtil.SetColor(_renderers[i], _block, VisualUtil.Glow(palette, hue, level));
            }
        }
    }
}
