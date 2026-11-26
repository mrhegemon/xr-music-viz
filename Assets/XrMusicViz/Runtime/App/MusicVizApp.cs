using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XrMusicViz.Audio;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.App
{
    /// <summary>
    /// Scene entry point. Owns the audio sources, the analyzer, the visuals and the look (palette and background).
    /// Keys (editor and desktop): S source, V visual, P palette, B background, R recentre.
    /// Touch: tap cycles visuals.
    /// </summary>
    public sealed class MusicVizApp : MonoBehaviour
    {
        [Header("Assets (created by XR Music Viz > Apply Project Setup)")]
        [SerializeField] private Material barMaterial;
        [SerializeField] private Material texturedMaterial;
        [SerializeField] private Material backgroundMaterial;

        [Header("Audio sources")]
        [SerializeField] private AudioClip[] demoClips = Array.Empty<AudioClip>();
        [SerializeField] private bool preferMicrophone = true;

        [Header("Look and placement")]
        [SerializeField] private Palette[] palettes = Array.Empty<Palette>();
        [SerializeField, Min(0.5f)] private float visualDistance = 2.5f;

        readonly List<IAudioInput> _sources = new List<IAudioInput>();
        readonly BackgroundController _background = new BackgroundController();
        readonly XrButton _rightPrimary = new XrButton(XRNode.RightHand, secondary: false);
        readonly XrButton _rightSecondary = new XrButton(XRNode.RightHand, secondary: true);
        readonly XrButton _leftPrimary = new XrButton(XRNode.LeftHand, secondary: false);
        readonly XrButton _leftSecondary = new XrButton(XRNode.LeftHand, secondary: true);
        Palette[] _palettes;
        VisualBase[] _visuals;
        VisualContext _context;
        SpectrumAnalyzer _analyzer;
        float[] _window;
        IAudioInput _source;
        VisualBase _visual;
        GameObject _visualHolder;
        Transform _stage;
        int _sourceIndex;
        int _visualIndex;
        int _paletteIndex;
        float _placementTimer;
        bool _micPending;
        XrMode _xrMode;
        GUIStyle _hudStyle;

        void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _xrMode = XrModeDetector.Detect();
            _palettes = palettes != null && palettes.Length > 0 ? palettes : Palette.Presets();

            _analyzer = new SpectrumAnalyzer(MicrophoneInput.PreferredSampleRate);
            _window = new float[_analyzer.FftSize];
            _context = new VisualContext
            {
                BarMaterial = barMaterial != null ? barMaterial : FallbackMaterial("Unlit/Color"),
                TexturedMaterial = texturedMaterial != null ? texturedMaterial : FallbackMaterial("Unlit/Texture"),
                BandCount = _analyzer.BandCount
            };

            _background.Attach(Camera.main, backgroundMaterial);
            _visuals = new VisualBase[] { new RadialBarsVisual(), new SpectrogramPanelVisual() };

            _stage = new GameObject("Stage").transform;
            _stage.SetParent(transform, false);
            _sources.Add(new MicrophoneInput());
            _sources.Add(new SyntheticInput(MicrophoneInput.PreferredSampleRate));
            foreach (AudioClip clip in demoClips)
            {
                if (clip != null) _sources.Add(new ClipInput(clip));
            }

            _sourceIndex = 1;   // demo signal unless the microphone is ready
            if (preferMicrophone)
            {
                if (MicrophoneInput.PermissionGranted)
                {
                    if (_sources[0].IsAvailable) _sourceIndex = 0;
                }
                else
                {
                    _micPending = true;
                    MicrophoneInput.RequestPermission();
                }
            }

            ApplyLook();
            ActivateVisual(0);
            SelectSource(_sources[_sourceIndex]);
            _placementTimer = 1.5f;   // head pose can settle after startup in XR
            PlaceStage();

            Debug.Log($"XR Music Viz: mode={_xrMode}, source={_source?.DisplayName ?? "none"}");
        }

        void Update()
        {
            HandleInput();

            if (_micPending && MicrophoneInput.PermissionGranted)
            {
                _micPending = false;
                SelectSource(_sources[0]);
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 1f / 240f, 0.1f);
            if (_placementTimer > 0f)
            {
                _placementTimer -= dt;
                PlaceStage();
            }

            if (_source != null && _source.SampleRate != _analyzer.SampleRate)
            {
                _analyzer.SetSampleRate(_source.SampleRate);
            }

            bool ready = _source != null && _source.ReadLatest(_window);
            if (!ready) Array.Clear(_window, 0, _window.Length);   // silence lets the visuals settle

            _analyzer.Process(_window, dt);
            if (_visual != null) _visual.Tick(_analyzer.Features, _palettes[_paletteIndex], dt);
        }

        void OnDestroy()
        {
            _source?.Stop();
        }

        void HandleInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.sKey.wasPressedThisFrame) CycleSource();
                if (keyboard.vKey.wasPressedThisFrame) ActivateVisual(_visualIndex + 1);
                if (keyboard.pKey.wasPressedThisFrame) CyclePalette();
                if (keyboard.bKey.wasPressedThisFrame) ToggleBackground();
                if (keyboard.rKey.wasPressedThisFrame) PlaceStage();
            }

            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                ActivateVisual(_visualIndex + 1);
            }

            // Quest controllers (OpenXR): right A = next source, right B = next visual,
            // left X = next palette, left Y = background.
            if (_rightPrimary.WasPressedThisFrame()) CycleSource();
            if (_rightSecondary.WasPressedThisFrame()) ActivateVisual(_visualIndex + 1);
            if (_leftPrimary.WasPressedThisFrame()) CyclePalette();
            if (_leftSecondary.WasPressedThisFrame()) ToggleBackground();
        }

        void CyclePalette()
        {
            _paletteIndex = (_paletteIndex + 1) % _palettes.Length;
            ApplyLook();
        }

        void SelectSource(IAudioInput next)
        {
            if (next == null || next == _source) return;
            if (!next.IsAvailable)
            {
                Debug.LogWarning($"XR Music Viz: audio source unavailable: {next.DisplayName}");
                return;
            }

            _source?.Stop();
            _source = next;
            _sourceIndex = _sources.IndexOf(next);
            _source.Start();
            _analyzer.SetSampleRate(_source.SampleRate);
            Array.Clear(_window, 0, _window.Length);
        }

        void CycleSource()
        {
            for (int step = 1; step <= _sources.Count; step++)
            {
                IAudioInput candidate = _sources[(_sourceIndex + step) % _sources.Count];
                if (candidate.IsAvailable)
                {
                    SelectSource(candidate);
                    return;
                }
            }
        }

        void ActivateVisual(int index)
        {
            int count = _visuals.Length;
            _visualIndex = ((index % count) + count) % count;

            if (_visual != null) _visual.Teardown();
            if (_visualHolder != null) Destroy(_visualHolder);

            _visualHolder = new GameObject(_visuals[_visualIndex].Name);
            _visualHolder.transform.SetParent(_stage, false);
            _visual = _visuals[_visualIndex];
            _visual.Build(_visualHolder.transform, _context);
        }

        void PlaceStage()
        {
            Camera cam = Camera.main;
            if (cam == null || _stage == null) return;

            Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;   // looking straight up or down
            forward.Normalize();

            _stage.position = cam.transform.position + forward * visualDistance;
            _stage.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        void ApplyLook()
        {
            _background.SetPalette(_palettes[_paletteIndex]);
            _background.SetMode(_background.Mode);
        }

        void ToggleBackground()
        {
            BackgroundController.BackgroundMode next = _background.Mode == BackgroundController.BackgroundMode.Solid
                ? BackgroundController.BackgroundMode.Gradient
                : BackgroundController.BackgroundMode.Solid;
            _background.SetMode(next);
        }

        void OnGUI()
        {
            _hudStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = Color.white } };

            GUI.Label(new Rect(12, 10, 1000, 20),
                $"Mode: {_xrMode}    Source: {_source?.DisplayName ?? "none"}   [S] change", _hudStyle);
            GUI.Label(new Rect(12, 32, 1000, 20),
                $"Visual: {_visual?.Name}   [V or tap] change    Palette: {_palettes[_paletteIndex].Name}   [P] change", _hudStyle);
            GUI.Label(new Rect(12, 54, 1000, 20),
                $"Background: {_background.Mode}   [B] change    Recentre [R]", _hudStyle);
        }

        static Material FallbackMaterial(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"XR Music Viz: shader '{shaderName}' not found. Run XR Music Viz > Apply Project Setup.");
                return null;
            }
            return new Material(shader);
        }
    }
}
