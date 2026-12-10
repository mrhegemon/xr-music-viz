# Notes for expansion

> **History (2026-12-08).** Written while the app was smaller. The current app has 60 scenes and seven bundled tracks; [README.md](../README.md) and [GAP-ANALYSIS.md](GAP-ANALYSIS.md) describe it as it is now. Where this file disagrees with them, they win.

**2026-12-09:** the catalog on main before this recovery was 45 visuals. This branch brings it to 60. The square store logo is [store/icon-1024.png](store/icon-1024.png). Desktop is a resizable windowed player (`XR Music Viz > Build Desktop Windowed Player`) and shows the VR room cue unless the background is passthrough or Synthwave. Phone AR enables `ARCameraBackground`. The headset panel names source, visual, palette, background, pin and recenter, and `G` pins. The on-screen controls (rebuilt on 2026-12-08) name source, scene, palette, backdrop and feel, and have a Recentre view button. Sections below include the original M0 notes; where they disagree with the README, the README is current.

Working notes for whoever picks this up next. Plan decisions live in [PLAN.md](PLAN.md). Reference reviews live in [REFERENCES.md](REFERENCES.md). This file holds the backlog, the list of things we have not verified on hardware, and known limitations.

---

## 1. Build and verification status (M0)

| Check | Result | How to reproduce |
|---|---|---|
| Unity batch compile and setup | **Pass**: 0 compile errors, setup applied, exit 0 | `Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.ProjectSetup.ApplyFromBatch -quit -logFile setup.log` |
| EditMode tests | **Pass**: 13 of 13 | `Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile tests.log` |
| PlayMode smoke test | **Pass**: 1 of 1. Runs the real app on the demo signal, cycles visuals, palettes and backgrounds, and fails on any error log | `Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log` |
| Editor run with a real microphone | **Not run** | Press Play in the editor and check that the HUD shows "Microphone" after you allow access |
| Android build (Quest) | **Pass** (2026-11-30): development APK `Builds/Quest/XRMusicViz.apk` (~65 MB). OpenXR + Meta Quest Support + Touch profiles enabled by ProjectSetup. Needs Unity Hub running for licensing, Android SDK licenses accepted, and the VR activity merge in `Assets/Plugins/Android/AndroidManifest.xml` | `Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.QuestBuild.BuildFromBatch -buildOutput Builds/Quest/XRMusicViz.apk -logFile Logs/quest-build.log -quit` |
| Install and launch on Quest 3 | **Pass after theme fix** (2026-11-30): first APK crashed with `IllegalStateException: You need to use a Theme.AppCompat theme` on `UnityPlayerGameActivity`. Fixed by merging `android:theme="@style/BaseUnityGameActivityTheme"`. Redeployed APK cold-starts focused/idle with no crash on `2G0YC1ZF8G02NG`. Put the headset on to confirm Immersive mode and mic | `metavr -d <serial> app install Builds/Quest/XRMusicViz.apk` then `metavr -d <serial> app launch com.mrhegemon.xrmusicviz --cold-start --wait-for-idle --verify` |
| Meta XR Simulator (macOS) | **Pass** when OpenXR runtime is active and `openxr_loader.dylib` is in the app bundle (`SimulatorBuild` copies it post-build). Standalone OpenXR; player at `Builds/Simulator/XRMusicViz.app`. Frontend port 33794. Docs: [Unity XR Simulator getting started](https://developers.meta.com/vr/documentation/unity/xrsim-getting-started/) | `metavr xrsim runtime activate` or simulator UI toggle → `metavr xrsim app ensure-running` → build/open player → `metavr xrsim runtime status` |
| Android XR Emulator (Studio) | **APK installs; OpenXR session not supported.** `XR_Glasses` AVD is present. Unity OpenXR Android XR APK builds via `AndroidXrBuild`; Google/Unity: emulator does not support OpenXR/Unity XR sessions. Need a physical Android XR device | `Unity … -executeMethod XrMusicViz.EditorTools.AndroidXrBuild.BuildFromBatch` → `Builds/AndroidXR/XRMusicViz.apk` |
| Android AR (ARCore) | **APK built** (2026-11-30): `Builds/AndroidAR/XRMusicViz.apk`. AR Foundation + ARCore 6.6.2; `AndroidArBuild` switches Android loader to ARCore. Installed on `XR_Glasses` AVD and Unity engine started; phone AVD (`Medium_Phone_API_36.1`) needs wipe/space for a clean install. Real AR: [Google AR Emulator](https://developers.google.com/ar/develop/c/emulator) or Pixel/Galaxy | `Unity … -executeMethod XrMusicViz.EditorTools.AndroidArBuild.BuildFromBatch` |
| iOS (ARKit) | **Simulator build + launch** (2026-11-30): iOS module installed; ARKit loader configured; `Builds/iOSSimulator` + ARM64 Simulator `.app` runs on iPhone 17 Pro Simulator. AR camera not available in Simulator (Flat). Device IPA/Xcode next on connected iPhone with team `68U45V853Y` | `Unity … -executeMethod XrMusicViz.EditorTools.IosBuild.BuildFromBatch -simulator 1` then `xcodebuild` / `simctl` |
| visionOS (windowed) | **Simulator run** (2026-11-30): visionOS module installed; `Builds/visionOS` + Simulator app shows Flat + Radial Bars. Immersive/PolySpatial blocked on Unity Personal (needs Pro). RoomPlan Swift excluded for visionOS | `Unity … -executeMethod XrMusicViz.EditorTools.VisionOsBuild.BuildFromBatch` |
| Run on iPhone or Android phone (hardware) | **Partial** — Quest 3 yes; physical iPhone/Android phone AR not confirmed this pass | Device build + install |

Unity editor used for M0: **6000.3.14f1**. The package versions in `Packages/manifest.json` resolve for that editor. Some AR packages were deliberately left out until Phase 1 (see §5).

---

## 2. Verify on device (checklist)

Things that are plausible from the documentation but not yet confirmed on hardware.

**Microphone / future loopback plumbing**
- [ ] `android.permission.RECORD_AUDIO` and `MODIFY_AUDIO_SETTINGS` appear in the merged Android manifest after a Gradle export. Plugin manifest: `Assets/Plugins/Android/AndroidManifest.xml`.
- [ ] iOS / visionOS Info.plist contain `NSMicrophoneUsageDescription` (and camera string for AR). Post-process: `ApplePlatformCapabilities`.
- [ ] macOS simulator app Info.plist has the mic usage string; `Contents/XRMusicViz.entitlements` includes `com.apple.security.device.audio-input`.
- [ ] `MicrophoneInput.PermissionGranted` flips to true after the system prompt, and the app switches from the demo signal to the microphone without a restart (`_micPending`).
- [ ] The microphone's reported sample rate (`clip.frequency`) is used by the analyzer. Check whether 48 kHz is granted on Quest 3 and the test phones.
- [ ] Measured audio-to-visual latency on Quest 3 (clap test in PLAN §12).
- [ ] When the loopback stream lands: MediaProjection consent on Android 10+ phones; do **not** add unused `FOREGROUND_SERVICE_MEDIA_PROJECTION` until a real FGS exists.

**XR**
- [ ] `XrModeDetector.Detect()` returns `Immersive` on Quest 3 once XR Plug-in Management is set up. It should not return `Flat`.
- [ ] Right A, right B, left X and left Y work as mapped in PLAN §9. Buttons are read through the XR input API (`InputDevices` with `CommonUsages.primaryButton` and `secondaryButton`, wrapped in `XrButton`). The Input System's base `XRController` type has no button controls, so this path avoids vendor layouts. Confirm on Quest 3 that each press produces exactly one action.
- [ ] Placement: the visualizer appears in front of the viewer at head height after the 1.5 s settling window. Confirm with recentre (R or right B) on Quest.
- [ ] Background dome renders inside-out, not inverted (the negative scale trick). Confirm on Quest and in the editor's Game view.

**Rendering**
- [ ] Radial Bars: 48 draw calls, frame time on Quest 3 with the demo signal.
- [ ] Spectrogram Panel: texture updates at 30 rows/s. Check the cost of `SetPixels32` plus `Apply` on Quest 3 and whether `Apply(false)` is enough.
- [ ] Colours look right on the device colour profile. The project uses Linear colour space (set in the setup script).

**Phones (later)**
- [ ] Touch tap cycles visuals (already in code). Confirm no accidental double triggers.
- [ ] `Screen.sleepTimeout` stays off for the whole session.

---

## 3. XR setup and Quest deploy

XR Plug-in Management for Android is now generated by **XR Music Viz > Apply Project Setup** (also `ProjectSetup.ApplyFromBatch` / `QuestBuild.BuildFromBatch`). That creates `Assets/XR/XRGeneralSettingsPerBuildTarget.asset`, assigns the OpenXR loader, and enables Meta Quest Support plus Oculus Touch and Meta Quest Touch Plus profiles. Sources: Meta docs [XR Plugin Management for Meta VR](https://developers.meta.com/horizon/documentation/unity/unity-xr-plugin/) (updated 2026-10-07) and Unity OpenXR Meta Quest Support.

1. **Install the platform modules** in Unity Hub for editor 6000.3.14f1: Android Build Support (SDK/NDK), and iOS Build Support when needed.
2. **Accept Android SDK licenses** on the Unity-bundled SDK if Gradle fails with license errors (`sdkmanager --licenses` and install `platforms;android-32`).
3. Keep **Unity Hub running** for batch builds so the licensing client is available.
4. Run **XR Music Viz > Apply Project Setup**, or build with **XR Music Viz > Build Quest APK** / `QuestBuild.BuildFromBatch`.
5. Deploy: `metavr -d <serial> app install Builds/Quest/XRMusicViz.apk` then `metavr -d <serial> app launch com.mrhegemon.xrmusicviz`.
6. **iOS:** the team is set from `ProjectSetup.cs` on every build (see [BUILDING.md](BUILDING.md)). Build the Xcode project and run it from Xcode.

---

## 4. Backlog

Grouped by area. Items marked **(M1)** etc. match PLAN §14.

**Visuals**
- V03 Synthwave Terrain (M1): Job System vertex updates. Keep the mesh at 64×64 on Quest, with a quality tier for phones.
- V04 Beat Tunnel (M1): object pool for rings, so beats do not allocate.
- V05 Waveform Ribbon (M1): expose a waveform buffer from the analyzer first (`AudioFeatures.Waveform`). Keep the feature contract additive.
- V06 Audio Sphere (M1): Burst job for vertex displacement. Compare against the UnityAudioVisualizer approach (Apache-2.0, concept only).
- V07 Bass Monolith (M1): add a flash limiter check (§13 of PLAN) to every visual with strong flashes.
- V08 Chroma Flower (M1): needs the chroma feature. Start with a plain 12-bin pitch-class fold of the bands.
- V09 to V13 (M2): decide per visual whether to use GPU instancing (`Graphics.RenderMeshInstanced`) or compute buffers. Measure first.
- V14 Feedback Trails (M3): render-to-texture feedback. Gate it behind a quality tier. Milkstain (MIT) is the reference; do not copy code.
- Visual **transitions**: crossfade between visuals instead of an instant swap (needs two visuals alive for a moment).
- Visual **parameters** exposed to the user (bar count, smoothing, height), saved per visual.

**Audio**
- Choose the FFT window size per device tier (1024 for latency, 2048 for bass).
- Chroma, tempo estimate and spectral centroid (PLAN §5).
- Source: local file import on iPhone (document picker), Android (document picker), Quest (sideloaded folder browser).
- Source: Android system audio spike (AudioPlaybackCapture). Document the consent screen and the opt-out case.
- Source: network stream (M3). Needs a licence review for each stream.
- Calibration routine: clap test that stores a latency offset per device.
- Hot-plug: react when the microphone list changes (USB audio, Bluetooth headset).

**Look**
- In-headset palette editor (M2) with undo.
- Palette import and export as JSON (M3).
- Per-visual colour overrides.
- Colour-vision check tool for custom palettes (contrast and separation on the dark background).

**XR UX**
- World-space control panel (M1, decision D9 in PLAN §15).
- Hand tracking pinch (M2).
- Passthrough toggle with a visible exit control (M2).
- Seated and standing reference modes.
- Comfort options: vignette on movement, reduced motion, fixed placement.
- Voice commands are a parking-lot idea only.

**Performance and tooling**
- A `BuildScripts` editor class with `BuildAndroid` and `BuildIOS` entry points for CI (batch mode).
- Profiling scene with a frame-time overlay and allocation counter.
- PlayMode smoke test that runs every visual for 600 frames (PLAN §12).
- Cache `Microphone.devices` (it allocates each call). Check once per second instead of every frame.
- Replace `Texture2D` reallocation on visual switch with a pool, if profiling shows it matters.

**Content and licensing**
- App code is PolyForm Noncommercial 1.0.0. The text is [LICENSE](../LICENSE). Sample tracks were not relicensed. A 2026-12-03 request to ship them as CC0 was not applied; the tags inside the files say otherwise. See [LICENSING.md](LICENSING.md). Only the rights holder can license a track.
- The repository is private (owner decision, 2026-11-26; PLAN D10).
- Keep the CristianQiu music and font licences separate from our code. We do not ship their assets.

**Docs**
- A screenshot or short clip for each visual, captured on Quest 3 and on a phone.
- A troubleshooting section for permission problems and XR loader detection.

---

## 5. Deliberately left out of M0

- **AR Foundation, ARKit and ARCore packages.** Added after M0 for multi-platform builds (`6.6.2`). Runtime still only *detects* Augmented mode by loader name; plane/tap placement is not implemented yet.
- **Quest passthrough.** Not implemented. The Meta OpenXR package provides passthrough through its OpenXR features. Confirm the exact feature name in the installed package before writing code, because we have not checked it.
- **URP.** Not used yet. The owner approved moving to URP at M1 if the effects need it (PLAN D3). Check the URP package version for Unity 6000.3 in the registry at that point.
- **Store icon.** [store/icon-1024.png](store/icon-1024.png) is the 1024×1024 listing logo. Player icon slots are assigned from `Assets/XrMusicViz/Icon` by **Apply App Icons**. Splash images are not in this tree.
- **Music.** Seven sample tracks are in the project for editor and development builds and are assigned on `Main.unity`. A store or release player build leaves them out. Tags are in [LICENSING.md](LICENSING.md). The M0 note that no tracks were bundled is stale.
- **Analytics.** None, by design.

---

## 6. Known limitations and rough edges

- `SpectrumAnalyzer` uses one global auto gain. A very loud sound makes quiet sections look quieter for about a second until the ceiling decays. This is by design, but may need a faster release for DJ-style material.
- Beat detection uses bass energy only. It will miss beats that are not kick-led (for example some hip-hop hi-hats or ambient pads). Add a flux-based detector as a second opinion in M1.
- `ClipWindowReader` allocates when the read window wraps around the end of a clip, and the allocation size changes. This happens about once a second for a microphone ring and only for a few frames. Fine for now. Fix with a fixed-size ring copy if profiling flags it.
- The Spectrogram Panel's texture is uploaded every time a row is pushed (30 per second). Upload cost is small at 48 × 64 pixels, but measure it.
- Radial Bars creates 48 cube GameObjects. That is 48 draw calls. Fine on Quest 3 for one visual; instancing is planned in M2.
- Visual switching destroys and rebuilds objects. There is a short allocation spike on each switch. Acceptable for now.
- The on-screen HUD (`OnGUI`) is not drawn in an Immersive session with an active XR device. The world-space HUD is the UI there.
- The demo signal is deterministic and synthetic. It is a good test source, not a musical one.
- `PlayerSettings` are set by the setup menu. If you change them by hand, rerunning the setup will overwrite them.
- Batch runs print `Native extension for Android target not found`. Treat it as unexplained until an Android build has been run and checked.
- XR Plug-in Management has no General Settings asset yet, so builds run in Flat mode until §3 is done. The OpenXR loader asset exists, and no OpenXR feature is enabled by default.
- Batch test runs: adding `-quit` to `-runTests` made Unity exit before the test runner started, and no results were written. Setup runs need `-quit` (they use `-executeMethod`), but test runs must not have it.

---

## 7. Parking lot (ideas, no commitment)

- **OSC or MIDI control** of visuals and palettes, for live use with a controller app.
- **Sync to a DAW** by timecode or MIDI clock instead of audio analysis.
- **Mirror to a phone or tablet** while the headset runs, so a second person can change visuals.
- **Shared spectator view** streamed from the headset.
- **Mood presets** generated from loudness and tempo over a session.
- **Lighting output** (DMX or smart lights) driven by the same features.
- **Accessibility mode** that maps music to haptic patterns on the controllers.

---

## 8. Code conventions and where things live

- `Assets/XrMusicViz/Core`: engine-free DSP. Keep it that way; tests run without the engine.
- `Assets/XrMusicViz/Runtime/Audio`: sources. Each implements `IAudioInput`.
- `Assets/XrMusicViz/Runtime/Visuals`: visuals. Each derives from `VisualBase`. Build objects under the root, and release any textures or materials in `OnTeardown`.
- `Assets/XrMusicViz/Runtime/Look`: palettes and backgrounds.
- `Assets/XrMusicViz/Runtime/App`: the scene entry point and XR mode detection.
- `Assets/XrMusicViz/Editor`: one-time setup. Keep it idempotent.
- `Assets/XrMusicViz/Tests/EditMode`: tests. Add a test with every DSP change.
- No per-frame allocations in `Tick` or `Update`. Pre-allocate in `Build` or `Start`.
- Keep the feature contract (`AudioFeatures`) additive.
- Do not commit `Library/`, `Temp/`, `Logs/`, `UserSettings/` or build outputs. The `.gitignore` covers them.
- Commit `Packages/packages-lock.json` so package versions are reproducible.
