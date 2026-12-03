using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Affordable MilkDrop-inspired feedback trails: ring-buffer afterimages of a spinning spectrum vortex,
    /// plus a light particle mist. No fullscreen feedback buffer — XR/passthrough safe.
    /// </summary>
    public sealed class FeedbackTrailVortexVisual : VisualBase
    {
        const int Arms = 5;
        const int Points = 64;
        const int History = 10;

        FeedbackTrailField[] _fields;
        LineRenderer[] _liveArms;
        ParticleSystem _mist;
        Material _particleMat;
        Vector3[] _scratch;
        Transform _core;
        Renderer _coreRenderer;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        float _spin;
        float _pushAccum;

        public override string Name => "Feedback Trail Vortex";

        protected override void OnBuild()
        {
            _scratch = new Vector3[Points];
            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            VisualUtil.StripCollider(core);
            _core = core.transform;
            _core.SetParent(Root, false);
            _core.localPosition = new Vector3(0f, -0.3f, 0f);
            _core.localScale = Vector3.one * 0.16f;
            _coreRenderer = VisualUtil.PrepRenderer(core, Context.BarMaterial);

            _fields = new FeedbackTrailField[Arms];
            _liveArms = new LineRenderer[Arms];
            for (int a = 0; a < Arms; a++)
            {
                var holder = new GameObject($"Arm Field {a}").transform;
                holder.SetParent(Root, false);
                _fields[a] = new FeedbackTrailField(holder, Context.BarMaterial, History, Points, 0.02f);
                _liveArms[a] = VisualUtil.MakeLine(Root, $"Live Arm {a}", Context.BarMaterial, 0.03f, Points);
            }

            _mist = VisualUtil.MakeRichParticles(Root, "Vortex Mist", _particleMat, 200, trails: true, lifetime: 2f);
            var shape = _mist.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.2f;
            _mist.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            _mist.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (25f + 80f * features.Loudness + 40f * features.Flux);
            _core.localScale = Vector3.one * (0.12f + 0.18f * features.Pulse + 0.1f * features.Loudness);
            VisualUtil.SetColor(_coreRenderer, _block, VisualUtil.Emissive(palette, 0.6f, 0.8f + features.Pulse, 2.4f));

            _pushAccum += dt;
            bool push = _pushAccum >= 0.045f || features.Beat || features.MidBeat;
            if (push) _pushAccum = 0f;

            for (int arm = 0; arm < Arms; arm++)
            {
                float armT = arm / (float)Arms;
                float phase = _spin * Mathf.Deg2Rad + armT * Mathf.PI * 2f;
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)(Points - 1);
                    int band = Mathf.Clamp(Mathf.RoundToInt(u * (features.BandCount - 1)), 0, features.BandCount - 1);
                    float level = features.Bands[band];
                    float twist = phase + u * (3.5f + 2.5f * features.Mid) + level * 0.8f;
                    float rad = 0.15f + u * (0.85f + 0.55f * features.Loudness) + level * 0.35f;
                    float y = -0.15f - u * (0.9f + 0.35f * features.Bass) + Mathf.Sin(twist * 2f) * 0.06f * features.Treble;
                    _scratch[i] = new Vector3(Mathf.Cos(twist) * rad, y, Mathf.Sin(twist) * rad);
                }

                Color head = VisualUtil.Emissive(palette, armT, 0.5f + features.Loudness * 0.5f, 1.9f);
                _liveArms[arm].SetPositions(_scratch);
                _liveArms[arm].startColor = head;
                _liveArms[arm].endColor = new Color(head.r, head.g, head.b, 0.2f);
                _liveArms[arm].widthMultiplier = 0.015f + 0.04f * features.Pulse;

                if (push) _fields[arm].Push(_scratch, head);
            }

            var emission = _mist.emission;
            emission.rateOverTime = 25f + 160f * features.Loudness + (features.Beat ? 100f : 0f);
            var main = _mist.main;
            main.startColor = VisualUtil.Emissive(palette, 0.35f + 0.4f * features.Centroid, features.Loudness, 2f);
            main.startSpeed = 0.15f + 0.55f * features.Flux;
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null && _particleMat != Context.BarMaterial) Object.Destroy(_particleMat);
            _particleMat = null;
        }
    }
}
