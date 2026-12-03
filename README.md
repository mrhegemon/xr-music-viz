# XR Music Viz

A 3D music visualization suite for XR that reacts to live audio. Targets Meta Quest 3, iPhone and Android phones, with a flat fallback everywhere.

**Status: Phase 0 scaffold (M0) with a first Quest 3 deploy.** Runs in the editor with the microphone or a demo signal. Two visualizations, six palettes and two backgrounds are in place. OpenXR + Meta Quest Support are configured for Android; a development APK has been built and launched on a Quest 3. AR placement and Quest passthrough are planned, not built. The full plan is in [docs/PLAN.md](docs/PLAN.md).

---

## What works today

- **Audio sources:** live microphone (read directly from the capture buffer, no playback involved), a deterministic demo signal, **Loopback / system audio** (YouTube/Spotify/browser where the OS allows), and looped audio clips you assign in the Inspector.
- **Analysis:** Hann-windowed FFT (2048), 48 log-spaced bands from 40 Hz to 16 kHz, smoothing with attack and release, auto gain, loudness, RMS, onset strength, bass/mid/treble, spectral centroid, waveform buffer, and bass/mid/treble beat detectors with a decaying pulse.
- **Visualizations:** Overhead chandelier set (crown/multi-ring/terrain/waveforms/particles/parity visuals) plus legacy Radial Bars and Spectrogram Panel. See Project store `docs/visualizer-parity.md`.
- **Look:** six palettes (Synthwave, Ocean, Ember, Aurora, Okabe-Ito colour-blind-safe, Mono). Backgrounds: Solid, Gradient dome, Synthwave sun/horizon, Passthrough.
- **Input:** keyboard in the editor, tap on phones, and Quest controllers (table below).
- **XR modes:** Flat, Immersive (OpenXR loader active) and Augmented (ARKit or ARCore loader; detection only).

## Controls

| Action | Keyboard | Touch | Quest controllers |
|---|---|---|---|
| Next audio source (Mic / Demo / **Loopback** / clips) | `S` | | Right primary (A) |
| Next visualization | `V` | Tap | Right secondary (B) |
| Next palette | `P` | | Left primary (X) |
| Toggle background | `B` | | Left secondary (Y) |
| Recentre the visualizer | `R` | | Planned |

The visualizer is placed 2.5 m in front of the viewer after startup. Recentre if you move.

## Requirements

- **Device targets:** Meta Quest 3; iPhone 12 or later on iOS 15 or later; Pixel 7 or later and Galaxy S22 or later for AR (AR is planned).

- **Unity 6000.3.14f1** (Unity 6.3). Use the same minor version so the packages in `Packages/manifest.json` resolve as tested.
- **Android Build Support** for Quest and Android builds. **iOS Build Support** for iPhone builds (install both from Unity Hub).
- For Quest: a Meta developer account with developer mode enabled on the headset.

## Getting started

1. Open the project folder in Unity Hub with Unity 6000.3.14f1. Packages import on first open.
2. Open `Assets/Scenes/Main.unity` and press Play. The demo signal plays until microphone access is granted.
3. Use the keys in the table above.
4. To recreate the scene, materials and player settings from scratch, run **XR Music Viz > Apply Project Setup** from the menu. It is safe to run again.
5. For Quest: run **XR Music Viz > Apply Project Setup**, then **XR Music Viz > Build Quest APK** (or `QuestBuild.BuildFromBatch`). Install with `metavr app install Builds/Quest/XRMusicViz.apk`. Other targets: **Build Android AR APK**, **Build Android XR APK**, **Build iOS…**, **Build visionOS…**. Details in [docs/NOTES.md](docs/NOTES.md).

## Tests

The EditMode tests cover the FFT, the analyzer, the beat detector and the audio readers. The PlayMode smoke test runs the real app on the demo signal. Run them headless from the repository root:

```bash
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile tests.log
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log
```

Results are written to the XML files. Do not add `-quit` to test runs: it exits before the test runner starts. The latest recorded results are in [docs/NOTES.md §1](docs/NOTES.md).

## Repository layout

```
Assets/
  XrMusicViz/
    Core/              engine-free DSP: FFT, analyzer, beat detector, features
    Runtime/
      Audio/           IAudioInput: microphone, demo signal, loopback, audio clip
      Visuals/         VisualBase and the visualizations
      Look/            palettes and backgrounds
      App/             MusicVizApp (entry point) and XR mode detection
    Editor/            one-time project setup (player settings, scene, materials)
    Tests/EditMode/    DSP and audio-reader tests
  Plugins/Android/     RECORD_AUDIO permission for Quest and Android
  Scenes/              Main.unity
docs/
  PLAN.md              the detailed plan: platforms, visuals, colour, XR UX, milestones
  REFERENCES.md        review of the reference projects and their licences
  NOTES.md             expansion backlog, device verification checklist, limitations
Packages/manifest.json the packages this project uses
```

## Loopback / system audio

Drive visuals from music playing in **YouTube, Spotify, or a browser** (or any other app) when the platform allows system capture. Press **`[S]`** until **Source: Loopback**. Details, platform limits, and setup: [docs/LOOPBACK.md](docs/LOOPBACK.md).

| Platform | Path |
|---|---|
| Android 10+ | MediaProjection consent + `AudioPlaybackCapture` (apps may opt out) |
| Quest | Same Android path, best-effort (opt-outs / headset limits common) |
| macOS | BlackHole / Multi-Output virtual device (ScreenCaptureKit guidance in the doc) |
| iOS / visionOS | Not available for third-party apps — use Mic, Demo, or clips |

![Loopback capturing HUD](docs/loopback-audio/hud-loopback-capturing.svg)

![Source cycle including Loopback](docs/loopback-audio/source-cycle.svg)

![Platform matrix](docs/loopback-audio/platform-matrix.svg)

![Permission and device-missing states](docs/loopback-audio/hud-loopback-permission.svg)

## Privacy

Microphone and loopback audio are analysed on the device. They are not recorded, stored or uploaded. The app asks for microphone access on Android and Quest and states the same purpose in the iOS usage string. Android / Quest loopback uses the system MediaProjection disclosure.

## Credits and references

The approach was informed by public projects, listed with their licences in [docs/REFERENCES.md](docs/REFERENCES.md). No code is copied from them.

## Licence

The repository is private and should not be redistributed. Demo music, when added, is licensed under PolyForm Noncommercial 1.0.0. The code licence has not been chosen yet. See [docs/LICENSING.md](docs/LICENSING.md).
