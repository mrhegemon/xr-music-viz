# XR Music Viz

A 3D music visualization suite for XR that reacts to live audio. Overhead chandelier visuals in AR passthrough and VR, with a flat fallback everywhere.

**Targets:** Meta Quest 3 · Android AR (ARCore) · Android XR · iOS AR (ARKit) · visionOS (windowed) · macOS Meta XR Simulator.

![Platform coverage matrix](docs/media/platform-matrix.svg)

---

## Platform matrix

| Platform | Menu / batch | XR | Mic + future loopback plumbing | Status |
|---|---|---|---|---|
| **Quest 3** | Build Quest APK | OpenXR + Meta | `RECORD_AUDIO`, `MODIFY_AUDIO_SETTINGS` | APK built · ran on hardware |
| **Android AR** | Build Android AR APK | ARCore | mic + camera | APK built · ran on XR_Glasses AVD |
| **Android XR** | Build Android XR APK | OpenXR + Android XR | same Android mic perms | APK installs · need physical HMD (emulator has no Unity OpenXR) |
| **iOS AR** | Build iOS… / Simulator | ARKit | `NSMicrophoneUsageDescription` + Privacy Manifest | Simulator launch OK · device AR next |
| **visionOS** | Build visionOS… | Windowed player | same Apple usage strings | Simulator Flat OK · PolySpatial needs Unity Pro |
| **macOS simulator** | Build macOS Simulator Player | Standalone OpenXR + Meta | mic usage string + `audio-input` entitlements | Meta XR Simulator OK |

Full verification notes: [docs/NOTES.md](docs/NOTES.md). Project-store review package: `docs/all-devices-readme.md` · `media/asap-devices/` (Cursor Project store, not this git tree).

### Screenshots

| Quest 3 | visionOS Simulator | iOS Simulator |
|---|---|---|
| ![Quest 3 running](docs/media/quest-3-running.png) | ![visionOS Simulator](docs/media/visionos-simulator-running.png) | ![iOS Simulator home](docs/media/ios-simulator-home.png) |

| Android AR (AVD) | Android XR Flat (AVD) | VR chandelier |
|---|---|---|
| ![Android AR](docs/media/android-ar-running.png) | ![Android XR Flat](docs/media/android-xr-flat-running.png) | ![VR room Crown Bars](docs/media/viz-vr-room.png) |

| Crown Bars | Multi-ring spectrum | Radial Bars |
|---|---|---|
| ![Crown Bars](docs/media/viz-crown-bars.png) | ![Multi-ring](docs/media/viz-multi-ring.png) | ![Radial Bars](docs/media/viz-radial-bars.png) |

---

## What works today

- **Audio sources:** live microphone (capture buffer, no playback), deterministic demo signal, looped Inspector / StreamingAssets clips. System / loopback capture is plumbed for permissions and documented by the audio stream (see sibling docs below).
- **Analysis:** Hann-windowed FFT (2048), 48 log-spaced bands, smoothing, auto gain, loudness, RMS, onset, bass/mid/treble, spectral centroid, waveform buffer, multi-band beat detectors.
- **Visualizations:** Overhead chandelier set (crown / multi-ring / terrain / waveforms / particles / parity visuals / richer FX) plus legacy Radial Bars and Spectrogram Panel.
- **Look:** six palettes (Synthwave, Ocean, Ember, Aurora, Okabe-Ito, Mono). Backgrounds: Solid, Gradient dome, Synthwave sun/horizon, Passthrough.
- **Input:** keyboard in the editor, tap on phones, Quest controllers (table below).
- **XR modes:** Flat, Immersive (OpenXR), Augmented (ARKit / ARCore detection).

## Controls

| Action | Keyboard | Touch | Quest controllers |
|---|---|---|---|
| Next audio source | `S` | | Right primary (A) |
| Next visualization | `V` | Tap | Right secondary (B) |
| Next palette | `P` | | Left primary (X) |
| Toggle background | `B` | | Left secondary (Y) |
| Recentre the visualizer | `R` | | Planned |

The visualizer is placed 2.5 m in front of the viewer after startup (chandeliers sit overhead). Recentre if you move.

## Requirements

