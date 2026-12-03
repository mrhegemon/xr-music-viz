using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Emissive core + additive bloom shells + rich particle nova. Passthrough-friendly (no opaque backdrop).
    /// </summary>
    public sealed class BloomNovaVisual : VisualBase
    {
        const int Spokes = 36;
        const int ShellCount = 4;

        Transform _core;
        Renderer _coreRenderer;
        Renderer[] _shells;
        LineRenderer[] _spokes;
        ParticleSystem _sparks;
        ParticleSystem _burst;
        Material _particleMat;
        Material _additiveMat;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        float _spin;
        float _flash;

        public override string Name => "Bloom Nova";

        protected override void OnBuild()
        {
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _additiveMat = VisualUtil.AdditiveMaterial(Context.BarMaterial);

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            VisualUtil.StripCollider(core);
            _core = core.transform;
            _core.SetParent(Root, false);
            _core.localPosition = new Vector3(0f, -0.25f, 0f);
            _coreRenderer = VisualUtil.PrepRenderer(core, Context.BarMaterial);

            _shells = VisualUtil.MakeBloomShells(_core, _additiveMat != null ? _additiveMat : Context.BarMaterial, ShellCount, 0.35f);

            _spokes = new LineRenderer[Spokes];
            for (int i = 0; i < Spokes; i++)
            {
                _spokes[i] = VisualUtil.MakeLine(Root, $"Spoke {i}", Context.BarMaterial, 0.018f, 2);
            }

            _sparks = VisualUtil.MakeRichParticles(Root, "Nova Sparks", _particleMat, 280, trails: true, lifetime: 1.8f);
            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            _burst = VisualUtil.MakeRichParticles(Root, "Nova Burst", _particleMat, 160, trails: true, lifetime: 0.9f);
            var burstEmission = _burst.emission;
            burstEmission.rateOverTime = 0f;
            var burstShape = _burst.shape;
            burstShape.shapeType = ParticleSystemShapeType.Sphere;
            burstShape.radius = 0.15f;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (18f + 70f * features.Loudness);
            if (features.Beat || features.Flux > 0.55f)
            {
                _flash = 1f;
                _burst.Emit(Mathf.RoundToInt(24 + 50 * features.BeatStrength + 30 * features.Flux));
            }
            _flash = Mathf.Max(0f, _flash - dt * 2.8f);

            float pulse = 1f + 0.55f * features.Pulse + 0.35f * _flash;
            _core.localScale = Vector3.one * (0.18f + 0.22f * features.Loudness) * pulse;
            VisualUtil.SetColor(_coreRenderer, _block, VisualUtil.Emissive(palette, 0.55f, 0.75f + features.Pulse, 2.6f));

            for (int i = 0; i < _shells.Length; i++)
            {
                float t = i / (float)Mathf.Max(1, _shells.Length - 1);
                float scale = (0.35f + t * 0.55f) * (1f + 0.4f * features.Bass + 0.25f * _flash);
                _shells[i].transform.localScale = Vector3.one * scale;
                Color c = VisualUtil.Emissive(palette, 0.2f + t * 0.6f, 0.35f + features.Loudness * 0.5f, 1.8f - t * 0.4f);
                c.a = 0.12f + 0.18f * (1f - t) * (0.5f + features.Pulse);
                VisualUtil.SetColor(_shells[i], _block, c);
            }

            Vector3 origin = new Vector3(0f, -0.25f, 0f);
            for (int i = 0; i < Spokes; i++)
            {
                float a = i / (float)Spokes * Mathf.PI * 2f + _spin * Mathf.Deg2Rad * 0.4f;
                int band = i * features.BandCount / Spokes;
                float level = features.Bands[band];
                float len = 0.35f + level * 1.15f + features.Pulse * 0.25f + _flash * 0.2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), -0.35f - 0.2f * features.Treble, Mathf.Sin(a)).normalized;
                _spokes[i].SetPosition(0, origin);
                _spokes[i].SetPosition(1, origin + dir * len);
                Color c = VisualUtil.Emissive(palette, i / (float)Spokes, level, 1.7f);
                _spokes[i].startColor = c;
                _spokes[i].endColor = new Color(c.r, c.g, c.b, 0.1f);
                _spokes[i].widthMultiplier = 0.01f + 0.035f * level;
            }

            var emission = _sparks.emission;
            emission.rateOverTime = 35f + 220f * features.Loudness + (features.TrebleBeat ? 80f : 0f);
            var main = _sparks.main;
            main.startColor = VisualUtil.Emissive(palette, 0.4f + 0.3f * features.Centroid, features.Loudness, 2f);
            main.startSize = 0.03f + 0.07f * features.Treble;
            var sparkShape = _sparks.shape;
            sparkShape.radius = 0.15f + 0.35f * features.Bass;

            var burstMain = _burst.main;
            burstMain.startColor = VisualUtil.Emissive(palette, features.Centroid, 0.9f, 2.8f);
            _sparks.transform.localPosition = origin;
            _burst.transform.localPosition = origin;
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
            // AdditiveMaterial is shared/cached — do not destroy.
            _additiveMat = null;
        }
    }
}
