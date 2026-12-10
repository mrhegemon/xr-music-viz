# Gap analysis

Written on 2026-12-09 for the branch `clau/scenes-ui-icon-readme`. It covers the app as a whole and each of its 59 scenes.

## What it is based on

- **The app.** Six audits (interface, headset and phone AR, rendering, audio, release readiness, docs and tests) produced 148 findings. After the changes on this branch each one was checked again against the code and marked fixed, partly fixed, open, or waiting on a decision. The full list is under [App findings](#app-findings).
- **The scenes.** Every scene was scored from 1 to 10 by a reviewer who looked at Unity renders and read the code. The 45 scenes that existed were reviewed before the changes and again after. The 14 added scenes were reviewed once they existed. Scenes that scored 6 or lower in the second review were reworked and scored again from fresh renders; the new scenes went through two improvement rounds. Each score comes from a reviewer who saw only the renders and the code, never an earlier score.
- **What it cannot tell you.** Nothing here ran on a Quest, an Android XR headset, an iPhone or an Android phone. Renders come from the Unity editor on a Mac. Passthrough compositing, headset comfort, Quest frame time and touch input on a phone are judged from code only. Findings tagged **device** need that look.

## Where it stands

| App findings | Count |
|---|---|
| Fixed | 47 |
| Partly fixed | 44 |
| Open | 38 |
| Waiting on a decision | 19 |
| Total | 148 |

51 of the fixed and partly fixed findings still need a phone or headset to confirm. 14 of the decisions concern the headset.

Scenes: the average score went from 3.0 to 6.7. Before, 45 scenes scored 5 or lower and 0 scored 7 or higher. Now 0 score 5 or lower and 39 score 7 or higher. 14 of the 59 scenes are new.

## What changed on this branch

- **Scenes.** All 45 existing scenes were reworked and fourteen were added: Aurora Veil, Spiral Galaxy, Ripple Pool, Resonance Orb, Silk Waves, Portal Rings, Mandala, Beat Fireworks, Skyline Equalizer, Phosphor Scope, Laser Hall, Flow Storm, Crystal Garden and Halftone Pulse. The last six were written to fill gaps the catalog review found: a classic equaliser, an oscilloscope, a room-sized laser show, a dense particle flow, lit solid crystals and a flat print look. The main fixes were framing (several scenes were mostly empty frame or hung straight overhead; a scene can now declare the box it really fills, and the flat-screen camera fits that box, so wide scenes fill a landscape window), brightness and size, and audio mapping: scenes now follow smoothed onset envelopes instead of one-frame beat flags. Particle and halo shaders now ship from `Resources`: the audit found that the built-in particle shaders were probably left out of player builds, which would draw particles as opaque squares.
- **Controls on screens.** The on-screen panel is rebuilt in UI Toolkit: a dock, a scene browser, a Look panel, a source list, a first-run hint with a flashing-light notice, and remembered choices. It replaces the IMGUI panel, which probably received no clicks or taps under the Input System. Phone touch handling was fixed.
- **Look.** Backdrops are Solid, Gradient, Synthwave, Stars and Passthrough. The room floor is anchored in the room, and the camera framing is per scene.
- **Audio.** The analyzer runs on a fixed 22 ms hop. Beats come from spectral onsets with a 0.32 s refractory period and a floor on bass and mid so a held chord does not fire. Each range has its own gain ceiling, the tempo readout is a median that expires after 3 s, and the microphone is requested when it is picked.
- **Icon and README.** There is an app icon for desktop, Android and iOS, and the README is rewritten with real renders.
- **Tests.** A PlayMode sweep ticks every scene, shader compile tests, analyzer replay tests, and a check on the stage tilt.

## Waiting on a decision

These were left alone on purpose.

**Bundled music.** Two of the seven tracks are tagged all rights reserved and one is non-commercial. A bundled track autoplays at launch and nothing in the app credits the artists beyond title and artist name. Replace the set, get permission, or accept the risk; until then do not share a build. Findings RELEASE-1, AUDIO-8, DT-8.

**The headset panel and hand interaction** (`Assets/XrMusicViz/Runtime/App/Hands/`). This round's changes do not touch that folder, so the panel looks and behaves as before. The audits found these problems there. Each needs the owner's approval before anyone edits that folder:

- the panel sets no render order, so a button can sort behind its own background (UI-2, critical);
- the panel reads like a debug readout, with an ASCII meter and state labels (UI-12);
- it cannot hide or fade, has no previous-scene button, and has no transport (XR-M4, UI-3, UI-11);
- controllers stop working while the hand subsystem runs (UI-10, XR-9), and a stray pinch can press a button (UI-M7);
- there is no focus handling, so the Quest system gesture can press panel buttons (RELEASE-5);
- fingertip dots draw white instead of teal (RENDER-M9).

Two earlier decisions still stand: no press lockout beyond the per-button 0.35 s cooldown and the 12 mm re-arm, and the panel still moves back when it is more than 1.3 m from the eye or more than 75 cm below it. Neither has been tried on a headset.

**Where the scene hangs on a headset.** It sits 2 m up and 0.25 m ahead of the start position. That forces a steep look up, puts it above a normal ceiling, and leaves creature scenes and the grab handles out of arm's reach (UI-1, XR-2, UI-5, XR-5, UI-M3). Flat and AR views were moved; the headset anchor was not. This round did change what a headset shows: the 59-scene cycle, new backdrops and floor rings, Spectrogram Panel, Radial Bars and the ground scenes turned to face the viewer, a different analyzer, 4x MSAA with HDR off, and a floor that re-anchors on recentre. None of it was seen on a Quest.

**Release setup.** Signing, version numbers and store packaging (RELEASE-3), the unused CAMERA permission, the launcher in recents and the missing privacy-policy URL (RELEASE-4), and the device serials, team ID and old branches that would travel with a shared repository (DT-14).

## Needs a device

These changes are made but only a phone or headset can confirm them.

- **Quest.** Particle and halo shaders over passthrough (alpha is blended separately, but `XrSoftGlow.shader` is unchanged), the effect of HDR off and 4x MSAA on cost and look, the room floor anchoring and the Synthwave floor, and frame time. The tick times in the renders are from a Mac editor and are not a Quest budget.
- **Phone AR.** The AR pose input (ARInputManager is now created), the stage tilt sign (fixed from a derivation and a check in `CoreChecks`), the camera background switching with the backdrop, touch targets at 44 units, and the microphone prompt flow.
- **Android XR.** Hand tracking needs a HAND_TRACKING runtime permission that the app never requests (RELEASE-M2, XR-M1).

## Biggest open gaps

Nothing below waits on a decision.

1. **System audio on Android and Quest is offered but does not work.** The capture needs a foreground service, the C# call to the Java capture never gets samples back, and the source still shows in the list (AUDIO-4, RELEASE-6, RENDER-2, RENDER-M3, UI-M2). The README says so. Hiding it on those platforms is a one-line change but alters the headset source cycle.
2. **There is no way to play your own music.** The StreamingAssets loader exists and is switched off in the scene, and there is no picker or import (AUDIO-M3, UI-M6).
3. **No flash limiter or reduced-motion mode.** Calm drops beat flags, and screens show a one-time notice, but nothing limits flash rate and the headset gets no notice (RELEASE-14, XR-M5, UI-18, AUDIO-M4).
4. **Beat detection is better, not solved.** On six bundled tracks, 25 to 38% of detected bass beats miss a best-fit tempo grid, steady broadband noise still fires about 100 bass beats a minute, and visuals get no beat clock or tempo confidence (AUDIO-6, AUDIO-12).
5. **The headset has less than the screens.** It steps forward through 59 scenes with no browser, remembers nothing between launches, and its panel updates twice a second (UI-3, UI-6, XR-18, AUDIO-10). Some of that is the Hands code above and some is app code that could change.
6. **Tests miss the real scene and the headset.** No test runs `Main.unity`, the headset panel's press and placement rules, `XrModeDetector`, `PassthroughBootstrap` or the backdrops, and there is no CI (DT-3, DT-9, DT-11, DT-M4).
7. **Release hygiene.** The Unity splash screen is on, there is no thermal or frame-rate management, ARCore depth is marked required although unused, builds are development builds signed with debug keys, and a startup exception leaves a dead scene with no message (RELEASE-11, RELEASE-15, RELEASE-16, RELEASE-3, RELEASE-13).
8. **Docs.** `docs/NOTES.md` and `docs/PLAN.md` now open with a note that they describe an earlier app (34 scenes, no bundled tracks) and that the README and this file win where they disagree, but their bodies are still old. `docs/` also holds older material that nothing links to (DT-7, DT-13).

## App findings

Every finding from the six audits, with where it stands now. **Fixed** means changed on this branch and checked with tests,
renders or the desktop player on a Mac. **· device** marks a state that still needs a look on a phone or headset.
**Owner** means it waits for a decision or an approval. Cited files are named without line numbers because those drift.

### Interface

| # | Finding | Severity | State | Where it stands |
|---|---|---|---|---|
| UI-1 | The visual hangs almost straight overhead, so flat players see little or none of it. | critical | Partly · device | Fixed for flat and AR (MusicVizApp.View.cs). Headset still 2 m overhead (MusicVizApp.View.cs; Main.unity; owner call). No first-pose re-place or frustum test. |
| UI-2 | Headset panel sets no render order, so buttons can sort behind its own background. | critical | Owner | Hands/ deliberately unchanged: fill and plates still have no sortingOrder (Hands/WorldSpaceHud.cs). Needs owner approval, then a headset or multi-angle check. |
| UI-M1 | On-screen IMGUI panel likely receives no clicks or taps under Input System only. | critical | Fixed · device | The IMGUI panel is deleted and the controls are UI Toolkit (Ui/ScreenUi.cs), which the Input System supports. A built desktop player drove them with a virtual mouse and keyboard and passed all 15 checks of its UI self-test, in the desktop layout and with the phone layout. Taps on a real phone are untried. |
| UI-3 | Visuals are reachable mainly by one-way cycling, with no index, categories or picker. | high | Partly · device | Screens: prev/next, category browser, shuffle, auto, 'n of N' (Ui/ScreenUi.cs). Headset Visual and controller B still step forward only through 53 (MusicVizApp.cs). No favourites. |
| UI-4 | The mic is never requested, and blind Source cycling skips it or opens capture prompts. | high | Partly · device | The screen picker requests the mic when chosen and the notice clears on refusal; picking system audio again retries after a refused prompt. S, controller A and headset Source still blind-cycle. |
| UI-5 | Grab and two-hand scale cannot be reached at the shipped stage height. | high | Owner | Reach test and midpoint snap unchanged (Hands/ChandelierManipulator.cs); stage still 2 m up (Main.unity); nothing resets scale. |
| UI-8 | Virtual backdrops put head-locked scenery in VR. | high | Fixed · device | The synthwave grid is now drawn in room coordinates, so it no longer slides with the viewer (XrFloor.shader), and the room floor is re-anchored whenever the stage is placed or recentred (MusicVizApp.View.cs PlaceStage). Not seen on a headset. |
| UI-9 | Phone AR shows the headset panel too, and it does not respond to touch. | high | Fixed · device | World HUD is visible and ticked only for Immersive (MusicVizApp.cs); flat case asserted (AppSmokeTests.cs). Confirm on a phone. |
| UI-M2 | Android and Quest system-audio capture likely cannot start without a foreground service. | high | Open · device | Unchanged: getMediaProjection with no service (LoopbackCapture.java; AndroidManifest.xml) while targeting SDK 34 (ProjectSettings.asset). README now says it does not work yet. |
| UI-10 | Controllers cannot use the headset panel while the hand subsystem runs. | medium | Owner | Unchanged: controllers are sampled only when hand tracking is not running (Hands/HandsPointer.cs). Hands/ edits need owner approval. |
| UI-11 | No playback controls, and tracks are shown as file names. | medium | Partly · device | Screens have play/pause, prev/next, desktop volume, title and artist (Ui/ScreenUi.cs; MusicVizApp.Controls.cs). Headset has no transport and shows 'Clip (file)' (MusicVizApp.cs; ClipInput.cs). |
| UI-12 | Headset panel reads like a debug readout. | medium | Owner | Hands/WorldSpaceHud.cs unchanged and the ASCII meter remains (Core/MusicReadout.cs). A redesign needs owner approval. |
| UI-13 | The UI cannot be hidden. | medium | Partly · device | Screens hide with H, button, tap and idle fade (MusicVizApp.cs; Ui/ScreenUi.cs; MusicVizApp.View.cs). Headset panel still cannot hide or fade (owner). |
| UI-14 | Weak, inconsistent action feedback, including Recenter behaving differently by input. | medium | Partly · device | Visual-name toast added (Ui/ScreenUi.cs). No sound or haptics. R and Menu silently respect Pin (MusicVizApp.cs) while Recenter buttons unpin (MusicVizApp.cs; MusicVizApp.Controls.cs). |
| UI-15 | Screen panel is small on desktop, with small touch targets and weak camera contrast. | medium | Partly · device | Phone buttons and segments are now 44 units (about 7 mm); desktop keeps 38. Not tried on a phone. |
| UI-16 | Loopback status is permanent noise on some platforms and unhelpful on others. | medium | Partly | Shown only while system audio is selected (MusicVizApp.Controls.cs), but it is a bare state label with no next step. MacLoopbackCapture.cs still cite missing docs/loopback-audio.md. |
| UI-6 | Nothing is remembered between launches. | medium | Partly · device | Desktop and phone save and restore visual, palette, backdrop, feel, volume, auto and source (MusicVizApp.Controls.cs). Headset saves and restores nothing (MusicVizApp.Controls.cs). |
| UI-7 | No first-run guidance on gestures, keys or controller buttons. | medium | Partly · device | Screens show a one-time hint with a flash warning (Ui/ScreenUi.cs; MusicVizApp.Controls.cs). No help control recalls it; headset has no gesture or controller legend. |
| UI-M3 | Hand-reactive visuals are largely out of reach in a headset. | medium | Owner | Stage still 2 m up (Main.unity); flock reach 1.25 m (Core/FlockCreatures.cs), Tendril Quartet now 0.9 m (Core/TonandiCreatures.cs). Needs the owner's headset placement decision. |
| UI-M4 | Touch cannot play with interactive visuals and switches away from them instead. | medium | Fixed · device | A held finger drives the creature pointer as a pinch (MusicVizApp.View.cs), creature drags do not orbit, and a tap only toggles controls. |
| UI-M5 | No failure or no-sound state, worst in the headset. | medium | Partly · device | Screens show mic and system-audio notices (MusicVizApp.Controls.cs). Unavailable sources only log (MusicVizApp.cs), silence is unexplained, and the headset shows only a state label (MusicVizApp.cs). |
| UI-M6 | No way to play your own music. | medium | Open · device | No picker or import. StreamingAssets loading exists (MusicVizApp.cs) but is off in the scene (Assets/Scenes/Main.unity). |
| UI-M7 | Headset buttons can fire unintentionally from pokes at any angle or stray pinches. | medium | Owner | Poke window and ray-click rules unchanged (Hands/WorldSpaceHud.cs). Any entry-direction rule is the owner's call. |
| UI-M8 | Synthwave sun renders as a slab rather than a disc. | medium | Fixed | Now a quad facing the viewer with a disc shader (Look/BackgroundController.cs; Resources/XrSun.shader). |
| UI-17 | Passthrough, Pin and Recenter appear to do nothing on flat players. | low | Fixed | Passthrough removed on flat (MusicVizApp.Controls.cs; MusicVizApp.cs), no Pin button, Recentre resets the orbit (MusicVizApp.View.cs). The G key still toggles an invisible pin. |
| UI-18 | Calm is not a real reduced-motion mode; no text size or photosensitivity warning. | low | Partly | Calm now drops beat flags (Core/MusicReadout.cs) and the screens' first-run hint warns about flashing (Core/HudCopy.cs). Constant spin, text-size setting and headset notice are still missing. |

### Headset and phone AR

| # | Finding | Severity | State | Where it stands |
|---|---|---|---|---|
| XR-1 | Desktop and flat-phone views are almost empty because the stage sits above the frame. | critical | Fixed | Flat uses a fixed pivot and fitted orbit camera with drag and zoom (MusicVizApp.View.cs), with head tracking disabled (MusicVizApp.cs). |
| XR-3 | Phone AR never starts device-pose tracking because no ARInputManager exists. | critical | Fixed · device | ConfigureForAugmented now creates ARInputManager, even with an existing session (PassthroughBootstrap.cs). Confirm on a real iPhone and Android phone. |
| XR-M8 | Player builds likely strip particle shaders, giving opaque squares and solid bloom spheres. | critical | Fixed · device | Particle, line and halo shaders now ship from Resources (VisualUtil.cs), and every referenced XrMusicViz shader name exists. Confirm the look in a player build. |
| XR-2 | Headset anchor forces near-vertical neck extension and sits above normal ceilings. | high | Owner | Still 2 m up, 0.25 ahead (MusicVizApp.View.cs; Main.unity). StageLayout.cs comment says in front, but only AR uses it. New overhead tilt (MusicVizApp.View.cs) needs a headset check. |
| XR-4 | The VR room cue is glued to the head. | high | Fixed · device | The floor rings wait for a head pose before anchoring (VrRoomCue.FollowHead) and re-anchor on every placement and recentre. Not seen on a headset. |
| XR-5 | Grab and two-hand scale cannot reach the stage. | high | Owner | Unchanged (Hands/ChandelierManipulator.cs). Needs distance grab or a reachable handle, approved by the owner. |
| XR-7 | Quest and phone builds render with anti-aliasing off. | high | Fixed · device | Android and iPhone default quality level now uses 4x MSAA (QualitySettings.asset), HDR off (MusicVizApp.cs). Quest frame time is unmeasured. |
| XR-8 | Phone AR cannot place, move or scale the visuals. | high | Partly · device | Visuals now placed ahead by size (MusicVizApp.View.cs) with Recentre (MusicVizApp.Controls.cs). Still no tap placement, drag or pinch scale; pinch zooms flat only (MusicVizApp.View.cs). |
| XR-M1 | Android XR hands likely never work because HAND_TRACKING permission is never requested. | high | Open · device | Hand tracking is enabled (Editor/ProjectSetup.cs) but the only runtime request is microphone (MicrophoneInput.cs); no HAND_TRACKING string exists in project code or manifest. |
| XR-10 | Stage anchor is sampled before tracking is valid and never corrected. | medium | Partly · device | The room floor now waits for a head pose and re-anchors on recentre. The stage itself is still placed during a fixed 1.5 s window with no pose check (MusicVizApp.cs; MusicVizApp.View.cs PlaceStage). |
| XR-11 | Desktop mouse interaction happens at a point that is never on screen. | medium | Fixed | The pointer is now a camera ray onto a plane through the visible stage (MusicVizApp.View.cs). |
| XR-12 | Changing backdrop in phone AR likely freezes the last camera frame. | medium | Partly · device | ARCameraBackground is now switched with the camera manager (PassthroughBootstrap.cs), so a virtual backdrop in phone AR should no longer show the last camera frame. Not tried on a phone. |
| XR-14 | Synthwave backdrop has no round sun or perspective grid. | medium | Fixed | Disc-shader sun quad and a 70 m perspective floor grid (BackgroundController.cs; XrSun.shader, XrFloor.shader). |
| XR-6 | Gradient sky and Synthwave scenery are parented to the camera. | medium | Fixed · device | Sky and floor follow position only; the grid is now fixed in the room as well (XrFloor.shader). |
| XR-9 | Controllers lose ray, press and grab while the hand subsystem runs. | medium | Owner | Unchanged per-subsystem switch (Hands/HandsPointer.cs). |
| XR-M2 | Front-facing and ground-level visuals do not read from the overhead anchor. | medium | Partly · device | Spectrogram Panel and Radial Bars now tip toward the viewer (MusicVizApp.View.cs; RadialBarsVisual.cs). Wire Terrain, Meadow and Grove have no framing override yet, so stay upright overhead. |
| XR-M3 | Flocks miss normal-height hands, while Meadow and Wire Terrain react to waist-height hands. | medium | Open · device | Flock reach is unchanged at 1.25 m (FlockCreatures.cs). Filament Meadow ignores a fingertip more than 0.35 m above its top and Wire Terrain one more than 1 m from its floor, so they react only near the scene. A headset hangs the scene 2 m above the head, so a hand at normal height cannot touch any creature scene there. That comes from the headset anchor, which is an owner decision, not from the creature code. |
| XR-M4 | The headset HUD cannot be hidden or faded. | medium | Owner | Hands/ unchanged; SetVisible (Hands/WorldSpaceHud.cs) is called only by startup and capture code (MusicVizApp.cs; MusicVizApp.UiCapture.cs). |
| XR-M5 | No flash limiter or first-launch photosensitivity notice. | medium | Partly | Screens' first-run hint now warns (HudCopy.cs), Calm drops beat flags (MusicReadout.cs), beat spacing is 0.32 s (SpectrumAnalyzer.cs). Still no flash limiter; headset gets no notice. |
| XR-M9 | The headset never restores the saved source, so the first bundled track (tagged all rights reserved) plays on every headset run, and the panel shows only its file name: no title, artist or volume. | medium | Owner | Part of the headset panel (Runtime/App/Hands), which was left alone. The README and docs/LICENSING.md describe it. |
| XR-13 | The headset lectern HUD can appear in phone AR, where it cannot be pressed. | low | Fixed · device | World HUD is enabled and ticked only for Immersive (MusicVizApp.cs). |
| XR-15 | Controller ray uses the grip pose instead of the aim pose. | low | Owner | Device pose read is unchanged (Hands/HandsPointer.cs). |
| XR-16 | Docs and stills show placement and framing that do not ship. | low | Partly · device | The README states the placement as it ships: overhead in a headset, in front of the camera in phone AR, orbiting on a desktop. docs/tonandi/README.md now warns that its pages describe the first version, and catalog.md there still lists the old 1.75 m and 0.85 m placement. There is no headset still of the default view. |
| XR-17 | Passthrough is assumed on every non-AR XR runtime. | low | Open · device | Offered and defaulted on non-Flat runtimes (MusicVizApp.Controls.cs; MusicVizApp.cs) with no camera-running check; PassthroughActive is unused (PassthroughBootstrap.cs). |
| XR-18 | Placement, scale, pin and comfort choices are forgotten every launch. | low | Partly · device | Screens persist feel, backdrop, visual and palette (MusicVizApp.Controls.cs). Stage scale, pin and offset are not saved, and the headset persists nothing (MusicVizApp.Controls.cs). |
| XR-M6 | Desktop and windowed visionOS offer a Passthrough backdrop with no camera. | low | Fixed | Passthrough is listed only on non-Flat surfaces (MusicVizApp.Controls.cs); B and T respect that list (MusicVizApp.cs). |
| XR-M7 | Phone AR gives no feedback when unsupported, initialising or not tracking. | low | Open · device | Nothing reads ARSession.state or stateChanged; PassthroughBootstrap.cs only creates the session. |

### Rendering

| # | Finding | Severity | State | Where it stands |
|---|---|---|---|---|
| RENDER-1 | Particle shaders were stripped from player builds, so particles drew as opaque white. | critical | Fixed · device | Shader lookups now resolve to shipped Resources shaders (VisualUtil.cs). ShaderTests checks compile errors only, not inclusion. Needs a player or headset look. |
| RENDER-3 | Visual teardowns could destroy the shared Bar material when particle shaders were missing. | critical | Fixed | Owned materials are always new instances (VisualUtil.cs; CreatureDraw.cs). VisualSweepTests.cs asserts the shared material survives; compiles, not run by me. |
| RENDER-2 | Android and Quest loopback samples never return from Java, so capture reads silence. | high | Open · device | AndroidLoopbackCapture.cs still passes a C# array to readFloats, which is not copied back; loopback files are unchanged. |
| RENDER-5 | Quest and phones rendered with no anti-aliasing. | high | Fixed · device | Android and iPhone use quality level 2 (QualitySettings.asset), now 4x MSAA. Visual gain and GPU cost are unmeasured on device. |
| RENDER-6 | VR backdrops and floor were attached to the head. | high | Fixed · device | Sky follows position only and ground keeps floor height (BackgroundController.cs); room stays anchored until you walk away (VrRoomCue.cs). Comfort unchecked. |
| RENDER-M1 | Particles were opaque hard squares even where the particle shader existed. | high | Fixed | A soft additive shader without depth write (XrGlowParticle.shader) replaces Particles/Standard Unlit (VisualUtil.cs). |
| RENDER-M2 | The overhead stage and level desktop camera framed visuals badly. | high | Partly · device | Desktop camera fits each scene (MusicVizApp.View.cs), phone places it in front, headset tilts panels. Headset 2 m overhead unchanged (Main.unity): owner. |
| RENDER-M3 | Android loopback likely cannot start without a mediaProjection foreground service. | high | Open · device | AndroidManifest.xml declares no service, LoopbackCapture.java is unchanged, and target SDK stays 34 (ProjectSettings.asset). |
| RENDER-11 | Camera HDR was on although nothing used it. | medium | Fixed · device | Boot sets allowHDR false (MusicVizApp.cs), overriding the scene setting. Passthrough compositing still needs a headset check. |
| RENDER-4 | Shells, membranes and haze meant to be translucent rendered opaque. | medium | Fixed | Additive halo without depth write (VisualUtil.cs; XrHalo.shader); veil and terrain blend with ZWrite Off (XrNeuralVeil.shader; XrWireTerrain.shader). Not viewed rendered. |
| RENDER-7 | Synthwave Canopy faced away from the viewer and ignored its colours. | medium | Fixed | Rewritten with Cull Off (XrSynthwaveCanopy.shader), palette colours (SynthwaveCanopyVisual.cs) and ground framing. Not seen rendered. |
| RENDER-8 | Colours clipped above 1.0 and mesh vertex colours were not converted to linear. | medium | Partly | Tonemap (XrCommon.cginc) and linear vertex colours (CreatureDraw.cs). Remaining everywhere: Emissive exceeds 1.0 even at zero level for full channels (VisualUtil.cs). |
| RENDER-9 | Visuals and the hands log kept allocating managed memory, risking collection hitches. | medium | Partly | Crown Bars, Stem Band Layers and Particle Cascade now reuse buffers (ParticleCascadeCanopyVisual.cs). Remaining on headset: ungated hands log string every 3 s (MusicVizApp.cs). |
| RENDER-M4 | The Synthwave sun reused the sky gradient and was barely visible. | medium | Fixed | The sun now has its own shader and material (BackgroundController.cs; XrSun.shader). Not viewed rendered. |
| RENDER-M5 | The world HUD stayed visible outside immersive mode. | medium | Fixed · device | The headset panel is visible only in an Immersive session, and the hand interaction updates only there or while the panel is visible (MusicVizApp.cs). Not checked on a phone. |
| RENDER-10 | Several scenes used one renderer per bar or bead and broke the draw budget. | low | Fixed · device | Merged meshes: PillarFieldVisual.cs, MultiRingSpectrumVisual.cs, TieredHaloVisual.cs, WaveCurtainVisual.cs. Frame time is unprofiled. |
| RENDER-12 | Dense organisms rebuilt large meshes on the main thread every frame. | low | Fixed · device | Static meshes are now posed in vertex shaders (TonandiDraw.cs; FilamentMeadowVisual.cs). Lumen Trail still uploads about 3,800 vertices (LumenTrailVisual.cs). Unprofiled. |
| RENDER-13 | Additive glows may composite weakly over passthrough. | low | Partly · device | New shaders blend alpha separately (XrHalo.shader; XrGlowParticle.shader). XrSoftGlow.shader, still used by GlowHalos and hand dots, is unchanged. Compare on headset. |
| RENDER-M6 | Crown Bars, Stem Band Layers and Particle Cascade exceeded the draw budget. | low | Fixed | All three draw merged meshes: CrownBarsVisual.cs, StemBandLayersVisual.cs, ParticleCascadeCanopyVisual.cs. The last was rewritten during this pass. |
| RENDER-M7 | Ribbon strands thinned to nothing when seen edge-on. | low | Fixed | Ribbons turn toward the camera (XrGlowRibbon.shader), and RibbonMesh users receive that material (CreatureDraw.cs). |
| RENDER-M8 | The IMGUI on-screen HUD allocated on every OnGUI event. | low | Fixed | ScreenControlHud.cs is deleted; the UI Toolkit screen refreshes its state only when something changed (MusicVizApp.Controls.cs). |
| RENDER-M9 | Headset fingertip dots and ray cursors render white instead of teal. | low | Owner | Hands code is unchanged pending approval (WorldSpaceHud.cs) and XrSoftGlow.shader still ignores _Color. A shader-only fix outside Hands/ is possible. |

### Audio

| # | Finding | Severity | State | Where it stands |
|---|---|---|---|---|
| AUDIO-1 | Feel gain fed back into analyzer state, pinning bands at maximum. | critical | Fixed | Smoothed bands and peaks are private (SpectrumAnalyzer.cs). A replay of the bundled tracks at Live averages bass 0.71, not pinned. Test added in SpectrumAnalyzerTests.cs. |
| AUDIO-3 | The app never asked for the microphone, and a missing or denied mic was invisible. | high | Partly · device | Screens request the microphone when it is picked, and the notice clears if the request is refused (MicrophoneInput.RequestPermission callback). The headset cycle still skips the ungranted mic, and there is no blocked or missing-device message. |
| AUDIO-4 | Broken Android and Quest loopback is still selectable and raises a capture prompt. | high | Open · device | Still added to sources (MusicVizApp.cs) and listed as System audio (MusicVizApp.Controls.cs); capture code and manifest unchanged. |
| AUDIO-5 | One global gain and a fixed floor buried treble and flattened dynamics. | high | Fixed · device | Per-range ceilings (SpectrumAnalyzer.cs). A replay of the bundled tracks: Lose You at -20 dB keeps treble 0.17 and 91 treble beats/minute (was 0.04, none). Mic levels need device. |
| AUDIO-6 | Beat detection over-fired and did not look for onsets. | high | Partly | Flux onsets, 0.32 s refractory, and a 0.1 floor on bass and mid onsets so a held chord no longer fires (it did 120-150 times a minute at 72-120 fps). Replay: 72-121 bass beats a minute on the bundled tracks (was 112-158), but 25-38% miss a best-fit tempo grid on six tracks, and steady broadband noise such as mic hiss still fires about 100 bass beats a minute. |
| AUDIO-7 | Choosing music was a one-way cycle with no track controls. | high | Partly · device | Screens have previous, play, next, volume and a source list (ScreenUi.cs). Headset still only cycles; tracks loop without auto-advance (ClipInput.cs). |
| AUDIO-8 | Bundled tracks are not cleared for distribution and the app shows no licence credits. | high | Owner | DemoTracks.cs unchanged: two all-rights-reserved, one non-commercial. UI shows only title and artist. README.md now lists licences. Replacement or permission is the owner's call. |
| AUDIO-M1 | One-frame beat flags drove continuous size, colour and particle rate. | high | Partly | Audit-listed scenes now use envelopes or triggers (AudioFeatures.cs). Remaining: Crimson Branch ring radius and, negligibly, Lumen Trail width (TonandiCreatures.cs). |
| AUDIO-M2 | Phone AR could never get the microphone. | high | Fixed · device | Phone AR uses the screen UI (DevicePresentation.cs) and picking Microphone requests access (MusicVizApp.Controls.cs). Unverified on a phone; loopback there remains broken (audio-4). |
| AUDIO-10 | Tempo readout jumped, never expired, and the meter updated only twice a second. | medium | Partly · device | Median with 3 s expiry (MusicReadout.cs); replay shows about two or fewer large jumps a minute. Screen meters update per frame; headset panel still 0.5 s (MusicVizApp.cs). |
| AUDIO-11 | Interrupted or dead input is neither recovered from nor shown. | medium | Partly · device | Only the mic restarts after a pause (MusicVizApp.Controls.cs). No audio-route or focus handling and no silence hint on any surface. |
| AUDIO-12 | The feature set handed to visuals was too thin. | medium | Partly | Added per-range hit envelopes, slow energy and a silence flag (AudioFeatures.cs). Still no beat clock or tempo confidence for visuals. |
| AUDIO-2 | The waveform was half-wave rectified, aliased and untriggered. | medium | Fixed | Apply clamps to -1..1 (MusicReadout.cs); FillWaveform starts at a rising zero crossing and block-averages (SpectrumAnalyzer.cs). |
| AUDIO-9 | Flux and per-band beats depended on frame rate and were nearly dead at headset rates. | medium | Fixed | Fixed 22 ms hop (SpectrumAnalyzer.cs) and time-based history (BeatDetector.cs). A replay of the bundled tracks: mean flux 0.095 at 30 fps, 0.081 at 120; 30 fps catches somewhat fewer beats. |
| AUDIO-M3 | There is no way to play your own music file. | medium | Open | The StreamingAssets loader is still off (Main.unity) and no file picker or import was added. |
| AUDIO-M4 | Calm did not calm beat reactions, and there was no flash limiter or reduced motion. | medium | Partly · device | Calm now clears all beat flags (MusicReadout.cs). Still no flash rate limiter or reduced-motion option on any surface. |
| AUDIO-M5 | Low bands duplicated a single FFT bin and moved in clumps. | medium | Fixed | Narrow bands now interpolate between bins at their own centre (SpectrumAnalyzer.cs). |
| AUDIO-M6 | Offline previews fed visuals inputs the analyzer never produces. | medium | Partly | New GalleryCapture.cs plays real tracks through the app's analyzer. GroveStill.cs still uses synthetic features. |
| AUDIO-13 | Clips load synchronously on first play and are never unloaded. | low | Open · device | ClipInput.cs still calls LoadAudioData inline and nothing calls UnloadAudioData; preload stays off (ProjectSetup.cs). |
| AUDIO-14 | iOS and visionOS always showed a Loopback unsupported line. | low | Fixed | The notice appears only while system audio is selected (MusicVizApp.Controls.cs), and unsupported platforms do not list it (MusicVizApp.cs). |
| AUDIO-15 | Audio-to-visual latency is unmeasured and cannot be adjusted. | low | Open · device | No offset setting or measurement was added; saved settings (MusicVizApp.Controls.cs) include no latency value. |
| AUDIO-M7 | Rms and Centroid were unsmoothed and jittered. | low | Fixed | Both now pass through attack and release followers (SpectrumAnalyzer.cs). |
| AUDIO-M8 | The demo signal allocated an array for every sample. | low | Fixed | Partials are now a static array (SyntheticInput.cs). |
| AUDIO-M9 | Bundled MP3s are re-encoded to lossy ADPCM. | low | Open | ProjectSetup.cs still sets AudioCompressionFormat.ADPCM. |

### Release

| # | Finding | Severity | State | Where it stands |
|---|---|---|---|---|
| RELEASE-1 | Bundled music is not cleared for distribution and CC BY tracks play uncredited. | critical | Owner | DemoTracks.cs unchanged and the first track still autoplays. No credits or About view. Needs the owner's licensing decision. |
| RELEASE-M1 | Device builds did not contain the particle shaders. | critical | Fixed · device | Replaced by shaders that ship from Resources (VisualUtil.cs). Confirm in a player or headset build. |
| RELEASE-2 | The app never requested microphone permission and silently skipped the mic. | high | Partly · device | Desktop and phone request the microphone when it is picked and clear the notice on refusal. The headset cycle still skips it silently, and nothing tells the listener how to allow it after a permanent refusal. |
| RELEASE-3 | No publishable release build: debug-signed, development by default, APK only, fixed version. | high | Owner | Quest build script unchanged (QuestBuild.cs default to development). Signing, versioning and store packaging need owner decisions. |
| RELEASE-4 | Quest compliance gaps: unused CAMERA, launcher kept in recents, external install, no privacy URL. | high | Open | AndroidManifest.xml keeps CAMERA; excludeFromRecents is only on the loopback activity; ProjectSettings.asset unchanged. A public privacy URL is the owner's. |
| RELEASE-5 | No focus handling, and the Quest system gesture can press panel buttons. | high | Owner | Hands/ is unchanged pending approval and no focus handler exists. Only a pause hook that saves choices and restarts the mic was added (MusicVizApp.Controls.cs). |
| RELEASE-6 | Android and Quest loopback lacks the required foreground service but is still offered. | high | Open · device | No service in AndroidManifest.xml; source still listed (MusicVizApp.cs). Hiding it needs no headset. README.md now says it does not work. |
| RELEASE-9 | No app icon on any platform and no store art. | high | Partly · device | Icons assigned for desktop, Android and iOS (ProjectSetup.cs; ProjectSettings.asset). visionOS slot is empty; no store art or screenshots. |
| RELEASE-M2 | Android XR hand-tracking permission is never requested. | high | Open · device | The only runtime request is still the microphone (MicrophoneInput.cs); no HAND_TRACKING permission appears in Runtime, Core or Editor code. |
| RELEASE-10 | Debug logs and an intent-driven capture tour ship in release builds. | medium | Open | Capture launch runs in every build (MusicVizApp.cs), export remains (MusicVizApp.UiCapture.cs), hands log ungated (MusicVizApp.cs). Only the new self-test is gated. |
| RELEASE-11 | No battery, thermal or frame-rate management. | medium | Open · device | No target frame rate, thermal step-down or foveation; the screen never sleeps (MusicVizApp.cs). Only the 4x MSAA part was done (render-5). |
| RELEASE-12 | Nothing the user chooses is remembered between launches. | medium | Partly | Desktop and phone restore source, visual, palette, background, feel, volume and auto (MusicVizApp.Controls.cs). Headset restores nothing; pin and scale are not saved. |
| RELEASE-14 | The promised flash limiter and photosensitivity notice do not exist. | medium | Partly · device | Desktop and phone now show a one-time 12-second flash hint (HudCopy.cs; ScreenUi.cs). No rate limiter anywhere and no headset notice. |
| RELEASE-15 | Launch shows the Unity splash with no passthrough loading screen. | medium | Open · device | ProjectSettings.asset still enables the splash screen and Unity logo. |
| RELEASE-16 | Phone AR requires ARCore Depth although depth is unused. | medium | Open | ARCoreSettings.asset are both still Required. Depth can become Optional now; whether AR itself is required is the owner's call. |
| RELEASE-7 | Menu Build Quest APK keeps whatever XR profile the last build left. | medium | Open | QuestBuild.cs calls BuildApk without applying the Quest profile; only the batch path runs ProjectSetup.Apply. |
| RELEASE-8 | Android XR builds request face, eye and scene permissions the app never uses. | medium | Open · device | ProjectSetup.cs still enables every OpenXR feature that matches an Android XR name. |
| RELEASE-M3 | Cycling sources passes through loopback and raises the capture consent. | medium | Partly · device | Screen list picks directly and loopback is never restored (MusicVizApp.Controls.cs). S key, controller button and headset Source still cycle (MusicVizApp.cs). |
| RELEASE-M4 | Music autoplays at launch with no mute, pause or volume. | medium | Partly · device | Desktop has pause and volume, phone has pause (ScreenUi.cs). Autoplay remains; headset panel has no pause or volume. |
| RELEASE-M7 | The macOS player's ad hoc signature is invalid after the build merges its Info.plist (`codesign --verify` fails), so Gatekeeper can refuse it on another Mac. | medium | Open | Found while checking the README against the build. docs/BUILDING.md gives the re-sign command. The build code was left alone. |
| RELEASE-M8 | Development builds write the build machine's IP addresses into boot.config and accept profiler and script-debugger connections. | medium | Open | All menu builds are development builds. No release build has been made. docs/BUILDING.md and the README privacy section say so. |
| RELEASE-13 | A startup exception leaves a dead scene with no explanation. | low | Open | Boot (MusicVizApp.cs) still has no try/catch, fallback or on-screen error. |
| RELEASE-17 | No Mac notarisation and no iOS microphone-denial handling. | low | Open · device | MicrophoneInput.cs still reports permission granted off Android; no notarise step was added (signing identity is the owner's). |
| RELEASE-M10 | ARCore needs Google Play Services for AR and the app shows no disclosure or install prompt of its own. | low | Open · device | Phone AR on Android depends on the ARCore package's own flow. Not checked on a phone. |
| RELEASE-M5 | README and notes misstate microphone, loopback and music licence behaviour. | low | Fixed | The README says a bundled track plays on the first run, that system audio on Android and Quest is unproven, and that the headset panel never asks for the microphone. NOTES.md no longer contradicts LICENSING.md. |
| RELEASE-M6 | Quest supportedDevices still lists the original and codename aliases. | low | Open | OpenXR Package Settings.asset is unchanged (quest, quest2, cambria, eureka, quest3s). |
| RELEASE-M9 | The screenshot and UI-capture switches (-uiCapture, -captureLookUp and the like) are read in release builds as well, not only in development builds. | low | Open | They need a command line, so a normal launch never sees them. The README lists them. |

### Docs and tests

| # | Finding | Severity | State | Where it stands |
|---|---|---|---|---|
| DT-1 | Main.unity anchors visuals almost straight overhead, and no test checks framing. | critical | Partly · device | Flat and AR reframed (MusicVizApp.View.cs); AR tilt sign corrected and now covered by CoreChecks. Headset unchanged (Main.unity; owner). No scene-level framing test; VisualSweepTests checks only the radius range and finite bounds. |
| DT-M1 | Player builds strip particle shaders, so many visuals render as flat opaque shapes. | critical | Fixed · device | Replacement shaders ship from Resources (VisualUtil.cs). The suggested test of Shader.Find names was not added; ShaderTests only compiles. Confirm on a device. |
| DT-3 | Tests skip the real scene, track import settings and most visuals. | high | Partly | All 44 EditMode and 6 PlayMode tests pass (8 Dec 2026) and the tree compiles in all four variants. VisualSweepTests ticks every catalog visual, ShaderTests compiles every shader in Resources, and two PlayMode smoke tests run the app on the demo signal, one as a headset and one on a flat screen. Still missing: a check of Main.unity's own settings, an assertion that a scene reacts to the music, and anything on the headset panel. |
| DT-4 | README pictures do not show the app. | high | Open · device | README must use real-renderer stills with the icon hero, no home-screen, concept or simulated images, plus a headset capture. Its scenes.jpg, ui-desktop.jpg and ui-browser.jpg in docs/media do not exist yet. |
| DT-10 | Performance budget is not enforced, and several visuals allocate every frame. | medium | Partly · device | Four of five cited allocators fixed; ParticleCascadeCanopyVisual.cs still allocates. GalleryCapture.cs reports triangles and allocations, but no test enforces limits; Quest not profiled. |
| DT-11 | World HUD press and placement behaviour has no tests. | medium | Open | Nothing tests press, cooldown, re-arm, pinned state or placement; AppSmokeTests.cs only checks the HUD exists and is hidden on flat. The unused-copy check was removed. |
| DT-2 | Menu builds skip their XR profile, and Android AR/XR builds leave theirs behind. | medium | Open | Unchanged in the scripts: QuestBuild only swaps the launcher manifest, and AndroidArBuild restores only the manifest after applying ARCore. README and docs/BUILDING.md now say which builds apply their profile and that Apply Project Setup has to run before the next Quest build. |
| DT-5 | README states things that are false, duplicated or missing. | medium | Open | README must state the bundled track starts, 53 scenes, all keys including T, folders (draft does) and launch flags (missing). Drop 'scene thumbnails' unless Resources/Thumbs exists. |
| DT-6 | README reads as an internal status log rather than a front page. | medium | Fixed | The README is a front page: what it is, quick start, controls, platforms, tests, privacy and licence. The loopback comment and status text in MacLoopbackCapture now point to docs/LOOPBACK.md. |
| DT-8 | Music licensing is unresolved, docs disagree, and there are no in-app credits. | medium | Owner | The owner has to confirm the rights or swap the tracks. Screens show title and artist (MusicVizApp.Controls.cs) but no licence notice. The README says not to share a build, and LICENSING.md lists each track's tag and says the PolyForm decision is superseded. |
| DT-9 | No CI, so nothing checks a change automatically. | medium | Open | No.github or CI config; MusicReadoutChecks still runs only from tools/EngineFreeChecks/Program.cs; results.xml, play.xml and test logs are not git-ignored. |
| DT-M6 | The player self-test (-uiSelfTest, 15 checks) drives the mouse path only. Nothing exercises touch on a phone. | medium | Open · device | docs/ui/desktop-macos.md and the README say so. The handheld layout is covered by -uiHandheld captures, not by touch events. |
| DT-12 | Adding a visual means editing parallel lists guarded by a source-text parser. | low | Open | App list (MusicVizApp.cs), VisualCatalog.CreateAll and VisualCatalogContract remain, and Core/VisualCategories.cs adds a fourth name list. |
| DT-13 | docs/ has sprawled into duplicated and orphaned material. | low | Open | asap-viz, expansion-review, loopback-audio and old media remain under docs/. README must link only current docs; keep docs/ui/images/quest-world-hud.jpg. |
| DT-14 | Device identifiers, a team ID and old branches would travel with a shared repo. | low | Owner | Serials remain in docs/ui (index, quest-3, android-xr, xreal); team ID at ProjectSetup.cs and ProjectSettings.asset. Redaction before sharing and branch deletion are the owner's call. |
| DT-15 | Capture tooling is overlapping and partly broken. | low | Partly | GalleryCapture restores XR settings after crashes (GalleryCapture.cs). HandsUxCapture menu still captures nothing (HandsUxCapture.cs); UiScreenCapture restore is still SessionState-only (UiScreenCapture.cs). |
| DT-16 | Menus only make development builds, capture hooks ship everywhere, and icons were unset. | low | Partly | Icons now assigned (ProjectSetup.cs; ProjectSettings.asset). Menus still pass development: true (QuestBuild.cs), UiCaptureLaunch stays unguarded (MusicVizApp.cs), and there is no release signing. |
| DT-7 | NOTES.md and PLAN.md contradict the code but are linked as current. | low | Fixed | NOTES.md and PLAN.md open with a history banner. The lines in NOTES.md about 34 scenes, PolyForm music and no bundled tracks are corrected, and LICENSING.md says the PolyForm decision is superseded. |
| DT-M2 | GalleryCapture hangs in batch mode and can leave an XR setting flipped. | low | Fixed | Yields null instead of WaitForEndOfFrame (GalleryCapture.cs), has a 120 s watchdog and a restore marker; a 45-visual batch run finished with 0. |
| DT-M3 | Hand and head positions are logged every 3 s in every build. | low | Partly | Now only in headset or while the world HUD shows (MusicVizApp.cs), but there is still no debug guard in release (MusicVizApp.cs). |
| DT-M4 | No tests cover XrModeDetector, PassthroughBootstrap, BackgroundController or MurmurationSim. | low | Open | Search of Tests, Core checks and tools finds none; only the underlying LoaderClassification is checked (Core/CoreChecks.cs). |
| DT-M5 | The illustrations in docs/LOOPBACK.md look like screenshots but are drawn mock-ups. | low | Fixed | The heading and first line now call them illustrations. |

## Every scene

Scores are out of 10, judged from renders: "before" on the old code, "now" on this branch.
Renders are from the Unity editor on a Mac, not from a headset or phone.

| # | Scene | Group | Before | Now | Biggest gap left |
|---|---|---|---|---|---|
| 0 | Crown Bars | Spectrum | 4 | 7 | The spikes are matte, flat-shaded two-tone prisms with only a root-to-tip ramp (XrBars.shader:78-79, opaque, no inner glow) and one small dot halo … |
| 1 | Multi-Ring Spectrum | Spectrum | 3 | 7 | The outer cyan tier (2.5-16 kHz) is inert in every render. In 01-multi-ring-spectrum-app.png its bars are about 3-6 px tall against 30-60 px for … |
| 2 | Ripple Terrain | Waves | 4 | 7 | The centre crown is the muddiest part of the picture. When a kick launches (02-ripple-terrain-c.png, -app.png, -view.png) the tall narrow crest (0.15 … |
| 3 | Dual-Hub Wave Bridge | Waves | 3 | 6 | The piece is a thin strip lost in a big empty field. In 03-dual-hub-wave-bridge-app.png the bright part spans 558 x 222 px of 960 x 600 (58% x 37%) … |
| 4 | Orbital Particle Orb | Light | 4 | 7 | No depth cue, so the shell reads as a limb-lit transparent lattice rather than a solid ball. XrOrbitalOrb.shader:14-16 and 199-205 are additive with … |
| 5 | Jagged Neon Ribbons | Waves | 3 | 6 | Small, thin and mostly empty. The lit area is only about 3.7% of each still (22.4k, 21.4k, 20.6k of 576k px). In 05-jagged-neon-ribbons-app.png the … |
| 6 | Spiral Ribbons | Waves | 4 | 7 | Reads as three hairline wires rather than ribbons. Strand cores are only about 3-4 px wide (06-spiral-ribbons-a.png, scan at y=330) and the veil is … |
| 7 | Tiered Halos | Waves | 3 | 7 | The silhouette is nearly rigid, so the music shows as light rather than as motion. Radii are constants (TieredHaloVisual.cs:262). The kick hop is … |
| 8 | Pulse Starburst | Light | 4 | 7 | The needles have no luminous mass around them, so they read as vector line-art on a dark ground rather than light. In 08-pulse-starburst-app.png the … |
| 9 | Spectrogram Canopy | Spectrum | 3 | 7 | Bottom-heavy and hollow in 09-spectrogram-canopy-app.png and -view.png. The 30 to 150 degree arc (columns about 21 to 31, roughly 2.4 to 15 kHz) has … |
| 10 | Pillar Field | Spectrum | 2 | 7 | The pillars are lit opaque blocks, not light, and the field stands on nothing. Only the beacon and the small sparks glow (the glow mesh has just 49 … |
| 11 | Synthwave Canopy | Spectrum | 1 | 7 | The mountain silhouettes are as random as they are musical. SynthwaveCanopyVisual.cs:160-161 and :175 multiply each 2x2-cell block by a hash of … |
| 12 | Circular Wave Halo | Waves | 4 | 7 | The rest state is thin (12-circular-wave-halo-b.png). Between kicks the only strong element is the 2.5 px coral live ring. The ripple copies are 1-2 … |
| 13 | Sphere Wave Cage | Waves | 5 | 7 | The outline stops being a sphere. The spectrum swell (+20% radius, SphereWaveCageVisual.cs:268), the kick ring's swell (another +20% where it passes … |
| 14 | Hard-Cut Burst | Spectrum | 3 | 6 | Reads as flat pastel cut-outs, not light. 41-44% of lit pixels in 14-hard-cut-burst-a/b.png and 54-55% in -c/-app/-view.png have a clipped channel … |
| 15 | Bloom Nova | Light | 3 | 6 | The subject is too small for the canvas. In 15-bloom-nova-app.png the lit star (core, needles, loops) is a disc of about 110 px radius in a 960x600 … |
| 16 | Stem Band Layers | Light | 3 | 7 | The wall body, the largest shape, reads as dim brick-brown fabric rather than light. Its front face samples RGB (103,42,84) over a (52,7,57) backdrop … |
| 17 | Feedback Trail Vortex | Light | 4 | 6 | The six arm heads are flat, hard-edged blocks. In 17-feedback-trail-vortex-view.png the orange head near (570,172) and the blue head near (620,300) … |
| 18 | Particle Cascade Canopy | Light | 4 | 6 | The pour never lands for loud jets, which is the root cause of 'top-heavy' and of the canopy being only a skirt. … |
| 19 | Aurora Ribbon Bloom | Waves | 3 | 7 | Mid-luminance and tone-on-tone, so it reads as soft satin more than as light. In 19-aurora-ribbon-bloom-app.png 72% of the flower's pixels are below … |
| 20 | Radial Bars | Spectrum | 3 | 6 | The rays barely emit light, so the sun reads as a flat vector diagram rather than neon. The per-ray halo (RadialBarsVisual.cs:162-163: radius … |
| 21 | Spectrogram Panel | Spectrum | 3 | 6 | The right ~40% of the wall is dead. In 21-spectrogram-panel-app.png the waterfall's covered share per fifth of the width is 58/60/64/19/7%. The first … |
| 22 | Filament Meadow | Creatures | 5 | 7 | Dense bright core, sparse dim rim. Blades fall from 0.56 m to 0.28 m tall with radius at uniform root density (TonandiCreatures.cs:239). Blade light … |
| 23 | Crimson Branch | Creatures | 2 | 6 | The wood is flat, matte tubing that never emits light. Only the buds glow. Wood colour is a ramp value times 0.7-1.05 plus a pulse tint … |
| 24 | Tendril Quartet | Creatures | 3 | 7 | Small, flat and left-heavy. CenterZ spans only 0.18 m across a row about 2.3 m wide (TonandiCreatures.cs:734), so in 24-tendril-quartet-app.png the … |
| 25 | Lumen Trail | Creatures | 2 | 6 | Small and sparse in 25-lumen-trail-app.png: the figure spans 56% x 42% of the frame (x 224-757, y 164-414) and only about 4.8% of pixels are lit … |
| 26 | Wire Terrain | Creatures | 4 | 7 | The outer thirds of the sheet are a flat shelf of thin red lines. In 26-wire-terrain-app.png (x about 205-300 and 660-755, roughly a third of the … |
| 27 | Neural Veil | Creatures | 3 | 6 | Too faint and fine: it is the dimmest picture in the set. In 27-neural-veil-app.png the links are 1-2 px hair lines at about luminance 40-70 over a … |
| 28 | Tónandi Grove | Creatures | 4 | 8 | No hero; everything is small. In 28-tónandi-grove-app.png the jellyfish quartet is only about 160x90 px of the 960x600 frame (x 398-562, y 125-215) … |
| 29 | Crystal Drops | Mobiles | 3 | 7 | The glass is a single opaque skin of flat-shaded facets (XrCrystalDrops.shader:11 Queue Geometry/Opaque, :143 alpha 1; a random tone per face at … |
| 30 | Helix Lanterns | Mobiles | 2 | 6 | Thin, narrow column in a mostly empty frame. In 30-helix-lanterns-app.png the helix spans x 367-588 of 960 (23% of the width, 78% of the height). … |
| 31 | Pendulum Crown | Mobiles | 2 | 6 | Sparse and wiry, with little visual mass. Only 1.9% of 31-pendulum-crown-app.png is lit (luminance above 95), against 5.7% for Crystal Drops and 9.2% … |
| 32 | Arc Lattice | Mobiles | 4 | 7 | Hairline wire with no body or glow. Everything is 1-2 px strands plus a few dots, and a strand's soft surround cannot spill beyond its own thin quad … |
| 33 | Lotus Canopy | Mobiles | 3 | 7 | The 'canopy' is eight outline-only leaves. Runtime/Visuals/LotusCanopyVisual.cs:316-343 and 359 draw them as 6.5 mm and 11 mm ribbons whose alpha … |
| 34 | Comet Halo | Mobiles | 2 | 7 | Thin and sparse. In 34-comet-halo-app.png the lit content is 491x228 px of 960x600 (51% x 38%), and 288x122 (30% x 20%) in the stills, with wide dead … |
| 35 | Rain Veil | Mobiles | 2 | 6 | The music moves the streaks but not the form. Band level only sets per-drop speed (0.55-2.45 m/s), length (0.11-0.47 m) and brightness (0.55-1.0) at … |
| 36 | Kaleidoscope Fan | Spectrum | 3 | 7 | Panes are flat tints with a rim, worst on the outer ring. In 36-kaleidoscope-fan-app.png the 12 cyan hexagon gems (about 22 px across, in mirrored … |
| 37 | Gyro Gimbal | Mobiles | 3 | 7 | The solid rings read as painted copper next to the neon light. In 37-gyro-gimbal-app.png the hoop is a matte burnt orange (R 255 falling to 162 … |
| 38 | Constellation Mobile | Mobiles | 3 | 7 | Delicate and sparse, with no body. In 38-constellation-mobile-app/-a/-b/-c the figure links are 1-2 px hairlines at alpha 0.24+0.2*level and … |
| 39 | Wave Curtain | Waves | 2 | 7 | 39-wave-curtain-app.png: the curtain fills only the middle 48% of the frame width (x 252-718 of 960) and 53% of the height (y 121-440 of 600). About … |
| 40 | Chroma Flower | Mobiles | 2 | 7 | Shallow depth, and a lone object in a void. Face-on (40-chroma-flower-app.png and -view.png) the three whorls flatten into a layered 2D rosette. The … |
| 41 | Spore Flock | Creatures | 2 | 6 | Evenly sprinkled stamps with no hierarchy or focal point. Every spore is the same ring+nucleus+halo, and the size spread is only 2x (grain 0.72-1.42 … |
| 42 | Lantern School | Creatures | 2 | 6 | In 42-lantern-school-app.png the school covers only 434x279 px of 960x600 (45% x 46%, lit pixels 7.8% of the frame). Its light centroid sits at x=553 … |
| 43 | Kite Swarm | Creatures | 2 | 6 | Flat, one size, one plane. The kites sit in a slab about 0.5 m deep against about 2.4 m wide (z = 0.26 - 0.2x^2 plus or minus 0.1 … |
| 44 | Firefly Drift | Creatures | 1 | 6 | The kick is not legible as an event. 180 fireflies each blink on their own clock (FlockCreatures.cs:594-599, roughly 100-180 random ignitions a … |
| 45 | Aurora Veil | Waves | new | 7 | 45-aurora-veil-app.png: the veil is a low band floating in a big empty purple field. Lit pixels span x 165-818 (68% of the width) and y 175-377 (34% … |
| 46 | Spiral Galaxy | Light | new | 7 | Glitter more than glow. The arms and outer disc are carried by about 7,200 near-identical sprites and the gas layer is too faint to bind them. At … |
| 47 | Ripple Pool | Waves | new | 7 | Thin line-art with little body: the water is only lines on empty backdrop. In 47-ripple-pool-app.png about 10% of the pool's bounding box is brighter … |
| 48 | Resonance Orb | Light | new | 7 | The namesake beat ring is the weakest read. Its light is exp(-(19*rings)^2) (XrResonanceOrbField.cginc:72), about 5 degrees wide (roughly 7 cm on the … |
| 49 | Silk Waves | Waves | new | 6 | Small and sparse in the app view. The cloth is 504 x 232 px (52% x 39% of (preview)) and only ~5% of the pixels carry any light, so most of the frame … |
| 50 | Portal Rings | Light | new | 7 | The app view has no headroom. In 50-portal-rings-app.png warm ring pixels already sit on row 0 (the outer hexagon apex is 8 px wide there and cut by … |
| 51 | Mandala | Light | new | 7 | The outer two thirds of the disc is low-key, so it reads as neon line art rather than light. In 51-mandala-view.png the petal band (0.64-1.0 m) has … |
| 52 | Beat Fireworks | Light | new | 7 | The show is small and leaves most of the frame unused. In 52-beat-fireworks-app.png the biggest burst is 132 px of 960 wide (14%), 99.7% of all the … |
| 53 | Skyline Equalizer | Spectrum | new | 7 | It is a wide, short strip in a 16:10 frame. In the app view the grid fills about 85% of the width but only about 35% of the height (47% with the … |
| 54 | Phosphor Scope | Waves | new | 7 | The X-Y loop is the weakest element and misses its own comment ('turns like a rose instead of tangling like yarn'). In c, app and view its 12 ghosts … |
| 55 | Laser Hall | Light | new | 6 | The beam-end spots are the weak point. Each of the 36 beams ends in a large, soft, elongated oval that lands on nothing (there is no wall or ceiling … |
| 56 | Flow Storm | Light | new | 7 | Reactivity is gentle and mostly local. Lights move about 3-6 cm/s along the lanes (up to roughly 20 cm/s in the vortex shear), so the three stills … |
| 57 | Crystal Garden | Spectrum | new | 7 | The spires read as a bouquet of coloured pencils or crayons more than gems. All 48 are the same hexagonal prism with the same 16% taper, the same tip … |
| 58 | Halftone Pulse | Waves | new | 7 | It reads as an LED dot-matrix equaliser more than a screen-printed halftone poster. Tone is two-level: tiny field dots against one block of big dots. … |

### 0. Crown Bars

**Was:** The treble end is dead: about a quarter of the ring is 4 cm brown-olive dots (00-crown-bars-a/b/c, right side), so the crown looks half built. Treble and bass also meet at a hard colour seam … It is a bar chart bent into a circle, not a crown: identical square sticks, no band or base ring, no tips or jewels, flat unlit faces, and near bars cover far ones.

**Now:** A jewelled crown: 64 gem-pointed spikes on a lattice circlet carry the spectrum mirrored (bass at the far side, treble at the front), a gem floating at each peak, with four arches to an orb. A kick races two sparks round the band while the crown dips and springs back; mids run beads up the arches and highs glint in the jewels and pendants.

**Open:**
- The spikes are matte, flat-shaded two-tone prisms with only a root-to-tip ramp (XrBars.shader:78-79, opaque, no inner glow) and one small dot halo per tip (CrownBarsVisual.cs:218, radius 0.042 m). In …
- A wide, low object (about 1.7 m across, 0.9 m tall) is framed by a 1.04 m sphere (CrownBarsVisual.cs:84), so 00-crown-bars-app.png has it filling only 471 x 340 px of 960 x 600 (49% x 57%) with the top 150 px empty, and …
- The kick reads as soft pale discs rather than light racing round the band: in 00-crown-bars-c.png (and the app and view renders of the same instant) the sparks show as roughly 30 px haze blobs near (390,252) and …
- The treble half is close to static stubs. Shape() (CrownBarsVisual.cs:447) applies a further power of 1.4 to levels the analyzer has already curved by 1.35, so a band at 0.3 becomes a 0.14 m spike. The near-side cyan …

### 1. Multi-Ring Spectrum

**Was:** MultiRingSpectrumVisual.cs:62 uses i % 4 (bar index) where the ring index was meant, so every ring carries a fixed 0.7/0.8/0.9/1.0 sawtooth that fights the spectrum. The stills look like a ragged … Bars up to 0.85 m long on shelves only 0.15 m apart interpenetrate into one thicket; the four rings cannot be told apart (01-multi-ring-spectrum-a and -c).

**Now:** A four-tier amphitheatre facing the viewer: front to back 40-150 Hz, 150-600 Hz, 0.6-2.5 kHz and 2.5-16 kHz, each with 32 mirrored bars, peak caps and its own hue. A kick leaves the centre stage and climbs the tiers in turn, each tier lip flashes with the hits in its range, and highs throw sparks off the upper rows.

**Open:**
- The outer cyan tier (2.5-16 kHz) is inert in every render. In 01-multi-ring-spectrum-app.png its bars are about 3-6 px tall against 30-60 px for orange and pink (column profiles at x=215 and x=300 show the cap sitting …
- Small, top-light footprint. In app.png the fan covers 65% x 40% of the frame (x 172-796, y 199-441) and the top third (y < 199) is empty gradient; view.png is 53% x 30%; stills a-c only 39% x 21% because the glow bounds …
- Little mass or glow, so it is clean and pleasant rather than striking. The terraces are only a 1.6 cm lip line plus a faint 15 cm fading skirt (strength about 0.07-0.2 between hits, :191-192), and the bars and caps are …
- The treble onset cue is almost invisible: sparks are 1.6-3.2 cm glows (:248), roughly 5 px dots at 32-48% luma on a 7.6% backdrop in still b, and they launch from the dormant top tiers, so a TrebleBeat reads as a few …

### 2. Ripple Terrain

**Was:** Nothing ripples: no wave ever travels outward. Fixed 3- and 7-lobe sines are scaled by this frame's levels, so it churns like a screensaver and a kick is an 8 cm dip (RippleTerrainVisual.cs:50-52). Centre tangle: up to about 0.5 m of displacement on rings 12-50 cm in radius, with 48 segments, turns the middle into a spiky magenta scribble (02-ripple-terrain-a and -c).

**Now:** A round landscape of contour rings, spokes and a faint skin (Ground, one draw call). Kicks send tall crests rolling out from the middle, mid hits send narrower faster ones, recent bass swells underneath, a mirrored spectrum raises mountains at the rim (bass far, treble near) and treble sparks rising motes; silence gives slow low ripples.

**Open:**
- The centre crown is the muddiest part of the picture. When a kick launches (02-ripple-terrain-c.png, -app.png, -view.png) the tall narrow crest (0.15 m high, 0.085 m wide …
- The wire is thin and dim, most of all between kicks. Rings are about 2 px wide (app, x=480 profile: 2 px, peak (60,162,223)). On a flat screen they are clamped to the 1.4 px floor, which multiplies their alpha by …
- The beat is a local event. Only features.Beat launches a crest (RippleTerrainVisual.cs:141), gated by the bass detector's 2.0 sigma threshold and 0.32 s refractory (Assets/XrMusicViz/Core/SpectrumAnalyzer.cs:51). …
- The mountain rim does not read as a spectrum. The static crag term (shader:67, 0.78 + 0.22 sin(13 theta + 2 sin 5 theta) + 0.08 sin(31 theta + 19 q)) gives it a fixed busy outline that masks band shapes (a, b, c, app). …

### 3. Dual-Hub Wave Bridge

**Was:** Lopsided by construction: the right hub, its rings and half the bridge run on treble and sit dim sage/olive and nearly flat, so it looks half broken (all three stills). No beat: the hub pulse is computed then discarded (DualHubWaveBridgeVisual.cs:70, 100), so the hubs never kick. It is a 'wave bridge' that ignores features.Waveform; the strands are synthetic sines …

**Now:** Two identical portals joined by the real waveform, mirrored about mid-span and pinned at both ends (wide bass strand, voice, two fine treble threads), with a mirrored spectrum hanging under the deck. Each beat swells the portals and fires a packet from each end that collides mid-span in a ring and sparks; mids turn the portal dashes and treble throws glints; silence is a calm sine with an occasional packet.

**Open:**
- The piece is a thin strip lost in a big empty field. In 03-dual-hub-wave-bridge-app.png the bright part spans 558 x 222 px of 960 x 600 (58% x 37%), only about 2.3% of pixels are lit (luma>70), with about 175 px of …
- The central voice trace is a dense, grainy comb. In all three stills (03-...-a/b/c.png) its bright core reverses direction every 7 to 8 px (36 to 39 turns across the 271 central columns), on top of a thick orange low …
- The spectrum on the hangers is lopsided. In all three stills the centre ~30% of the span (the top of the band range) stays at 10 to 21 px deep while the towers reach 72 to 76 px, so about 14 of the 48 hangers are a …
- The portals are hairline outlines with little body: the only fill is a 0.2 m soft sprite (line 371), and the hub spectrum ring wobbles by 0.095 on a 0.215 radius (line 362, about 44%), so in 03-...-a.png it reads as a …

### 4. Orbital Particle Orb

**Was:** The particle system stays at the origin while core, loops and rings sit at y = -0.35, so the 'orbital' particles are a fountain above the orb (OrbitalParticleOrbVisual.cs:32 vs 38; all three stills). There is no orb and nothing orbits: the core is a flat cyan disc, and the particles are specks under 2 cm flying straight out with streaks.

**Now:** A particle shell around a soft hot core, with three precessing particle belts, treble dust and two comets, in one draw call. Bass lights the shell's equator, treble its poles, each belt ripples with its own slice of the spectrum, mid hits speed the belts, and a kick springs the orb open and sends a wave of light outward.

**Open:**
- No depth cue, so the shell reads as a limb-lit transparent lattice rather than a solid ball. XrOrbitalOrb.shader:14-16 and 199-205 are additive with ZWrite Off, and alpha and size never depend on view depth. The near …
- Small figure in a wide, empty frame. In 04-orbital-particle-orb-app.png the bright body is about 292 x 240 px (30% of the width, 40% of the height). The shell is about 220 px across and the faint outer belts and comets …
- The biggest mass is a single hue family. In the app frame 98% of the lit light inside the shell is violet, magenta, pink or coral (15/37/33/13%), with no cyan and almost no orange. Over the whole frame about 80% is …
- The response is concentrated on the bass kick. Between kicks (04-orbital-particle-orb-a and -b) the shell is about 105 px across with a lit-pixel fraction of 0.14 and 0.11, and the two frames differ by only 0.5% mean …

### 5. Jagged Neon Ribbons

**Was:** Silence maps to full deflection: (level*2-1) pins every quiet band up to about 0.7 m off centre, so the empty parts of the spectrum become long flat tails that dominate the frame … Reads as a stock chart or circuit trace, not neon ribbons: bare lines, nearest-band sampling of 72 points from 48 bands gives stair steps, and there is no surface, taper or glow (lines 52-54).

**Now:** Neon lightning that records the song: the middle is now and every onset races out to both tips over about 1.5 s. A thick mirrored pair is the kick, a zigzag behind it the mids, a fine line in front the treble plus sparks, with a dim echo further back; silence is nearly flat with a soft heartbeat.

**Open:**
- Small, thin and mostly empty. The lit area is only about 3.7% of each still (22.4k, 21.4k, 20.6k of 576k px). In 05-jagged-neon-ribbons-app.png the strip is 54% x 35% of the frame (x220-738, y172-384), and the rest is …
- Phone portrait will waste the screen. This is inferred from the code and the landscape render, as there is no portrait render. StageLayout.FitDistance fits the 1.18 m framing sphere to the narrower side …
- 05-jagged-neon-ribbons-view.png: the band covers only 41% x 26% of the frame (1.7% lit px), with 3-5 px line cores. Face-on there is no parallax, so the five strand layers stack within about 25 px of the centreline. At …
- The glow is tight, so it reads as crisp line art rather than light. In still c at x=380 the coral core is about 6 px wide and falls to the backdrop in about 3 px. The echo hairline is a hard-edged 3 px bar (203,111,172) …

### 6. Spiral Ribbons

**Was:** Each ribbon reads one narrow band, and bands 35 and 47 are usually weak, so it is three fat tubes plus two orange/teal hairlines (SpiralRibbonVisual.cs:49-52; all stills). Nothing travels along the ribbons: each helix inflates and deflates as a rigid whole, and a kick changes only the stem colour (lines 44, 52-61).

**Now:** Three tapered ribbons of light (bass, mids, treble) wound into an hourglass. Each is a waterfall of its own recent level, so hits slide down as bulges; a beat drops a ring through the waist, which flares as it passes, and treble shakes motes off the lower coils.

**Open:**
- Reads as three hairline wires rather than ribbons. Strand cores are only about 3-4 px wide (06-spiral-ribbons-a.png, scan at y=330) and the veil is faint: the band is a thin hot hem over a haze …
- Bulges end in angular cusps that look like cut paper, not light. In 06-spiral-ribbons-app.png the orange veil ends in a pointed wedge near (560,150) and the magenta head carries a flag-shaped wedge near (420,175); the …
- App view is tight at the top and empty elsewhere. In 06-spiral-ribbons-app.png the orange head's hairline tail reaches y=15 of 600 and its bead sits at y=48, while the lowest 130 px are empty (the camera aims low for …
- The waist glow is a dusty-rose smudge rather than light. It measures about RGB (142-188, 63-109, 106-148) over a (53,8,59) backdrop in a/b/c/app, because it is a wide soft sprite of palette 0.3 at brightness 0.5-0.85 …

### 7. Tiered Halos

**Was:** It barely moves: stills a, b and c are nearly identical. Circles turning about their own axis are invisible, radius changes by at most 15 cm and a beat is a 5 cm drop (TieredHaloVisual.cs:58-63). The two biggest rings are the treble ones, permanently dim brown/olive hairlines with near-black beads, so the most prominent part is dead (all stills and the view image).

**Now:** A seven-tier chandelier (wide bass halo at the bottom, small treble halo at the top), each tier with a rim, veil and crystal fringe whose lengths are its own slice of the spectrum, tied together by bead swags. A beat drops in at the crown and flashes and bounces the tiers one by one, mids ripple the rims, highs make the crystals glint, and silence gives a calm lit idle with a faint pulse. 1 draw call, 6.3k triangles.

**Open:**
- The silhouette is nearly rigid, so the music shows as light rather than as motion. Radii are constants (TieredHaloVisual.cs:262). The kick hop is only 3 to 6 cm on a 19 cm tier spacing: impulse 1.65 at :205 into the …
- No depth cue and little body. The material is created with the default far-fade of 1 (TieredHaloVisual.cs:103), so the back and front arcs of a ring are equally bright (the base ring's back and front arcs measure 235 vs …
- The middle tiers (tiers 2 to 4, about y 260 to 350 in the stills and app view) are a dense tangle: fringes, bead swags and the neighbouring rims overlap into ticks and dots, and the violet and blue rims there sit …
- Tick is 1.305 ms, the second most expensive of 53 scenes (median 0.141 ms). About 7,900 vertices (about 440 KB) are rewritten and uploaded every frame: 324 threads and drops, 336 beads, 48 swags, 511 veil columns. That …

### 8. Pulse Starburst

**Was:** It is not a starburst: every ray has the same -33 deg elevation, so from most angles it is a fan or lampshade hanging under the ball (PulseStarburstVisual.cs:72; all stills). Bands go once round the circle, so the treble arc is short brown stubs; the burst is lopsided and the hole rotates round at about 65 deg/s (lines 52, 68; still b).

**Now:** 150 tapered needles on a sphere (bass at the equator, treble toward both poles) with tip buds, a soft core and a glint. A kick springs the bass needles, throws a shock front that lights each needle it crosses and sheds tip sparks; snares and hats jab the middle and polar needles.

**Open:**
- The needles have no luminous mass around them, so they read as vector line-art on a dark ground rather than light. In 08-pulse-starburst-app.png the glow above the backdrop is a median +105 lum at r<40 px, +56 at 40-80 …
- It is a lone object with no ambient layer: no dust, halo or far field, so depth comes only from the needle sphere. In 08-pulse-starburst-app.png nothing but gradient lies beyond r of about 200 px (measured lift about …
- The pulse reads as a gentle swell rather than a punch, and the snare is hard to see. A kick adds at most 32% needle length (PulseStarburstVisual.cs:155, shader line 74) and 20% core size (shader line 155). The lit burst …
- Many strands are hairlines with unfeathered edges, so they risk crawling while the burst spins, especially on phones without MSAA. In the app view, 10% of strands measured on right-side scans are 1 px wide and 20% are 2 …

### 9. Spectrogram Canopy

**Was:** Seen almost edge-on: in 09-a/b/c the 2.6 m panel is a sliver about 57 px tall out of 600, so no rows or beats can be read (72 degree tilt, SpectrogramCanopyVisual.cs:41). Very little contrast, so it reads as a static rainbow gradient. Glow() lights silence at 27% and clips the brightest channel above about level 0.68 (lines 68-69, VisualUtil.cs:45-48), and the 0.3 s …

**Now:** A shallow dome of 64 x 34 light cells facing the viewer: frequency runs round it (bass at the bottom, mirrored up to treble at the top, hue = frequency) and the last 2.3 s flow from crown to rim. Bass beats send full rings outward and pulse the crown lamp, mids light the ribs, onsets sparkle, and silence shows a slow three-armed swirl.

**Open:**
- Bottom-heavy and hollow in 09-spectrogram-canopy-app.png and -view.png. The 30 to 150 degree arc (columns about 21 to 31, roughly 2.4 to 15 kHz) has a mean luma lift of 12-16 over the backdrop in app (8-10 in view) …
- Tiles are flat, not light. A pixel patch of the bottom crescent in 09-spectrogram-canopy-app.png shows constant-luma plateaus with a 1 to 2 px edge. Spill is exp(-d*480)*0.35 (XrSpectrogramCanopy.shader:175), which dies …
- The colour sits in an annulus. In all four frames (a, b, c, app) the pearl covers r up to 0.2, a dark band follows at r 0.2 to 0.4 (luma lift 11-19, same place in every still), and the outer 0.2 fades to nothing …
- The crown pearl is the only smooth gradient object among flat tiles. With its concentric rings and the radial fibres converging on it, the elliptical app view (09-spectrogram-canopy-app.png) reads a little as an eye or …

### 10. Pillar Field

**Was:** PillarFieldVisual.cs:50-51 uses the raw grid distance (1 to 7) as the band index. All 148 pillars therefore show bands 1-7, 45-109 Hz, which is only 3 or 4 distinct FFT bins at 48 or 44.1 kHz. Mids … The result is a monochrome comb with a handful of heights and one or two colours across the field (10-a all blue, 10-b all purple, 10-c yellow with a cyan centre). There is no radial pattern to …

**Now:** About 440 lit pillars in 10 concentric rings seen from above: angle is frequency (mirrored, fixed hue) and each ring outward is 60 ms older, so music flows from the centre to the rim. A kick rolls across as a swell, a centre beacon flares with the bass and highs lift sparks.

**Open:**
- The pillars are lit opaque blocks, not light, and the field stands on nothing. Only the beacon and the small sparks glow (the glow mesh has just 49 slots, PillarFieldVisual.cs:29-31). Pillar roots fade to near black …
- The treble (front) half is the weak voice. Levels pass through level^1.8 (line 190) and Reach*(1-0.24*age) (line 198), so a band level of 0.3-0.4 gives only about 4-10 cm of height. That is the same size as the 7 cm …
- Treble onsets are barely visible, and several features are unused. Sparks are 0.018-0.036 m, pale cyan over cyan pillars, with a 0.7 s life (PillarFieldVisual.cs:219-253). They are 1-3 px dots in stills a-c and about a …
- The innermost ring has only 12 pillars, so it pools the spectrum into 6 groups

### 11. Synthwave Canopy

**Was:** Invisible from below. The triangle winding (SynthwaveCanopyVisual.cs:44-49) puts the front face up (+Y) while the viewer is underneath, so back-face culling removes the sheet. 11-a/b/c show only … The material is Unlit/Color, which ignores vertex colours: the per-vertex gradient built at lines 110 and 115 is thrown away and the sheet is one flat cyan (line 117). With no grid lines or shading …

**Now:** Neon-grid mountains either side of a road running to a striped sun, under a canopy of arcs and stars. The spectrum is mirrored out from the road (treble foothills, bass peaks) and flows away on a clock; beats send a lit line toward the horizon, swell the sun and throw an arc, mids light the standing arcs, hats make stars glint, and silence rolls gentle hills.

**Open:**
- The mountain silhouettes are as random as they are musical. SynthwaveCanopyVisual.cs:160-161 and :175 multiply each 2x2-cell block by a hash of 0.66-1.28 and add hash grain on top of the band level. …
- No glow on the neon. Grid and kerb lines are crisp ~1.5 px hairlines (XrSynthwaveCanopy.shader:142-145) with no halo, and the neon gain at :155 pushes colour over 1.0 so XrToneMap washes it toward white. In …
- Small and sparse for the frame. In the app view the land spans about 60-65% of the width, nothing sits above y~130 (top 20% of the frame is bare gradient), and the 'canopy' is a dome of hairline arcs and 2-4 px stars …
- Beat reaction is timid and late. Sun swell is 7.5% (SynthwaveCanopyVisual.cs:122; measured sun width 107, 110, 116 px across stills a, b, c), the beat light is one row about 1/13 s deep (:181-194) and kick arcs are 5-17 …

### 12. Circular Wave Halo

**Was:** Flat horizontal rings read as a thin plate with a slightly crinkled rim. The wiggle is a few centimetres on a 1 m radius and 12-a/b/c are practically the same picture.

**Now:** An upright circular oscilloscope (Panel placement): a mirrored, smoothed waveform ring that leaves echoes swelling outward and back in depth, 96 mirrored spectrum ticks (bass at the foot) around a pulsing heart with treble motes, and a dotted bezel. Bass swells the ring, a beat travels out as one heavy ring that lights the bezel when it arrives, and hue follows the spectral centroid. 1 draw call, 4.5k triangles.

**Open:**
- The rest state is thin (12-circular-wave-halo-b.png). Between kicks the only strong element is the 2.5 px coral live ring. The ripple copies are 1-2 px hairlines only about 11 levels above the backdrop (mean max-channel …
- Depth does not read. The echoes recede only EchoDepth=0.34 m (line 23) behind a 2.4 m disc, and the sway is 4/8 degrees (line 146). In a/b/c/app the copies look like coplanar concentric ripples on a poster, not a …
- The live ring has a pointed foot, and every echo repeats it. At the bottom pole the two mirrored halves meet in a V of roughly 65 degrees. It is visible in b at about (478,380), in a on the live ring at (480,381) and …
- Colour is cohesive but narrow. Bright pixels (value above 0.62) in all five renders are about 40-48% pink/magenta, 43-45% coral/orange, 9-14% violet and 0-1% teal. Hue follows Centroid (line 129) and sits near 0.4-0.5 …

### 13. Sphere Wave Cage

**Was:** Latitude height omits `pulse` while the meridians and the latitude radius include it (SphereWaveCageVisual.cs:93 vs 71-72 and 92), so the rings slip off the cage on beats. They also use a different …

**Now:** A tilted, turning wire globe whose meridians and latitudes come from one radius function: bass swells the equator, treble the poles, mids roll six lobes, and each beat sends a bright bulge from the south pole to the north. A smoothed waveform belt circles the equator, the knots twinkle with the highs, and a wire icosahedron core pulses with the bass. 1 draw call, 4.8k triangles.

**Open:**
- The outline stops being a sphere. The spectrum swell (+20% radius, SphereWaveCageVisual.cs:268), the kick ring's swell (another +20% where it passes, same line) and six mid lobes (up to about 7%, line 270) give a …
- The waveform belt is in the same warm orange-pink family as the equator ring it rides on. Its hue follows the centroid, which sits low on this track (lines 163, 391), and the equator ring is palette stop 0 at full …
- The line art is delicate. Strands are about 1-3 px with a small soft surround (core 9, surround 0.3, line 108). At still scale the globe is only 31% x 48% of the frame and reads as a thin sketch. Between kicks it sags …
- From below, the whole northern half is 'far side' and fades to 17% (line 108). The upper cage and the belt's back arc are faint in 13-sphere-wave-cage-view.png. The kick ring loses most of its light once it climbs past …

### 14. Hard-Cut Burst

**Was:** There is no burst. Particles spawn inside a 0.35 m sphere, move at 0.02-0.35 m/s for 0.85 s and are at most 18 mm (VisualUtil.cs:207-214), so they stay as specks inside the wheel (14-c).

**Now:** 48 hard-edged shards of light in one of five formations (sunburst, iris, twin wheels, urchin, cross), each following a band. A strong bass beat (at least 3.5 s apart, about 15 a minute on the demo tracks) snaps to the next formation in new colours with a shock ring and a spray of sparks; other beats send a faint ring, mids light the shards, hats flash the tips and bass swells the hub.

**Open:**
- Reads as flat pastel cut-outs, not light. 41-44% of lit pixels in 14-hard-cut-burst-a/b.png and 54-55% in -c/-app/-view.png have a clipped channel (coral sits at R=255 with G about 180), and 23-25% of lit pixels in the …
- The calm state, which is most of the runtime, is sparse. In -a and -b the iris is four long fans joined by a ring of small beads, around an empty disc about 180 px wide (blades start 71-122 px from the centre) holding a …
- The cut frame (-c, -app, -view) is the best moment but also the busiest. The white shock ring lies across the feet of the coral blades. Up to 220 warm and cool spark streaks overlap the lavender wheel into a furry …
- Flat in stereo. Sunburst and iris have every blade at z=0 and the cross only +/-0.07; only twin wheels (+/-0.2) and the urchin have real depth. In 14-hard-cut-burst-view.png the emblem is centred and face-on but only …

### 15. Bloom Nova

**Was:** The bloom is buried. The shells are children of the core (BloomNovaVisual.cs:41) with localScale 0.35-0.9 (lines 79-80), so three of the four sit inside it and the outer one is at most 1.5x its size. … The core is an unshaded, clipped near-white cyan disc that can nearly double in size on hits (lines 72-74), never changes colour and overpowers everything (15-c).

**Now:** A granulated star whose hue follows the spectral centroid, with a spectrum corona, 56 prominence loops covering all 48 bands, a nebula that swirls with the mids and treble sparkles. Each kick blows off a coloured ejecta shell that races out and lingers, so recent beats hang around the star as nested shells.

**Open:**
- The subject is too small for the canvas. In 15-bloom-nova-app.png the lit star (core, needles, loops) is a disc of about 110 px radius in a 960x600 frame, roughly 6% of the area, and the ~45 px-radius core is only 15% …
- The nested lingering shells described in the class comment never read. Each kick is a ~300-needle dandelion or sea urchin for about 0.35 s (app view, needles out to r~110 px). With ShellDrag 3.1 (BloomNovaVisual.cs:24) …
- The spectrum corona, the only element that lays the spectrum out in space (bass at the bottom, treble at the top), is almost invisible. It takes the photosphere hue, fades as (2-q)^3 past the crest …
- The photosphere reads as a glossy purple marble with zig-zag S-shaped highlights (three summed sines, XrBloomNova.shader:239-241) rather than granulated plasma, and it shares the backdrop's purple, so figure/ground …

### 16. Stem Band Layers

**Was:** `yaw = _spin * ... * (0.6 + energy)` (StemBandLayersVisual.cs:99) multiplies an ever-growing angle by live energy. After one minute _spin is about 2500 degrees, so a 0.05 change in energy throws a … Tiers interpenetrate into one nest (0.38 m apart, ribbons reaching up to 1.8 m radius and dropping 0.45 m; lines 55 and 113-114; 16-a/b/c). The order is also inverted: bass on top, treble at the …

**Now:** Three separate tiers with bass at the bottom: a striped wall of light, a three-strand braid and a crown of needles, each showing its own 16 bands mirrored and swelling only on its own hit. Kicks also push rings across the floor and pulses up four threads, mid hits send beads round the braid, and highs raise sparks.

**Open:**
- The wall body, the largest shape, reads as dim brick-brown fabric rather than light. Its front face samples RGB (103,42,84) over a (52,7,57) backdrop in 16-stem-band-layers-app.png and (123,60,62) over (42,6,48) in …
- Only the bass tier visibly follows the music. Across stills a, b, c the wall band's mean luma goes 42.0 / 35.7 / 50.9 (1.43x) and pixels above luma 180 go 123 / 21 / 2005. The crown region goes 32.5 / 28.6 / 31.3 and …
- The stack reads as three separate objects rather than one. The four tie threads are about 6 mm wide at 24% opacity at rest (:449, :459). In 16-stem-band-layers-app.png they are hairlines crossing a gap of roughly 100 px …
- The braid coil piles up into a knot where the toroidal helix points at the camera. This is the left end in stills a, b, c (about x 385-420, y 265-330) and in the app image (about x 325-375, y 235-290). Seven helix turns …

### 17. Feedback Trail Vortex

**Was:** FeedbackTrailField sets loop=true (VisualUtil.cs:303) on these open spiral arms, so every afterimage draws a straight chord from the tip back to the hub: the big wedge fans in 17-a/b/c and 17-view.

**Now:** A funnel receding from the viewer: six spiral history arms (bass, mid and treble pairs), a live mirrored waveform ring followed by its echoes, and spiralling motes that brighten with treble. A kick leaves a swelling that travels down every arm and flares the throat; spin is 4-15 deg/s with energy.

**Open:**
- The six arm heads are flat, hard-edged blocks. In 17-feedback-trail-vortex-view.png the orange head near (570,172) and the blue head near (620,300) stop dead, going from bright to backdrop within one pixel. In -c.png …
- The focal point does not carry the beat. The throat is a soft lavender smudge whose mean luminance barely moves (inner disc 55/49/52 across a/b/c), while pixels over luminance 200 swing 47/11/353 at the arm heads. The …
- The line work is thin and dim for a neon scene. Echo rings are 1-2 px at alpha <= 0.3 (FeedbackTrailVortexVisual.cs:372-373), only about 30 luminance levels above the backdrop in 17-feedback-trail-vortex-app.png. The …
- Face-on framing hides the depth that is the whole concept. Framing is (1.12, 0.02, LookUp 0, Panel) at FeedbackTrailVortexVisual.cs:89, so -app.png and -view.png show a flat target with the throat at the ring centre …

### 18. Particle Cascade Canopy

**Was:** Emission is saturated. 70 max particles over a 1.5 s life allows 46.7 per second, but the rate is 8+95*level, so every band above 0.41 looks the same (ParticleCascadeCanopyVisual.cs:55, :117). …

**Now:** A willow fountain from one nozzle: 32 jets in mirrored band groups whose height, thickness and rate follow their level, with a central bass plume and treble mist. A kick throws a crown of heavy drops that climbs and rains down, snares twist the jets, and every drop flies on its own.

**Open:**
- Small in frame and loosely framed. In 18-particle-cascade-canopy-a/b/c.png the fountain spans about 300 px of 960 (31%) in the middle third, with the lower third empty floor rings. In -app.png it is 460x380 px (48% x …
- Jets are dashed, not silky, and the canopy is not delivered. Drop spacing (about 1 m/s x 1/7..1/45 s = 2-14 cm, line 124) is as long as the streak (tail 0.10-0.17 s = 8-17 cm, line 137). For a jet at level 0.1 the …
- Top-heavy, and faint where the namesake pour lands. In -app.png about 82% of streak pixels sit in rows 120-260 around the crown and only about 4% below row 280, where the cascade is 1-2 px cyan/violet dashes at low …
- Tone on tone. About 89% of streak pixels in -app.png sit at hue 270-360 degrees, the same magenta-purple as the backdrop (rgb 61,11,65). Only about 6% are cyan/blue and 4% orange. Pink on purple separates by brightness …

### 19. Aurora Ribbon Bloom

**Was:** Nothing reads as aurora. Opaque 3-7 cm tubes look like a cable bundle, and a flat solid cyan ball 0.73-0.99 m across (opaque 'bloom shells', AuroraRibbonBloomVisual.cs:37, :73) is the focal point and … Coil phase is features.Time * (1 + energy) (:122). Every small change in energy is multiplied by total elapsed seconds, so after a few minutes the three coils jump randomly from frame to frame.

**Now:** A flower of fourteen translucent aurora veils rising from a glowing heart, with a bright hem and shimmering rays. Outer veils carry the low half of the spectrum and inner ones the high half (mirrored); the bloom opens as the music builds, each beat flashes the heart and sends a pulse to every tip, mids stir the sway and treble drives rays and motes.

**Open:**
- Mid-luminance and tone-on-tone, so it reads as soft satin more than as light. In 19-aurora-ribbon-bloom-app.png 72% of the flower's pixels are below 0.4 luminance, 7% above 0.6 and 2% above 0.8 (mean about 0.30 on a …
- Modest presence in frame. The bloom is 464 x 316 px of the 960 x 600 app frame (48% x 53%), 294 x 274 px in 19-aurora-ribbon-bloom-view.png (31% x 46%), and only 25-30% of the width in stills a/b/c, where side-on veils …
- Little atmosphere or parallax. Nothing glows around the veils except the heart halo (shader:114, 0.27 m radius, alpha 0.42), so the bloom sits on the backdrop like a cut-out. The 168 motes (shader:120-134) are so faint …
- The per-veil spectrum response is subtle. Length is 0.86 + 0.3*level (AuroraRibbonBloomVisual.cs:162) and width swings about +/-15%, so silhouettes move only about +/-10% between stills (blob widths 269, 236, 286 px) …

### 20. Radial Bars

**Was:** No identity of its own: it is Crown Bars (index 0) turned upside down with the trails and sparkle removed (compare 00-crown-bars-a with 20-a). The top quarter of bands (about 3.6-16 kHz) sits at or near the 2 cm minimum, so a quarter of the ring is dead brown stubs with a hard cliff next to the bass (RadialBarsVisual.cs:72, :79; 20-a/b/c).

**Now:** A face-on spectrum sun: 96 rays mirrored left and right (bass at the bottom, treble at the top) with falling peak caps and short inner reflections around a waveform circle and glowing core. A kick bumps the rays outward and throws a shock ring; highs spray sparks from the top.

**Open:**
- The rays barely emit light, so the sun reads as a flat vector diagram rather than neon. The per-ray halo (RadialBarsVisual.cs:162-163: radius 0.05+0.1*level, strength 0.04+0.2*level, centred on the ray body and drawn …
- The top third of the sun is nearly dead in all five images. The treble bands show only as a thin collar of roughly 0.1 m cyan beads at the top of every render, because Shape() = ((x-0.04)/0.94)^1.45 …
- Peak caps detach from the bars. In 20-radial-bars-a.png and -b.png the pale caps hang as a dotted smile about 0.1-0.25 m (roughly 35 px in a) below the collapsed bass rays, with empty gap between, and look like stray …
- The centre waveform ring degenerates into a lumpy 2-3 px cyan outline (inkblot or map outline) in 20-radial-bars-c.png, -app.png and -view.png, and it is the only element with no glow, so it looks pasted on. Causes …

### 21. Spectrogram Panel

**Was:** Duplicate of Spectrogram Canopy (index 9): same texture scrolling and hue-by-frequency mapping, mainly the quad's tilt differs. Opaque Unlit/Texture slab (SpectrogramPanelVisual.cs:42). In passthrough it is a black wall wherever the music is quiet, and the right quarter is permanently black (21-a/b/c).

**Now:** A curved waterfall wall about 2.3 m wide: the live spectrum along its foot pours upward into 6 s of history coloured by loudness, with quiet moments see-through and loud ones bulging forward. Each bass beat is ruled across the wall so the rhythm climbs it as a grid and flashes the 'now' rail; silence shows soft drifting ribbons.

**Open:**
- The right ~40% of the wall is dead. In 21-spectrogram-panel-app.png the waterfall's covered share per fifth of the width is 58/60/64/19/7%. The first fifth is 12-15% cream and 23-32% orange pixels; the last two fifths …
- The waterfall is soft and murky rather than crisp: 48 analyser bands interpolated across 128 columns at 25 rows/s, sampled bilinearly. Bass hits are fat, flat, soft-edged cream-orange bars with no internal detail …
- Small footprint and a dead top band. In 21-spectrogram-panel-app.png the panel's bounding box is x 221-739, y 90-461 (54% x 62% of the frame), and the live waterfall only spans y 150-365 because alpha fades out from 68% …
- Beat rules read as thin pale-peach wires rather than light: 2-3 px wide, rgb about 165-226 / 115-176 / 124-133 in app.png at x=640, unsaturated beside the heat colours. They wobble over the relief and cross the bass …

### 22. Filament Meadow

**Was:** 4.1 ms CPU per tick, the highest of any standalone visual: 5,760 blade points rebuilt and re-uploaded plus 900 flock motes every frame (report.json; FilamentMeadowVisual.cs:88-97, :136-150). Too … Pod rotation is Time.time*(20+40*Mid) (FilamentMeadowVisual.cs:117). Each change in Mid is multiplied by seconds since launch, so after a few minutes the pods strobe to random angles.

**Now:** A round meadow of about 640 camera-facing light blades on its own floor, drawn as one static 31k-vertex mesh that the vertex shader poses (sim tick about 0.07 ms, zero allocation). The spectrum is mirrored into 16 rings (bass in the centre, treble at the rim), each kick rolls a visible ring wave across the floor that leans blades outward and flashes tips, mids swell and bob the 12 lattice pods, treble hits spark …

**Open:**
- Dense bright core, sparse dim rim. Blades fall from 0.56 m to 0.28 m tall with radius at uniform root density (TonandiCreatures.cs:239). Blade light starts near black at the root (XrFilamentMeadow.shader:120), and …
- Between kicks the scene goes flat, and the reaction is brightness more than shape. Still b has mean luminance 32.6 against 42.0 (a) and 37.9 (c), and 167 pixels above lum 170 against 1570 in a. The outline (x extent and …
- The seed pods are the weakest-drawn element. Every pod is the same cage of 6 meridians and 2 rings in identical pale-pink wire (TonandiGeometry.cs:70-80), so they read as wireframe globes on sticks beside the organic …
- The kick ring is the one hard-edged vector element. It is a thin coral hoop (shader:216, half-width 0.016) lying on the floor in 22-filament-meadow-c.png and the app view. It marks the beat well but looks like a UI ring …

### 23. Crimson Branch

**Was:** Vertical limbs are practically invisible: for a vertical segment WriteSegment puts the ribbon width along Z, the view axis (CreatureDraw.cs:117-126). The three-bone trunk is a hairline while one … It is not crimson. Emissive overdrives past 2 and Hush mixes in about 60% grey-teal (CreatureDraw.cs:209-214), clipping to white-pink; even the Ember palette only reaches dusty salmon …

**Now:** A recursive sea-fan coral of about 150 curved, tapered, camera-facing branches in five levels, in forced crimson-to-coral-to-warm-white colours that bypass the palette's grey wash, rising from a soft floor glow. Each kick sends a pulse of light from the root to the tips that flashes the polyps on arrival and pulses a thin ground ring; mids open the limbs, bass sways and thickens the wood, treble flickers single …

**Open:**
- The wood is flat, matte tubing that never emits light. Only the buds glow. Wood colour is a ramp value times 0.7-1.05 plus a pulse tint (XrCrimsonBranch.shader:101-105), and the fragment shader (164-172) adds no halo …
- The ground anchor is weak. The 'pool of light' is a faint, almost static tint: in a, b and c the disc is R 105-112 against a backdrop R of 61, only +51 even on the kick in c (shader:126-134 gain 0.12 + 0.3*pulse, disc …
- Macro dynamics are shallow. The silhouette barely moves: limb scale only spans 0.86-1.10 and opening is under 0.1 rad at typical Mid (TonandiCreatures.cs:583-584), and sway is at most 4.4 cm at the tips (shader:53-54). …
- The trunk reads as a dull cut stump. It is the thickest part but the darkest and most desaturated, about (141,42,46) at x=480, y=450 in 23-crimson-branch-app.png, and it ends in a hard flat cut at y of about 453, where …

### 24. Tendril Quartet

**Was:** There are no tendrils: every strand is three collinear points (TonandiCreatures.cs:505-507), so these are flat dandelion spokes, a pale, split-up version of Pulse Starburst (index 8). The treble creature reads as a small white pill in every frame (24-a/b/c, top right): 32 spokes packed into a flat 103 degree fan seen nearly edge-on (TonandiCreatures.cs:548-552), stuck near minimum …

**Now:** Four rim-lit jellyfish in a shallow arc, each with a translucent bell (canals, oral arms, glowing core) and long tapered additive tendrils carrying a lagged travelling wave, one saturated hue each. Each creature has its own register slice with per-quarter gain so the treble one is alive too; its own hit snaps the bell shut about 25 percent, kicks it upward and sends a ripple of light down its tendrils, and the …

**Open:**
- Small, flat and left-heavy. CenterZ spans only 0.18 m across a row about 2.3 m wide (TonandiCreatures.cs:734), so in 24-tendril-quartet-app.png the four sit on one plane and read as a lineup; only pink's skirt crosses …
- Light does not leave the creatures and there is no sense of water. The only glow (part 3, XrTendrilQuartet.shader:177-183) is a dot of 0.95 x bell radius at alpha 0.1, so it cannot spill past the bell outline and the …
- The violet creature is weak on the violet backdrop of the first palette. In the app view its lit pixels have median luma 100 (p90 167) against 122-138 (p90 186-210) for the other three, and its tendrils melt into the …
- Small from below. In 24-tendril-quartet-view.png the group is about 40% x 27% of the frame and bells are 38-60 px wide (4-6% of the frame width). The orange and pink tails overlap into a hairy tangle at upper left (x …

### 25. Lumen Trail

**Was:** The idle state is nearly nothing: one fat flat-white worm about 0.7 m across with visible facets (25-a/b/c). As a catalog entry it looks broken. Strokes never break: _hasLast is never cleared on pen-up, so the next stroke is joined to the previous one by a straight chord (TonandiCreatures.cs:590, :631-647).

**Now:** Five autonomous lumens, one per register (bass fat and slow, treble thin and fast), flying Lissajous paths through a roughly 2 m volume and trailing 3 s tapered additive ribbons in fixed saturated hues. A hit in a lumen's range makes it dart, swell and burst into sparks, every kick sends a glint down all the trails, and a pinch (not mere presence) takes the nearest lumen as a pen whose strokes store width and colour …

**Open:**
- Small and sparse in 25-lumen-trail-app.png: the figure spans 56% x 42% of the frame (x 224-757, y 164-414) and only about 4.8% of pixels are lit (2.9% clearly lit), leaving the top ~27% and both sides ~22% empty above …
- The outline never answers the music. LumenTrailSim.Path (TonandiCreatures.cs:1045-1051) is a fixed Lissajous in tau; audio only changes how fast tau runs (line 1077), the width and glow laid into each sample …
- The widest ribbon is the dullest. The bass lumen's trail peaks at RGB (199,98,63), luma 117, against 179 on the magenta ribbon and 225 at the pink head, with no visible hot core, so it reads as a brown smudge on the …
- Weak bloom. The ribbon profile adds only 0.16*halo to the colour and 0.05*halo to alpha (XrLumenTrail.shader:71-72) and head halos use 0.12 alpha (line 54), so the ribbons look like neon wire with a narrow soft edge and …

### 26. Wire Terrain

**Was:** Monochrome pink-white fishnet (wire pixels from grey-pink to near white, no hue change) with only about 0.5 m of relief over 6.6 m. It reads as a sagging net or chain-link ceiling, and the diagonal …

**Now:** A spectral landscape flowing away along the floor: columns are mirrored frequency (bass in the middle), depth is time, with a new ridge laid every 45 ms from a 64x52 height texture read in the vertex shader (sim about 0.03 ms). Ridges are lines coloured by height from the palette with a distance fade and dark skirts that hide the rows behind; each kick lights its ridge so beats march to the horizon, treble glints on …

**Open:**
- The outer thirds of the sheet are a flat shelf of thin red lines. In 26-wire-terrain-app.png (x about 205-300 and 660-755, roughly a third of the sheet's width) the front ridge rises only about 9 px (y 424 to 415) while …
- No glow or body. Ridges are 1-2 px strokes (half-width 0.0033 m, XrWireTerrain.shader:89) with no halo, and the curtain under each ridge is almost black (colour gain 0.09*level, shader:100), so the peaks in …
- Hard side edges. The edge fade only drops to 45% at the last column (shader:80), so every shelf line ends in a straight diagonal cut (in the app view from about (195,440) to (330,240), and along both sides of …
- Ridges are faceted up close: 64 samples across 2.6 m (about 4 cm per segment) with no subdivision. In 26-wire-terrain-view.png the near white and blue ridges (x about 240-300 and 640-700, y about 420-520) are visibly …

### 27. Neural Veil

**Was:** Nothing reads as neural or as a veil; it looks like a bunch of wire lampshades (27-a/b/c). The 'membrane' is six copies of CreatureDraw.Orb (NeuralVeilVisual.cs:44-52, CreatureDraw.cs:234), with no … It is nearly static: a, b and c are almost the same picture. The headline response, spoke length 0.32 + 1.45*Treble (TonandiCreatures.cs:833), stays inside the core globe (radius about 0.4 m) on this …

**Now:** A draped dish of about 150 jittered neurons joined to their nearest neighbours by thin curved fibres, each cell with dendrites, larger hub cells, and 12 long tracts arching between the hubs and out to the rim. Each kick fires a signal from the centre that travels hop by hop along the links and on into the tracts, mids start signals at the rim, treble sparks single synapses and draws the tracts out further, a slow …

**Open:**
- Too faint and fine: it is the dimmest picture in the set. In 27-neural-veil-app.png the links are 1-2 px hair lines at about luminance 40-70 over a background of about 25, because idle light is only 0.20 …
- Small in frame, with large dead margins. The net spans about 453 x 285 px (47% x 48%) of the 960 x 600 app frame, 30% of the width in 27-neural-veil-view.png and 24% in stills a-c. NeuralVeilVisual.cs:20 sets the …
- No visible depth in any render. The relief is real (cells sit between z -0.21 and +0.23, plus a 0.025-0.1 ripple, TonandiCreatures.cs:1706 and :1977), but at a 4 degree look-up the dome is flat. Nothing carries depth in …
- The kick is the weakest reaction. In the stills the treble moment (a) lifts the net's light 2.9x over the quietest still (b), while the kick moment (c) lifts it only 1.3x, as a flare on the centre cell. BassHit never …

### 28. Tónandi Grove

**Was:** The net sits only about 0.07-0.6 m above eye level and spans from behind the head to 3.4 m ahead (XrDeviceBudget.cs:66, TonandiCreatures.cs:734). 28-view is a glaring ceiling: about 44% of the top … Meadow blade tips are at 1.35 m above the eyes minus a blade length that can exceed 2 m (TonandiCreatures.cs:158,174). Loud passages sweep strands past the face, seen as thick white bars in 28-view.

**Now:** The six creatures staged as one place around the viewer: the meadow underfoot with a clearing to stand in, coral ahead-left, veil ahead-right, jellyfish ahead over a dimmed far wire landscape, lumens writing overhead and 16 spectrum-coloured lanterns round the edge. Every kick starts a ring of light at the viewer's feet that rolls outward at 4 m/s; each creature takes the beat only when the ring reaches it and the …

**Open:**
- No hero; everything is small. In 28-tónandi-grove-app.png the jellyfish quartet is only about 160x90 px of the 960x600 frame (x 398-562, y 125-215) and the neural veil about 150x105 px (x 583-733, y 178-282), roughly 2% …
- The wire-terrain backdrop is the weakest piece. Brightness is cut to 0.4 (TonandiGroveVisual.cs:68), so its treble flanks come out as dull maroon horizontal lines (about rgb 65-95, 4-24, 55-107 at x 350-420 and x …
- The ring is the central idea but is weakest where it has to be read. Its light fades linearly to zero at 4.6 m (TonandiGroveVisual.cs:326), so it is at about 35-49% where it meets the jellyfish, coral and veil. Past the …
- The coral's pool of light reads as a flat dull disc. It is dark red, about rgb (100-150, 15, 30-55), with a hard circle outline, and in view.png it is huge and clipped by the left edge (x 0-150, y 300-470). In app.png …

### 29. Crystal Drops

**Was:** Nothing is crystalline. Unlit primitives render as flat discs and hexagons on sticks, like lollipops (29-a/b/c), with no facets, glints or depth.

**Now:** A three-tier chandelier (8/12/16 strands on lit rings with curved arms, candles, bead garlands and a large central pendant) of faceted, edge-lit cut glass. Each tier hears a mirrored slice of the spectrum (lows inside, highs outside), so its cords stretch and drops brighten; a kick plucks the pendant and then the tiers 80 ms apart on damped springs, mids run a light round the garlands and highs strike four-point …

**Open:**
- The glass is a single opaque skin of flat-shaded facets (XrCrystalDrops.shader:11 Queue Geometry/Opaque, :143 alpha 1; a random tone per face at CrystalDropChandelierVisual.cs:727), so the drops read as painted low-poly …
- About 330 octahedral beads of 0.012-0.021 m radius (CrystalDropChandelierVisual.cs:549-606) shrink to 1-3 px specks in 29-crystal-drops-a/b/c.png and read as confetti noise round the rings. Even in the app view the …
- From below (29-crystal-drops-view.png) the main response, strands lengthening by up to 0.17 m plus a pluck bounce of about 0.1 m, runs along the line of sight, so it shows mostly as a 7-20% change in apparent size plus …
- In 29-crystal-drops-app.png the chandelier spans x 271-687, y 106-496, only 43% x 65% of the frame, leaving about 270 px of empty plum each side. Framing radius 1.12 (CrystalDropChandelierVisual.cs:103) holds roughly …

### 30. Helix Lanterns

**Was:** No helix is visible. Nine boxes per turn with nothing connecting them read as random floating squares (30-a/b/c). Helix 2 negates the whole angle (HelixLanternVisual.cs:58-64), making it a mirror image with the opposite handedness. The two paths cross four times, pairs of lanterns merge, and it never reads as a …

**Now:** A true double helix (two same-handed ribbons 180 degrees apart, 2 turns, 1.7 m) with 16 rungs that fill from both ends with the spectrum (lows at the foot) and 16 paper lanterns lit from inside. Each kick sends a pulse up both strands in 0.6 s that flashes and swings the lanterns; mids sway them and swell the coil; highs shed sparks.

**Open:**
- Thin, narrow column in a mostly empty frame. In 30-helix-lanterns-app.png the helix spans x 367-588 of 960 (23% of the width, 78% of the height). Lanterns are about 35 px wide, strands about 6 px and rungs 2-3 px, so it …
- The ladder is dim hairlines that clutter instead of reading as a spectrum. Rungs are 0.012 m wide (HelixLanternVisual.cs:251). They are drawn at alpha 0.92 along their whole length even where unlit (:258), with a 0.36 …
- Only the kick is legible, and a quiet moment shows almost nothing. -a and -b contain no pulse (0 pixels above luminance 215, against 443 in -c, 1248 in -app and 433 in -view) and look nearly identical to each other. …
- The strand weave has no depth cue and is wrong at half the crossings. Both strands are polylines of one transparent, ZWrite-off ribbon mesh (HelixLanternVisual.cs:92; XrGlowRibbon.shader:14-15), so strand 1 (blue) is …

### 31. Pendulum Crown

**Was:** Rods never get a colour (PendulumCrownVisual.cs:47), so they render pure white and dominate. The image reads as a pile of crossed sticks and loose dots (31-a/c). The rod is fixed at 0.7 m (lines 45-46) but the bob sits at 0.62-0.97 m (lines 69-70). Bobs float up to 20 cm off their rods or get speared by them (31-b/c).

**Now:** A jewelled crown with 24 radial pendulums forming a real pendulum wave that re-aligns every 30 s, with tinted rods, glowing bobs and short trails. A kick throws every bob outward and runs light down the rods, mids send a flare round the jewels, highs shed sparks, and each bob follows its own band.

**Open:**
- Sparse and wiry, with little visual mass. Only 1.9% of 31-pendulum-crown-app.png is lit (luminance above 95), against 5.7% for Crystal Drops and 9.2% for Lotus Canopy. Only Constellation Mobile (1.8%) is as sparse. Rods …
- The pendulum wave, the scene's actual idea, is not legible. Swing is only 0.10-0.29 rad (PendulumCrownVisual.cs:129), which is +/-4-11 cm on the short near rods and +/-10-29 cm on the long far ones. Left and right pairs …
- The beat shows in light far more than in motion, and highs barely register. My simulation of the kick spring at 125 BPM (:183-199) gives a steady-state push of only about 0.08-0.09 rad, roughly 3 cm on the 0.4 m near …
- The side flanks crowd. Neighbouring pairs differ in rod length by only 3-5 cm (0.65, 0.60, 0.56, 0.52, 0.49, 0.45, 0.43, 0.40 m) while beads are 8-13 cm wide. Each flank stacks about six beads with merged halos …

### 32. Arc Lattice

**Was:** The form is essentially static: 32-a/b/c are the same cage. Lines are drawn at full palette brightness regardless of level (ArcLatticeVisual.cs:92-96), and the beat 'flare' is only a 1 to 3 cm width …

**Now:** A lantern woven from 32 curved arcs in two counter-twisting families between two beaded rings, with the spectrum and mids pushing it from a waist into a barrel. Each beat sends bright packets down every arc that kick the lower ring wide when they land, and treble onsets throw jagged sparks across the top between beads. 1 draw call, 3.7k triangles.

**Open:**
- Hairline wire with no body or glow. Everything is 1-2 px strands plus a few dots, and a strand's soft surround cannot spill beyond its own thin quad (XrRingLight.shader profile, material at ArcLatticeVisual.cs:98), so …
- Beat response is late and mostly local. The lower ring only kicks and flares when the packet lands, RunSeconds = 0.38 s after the onset (ArcLatticeVisual.cs:31, 220-225). At 120-128 BPM that is 90-120 ms before the next …
- The base is the least clean part. Four layers of arcs (front/back x two families) converge on the narrower lower ring (BottomRadius 0.55 vs a belly of about 0.9), so -a.png around x350-600, y330-440 is a dense orange …
- The packet head whitens and fattens the upper arcs (lines 316-319: up to 45% toward white, +0.016 half-width, alpha above 1). In -c.png and -app.png (x330-680, y70-200) the top third becomes milky lavender tubes and …

### 33. Lotus Canopy

**Was:** It is not a lotus. 2 cm box slabs on separate rays read as an umbrella frame or spoke wheel (33-a/b/c); petals mostly pitch downward and never cup. The heart sphere is never coloured (LotusCanopyVisual.cs:28-33), so it is a static pure-white ball and the brightest thing in the piece.

**Now:** A large lotus of cupped, veined petals in whorls of 16/12/8 around a glowing seed pod and stamens over line-drawn leaves, opening from bud to bloom with energy relative to the last 8 s or so, outer petals first. A kick flexes it and ripples light from heart to tips and leaves in 0.35 s, mids wave round the middle whorl, highs lift pollen, and petals brighten with mirrored spectrum slices.

**Open:**
- The 'canopy' is eight outline-only leaves. Runtime/Visuals/LotusCanopyVisual.cs:316-343 and 359 draw them as 6.5 mm and 11 mm ribbons whose alpha ramps from 0.1 at the root to 0.85. In 33-lotus-canopy-app.png they are …
- The seed pod and stamens, billed in the class summary as the glowing centrepiece, are barely visible. In 33-lotus-canopy-app.png only a cluster of cyan seeds about 10 px wide shows. The 5.5 mm stamen ribbons …
- The treble layer is almost invisible. Pollen halos are 1.8-3.4 cm (LotusCanopyVisual.cs:393), about 5-9 px wide quads at the app camera's ~257 px/m with a soft Gaussian core, so no pollen can be picked out in …
- The beat response is gentle. The kick flex is a 2 Hz spring (lines 141-142, 162) worth roughly 3-6 degrees at the outer whorl and 2-3 at the middle, against a 61 degree open range. The energy-driven open and close is …

### 34. Comet Halo

**Was:** It reads as neither halo nor comets: about 1.5% of the frame is lit, scattered dots with stubby tails. At the 25 deg/s base speed (CometHaloVisual.cs:54) with treble near zero, tails never form arcs … 'Trails thicken on beats' does nothing visible: line 69 adds 0.2 s of trail time only during the single frame of features.Beat, and width is untouched.

**Now:** Three tilted orbits (inner highs, middle mids, outer bass) of four comets each, with long tapered tails drawn along the orbit, thin anti-sun tails, faint orbit guides and a coloured sun. A kick sends a shock ring out that flares each orbit as it crosses, BassHit swells heads and tails, mid beats run a bead down the middle tails and treble sheds sparks.

**Open:**
- Thin and sparse. In 34-comet-halo-app.png the lit content is 491x228 px of 960x600 (51% x 38%), and 288x122 (30% x 20%) in the stills, with wide dead margins. The orbit guides are only alpha 0.11-0.24 and 0.003 m …
- The shock ring is the weakest element. In app.png and c.png it is a uniform band about 9 px wide of dusty rose (peak rgb 192,142,149, about 26% saturation), the least saturated thing in a neon scene. In a.png, about 0.6 …
- The inner (treble) orbit does not read as comets. In app.png and view.png the four cyan heads sit on a thin, bright, wire-like loop with only short faint tails (lavender tail ink TailHue 0.72 at line 39, quick (1-s)^1.2 …
- Tails are analytic arcs with the CoreRibbon profile (flat plateau plus core), so they look like tidy vector swooshes rather than gas or dust. The ion tails are ruler-straight hairlines radiating from each head (app.png …

### 35. Rain Veil

**Was:** Quiet bands fall at identical speed from phases initialised to i/36 (RainVeilVisual.cs:29, 46), so they stay locked in a ruler-straight diagonal of tiny ticks (lower left of 35-a/b/c). 36 bars 18 cm apart are not rain or a veil, only sparse neon dashes: flat 1.8 cm opaque boxes with hard ends that pop in and out at the wrap (lines 47-52).

**Now:** A folded 216-degree curtain of about 900 streaks over a pool line; mirrored sectors (bass in the centre, highs on both wings) set fall speed, length, brightness and hue. A kick sends a bright front down the curtain that splashes at the foot, mid beats drop a local shower, treble glints drops, mids move the folds, and silence is a slow drizzle with a soft front every 5 s.

**Open:**
- The music moves the streaks but not the form. Band level only sets per-drop speed (0.55-2.45 m/s), length (0.11-0.47 m) and brightness (0.55-1.0) at RainVeilVisual.cs:260-296, while the ceiling and floor stay fixed at …
- It reads as digital rain or a meteor curtain, not as a veil. 900 hairline streaks sit in a shell only 0.5 m deep (radius 1.62-2.12, line 161) with no haze or sheet behind them, so there is no body, no fold shading and …
- App view edges: the wings are near the camera, so their drops turn into large, soft, sparse blobs (35-rain-veil-app.png, x<220 and x>740) that look like loose particles beside the dense middle. The front's hairline …
- The foot of the veil is the weakest area. In 35-rain-veil-a.png (x 310-460, y 425-445) spray sprites, three spreading foot arcs and ripple rings pile into a lace-like tangle a few pixels tall. In b.png the spread arc is …

### 36. Kaleidoscope Fan

**Was:** KaleidoscopeFanVisual.cs:46 Euler(70, spin, 0) turns the disc about the world vertical, not its own normal. It tumbles, goes edge-on to a level viewer every half turn (about every 3 s) and shows … Mirroring is off by one (line 56, yaw = +/- i/12*180): two identical sticks coincide at 0 degrees (magenta and orange z-fight) and there is no stick at 180 degrees (gap at top centre in …

**Now:** A mirrored kaleidoscope facing the viewer: one 30 degree wedge of translucent glass (spectrum blades, star rings for bass, mids and highs, tumbling shards cut off at the mirrors) repeated 12 times by its own shader. A kick opens the figure and throws a 12-point star that lights the glass it crosses, highs make shards sparkle, and it turns slowly (2.5-10 deg/s).

**Open:**
- Panes are flat tints with a rim, worst on the outer ring. In 36-kaleidoscope-fan-app.png the 12 cyan hexagon gems (about 22 px across, in mirrored pairs, e.g. near x414,y35 and x455,y25) have a uniform (54,90,123) fill …
- No depth and no light spill, which is what keeps it at 7. All layers sit within 0.16 m of each other (ring +0.05, blades 0, shards -0.07, kites -0.11: KaleidoscopeFanVisual.cs:302, 331-336, 379, 407, plus the 0.12 r^2 …
- The periphery is sparse and the frame does not hold it. The 12-gon frame line (lines 435-438) measures (95,57,148) on a (48,6,52) ground, 1-2 px wide, brightness 0.35 at rest, so it is nearly invisible in app.png. …
- The spectrum fan is not legible at a glance. Four blades per wedge encode four ranges, but the bass blade is the dimmest (alpha 0.13-0.35, line 325) and the treble blade is a small ice sliver, and they sit under three …

### 37. Gyro Gimbal

**Was:** The outer treble ring never moves: GyroGimbalVisual.cs:59 Euler(50, 0, az) spins a circle drawn in XY about its own normal, which is invisible. The big ellipse is identical in 37-gyro-gimbal-a, -b … Reads as a dotted wireframe or loading spinner: 3.5-5 cm cubes with centres 9-22 cm apart, no ring surfaces, no focal core. It is not a gimbal: the rings are siblings (line 33), with no nesting or …

**Now:** A truly nested gimbal of three solid tori with axle pins around a spinning rotor and glowing core, with 64 mirrored spectrum blades on the outer ring (bass at the foot). Mids drive the middle ring and highs the inner one, a beat jolts the outer ring and bursts a shockwave that flares each ring as it passes, and silence settles the rings into one plane. 5 draw calls, 12.9k triangles.

**Open:**
- The solid rings read as painted copper next to the neon light. In 37-gyro-gimbal-app.png the hoop is a matte burnt orange (R 255 falling to 162 across a ~9 px tube) with only a ~7 px halo, while the cyan ring, core and …
- The machine barely follows the music; the lights do. Ring turn rates are 6-12 deg/s plus mid/treble kicks capped at 14 deg/s (GyroGimbalVisual.cs:251-268, commented 'Kept moderate'), and the outer ring's beat jolt is …
- The centre is a small knot while the hoop interior is mostly dark. In stills a, b, c and the app frame the middle ring is edge-on and runs straight across the core, with the cyan and rotor rings crossing it inside ~100 …
- The blades are hairlines. Half-width is 0.014 m and reach only 0.022 + 0.18 m on a 0.74 m hoop (:374-377), at ~12 px pitch in 37-gyro-gimbal-app.png. They read as a watch-bezel tick ring more than blades of light, and …

### 38. Constellation Mobile

**Was:** Not constellations: every link goes i to (i+3)%20 (ConstellationMobileVisual.cs:62), which is one single 20-edge loop zig-zagging across all tiers. It reads as tangled string or a network graph … Stars are flat 3.5-12 cm discs with no core, halo or twinkle, spaced evenly (lines 32-35), so there is no clustering, no background sky and no sense of scale.

**Now:** A hanging mobile of Orion, the Plough, Swan, Northern Crown, Cassiopeia and Lyre, each with a fixed colour and band range, twinkling halo stars and background dust. A hit in a figure's range draws its lines outward from one star behind a leading spark; a kick also swings the figures and ripples the dust, and silence draws one figure every 2.6 s.

**Open:**
- Delicate and sparse, with no body. In 38-constellation-mobile-app/-a/-b/-c the figure links are 1-2 px hairlines at alpha 0.24+0.2*level and half-width 0.0042 (ConstellationMobileVisual.cs:404,419). The Crown's faint …
- The headline gesture runs at half time. Cooldown is 0.65 s (:21) but the bass detector can fire every 0.32 s (Core/SpectrumAnalyzer.cs:51). For any kick spacing under 0.65 s (every tempo above about 92 BPM) Orion and …
- From below (38-constellation-mobile-view.png) the mobile collapses. The bright content spans 49% of the frame width but only 24% of its height. Beams and threads become end-on hairlines (the main beam is one faint …
- Two long threads cut straight through upper figures. In a/b/c and app, Cassiopeia's left thread (Tie 9, :320) runs through Orion's belt and lower half (continuous ridge along x about 378 to 305, y 189 to 398 in frame …

### 39. Wave Curtain

**Was:** No wave and no curtain: all three stills are a rigid dot matrix with under about 6 cm of displacement on a 2.2 m sheet. It looks like an LED test panel. Each column takes one unsmoothed PCM sample from the decimated waveform (WaveCurtainVisual.cs:47-56), so what motion exists is frame-to-frame noise. All 8 rows copy it, so nothing travels. The …

**Now:** A beaded curtain hanging from a rail: the spectrum (bass in the middle, mirrored) and the waveform shake the top, and the movement takes 1.35 s to fall, so every sound ripples down. A bass beat drops a bright full-width crest, hats twinkle beads toward the sides, energy sways it, and silence is a gentle breeze with a shimmer.

**Open:**
- 39-wave-curtain-app.png: the curtain fills only the middle 48% of the frame width (x 252-718 of 960) and 53% of the height (y 121-440 of 600). About 6-7% of the frame is lit, with wide dead margins left and right. …
- Between events the cloth reads as a sparse dotted lattice rather than as light. Inside the curtain's bounding box only 32-47% of pixels differ from the backdrop (15-26% clearly lit) in a, b and c. The quiet upper half …
- The lower outer hem dissolves into the purple backdrop. In b and c the lower-left corner (x 240-330, y 425-475) peaks at luminance 66-81 on a backdrop of 25 (95th percentile 43). Three things converge: the pink hem tone …
- Everything is mirrored (shader:62 uses abs(across)), including the waveform, so the left and right halves are identical. This looks staged. The paired vertical streaks in b and c read as two lamps, and the centre bass …

### 40. Chroma Flower

**Was:** ChromaFlowerVisual.cs:50 Euler(90, spin, 0) spins about the world vertical, so the flower is fully edge-on twice per turn and often just a vertical line (40-chroma-flower-a.png and -b.png … Not a flower: 5 x 2 cm square-ended box sticks poking out of a flat disc, with no petal shape, layering, curl or opening. Same idea as Kaleidoscope Fan.

**Now:** A face-on glass blossom: three whorls of 12 translucent, rim-lit spoon petals (lows outside, mids, highs inside) around a domed disc of florets, with a mirrored colour wheel drifting round it. It blooms with energy; a kick claps the outer whorl forward and rings light out from the centre, mids run a wave round the middle whorl and treble hits puff pollen.

**Open:**
- Shallow depth, and a lone object in a void. Face-on (40-chroma-flower-app.png and -view.png) the three whorls flatten into a layered 2D rosette. The whorl offsets are only 0.06/0/-0.05 m (ChromaFlowerVisual.cs:31) and …
- The beat response is modest at a glance. Across stills a/b/c the flower's width moves only 189 to 209 px (about +-5%). A kick (lines 129-135, 153) leans the outer whorl about 16 deg, which trims the face-on reach by …
- The highs are the hardest band to read. Pollen motes are 0.024-0.05 m halos (line 261), which come out as 2-5 px specks in the app frame (about 20 faint dots in app.png), so a 44-mote treble puff (line 251) barely …
- The top outer petals (lowest bass slice, first palette stop) render as a dull burnt orange-brown (app.png about x 350-580, y 57-200; the top of a.png and b.png). They are dimmer and slightly muddy next to the neon pink …

### 41. Spore Flock

**Was:** Reads as a handful of white scratches, not spores (41-spore-flock-a/b/c.png): constant-width straight strips along -velocity, with no head, soft body or path history. The flock collapses into one rigid ball. Running the committed sim for 60 s: 90 percent of agents within 0.19 m of the centroid, alignment 1.00, orbiting 1.9 m from the origin, outside its own 1.55 m …

**Now:** 48 spores (nucleus, membrane, halo and eight motes each) drift as a loose, slowly swirling cloud in six colour groups that follow six parts of the spectrum. A kick is a pressure shell that blows outward and lights spores as it passes, energy and bass set drift speed, mids stir the motes and treble sparks some of them.

**Open:**
- Evenly sprinkled stamps with no hierarchy or focal point. Every spore is the same ring+nucleus+halo, and the size spread is only 2x (grain 0.72-1.42 at FlockVisuals.cs:150). The comment there promises 'a few big ones …
- Music legibility rests on one effect, the kick pressure wave, plus treble glints. The six-band response is subtle: body size is 1+0.5*level and alpha 0.8+0.2*level (FlockVisuals.cs:151-153), so a typical group swings …
- Dim and sparse for a showcase scene. Only about 2-5% of pixels carry noticeable light (app 5.1%, view 3.6%, stills 1.8-2.8%). Halos are faint (alpha 0.08-0.28, FlockVisuals.cs:155), and periwinkle spores on the plum …
- Cool-only colour. The spore inks sample the palette at t=1.0 down to 0.45 (FlockVisuals.cs:137), so Synthwave's orange stop is never used and there is no warm accent against the plum. Whitening of up to +0.55 toward …

### 42. Lantern School

**Was:** No lanterns: no body, glow or warmth. Intended amber (255,198,89) draws as about (224,255,255); 42-lantern-school-b.png is a bundle of parallel white scratches. 36 agents collapse into one bundle (90 percent within 0.25 m, alignment 1.00) circling about 2.5 m from the origin, so it is one small object, often out of view (42-lantern-school-view.png).

**Now:** 36 paper lanterns in amber, vermilion and rose stream round a slow figure of eight, each with a ribbon of light and brightening with its own band. BassHit swells and lifts the school, a mid beat runs a glow from leader to tail, treble sheds rising embers and energy and bass set the pace.

**Open:**
- In 42-lantern-school-app.png the school covers only 434x279 px of 960x600 (45% x 46%, lit pixels 7.8% of the frame). Its light centroid sits at x=553 against a 480 centre, and the top 133 px and the left 323 px are …
- The 'school following a figure of eight' only reads as a stream in -a and -b; in -c and -app it is a lumpy bunch, so a single frame says scattered lanterns. The body is up to 0.6 m thick mid-school …
- Overlapping lanterns fuse into shapeless white-cream masses. In -app one near-white blob measures 62x40 px at (473-535, 270-310), 1691 px, versus 467 px for the largest in any still; in -c three lanterns fuse near …
- Little atmosphere or depth. Halos are 0.18 m and peak at alpha 0.08-0.22 (FlockVisuals.cs:284-285), so the lanterns do not light the gradient around them; there is no far-dimming or haze; every lantern has the same …

### 43. Kite Swarm

**Was:** No kites: no sail, tail, banking or colour. Intended coral (255,114,81) draws as about (213,244,255) (43-kite-swarm-a/b/c.png show white slats). One clump (90 percent within 0.38 m, alignment 1.00) inside a 5.2 m volume, orbiting about 2.1 m out; the headset view shows only two motes (43-kite-swarm-view.png).

**Now:** Eight two-tone diamond kites on strings from one anchor fly figures of eight in a staggered line, with trailing tails and bows; bass sits mid-line and highs on the wings. A kick is a gust that lifts the line and whips the tails, energy and bass raise the wind, mids flutter the ribbons and treble flashes the bows.

**Open:**
- Flat, one size, one plane. The kites sit in a slab about 0.5 m deep against about 2.4 m wide (z = 0.26 - 0.2x^2 plus or minus 0.1, Core/FlockCreatures.cs:199 and :517). In 43-kite-swarm-app.png the sail areas are within …
- 43-kite-swarm-view.png: the placement is Floating (FlockVisuals.cs:368), so OverheadTilt returns 0 (MusicVizApp.View.cs:123) and the sails are seen about 50 degrees off face-on from below. They foreshorten to thin …
- Sparse for something called a swarm. In 43-kite-swarm-app.png the lit warm pixels cover 4.2% of the frame, the swarm's bounding box is 47% x 62% of the frame (29% of its area), the top fifth is empty gradient and the …
- Plain surface and palette. There are only two hues (coral, gold) plus pale twine on violet, with no accent colour. Sail panels are smooth fills with hem, spine and bar only, with no billow or fold shading …

### 44. Firefly Drift

**Was:** Fireflies drawn as dashes in a tiny clump: reads as static or debris (44-firefly-drift-a/b/c.png). No point of light or glow; intended lime draws grey to white. Blink is sin(absoluteTime*(2 + 6*Treble) + i) (FlockCreatures.cs:291), so small treble changes scramble the phase as time grows. Measured mean change per frame is 0.11 at 5 s and 0.25-0.30 from 30 s …

**Now:** 180 lime-to-amber fireflies wander their own patches over grass, each blinking on its own clock and lighting the ground when low. Energy quickens blinking, bass quickens flight, a kick sends a wave of flashes across the meadow and bends the grass, and treble ignites ten at random.

**Open:**
- The kick is not legible as an event. 180 fireflies each blink on their own clock (FlockCreatures.cs:594-599, roughly 100-180 random ignitions a second at mid-to-high Energy) and every flash is the same size (halo …
- Floor pools look like dirt, not light. Lime and amber added at low alpha over the violet backdrop sum to near-grey olive and tan: measured (64,69,55), (80,70,60) and (72,70,61) against a (46,10,51) backdrop, saturation …
- The meadow is barely there. Blades = 90 (FlockVisuals.cs:533) are hairlines (half-width 0.0012-0.0082 m, alpha 0.5 fading to 0.32, lines 631-632) in one flat green with no ground plane or silhouette. In -a/-b/-c.png …
- The subject fills little of the frame. The core of the swarm (2nd-98th percentile of lit pixels) spans only 35-44 percent of the width and 25-40 percent of the height in -a/-b/-c/-app.png; the top quarter and both outer …

### 45. Aurora Veil

New. Three folding translucent curtains on a 110 degree arc (middle sheet 3.57 m across), with a crisp wavy lower edge and pink fringe in front, softer sheets behind, fine vertical rays fading into the upper palette colours, and low calm waves in silence. The spectrum runs along the arc (bass in the middle, mirrored) and sets column height and brightness, and each beat sends a swell of light and a small edge wave outward. Mids shiver the lower edge, speed the folds and sharpen the rays, while treble lights twinkling …

**Open:**
- 45-aurora-veil-app.png: the veil is a low band floating in a big empty purple field. Lit pixels span x 165-818 (68% of the width) and y 175-377 (34% of the height), with about 29% headroom above, and the light is all at …
- In the default Synthwave palette the ramp {fringe 0.95, edge 0.00, body 0.14, upper 0.45, tips 0.68} (AuroraVeilVisual.cs:210) puts orange on the lower edge and hot pink in the body. 45-aurora-veil-a/b/c.png therefore …
- The lower edge goes from bright edge to teal fringe in about 2 px (app render, column x=490: (255,223,217) to (77,172,237) over two pixels, then about 10 px of fade). It is a hard ruled outline beside otherwise …
- The violet-blue ray tips sit close to the purple gradient (tip pixels about (67,30,96) against sky (54,13,58) in the app render), so the top of every ray dissolves. In 45-aurora-veil-view.png the outer wings (left of …

### 46. Spiral Galaxy

New. A tilted barred spiral about 2.8 m across: 7,201 billboard stars turning differentially over a baked gas-and-dust haze, with a warm core, glowing star-forming knots and rayed outer stars; the arms hold their shape because young stars ride a slowly turning spiral pattern. The spectrum maps to radius (lows at the centre, highs at the rim), lifting and brightening each annulus, while bass swells the core and each beat sends a ring wave out through the disc. Mids light the gas knots and treble twinkles the outer …

**Open:**
- Glitter more than glow. The arms and outer disc are carried by about 7,200 near-identical sprites and the gas layer is too faint to bind them. At app-view scale (about 180 px/m) arm stars are 12-17 mm, so 2-3 px, and …
- The kick lights the dots but not the gas. The haze's ring term is only wave*0.17 (XrSpiralGalaxyHaze.shader:76), so each kick is a dotted ring of brightened stars with no ring of light through the continuous layer. …
- Flare stars are one glyph. There are 64 identical four-point crosses (SpiralGalaxyVisual.cs:613-637, ray code at SpiralGalaxy.shader:175-178) with no per-star rotation, ray length or colour change. In …
- The a/b/c stills show the disc at only about 30% of frame width because renderer bounds are 3.8 x 3.82 x 2.98 m (star mesh bounds hard-coded 3.2 x 1.2 x 3.2 at SpiralGalaxyVisual.cs:179, haze 3.0 x 0.4 x 3.0 at :212 …

### 47. Ripple Pool

New. A floating 1.5 m disc of fine glowing ring-and-spoke lines with no solid surface, seen from a little below, whose standing ridges follow the spectrum by radius (lows at the centre, highs at the rim). A bass hit drops a streak into the centre that throws up a splash crown and sends a big wave to the rim, while mid hits drop medium rings in the middle ground and treble hits small ones near the edge; up to 12 waves are summed on the GPU, so they interfere and decay, each voice in its own palette colour. Mids also …

**Open:**
- Thin line-art with little body: the water is only lines on empty backdrop. In 47-ripple-pool-app.png about 10% of the pool's bounding box is brighter than 25% luma and only 2% brighter than 50%, and the pool adds just …
- Steep crests tear into stair-stepped cliffs in busy moments. 47-ripple-pool-a.png (about x 480-640, y 295-370) and 47-ripple-pool-b.png (about x 450-690, y 285-380) show the bright pink crest breaking into right-angled …
- The app framing leaves most of the frame empty. In 47-ripple-pool-app.png the pool is 488 x 295 px at x 236-724, y 75-370 of 960 x 600 (51% of the width, 49% of the height), with about 25% bare margin each side and the …
- The kick has little visual mass. A beat adds a thin (about 2 px) expanding ring, a small crown (about 40 px) and a glow about 0.3 m in radius at the centre (XrRipplePool.shader:149-152, exp(-r*r*10)); the rim line …

### 48. Resonance Orb

New. A translucent, liquid orb (0.76 m radius, 10,242-vertex geosphere) drawn as fine glowing contour lines and a fresnel rim in the palette colours, with a soft hot core, a silhouette-hugging corona and a tilted orbit of 360 motes. The spectrum pushes the surface out and brightens its contours by latitude (bass at the bottom, treble at the top), while treble also drives flowing ripples, fine loops, glints and mote twinkle. Bass swells the body and core, and each beat sends a ring of light spreading across the shell …

**Open:**
- The namesake beat ring is the weakest read. Its light is exp(-(19*rings)^2) (XrResonanceOrbField.cginc:72), about 5 degrees wide (roughly 7 cm on the shell). The gain fades as life^1.5 over 0.95 s …
- Framing radius is 1.3 m (ResonanceOrbVisual.cs:86), but the mote orbit is 1.22 m plus a spread of +-0.15 m plus beat throw (XrResonanceGlow.shader:95, up to about 0.18 m per kick). Beats therefore push motes out of …
- The left and upper interior of app.png (about x 330-450, y 150-300) and the left side of view.png carry far-side contour lines (0.3 strength, cs:308) and fine treble loops (gain 0.02-0.34, cs:315) laid over the …
- The body rarely reads as a sphere. It is a lumpy rounded triangle in app.png and view.png, with bumps along the top in stills a and c. The cause is that the spectrum push, spec*(0.17+0.08*lat) …

### 49. Silk Waves

New. Silk Waves is a 3.4 m cloth of light: 36 strands of varied weight, a translucent weave and 220 drifting motes, with the palette running front to back, satin highlights sliding along the folds and glowing creases where the cloth twists. Mids deepen and quicken the big folds and the twist, while treble adds a patchy fine ripple, running glints and brighter motes. The waveform and spectrum bend the strands (each strand also glows with its own band), and every bass hit sends a sharp-fronted pulse of light and a small …

**Open:**
- Small and sparse in the app view. The cloth is 504 x 232 px (52% x 39% of (preview)) and only ~5% of the pixels carry any light, so most of the frame is empty purple. Next to the Aurora Veil and Wave Curtain app views …
- It reads as string art more than silk. The weave between the strands is almost invisible: in still c (column x=500) and in the app view, the gaps inside the cloth measure luma 28-38 against 21-35 for the backdrop, so …
- The silhouette is always the same lens. Spread, fold reach and waveform depth are all scaled by sin(along*pi) (XrSilkWaves.shader:88-107), and the movements are small: folds 9-24 cm and waveform 5-17 cm on a 3.4 m …
- Hot spot at the pinched left end. Where the strands converge the light piles up into a ~20 x 25 px near-white patch (app view x 310-330, y 245-268; 61 pixels above 245 in the app frame, 14 in still c) and the individual …

### 50. Portal Rings

New. Eighteen neon rings recede 1.6 m to a glowing six-rayed heart, mapped bass (front) to treble (back) along the palette, with motes between them and alternate rings counter-rotating a few degrees a second (Panel placement, head-on, framing radius 1.75). Each ring thickens, brightens and morphs from a circle into a star polygon with its own band: 6 points for the bass rings, 9 for the mids, 12 for the highs. A bass onset sends a bright wave inward ring by ring in about 0.75 s that blooms in the heart, treble hits …

**Open:**
- The app view has no headroom. In 50-portal-rings-app.png warm ring pixels already sit on row 0 (the outer hexagon apex is 8 px wide there and cut by about 1-2 px), while the lowest ring pixel is row 537, so 62 px are …
- The scene is line art in a void with a small focal point. Between the rings the picture is flat backdrop purple in every frame. The heart is a bright disc about 25 px in radius against a 215 px front ring (about 12% …
- The six front bass hexagons form a knot. They counter-rotate with independent phases (PortalRingsVisual.cs:178-180: alternating sign, 2.2 to 6.5 degrees per second), so after each kick they cross at arbitrary angles. …
- The inner third of the tunnel is inert. Rings 12-17 are 12-point polygons, within about 2% of a circle, and the notch depth tops out at 0.09 (lines 174-175), so they look like perfect circles in a, b and c. The star …

### 51. Mandala

New. A twelve-fold lotus mandala about 1.3 m in radius: a heart lotus and woven circles held 0.14 m in front of pearl rings, two interleaved layers of petals, a scalloped border and a mirrored spectrum crown. Kicks light and swell the heart and send a ring of light out through the petals, mids open the large petals and low-mids thicken the weave and rings, treble lights the petal tips and beads, and rotation speeds up with Energy. In silence it keeps breathing, turning slowly and sending out an occasional faint ring.

**Open:**
- The outer two thirds of the disc is low-key, so it reads as neon line art rather than light. In 51-mandala-view.png the petal band (0.64-1.0 m) has median luminance about 34/255 against a backdrop of about 13. Its p99 …
- Most of the picture barely reacts between beats. Mean brightness change from quiet frame b to kick frame c: heart +62% (42 to 69), crown +34% (19 to 25.5), but the petal zone only +11% (37.5 to 41.8), and a to b is …
- The orange under-petals read as dull brown, not gold. In 51-mandala-a.png and -b.png the leaves between the pink petals are brownish outlines (about (155,81,46) at r 0.95 m in the view render) over a dark brown fill. …
- The spectrum crown is small and fussy. Ticks grow at most 0.128 m, about 9% of the radius (MandalaVisual.cs:324), and are about 2 px wide at app scale. Eight bins are mirrored 24 times, so it reads as ornament more than …

### 52. Beat Fireworks

New. Fireworks in a roughly 3 x 2 x 1 m volume: shells with glowing heads climb, and a bass hit opens one into 150 to 240 streaked sparks (peony, chrysanthemum, willow or ringed shell, sized by beat strength) that drag, droop, twinkle and burn out. Mid hits pop small single or double rings, treble hits set off crackle stars and flare the sparks and background glints, and a low arc of 12 fountains follows the spectrum from lows on the left to highs on the right. Shell and ring openings are capped at three a second, and …

**Open:**
- The show is small and leaves most of the frame unused. In 52-beat-fireworks-app.png the biggest burst is 132 px of 960 wide (14%), 99.7% of all the light sits in the middle half of the width, and only 0.6% is in the top …
- Between kicks the show collapses to dust. 52-beat-fireworks-b.png has 62 pixels above luminance 200 and no blob brighter than about 4k light units, against 2605 pixels and a 535k blob in -c.png (total light 308k vs …
- The fountain row is lopsided. Jets 10-12, the lilac and pale-blue end of the palette, carry roughly 5-10% of the light of the left-hand jets in every render (column profiles of 52-beat-fireworks-a, -b, -c and -app). The …
- From below, the spectrum fountains stop reading as fountains. In 52-beat-fireworks-view.png the jets point away from the viewer and foreshorten into a fan of slanted dashes (left end about x 144-300, right end about x …

### 53. Skyline Equalizer

New. A 3 m wide wall of 48 columns by 20 rounded LED cells, built as one mesh and one draw call, with bass at the left and treble at the right. The columns light from the bottom up in the palette's low-to-hot gradient (orange, pink, violet, cyan in Synthwave) with crisp antialiased cells and a small halo. A paler peak cap hangs over each column and then falls, a thin lit floor line sits under the wall with a faint reflection of the lower rows, and a soft wash glows behind the middle. Each kick, detected from the rising …

**Open:**
- It is a wide, short strip in a 16:10 frame. In the app view the grid fills about 85% of the width but only about 35% of the height (47% with the reflection). The top 23% of the frame is empty, and the bottom 30% holds …
- The right quarter to third of the display lies flat. In the app view and all five stills the highs sit at 1 to 4 of 20 rows. In the app view that is everything right of about x 565, and in the stills right of about x …
- It is flat and familiar. Every layer is a camera-facing sheet at nearly the same depth, so there is no parallax or layering beyond the faint reflection and haze. The halo around lit cells is only 12 mm, so the LEDs read …
- The peak caps hang long and scatter. After a kick the bass columns drop (release 0.22 s), but the caps hang 0.55 s and then take about 1 s to fall. In stills a and b a loose confetti of cyan bricks floats at the top …

### 54. Phosphor Scope

New. Phosphor Scope is a 3.2 m curved-glass oscilloscope hung as a panel: a cyan-white beam traces the live waveform, locked to the stretch of it that lines up with the last frame so tones hold still, brightest where it moves slowly on peaks and flats. Behind it 24 phosphor ghosts cool from cyan down the palette as they thin and fade (the palette is the app Palette; Synthwave is the one seen in Unity). All of this sits over a muted 10x6 graticule with fine ticks on the centre axes, a rounded glass rim and a vectorscope …

**Open:**
- The X-Y loop is the weakest element and misses its own comment ('turns like a rose instead of tangling like yarn'). In c, app and view its 12 ghosts are snapshots taken at a smaller size. They form a multi-colour …
- Trace and loop collide, and the layout wastes space. The trace can drop 0.27 m below the centre line while the vectorscope ring tops out 0.06 m above it, so on loud frames (c, app, view) the cyan beam cuts across the …
- On a kick the live beam turns fat and soft. The core swells up to 1.9x on top of a 5x halo, a ribbon up to about 13 cm. In c and app it reads as a cyan marker pen, the white-hot core is mostly lost, and it is softer …
- Little depth and no glass body. Ghosts recede 3.5 mm each (about 10 cm in all) and the barrel is gentle. The 'glass' is a rim and lines with no dark tube face, reflection or parallax, so it is a flat wireframe HUD on a …

### 55. Laser Hall

New. Three emitters (one low at each back corner, one high at the back) each fire a fan of 12 long soft beams, a thin white-hot core inside a coloured halo, ending in a teardrop spot. Each fan carries a faint sheet of haze between its beams and dust motes drifting along them. The fans sweep slowly through the hall and change pattern every ~10 s (together, pairs, wave, halves) so the beams cross. Each hub takes its own palette stop and drifts along the ramp. Each beam is bound to a slice of the spectrum: its brightness …

**Open:**
- The beam-end spots are the weak point. Each of the 36 beams ends in a large, soft, elongated oval that lands on nothing (there is no wall or ceiling drawn), right next to razor-thin beams. They read as cotton-bud or …
- Not laser-hot, and no sense of a hall. Beams are pastel (peach, pale pink, pale blue) with soft halos and almost no white-hot core or bloom, so it reads as neon light fans rather than concert lasers. The haze sheet that …
- The response is real but calm. Levels rise in 0.1 s and fall in 0.4 s, and the kick eases up over about 0.2 s and down over about 0.6 s. Beam reach only varies from 3.5 to 5 m and brightness has a 0.22 floor, so the …
- App view framing is only fair. The fans make an M shape that leaves the bottom centre (apart from the app's floor rings) and the top corners empty, roughly a fifth of the frame. The outer orange beams are cropped by the …

### 56. Flow Storm

New. A 3 m wide nebula of about 16,000 tiny additive lights in one mesh and one draw call: a streaming current of beaded comet strands is bent into a long S by three slow vortices, and the big one on the left has a soft glowing heart and four spiral arms running into its eye. Colour comes from the palette by speed (slow and dim at the first stop, fast toward the last), with big faint bokeh lights for depth. Energy sets the flow speed (a drift at 45% density and lower brightness in silence). The mids slowly deepen the …

**Open:**
- Reactivity is gentle and mostly local. Lights move about 3-6 cm/s along the lanes (up to roughly 20 cm/s in the vortex shear), so the three stills are the same picture to within a few pixels. The only big change is the …
- The 'star trails' are strings of discrete 3-4 px beads (48 dots over about 0.5 m with random spacing), so the thin outer strands read as dashed or stitched lines, clearly visible at the left and right edges of the app …
- Not the dense storm the brief asks for. About 280 comet strands plus roughly 600 soft lights leave about half of the app frame as bare ground. The top band and the corners are thin, because the lanes fade out past |y| …
- Depth is in the data but not in the view. The panel placement faces the wearer square-on, almost everything sits in a slab about +/-0.35 m thick, and the size of the soft lights is the only depth cue. The headset view …

### 57. Crystal Garden

New. Crystal Garden is 48 lit, faceted hexagonal spires with hovering pyramid tips, standing in a sunflower spiral and flaring outward like a bloom, on a thin glowing ring with hexagonal footings and faint outer rings. Crystal i is band i, so the tall warm pink and orange heart is the bass, the violet middle is the mids and the shorter cyan and blue rim crystals are the treble. The heights, peak-hold hover, slow turn (about 4 degrees a second) and lighting all come from the vertex shader. Each facet is flat lit by a …

**Open:**
- The spires read as a bouquet of coloured pencils or crayons more than gems. All 48 are the same hexagonal prism with the same 16% taper, the same tip proportion and almost no lean near the middle. Shading is opaque …
- At the app camera (about 22 degrees down) the 20-odd tall warm spires overlap into one salmon-orange mass. Neighbours of similar height and hue merge, there is no contact shadow or ambient occlusion between them, and …
- The reaction is almost entirely crystal height. Across the five stills of the real track the treble half of the garden barely changes (rim crystals move a few centimetres) and the silhouette is always the same …
- On loud frames (still c) the mid-driven inner glow and the kick's lerp to white wash the heart of the garden to pale pink-white with a hot blob at the base. The facet shading that defines this scene flattens exactly …

### 58. Halftone Pulse

New. A hard-edged, flat screen-printed halftone poster: a 64 x 36 grid of crisp fwidth-antialiased discs (3 m x 1.7 m, no glow) in the palette's bright end, with a second ink on a half-cell-offset lattice that carries the ring crests, skyline crowns, moire specks and treble satellites. Each bass hit sends a ring of larger second-ink dots out from the centre. It lives about 1.2 s, fades before it leaves the poster, successive hits make concentric rings, and the rate is capped at 3/s. The 48 bands rise from the bottom …

**Open:**
- It reads as an LED dot-matrix equaliser more than a screen-printed halftone poster. Tone is two-level: tiny field dots against one block of big dots. The 0.42-to-0.24 dot-size ramp inside the skyline is not legible, so …
- Roughly the top 40% of the poster is idle wallpaper in every still: uniform small dots with faint moire. Between ring passes (b, e) the whole upper centre does nothing, and the action sits in the lower half and in the …
- The treble satellites (0.17-0.28 dot radius) and the moire specks (0.12) are only 2-3 px at headset size and read as dust, so treble is expressed mainly by the outer skyline columns. The orange crown dots sprinkled …
- In the headset view the poster fills only about 46% of the frame width and 41% of its height. It is flat and head-on with no parallax, so it has less presence than the volumetric scenes. The small-dot field is only a …
