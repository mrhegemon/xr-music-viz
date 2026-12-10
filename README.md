# XR Music Viz

<img src="docs/store/icon-1024.png" alt="XR Music Viz" width="160">

A 3D music visualization suite for XR that reacts to live audio. Overhead chandelier visuals in AR passthrough and VR, with a flat fallback everywhere.

**Status:** overhead chandeliers plus the room-scale Tónandi organisms and four flocks, for Quest, phone AR, Android XR, visionOS (windowed), the macOS OpenXR simulator, and a resizable desktop window. Forty-five visuals, six palettes, four backgrounds. Hands poke and pinch when a headset is tracking; the on-screen panel covers desktop and phones. The plan is in [docs/PLAN.md](docs/PLAN.md). A 2026-12-02 reference re-review is in [Review notes](#review-notes-2026-12-02).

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

UI frames already in the repo. The Quest photo is the current world HUD. Panel tours for desktop, iOS, and visionOS are in [docs/ui](docs/ui/index.md).

| Quest world HUD | Desktop on-screen tour | Tónandi Grove |
|---|---|---|
| ![Quest world HUD](docs/ui/images/quest-world-hud.jpg) | ![Desktop on-screen panel](docs/ui/images/desktop-macos/onscreen-panel.png) | ![Tónandi Grove](docs/ui/images/grove/grove-wide.png) |

| iOS on-screen tour | visionOS on-screen tour | Grove, looking up |
|---|---|---|
| ![iOS on-screen panel](docs/ui/images/ios-ar/onscreen-panel.png) | ![visionOS on-screen panel](docs/ui/images/visionos/onscreen-panel.png) | ![Grove looking up](docs/ui/images/grove/grove-up.png) |

Earlier running frames, still in `docs/media`:

| Quest 3 | visionOS Simulator | iOS Simulator |
|---|---|---|
| ![Quest 3 running](docs/media/quest-3-running.png) | ![visionOS Simulator](docs/media/visionos-simulator-running.png) | ![iOS Simulator home](docs/media/ios-simulator-home.png) |

---

## What works today

- **Audio sources:** live microphone (capture buffer, no playback), deterministic demo signal, **Loopback / system audio** (YouTube/Spotify/browser where the OS allows), and seven sample tracks kept for local and development builds (Dopamine, Elevation, Fading Horizon, Lose You, Sunfade, Te Quiero, Teddy Bear). Those builds start on Dopamine. A store or release player build leaves the seven files out and starts on the demo signal; the microphone stays. `[S]` cycles whatever sources that build includes. The ID3 copyright tags were not rewritten and the set is not CC0. Credits are in [docs/LICENSING.md](docs/LICENSING.md).
- **Analysis:** Hann-windowed FFT (2048), 48 log-spaced bands from 40 Hz to 16 kHz, smoothing with attack and release, auto gain, loudness, RMS, onset strength, bass/mid/treble, spectral centroid, waveform buffer, and bass/mid/treble beat detectors with a decaying pulse.
- **Visualizations:** 45 modes. Indices 0–21 are the shipped chandeliers (Radial Bars at 20, Spectrogram Panel at 21). Tónandi organisms stay at 22–28. The twelve expansion chandeliers follow at 29–40. Four flocks follow at 41–44.
- **Look:** six palettes (Synthwave, Ocean, Ember, Aurora, Okabe-Ito colour-blind-safe, Mono). Backgrounds: Solid, Gradient dome, Synthwave sun/horizon, Passthrough. Solid / Gradient / Synthwave show a simple VR room cue on desktop and in VR. Passthrough hides it.
- **Input:** hands-first in XR (poke or point-and-pinch at the HUD, pinch grab, two-hand scale), Quest controllers (A/B/X/Y whether or not the hand-tracking subsystem is running; aim at the HUD and press grip or trigger only while it is not), keyboard, and the on-screen buttons. A tap outside the panel still cycles visuals.
- **UI:** world-space HUD and an on-screen panel. Both show source, visual, palette, background, feel, pin, and recenter.
- **XR modes:** Flat (desktop / windowed visionOS), Immersive (OpenXR: Quest, Android XR, macOS simulator), Augmented (ARKit / ARCore camera background).

## Visualizations

Overhead chandeliers hang above the head (AR passthrough or VR void). Cycle with **[V]** / tap / right B. Palettes **[P]**, sources **[S]** are unchanged.

| Cluster | Modes |
|---|---|
| Spectrum fixtures | Crown Bars, Multi-Ring Spectrum, Pillar Field, Radial Bars |
| Waves / terrain | Ripple Terrain, Dual-Hub Wave Bridge, Circular Wave Halo, Sphere Wave Cage, Synthwave Canopy, Spectrogram Canopy / Panel, **Wave Curtain** |
| Particles / bloom / trails | Orbital Particle Orb, Jagged Neon Ribbons, Pulse Starburst, Hard-Cut Burst, Bloom Nova, Particle Cascade Canopy, Aurora Ribbon Bloom, **Comet Halo**, **Rain Veil** |
| Stem / feedback layers | Spiral Ribbons, Tiered Halos, Stem Band Layers, Feedback Trail Vortex |
| Tónandi organisms (22–28) | **Filament Meadow**, **Crimson Branch**, **Tendril Quartet**, **Lumen Trail**, **Wire Terrain**, **Neural Veil**, **Tónandi Grove** |
| Expansion chandeliers (29–40) | **Crystal Drops**, **Helix Lanterns**, **Pendulum Crown**, **Arc Lattice**, **Lotus Canopy**, **Comet Halo**, **Rain Veil**, **Kaleidoscope Fan**, **Gyro Gimbal**, **Constellation Mobile**, **Wave Curtain**, **Chroma Flower** |
| Flocks (41–44) | **Spore Flock**, **Lantern School**, **Kite Swarm**, **Firefly Drift** |

FX helpers live in `VisualUtil` (rich particles with trails, motion trails, additive bloom shells, feedback afterimage buffers). Clears stay black/transparent for passthrough — viz draws only emissive geometry.

### Tónandi creatures

Six organisms at indices 22–28. Indices 0–21 are unchanged (Filament Meadow is 22, Neural Veil is 27, Tónandi Grove is 28). The twelve expansion chandeliers follow at 29–40. Same overhead anchor (~1.75 m up, ~0.85 m forward) in AR passthrough, the VR room, and the desktop player. Names show on the world HUD and the on-screen panel. Cycle with **[V]** / tap / right B. They read the existing analyzer only (log bands, beats, waveform, RMS, centroid).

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

The three touch creatures are **Lumen Trail**, **Wire Terrain**, and **Neural Veil**. On desktop the mouse is mapped into the chandelier volume (a level gaze never hits the overhead plane). Hold the left button to pinch or draw. In XR the same path uses the hands pointer: XR hands while the hand-tracking subsystem is running, otherwise the controllers. The chandelier does not spin the camera.

### Flocks

Four schools appended after Chroma Flower. They share one steering model: separation, alignment, and cohesion. Bass sets cruise speed, mids tighten the school, treble pushes neighbors apart, and a beat adds a dash. A nearby pointer scatters them. A pinch draws them in.

| # | Name | Body | Steering |
|---|---|---|---|
| 41 | Spore Flock | 48 short motes in a tight ball | Strong cohesion, short neighbor range |
| 42 | Lantern School | 36 longer ribbons with a forward bias | Alignment leads |
| 43 | Kite Swarm | 24 wide kites on a flat plane | Wider spacing, tails stay level |
| 44 | Firefly Drift | 40 slow blinkers that bob | Soft alignment, treble sets the blink |

Gallery. Sim renders of the shipped geometry are in [docs/tonandi/media](docs/tonandi/README.md). The grove stills above are [docs/ui/images/grove](docs/ui/images/grove/grove-wide.png).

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

FX helper previews already in `docs/asap-viz` (not headset captures):

![Crown Bars FX](docs/asap-viz/crown-bars-fx-preview.jpg)

![Bloom Nova](docs/asap-viz/bloom-nova-preview.jpg)

![Stem Band Layers](docs/asap-viz/stem-band-layers-preview.jpg)

![Feedback Trail Vortex](docs/asap-viz/feedback-trail-vortex-preview.jpg)

![Particle Cascade Canopy](docs/asap-viz/particle-cascade-canopy-preview.jpg)

![Aurora Ribbon Bloom](docs/asap-viz/aurora-ribbon-bloom-preview.jpg)

Layout previews of the twelve new fixtures (drawn from the same geometry; not a headset capture):

![Twelve new chandeliers](docs/expansion-review/04-expansion-sheet.png)

![Crystal Drops](docs/expansion-review/05-crystal-drops.png)

![Desktop room](docs/expansion-review/03-desktop-vr-room.png)

## Controls

| Action | Hands | On-screen | Keyboard | Touch | Quest controllers |
|---|---|---|---|---|---|
| Next audio source (Mic / Demo / **Loopback** / clips) | Poke **Source** | **Source** row | `S` | | Right primary (A) |
| Next visualization | Poke **Visual** | **Visual** row | `V` | Tap outside the panel | Right secondary (B) |
| Previous visualization | | | `,` | | |
| Feel (Calm / Normal / Live) | Poke the Feel button (it shows the current feel) | **Feel** row | `[` `]` | | |
| Next palette | Poke **Palette** | **Palette** row | `P` | | Left primary (X) |
| Next background | Poke **Backdrop** | **Background** row | `B` | | Left secondary (Y) |
| Recentre overhead | Poke **Recenter** | **Recenter** row | `R` | | Menu button |
| Pin / unpin | Poke **Pin** (it reads **Unpin** while pinned) | **Pin** row | `G` | | |
| Move chandelier | Pinch near stage | | | | Grip near stage |
| Scale chandelier | Two-hand pinch | | | | Two grips near stage |

The Feel row is the music meter: bass, mid, and treble, the tempo once a few beats land, and how hard the chandelier reacts. Calm is the reduced-motion end. Live pushes peaks to full. It does not spin the view. On the world HUD the same meter line sits under its four value rows, and its Feel plate shows only the current feel.

In a headset (an Immersive session with an active XR device) the on-screen panel is not drawn and the controls are a world-space panel. It is placed in front of you, a little below eye line and tilted back like a lectern, and then stays where it is in the room. It is placed in front of you again when you press its **Recenter** button, and also if you end up far from it or it sits far below eye line. A fingertip or controller tip presses a button by touching it. Starting a pinch on a hand, or pressing grip or trigger on a controller, also presses the button the aim ray is on. Hands are used while the hand-tracking subsystem is running, and controllers otherwise. On desktop, phones, and windowed visionOS the on-screen panel is the main control.

The recentre inputs differ. **Recenter** on the world HUD unpins the chandelier, puts it back overhead, and brings the world HUD panel back in front of you. The **Recenter** row on the on-screen panel unpins the chandelier and puts it back overhead, and does not ask the world HUD panel to move. `R` and the Menu button put the chandelier back overhead only, and do nothing while it is pinned.

![Quest world HUD](docs/ui/images/quest-world-hud.jpg)

That Quest frame is the current world HUD: Source, Visual, Palette, Backdrop, the meter, and the plates Source, Visual, Palette, Backdrop, Feel (the plate shows the current feel; this frame reads Normal), Recenter, and Pin. It does not show "Recenter places it overhead".

![Desktop on-screen tour](docs/ui/images/desktop-macos/onscreen-panel.png)

The on-screen shots in [docs/ui](docs/ui/index.md) (desktop, iOS AR, visionOS) are the panel captures in the repo. They still draw a separate Next, Toggle, Place, or Cycle control on each row. On current main each whole row is the button, a chevron sits at the right, and Feel is the seventh row. There is no newer on-screen capture in the tree. iOS: [docs/ui/ios-ar.md](docs/ui/ios-ar.md). visionOS: [docs/ui/visionos.md](docs/ui/visionos.md). Quest tour notes: [docs/ui/quest-3.md](docs/ui/quest-3.md).

Overhead chandeliers sit above and slightly forward after startup. Recentre or grab/pin if you move. Hands UX details: Project store `docs/hands-ux.md` (screenshots in `media/asap-ux/`).

## Requirements

- **Device targets:** Meta Quest 3; iPhone 12+ on iOS 15+; Pixel 7+ / Galaxy S22+ for phone AR; Android XR headset for true Android XR; Apple Vision Pro Simulator for visionOS windowed; macOS host for Meta XR Simulator; desktop windowed player (Windows, macOS, Linux). Phone AR turns on the AR Foundation camera background. **XR Music Viz > Build Desktop Windowed Player** stays Flat (no OpenXR). The macOS simulator build is separate and still starts OpenXR.
- **Unity 6000.3.14f1** (Unity 6.3) — match this minor so `Packages/manifest.json` resolves as tested.
- **Unity Hub modules:** Android Build Support (Quest + Android), iOS, visionOS. macOS Standalone for the simulator player.
- Quest: Meta developer account + developer mode on the headset.

## How to run

1. Open the project in Unity Hub with **6000.3.14f1**. Packages import on first open.
2. Open `Assets/Scenes/Main.unity` and press **Play**. Demo signal runs until microphone access is granted.
3. Use the keys in the table above.
4. Recreate player settings / scene / materials: **XR Music Viz > Apply Project Setup** (safe to re-run). Apple mic/camera strings + macOS entitlements: **XR Music Viz > Apply Apple Platform Capabilities**.
5. Build targets (each switches the right XR profile). Desktop windowed is **Build Desktop Windowed Player** (`Builds/Desktop/`).

| Target | Menu | Output |
|---|---|---|
| Quest 3 | Build Quest APK | `Builds/Quest/XRMusicViz.apk` |
| Android AR | Build Android AR APK | `Builds/AndroidAR/XRMusicViz.apk` |
| Android XR | Build Android XR APK | `Builds/AndroidXR/XRMusicViz.apk` |
| iOS | Build iOS Xcode Project / Simulator | `Builds/iOS` or `Builds/iOSSimulator` |
| visionOS | Build visionOS Xcode Project | `Builds/visionOS` |
| macOS / Meta XR Sim | Build macOS Simulator Player | `Builds/Simulator/XRMusicViz.app` |
| Desktop windowed | Build Desktop Windowed Player | `Builds/Desktop/` |

Install Quest with `metavr app install Builds/Quest/XRMusicViz.apk`. Batch `-executeMethod` names live in [docs/NOTES.md](docs/NOTES.md). Which of those artifacts are in this commit: [docs/releases.md](docs/releases.md). None of the player binaries are.

A store or release player build passes `-development 0` or `-storeBuild 1` on those batch entry points (Quest, phone AR, Android XR, iOS, visionOS, desktop, and the macOS simulator). That build does not package the seven sample tracks. The editor menus are development builds and still include them. How the files are left out is in [docs/LICENSING.md](docs/LICENSING.md). Phone AR uses application id `com.mrhegemon.xrmusicviz.phone` and target SDK 36 for that build only, then restores Quest (`com.mrhegemon.xrmusicviz`, target SDK 34). Android XR uses `com.mrhegemon.xrmusicviz.xr` and stays on target SDK 34.

## Tests

EditMode covers FFT, analyzer, beat detector, audio readers, HUD copy, device rules, the six Tónandi creatures (each must move from a fake spectrum and a fake hand point), and a build/tick of each expansion chandelier. PlayMode smoke runs the real app on the demo signal and walks every visual. Catalog order is also checked without the engine:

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
    Android/           RECORD_AUDIO + MODIFY_AUDIO_SETTINGS; CAMERA on the phone AR manifest only
    iOS/               PrivacyInfo.xcprivacy
    OSX/               mic Info.plist strings + audio-input entitlements
  Scenes/Main.unity
LICENSE                 PolyForm Noncommercial 1.0.0 (app code)
docs/
  PLAN.md  REFERENCES.md  NOTES.md  LICENSING.md  releases.md
  ui/                    panel tours and the Quest world-HUD photo
  tonandi/media/         organism sim renders
  store/icon-1024.png    square logo
  media/                 earlier platform screenshots
  asap-viz/              viz FX review stills
```

## Loopback / system audio

Drive visuals from music playing in **YouTube, Spotify, or a browser** (or any other app) when the platform allows system capture. Press **`[S]`** / poke **Source** until **Source** reads **Loopback**. Details, platform limits, and setup: [docs/LOOPBACK.md](docs/LOOPBACK.md).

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

Microphone and loopback audio are analysed **in memory on the device**. They are not recorded, stored, or uploaded. Android / Quest declare `RECORD_AUDIO` (+ MediaProjection consent for loopback, never required). The Quest manifest does not declare `CAMERA`. The phone AR manifest does. iOS / visionOS / macOS ship microphone usage strings; iOS includes a Privacy Manifest with tracking off and no collected data types. The listing policy, the deletion note, and the 13+ / Teen age-rating note are in [docs/privacy.md](docs/privacy.md).

## Review notes (2026-12-02)

Re-read against current `main`, original code only. Nothing from these projects is vendored.

| Reference | Licence | What we kept using | What we still refuse |
|---|---|---|---|
| [Domiii/UnityAudioVisualizer](https://github.com/Domiii/UnityAudioVisualizer) | MIT | Circular layout, level-driven scale. New hanging drops and the pillar field are our geometry. | Their `GetSpectrumData` scripts and the rotating camera |
| [CristianQiu/Unity-AudioSpectrum-Synthwave](https://github.com/CristianQiu/Unity-AudioSpectrum-Synthwave) | MIT | Third-octave style bands, peak influence, synthwave terrain and sun, already in the analyzer and Synthwave Canopy. | Their URP shaders, Jobs mesh code, music, and font |
| [SimpleSpectrum 85294](https://assetstore.unity.com/packages/tools/audio/simplespectrum-free-audio-spectrum-generator-webgl-85294) | Asset Store EULA | Log bands, attack/decay, mic, value colour, RMS. Listing v2.1 (2018) is unmaintained past Unity 5.5. | The package. No WebGL build. |
| [BeatDrop](https://github.com/OfficialIncubo/BeatDrop-Music-Visualizer) | BSD-3-Clause engine | Beat reaction, circular/spherical waves, hard cuts. README re-read this pass. | MilkDrop engine, presets, Spout, webcam |
| [Audio Visualizer 47866](https://assetstore.unity.com/packages/tools/audio/audio-visualizer-47866) | Asset Store EULA | Bass/mid/high beats, several waveform shapes, beat-driven motion. The new pendulums, gyro, comets, and wave curtain are that idea in chandelier form. | The package. No offline lookahead beat grid. |

Indices 0–21 match what shipped on main (Radial Bars at 20, Spectrogram Panel at 21). Tónandi stays at 22–28. The twelve expansion chandeliers keep their original order and sit at 29–40, after the grove. Putting them at 20–31 would have moved Tónandi off 22–28.

## Credits and references

Informed by public projects listed in [docs/REFERENCES.md](docs/REFERENCES.md). No code is copied from them.

## Licence

The app code is [PolyForm Noncommercial License 1.0.0](LICENSE). The text at the repo root is the standard licence from polyformproject.org. It is not an open-source licence. Sample tracks are not under it. Their ID3 tags were not rewritten, and the set is not CC0. Credits and the track table are in [docs/LICENSING.md](docs/LICENSING.md). Store and release builds omit those tracks.
