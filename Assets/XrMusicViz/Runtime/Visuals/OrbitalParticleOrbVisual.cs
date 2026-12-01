using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Overhead orbital particle orb with sweeping trails and stem-like energy rings.</summary>
    public sealed class OrbitalParticleOrbVisual : VisualBase
    {
        const int Trails = 6;
        const int TrailPoints = 48;

        ParticleSystem _particles;
        Material _particleMat;
        LineRenderer[] _trails;
        LineRenderer[] _shells;
        Transform _core;
        Renderer _coreRenderer;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _spin;

        public override string Name => "Orbital Particle Orb";

        protected override void OnBuild()
        {
            _scratch = new Vector3[TrailPoints];
            _particleMat = VisualUtil.ParticleMaterial(Context.BarMaterial);
            _particles = VisualUtil.MakeGlowParticles(Root, "Orb Particles", _particleMat, 220);

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            VisualUtil.StripCollider(core);
            _core = core.transform;
            _core.SetParent(Root, false);
            _core.localPosition = new Vector3(0f, -0.35f, 0f);
            _core.localScale = Vector3.one * 0.28f;
            _coreRenderer = VisualUtil.PrepRenderer(core, Context.BarMaterial);

            _trails = new LineRenderer[Trails];
            for (int i = 0; i < Trails; i++)
            {
                _trails[i] = VisualUtil.MakeLine(Root, $"Trail {i}", Context.BarMaterial, 0.015f, TrailPoints);
            }

            _shells = new LineRenderer[3];
            for (int i = 0; i < _shells.Length; i++)
            {
                _shells[i] = VisualUtil.MakeLine(Root, $"Shell {i}", Context.BarMaterial, 0.01f, 64);
                _shells[i].loop = true;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (20f + 60f * features.Loudness);
            float pulse = 1f + 0.45f * features.Pulse;
            _core.localScale = Vector3.one * (0.22f + 0.2f * features.Loudness) * pulse;
            VisualUtil.SetColor(_coreRenderer, _block, VisualUtil.Glow(palette, 0.55f, 0.8f + features.Pulse));

            var emission = _particles.emission;
            emission.rateOverTime = 40f + 180f * features.Loudness;
            var main = _particles.main;
            main.startColor = VisualUtil.Glow(palette, 0.4f + 0.2f * Mathf.Sin(features.Time), features.Loudness);
            main.startSize = 0.03f + 0.06f * features.Treble;
            var shape = _particles.shape;
            shape.radius = 0.25f + 0.35f * features.Bass;

            for (int t = 0; t < Trails; t++)
            {
                float tilt = t / (float)Trails * Mathf.PI;
                float speed = _spin * Mathf.Deg2Rad * (0.7f + t * 0.15f);
                float radius = 0.55f + 0.25f * features.Bands[t % features.BandCount] + t * 0.05f;
                for (int i = 0; i < TrailPoints; i++)
                {
                    float u = i / (float)(TrailPoints - 1);
                    float a = u * Mathf.PI * 2f + speed + t;
                    float y = -0.35f + Mathf.Sin(a * 2f + tilt) * (0.25f + 0.2f * features.Mid);
                    _scratch[i] = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius * Mathf.Cos(tilt * 0.5f));
                }
                _trails[t].SetPositions(_scratch);
                Color c = VisualUtil.Glow(palette, t / (float)Trails, 0.5f + features.Loudness * 0.5f);
                _trails[t].startColor = c;
                _trails[t].endColor = new Color(c.r, c.g, c.b, 0.15f);
                _trails[t].widthMultiplier = 0.008f + 0.02f * features.Pulse;
            }

            Vector3[] shellPts = new Vector3[64];
            for (int s = 0; s < _shells.Length; s++)
            {
                float rad = 0.7f + s * 0.28f + features.Pulse * 0.1f;
                for (int i = 0; i < shellPts.Length; i++)
                {
                    float a = i / (float)shellPts.Length * Mathf.PI * 2f + _spin * 0.01f * (s + 1);
                    shellPts[i] = new Vector3(Mathf.Cos(a) * rad, -0.35f + Mathf.Sin(a * 3f) * 0.05f * features.Mid, Mathf.Sin(a) * rad);
                }
                _shells[s].SetPositions(shellPts);
                Color c = VisualUtil.Glow(palette, 0.2f + s * 0.25f, 0.35f + features.Treble);
                _shells[s].startColor = c;
                _shells[s].endColor = c;
            }
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
        }
    }
}
