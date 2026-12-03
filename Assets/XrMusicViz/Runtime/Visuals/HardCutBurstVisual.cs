using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// BeatDrop-inspired hard-cut chandelier: on strong beats the geometry snaps to a new orientation
    /// and emits a brief starburst, then settles. Soft motion between cuts keeps XR comfort.
    /// </summary>
    public sealed class HardCutBurstVisual : VisualBase
    {
        const int Spikes = 24;
        const int OrbitPoints = 48;

        Transform _rig;
        Transform[] _spikes;
        Renderer[] _spikeRenderers;
        LineRenderer _orbit;
        LineRenderer _inner;
        ParticleSystem _burst;
        Material _particleMat;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _targetYaw;
        float _yaw;
        float _flash;
        float _settle;

        public override string Name => "Hard-Cut Burst";

        protected override void OnBuild()
        {
            _scratch = new Vector3[OrbitPoints];
            _rig = new GameObject("HardCut Rig").transform;
            _rig.SetParent(Root, false);

            _spikes = new Transform[Spikes];
            _spikeRenderers = new Renderer[Spikes];
            for (int i = 0; i < Spikes; i++)
            {
                GameObject spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                VisualUtil.StripCollider(spike);
                Transform t = spike.transform;
                t.SetParent(_rig, false);
                float a = i / (float)Spikes * Mathf.PI * 2f;
                t.localPosition = new Vector3(Mathf.Cos(a) * 0.55f, -0.2f, Mathf.Sin(a) * 0.55f);
                t.localRotation = Quaternion.LookRotation(t.localPosition.normalized, Vector3.up);
                _spikes[i] = t;
                _spikeRenderers[i] = VisualUtil.PrepRenderer(spike, Context.BarMaterial);
            }

            _orbit = VisualUtil.MakeLine(_rig, "Orbit", Context.BarMaterial, 0.02f, OrbitPoints);
            _orbit.loop = true;
            _inner = VisualUtil.MakeLine(_rig, "Inner", Context.BarMaterial, 0.014f, OrbitPoints);
            _inner.loop = true;

            _particleMat = VisualUtil.CreateOwnedParticleMaterial(Context.BarMaterial);
            _burst = VisualUtil.MakeRichParticles(_rig, "Cut Burst", _particleMat, 160, trails: true, lifetime: 0.85f);
            var emission = _burst.emission;
            emission.rateOverTime = 0f;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            bool hardCut = features.Beat || (features.MidBeat && features.Flux > 0.45f);
            if (hardCut)
            {
                _targetYaw += 45f + 90f * features.BeatStrength;
                if (features.MidBeat) _targetYaw += 30f;
                if (features.TrebleBeat) _targetYaw -= 20f;
                _flash = 1f;
                _settle = 0f;
                _burst.Emit(Mathf.RoundToInt(18 + 40 * features.BeatStrength));
            }

            _settle = Mathf.Clamp01(_settle + dt * 1.8f);
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, 1f - Mathf.Exp(-dt * (hardCut ? 18f : 4f)));
            _flash = Mathf.Max(0f, _flash - dt * 3.5f);
            _rig.localRotation = Quaternion.Euler(12f * features.Bass, _yaw, 8f * features.Treble);
            _rig.localScale = Vector3.one * (1f + 0.15f * _flash + 0.08f * features.Pulse);

            for (int i = 0; i < Spikes; i++)
            {
                int band = i * features.BandCount / Spikes;
                float level = features.Bands[band];
                float len = 0.15f + level * 0.85f + _flash * 0.2f;
                float a = i / (float)Spikes * Mathf.PI * 2f;
                Transform t = _spikes[i];
                t.localPosition = new Vector3(Mathf.Cos(a), -0.15f, Mathf.Sin(a)) * (0.4f + 0.35f * features.Loudness);
                t.localScale = new Vector3(0.04f, 0.04f, len);
                t.localRotation = Quaternion.LookRotation(t.localPosition.normalized, Vector3.up);
                Color c = VisualUtil.GlowByLevel(palette, level);
                if (_flash > 0.2f) c = Color.Lerp(c, palette.Sample((i / (float)Spikes + features.Time) % 1f), _flash * 0.6f);
                VisualUtil.SetColor(_spikeRenderers[i], _block, c);
            }

            DrawRing(_orbit, 0.7f + 0.25f * features.Loudness, -0.25f, features, palette, 0.1f);
            DrawRing(_inner, 0.35f + 0.15f * features.Bass, -0.35f, features, palette, 0.55f);

            var main = _burst.main;
            main.startColor = VisualUtil.Glow(palette, features.Centroid, 0.8f);
        }

        void DrawRing(LineRenderer line, float radius, float y, AudioFeatures features, Palette palette, float hue)
        {
            for (int i = 0; i < OrbitPoints; i++)
            {
                float u = i / (float)OrbitPoints;
                float a = u * Mathf.PI * 2f;
                float wobble = features.Waveform[i % features.Waveform.Length] * 0.12f;
                float r = radius + wobble + features.Pulse * 0.05f;
                _scratch[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            line.SetPositions(_scratch);
            Color c = VisualUtil.Glow(palette, hue, 0.5f + features.Loudness * 0.5f);
            line.startColor = c;
            line.endColor = c;
        }

        protected override void OnTeardown()
        {
            if (_particleMat != null)
            {
                Object.Destroy(_particleMat);
                _particleMat = null;
            }
        }
    }
}
