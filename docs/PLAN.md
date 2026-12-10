# XR Music Viz: plan

> **History (2026-12-08).** Written while the app was smaller. The current app has 60 scenes and seven bundled tracks; [README.md](../README.md) and [GAP-ANALYSIS.md](GAP-ANALYSIS.md) describe it as it is now. Where this file disagrees with them, they win. The 2026-11-26 decision to license the demo music under PolyForm Noncommercial (D11) is superseded; see [LICENSING.md](LICENSING.md).

**Working title:** XR Music Viz
**Repository:** mrhegemon/xr-music-viz
**Status:** Phase 0 (scaffold) in progress. See §14 for what is done.
**Companion docs:** [REFERENCES.md](REFERENCES.md) (review of the reference projects) and [NOTES.md](NOTES.md) (expansion backlog and things to verify on device).

---

## 1. Goal and scope

Build a 3D music visualization suite for XR that reacts to live audio. It must:

- Offer **10 or more visualizations**, switchable at runtime.
- Let the user **choose the audio source**: microphone first, then demo signal and audio clips, with file import and platform options later.
- Let the user **change colours** (palettes) and **change the background**.
- Run on **Meta Quest 3** (primary XR target), **iPhone** (ARKit) and **Android phones** (ARCore), with a flat fallback everywhere.

**Non-goals for now**

- Music streaming or a music library browser.
- Recording or uploading audio. Analysis stays on the device.
- A web build. Browser microphone and XR access would need a separate design.
- Multiplayer or shared scenes.

**Definition of done for the suite (M2, §14):** 10+ visualizations, all sources and look controls usable in headset and on phones, and the performance budgets in §11 met on the target devices.

---

## 2. Platform strategy (XR focus)

| | **Meta Quest 3** (primary) | **iPhone** | **Android phone** | **Editor / desktop** |
|---|---|---|---|---|
| XR mode | Immersive now (OpenXR). Mixed reality with passthrough in M2. | AR with camera background via AR Foundation and ARKit (M2). Flat fallback. | AR with camera background via AR Foundation and ARCore (M2). Flat fallback. | Flat (development and tests). |
| Unity layer | OpenXR + Meta Quest features (`com.unity.xr.openxr`, `com.unity.xr.meta-openxr`) | AR Foundation + ARKit (not yet added) | AR Foundation + ARCore (not yet added) | Built-in XR-less path |
| Microphone | `RECORD_AUDIO`, runtime prompt | `NSMicrophoneUsageDescription`, prompt on first use | `RECORD_AUDIO`, runtime prompt | OS prompt via the editor |
| Input | Controllers (built in v0.1), hands (M2) | Touch, tap to place (M2) | Touch, tap to place (M2) | Keyboard and mouse |
| Frame target | 72 Hz minimum, 90 Hz target (Quest 3 also offers 120 Hz; not planned) | 60 fps | 60 fps | 60 fps |
| Main constraints | Draw calls, fill rate, thermal limits, comfort | Thermal throttling, AR tracking quality, iOS version | Thermal throttling, ARCore device list, Android API levels | None |

**Confirmed device targets (2026-11-26):** Meta Quest 3; iPhone 12 or later on iOS 15 or later; Pixel 7 or later and Galaxy S22 or later for ARCore.

**Decisions**

- **One app, several XR modes.** A single scene chooses its mode at runtime from the active XR loader (`XrModeDetector`). The visuals do not know which mode is active.
- **Quest first.** Quest 3 has the most demanding constraints, so the visuals are designed for it first. Phones then get the same visuals with fewer draw calls or lower quality.
- **Android is one build target for two products.** Quest and Android phones share a build target but use different loaders (OpenXR and ARCore). Use separate Unity build profiles so each has the right loader set.
- **Render pipeline: built-in for v0.1.** It has fewer moving parts for the first scaffold. Approved by the owner on 2026-11-26: move to URP at M1 if bloom or feedback effects need it. URP is the usual choice for XR templates, so the switch is expected.

---

## 3. Architecture

