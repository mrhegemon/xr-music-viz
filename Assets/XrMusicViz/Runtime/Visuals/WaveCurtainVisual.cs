using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>A sheet of hanging beads shaped by the waveform, scrolling slowly overhead.</summary>
    public sealed class WaveCurtainVisual : VisualBase
    {
        const int Cols = 14;
        const int Rows = 8;

        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        Transform _curtain;
        Transform[] _beads;
        Renderer[] _renderers;
        float _scroll;

        public override string Name => "Wave Curtain";

        protected override void OnBuild()
        {
            _curtain = new GameObject("Wave Curtain").transform;
            _curtain.SetParent(Root, false);
            _beads = new Transform[Cols * Rows];
            _renderers = new Renderer[Cols * Rows];

            for (int i = 0; i < _beads.Length; i++)
            {
                GameObject bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bead.name = $"Bead {i:00}";
                VisualUtil.StripCollider(bead);
                bead.transform.SetParent(_curtain, false);
                _renderers[i] = VisualUtil.PrepRenderer(bead, Context.BarMaterial);
                _beads[i] = bead.transform;
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _scroll += dt * (0.15f + features.Mid);
            _curtain.localRotation = Quaternion.Euler(18f, Mathf.Sin(features.Time * 0.3f) * 12f, 0f);
            int waveCount = features.Waveform.Length;

            for (int col = 0; col < Cols; col++)
            {
                int waveIndex = waveCount == 0 ? 0 : (col * waveCount) / Cols;
                if (waveIndex >= waveCount) waveIndex = waveCount - 1;
                float sample = waveCount == 0 ? 0f : features.Waveform[waveIndex];
                float band = VisualUtil.SampleBand(features, col, Cols);
                for (int row = 0; row < Rows; row++)
                {
                    int idx = col * Rows + row;
                    float x = (col / (float)(Cols - 1) - 0.5f) * 2.2f;
                    float z = (row / (float)(Rows - 1) - 0.5f) * 0.8f;
                    float y = -0.15f - row * 0.12f + sample * (0.15f + band) * (1f - row / (float)Rows);
                    y += Mathf.Sin(_scroll * 6.28f + col * 0.45f + row) * 0.03f * features.Treble;
                    _beads[idx].localPosition = new Vector3(x, y, z);
                    float size = 0.03f + band * 0.045f + Mathf.Abs(sample) * 0.03f;
                    _beads[idx].localScale = Vector3.one * size;
                    float tint = col / (float)(Cols - 1);
                    VisualUtil.SetColor(_renderers[idx], _block, VisualUtil.Glow(palette, tint, 0.3f + band));
                }
            }
        }
    }
}
