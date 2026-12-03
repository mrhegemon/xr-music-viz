using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Mirrored wedges. The fan spins with centroid and flares on beats.</summary>
    public sealed class KaleidoscopeFanVisual : VisualBase
    {
        const int Wedges = 12;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _fan;
        Transform[] _wedges;
        Renderer[] _renderers;
        float _spin;

        public override string Name => "Kaleidoscope Fan";

        protected override void OnBuild()
        {
            _fan = new GameObject("Kaleidoscope").transform;
            _fan.SetParent(Root, false);
            _wedges = new Transform[Wedges * 2];
            _renderers = new Renderer[Wedges * 2];

            for (int mirror = 0; mirror < 2; mirror++)
            {
                for (int i = 0; i < Wedges; i++)
                {
                    int idx = mirror * Wedges + i;
                    GameObject wedge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wedge.name = $"Wedge {idx:00}";
                    VisualUtil.StripCollider(wedge);
                    wedge.transform.SetParent(_fan, false);
                    _renderers[idx] = VisualUtil.PrepRenderer(wedge, Context.BarMaterial);
                    _wedges[idx] = wedge.transform;
                }
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += (20f + 70f * features.Centroid) * dt;
            if (features.Beat) _spin += 18f * features.BeatStrength;
            _fan.localRotation = Quaternion.Euler(70f, _spin, 0f);
            float flare = 0.75f + features.Loudness * 0.7f + features.Pulse * 0.35f;

            for (int mirror = 0; mirror < 2; mirror++)
            {
                float sign = mirror == 0 ? 1f : -1f;
                for (int i = 0; i < Wedges; i++)
                {
                    int idx = mirror * Wedges + i;
                    float level = VisualUtil.SampleBand(features, i, Wedges);
                    float yaw = sign * (i / (float)Wedges) * 180f;
                    float reach = (0.25f + level * 0.85f) * flare;
                    Transform t = _wedges[idx];
                    t.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    t.localPosition = t.localRotation * new Vector3(0f, 0f, reach * 0.5f);
                    t.localScale = new Vector3(0.04f + (1f - level) * 0.03f, 0.018f, reach);
                    float tint = mirror == 0 ? i / (float)(Wedges - 1) : 1f - i / (float)(Wedges - 1);
                    VisualUtil.SetColor(_renderers[idx], _block, VisualUtil.Glow(palette, tint, level));
                }
            }
        }
    }
}