```
 ┌──────────────── Audio sources  (IAudioInput) ────────────────┐
 │ Microphone (live) │ Demo signal │ Audio clip │ planned: files, system capture │
 └──────────┬────────────────────────────────────────────────────┘
            │ ReadLatest(window of N samples)
            ▼
 ┌──────────────── Core (no engine dependency, unit tested) ────┐
 │ Hann window → FFT (2048) → 48 log bands → smoothing, auto gain│
 │ → loudness, flux, bass/mid/treble → beat detector → pulse    │
 └──────────┬───────────────────────────────────────────────────┘
            ▼  AudioFeatures (written once per frame, read by all visuals)
 ┌──────────────── Visuals  (VisualBase) ─┐   ┌──── Look ───────────┐
 │ Radial Bars, Spectrogram Panel, …      │◄──│ Palette, Background  │
 └──────────┬─────────────────────────────┘   └─────────────────────┘
            ▼
 ┌──────────────── App shell  (MusicVizApp) ───────────────────────┐
 │ mode (Flat / Immersive / Augmented), placement, input, HUD       │
 └─────────────────────────────────────────────────────────────────┘
```

**Assembly layout**

| Assembly | Engine references | Contents |
|---|---|---|
| `XrMusicViz.Core` | none | FFT, analyzer, beat detector, feature model. Runs in plain .NET tests. |
| `XrMusicViz.Runtime` | UnityEngine, Input System, XR Management | Audio sources, visuals, palettes, backgrounds, app shell |
| `XrMusicViz.Editor` | UnityEditor | One-time project setup (player settings, scene, materials) |
| `XrMusicViz.Tests.EditMode` | Test Runner | DSP and audio-reader tests (run headless in batch mode) |

**Frame flow**

1. `MusicVizApp.Update` reads input (keyboard, touch, XR controllers).
2. The active source fills a reused window (`ReadLatest`). If no data is ready, the window is silence, so the visuals settle.
3. `SpectrumAnalyzer.Process` writes `AudioFeatures`. It allocates nothing.
4. The active visual's `Tick` reads the features and the current palette, then updates its objects or textures.

**Contracts**

- `IAudioInput`: `IsAvailable`, `IsRunning`, `SampleRate`, `Start`, `Stop`, `ReadLatest`. A new source only implements this.
- `AudioFeatures`: the feature bus. Fields are added, never renamed, so visuals keep working.
- `VisualBase`: `Name`, `Build`, `Tick`, `Teardown`. A new visual is one class plus one line in the app's list.
- `Palette` and `BackgroundController`: the look. Visuals receive a palette; they do not choose colours themselves.

**Threading:** all Unity calls on the main thread. Audio is read on the main thread from the capture ring buffer. Heavy work (mesh updates, particle simulation) moves to the Job System in M1 and to compute shaders only if measurements require it.

---

## 4. Audio sources

| Source | Platforms | Status | Notes and limits |
|---|---|---|---|
| **Microphone** (live capture) | All | v0.1, shipped | Reads the capture ring buffer directly with its own FFT. Measure end-to-end latency per device (§12). |
| **Demo signal** (synthetic) | All | v0.1, shipped | Deterministic kick, hats, pad and sweep. Used when the microphone is unavailable, in the editor and in tests. |
| **Audio clip** (looped playback) | All | v0.1, shipped via Inspector | Analyses the samples at the playhead. Set Load Type to Decompress On Load. Compressed streaming clips cannot be read. |
| **Local files chosen by the user** | iPhone (Files app), Android (document picker). Quest: a browser of sideloaded files. | M1 (phones), M2 (Quest) | Needs a small native picker per platform. Decode with Unity runtime loading where supported. Owner decision (2026-11-26): this is the route for music on iPhone. |
| **System audio capture** (what other apps play) | Android 10+ (AudioPlaybackCapture with MediaProjection); Quest best-effort; macOS BlackHole | Shipped as **Loopback** `[S]` source | See [LOOPBACK.md](LOOPBACK.md). User consent required. Apps can opt out of capture. |
| **System audio capture on iOS** | None for third-party apps | Out of scope (documented stub) | iOS does not let apps read other apps' audio. Loopback omitted from `[S]` list. |
| **Apple Music library** | iPhone | Out of scope (owner decision, 2026-11-26) | DRM-protected tracks cannot be read by third-party apps. Only user-chosen non-DRM files would work (see Local files). |
| **Network streams** (HTTP and Icecast) | All | M3 or later | Needs buffering, reconnect and licence review for the stream. |
| **Line-in and USB audio interfaces** | Phones and Quest with adapters | Spike in M2 | Depends on how each OS routes the device. Measure which inputs Unity lists per platform. |

