# XR Music Viz

A 3D music visualization suite for XR that reacts to live audio. Targets Meta Quest 3, iPhone and Android phones, with a flat fallback everywhere.

**Status:** overhead chandelier visualizer for Quest, phone AR, Android XR, visionOS (windowed), the macOS OpenXR simulator, and a resizable desktop window. Thirty-four visuals, six palettes, four backgrounds. Hands poke and pinch when a headset is tracking; the on-screen panel covers desktop and phones. The plan is in [docs/PLAN.md](docs/PLAN.md). A 2026-12-02 reference re-review is in [Review notes](#review-notes-2026-12-02).

---

## What works today

- **Audio sources:** live microphone (read directly from the capture buffer, no playback involved), a deterministic demo signal, and looped audio clips you assign in the Inspector.
- **Analysis:** Hann-windowed FFT (2048), 48 log-spaced bands from 40 Hz to 16 kHz, smoothing with attack and release, auto gain, loudness, RMS, onset strength, bass/mid/treble, spectral centroid, waveform buffer, and bass/mid/treble beat detectors with a decaying pulse.
- **Visualizations:** 34 overhead chandeliers, including twelve new fixtures (drops, helices, pendulums, arcs, lotus, comets, rain, kaleidoscope, gyro, constellation, wave curtain, chroma flower). Legacy Radial Bars and Spectrogram Panel stay at the end of the list.
- **Look:** six palettes (Synthwave, Ocean, Ember, Aurora, Okabe-Ito colour-blind-safe, Mono). Backgrounds: Solid, Gradient dome, Synthwave sun/horizon, Passthrough. Solid / Gradient / Synthwave show a simple VR room cue on desktop and in VR. Passthrough hides it.
- **Input:** hands-first in XR (poke HUD, pinch grab, two-hand scale), Quest controllers A/B/X/Y, keyboard, and the on-screen buttons. A tap outside the panel still cycles visuals.
- **UI:** world-space HUD and an on-screen panel. Both show source, visual, palette, background, pin, and recenter.
- **XR modes:** Flat (desktop / windowed visionOS), Immersive (OpenXR: Quest, Android XR, macOS simulator), Augmented (ARKit / ARCore camera background).

## Visualizations

Overhead chandeliers hang above the head (AR passthrough or VR void). Cycle with **[V]** / tap / right B. Palettes **[P]**, sources **[S]** are unchanged.

| Cluster | Modes |
|---|---|
| Spectrum fixtures | Crown Bars, Multi-Ring Spectrum, Pillar Field, Radial Bars |
| Waves / terrain | Ripple Terrain, Dual-Hub Wave Bridge, Circular Wave Halo, Sphere Wave Cage, Synthwave Canopy, Spectrogram Canopy / Panel, **Wave Curtain** |
| Particles / bloom / trails | Orbital Particle Orb, Jagged Neon Ribbons, Pulse Starburst, Hard-Cut Burst, Bloom Nova, Particle Cascade Canopy, Aurora Ribbon Bloom, **Comet Halo**, **Rain Veil** |
| Stem / feedback layers | Spiral Ribbons, Tiered Halos, Stem Band Layers, Feedback Trail Vortex |
| New hanging fixtures | **Crystal Drops**, **Helix Lanterns**, **Pendulum Crown**, **Arc Lattice**, **Lotus Canopy**, **Kaleidoscope Fan**, **Gyro Gimbal**, **Constellation Mobile**, **Chroma Flower** |

FX helpers live in `VisualUtil` (rich particles with trails, motion trails, additive bloom shells, feedback afterimage buffers). Clears stay black/transparent for passthrough — viz draws only emissive geometry.

Review stills (concept previews; swap for Editor captures when available):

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
| Next audio source | Poke **Source** | **Next** on Source | `S` | | Right primary (A) |
| Next visualization | Poke **Visual** | **Next** on Visual | `V` | Tap outside the panel | Right secondary (B) |
| Next palette | Poke **Palette** | **Next** on Palette | `P` | | Left primary (X) |
| Next background | Poke **Background** | **Next** on Background | `B` | | Left secondary (Y) |
| Recentre overhead | Poke **Recenter** | **Place** | `R` | | Menu button |
| Pin / unpin | Poke **Pin** | **Toggle** | `G` | | |
| Move chandelier | Pinch near stage | | | | Grip near stage |
| Scale chandelier | Two-hand pinch | | | | Two grips near stage |

![On-screen panel](docs/expansion-review/01-hud-desktop.png)

![World-space HUD](docs/expansion-review/02-hud-world.png)

Overhead chandeliers sit above and slightly forward after startup. Recentre or grab/pin if you move. Hands UX details: Project store `docs/hands-ux.md` (screenshots in `media/asap-ux/`).

## Requirements

- **Device targets:** Meta Quest 3; Android AR (ARCore) and Android XR; iPhone on iOS 15 or later; windowed visionOS; macOS OpenXR simulator; desktop windowed player (Windows, macOS, Linux). Phone AR turns on the AR Foundation camera background. The desktop build menu is **XR Music Viz > Build Desktop Windowed Player** (Flat, no OpenXR). The macOS simulator build is separate and still starts OpenXR.

- **Unity 6000.3.14f1** (Unity 6.3). Use the same minor version so the packages in `Packages/manifest.json` resolve as tested.
- **Android Build Support** for Quest and Android builds. **iOS Build Support** for iPhone builds (install both from Unity Hub).
- For Quest: a Meta developer account with developer mode enabled on the headset.

## Getting started

1. Open the project folder in Unity Hub with Unity 6000.3.14f1. Packages import on first open.
2. Open `Assets/Scenes/Main.unity` and press Play. The demo signal plays until microphone access is granted.
3. Use the keys in the table above.
4. To recreate the scene, materials and player settings from scratch, run **XR Music Viz > Apply Project Setup** from the menu. It is safe to run again.
5. For Quest: run **XR Music Viz > Apply Project Setup**, then **XR Music Viz > Build Quest APK** (or `QuestBuild.BuildFromBatch`). Install with `metavr app install Builds/Quest/XRMusicViz.apk`. Other targets: **Build Android AR APK**, **Build Android XR APK**, **Build iOS…**, **Build visionOS…**, **Build Desktop Windowed Player**, **Build macOS Simulator Player**. Details in [docs/NOTES.md](docs/NOTES.md).

## Tests

EditMode covers the FFT, the analyzer, the beat detector, the audio readers, catalog order, HUD copy, device rules, and a build/tick of each new chandelier. The PlayMode smoke test runs the app on the demo signal and walks every visual. Run them headless from the repository root:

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
      Audio/           IAudioInput: microphone, demo signal, audio clip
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

## Privacy

Microphone audio is analysed on the device. It is not recorded, stored or uploaded. The app asks for microphone access on Android and Quest and states the same purpose in the iOS usage string.

## Review notes (2026-12-02)

Re-read against current `main`, original code only. Nothing from these projects is vendored.

| Reference | Licence | What we kept using | What we still refuse |
|---|---|---|---|
| [Domiii/UnityAudioVisualizer](https://github.com/Domiii/UnityAudioVisualizer) | MIT | Circular layout, level-driven scale. New hanging drops and the pillar field are our geometry. | Their `GetSpectrumData` scripts and the rotating camera |
| [CristianQiu/Unity-AudioSpectrum-Synthwave](https://github.com/CristianQiu/Unity-AudioSpectrum-Synthwave) | MIT | Third-octave style bands, peak influence, synthwave terrain and sun, already in the analyzer and Synthwave Canopy. | Their URP shaders, Jobs mesh code, music, and font |
| [SimpleSpectrum 85294](https://assetstore.unity.com/packages/tools/audio/simplespectrum-free-audio-spectrum-generator-webgl-85294) | Asset Store EULA | Log bands, attack/decay, mic, value colour, RMS. Listing v2.1 (2018) is unmaintained past Unity 5.5. | The package. No WebGL build. |
| [BeatDrop](https://github.com/OfficialIncubo/BeatDrop-Music-Visualizer) | BSD-3-Clause engine | Beat reaction, circular/spherical waves, hard cuts. README re-read this pass. | MilkDrop engine, presets, Spout, webcam |
| [Audio Visualizer 47866](https://assetstore.unity.com/packages/tools/audio/audio-visualizer-47866) | Asset Store EULA | Bass/mid/high beats, several waveform shapes, beat-driven motion. The new pendulums, gyro, comets, and wave curtain are that idea in chandelier form. | The package. No offline lookahead beat grid. |

Indices 0–19 are unchanged. Crystal Drops through Chroma Flower are 20–31. Radial Bars and Spectrogram Panel stay last.

## Credits and references

The approach was informed by public projects, listed with their licences in [docs/REFERENCES.md](docs/REFERENCES.md). No code is copied from them.

## Licence

The repository is private and should not be redistributed. Demo music, when added, is licensed under PolyForm Noncommercial 1.0.0. The code licence has not been chosen yet. See [docs/LICENSING.md](docs/LICENSING.md).
