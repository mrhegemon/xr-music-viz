using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Spherical waveform cage: meridians and latitudes deformed by the time-domain waveform and bands
    /// (Audio Visualizer / BeatDrop spherical waveform parity as an overhead chandelier).
    /// </summary>
    public sealed class SphereWaveCageVisual : VisualBase
    {
        const int Meridians = 10;
        const int Latitudes = 6;
        const int Points = 64;
        const float Radius = 0.85f;

        LineRenderer[] _meridians;
        LineRenderer[] _latitudes;
        Transform _core;
        Renderer _coreRenderer;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Vector3[] _scratch;
        float _spin;

        public override string Name => "Sphere Wave Cage";

        protected override void OnBuild()
        {
            _scratch = new Vector3[Points];
            _meridians = new LineRenderer[Meridians];
            for (int i = 0; i < Meridians; i++)
            {
                _meridians[i] = VisualUtil.MakeLine(Root, $"Meridian {i}", Context.BarMaterial, 0.012f, Points);
            }

            _latitudes = new LineRenderer[Latitudes];
            for (int i = 0; i < Latitudes; i++)
            {
                _latitudes[i] = VisualUtil.MakeLine(Root, $"Latitude {i}", Context.BarMaterial, 0.01f, Points);
                _latitudes[i].loop = true;
            }

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            VisualUtil.StripCollider(core);
            _core = core.transform;
            _core.SetParent(Root, false);
            _core.localPosition = new Vector3(0f, -0.35f, 0f);
            _core.localScale = Vector3.one * 0.18f;
            _coreRenderer = VisualUtil.PrepRenderer(core, Context.BarMaterial);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _spin += dt * (15f + 50f * features.Loudness);
            float[] wave = features.Waveform;
            float pulse = 1f + 0.35f * features.Pulse;
            _core.localScale = Vector3.one * (0.14f + 0.16f * features.Rms) * pulse;
            VisualUtil.SetColor(_coreRenderer, _block, VisualUtil.GlowByLevel(palette, 0.45f + 0.5f * features.Centroid));

            for (int m = 0; m < Meridians; m++)
            {
                float lon = m / (float)Meridians * Mathf.PI * 2f + _spin * Mathf.Deg2Rad * 0.25f;
                for (int i = 0; i < Points; i++)
                {
                    float v = i / (float)(Points - 1);
                    float lat = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, v);
                    int wi = (i + m * 3) % wave.Length;
                    int band = Mathf.Clamp((int)(v * features.BandCount), 0, features.BandCount - 1);
                    float deform = 1f + wave[wi] * 0.22f + features.Bands[band] * 0.28f;
                    float r = Radius * deform * pulse;
                    float y = Mathf.Sin(lat) * r - 0.35f;
                    float q = Mathf.Cos(lat) * r;
                    _scratch[i] = new Vector3(Mathf.Cos(lon) * q, y, Mathf.Sin(lon) * q);
                }
                _meridians[m].SetPositions(_scratch);
                Color c = VisualUtil.Glow(palette, m / (float)Meridians, 0.4f + features.Loudness);
                _meridians[m].startColor = c;
                _meridians[m].endColor = c;
            }

            for (int l = 0; l < Latitudes; l++)
            {
                float vt = (l + 1) / (float)(Latitudes + 1);
                float lat = Mathf.Lerp(-Mathf.PI * 0.42f, Mathf.PI * 0.42f, vt);
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)Points;
                    float lon = u * Mathf.PI * 2f + _spin * Mathf.Deg2Rad * 0.15f;
                    int wi = (i + l * 5) % wave.Length;
                    float deform = 1f + wave[wi] * 0.18f + features.Treble * 0.2f;
                    float r = Radius * deform * Mathf.Cos(lat) * pulse;
                    float y = Mathf.Sin(lat) * Radius * deform - 0.35f;
                    _scratch[i] = new Vector3(Mathf.Cos(lon) * r, y, Mathf.Sin(lon) * r);
                }
                _latitudes[l].SetPositions(_scratch);
                Color c = VisualUtil.Glow(palette, 0.2f + vt * 0.6f, 0.35f + features.Mid);
                if (features.TrebleBeat) c = Color.Lerp(c, palette.Sample(0.9f), 0.35f);
                _latitudes[l].startColor = c;
                _latitudes[l].endColor = c;
            }
        }
    }
}