**Selection UX**

- The source list is `[Microphone, Demo signal, clip 1…]`. Only available sources are offered. The microphone is unavailable until permission is granted.
- The last chosen source is remembered (§10).
- If the microphone is denied, the app keeps running on the demo signal and shows how to re-enable it.
- In XR, source selection is a world-space panel (M1). v0.1 uses the right controller's primary button.

**Latency**

Latency is capture buffer + analysis window (2048 samples ≈ 43 ms at 48 kHz) + frame time + display latency. A 1024-sample window halves the analysis part but gives coarser bass resolution. M3 adds a calibration routine (tap when a clap is heard, then offset the visuals).

---

## 5. Analysis features

Implemented in `XrMusicViz.Core` (v0.1):

- **Window and transform:** Hann window, 2048-point radix-2 FFT, amplitude scaled so a sine at a bin centre reads its true amplitude.
- **Bands:** 48 log-spaced bands from 40 Hz to 16 kHz (configurable). Empty bands at the bottom fall back to the nearest bin.
- **Smoothing:** attack and release per band. Peak hold with a fall speed (`Peaks`).
- **Auto gain:** the ceiling follows the loudest band up quickly and releases slowly, so quiet and loud material both fill the range. Fixed-ceiling mode is available.
- **Loudness, flux, bass, mid, treble:** overall level, onset strength, and averages of the low, mid and high bands.
- **Beat:** energy-based detector on bass bins. It fires when energy exceeds 1.4× its one-second average, with a 0.18 s refractory period and a silence gate. `Pulse` is a decaying envelope for smooth reactions.

Roadmap (M1–M3):

- **Chroma** (12 pitch classes) for colour and the Chroma Flower visual (V11).
- **Tempo estimate** (BPM) for tunnel spacing and timed effects.
- **Spectral centroid** for brightness-based colour.
- **Better onset detection** (spectral flux with adaptive threshold) for particle bursts.
- **Versioned feature contract:** once external visuals depend on `AudioFeatures`, changes become additive only.

---

## 6. Visualizations (10+)

Fourteen are planned. Two are shipped in v0.1, six more are in M1, and five in M2, which makes 13 by M2. The fourteenth, feedback trails, is M3. The requirement is 10 or more, so M2 clears it.

