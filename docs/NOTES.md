# Notes for expansion

Working notes for whoever picks this up next. Plan decisions live in [PLAN.md](PLAN.md). Reference reviews live in [REFERENCES.md](REFERENCES.md). This file holds the backlog, the list of things we have not verified on hardware, and known limitations.

---

## 1. Build and verification status (M0)

| Check | Result | How to reproduce |
|---|---|---|
| Unity batch compile and setup | **Pass**: 0 compile errors, setup applied, exit 0 | `Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.ProjectSetup.ApplyFromBatch -quit -logFile setup.log` |
| EditMode tests | **Pass**: 13 of 13 | `Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile tests.log` |
| PlayMode smoke test | **Pass**: 1 of 1. Runs the real app on the demo signal, cycles visuals, palettes and backgrounds, and fails on any error log | `Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log` |
| Editor run with a real microphone | **Not run** | Press Play in the editor and check that the HUD shows "Microphone" after you allow access |
| Android build (Quest or phone) | **Not run** | Needs the Android build modules and an XR setup (see §3) |
| iOS build | **Not run** | Needs iOS Build Support. Only `AndroidPlayer` was installed on the machine where M0 was built |
| Run on Quest 3 | **Not run** | |
| Run on iPhone or Android phone | **Not run** | |

Unity editor used for M0: **6000.3.14f1**. The package versions in `Packages/manifest.json` resolve for that editor. Some AR packages were deliberately left out until Phase 1 (see §5).

---

## 2. Verify on device (checklist)

Things that are plausible from the documentation but not yet confirmed on hardware.

**Microphone**
- [ ] `android.permission.RECORD_AUDIO` appears in the merged Android manifest after a Gradle export. The plugin manifest lives in `Assets/Plugins/Android/AndroidManifest.xml`.
- [ ] `MicrophoneInput.PermissionGranted` flips to true after the system prompt, and the app switches from the demo signal to the microphone without a restart (`_micPending`).
- [ ] The microphone's reported sample rate (`clip.frequency`) is used by the analyzer. Check whether 48 kHz is granted on Quest 3 and the test phones.
- [ ] Measured audio-to-visual latency on Quest 3 (clap test in PLAN §12).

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

## 3. XR setup steps (manual, one time)

The repository does not yet contain generated XR Plug-in Management assets. Set these up in the editor once. Automating them with the XR Management editor API is a candidate for the backlog, but we have not verified that API.

1. **Install the platform modules** in Unity Hub for editor 6000.3.14f1: Android Build Support (includes the SDK and NDK tools Unity needs), and iOS Build Support for iPhone builds.
2. **Project Settings → XR Plug-in Management:**
   - Android tab: check **OpenXR**. Under the OpenXR settings, add the **Meta Quest** feature group and enable the Meta Quest feature in the list.
   - iOS tab: leave Apple ARKit unchecked for now (AR packages come in Phase 1).
3. **Project Settings → Player → Other Settings → Active Input Handling:** set to **Input System Package (New)** (or Both). The repository already sets this (`activeInputHandler: 1`), so confirm it stays set after you open the project.
4. **Build Profiles:** create one Android profile for Quest (Android, OpenXR on) and one for phones later (Android, ARCore on, Phase 1).
5. **Quest developer setup:** enable developer mode in the Meta Horizon app, connect with USB, and use **Build And Run**.
6. **iOS:** set your development team in Signing, then build the Xcode project and run from Xcode.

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
- Demo music is licensed under PolyForm Noncommercial 1.0.0 (owner decision, 2026-11-26). Put the licence text beside each bundled track and record the source and author in [LICENSING.md](LICENSING.md). Only the rights holder can license a track, so keep proof of rights.
- The project code licence is still open. Decide it before the first public release. The repository is private (owner decision, 2026-11-26; PLAN D10).
- Keep the CristianQiu music and font licences separate from our code. We do not ship their assets.

**Docs**
- A screenshot or short clip for each visual, captured on Quest 3 and on a phone.
- A troubleshooting section for permission problems and XR loader detection.

---

## 5. Deliberately left out of M0

- **AR Foundation, ARKit and ARCore packages.** Not in the manifest yet. The code detects Augmented mode by loader name (`ARKitLoader`, `ARCoreLoader`) so it compiles without them. Add the packages in the Phase 1 change, along with the AR setup code and tap placement.
- **Quest passthrough.** Not implemented. The Meta OpenXR package provides passthrough through its OpenXR features. Confirm the exact feature name in the installed package before writing code, because we have not checked it.
- **URP.** Not used yet. The owner approved moving to URP at M1 if the effects need it (PLAN D3). Check the URP package version for Unity 6000.3 in the registry at that point.
- **Store assets** (icons, splash, screenshots). Not created.
- **Music.** No tracks are bundled. Demo clips are assigned in the Inspector.
- **Analytics.** None, by design.

---

## 6. Known limitations and rough edges

- `SpectrumAnalyzer` uses one global auto gain. A very loud sound makes quiet sections look quieter for about a second until the ceiling decays. This is by design, but may need a faster release for DJ-style material.
- Beat detection uses bass energy only. It will miss beats that are not kick-led (for example some hip-hop hi-hats or ambient pads). Add a flux-based detector as a second opinion in M1.
- `ClipWindowReader` allocates when the read window wraps around the end of a clip, and the allocation size changes. This happens about once a second for a microphone ring and only for a few frames. Fine for now. Fix with a fixed-size ring copy if profiling flags it.
- The Spectrogram Panel's texture is uploaded every time a row is pushed (30 per second). Upload cost is small at 48 × 64 pixels, but measure it.
- Radial Bars creates 48 cube GameObjects. That is 48 draw calls. Fine on Quest 3 for one visual; instancing is planned in M2.
- Visual switching destroys and rebuilds objects. There is a short allocation spike on each switch. Acceptable for now.
- The HUD (`OnGUI`) only shows on the desktop Game view. In the headset you cannot read it yet.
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
