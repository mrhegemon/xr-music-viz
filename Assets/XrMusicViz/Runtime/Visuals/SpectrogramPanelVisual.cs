using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Scrolling spectrogram on one textured quad: one texture row per history frame, one column per band.
    /// Newest row is at the bottom and older rows move up. A single draw call, so it suits headsets.
    /// </summary>
    public sealed class SpectrogramPanelVisual : VisualBase
    {
        const int HistoryRows = 64;
        const float RowsPerSecond = 30f;
        const float PanelWidth = 3.2f;
        const float PanelHeight = 1.6f;

        Texture2D _texture;
        Material _material;
        Color32[] _pixels;
        int _bands;
        float _accumulator;

        public override string Name => "Spectrogram Panel";

        protected override void OnBuild()
        {
            _bands = Context.BandCount;
            _accumulator = 0f;
            _pixels = new Color32[_bands * HistoryRows];

            _texture = new Texture2D(_bands, HistoryRows, TextureFormat.RGBA32, false)
            {
                name = "Spectrogram",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);

            _material = new Material(Context.TexturedMaterial) { name = "Spectrogram" };
            _material.mainTexture = _texture;

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Spectrogram Panel";
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(Root, false);
            quad.transform.localScale = new Vector3(PanelWidth, PanelHeight, 1f);

            Renderer r = quad.GetComponent<Renderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _accumulator += dt * RowsPerSecond;
            int pushed = 0;
            while (_accumulator >= 1f && pushed < 4)
            {
                _accumulator -= 1f;
                PushRow(features, palette);
                pushed++;
            }
            if (_accumulator > 1f) _accumulator = 0f;   // after a long stall, do not try to catch up

            if (pushed > 0)
            {
                _texture.SetPixels32(_pixels);
                _texture.Apply(false);
            }
        }

        protected override void OnTeardown()
        {
            if (_material != null) Object.Destroy(_material);
            if (_texture != null) Object.Destroy(_texture);
            _material = null;
            _texture = null;
        }

        void PushRow(AudioFeatures features, Palette palette)
        {
            // Move every row one step older, dropping the oldest, then write the newest row at the bottom.
            System.Array.Copy(_pixels, 0, _pixels, _bands, _pixels.Length - _bands);
            for (int b = 0; b < _bands; b++)
            {
                float level = CoreMath.Clamp01(features.Bands[b]);
                Color c = palette.Sample(b / (float)Mathf.Max(1, _bands - 1)) * (0.06f + 0.94f * level);
                c.a = 1f;
                _pixels[b] = c;
            }
        }
    }
}