| ID | Name | What it shows | Features used | Rendering | Cost | Phase | Inspiration |
|---|---|---|---|---|---|---|---|
| V01 | **Radial Bars** | 48 bars on a ring below eye level; height from band level; ring pulses on beats | Bands, Pulse, Loudness | One cube per band with property blocks (instanced in M2) | Low | **v0.1 shipped** | Amplitude_Audio_Visualiser, Domiii |
| V02 | **Spectrogram Panel** | Scrolling spectrogram on a floating panel; newest row at the bottom | Bands (history) | One textured quad, texture updated at 30 rows/s | Low | **v0.1 shipped** | keijiro (band history), RealtimeMicSpectrum (FFT view) |
| V03 | **Synthwave Terrain** | Grid mesh whose vertices rise with band history and noise, scrolling toward the viewer; sun on the horizon | Bands (history), Loudness | Procedural mesh with Job System updates | Medium | M1 | CristianQiu (MIT), SimpleSpectrum (listing) |
| V04 | **Beat Tunnel** | Rings spawn on beats and fly toward the viewer; spacing follows tempo; colour drifts with time | Pulse, BeatStrength, Loudness | Pooled ring meshes | Low | M1 | General demoscene technique |
| V05 | **Waveform Ribbon** | Time-domain samples drawn as a 3D ribbon that twists along a path; width follows loudness | Raw window (needs an exposed waveform buffer) | Dynamic mesh strip | Low–medium | M1 | Oscilloscope displays |
| V06 | **Audio Sphere** | Icosphere whose vertices push out by the band in their direction | Bands, Bass | Mesh deformation, Jobs and Burst | Medium | M1 | UnityAudioVisualizer (Apache-2.0, concept), Domiii |
| V07 | **Bass Monolith** | Large icosahedron that expands and shakes on kicks; colour from bass; small chips burst on flux | Bass, Pulse, Flux | One mesh plus a small pool of chips | Low | M1 | General |
| V08 | **Chroma Flower** | 12 petals, one per pitch class; length from chroma energy; bloom in the centre on beats | Chroma (new feature) | 12 meshes | Low | M1 (after chroma) | Music-theory visualizers |
| V09 | **Particle Nebula** | Particles emitted on onsets, moving on a curl-noise field; colour by band | Flux, Bands, Pulse | Instanced points; VFX Graph only if measured fast enough | Medium–high | M2 | UnityAudioVisualizer (VFX) |
| V10 | **Vortex Spiral** | Spiral arms of points rotating with loudness; arm radius from band | Loudness, Bands | Instanced points | Medium | M2 | General |
| V11 | **Lissajous Knot** | A 3D Lissajous curve as a tube; frequency ratio from treble and bass; a fading trail | Bass, Treble, Pulse | Tube mesh with trail | Low–medium | M2 | Oscilloscope XY mode |
| V12 | **Voxel Volume** | A 3D grid of cubes: x = band, z = history, y = height. A spectrogram you can walk around | Bands (history) | Instanced cubes | Medium–high | M2 | Spectrum Wall idea |
| V13 | **Kaleidoscope** | Radial bars mirrored into 6–8 symmetric copies, with a slowly rotating offset | Bands, Loudness | Reuses V01 geometry | Low | M2 | Kaleidoscope effects |
| V14 | **Feedback Trails** | Milkdrop-style feedback: each frame warps the previous one. A background layer | All | Render-to-texture feedback | High on phones; optional on Quest | M3 | milkstain (MIT), Butterchurn |

**Acceptance criteria (shipped visuals)**

- **V01:** 48 bars; heights track the bands; the ring pulses on beats; zero per-frame allocations in steady state.
- **V02:** the texture updates at 30 rows/s, and the panel stays one draw call.
- Each visual passes the PlayMode smoke test: 600 frames of the demo signal with no exceptions.

**Scene rules**

- The visualizer sits 2.5 m in front of the viewer by default (`visualDistance`). Recentre with R or the right controller's secondary button.
- Each visual fits in a 3 m cube so it stays comfortable in a headset.
- Visuals never move the camera. Comfort is a rule, not a setting.

---

## 7. Colour

**Model.** A `Palette` has a name, a background tone and an ordered list of colour stops. Visuals sample it with `Sample(t)`, where `t` is a band position, a time, or a loudness.

**Presets (v0.1):** Synthwave, Ocean, Ember, Aurora, Okabe-Ito (colour-blind-safe), Mono.

**Mapping modes (planned):**

| Mode | Use | Milestone |
|---|---|---|
| By band (default) | Bars and spectrograms read left to right through the ramp | v0.1 |
| By loudness | Brightness follows overall level | v0.1 (brightness only) |
| By time | Hue drifts slowly; good for ambient moods | M1 |
| By beat | A flash of the accent colour on each beat, decaying | M1 |
| By chroma | Each pitch class has its own colour | M2 (with V08) |

**Editing**

- v0.1: palettes are authored in the Inspector (`MusicVizApp.palettes`).
- M2: an in-headset palette editor (sliders or a colour wheel on a world-space panel), with undo.
- M3: palettes save and load as JSON, so users can share them.

**Accessibility**

- The Okabe-Ito preset is designed to be distinguishable for common colour-vision deficiencies.
- Backgrounds stay dark enough for light colours to stand out. The palette sets the background tone, so each palette is checked at creation.

---

## 8. Backgrounds

