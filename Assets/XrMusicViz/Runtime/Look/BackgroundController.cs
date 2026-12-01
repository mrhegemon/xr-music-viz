using UnityEngine;

namespace XrMusicViz.Look
{
    /// <summary>
    /// Background look. Solid clears to the palette. Gradient adds a camera-parented dome.
    /// Passthrough clears the camera to transparent alpha so Meta / synthetic MR shows through.
    /// </summary>
    public sealed class BackgroundController
    {
        public enum BackgroundMode { Solid, Gradient, Passthrough }

        const int GradientRows = 64;

        Camera _camera;
        Material _domeMaterial;
        Texture2D _gradient;
        GameObject _dome;
        Color _opaqueBackground = new Color(0.02f, 0.02f, 0.04f, 1f);

        public BackgroundMode Mode { get; private set; } = BackgroundMode.Solid;

        public void Attach(Camera targetCamera, Material domeMaterial)
        {
            _camera = targetCamera;
            _domeMaterial = domeMaterial;
            _gradient = new Texture2D(1, GradientRows, TextureFormat.RGBA32, false)
            {
                name = "Background Gradient",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            if (_domeMaterial != null) _domeMaterial.mainTexture = _gradient;
        }

        public void SetPalette(Palette palette)
        {
            if (palette == null) return;
            _opaqueBackground = palette.Background;
            if (_opaqueBackground.a < 0.99f)
            {
                _opaqueBackground.a = 1f;
            }

            ApplyCameraClear();
            PaintGradient(palette);
        }

        public void SetMode(BackgroundMode mode)
        {
            if (mode == BackgroundMode.Gradient && (_domeMaterial == null || _camera == null))
            {
                mode = BackgroundMode.Solid;
            }

            Mode = mode;
            if (mode == BackgroundMode.Gradient) EnsureDome();
            if (_dome != null) _dome.SetActive(mode == BackgroundMode.Gradient);
            ApplyCameraClear();
        }

        void ApplyCameraClear()
        {
            if (_camera == null) return;

            _camera.clearFlags = CameraClearFlags.SolidColor;
            if (Mode == BackgroundMode.Passthrough)
            {
                Color clear = _opaqueBackground;
                clear.a = 0f;
                _camera.backgroundColor = clear;
            }
            else
            {
                _camera.backgroundColor = _opaqueBackground;
            }
        }

        void EnsureDome()
        {
            if (_dome != null) return;

            _dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _dome.name = "Background Dome";
            Object.Destroy(_dome.GetComponent<Collider>());

            Transform t = _dome.transform;
            t.SetParent(_camera.transform, false);
            t.localPosition = Vector3.zero;
            t.localScale = new Vector3(-90f, 90f, 90f);

            Renderer r = _dome.GetComponent<Renderer>();
            r.sharedMaterial = _domeMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void PaintGradient(Palette palette)
        {
            if (_gradient == null) return;

            var pixels = new Color[GradientRows];
            Color bottom = palette.Background;
            Color top = Color.Lerp(palette.Background, palette.Sample(0.5f), 0.35f);
            for (int y = 0; y < GradientRows; y++)
            {
                float t = y / (float)(GradientRows - 1);
                pixels[y] = Color.Lerp(bottom, top, Mathf.Pow(t, 2.2f));
            }
            _gradient.SetPixels(pixels);
            _gradient.Apply(false);
        }
    }
}
