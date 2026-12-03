using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Dense particle cascade canopy: band-linked emitters around a crown ring with ribbon trails and glow beads.
    /// </summary>
    public sealed class ParticleCascadeCanopyVisual : VisualBase
    {
        const int Emitters = 24;
        const int CrownPoints = 64;

        Transform _crown;
        LineRenderer _crownLine;
        LineRenderer _innerLine;
        ParticleSystem[] _cascades;
        TrailRenderer[] _tips;
        Transform[] _tipNodes;
        Renderer[] _tipBeads;
        Material _particleMat;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _spin;

        public override string Name => "Particle Cascade Canopy";

        protected override void OnBuild()
        {
            _scratch = new Vector3[CrownPoints];
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);

            _crown = new GameObject("Cascade Crown").transform;
            _crown.SetParent(Root, false);

            _crownLine = VisualUtil.MakeLine(_crown, "Crown", Context.BarMaterial, 0.025f, CrownPoints);
            _crownLine.loop = true;
            _innerLine = VisualUtil.MakeLine(_crown, "Inner", Context.BarMaterial, 0.015f, CrownPoints);
            _innerLine.loop = true;

            _cascades = new ParticleSystem[Emitters];
            _tips = new TrailRenderer[Emitters];
            _tipNodes = new Transform[Emitters];
            _tipBeads = new Renderer[Emitters];

            for (int i = 0; i < Emitters; i++)
            {
                float a = i / (float)Emitters * Mathf.PI * 2f;
                var node = new GameObject($"Emitter {i}").transform;
                node.SetParent(_crown, false);
                node.localPosition = new Vector3(Mathf.Cos(a) * 0.95f, 0f, Mathf.Sin(a) * 0.95f);
                _tipNodes[i] = node;

                _cascades[i] = VisualUtil.MakeRichParticles(node, "Cascade", _particleMat, 70, trails: true, lifetime: 1.5f);
                var main = _cascades[i].main;
                main.gravityModifier = 0.35f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
                var shape = _cascades[i].shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 18f;
                shape.radius = 0.04f;
                _cascades[i].transform.localRotation = Quaternion.Euler(75f, 0f, 0f);

                GameObject bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                VisualUtil.StripCollider(bead);
                bead.transform.SetParent(node, false);
                bead.transform.localScale = Vector3.one * 0.07f;
                _tipBeads[i] = VisualUtil.PrepRenderer(bead, Context.BarMaterial);
                _tips[i] = VisualUtil.MakeMotionTrail(bead.transform, "Tip Trail", Context.BarMaterial, 0.025f, 0.55f);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (10f + 32f * features.Loudness);
            _crown.localRotation = Quaternion.Euler(10f + 12f * features.Bass, _spin, 0f);
            float pulse = 1f + 0.1f * features.Pulse;
            _crown.localScale = new Vector3(pulse, 1f, pulse);

            for (int i = 0; i < CrownPoints; i++)
            {
                float u = i / (float)CrownPoints;
                float a = u * Mathf.PI * 2f;
                int band = Mathf.Clamp((int)(u * features.BandCount), 0, features.BandCount - 1);
                float level = features.Bands[band];
                float rad = 0.95f + level * 0.25f + features.Pulse * 0.05f;
                _scratch[i] = new Vector3(Mathf.Cos(a) * rad, -level * 0.15f, Mathf.Sin(a) * rad);
            }
            _crownLine.SetPositions(_scratch);
            Color crownColor = VisualUtil.Emissive(palette, 0.45f, 0.55f + features.Loudness, 1.8f);
            _crownLine.startColor = crownColor;
            _crownLine.endColor = crownColor;

            for (int i = 0; i < CrownPoints; i++)
            {
                float u = i / (float)CrownPoints;
                float a = u * Mathf.PI * 2f + _spin * 0.01f;
                float rad = 0.45f + features.Mid * 0.2f;
                _scratch[i] = new Vector3(Mathf.Cos(a) * rad, -0.05f - features.Bass * 0.1f, Mathf.Sin(a) * rad);
            }
            _innerLine.SetPositions(_scratch);
            Color inner = VisualUtil.Glow(palette, 0.2f, 0.4f + features.Bass);
            _innerLine.startColor = inner;
            _innerLine.endColor = inner;

            for (int i = 0; i < Emitters; i++)
            {
                float a = i / (float)Emitters * Mathf.PI * 2f;
                int band = i * features.BandCount / Emitters;
                float level = features.Bands[band];
                float rad = 0.75f + 0.45f * level + 0.1f * features.Loudness;
                Transform node = _tipNodes[i];
                node.localPosition = new Vector3(Mathf.Cos(a) * rad, -0.05f - level * 0.35f, Mathf.Sin(a) * rad);

                var emission = _cascades[i].emission;
                emission.rateOverTime = 8f + 95f * level + (features.BandBeats[band] ? 60f : 0f);
                var main = _cascades[i].main;
                Color c = VisualUtil.Emissive(palette, i / (float)Emitters, level, 2.1f);
                main.startColor = c;
                main.startSize = 0.025f + 0.06f * level;

                _tipBeads[i].transform.localScale = Vector3.one * (0.05f + 0.1f * level);
                VisualUtil.SetColor(_tipBeads[i], _block, c);
                Gradient g = _tips[i].colorGradient;
                g.SetKeys(
                    new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                    new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
                _tips[i].colorGradient = g;
            }
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
        }
    }
}
