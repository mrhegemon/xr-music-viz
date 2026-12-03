using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Circular oscilloscope halo driven by the analyzer waveform buffer (BeatDrop / Audio Visualizer style),
    /// with optional radial spectrum spokes for bass/mid/treble emphasis.
    /// </summary>
    public sealed class CircularWaveHaloVisual : VisualBase
    {
        const int Layers = 4;
        const float BaseRadius = 0.75f;

        LineRenderer[] _halos;
        LineRenderer[] _spokes;
        Vector3[] _scratch;
        float _spin;

        public override string Name => "Circular Wave Halo";

        protected override void OnBuild()
        {
            int samples = SpectrumAnalyzer.DefaultWaveformSamples;
            _scratch = new Vector3[samples];
            _halos = new LineRenderer[Layers];
            for (int i = 0; i < Layers; i++)
            {
                _halos[i] = VisualUtil.MakeLine(Root, $"Halo {i}", Context.BarMaterial, 0.018f, samples);
                _halos[i].loop = true;
            }

            _spokes = new LineRenderer[12];
            for (int i = 0; i < _spokes.Length; i++)
            {
                _spokes[i] = VisualUtil.MakeLine(Root, $"Spoke {i}", Context.BarMaterial, 0.01f, 2);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (18f + 55f * features.Loudness);
            float[] wave = features.Waveform;
            int samples = wave.Length;

            for (int layer = 0; layer < Layers; layer++)
            {
                float lt = layer / (float)(Layers - 1);
                float radius = BaseRadius + lt * 0.45f + features.Bass * 0.08f;
                float amp = (0.18f + 0.22f * features.Loudness) * (1f - lt * 0.35f);
                float phase = _spin * Mathf.Deg2Rad * (0.4f + lt);

                for (int i = 0; i < samples; i++)
                {
                    float u = i / (float)samples;
                    float a = u * Mathf.PI * 2f + phase;
                    float sample = wave[i];
                    // Mix waveform with a band sample so silence still shows a soft ring.
                    int band = Mathf.Clamp((int)(u * features.BandCount), 0, features.BandCount - 1);
                    float mix = sample * 0.7f + features.Bands[band] * 0.45f;
                    float r = radius + mix * amp;
                    _scratch[i] = new Vector3(Mathf.Cos(a) * r, -0.15f - lt * 0.12f + mix * 0.05f, Mathf.Sin(a) * r);
                }

                _halos[layer].SetPositions(_scratch);
                Color c = VisualUtil.GlowByLevel(palette, 0.25f + 0.6f * features.Loudness + lt * 0.15f);
                if (layer == 0 && features.Beat) c = Color.Lerp(c, palette.Sample(0.95f), 0.55f);
                if (layer == 2 && features.MidBeat) c = Color.Lerp(c, palette.Sample(0.5f), 0.4f);
                if (layer == 3 && features.TrebleBeat) c = Color.Lerp(c, palette.Sample(0.15f), 0.4f);
                _halos[layer].startColor = c;
                _halos[layer].endColor = c;
                _halos[layer].widthMultiplier = 0.012f + 0.025f * features.Rms;
            }

            for (int i = 0; i < _spokes.Length; i++)
            {
                float a = i / (float)_spokes.Length * Mathf.PI * 2f + _spin * Mathf.Deg2Rad * 0.2f;
                int band = i * features.BandCount / _spokes.Length;
                float level = features.Bands[band];
                float inner = 0.2f;
                float outer = 0.35f + level * 0.85f;
                _spokes[i].SetPosition(0, new Vector3(Mathf.Cos(a) * inner, -0.2f, Mathf.Sin(a) * inner));
                _spokes[i].SetPosition(1, new Vector3(Mathf.Cos(a) * outer, -0.05f - level * 0.3f, Mathf.Sin(a) * outer));
                Color c = VisualUtil.Glow(palette, i / (float)_spokes.Length, level);
                _spokes[i].startColor = c;
                _spokes[i].endColor = c;
            }
        }
    }
}
