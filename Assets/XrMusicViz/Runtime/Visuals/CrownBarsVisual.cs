using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Chandelier ring of spectrum bars hanging downward from above the head, with tip trails and sparkle.</summary>
    public sealed class CrownBarsVisual : VisualBase
    {
        const float Radius = 1.15f;
        const float MaxLength = 1.1f;
        const float BarWidth = 0.045f;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _ring;
        Transform[] _bars;
        Renderer[] _renderers;
        TrailRenderer[] _tipTrails;
        Transform[] _tips;
        ParticleSystem _sparkle;
        Material _particleMat;
        float _spin;

        public override string Name => "Crown Bars";

        protected override void OnBuild()
        {
            int count = Context.BandCount;
            _ring = new GameObject("Crown").transform;
            _ring.SetParent(Root, false);
            _bars = new Transform[count];
            _renderers = new Renderer[count];
            _tipTrails = new TrailRenderer[count];
            _tips = new Transform[count];
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);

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

                var tip = new GameObject($"Tip {i:00}").transform;
                tip.SetParent(t, false);
                tip.localPosition = new Vector3(0f, -0.5f, 0f);
                _tips[i] = tip;
                _tipTrails[i] = VisualUtil.MakeMotionTrail(tip, "Trail", Context.BarMaterial, 0.02f, 0.4f);
            }

            _sparkle = VisualUtil.MakeRichParticles(_ring, "Crown Sparkle", _particleMat, 160, trails: true, lifetime: 1.4f);
            var shape = _sparkle.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Radius;
            _sparkle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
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
                Color c = VisualUtil.Glow(palette, i / (float)(_bars.Length - 1), level);
                VisualUtil.SetColor(_renderers[i], _block, c);

                _tips[i].localPosition = new Vector3(0f, -0.5f, 0f);
                Gradient g = _tipTrails[i].colorGradient;
                g.SetKeys(
                    new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                    new[] { new GradientAlphaKey(0.85f * level, 0f), new GradientAlphaKey(0f, 1f) });
                _tipTrails[i].colorGradient = g;
                _tipTrails[i].widthMultiplier = 0.01f + 0.03f * level;
                _tipTrails[i].emitting = level > 0.08f;
            }

            var emission = _sparkle.emission;
            emission.rateOverTime = 20f + 140f * features.Loudness + (features.Beat ? 90f : 0f);
            var main = _sparkle.main;
            main.startColor = VisualUtil.Emissive(palette, 0.5f, features.Loudness, 1.9f);
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
        }
    }
}