- **Device targets:** Meta Quest 3; iPhone 12+ on iOS 15+; Pixel 7+ / Galaxy S22+ for phone AR; Android XR headset for true Android XR; Apple Vision Pro Simulator for visionOS windowed; macOS host for Meta XR Simulator.
- **Unity 6000.3.14f1** (Unity 6.3) — match this minor so `Packages/manifest.json` resolves as tested.
- **Unity Hub modules:** Android Build Support (Quest + Android), iOS, visionOS. macOS Standalone for the simulator player.
- Quest: Meta developer account + developer mode on the headset.

## How to run

1. Open the project in Unity Hub with **6000.3.14f1**. Packages import on first open.
2. Open `Assets/Scenes/Main.unity` and press **Play**. Demo signal runs until microphone access is granted.
3. Use the keys in the table above.
4. Recreate player settings / scene / materials: **XR Music Viz > Apply Project Setup** (safe to re-run). Apple mic/camera strings + macOS entitlements: **XR Music Viz > Apply Apple Platform Capabilities**.
5. Build targets (each switches the right XR profile):

| Target | Menu | Output |
|---|---|---|
| Quest 3 | Build Quest APK | `Builds/Quest/XRMusicViz.apk` |
| Android AR | Build Android AR APK | `Builds/AndroidAR/XRMusicViz.apk` |
| Android XR | Build Android XR APK | `Builds/AndroidXR/XRMusicViz.apk` |
| iOS | Build iOS Xcode Project / Simulator | `Builds/iOS` or `Builds/iOSSimulator` |
| visionOS | Build visionOS Xcode Project | `Builds/visionOS` |
| macOS / Meta XR Sim | Build macOS Simulator Player | `Builds/Simulator/XRMusicViz.app` |

Install Quest with `metavr app install Builds/Quest/XRMusicViz.apk`. Batch `-executeMethod` names live in [docs/NOTES.md](docs/NOTES.md).

## Tests

EditMode covers FFT, analyzer, beat detector, audio readers. PlayMode smoke runs the real app on the demo signal.

```bash
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile tests.log
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log
```

Do not add `-quit` to test runs: it exits before the test runner starts. Latest recorded results: [docs/NOTES.md §1](docs/NOTES.md).

## Repository layout

```
Assets/
  XrMusicViz/
    Core/              engine-free DSP
    Runtime/
      Audio/           IAudioInput: microphone, demo, clips (+ loopback when merged)
      Visuals/         chandelier + legacy visualizations
      Look/            palettes and backgrounds
      App/             MusicVizApp, XR mode detection
    Editor/            ProjectSetup, per-platform builds, Apple capabilities
    Tests/
  Plugins/
    Android/           RECORD_AUDIO + MODIFY_AUDIO_SETTINGS (+ Quest VR activity merge)
    iOS/               PrivacyInfo.xcprivacy
    OSX/               mic Info.plist strings + audio-input entitlements
  Scenes/Main.unity
docs/
  PLAN.md  REFERENCES.md  NOTES.md  LICENSING.md
  media/                 README screenshots (mirrors Project store asap-devices)
```

## Related docs (Project store)

In the Music Viz XR Cursor Project store (not committed here):

- All-device package — `docs/all-devices-readme.md` · `media/asap-devices/`
- Loopback / system audio — `docs/loopback-audio.md` · `media/asap-audio/`
- Viz FX upgrade — `docs/viz-fx-upgrade.md` · `media/asap-viz/`
- Hands UX — pending
- Also: `docs/visualizer-parity.md`, `docs/chandelier-visualizers.md`, `docs/multi-platform-status.md`

## Privacy

Microphone (and system audio when the user allows capture) is analysed **on the device**. It is not recorded, stored, or uploaded. Android / Quest declare `RECORD_AUDIO`; iOS / visionOS / macOS ship microphone usage strings; iOS includes a Privacy Manifest with tracking off.

## Credits and references

Informed by public projects listed in [docs/REFERENCES.md](docs/REFERENCES.md). No code is copied from them.

## Licence

The repository is private and should not be redistributed. Demo music is licensed under PolyForm Noncommercial 1.0.0. The code licence has not been chosen yet. See [docs/LICENSING.md](docs/LICENSING.md).
