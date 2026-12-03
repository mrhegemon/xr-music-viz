using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Radial starburst spikes from an overhead core — beat-reactive chandelier with bloom and sparks.</summary>
    public sealed class PulseStarburstVisual : VisualBase
    {
        const int Rays = 48;
        const int Points = 2;

        LineRenderer[] _rays;
        Transform _core;
        Renderer _coreRenderer;
        Renderer[] _bloomShells;
        ParticleSystem _sparks;
        Material _particleMat;
        Material _additiveMat;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        float _spin;

        public override string Name => "Pulse Starburst";

        protected override void OnBuild()
        {
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _additiveMat = VisualUtil.AdditiveMaterial(Context.BarMaterial);

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            VisualUtil.StripCollider(core);
            _core = core.transform;
            _core.SetParent(Root, false);
            _core.localPosition = new Vector3(0f, -0.2f, 0f);
            _coreRenderer = VisualUtil.PrepRenderer(core, Context.BarMaterial);
            _bloomShells = VisualUtil.MakeBloomShells(_core, _additiveMat != null ? _additiveMat : Context.BarMaterial, 3, 0.3f);

            _rays = new LineRenderer[Rays];
            for (int i = 0; i < Rays; i++)
            {
                _rays[i] = VisualUtil.MakeLine(Root, $"Ray {i}", Context.BarMaterial, 0.02f, Points);
            }

            _sparks = VisualUtil.MakeRichParticles(Root, "Starburst Sparks", _particleMat, 180, trails: true, lifetime: 1.1f);
            _sparks.transform.localPosition = new Vector3(0f, -0.2f, 0f);
            var emission = _sparks.emission;
            emission.rateOverTime = 20f;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (25f + 50f * features.Loudness);
            _core.localScale = Vector3.one * (0.12f + 0.25f * features.Pulse + 0.1f * features.Loudness);
            VisualUtil.SetColor(_coreRenderer, _block, VisualUtil.Emissive(palette, 0.5f, 0.9f, 2.4f));

            for (int i = 0; i < _bloomShells.Length; i++)
            {
                float t = i / (float)Mathf.Max(1, _bloomShells.Length - 1);
                _bloomShells[i].transform.localScale = Vector3.one * ((0.3f + t * 0.5f) * (1f + 0.5f * features.Pulse));
                Color bc = VisualUtil.Emissive(palette, 0.45f, 0.5f + features.Pulse, 1.8f);
                bc.a = 0.1f + 0.16f * (1f - t) * features.Pulse;
                VisualUtil.SetColor(_bloomShells[i], _block, bc);
            }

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
                Color c = VisualUtil.Emissive(palette, i / (float)Rays, level, 1.7f);
                _rays[i].startColor = c;
                _rays[i].endColor = new Color(c.r, c.g, c.b, 0.2f);
                _rays[i].widthMultiplier = 0.01f + 0.03f * level;
            }

            var emission = _sparks.emission;
            emission.rateOverTime = 15f + 150f * features.Loudness + (features.Beat ? 120f : 0f);
            var main = _sparks.main;
            main.startColor = VisualUtil.Emissive(palette, features.Centroid, 0.7f + features.Pulse, 2.2f);
            if (features.Beat) _sparks.Emit(Mathf.RoundToInt(20 + 40 * features.BeatStrength));
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
            _additiveMat = null;
        }
    }
}
