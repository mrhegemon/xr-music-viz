using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Mirrored jagged neon ribbons with particle bloom clusters (overhead arc).</summary>
    public sealed class JaggedNeonRibbonVisual : VisualBase
    {
        const int Points = 72;
        const int Ribbons = 4;

        LineRenderer[] _ribbons;
        ParticleSystem _bloom;
        Material _particleMat;
        Vector3[] _scratch;
        float _phase;

        public override string Name => "Jagged Neon Ribbons";

        protected override void OnBuild()
        {
            _scratch = new Vector3[Points];
            _ribbons = new LineRenderer[Ribbons];
            for (int i = 0; i < Ribbons; i++)
            {
                _ribbons[i] = VisualUtil.MakeLine(Root, $"Ribbon {i}", Context.BarMaterial, 0.03f, Points);
            }

            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _bloom = VisualUtil.MakeRichParticles(Root, "Bloom", _particleMat, 200, trails: true, lifetime: 1.6f);
            var shape = _bloom.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.2f, 0.4f, 0.6f);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _phase += dt * (2f + 4f * features.Loudness);
            var emission = _bloom.emission;
            emission.rateOverTime = 20f + 160f * features.Flux + (features.Beat ? 120f : 0f);
            var main = _bloom.main;
            main.startColor = VisualUtil.Emissive(palette, 0.65f, 0.6f + features.Pulse, 2f);

            for (int r = 0; r < Ribbons; r++)
            {
                float mirror = r % 2 == 0 ? 1f : -1f;
                float layer = r / (float)(Ribbons - 1);
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)(Points - 1);
                    int band = Mathf.Clamp(Mathf.RoundToInt(u * (features.BandCount - 1)), 0, features.BandCount - 1);
                    float level = CoreMath.Clamp01(features.Bands[band]);
                    float jagged = (level * 2f - 1f) * (0.35f + 0.4f * features.Loudness);
                    jagged += Mathf.Sin(u * 40f + _phase * 5f + r) * 0.04f * features.Treble;
                    float x = Mathf.Lerp(-1.5f, 1.5f, u);
                    float y = -0.25f - layer * 0.12f + jagged * mirror;
                    float z = Mathf.Sin(u * Mathf.PI) * 0.35f * mirror + Mathf.Sin(_phase + u * 6f) * 0.08f;
                    _scratch[i] = new Vector3(x, y, z);
                }
                _ribbons[r].SetPositions(_scratch);
                Color c = VisualUtil.Glow(palette, layer, 0.5f + features.Loudness * 0.5f);
                _ribbons[r].startColor = c;
                _ribbons[r].endColor = VisualUtil.Glow(palette, 1f - layer, 0.5f + features.Pulse);
                _ribbons[r].widthMultiplier = 0.015f + 0.04f * features.Loudness;
            }
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
        }
    }
}
