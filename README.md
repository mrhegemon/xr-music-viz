# XR Music Viz

A 3D music visualization suite for XR that reacts to live audio. Overhead chandelier visuals in AR passthrough and VR, with a flat fallback everywhere.

**Targets:** Meta Quest 3 · Android AR (ARCore) · Android XR · iOS AR (ARKit) · visionOS (windowed) · macOS Meta XR Simulator.

![Platform coverage matrix](docs/media/platform-matrix.svg)

---

## Platform matrix

| Platform | Menu / batch | XR | Mic + Loopback | Status |
|---|---|---|---|---|
| **Quest 3** | Build Quest APK | OpenXR + Meta | mic + best-effort AudioPlaybackCapture | APK built · ran on hardware |
| **Android AR** | Build Android AR APK | ARCore | mic + MediaProjection loopback (API 29+) | APK built · ran on XR_Glasses AVD |
| **Android XR** | Build Android XR APK | OpenXR + Android XR | same Android mic/loopback perms | APK installs · need physical HMD (emulator has no Unity OpenXR) |
| **iOS AR** | Build iOS… / Simulator | ARKit | mic only (no 3P system audio) | Simulator launch OK · device AR next |
| **visionOS** | Build visionOS… | Windowed player | mic only (no 3P system audio) | Simulator Flat OK · PolySpatial needs Unity Pro |
| **macOS simulator** | Build macOS Simulator Player | Standalone OpenXR + Meta | mic + BlackHole/Multi-Output loopback | Meta XR Simulator OK |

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

