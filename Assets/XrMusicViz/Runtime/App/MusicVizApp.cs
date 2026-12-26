using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.XR.ARFoundation;
#endif
using XrMusicViz.App.Hands;
using XrMusicViz.App.Ui;
using XrMusicViz.Audio;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.App
{
    /// <summary>
    /// Scene entry point. Owns the audio sources, the analyzer, the visuals and the look (palette and background).
    /// Placement and pointer handling are in MusicVizApp.View.cs, the on-screen controls in MusicVizApp.Controls.cs.
    /// Keys: ← → (or V and comma) visual, Tab browse, A auto-advance, space play/pause, S source, P palette,
    /// B backdrop, [ ] feel, R recentre, G pin, T passthrough, H hide controls, Esc close.
    /// Headset: poke or pinch the world-space HUD; pinch-grab or two-hand scale the stage; controllers A/B/X/Y.
    /// </summary>
    public sealed partial class MusicVizApp : MonoBehaviour
    {
        [Header("Assets (created by XR Music Viz > Apply Project Setup)")]
        [SerializeField] private Material barMaterial;
        [SerializeField] private Material texturedMaterial;

        [Header("Look and placement")]
        [SerializeField] private Palette[] palettes = Array.Empty<Palette>();
        [SerializeField, Min(0.5f)] private float visualDistance = 2.5f;
        [SerializeField, Min(0.5f)] private float chandelierHeight = 1.2f;
        [SerializeField] private float chandelierForward = 0.9f;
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
        IAudioInput _pendingAudio;
        int _lastSourceChoice = -1;
        bool _ready;
        XrMode _xrMode;
        DevicePresentation.Surface _surface;
        readonly TempoEstimator _tempo = new TempoEstimator();
        int _feelIndex = 1;

        // --- Loopback audio (system capture) region: owned by the loopback stream; keep diffs minimal. ---
        LoopbackInput _loopback;
        ArcaneSynthInput _arcaneSynth;

        #region Hands UX
        readonly HandsPointer _handsPointer = new HandsPointer();
        readonly WorldSpaceHud _worldHud = new WorldSpaceHud();
        readonly ChandelierManipulator _chandelier = new ChandelierManipulator();
        readonly ArcaneHandsVisual _arcaneMagic = new ArcaneHandsVisual();
        readonly ArcanePadRig _padRig = new ArcanePadRig();
        bool _menuWasPressed;
        bool _hudStatusDirty = true;
        float _hudRefreshTimer;
        PalmSummon _summon;
        PinchCapture _leftPinch;
        PinchCapture _rightPinch;
        AirGesture _air;
        StickStep _sceneStick;
        StickStep _feelStick;
        bool _leftBusy;
        bool _rightBusy;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool _promoReelActive;
        bool _promoForceTether;
#else
        const bool _promoReelActive = false;
        const bool _promoForceTether = false;
#endif
        #endregion

        void Start()
        {
            StartCoroutine(Boot());
        }

        /// <summary>Implemented only in the editor and development builds.</summary>
        partial void StartSelfTest();

        IEnumerator Boot()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _xrMode = XrModeDetector.Detect();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_xrMode == XrMode.Augmented)
            {
                yield return ARSession.CheckAvailability();
                if (ARSession.state == ARSessionState.Unsupported) _xrMode = XrMode.Flat;
            }
#endif
            _surface = ToSurface(_xrMode);
            Camera view = Camera.main;
            if (view != null) view.allowHDR = false;   // no float target: cheaper, and MSAA applies
            if (_surface == DevicePresentation.Surface.Flat) DisableHeadTracking(view);
            else BindHeadTracking(view);
            bool promoRequested = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (GetComponent<TrackingReport>() == null) gameObject.AddComponent<TrackingReport>();
            Debug.Log("XR Music Viz: session up, mode=" + _xrMode);
            // Scripted runs, including a capture started by an intent or a request file, start from the
            // defaults whatever was used last, and leave what the listener saved alone.
            bool uiCaptureLaunched = UiCaptureLaunch.TryConsume(out string uiDir, out bool uiQuit, out float uiHold, out string uiNote);
            string promoReelDir = PromoOutputDirectory();
            promoRequested = !uiCaptureLaunched && !string.IsNullOrWhiteSpace(promoReelDir);
            if (uiCaptureLaunched || promoRequested || HasArg("-demoVisual") || HasArg("-audioSource") || HasArg("-demoBackground") || HasArg("-captureDir") || HasArg("-uiSelfTest"))
                UserSettings.Disabled = true;
#endif
            _palettes = palettes != null && palettes.Length > 0 ? palettes : Palette.Presets();

            _analyzer = new SpectrumAnalyzer(MicrophoneInput.PreferredSampleRate);
            _window = new float[_analyzer.FftSize];
            _context = new VisualContext
            {
                BarMaterial = VisualUtil.SolidMaterial(barMaterial != null ? barMaterial : FallbackMaterial("Unlit/Color")),
                TexturedMaterial = texturedMaterial != null ? texturedMaterial : FallbackMaterial("Unlit/Texture"),
                BandCount = _analyzer.BandCount
            };

            if (DevicePresentation.EnableOpenXrPassthrough(_surface) || DevicePresentation.EnableArCameraBackground(_surface))
            {
                _passthrough = gameObject.GetComponent<PassthroughBootstrap>()
                    ?? gameObject.AddComponent<PassthroughBootstrap>();
                if (DevicePresentation.EnableArCameraBackground(_surface))
                    _passthrough.ConfigureForAugmented();
                else
                    _passthrough.ConfigureForImmersive();
            }

            _background.Attach(Camera.main);
            _visuals = BuildVisualCatalog();

            _stage = new GameObject("Stage").transform;
            _stage.SetParent(transform, false);
            _frame = new GameObject("Frame").transform;
            _frame.SetParent(_stage, false);
            _vrRoom.Attach(transform);
            BuildBackgroundList();
            // OnAudioFilterRead runs at the mixer's rate, which may be 44.1 kHz.
            int outputRate = AudioSettings.outputSampleRate;
            _arcaneSynth = new ArcaneSynthInput(outputRate > 0 ? outputRate : MicrophoneInput.PreferredSampleRate);
            if (!promoRequested) _arcaneSynth.AttachAudioOutput(transform);
            _sources.Add(_arcaneSynth);
            _sources.Add(new SyntheticInput(MicrophoneInput.PreferredSampleRate));
            _sources.Add(new MicrophoneInput());
            // Loopback is first-class in the [S] cycle when the platform can attempt it (iOS stays hidden).
            _loopback = new LoopbackInput();
            if (_loopback.IsAvailable) _sources.Add(_loopback);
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
            else
            {
                _background.SetMode(BackgroundController.BackgroundMode.Gradient);
            }

            int startVisual = VisualCatalogContract.PhosphorChandelier;
            RestoreChoices(ref startVisual);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (HasArg("-audioSource")) _sourceIndex = StartupIndex(GetArg("-audioSource"));
            startVisual = ParseArgInt("-demoVisual", startVisual);
            string bgArg = GetArg("-demoBackground");
            if (!string.IsNullOrEmpty(bgArg))
            {
                if (bgArg.Equals("solid", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Solid);
                else if (bgArg.Equals("gradient", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Gradient);
                else if (bgArg.Equals("synthwave", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Synthwave);
                else if (bgArg.Equals("stars", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Stars);
                else if (bgArg.Equals("passthrough", StringComparison.OrdinalIgnoreCase))
                    _background.SetMode(BackgroundController.BackgroundMode.Passthrough);
            }

#endif
            ApplyLook();
            ActivateVisual(startVisual);
            if (!promoRequested) SelectSource(_sources[_sourceIndex]);

            _placementTimer = 1.5f;
            PlaceStage();
            _orbitPitch = _orbitPitchGoal;
            _orbitRadius = CurrentFraming().Radius;

            #region Hands UX
            _worldHud.Attach(transform, _context.BarMaterial);
            _worldHud.SetVisible(_surface == DevicePresentation.Surface.Immersive);   // screens use the on-screen controls
            _arcaneMagic.Attach(transform);
            _padRig.Attach(transform, _context.BarMaterial);
            _chandelier.Bind(_stage);
            MarkDirty();
            #endregion

            CreateScreenUi();
            _ready = true;
            RememberChoices();
#if UNITY_ANDROID && !UNITY_EDITOR && VIBEVIZ_ANDROID_XR
            // Android XR Play bundles share the phone ID. Only this profile
            // declares the hand permission, and only an active XR session needs it.
            if (_surface == DevicePresentation.Surface.Immersive
                && !UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.HAND_TRACKING"))
            {
                UnityEngine.Android.Permission.RequestUserPermission("android.permission.HAND_TRACKING");
            }
#endif
            if (_surface == DevicePresentation.Surface.Immersive && UserSettings.GetInt("flashNotice", 0) == 0)
            {
                _worldHud.ShowNotice("To reduce flashing, tap Feel until it reads Calm.", 12f);
                UserSettings.SetInt("flashNotice", 1);
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"XR Music Viz: mode={_xrMode}, source={_source?.DisplayName ?? "none"}, sources={_sources.Count}, visual={_visual?.Name}");
            StartSelfTest();

            if (uiCaptureLaunched)
            {
                yield return CaptureUiScreens(uiDir, uiQuit, uiHold, uiNote);
                yield break;
            }

            if (promoRequested)
            {
                yield return CaptureDynamicPromoReel(promoReelDir);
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
#endif
            yield break;
        }

        void Update()
        {
            if (!_ready || _promoReelActive) return;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 1f / 240f, 0.1f);
            HandleInput(dt);

            if (_pendingAudio != null && MicrophoneInput.PermissionGranted)
            {
                // A later source choice cancels the pending switch, even if consent arrives late.
                SelectSource(_pendingAudio);
            }

            if (_placementTimer > 0f)
            {
                _placementTimer -= dt;
                PlaceStage();
            }

            Camera head = Camera.main;
            if (head != null && _surface != DevicePresentation.Surface.Flat) _vrRoom.FollowHead(head.transform);

            // Loopback: poll native permission / capture even while awaiting consent.
            if (_source is LoopbackInput activeLoopback) activeLoopback.Tick();
            else _loopback?.Tick();

            #region Hands UX
            if (_chandelier.Pinned || _chandelier.IsManipulating)
            {
                _placementTimer = 0f;
            }

            if (_surface == DevicePresentation.Surface.Immersive || _worldHud.Visible) TickHandsUx(head, dt);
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
            _vrRoom.Tick(_analyzer.Features.BassHit, dt);
            if (_visual != null) _visual.Tick(_analyzer.Features, _palettes[_paletteIndex], dt);
            if (_analyzer.Features.Beat) PulseBeat(_analyzer.Features.BeatStrength);
            TickAutoCycle(dt);
        }

        // After Update, so the camera and the controls show this frame's changes.
        void LateUpdate()
        {
            if (!_ready || _promoReelActive) return;
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 1f / 240f, 0.1f);
            if (_surface == DevicePresentation.Surface.Flat) UpdateFlatCamera(dt);
            SyncUi(dt);
        }

        void OnDestroy()
        {
            _source?.Stop();
            _arcaneMagic.Release();
            _worldHud.Release();
            _padRig.Release();
            _ui?.Dispose();
        }

        void HandleInput(float dt)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.sKey.wasPressedThisFrame) CycleSource();
                if (keyboard.vKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) ChooseVisual(_visualIndex + 1);
                if (keyboard.commaKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) ChooseVisual(_visualIndex - 1);
                if (keyboard.leftBracketKey.wasPressedThisFrame) CycleFeel(-1);
                if (keyboard.rightBracketKey.wasPressedThisFrame) CycleFeel(1);
                if (keyboard.pKey.wasPressedThisFrame) CyclePalette();
                if (keyboard.bKey.wasPressedThisFrame) ToggleBackground();
                if (keyboard.rKey.wasPressedThisFrame) ResetView();
                if (keyboard.gKey.wasPressedThisFrame)
                {
                    _chandelier.TogglePin();
                    MarkDirty();
                }
                if (keyboard.tKey.wasPressedThisFrame) TogglePassthrough();
                if (keyboard.spaceKey.wasPressedThisFrame) PlayPause();
                if (keyboard.aKey.wasPressedThisFrame) Execute(new UiCommand(UiCommandType.ToggleAuto));
                if (keyboard.kKey.wasPressedThisFrame) ToggleArcanePadsOverlay();
                if (keyboard.jKey.wasPressedThisFrame)
                {
                    if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
                    {
                        EnsureArcaneSynthSource();
                        _arcaneSynth.CycleGroove();
                    }
                    else ToggleSynthBeat();
                    MarkDirty();
                }
                if (keyboard.digit1Key.wasPressedThisFrame) TriggerDesktopPad(0);
                if (keyboard.digit2Key.wasPressedThisFrame) TriggerDesktopPad(1);
                if (keyboard.digit3Key.wasPressedThisFrame) TriggerDesktopPad(2);
                if (keyboard.digit4Key.wasPressedThisFrame) TriggerDesktopPad(3);
                if (keyboard.digit5Key.wasPressedThisFrame) TriggerDesktopPad(4);
                if (keyboard.digit6Key.wasPressedThisFrame) TriggerDesktopPad(5);
                if (keyboard.digit7Key.wasPressedThisFrame) TriggerDesktopPad(6);
                if (keyboard.digit8Key.wasPressedThisFrame) TriggerDesktopPad(7);
                if (_ui != null)
                {
                    if (keyboard.tabKey.wasPressedThisFrame) _ui.ToggleBrowser();
                    if (keyboard.hKey.wasPressedThisFrame) _ui.ToggleHidden();
                    if (keyboard.escapeKey.wasPressedThisFrame) _ui.CloseSheets();
                }
            }

            TickPointers(dt);

            // Quest controllers (OpenXR): right A = next source, right B = next visual,
            // left X = next palette, left Y = background. Hands poke HUD is preferred when tracked.
            if (_rightPrimary.WasPressedThisFrame()) CycleSource();
            if (_rightSecondary.WasPressedThisFrame()) ChooseVisual(_visualIndex + 1);
            if (_leftPrimary.WasPressedThisFrame()) CyclePalette();
            if (_leftSecondary.WasPressedThisFrame()) ToggleBackground();

            #region Hands UX
            if (ChandelierManipulator.MenuWasPressedThisFrame(ref _menuWasPressed))
            {
                if (_worldHud.UserHidden)
                {
                    _worldHud.SetUserHidden(false);
                    _worldHud.RequestPlace();
                }
                else PlaceStage();
            }
            #endregion
        }

        #region Hands UX
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float _handsLogTimer;
#endif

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

        /// <summary>Flat screens drive the camera themselves.</summary>
        static void DisableHeadTracking(Camera cam)
        {
            var driver = cam != null ? cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>() : null;
            if (driver != null) driver.enabled = false;
        }

        void EnsureArcaneSynthSource()
        {
            if (_arcaneSynth == null || _source == _arcaneSynth) return;
            int idx = _sources.IndexOf(_arcaneSynth);
            if (idx >= 0) ChooseSource(idx);
        }

        void ToggleSynthBeat()
        {
            if (_source == _arcaneSynth) _arcaneSynth.ToggleBeat();
            else
            {
                _arcaneSynth.SetBeatEnabled(true);
                EnsureArcaneSynthSource();
            }
        }

        void ToggleArcanePadsOverlay()
        {
            bool next = !_padRig.Visible;
            if (next)
            {
                EnsureArcaneSynthSource();
                if (!_worldHud.Visible)
                {
                    _worldHud.SetUserHidden(false);
                    _worldHud.SetVisible(true);
                    _worldHud.RequestPlace();
                    _worldHud.TriggerSummonBloom();
                }
            }

            _padRig.SetVisible(next);
            MarkDirty();
        }

        void TriggerDesktopPad(int padIndex)
        {
            EnsureArcaneSynthSource();
            _padRig.TriggerPadVisual(padIndex, _arcaneSynth, _arcaneMagic, 0.95f);
        }

        void TickHandsUx(Camera head, float dt)
        {
            _handsPointer.Tick(dt);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _handsLogTimer -= dt;
            if (_handsLogTimer <= 0f)
            {
                _handsLogTimer = 3f;
                Debug.Log($"XR Music Viz hands: subsystem={_handsPointer.HandsSubsystemActive} L={_handsPointer.Left.Tracked}/{_handsPointer.Left.IsHand} {_handsPointer.Left.Position} R={_handsPointer.Right.Tracked}/{_handsPointer.Right.IsHand} {_handsPointer.Right.Position} head={(head != null ? head.transform.position.ToString() : "-")} pinch={_handsPointer.Left.Pinching}/{_handsPointer.Right.Pinching} aim={_handsPointer.Left.AimValid}/{_handsPointer.Right.AimValid} depth={_worldHud.NearestDepth:F3} hud={( _worldHud.Root != null ? _worldHud.Root.position.ToString() : "-")}");
            }

#endif
            ref readonly var left = ref _handsPointer.Left;
            ref readonly var right = ref _handsPointer.Right;

            // A previously captured hand stays with its target through the release frame.
            WorldSpaceHud.Action action = _worldHud.TickPoke(left, right, dt,
                _leftPinch.BlockPanel, _rightPinch.BlockPanel);
            bool leftPanel = _worldHud.LeftOverPanel;
            bool rightPanel = _worldHud.RightOverPanel;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // The capture script drives the sequence. Virtual touches only animate the HUD.
            if (_promoReelActive) action = WorldSpaceHud.Action.None;
#endif
            if (action != WorldSpaceHud.Action.None)
            {
                _arcaneMagic.EmitBurst(_worldHud.LastFiredWorldPos, 10, 0.52f);
            }

            switch (action)
            {
                case WorldSpaceHud.Action.CycleSource:
                    CycleSource();
                    break;
                case WorldSpaceHud.Action.PreviousVisual:
                    ChooseVisual(_visualIndex - 1);
                    break;
                case WorldSpaceHud.Action.CycleVisual:
                    ChooseVisual(_visualIndex + 1);
                    break;
                case WorldSpaceHud.Action.ToggleHide:
                    _worldHud.SetUserHidden(true);
                    _padRig.SetVisible(false);
                    break;
                case WorldSpaceHud.Action.TogglePads:
                    ToggleArcanePadsOverlay();
                    break;
                case WorldSpaceHud.Action.ToggleBeat:
                    ToggleSynthBeat();
                    MarkDirty();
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
                    _worldHud.TriggerSummonBloom();
                    break;
                case WorldSpaceHud.Action.TogglePin:
                    _chandelier.TogglePin();
                    MarkDirty();
                    break;
                case WorldSpaceHud.Action.OpenPrivacyPolicy:
                    Application.OpenURL(StoreIdentifiers.PrivacyPolicyUrl);
                    break;
            }

            if (head != null)
            {
                _worldHud.FollowHead(head, _stage, dt);
            }

            _padRig.FollowHud(_worldHud.Root);
            Palette activePalette = _palettes != null && _palettes.Length > 0 ? _palettes[_paletteIndex] : null;
            _padRig.Tick(left, right, _arcaneSynth, _arcaneMagic, activePalette, dt,
                allowInput: !_promoReelActive,
                blockLeft: leftPanel || _leftPinch.BlockPads,
                blockRight: rightPanel || _rightPinch.BlockPads);

            // A scripted capture owns its placement, synth cues and virtual hands.
            if (!_promoReelActive) TickGestures(head, dt, leftPanel, rightPanel, action);

            // Combine HUD + Pad Rig aim hits for curved golden Dr. Strange casting beams & reticles.
            Vector3 hudNormal = _worldHud.Root != null ? -_worldHud.Root.forward : Vector3.back;
            bool leftHit = _worldHud.LeftRayOnPanel || _padRig.LeftRayOnPads;
            Vector3 leftTarget = _worldHud.LeftRayOnPanel ? _worldHud.LeftRayWorldPos : _padRig.LeftRayTarget;
            Vector3 leftNormal = _worldHud.LeftRayOnPanel ? hudNormal : _padRig.LeftRayNormal;

            bool rightHit = _worldHud.RightRayOnPanel || _padRig.RightRayOnPads;
            Vector3 rightTarget = _worldHud.RightRayOnPanel ? _worldHud.RightRayWorldPos : _padRig.RightRayTarget;
            Vector3 rightNormal = _worldHud.RightRayOnPanel ? hudNormal : _padRig.RightRayNormal;

            _arcaneMagic.Tick(
                _handsPointer.Left, _handsPointer.Right,
                leftHit, leftTarget, leftNormal,
                rightHit, rightTarget, rightNormal,
                _chandelier.IsScaling || _promoForceTether,
                _air.HarpPlaying,
                _analyzer?.Features,
                activePalette,
                dt);

            _worldHud.SetLevels(_analyzer?.Features);
            _hudRefreshTimer -= dt;
            if (_hudStatusDirty || action != WorldSpaceHud.Action.None || _hudRefreshTimer <= 0f)
            {
                RefreshWorldHudStatus();
                _hudStatusDirty = false;
                _hudRefreshTimer = 0.5f;
            }
        }

        void TickGestures(Camera head, float dt, bool leftPanel, bool rightPanel, WorldSpaceHud.Action action)
        {
            ref readonly var left = ref _handsPointer.Left;
            ref readonly var right = ref _handsPointer.Right;
            var l = _leftPinch.Tick(left, leftPanel, _padRig.LeftOverPads, _chandelier.CanGrab(left));
            var r = _rightPinch.Tick(right, rightPanel, _padRig.RightOverPads, _chandelier.CanGrab(right));

            _chandelier.Tick(left, right, dt, l == PinchCapture.Target.Stage, r == PinchCapture.Target.Stage);
            // Open-air pinches still feed the responsive creature scenes.
            _leftBusy = leftPanel || _padRig.LeftOverPads || (l != PinchCapture.Target.None && l != PinchCapture.Target.Air);
            _rightBusy = rightPanel || _padRig.RightOverPads || (r != PinchCapture.Target.None && r != PinchCapture.Target.Air);

            bool busy = _chandelier.IsManipulating || _padRig.LeftOverPads || action != WorldSpaceHud.Action.None;
            if (_summon.Tick(left, busy, dt))
            {
                _worldHud.SetUserHidden(false);
                _worldHud.SetVisible(true);
                _worldHud.RequestPlace();
                _worldHud.TriggerSummonBloom();
                _arcaneMagic.EmitBurst(left.PalmPosition, 14, 0.65f);
                _hudStatusDirty = true;
            }

            bool harpAvailable = _arcaneSynth != null && _source == _arcaneSynth;
            if (r == PinchCapture.Target.Air && (head == null || _chandelier.IsManipulating || (_air.HarpPlaying && !harpAvailable)))
                r = _rightPinch.Cancel();
            int swipe = _air.Tick(right, r,
                head != null ? head.transform.right : Vector3.right, harpAvailable, dt);
            if (_air.HarpPlaying && head != null && harpAvailable)
            {
                Vector3 rel = right.Position - head.transform.position;
                float pitch = Mathf.Clamp01((rel.y + 0.35f) / 0.75f);
                float tone = Mathf.Clamp01(0.5f + Vector3.Dot(rel, head.transform.right) * 1.1f);
                _arcaneSynth.SetAirHarp(true, pitch, tone);
            }
            else _arcaneSynth?.SetAirHarp(false, 0.5f, 0.5f);

            _worldHud.SetGestureHint(_chandelier.IsScaling ? "Move hands apart or together to resize"
                : _chandelier.IsManipulating ? "Move the scene · Release to place"
                : _summon.Pending ? "Keep left palm facing you to recenter"
                : _padRig.LeftOverPads || _padRig.RightOverPads ? _padRig.Hint
                : _air.Hint);

            int scene = _sceneStick.Tick(right, right.Thumbstick.x);
            int feel = _feelStick.Tick(left, left.Thumbstick.y);
            if (action != WorldSpaceHud.Action.None || _chandelier.IsManipulating) return;
            if (swipe != 0 || scene != 0)
            {
                ChooseVisual(_visualIndex + (swipe != 0 ? swipe : scene));
                _arcaneMagic.EmitBurst(right.Position, 12, 0.65f);
            }
            else if (feel != 0)
            {
                CycleFeel(feel);
                _arcaneMagic.EmitBurst(left.Position, 8, 0.45f);
            }
        }

        void PushCreatureHands()
        {
            if (_visual == null) return;
            VisualHandPoint right = _rightBusy ? default : FromTip(_handsPointer.Right);
            VisualHandPoint left = _leftBusy ? default : FromTip(_handsPointer.Left);
            if (!right.Active && !left.Active)
            {
                right = FromScreenPointer();
            }

            _visual.SetHandPoints(right, left);
        }

        VisualHandPoint FromTip(HandsPointer.TipState tip)
        {
            if (!tip.Tracked || _visualHolder == null) return default;
            return new VisualHandPoint
            {
                Active = true,
                LocalPosition = _visualHolder.transform.InverseTransformPoint(tip.Position),
                Pinching = tip.Pinching,
                Strength = tip.PinchStrength,
                Direct = tip.IsHand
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
                _visualIndex + 1, _visuals.Length,
                source,
                _visual?.Name ?? "none",
                _palettes != null && _palettes.Length > 0 ? _palettes[_paletteIndex].Name : "none",
                _background.Mode.ToString(),
                _chandelier.Pinned,
                _tempo.Bpm,
                MusicReadout.FeelNames[MusicReadout.WrapFeel(_feelIndex)]);
            int next = NextSourceIndex();
            string nextName = next < 0 ? "None" : _sources[next] switch
            {
                ArcaneSynthInput _ => "Synth",
                MicrophoneInput _ => "Mic",
                LoopbackInput _ => "System",
                SyntheticInput _ => "Silent",
                _ => "Track"
            };
            _worldHud.SetNextInput(nextName);
            _worldHud.SetPadAndBeatState(_padRig.Visible, _source is ArcaneSynthInput synth && synth.BeatEnabled);
        }
        #endregion

        void CycleFeel(int direction)
        {
            _feelIndex = MusicReadout.WrapFeel(_feelIndex + direction);
            MarkDirty();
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
            MarkDirty();
        }

        void SelectSource(IAudioInput next)
        {
            _pendingAudio = null;
            if (next == null || next == _source) return;
            if (!next.IsAvailable)
            {
                Debug.LogWarning($"XR Music Viz: audio source unavailable: {next.DisplayName}");
                return;
            }

            _source?.Stop();
            _source = next;
            _sourceIndex = _sources.IndexOf(next);
            _lastSourceChoice = _sourceIndex;
            if (_source is ClipInput clip)
            {
                clip.Volume = _volume;
                _lastTrackIndex = _sourceIndex;
            }

            if (_source is ArcaneSynthInput synth) synth.SetVolume(_volume);
            else _padRig.SetVisible(false);
            _source.Start();
            _analyzer.SetSampleRate(_source.SampleRate);
            _analyzer.Reset();
            _tempo.Reset();
            Array.Clear(_window, 0, _window.Length);
            MarkDirty();
        }

        void MarkDirty()
        {
            _hudStatusDirty = true;
            _uiDirty = true;
            RememberChoices();
        }

        int NextSourceIndex()
        {
            for (int step = 1; step <= _sources.Count; step++)
            {
                // Keep moving after a denied permission instead of repeatedly asking for the same input.
                int index = (_lastSourceChoice + step) % _sources.Count;
                IAudioInput candidate = _sources[index];
                if ((candidate is MicrophoneInput && !MicrophoneInput.PermissionGranted) || candidate.IsAvailable)
                    return index;
            }
            return -1;
        }

        void CycleSource()
        {
            int next = NextSourceIndex();
            if (next >= 0) ChooseSource(next);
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
            ChooseSource(_sources.IndexOf(_loopback));
            return true;
        }

        void ActivateVisual(int index)
        {
            int count = _visuals.Length;
            _visualIndex = ((index % count) + count) % count;

            if (_visual != null) _visual.Teardown();
            if (_visualHolder != null) Destroy(_visualHolder);

            _visualHolder = new GameObject(_visuals[_visualIndex].Name);
            _visualHolder.transform.SetParent(_frame, false);
            _visual = _visuals[_visualIndex];
            _visual.Build(_visualHolder.transform, _context);
            FrameNewVisual();
            MarkDirty();
        }

        void ApplyLook()
        {
            _background.SetPalette(_palettes[_paletteIndex]);
            _background.SetMode(_background.Mode);
            _vrRoom.SetTint(_palettes[_paletteIndex].Sample(0.55f));
            SyncPassthroughWithBackground();
        }

        void ToggleBackground()
        {
            int next = (_backgroundModes.IndexOf(_background.Mode) + 1) % _backgroundModes.Count;
            _background.SetMode(_backgroundModes[next]);
            SyncPassthroughWithBackground();
            MarkDirty();
        }

        void TogglePassthrough()
        {
            if (!_backgroundModes.Contains(BackgroundController.BackgroundMode.Passthrough)) return;
            _background.SetMode(_background.Mode == BackgroundController.BackgroundMode.Passthrough
                ? BackgroundController.BackgroundMode.Solid
                : BackgroundController.BackgroundMode.Passthrough);
            SyncPassthroughWithBackground();
            MarkDirty();
        }

        void SyncPassthroughWithBackground()
        {
            bool passthrough = _background.Mode == BackgroundController.BackgroundMode.Passthrough;
            _passthrough?.SetPassthroughEnabled(passthrough);
            // The synthwave backdrop brings its own floor.
            _vrRoom.SetVisible(DevicePresentation.ShowVrRoom(_surface, passthrough)
                && _background.Mode != BackgroundController.BackgroundMode.Synthwave);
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
                new FireflyDriftVisual(),
                new AuroraVeilVisual(),
                new SpiralGalaxyVisual(),
                new RipplePoolVisual(),
                new ResonanceOrbVisual(),
                new SilkWavesVisual(),
                new PortalRingsVisual(),
                new MandalaVisual(),
                new BeatFireworksVisual(),
                new SkylineEqualizerVisual(),
                new PhosphorScopeVisual(),
                new LaserHallVisual(),
                new FlowStormVisual(),
                new CrystalGardenVisual(),
                new HalftonePulseVisual(),
                new InkMarbleVisual(),
                new PhosphorChandelierVisual(),
                new RoomSurfaceVisual(),
                new RotatingCorridorVisual(),
                new MorphWireVisual(),
                new FlowWarpVisual(),
                new ElectricStarVisual(),
                new CosmicGateVisual(),
                new TeslaMagiVisual(),
                new LightEqVisual(),
                new FlashlightsVisual(),
                new AestrethraVisual(),
                new MandelbulbVisual(),
                new MandelboxVisual(),
                new JuliaOrbVisual(),
                new PulsarRidgeVisual(),
                new MobiusRidgeVisual(),
                new VinylGroovesVisual(),
                new RadarSweepVisual(),
                new SpectralTotemVisual(),
                new WaveDucksVisual()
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

#if UNITY_EDITOR || DEVELOPMENT_BUILD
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
#endif

        static void PulseBeat(float strength)
        {
            float amplitude = Mathf.Clamp01(0.22f + 0.5f * strength);
            PulseHand(XRNode.LeftHand, amplitude);
            PulseHand(XRNode.RightHand, amplitude);
        }

        static void PulseHand(XRNode hand, float amplitude)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(hand);
            if (!device.isValid) return;
            if (!device.TryGetHapticCapabilities(out HapticCapabilities capabilities)) return;
            if (!capabilities.supportsImpulse) return;
            device.SendHapticImpulse(0u, amplitude, 0.045f);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        static bool HasArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }
#endif
    }
}