| Background | Description | Status |
|---|---|---|
| **Solid** | Camera clears to the palette's background tone | v0.1 |
| **Gradient dome** | Inverted sphere around the viewer, painted with a vertical gradient from the palette | v0.1 |
| **Synthwave sky** | Three-point sky gradient with an animated sun and horizon (inspired by CristianQiu's sky) | M1 |
| **Starfield** | Points on a sphere, twinkling and drifting; brightness follows loudness | M1 |
| **Beat glow** | Dome brightness follows `Pulse`; a reduced-motion option keeps it still | M1 |
| **Passthrough** (Quest mixed reality) | The room shows through the headset with visuals on top | M2 |
| **Camera feed** (phones) | The phone's camera behind the visuals in AR | M2 |
| **Custom image or 360 panorama** | A user-chosen image or panorama | M3 |

**Rules**

- Every background has a reduced-motion variant.
- Backgrounds never flash. Flash rules are in §13.
- Passthrough needs a visible control to leave it, always in reach.

---

## 9. XR interaction and UX

**Quest 3 (immersive now, mixed reality in M2)**

| Input | Action (v0.1) | Planned change |
|---|---|---|
| Right primary (A) | Next audio source | Kept |
| Right secondary (B) | Next visualization | Kept |
| Left primary (X) | Next palette | Kept |
| Left secondary (Y) | Toggle background | Kept |
| Keyboard `S V P B R` | Same actions in the editor | Kept |

- **M1:** a world-space control panel with the source list, visualization list, palette and background pickers. It is shown or hidden by a controller button and fades when idle. Ray pointing selects items.
- **M1:** thumbstick to scale the visualizer; grip to move it; recentre button.
- **M2:** hand tracking as an alternative (pinch to select).
- **Comfort:** no forced camera movement; the visualizer can be placed at 2–3 m; seated and standing modes; optional vignette when the user moves.

**iPhone and Android AR (M2)**

- Tap to place the visualizer on a detected surface (raycast against planes or feature points). The v0.1 flat placement is the fallback.
- Pinch to scale; two-finger drag to rotate.
- Tap cycles visualizations (already in v0.1). Long press opens the menu.
- The screen stays on while visualizing (`SleepTimeout.NeverSleep`, already in v0.1).

**Phones without AR**

- The same 3D scene in flat mode, with touch orbit and pinch zoom.

---

## 10. Settings, presets and persistence

- **Saved on device** in `Application.persistentDataPath` as one JSON file. M1 keys: source, visual, palette, background, placement distance, reduced motion, flash limiter, quality tier.
- **Presets:** named bundles of visual, palette, background and source. M1 keeps the last one; M2 lets the user save several.
- **Sharing:** presets as JSON files in M3.
- **Privacy:** settings never include audio data. Nothing is uploaded.

---

## 11. Performance and quality

**Budgets** (targets to measure on device, not yet verified)

| Metric | Quest 3 | iPhone and Android phones |
|---|---|---|
| Frame rate | ≥ 72 Hz, 90 Hz target | ≥ 60 fps |
| Draw calls, whole scene | ≤ 150 | ≤ 100 |
| Triangles per frame | ≤ 200k | ≤ 150k |
| Analysis CPU per frame (FFT plus bands) | ≤ 0.5 ms | ≤ 0.8 ms |
| Steady-state heap allocations per frame | 0 | 0 |
| GPU frame time | ≤ 8 ms | ≤ 10 ms |

**Techniques**

- Property blocks instead of per-object materials (v0.1).
- GPU instancing for repeated geometry (M2, with V09, V10, V12).
- Job System and Burst for mesh updates (M1, with V03, V06).
- Texture uploads limited to 30 per second (v0.1).
- Quality tiers: fewer bands, smaller history and fewer particles on lower tiers.
- Thermal response on phones: lower the tier when the device reports a serious thermal state.
- Profile with the Unity Profiler and Meta Quest Developer Hub on Quest, Xcode Instruments on iPhone and Android GPU Inspector on Android.

---

## 12. Testing and QA

**Automated**

- **EditMode (v0.1):** FFT correctness, analyzer tone detection and silence, band monotonicity, sample-rate changes, beat detection (steady energy, spikes after warm-up, refractory period), clip-reader wrap-around for mono and stereo, and deterministic synthetic output.
- **PlayMode smoke (shipped in M0):** `AppSmokeTests` runs the real app on the demo signal, cycles visuals, palettes and backgrounds, and fails on any error log. M1 extends it to 600 frames per visual and checks steady-state allocations.
- **Build checks (M1):** batch builds for Android and iOS (Xcode project export). Run in CI once a runner with Unity is available.

**Manual device checklist (per release)**

- Microphone: grant, deny, revoke, and re-grant. The demo signal must be the fallback.
- Every source and every visual. Palette and background cycling.
- Quest: 20-minute session, frame rate and temperature, comfort check (no sudden motion), passthrough toggle when available.
- Phones: tap placement, thermal soak for 20 minutes, battery drain per 10 minutes.
- Latency: clap test (tap when the clap is heard and compare with the visual flash).

**Measures**

- Frame time (average and 99th percentile), GC allocations per frame, analysis time, thermal state, and audio-to-visual latency.

---

## 13. Privacy, safety and store requirements

- **Microphone data stays on the device.** Analysis runs locally. The app does not record or upload audio. The privacy strings say so.
- **Photosensitivity.** Flashing content must stay under three flashes per second (WCAG 2.3.1). Beat flashes are rate-limited by a flash limiter, which is on by default. A first-launch notice explains the setting.
- **Comfort.** No forced camera movement. Motion can be reduced. The default placement avoids objects close to the face.
- **Store requirements:** check the current Meta Horizon Store, App Store and Google Play rules before submission. Keep this list in NOTES.md with dates, since they change often.

---

## 14. Milestones

| Milestone | Scope | Status |
|---|---|---|
| **M0: scaffold** | Repository, Unity project and packages, DSP core and tests, microphone, demo and clip sources, two visualizations, palettes, backgrounds, controller input, XR mode detection, docs | **Complete in the repository.** Device and build verification pending (NOTES §1) |
| **M1: MVP** | Quest 3 immersive build with microphone on device. Phones in flat mode. Six visualizations (V03, V04, V05, V06, V07, V08). In-headset panel for sources, visuals, palettes and backgrounds. Synthwave background. Settings saved. PlayMode smoke tests. | Planned |
| **M2: XR complete** | ARKit and ARCore modes with tap placement. Quest passthrough and hand tracking. Five more visualizations (V09 to V13). Instancing. Palette editor. Presets. Local file import on phones. | Planned |
| **M3: advanced** | Feedback trails (V14). Android system audio spike. Chroma and tempo. Calibration. Recording of screenshots and short video. JSON palettes and presets. | Planned |
| **M4: release** | Store listings, privacy and age-rating work, QA matrix, accessibility review, beta builds through Meta Developer Hub, TestFlight and Play internal testing. | Planned |

**Sizing:** S = days, M = one to two weeks, L = three weeks or more, for one developer. Estimates are rough and will be revised after the first Quest build is measured.

| Item | Size | Depends on |
|---|---|---|
| Quest immersive build verified on device | S | XR Plug-in setup (README) |
| Six M1 visualizations | M | Analyzer (done), Job System setup |
| In-headset panel | M | Controller input (done), a UI approach decision (§15, D9) |
| AR modes (ARKit and ARCore) | L | AR Foundation packages, device testing on both platforms |
| Quest passthrough | M | Meta OpenXR feature check (see NOTES.md) |
| Instancing for V09, V10, V12 | M | Shader work, Quest measurements |
| Android system audio spike | M | Android 10+ test device |
| Store release | M | Privacy and store checks |

---

## 15. Risks and decisions

**Risks**

| Risk | Likelihood | Impact | Response |
|---|---|---|---|
| Microphone latency on Quest is too high for music sync | Medium | High | Measure early (M1). Use a 1024 window if needed. Calibration in M3. |
| Quest draw calls and fill rate limit the visual count | Medium | High | Budgets in §11. Instancing and quality tiers. Measure after each visual. |
| AR Foundation or XR package changes break the build | Medium | Medium | Pin versions in `Packages/manifest.json`. Upgrade in dedicated changes. |
| Android system audio capture is blocked by apps that opt out | High | Low | Treat it as an optional source, never a requirement. |
| iOS and DRM limits confuse users who expect Apple Music to work | High | Medium | Say so in the source list and the store listing. |
| Photosensitivity complaints | Low | High | Flash limiter on by default, notice on first launch, tests. |
| Licence problems with references or demo music | Low | High | No code copied. Music only from licensed or royalty-free sources. Licence file per asset. |
| Thermal throttling on phones degrades the look | Medium | Medium | Quality tiers and thermal-aware scaling (M2). |

**Decisions (ADR log)**

| ID | Decision | Alternatives considered | Why |
|---|---|---|---|
| D1 | Read the microphone buffer directly and run our own FFT | `AudioSource.GetSpectrumData` on a muted mic source | Avoids `AudioSource` quirks (mute, compressed clips, background focus) and feedback risk. RealtimeMicSpectrum and milkstain's README support it. |
| D2 | Own radix-2 FFT in the Core assembly | Engine spectrum APIs | Testable without the engine, deterministic, and independent of playback. |
| D3 | Built-in render pipeline for v0.1 | URP now | Fewer moving parts for the first scaffold. Owner approved the move to URP at M1 when the effects need it (2026-11-26). |
| D4 | OpenXR with Meta OpenXR features for Quest | Meta XR Core SDK (Oculus Integration) | OpenXR is Unity's standard path. Meta features cover the Quest-specific pieces. Verify passthrough in the installed package before relying on it. |
| D5 | AR Foundation with ARKit and ARCore | Native plugins per platform | One API for both phone platforms, and the Unity AR ecosystem. |
| D6 | New Input System (`Keyboard`, `Touchscreen`, `XRController`) | Legacy Input Manager | The XR input path and the new system go together. Legacy input is deprecated for new work. |
| D7 | GameObjects for v0.1 visuals, then instancing | Instancing from day one | Simpler to debug. Instancing added where measurements require it. |
| D8 | Visuals as plain classes behind `VisualBase`; features as a shared bus | MonoBehaviour per visual | Visuals are easy to add, test and switch. Engine-free core is easy to test. |
| D9 | In-headset UI: world-space canvas with ray input (UI Toolkit or uGUI) | Floating hand menus, voice | To be decided in M1 after a prototype on Quest. |
| D10 | Repository is private until licensing of music and references is reviewed | Public from day one | Confirmed by the owner (2026-11-26). |
| D11 | Demo music is licensed under PolyForm Noncommercial 1.0.0 | Other licences; no bundled music | Owner decision (2026-11-26). Not applied to the sample recordings. Their tags stay in [LICENSING.md](LICENSING.md). The app code is PolyForm Noncommercial 1.0.0 as of 2026-12-09 ([LICENSE](../LICENSE)). |
| D12 | iPhone music comes from user-chosen files; Apple Music is not supported | Apple Music through other means | Owner asked for best judgment (2026-11-26). Third-party apps cannot analyse DRM-protected tracks. |

---

## 16. Open questions

**Answered by the owner on 2026-11-26.** Items 1 to 5 below are decided. The repository stays private. Device targets are confirmed as in §2. The 2026-11-26 note that demo music is PolyForm Noncommercial 1.0.0 was not applied to the sample recordings ([LICENSING.md](LICENSING.md)). The move to URP at M1 is approved. iPhone music comes from user-chosen files, and Apple Music is not supported. The app code is PolyForm Noncommercial 1.0.0 ([LICENSE](../LICENSE)). Still open: the name (item 6).

The original questions follow for the record.

1. **Visibility:** keep the repository private, or make it public later?
2. **Device targets:** the plan assumes Quest 3, iPhone 12 or later on iOS 15 or later, and Pixel 7 or later or Galaxy S22 or later for ARCore. Confirm or change.
3. **Demo music:** which tracks may we bundle? Royalty-free or owned tracks are needed for demos and screenshots.
4. **Render pipeline:** is it fine to move to URP at M1 if the effects need it?
5. **Apple Music:** if DRM tracks cannot be visualized, is a file-import path acceptable for iPhone users?
6. **Name:** "XR Music Viz" is a working title.

---

## 17. Glossary

- **Band:** one log-spaced frequency range in the analysis (48 by default).
- **Flux:** how much the band levels rose since the last frame. Used as onset strength.
- **Pulse:** a beat envelope that rises on each beat and decays.
- **Immersive:** a fully virtual scene in the headset.
- **Passthrough:** the headset's camera view of the room, drawn behind the visuals.
- **AR:** the phone camera feed with the visuals placed in the room.