- **Audio sources:** live microphone (capture buffer, no playback), deterministic demo signal, **Loopback / system audio** (YouTube/Spotify/browser where the OS allows), and looped Inspector / StreamingAssets clips.
- **Analysis:** Hann-windowed FFT (2048), 48 log-spaced bands from 40 Hz to 16 kHz, smoothing with attack and release, auto gain, loudness, RMS, onset strength, bass/mid/treble, spectral centroid, waveform buffer, and bass/mid/treble beat detectors with a decaying pulse.
- **Visualizations:** Overhead chandelier set with rich FX (particles, bloom proxies, trails, stem/band layers) plus legacy Radial Bars and Spectrogram Panel. See [Visualizations](#visualizations) below and Project store `docs/viz-fx-upgrade.md`.
- **Look:** six palettes (Synthwave, Ocean, Ember, Aurora, Okabe-Ito colour-blind-safe, Mono). Backgrounds: Solid, Gradient dome, Synthwave sun/horizon, Passthrough.
- **Input:** **hands-first** (XR Hands poke HUD + pinch grab/scale), Quest controllers A/B/X/Y as fallback, keyboard in the editor, tap on phones.
- **World-space HUD:** in-headset status + poke buttons (Source / Visual / Palette / Look / Recenter / Pin). Desktop `OnGUI` is a mirror only.
- **XR modes:** Flat, Immersive (OpenXR loader active) and Augmented (ARKit or ARCore loader; detection only).

## Visualizations

Overhead chandeliers hang above the head (AR passthrough or VR void). Cycle with **[V]** / tap / right B. Palettes **[P]**, sources **[S]** are unchanged.

| Cluster | Modes |
|---|---|
| Spectrum fixtures | Crown Bars, Multi-Ring Spectrum, Pillar Field, Radial Bars |
| Waves / terrain | Ripple Terrain, Dual-Hub Wave Bridge, Circular Wave Halo, Sphere Wave Cage, Synthwave Canopy, Spectrogram Canopy / Panel |
| Particles / bloom / trails | Orbital Particle Orb, Jagged Neon Ribbons, Pulse Starburst, Hard-Cut Burst, **Bloom Nova**, **Particle Cascade Canopy**, **Aurora Ribbon Bloom** |
| Stem / feedback layers | Spiral Ribbons, Tiered Halos, **Stem Band Layers**, **Feedback Trail Vortex** |
| Tónandi organisms | **Filament Meadow**, **Crimson Branch**, **Tendril Quartet**, **Lumen Trail**, **Wire Terrain**, **Neural Veil**, **Tónandi Grove** |

FX helpers live in `VisualUtil` (rich particles with trails, motion trails, additive bloom shells, feedback afterimage buffers). Clears stay black/transparent for passthrough — viz draws only emissive geometry.

### Tónandi creatures

Six organisms appended after the current catalog. Indices 0–21 are unchanged (Filament Meadow is 22, Neural Veil is 27). Same overhead anchor (~1.75 m up, ~0.85 m forward) in AR passthrough, the VR room, and the desktop player. Names show on the world HUD and the on-screen panel. Cycle with **[V]** / tap / right B. They read the existing analyzer only (log bands, beats, waveform, RMS, centroid).

| # | Name | Audio | Hands |
|---|---|---|---|
| 22 | Filament Meadow | Bass sways the blades, mids flutter the tips, treble lifts motes | A nearby pointer parts the blades |
| 23 | Crimson Branch | Mids lengthen limbs, beats pulse the ground ring, treble spins seeds | The nearest limb bends toward the pointer |
| 24 | Tendril Quartet | Four creatures: bass, low-mid, high-mid, treble | The nearest creature reaches toward the pointer |
| 25 | Lumen Trail | RMS thickens the stroke, centroid colours it, beats throw sparks | Hand draws by presence; controller grip or mouse button lays the stroke |
| 26 | Wire Terrain | Spectrum columns lift the triangulated sheet | A push raises a mound; a pinch pulls those wires higher |
| 27 | Neural Veil | Treble extends the inner filaments; bass swells the membrane | A nearby hand draws the membrane toward the pointer |
| 28 | Tónandi Grove | All six at once, room scale | Same pointer, each organism in its own place |

The grove is the scene-sized mode: a meadow about 6.5 m across, a wire sheet about 6.6 m across, a branch and ring a couple of metres tall, and the other organisms spread through that volume. Strands are ribbon meshes, so the whole grove stays under about 70 renderers. That fits the plan ceilings for Quest 3 (150 draws / 200k triangles, 72 Hz floor) and phones (100 draws / 150k triangles), and it fits XREAL Aura (Snapdragon Reality Elite, 1920×1200 per eye, 70° view, up to 120 Hz). Aura is optical see-through with a narrower view, so the content is emissive ribbons you turn and walk through, not a solid wall. The 70° cone does not hold the whole field at once.

The three touch creatures are **Lumen Trail**, **Wire Terrain**, and **Neural Veil**. On desktop the mouse is mapped into the chandelier volume (a level gaze never hits the overhead plane). Hold the left button to pinch or draw. In XR the same path uses the hands pointer, with controllers when hands are not tracked. The chandelier does not spin the camera.

Gallery (sim renders of the shipped geometry — the same positions the ribbons use — not headset captures; Unity 6000.3.14f1 was not available to record the player):

![Tónandi Grove](docs/tonandi/media/tonandi-grove.gif)

| Clip | Still (hand in frame) | Doc |
|---|---|---|
| [Filament Meadow](docs/tonandi/media/filament-meadow.mp4) | ![meadow](docs/tonandi/media/filament-meadow-hand.png) | [creatures](docs/tonandi/creatures.md) |
| [Crimson Branch](docs/tonandi/media/crimson-branch.mp4) | ![branch](docs/tonandi/media/crimson-branch-hand.png) | [creatures](docs/tonandi/creatures.md) |
| [Tendril Quartet](docs/tonandi/media/tendril-quartet.mp4) | ![quartet](docs/tonandi/media/tendril-quartet-hand.png) | [creatures](docs/tonandi/creatures.md) |
| [Lumen Trail](docs/tonandi/media/lumen-trail.mp4) | ![trail](docs/tonandi/media/lumen-trail-hand.png) | [hands](docs/tonandi/hands.md) |
| [Wire Terrain](docs/tonandi/media/wire-terrain.mp4) | ![wire](docs/tonandi/media/wire-terrain-hand.png) | [hands](docs/tonandi/hands.md) |
| [Neural Veil](docs/tonandi/media/neural-veil.mp4) | ![veil](docs/tonandi/media/neural-veil-hand.png) | [hands](docs/tonandi/hands.md) |
| [Tónandi Grove](docs/tonandi/media/tonandi-grove.mp4) | ![grove](docs/tonandi/media/tonandi-grove-hand.png) | [devices](docs/tonandi/devices.md) |

Full write-up, tables, and embedded clips: [docs/tonandi/README.md](docs/tonandi/README.md).

Review stills (concept previews; swap for Editor captures when available):

![Crown Bars FX](docs/asap-viz/crown-bars-fx-preview.jpg)

![Bloom Nova](docs/asap-viz/bloom-nova-preview.jpg)

![Stem Band Layers](docs/asap-viz/stem-band-layers-preview.jpg)

![Feedback Trail Vortex](docs/asap-viz/feedback-trail-vortex-preview.jpg)

![Particle Cascade Canopy](docs/asap-viz/particle-cascade-canopy-preview.jpg)

![Aurora Ribbon Bloom](docs/asap-viz/aurora-ribbon-bloom-preview.jpg)

## Controls

| Action | Hands | Keyboard | Touch | Quest controllers |
|---|---|---|---|---|
| Next audio source (Mic / Demo / **Loopback** / clips) | Poke **Source** | `S` | | Right primary (A) |
| Next visualization | Poke **Visual** | `V` | Tap | Right secondary (B) |
| Next palette | Poke **Palette** | `P` | | Left primary (X) |
| Toggle background | Poke **Look** | `B` | | Left secondary (Y) |
| Recentre the visualizer | Poke **Recenter** | `R` | | Menu button |
| Pin / unpin chandelier | Poke **Pin** | | | |
| Move chandelier | Pinch near stage | | | Grip near stage |
| Scale chandelier | Two-hand pinch | | | Two grips near stage |

Overhead chandeliers sit above and slightly forward after startup. Recentre or grab/pin if you move. Hands UX details: Project store `docs/hands-ux.md` (screenshots in `media/asap-ux/`).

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

EditMode covers FFT, analyzer, beat detector, audio readers, and the six Tónandi creatures (each must move from a fake spectrum and a fake hand point). PlayMode smoke runs the real app on the demo signal. Catalog order is also checked without the engine:

```bash
dotnet run --project tools/EngineFreeChecks
```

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
      Audio/           IAudioInput: microphone, demo, loopback, clips
      Visuals/         chandelier + FX helpers + legacy visualizations
      Look/            palettes and backgrounds
      App/             MusicVizApp, XR mode detection, Hands (HUD / poke / grab)
    Editor/            ProjectSetup, per-platform builds, Apple capabilities, HandsUxCapture
    Tests/
  Plugins/
    Android/           RECORD_AUDIO + MODIFY_AUDIO_SETTINGS (+ Quest VR activity merge)
    iOS/               PrivacyInfo.xcprivacy
    OSX/               mic Info.plist strings + audio-input entitlements
  Scenes/Main.unity
docs/
  PLAN.md  REFERENCES.md  NOTES.md  LICENSING.md
  media/                 platform screenshots (asap-devices mirror)
  asap-viz/              viz FX review stills
```

## Loopback / system audio

Drive visuals from music playing in **YouTube, Spotify, or a browser** (or any other app) when the platform allows system capture. Press **`[S]`** / poke **Source** until **Source: Loopback**. Details, platform limits, and setup: [docs/LOOPBACK.md](docs/LOOPBACK.md).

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

## Related docs (Project store)

In the Music Viz XR Cursor Project store (not committed here):

- All-device package — `docs/all-devices-readme.md` · `media/asap-devices/`
- Loopback / system audio — `docs/loopback-audio.md` · `media/asap-audio/`
- Viz FX upgrade — `docs/viz-fx-upgrade.md` · `media/asap-viz/`
- Hands UX — `docs/hands-ux.md` · `media/asap-ux/` (merged via #7)
- Also: `docs/visualizer-parity.md`, `docs/chandelier-visualizers.md`, `docs/multi-platform-status.md`

## Privacy

Microphone and loopback audio are analysed **on the device**. They are not recorded, stored, or uploaded. Android / Quest declare `RECORD_AUDIO` (+ MediaProjection consent for loopback); iOS / visionOS / macOS ship microphone usage strings; iOS includes a Privacy Manifest with tracking off.

## Credits and references

Informed by public projects listed in [docs/REFERENCES.md](docs/REFERENCES.md). No code is copied from them.

## Licence

The repository is private and should not be redistributed. Demo music is licensed under PolyForm Noncommercial 1.0.0. The code licence has not been chosen yet. See [docs/LICENSING.md](docs/LICENSING.md).
