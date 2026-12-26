# Reference review

Nine references were reviewed on 2026-11-25: the seven GitHub repositories and the two Unity Asset Store listings. GitHub facts (licence, stars, last push) come from the GitHub API. Descriptions come from each repository README.

On 2026-12-02 the five targets Domiii/UnityAudioVisualizer, CristianQiu/Unity-AudioSpectrum-Synthwave, SimpleSpectrum (85294), OfficialIncubo/BeatDrop, and Audio Visualizer (47866) were re-read from public READMEs and store listings. No package was imported and no reference source was copied. The outcome of that pass:

| Reference | Licence | What we kept using | What we still refuse |
|---|---|---|---|
| [Domiii/UnityAudioVisualizer](https://github.com/Domiii/UnityAudioVisualizer) | MIT | Circular layout, level-driven scale. The hanging drops and the pillar field are our geometry. | Their `GetSpectrumData` scripts and the rotating camera |
| [CristianQiu/Unity-AudioSpectrum-Synthwave](https://github.com/CristianQiu/Unity-AudioSpectrum-Synthwave) | MIT | Third-octave style bands, peak influence, synthwave terrain and sun. | Their URP shaders, Jobs mesh code, music, and font |
| [SimpleSpectrum 85294](https://assetstore.unity.com/packages/tools/audio/simplespectrum-free-audio-spectrum-generator-webgl-85294) | Asset Store EULA | Log bands, attack/decay, mic, value colour, RMS. | The package. No WebGL build. |
| [BeatDrop](https://github.com/OfficialIncubo/BeatDrop-Music-Visualizer) | BSD-3-Clause engine | Beat reaction, circular and spherical waves, hard cuts. | MilkDrop engine, presets, Spout, webcam |
| [Audio Visualizer 47866](https://assetstore.unity.com/packages/tools/audio/audio-visualizer-47866) | Asset Store EULA | Bass, mid and high beats, several waveform shapes, beat-driven motion. | The package. No offline lookahead beat grid. |

The Asset Store pages were read from their listing data only: title, publisher, price field and a few reviews. Neither package was imported, so nothing below describes their internals.

**Ground rules for this project**

- We write our own code. No code is copied from any reference.
- Licences decide what we may borrow:
  - **MIT** (Domiii, CristianQiu, milkstain): reusable with the licence notice kept. We still prefer to re-implement.
  - **Apache-2.0** (nixonyh): reusable with attribution and the NOTICE file.
  - **No licence** (Amplitude_Audio_Visualiser, keijiro, RealtimeMicSpectrum): all rights reserved by default. Ideas only.
  - **Asset Store**: the Asset Store EULA applies. Study only. Never redistribute.

## Summary table

| # | Reference | Type / stack | Licence | Stars | Last push | Use for us |
|---|---|---|---|---|---|---|
| 1 | [tomashrdlicka/Amplitude_Audio_Visualiser](https://github.com/tomashrdlicka/Amplitude_Audio_Visualiser) | Unity VR, C# | none | 2 | 2024-11 | Ring-of-bars baseline, reactive background |
| 2 | [R-033/milkstain](https://github.com/R-033/milkstain) | Unity port of Milkdrop, C# + shaders | MIT | 11 | 2026-09 | Feedback-trail visual (later phase) |
| 3 | [nixonyh/UnityAudioVisualizer](https://github.com/nixonyh/UnityAudioVisualizer) | URP package, VFX Graph, Jobs/Burst | Apache-2.0 | 100 | 2023-07 | Mesh deformation and VFX patterns |
| 4 | [keijiro/unity-audio-spectrum](https://github.com/keijiro/unity-audio-spectrum) | Unity, C# (2013) | none | 225 | 2013-10 | Octave band presets and peak/fall behaviour |
| 5 | [iamfreelight/RealtimeMicSpectrum](https://github.com/iamfreelight/RealtimeMicSpectrum) | Unity, C# | none | 4 | 2024-10 | Confirms reading the mic buffer directly |
| 6 | [Domiii/UnityAudioVisualizer](https://github.com/Domiii/UnityAudioVisualizer) | Unity, C# (2017) | MIT | 29 | 2017-09 | Circular layout and rotating camera |
| 7 | [CristianQiu/Unity-AudioSpectrum-Synthwave](https://github.com/CristianQiu/Unity-AudioSpectrum-Synthwave) | URP, shaders, Jobs | MIT | 27 | 2021-07 | Synthwave terrain, sky and sun, mobile tricks |
| 8 | SimpleSpectrum, Asset Store 85294 | Asset Store package | Asset Store EULA | n/a | n/a | Benchmark for a simple spectrum and WebGL support |
| 9 | Audio Visualize Anything, Asset Store 190384 | Asset Store package | Asset Store EULA | n/a | n/a | Benchmark for breadth of visual styles |
| 10 | [OfficialIncubo/BeatDrop-Music-Visualizer](https://github.com/OfficialIncubo/BeatDrop-Music-Visualizer) | MilkDrop2 standalone (C++) | BSD-3-Clause (engine) | n/a | active | Hard cuts / waveforms ideas only |
| 11 | Audio Visualizer, Asset Store 47866 | Asset Store package | Asset Store EULA | n/a | n/a | Multi-range beats + waveform shape benchmark |
| 12 | Magic Leap Tónandi (articles only) | AR music organisms | n/a (press, not code) | n/a | n/a | Inspiration for six original chandelier organisms |
| 13 | [1337raspberry/pulsrweb](https://github.com/1337raspberry/pulsrweb) (Pulsr) | Web / Three.js + AudioWorklet (JS) | MIT | 30 | 2026-12 | Logarithmic IIR filter bank benchmark; scrolling ridge-of-lines & diorama inspiration for six original 3D scenes |

## Per-reference review

### 1. Amplitude_Audio_Visualiser (tomashrdlicka)

- **What it is:** a VR audio visualizer. Bars sit in a circle and scale and change colour with amplitude. A background pulses (emission and texture). It adds rotation and depth effects and a controller for tuning visual parameters. The author deployed it to a Meta Quest 2.
- **Why it matters:** it is the closest prior art to our Quest 3 target, and it confirms that a circular bar layout works in headsets.
- **Take:** the ring-of-bars baseline (our `RadialBarsVisual`). The reactive background idea goes to the backgrounds list. Parameter tweaking from the controller goes to the XR UI plan.
- **Avoid:** the code. It has no licence.
- **Gaps:** a small project (2 stars, no releases) with no performance notes.

### 2. milkstain (R-033)

- **What it is:** a Milkdrop (Winamp) visualizer port for Unity, based on Butterchurn. It is driven by an `AudioSource`, and its README points to `Microphone.Start` for live input. Presets are stored as `TextAsset`s and change every 15 s by default. It renders through a feedback buffer.
- **Gotchas recorded in its README:**
  - A compressed `AudioClip` makes the spectrum read as zeros.
  - It needs its own render layer.
  - Custom warp and composite shaders must be precompiled in the editor, which limits what runs in a build.
- **Take:** feedback trails are feasible in Unity and make a strong late-phase visual (V14). Presets as data is a good pattern for our look system. The compressed-clip gotcha is noted in `ClipInput`, which asks for Decompress On Load.
- **Avoid:** adopting it as a base. Its cost on Quest and phones is high, and it is built around `AudioSource`.

### 3. UnityAudioVisualizer (nixonyh)

- **What it is:** a URP-only package. It uses a VFX Graph with a custom wireframe shader and manipulates mesh triangles with the Job System and Burst. It depends on the external VX Util (UnityUtil) package.
- **Take:** the job-based mesh deformation pattern for a spectrum sphere (V06) and a terrain (V03). The VFX Graph approach is a reference for particles (V07), subject to measuring it on Quest.
- **Avoid:** the URP lock-in and the external dependency for the first release. VFX Graph is a performance risk on standalone headsets until measured.
- **Licence note:** Apache-2.0 requires attribution and the NOTICE file if any code is reused.

### 4. unity-audio-spectrum (keijiro)

- **What it is:** a 2013 `AudioSpectrum` component. It provides octave-band presets (4, 4 visual, 8, 10 ISO, 24 and 31 FBQ3012), a fall speed for peak levels, and a "sensitivity" that controls mean smoothing. It reads `AudioSource.GetSpectrumData`.
- **Take:** the idea of band presets (we use 48 log bands with a configurable count), peak-hold with a fall speed (`Features.Peaks`), and smoothing as an explicit knob (attack and release in `SpectrumAnalyzer`).
- **Avoid:** the code and the `AudioSource` path. The code predates current Unity and has no licence.

### 5. RealtimeMicSpectrum (iamfreelight)

- **What it is:** a microphone or line-in FFT display. It uses no `AudioSource` and no `AudioListener`. The author says this avoids delays when the window is unfocused with "Run in background" on.
- **Take:** this confirms our core decision. `MicrophoneInput` reads the capture ring buffer directly and runs its own FFT. It does not depend on `AudioSource` quirks.
- **Avoid:** the code (no licence). The author's own UI is a demo-level display.

### 6. Domiii/UnityAudioVisualizer

- **What it is:** a converted and modified version of Hypnotoad09's UnityScript visualizer. The changes are a conversion to C#, a circular layout, a rotating camera and performance work. The README credits the original author and links the discussion about `GetOutputData` and `GetSpectrumData`.
- **Take:** circular layout with a slowly rotating ring, and the attribution chain (credit the original when a derivative is built).
- **Avoid:** the 2017 code and its `AudioSource`-based pipeline. MIT requires the notice if any code is reused.

### 7. Unity-AudioSpectrum-Synthwave (CristianQiu)

- **What it is:** the most complete reference in the list. A procedural synthwave scene driven by third-octave bands. Details from its README:
  - Built with URP.
  - Custom unlit shaders use `smoothstep` and `fwidth` for antialiased grid lines and sun.
  - The sky is a three-point gradient whose middle point animates to fake sunrise and sunset.
  - The grid mesh is animated with the Job System, noise and audio, using the newer Mesh API.
  - Building windows light up on beats.
  - It was made to run on a Pixel 3a (Snapdragon 670).
  - Music and font licences are separate and must be checked.
- **Take:**
  - The synthwave terrain (V03) as a visual.
  - The sky, sun and grid as the "Synthwave" background.
  - The mobile tricks: Jobs, the Mesh API, and `fwidth` antialiasing.
  - The Synthwave palette preset.
- **Avoid:** copying shaders or art. Check the separate music and font licences before using any of them.

### 8. SimpleSpectrum (Asset Store 85294)

- **Listing data:** "SimpleSpectrum - Free Audio Spectrum Generator (+WebGL!)" by Sam Boyer, in the Audio category. The price field reads 0.00.
- **Take:** a benchmark for the simplest possible spectrum UX. Its WebGL support is a reminder that a browser build would need a different mic path, which we have not planned.
- **Avoid:** redistributing the package. Asset Store EULA.
- **Next step:** import it into a scratch project (not this repo) if we want to compare its band count and smoothing against ours.

### 9. Audio Visualize Anything (Asset Store 190384)

- **Listing data:** "Audio Visualize Anything" by Smitesoft, in the Audio category. The price field reads 0.00 in the page data, so confirm on the store. A few short positive reviews are shown.
- **Take:** a benchmark for the number and variety of styles a generic visualizer offers, which helps scope the 10+ visualization catalogue.
- **Avoid:** redistributing it. Do not add it as a dependency.
- **Next step:** same as 8. Import into a scratch project to count visuals and check whether their audio path is `AudioSource`-based.

### 10. BeatDrop Music Visualizer (OfficialIncubo)

- **What it is:** a standalone Windows MilkDrop2-based visualizer (BSD-3-Clause engine; presets separately licensed). Rich beat reaction, many waveforms, hard cuts, mic/loopback, Spout, and thousands of presets.
- **Take (ideas only):** hard-cut transitions, circular/spherical waveform language, stronger multi-band beat cues for chandelier visuals. See Project store `docs/visualizer-parity.md`.
- **Avoid:** vendoring the MilkDrop engine, preset packs, Spout/desktop features, or any non-original binaries.

### 11. Audio Visualizer (Asset Store 47866)

- **Listing data:** "Audio Visualizer" by Dog Eat Dog Games (~$35). Beat detection (bass/mid/high), mic + multi sources, line/circular/spherical waveforms, beat-driven transform/colour/light events, example scenes.
- **Take:** benchmark for multi-range beats and waveform shape variety. Parity implemented as original analyzer + chandelier visuals (no package import).
- **Avoid:** Asset Store EULA redistribution.

## Patterns across the references

- **Microphone path:** every microphone example reads the capture buffer (RealtimeMicSpectrum, milkstain's README) or pipes it through `AudioSource`. Our choice is the first.
- **Band layout:** octave and third-octave bands are common (keijiro, CristianQiu). We use 48 log-spaced bands from 40 Hz to 16 kHz with a configurable count.
- **Mobile and XR cost:** only CristianQiu and the Quest 2 project talk about device cost. Everything else is a desktop demo. Our budgets (PLAN §11) are therefore original work and must be measured.

## Gaps none of the references cover

- Multi-platform XR: Quest passthrough, iPhone AR and Android AR in one project.
- Audio source selection across platforms (permissions, file import, system capture limits).
- A look system with palettes, backgrounds and presets that a user can change in headset.
- Accessibility for flashing visuals (photosensitivity limits).
- Test strategy for DSP and device performance.

These gaps are the reason the plan has its own sections for them.

### 12. Magic Leap Tónandi (inspiration only)

Public writing about Sigur Rós / Magic Leap *Tónandi*: [Mike Tucker](https://mike-tucker.com/tonandi/), [Flood Magazine](https://floodmagazine.com/52543/a-visit-to-tonandi-sigur-ross-virtual-world/), [Pitchfork](https://pitchfork.com/features/article/is-secretive-virtual-reality-startup-magic-leap-dreaming-up-the-future-of-music/), [TechRadar](https://www.techradar.com/news/magic-leaps-mysterious-augmented-reality-device-could-put-a-big-focus-on-music). Organisms in a room that answer music and touch.

- **Take:** the idea of a few distinct organisms — a filament field, a branching body with a beat ring, a set of radial creatures, a hand-drawn light trail, a wire sheet you can push, and a hovering membrane.
- **Avoid:** footage, stills as textures, and any reconstruction of their scene code. None of that was copied. Filament Meadow, Crimson Branch, Tendril Quartet, Lumen Trail, Wire Terrain, and Neural Veil are original Built-in-pipeline visuals on the existing analyzer and hands pointer.

### 13. Pulsr (`1337raspberry/pulsrweb`, [pulsrviz.app](https://pulsrviz.app/))

Reviewed 26 Dec 2026 from [r/creativecoding](https://www.reddit.com/r/creativecoding/comments/1yqwp3v/a_music_visualiser_i_have_enjoyed_making_and/) and its public MIT repository (`1337raspberry/pulsrweb`, 30 stars, actively maintained).

- **What it is:** a free, open-source Three.js music visualiser built around a scrolling Joy Division (*Unknown Pleasures* / CP 1919) ridgeline combined via composable look slots: **24 shapes** (`flat`, `mobius`, `vinyl`, `radar`, `totem`, `wormhole`, `canyon`, `smallworld`, `marble`, etc.), **43 line materials**, **24 colour tints**, **27 backdrops**, **53 post filters**, and **16 themed 3D diorama scenes** (`sea`, `snare`, `dunes`, `moon`, `vapor`, `fionnsway`, `natatorium`, etc.) with audio-reactive drop-in props (notably floating rubber ducks in `bathtime`).
- **Audio DSP stand-out:** instead of a single linear FFT window, its AudioWorklet (`public/audio/filter-bank.js`) runs a **64-band stereo f64 biquad band-pass IIR filter bank** (50 Hz–16 kHz, 20 Hz low-pass power envelope, sampled at 240 Hz). Because each band's response scales with frequency, individual bass notes visibly wobble and decay while highs stay crisp — a worthwhile future DSP option for Vibe Vision alongside our 2048-sample 48-band FFT.
- **UX stand-outs:** 10-slot look bank (`Shift+1..0`), randomizer with undo (`R` / `Shift+R`), shareable look URLs, blackout (`X`), freeze (`Z`), tap tempo (`M`), Splitclock 4-pane mosaic, MIDI/OSC, and Syphon/Spout desktop capture.
- **Take (ideas only, zero copied code):** inspired six original Unity 3D XR visuals built on our existing `WaveNeonMesh` and `XrMusicViz/Solid` shaders (`Assets/XrMusicViz/Runtime/Visuals/PulsrInspiredVisuals.cs`): **Pulsar Ridge** (occluded scrolling pulsar ridges), **Mobius Ridge** (single-sided twisted spectrum band), **Vinyl Grooves** (spinning concentric groove platter with tonearm & strobe), **Radar Sweep** (P7-phosphor polar sonar spectrum dish), **Spectral Totem** (rising vertical stacked-ring sculpture), and **Wave Ducks** (interactive buoyant rubber ducks riding a luminous wave sea).
- **Avoid:** copying JS/Three.js code or shaders, desktop-only VJ plumbing (Syphon/Spout/MIDI/OSC), and heavy full-screen 2D post-processing filters that hurt stereoscopic XR comfort and Quest frame budgets.
