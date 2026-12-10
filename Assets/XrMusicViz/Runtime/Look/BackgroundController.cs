using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace XrMusicViz.Look
{
    /// <summary>
    /// Background look. Solid clears to the palette. Gradient adds a camera-parented dome.
    /// Synthwave adds a procedural sun disc + horizon grid (original primitives, no Asset Store shaders).
    /// Passthrough clears the camera to transparent alpha so Meta / synthetic MR shows through.
    /// </summary>
    public sealed class BackgroundController
    {
        public enum BackgroundMode { Solid, Gradient, Synthwave, Passthrough }

        const int GradientRows = 64;

        Camera _camera;
        Material _domeMaterial;
        Texture2D _gradient;
        GameObject _dome;
        GameObject _synthwaveRoot;
        Transform _sun;
        LineRenderer[] _horizonLines;
        Material _lineMaterial;
        Color _opaqueBackground = new Color(0.02f, 0.02f, 0.04f, 1f);
        Palette _palette;
        float _sunPhase;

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
            _palette = palette;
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
            if ((mode == BackgroundMode.Gradient || mode == BackgroundMode.Synthwave)
                && (_domeMaterial == null || _camera == null))
            {
                mode = BackgroundMode.Solid;
            }

            Mode = mode;
            if (mode == BackgroundMode.Gradient || mode == BackgroundMode.Synthwave) EnsureDome();
            if (mode == BackgroundMode.Synthwave) EnsureSynthwave();
            if (_dome != null) _dome.SetActive(mode == BackgroundMode.Gradient || mode == BackgroundMode.Synthwave);
            if (_synthwaveRoot != null) _synthwaveRoot.SetActive(mode == BackgroundMode.Synthwave);
            ApplyCameraClear();
        }

        /// <summary>Call each frame so the synthwave sun / horizon can breathe with audio.</summary>
        public void Tick(float loudness, float pulse, float dt)
        {
            if (Mode != BackgroundMode.Synthwave || _synthwaveRoot == null) return;
            _sunPhase += dt * (0.08f + 0.25f * loudness);
            if (_sun != null)
            {
                float bob = Mathf.Sin(_sunPhase) * 0.15f;
                _sun.localPosition = new Vector3(0f, -4.5f + bob - pulse * 0.4f, 28f);
                float scale = 6.5f + 1.5f * loudness + pulse;
                _sun.localScale = new Vector3(scale, scale * 0.92f, 0.2f);
            }

            if (_horizonLines == null || _palette == null) return;
            for (int i = 0; i < _horizonLines.Length; i++)
            {
                float t = i / (float)(_horizonLines.Length - 1);
                Color c = Color.Lerp(_palette.Sample(0.15f), _palette.Sample(0.85f), t);
                c *= 0.45f + 0.55f * loudness;
                c.a = 1f;
                _horizonLines[i].startColor = c;
                _horizonLines[i].endColor = c;
                _horizonLines[i].widthMultiplier = 0.04f + 0.06f * pulse;
            }
        }

        void ApplyCameraClear()
        {
            if (_camera == null) return;

            if (Mode == BackgroundMode.Passthrough
                && _camera.GetComponent<ARCameraBackground>() != null)
            {
                _camera.allowMSAA = false;
                _camera.allowHDR = false;
                _camera.clearFlags = CameraClearFlags.Depth;
                return;
            }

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

        void EnsureSynthwave()
        {
            if (_synthwaveRoot != null) return;
            if (_camera == null) return;

            _synthwaveRoot = new GameObject("Synthwave Backdrop");
            _synthwaveRoot.transform.SetParent(_camera.transform, false);

            GameObject sun = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(sun.GetComponent<Collider>());
            sun.name = "Synthwave Sun";
            _sun = sun.transform;
            _sun.SetParent(_synthwaveRoot.transform, false);
            _sun.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _sun.localPosition = new Vector3(0f, -4.5f, 28f);
            _sun.localScale = new Vector3(7f, 7f, 0.2f);
            var sunRenderer = sun.GetComponent<Renderer>();
            sunRenderer.sharedMaterial = _domeMaterial != null ? _domeMaterial : sunRenderer.sharedMaterial;
            sunRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sunRenderer.receiveShadows = false;

            Shader lineShader = Shader.Find("Sprites/Default");
            if (lineShader != null)
            {
                _lineMaterial = new Material(lineShader) { name = "Synthwave Horizon" };
            }

            _horizonLines = new LineRenderer[8];
            for (int i = 0; i < _horizonLines.Length; i++)
            {
                var go = new GameObject($"Horizon {i}");
                go.transform.SetParent(_synthwaveRoot.transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = _lineMaterial != null ? _lineMaterial : _domeMaterial;
                lr.positionCount = 2;
                lr.useWorldSpace = false;
                lr.widthMultiplier = 0.05f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float y = -6f - i * 1.1f;
                float depth = 18f + i * 2.5f;
                float half = 18f + i * 3f;
                lr.SetPosition(0, new Vector3(-half, y, depth));
                lr.SetPosition(1, new Vector3(half, y, depth));
                _horizonLines[i] = lr;
            }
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
