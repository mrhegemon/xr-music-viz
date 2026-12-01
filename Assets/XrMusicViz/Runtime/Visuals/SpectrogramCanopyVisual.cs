using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>Scrolling spectrogram on a canopy plane hanging above the user (face-down).</summary>
    public sealed class SpectrogramCanopyVisual : VisualBase
    {
        const int HistoryRows = 72;
        const float RowsPerSecond = 28f;

        Texture2D _texture;
        Material _material;
        Color32[] _pixels;
        int _bands;
        float _accumulator;
        Transform _panel;

        public override string Name => "Spectrogram Canopy";

        protected override void OnBuild()
        {
            _bands = Context.BandCount;
            _pixels = new Color32[_bands * HistoryRows];
            _texture = new Texture2D(_bands, HistoryRows, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);

            _material = new Material(Context.TexturedMaterial) { mainTexture = _texture };
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            VisualUtil.StripCollider(quad);
            _panel = quad.transform;
            _panel.SetParent(Root, false);
            // Tilted canopy: mostly overhead, still readable when looking forward/up.
            _panel.localRotation = Quaternion.Euler(72f, 0f, 0f);
            _panel.localPosition = new Vector3(0f, -0.35f, 0.2f);
            _panel.localScale = new Vector3(2.4f, 2.0f, 1f);
            Renderer r = VisualUtil.PrepRenderer(quad, _material);
            r.shadowCastingMode = ShadowCastingMode.Off;

            // Backface twin so the canopy reads from either side in 6DoF.
            GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            VisualUtil.StripCollider(back);
            back.transform.SetParent(_panel, false);
            back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            back.transform.localPosition = Vector3.zero;
            back.transform.localScale = Vector3.one;
            VisualUtil.PrepRenderer(back, _material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _accumulator += dt * RowsPerSecond;
            int pushed = 0;
            while (_accumulator >= 1f && pushed < 4)
            {
                _accumulator -= 1f;
                System.Array.Copy(_pixels, 0, _pixels, _bands, _pixels.Length - _bands);
                for (int b = 0; b < _bands; b++)
                {
                    float level = CoreMath.Clamp01(features.Bands[b]);
                    Color c = VisualUtil.Glow(palette, b / (float)Mathf.Max(1, _bands - 1), level);
                    _pixels[b] = c;
                }
                pushed++;
            }
            if (pushed > 0)
            {
                _texture.SetPixels32(_pixels);
                _texture.Apply(false);
            }

            float pulse = 1f + 0.08f * features.Pulse;
            _panel.localScale = new Vector3(2.6f * pulse, 2.6f * pulse, 1f);
        }

        protected override void OnTeardown()
        {
            if (_material != null) Object.Destroy(_material);
            if (_texture != null) Object.Destroy(_texture);
            _material = null;
            _texture = null;
        }
    }
}
