using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XrMusicViz.App.Hands;
using XrMusicViz.Audio;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.App
{
    /// <summary>
    /// Scene entry point. Owns the audio sources, the analyzer, the visuals and the look (palette and background).
    /// Keys (editor and desktop): S source, V visual, P palette, B background, G pin, R recentre, T passthrough.
    /// On-screen panel buttons mirror those actions. Touch outside the panel cycles visuals.
    /// Hands: poke world-space HUD; pinch-grab / two-hand scale chandelier; controllers A/B/X/Y still work.
    /// </summary>
    public sealed partial class MusicVizApp : MonoBehaviour
    {
        [Header("Assets (created by XR Music Viz > Apply Project Setup)")]
        [SerializeField] private Material barMaterial;
        [SerializeField] private Material texturedMaterial;
        [SerializeField] private Material backgroundMaterial;

        [Header("Audio sources")]
        [SerializeField] private AudioClip[] demoClips = Array.Empty<AudioClip>();
        [SerializeField] private bool preferMicrophone = false;
        [SerializeField] private bool loadStreamingAssetsClips = true;

        [Header("Look and placement")]
        [SerializeField] private Palette[] palettes = Array.Empty<Palette>();
        [SerializeField, Min(0.5f)] private float visualDistance = 2.5f;
        [SerializeField, Min(0.5f)] private float chandelierHeight = 1.75f;
        [SerializeField] private float chandelierForward = 0.85f;
        [SerializeField] private bool overheadChandeliers = true;
        [SerializeField] private bool defaultPassthroughInImmersive = true;

        readonly List<IAudioInput> _sources = new List<IAudioInput>();
        readonly BackgroundController _background = new BackgroundController();
        readonly VrRoomCue _vrRoom = new VrRoomCue();
        readonly XrButton _rightPrimary = new XrButton(XRNode.RightHand, secondary: false);
        readonly XrButton _rightSecondary = new XrButton(XRNode.RightHand, secondary: true);
        readonly XrButton _leftPrimary = new XrButton(XRNode.LeftHand, secondary: false);
        readonly XrButton _leftSecondary = new XrButton(XRNode.LeftHand, secondary: true);
        PassthroughBootstrap _passthrough;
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
        bool _ready;
        XrMode _xrMode;
        GUIStyle _hudStyle;
        readonly ScreenControlHud _screenHud = new ScreenControlHud();
        readonly TempoEstimator _tempo = new TempoEstimator();
        int _feelIndex = 1;

        // --- Loopback audio (system capture) region: owned by the loopback stream; keep diffs minimal. ---
        LoopbackInput _loopback;

        #region Hands UX
        readonly HandsPointer _handsPointer = new HandsPointer();
        readonly WorldSpaceHud _worldHud = new WorldSpaceHud();
        readonly ChandelierManipulator _chandelier = new ChandelierManipulator();
        bool _menuWasPressed;
        bool _hudStatusDirty = true;
        float _hudRefreshTimer;
        #endregion

        void Start()
        {
            StartCoroutine(Boot());
        }

        IEnumerator Boot()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _xrMode = XrModeDetector.Detect();
            if (GetComponent<TrackingReport>() == null) gameObject.AddComponent<TrackingReport>();
            Debug.Log("XR Music Viz: session up, mode=" + _xrMode);
            BindHeadTracking(Camera.main);
            _palettes = palettes != null && palettes.Length > 0 ? palettes : Palette.Presets();

            _analyzer = new SpectrumAnalyzer(MicrophoneInput.PreferredSampleRate);
            _window = new float[_analyzer.FftSize];
            _context = new VisualContext
            {
                BarMaterial = barMaterial != null ? barMaterial : FallbackMaterial("Unlit/Color"),
                TexturedMaterial = texturedMaterial != null ? texturedMaterial : FallbackMaterial("Unlit/Texture"),
                BandCount = _analyzer.BandCount
            };

            DevicePresentation.Surface surface = ToSurface(_xrMode);
            if (DevicePresentation.EnableOpenXrPassthrough(surface) || DevicePresentation.EnableArCameraBackground(surface))
            {
                _passthrough = gameObject.GetComponent<PassthroughBootstrap>()
                    ?? gameObject.AddComponent<PassthroughBootstrap>();
                if (DevicePresentation.EnableArCameraBackground(surface))
                    _passthrough.ConfigureForAugmented();
                else
                    _passthrough.ConfigureForImmersive();
            }

            _background.Attach(Camera.main, backgroundMaterial);
            _visuals = BuildVisualCatalog();

            _stage = new GameObject("Stage").transform;
            _stage.SetParent(transform, false);
            _vrRoom.Attach(transform, _context.BarMaterial);
            _sources.Add(new MicrophoneInput());
            _sources.Add(new SyntheticInput(MicrophoneInput.PreferredSampleRate));
            // Loopback is first-class in the [S] cycle when the platform can attempt it (iOS stays hidden).
            _loopback = new LoopbackInput();
            if (_loopback.IsAvailable) _sources.Add(_loopback);
            foreach (AudioClip clip in demoClips)
            {
                if (clip != null) _sources.Add(new ClipInput(clip));
            }

            if (loadStreamingAssetsClips)
            {
                AudioClip[] streamed = null;
                yield return StreamingAssetsClipLoader.LoadDemoClips(loaded => streamed = loaded);
                if (streamed != null)
                {
                    foreach (AudioClip clip in streamed)
                    {
                        if (clip != null) _sources.Add(new ClipInput(clip));
                    }
                }
            }

            _sourceIndex = 1;   // demo signal unless a clip or mic is preferred
            int firstClipIndex = FindFirstClipSourceIndex();
            if (firstClipIndex >= 0)
            {
                _sourceIndex = firstClipIndex;
            }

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

            if (_xrMode == XrMode.Augmented || (_xrMode == XrMode.Immersive && defaultPassthroughInImmersive))
            {
                _background.SetMode(BackgroundController.BackgroundMode.Passthrough);
                _passthrough?.SetPassthroughEnabled(true);
            }
            else if (_xrMode == XrMode.Immersive)
            {
                // VR void with floor cue — same chandelier set overhead.
                _background.SetMode(BackgroundController.BackgroundMode.Solid);
            }

            string bgArg = GetArg("-demoBackground");
            if (!string.IsNullOrEmpty(bgArg))
            {
                if (bgArg.Equals("solid", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Solid);
                else if (bgArg.Equals("gradient", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Gradient);
                else if (bgArg.Equals("synthwave", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Synthwave);
                else if (bgArg.Equals("passthrough", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Passthrough);
            }

            ApplyLook();
            ActivateVisual(ParseArgInt("-demoVisual", 0));
            SelectSource(_sources[_sourceIndex]);

            string demoClip = GetArg("-demoClip");
            if (!string.IsNullOrEmpty(demoClip))
            {
                if (!SelectClipByName(demoClip))
                {
                    Debug.LogWarning($"XR Music Viz: -demoClip '{demoClip}' not found among loaded clips.");
                }
            }

            _placementTimer = 1.5f;
            PlaceStage();

            #region Hands UX
            _worldHud.Attach(transform, _context.BarMaterial);
            _chandelier.Bind(_stage);
            _hudStatusDirty = true;
            #endregion

            _ready = true;

            Debug.Log($"XR Music Viz: mode={_xrMode}, source={_source?.DisplayName ?? "none"}, sources={_sources.Count}, visual={_visual?.Name}");

            if (UiCaptureLaunch.TryConsume(out string uiDir, out bool uiQuit, out float uiHold, out string uiNote))
            {
                yield return CaptureUiScreens(uiDir, uiQuit, uiHold, uiNote);
                yield break;
            }

            string captureDir = GetArg("-captureDir");
            if (!string.IsNullOrEmpty(captureDir))
            {
                float seconds = ParseArgFloat("-captureSeconds", 8f);
                float fps = ParseArgFloat("-captureFps", 12f);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return SessionCapture.Ensure().CapturePngSequence(captureDir, seconds, fps);
                Debug.Log($"XR Music Viz: capture complete → {captureDir}");
                if (HasArg("-captureQuit"))
                {
                    Application.Quit();
                }
            }
        }

        void Update()
        {
            if (!_ready) return;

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

            Camera head = Camera.main;
            if (head != null) _vrRoom.FollowHead(head.transform);

            // Loopback: poll native permission / capture even while awaiting consent.
            if (_source is LoopbackInput activeLoopback) activeLoopback.Tick();
            else _loopback?.Tick();

            #region Hands UX
            if (_chandelier.Pinned || _chandelier.IsManipulating)
            {
                _placementTimer = 0f;
            }

            TickHandsUx(head, dt);
            PushCreatureHands();
            #endregion

            if (_source != null && _source.SampleRate != _analyzer.SampleRate)
            {
                _analyzer.SetSampleRate(_source.SampleRate);
            }

            bool ready = _source != null && _source.ReadLatest(_window);
            if (!ready) Array.Clear(_window, 0, _window.Length);

            _analyzer.Process(_window, dt);
            _tempo.Tick(_analyzer.Features.Beat, dt);
            MusicReadout.Apply(_analyzer.Features, MusicReadout.FeelGain[MusicReadout.WrapFeel(_feelIndex)]);
            _background.Tick(_analyzer.Features.Loudness, _analyzer.Features.Pulse, dt);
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
                if (keyboard.commaKey.wasPressedThisFrame) ActivateVisual(_visualIndex - 1);
                if (keyboard.leftBracketKey.wasPressedThisFrame) CycleFeel(-1);
                if (keyboard.rightBracketKey.wasPressedThisFrame) CycleFeel(1);
                if (keyboard.pKey.wasPressedThisFrame) CyclePalette();
                if (keyboard.bKey.wasPressedThisFrame) ToggleBackground();
                if (keyboard.rKey.wasPressedThisFrame) PlaceStage();
                if (keyboard.gKey.wasPressedThisFrame)
                {
                    _chandelier.TogglePin();
                    _hudStatusDirty = true;
                }
                if (keyboard.tKey.wasPressedThisFrame) TogglePassthrough();
            }

            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                Vector2 pos = touch.primaryTouch.position.ReadValue();
                float guiY = Screen.height - pos.y;
                // Taps on the on-screen panel are handled by its buttons. Elsewhere, tap still cycles visuals.
                if (!_screenHud.ContainsGuiPoint(pos.x, guiY))
                {
                    ActivateVisual(_visualIndex + 1);
                }
            }

            // Quest controllers (OpenXR): right A = next source, right B = next visual,
            // left X = next palette, left Y = background. Hands poke HUD is preferred when tracked.
            if (_rightPrimary.WasPressedThisFrame()) CycleSource();
            if (_rightSecondary.WasPressedThisFrame()) ActivateVisual(_visualIndex + 1);
            if (_leftPrimary.WasPressedThisFrame()) CyclePalette();
            if (_leftSecondary.WasPressedThisFrame()) ToggleBackground();

            #region Hands UX
            if (ChandelierManipulator.MenuWasPressedThisFrame(ref _menuWasPressed))
            {
                PlaceStage();
            }
            #endregion
        }

        #region Hands UX
        float _handsLogTimer;

        /// <summary>
        /// The scene's TrackedPoseDriver ships with empty actions, so the camera never moved:
        /// everything rendered head-locked. Bind it to the HMD (and handheld AR) pose here.
        /// </summary>
        static void BindHeadTracking(Camera cam)
        {
            if (cam == null) return;
            var tpd = cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            if (tpd == null) tpd = cam.gameObject.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            tpd.trackingType = UnityEngine.InputSystem.XR.TrackedPoseDriver.TrackingType.RotationAndPosition;
            if (tpd.positionInput.action != null && tpd.positionInput.action.bindings.Count > 0) return;

            var pos = new UnityEngine.InputSystem.InputAction("Head Position", expectedControlType: "Vector3");
            pos.AddBinding("<XRHMD>/centerEyePosition");
            pos.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rot = new UnityEngine.InputSystem.InputAction("Head Rotation", expectedControlType: "Quaternion");
            rot.AddBinding("<XRHMD>/centerEyeRotation");
            rot.AddBinding("<HandheldARInputDevice>/deviceRotation");
            var state = new UnityEngine.InputSystem.InputAction("Head Tracking State", expectedControlType: "Integer");
            state.AddBinding("<XRHMD>/trackingState");

            tpd.positionInput = new UnityEngine.InputSystem.InputActionProperty(pos);
            tpd.rotationInput = new UnityEngine.InputSystem.InputActionProperty(rot);
            tpd.trackingStateInput = new UnityEngine.InputSystem.InputActionProperty(state);
            pos.Enable();
            rot.Enable();
            state.Enable();
            Debug.Log("XR Music Viz: bound head tracking to XRHMD centre eye.");
        }

        void TickHandsUx(Camera head, float dt)
        {
            _handsPointer.Tick();
            _handsLogTimer -= dt;
            if (_handsLogTimer <= 0f)
            {
                _handsLogTimer = 3f;
                Debug.Log($"XR Music Viz hands: subsystem={_handsPointer.HandsSubsystemActive} L={_handsPointer.Left.Tracked}/{_handsPointer.Left.IsHand} {_handsPointer.Left.Position} R={_handsPointer.Right.Tracked}/{_handsPointer.Right.IsHand} {_handsPointer.Right.Position} head={(head != null ? head.transform.position.ToString() : "-")} pinch={_handsPointer.Left.Pinching}/{_handsPointer.Right.Pinching} aim={_handsPointer.Left.AimValid}/{_handsPointer.Right.AimValid} depth={_worldHud.NearestDepth:F3} hud={( _worldHud.Root != null ? _worldHud.Root.position.ToString() : "-")}");
            }
            _chandelier.Tick(_handsPointer.Left, _handsPointer.Right, dt);

            WorldSpaceHud.Action action = _worldHud.TickPoke(_handsPointer.Left, _handsPointer.Right, dt);
            switch (action)
            {
                case WorldSpaceHud.Action.CycleSource:
                    CycleSource();
                    break;
                case WorldSpaceHud.Action.CycleVisual:
                    ActivateVisual(_visualIndex + 1);
                    break;
                case WorldSpaceHud.Action.CycleFeel:
                    CycleFeel(1);
                    break;
                case WorldSpaceHud.Action.CyclePalette:
                    CyclePalette();
                    break;
                case WorldSpaceHud.Action.CycleBackground:
                    ToggleBackground();
                    break;
                case WorldSpaceHud.Action.Recenter:
                    _chandelier.SetPinned(false);
                    PlaceStage();
                    _worldHud.RequestPlace();
                    break;
                case WorldSpaceHud.Action.TogglePin:
                    _chandelier.TogglePin();
                    _hudStatusDirty = true;
                    break;
            }

            if (head != null)
            {
                _worldHud.FollowHead(head, _stage, dt);
            }

            _hudRefreshTimer -= dt;
            if (_hudStatusDirty || action != WorldSpaceHud.Action.None || _hudRefreshTimer <= 0f)
            {
                RefreshWorldHudStatus();
                _hudStatusDirty = false;
                _hudRefreshTimer = 0.5f;
            }
        }

        void PushCreatureHands()
        {
            if (_visual == null) return;
            VisualHandPoint right = FromTip(_handsPointer.Right);
            VisualHandPoint left = FromTip(_handsPointer.Left);
            if (!right.Active && !left.Active)
            {
                right = FromMouse();
            }

            _visual.SetHandPoints(right, left);
        }

        VisualHandPoint FromTip(HandsPointer.TipState tip)
        {
            if (!tip.Tracked || _stage == null) return default;
            return new VisualHandPoint
            {
                Active = true,
                LocalPosition = _stage.InverseTransformPoint(tip.Position),
                Pinching = tip.Pinching,
                Strength = tip.PinchStrength,
                Direct = tip.IsHand
            };
        }

        VisualHandPoint FromMouse()
        {
            // Screen point mapped into the chandelier volume. A gaze-level ray is parallel to the
            // overhead plane, so a viewport map keeps the desktop pointer on the organisms.
            Mouse mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null || _stage == null) return default;
            Vector3 viewport = cam.ScreenToViewportPoint(mouse.position.ReadValue());
            bool pinch = mouse.leftButton.isPressed;
            return new VisualHandPoint
            {
                Active = true,
                LocalPosition = new Vector3(
                    (viewport.x - 0.5f) * 2f,
                    (viewport.y - 0.55f) * 1.4f - 0.2f,
                    (0.5f - viewport.y) * 0.35f),
                Pinching = pinch,
                Strength = pinch ? 1f : 0.35f,
                Direct = false
            };
        }

        void RefreshWorldHudStatus()
        {
            string source = _source?.DisplayName ?? "none";
            // Loopback status rides the existing Source line — no Hands UX ownership.
            if (_source is LoopbackInput && _loopback != null)
            {
                source = $"{source} ({LoopbackStatusPresenter.StateLabel(_loopback.State)})";
            }

            _worldHud.SetStatus(
                _xrMode.ToString(),
                source,
                _visual?.Name ?? "none",
                _palettes != null && _palettes.Length > 0 ? _palettes[_paletteIndex].Name : "none",
                _background.Mode.ToString(),
                _chandelier.Pinned,
                _handsPointer.HandsSubsystemActive,
                CurrentMusicLine(),
                MusicReadout.FeelNames[MusicReadout.WrapFeel(_feelIndex)]);
        }
        #endregion

        void CycleFeel(int direction)
        {
            _feelIndex = MusicReadout.WrapFeel(_feelIndex + direction);
            _hudStatusDirty = true;
        }

        string CurrentMusicLine()
        {
            AudioFeatures features = _analyzer != null ? _analyzer.Features : null;
            if (features == null)
            {
                return MusicReadout.Line(0f, 0f, 0f, false, 0, _feelIndex);
            }

            return MusicReadout.Line(features.Bass, features.Mid, features.Treble, features.Beat, _tempo.Bpm, _feelIndex);
        }

        void CyclePalette()
        {
            _paletteIndex = (_paletteIndex + 1) % _palettes.Length;
            ApplyLook();
            _hudStatusDirty = true;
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
            _hudStatusDirty = true;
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

        /// <summary>Used by automation / recording scripts.</summary>
        public void SelectVisualByIndex(int index) => ActivateVisual(index);

        /// <summary>World-space HUD / hands UX can bind this without owning the capture path.</summary>
        public string LoopbackHudLine =>
            _loopback != null ? LoopbackStatusPresenter.FormatHudLine(_loopback) : "Loopback: (none)";

        /// <summary>True when Loopback is the active [S] source.</summary>
        public bool IsLoopbackSelected => _source is LoopbackInput;

        /// <summary>Selects Loopback when available (triggers permission / device setup on Start).</summary>
        public bool SelectLoopback()
        {
            if (_loopback == null || !_loopback.IsAvailable) return false;
            SelectSource(_loopback);
            return true;
        }

        /// <summary>Used by automation / recording scripts. Matches clip name substring (case-insensitive).</summary>
        public bool SelectClipByName(string nameSubstring)
        {
            if (string.IsNullOrEmpty(nameSubstring)) return false;
            for (int i = 0; i < _sources.Count; i++)
            {
                if (_sources[i] is not ClipInput clip || !clip.IsAvailable) continue;
                if (clip.DisplayName.IndexOf(nameSubstring, StringComparison.OrdinalIgnoreCase) < 0) continue;
                SelectSource(clip);
                return true;
            }

            return false;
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
            _hudStatusDirty = true;
        }

        void PlaceStage()
        {
            Camera cam = Camera.main;
            if (cam == null || _stage == null) return;
            if (_chandelier.Pinned) return;

            Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();

            if (overheadChandeliers)
            {
                // Above + slightly forward so looking ahead still sees the lower chandelier in FOV;
                // look up / walk around for full 6DoF. Capture mode can force a face-on pose.
                float height = chandelierHeight;
                float ahead = chandelierForward;
                if (HasArg("-captureLookUp"))
                {
                    // Face-on for documentation captures (same geometry, camera-relative).
                    _stage.position = cam.transform.position
                        + cam.transform.forward * 1.7f
                        + cam.transform.up * 0.35f;
                    _stage.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
                    return;
                }

                _stage.position = cam.transform.position
                    + Vector3.up * height
                    + forward * ahead;
                _stage.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
            else
            {
                _stage.position = cam.transform.position + forward * visualDistance;
                _stage.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
        }

        void ApplyLook()
        {
            _background.SetPalette(_palettes[_paletteIndex]);
            _background.SetMode(_background.Mode);
            SyncPassthroughWithBackground();
        }

        void ToggleBackground()
        {
            BackgroundController.BackgroundMode next = _background.Mode switch
            {
                BackgroundController.BackgroundMode.Solid => BackgroundController.BackgroundMode.Gradient,
                BackgroundController.BackgroundMode.Gradient => BackgroundController.BackgroundMode.Synthwave,
                BackgroundController.BackgroundMode.Synthwave => BackgroundController.BackgroundMode.Passthrough,
                _ => BackgroundController.BackgroundMode.Solid
            };
            _background.SetMode(next);
            SyncPassthroughWithBackground();
            _hudStatusDirty = true;
        }

        void TogglePassthrough()
        {
            if (_background.Mode == BackgroundController.BackgroundMode.Passthrough)
            {
                _background.SetMode(BackgroundController.BackgroundMode.Solid);
            }
            else
            {
                _background.SetMode(BackgroundController.BackgroundMode.Passthrough);
            }

            SyncPassthroughWithBackground();
        }

        void SyncPassthroughWithBackground()
        {
            bool passthrough = _background.Mode == BackgroundController.BackgroundMode.Passthrough;
            _passthrough?.SetPassthroughEnabled(passthrough);
            _vrRoom.SetVisible(DevicePresentation.ShowVrRoom(ToSurface(_xrMode), passthrough));
        }

        static VisualBase[] BuildVisualCatalog()
        {
            return new VisualBase[]
            {
                new CrownBarsVisual(),
                new MultiRingSpectrumVisual(),
                new RippleTerrainVisual(),
                new DualHubWaveBridgeVisual(),
                new OrbitalParticleOrbVisual(),
                new JaggedNeonRibbonVisual(),
                new SpiralRibbonVisual(),
                new TieredHaloVisual(),
                new PulseStarburstVisual(),
                new SpectrogramCanopyVisual(),
                new PillarFieldVisual(),
                new SynthwaveCanopyVisual(),
                new CircularWaveHaloVisual(),
                new SphereWaveCageVisual(),
                new HardCutBurstVisual(),
                new BloomNovaVisual(),
                new StemBandLayersVisual(),
                new FeedbackTrailVortexVisual(),
                new ParticleCascadeCanopyVisual(),
                new AuroraRibbonBloomVisual(),
                new RadialBarsVisual(),
                new SpectrogramPanelVisual(),
                new FilamentMeadowVisual(),
                new CrimsonBranchVisual(),
                new TendrilQuartetVisual(),
                new LumenTrailVisual(),
                new WireTerrainVisual(),
                new NeuralVeilVisual(),
                new TonandiGroveVisual(),
                new CrystalDropChandelierVisual(),
                new HelixLanternVisual(),
                new PendulumCrownVisual(),
                new ArcLatticeVisual(),
                new LotusCanopyVisual(),
                new CometHaloVisual(),
                new RainVeilVisual(),
                new KaleidoscopeFanVisual(),
                new GyroGimbalVisual(),
                new ConstellationMobileVisual(),
                new WaveCurtainVisual(),
                new ChromaFlowerVisual(),
                new SporeFlockVisual(),
                new LanternSchoolVisual(),
                new KiteSwarmVisual(),
                new FireflyDriftVisual()
            };
        }

        static DevicePresentation.Surface ToSurface(XrMode mode)
        {
            switch (mode)
            {
                case XrMode.Augmented: return DevicePresentation.Surface.Augmented;
                case XrMode.Immersive: return DevicePresentation.Surface.Immersive;
                default: return DevicePresentation.Surface.Flat;
            }
        }

        void ApplyScreenAction(ScreenControlHud.Action action)
        {
            switch (action)
            {
                case ScreenControlHud.Action.CycleSource:
                    CycleSource();
                    break;
                case ScreenControlHud.Action.CycleVisual:
                    ActivateVisual(_visualIndex + 1);
                    break;
                case ScreenControlHud.Action.CycleFeel:
                    CycleFeel(1);
                    break;
                case ScreenControlHud.Action.CyclePalette:
                    CyclePalette();
                    break;
                case ScreenControlHud.Action.CycleBackground:
                    ToggleBackground();
                    break;
                case ScreenControlHud.Action.TogglePin:
                    _chandelier.TogglePin();
                    _hudStatusDirty = true;
                    break;
                case ScreenControlHud.Action.Recenter:
                    _chandelier.SetPinned(false);
                    PlaceStage();
                    _hudStatusDirty = true;
                    break;
            }
        }

        int FindFirstClipSourceIndex()
        {
            for (int i = 0; i < _sources.Count; i++)
            {
                if (_sources[i] is ClipInput clip && clip.IsAvailable) return i;
            }

            return -1;
        }

        void OnGUI()
        {
            if (!_ready || _uiCaptureHideScreen) return;
            // In a headset OnGUI lands head-locked in one eye. The world HUD is the UI there.
            if (_xrMode == XrMode.Immersive && UnityEngine.XR.XRSettings.isDeviceActive) return;
            bool primary = DevicePresentation.OnScreenHudIsPrimary(ToSurface(_xrMode));
            ScreenControlHud.Action action = _screenHud.Draw(
                _xrMode.ToString(),
                _source?.DisplayName,
                _visual?.Name,
                _palettes[_paletteIndex].Name,
                _background.Mode.ToString(),
                _chandelier.Pinned,
                primary,
                CurrentMusicLine());
            ApplyScreenAction(action);

            // Loopback status sits under the on-screen panel. The world HUD gets the same line via Source.
            if (_loopback != null && (_source is LoopbackInput || _loopback.State != LoopbackCaptureState.Idle))
            {
                float s = ScreenHudLayout.UiScale(Screen.dpi, Screen.height);
                _hudStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = new Color(0.8f, 0.88f, 0.95f, 0.9f) } };
                _hudStyle.fontSize = Mathf.RoundToInt(11f * s);
                float y = _screenHud.BottomPixels + 6f * s;
                GUI.Label(new Rect(Screen.safeArea.x + 14f * s, y, ScreenHudLayout.PanelWidth * s, 40f * s), LoopbackHudLine, _hudStyle);
            }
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

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        static int ParseArgInt(string name, int fallback)
        {
            string value = GetArg(name);
            return int.TryParse(value, out int parsed) ? parsed : fallback;
        }

        static float ParseArgFloat(string name, float fallback)
        {
            string value = GetArg(name);
            return float.TryParse(value, out float parsed) ? parsed : fallback;
        }

        static bool HasArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }
    }
}
