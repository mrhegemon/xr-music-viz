<img src="Assets/XrMusicViz/Icon/icon-1024.png" width="112" alt="XR Music Viz icon">

# Vibe Viz

A music visualizer for headsets, phones and desktops. It listens to a microphone, a bundled track, a test signal or, on macOS with a virtual audio device such as BlackHole, system audio. It drives 80 scenes: spectrum displays, waves, light shows, 3D fractals, creatures you can touch, hanging mobiles, and Room Surfaces, which stands spectrum bars on detected floors, tables and walls. On a headset the other scenes hang overhead in passthrough. On a phone in AR they float in front of you. On a desktop you orbit it with the mouse.

![Scenes](docs/media/scenes.jpg)

![Desktop controls](docs/media/ui-desktop.jpg)

![Scene browser](docs/media/ui-browser.jpg)

![Phone controls](docs/media/ui-phone.jpg)

## Quick start

1. Open the project in Unity **6000.3.14f1** (Unity 6.3). Packages import on first open, which needs network access.
2. Open `Assets/Scenes/Main.unity` and press **Play**. On the first run the app loops the bundled track Dopamine and shows Phosphor Chandelier. Later runs start with the scene, palette, backdrop, feel, volume, auto-advance setting and audio source you used last. System audio is not restored. The choices live in Unity PlayerPrefs, so **Edit > Clear All PlayerPrefs** gives you the first run again.
3. Press **Tab** to browse scenes, **→** and **←** to step through them. If keys do nothing in the editor, click the Game view first.

If an OpenXR runtime is active on your machine (the Meta XR Simulator, for example), Play starts the headset mode instead. There are no on-screen controls in that mode, so Tab, H and Esc do nothing, the mouse does not orbit and your saved choices are not restored. The world panel and the other keys below still work. To get the desktop view, switch that runtime off, turn off **Initialize XR on Startup** for Standalone in XR Plug-in Management (Apply Project Setup turns it back on), or use the desktop window player.

To build a standalone desktop app, use **XR Music Viz > Build Desktop Windowed Player**. On macOS the result is `Builds/Desktop/XRMusicViz.app` (on Windows `Builds/Desktop/XRMusicViz.exe`). A menu build is a development build and contains all seven bundled tracks. A store or release build (`-development 0` or `-storeBuild 1`) leaves those tracks out. Read [Music and licence](#music-and-licence) before you share one.

## Controls

### Desktop

The dock at the bottom holds the scene name and group (click it to browse), previous and next scene, auto-advance, previous track, play/pause and next track, the current source (a track's title and artist, or Microphone, Test signal or System audio, with the tempo in bpm once one is found), a three-bar level meter (bass, mid, treble) and a volume slider (shown when the source is a track). A second row has **Music** (pick the audio source), **Look** and a hide button. **Look** has palette, backdrop and feel, plus **Recentre view** and **Surprise me** (a random scene).

Play/pause is greyed out unless the source is a track. With the microphone, test signal or system audio, the previous and next track buttons start the last track.

The dock fades away after 6 seconds without mouse movement and returns when you move the mouse. The hide button, or **H**, puts it away until you press **H** or click the **Controls** button that appears at the bottom right when you move the mouse. The dock stays up while a panel is open.

| Mouse | |
|---|---|
| Drag | Orbit the scene with either button (creature scenes: right button only) |
| Scroll | Zoom |
| Hover, or hold left button | Touch creature scenes. Hovering is a light touch and holding is full strength. In the four flock scenes hovering pushes the creatures away and holding pulls them toward the pointer. Lumen Trail only draws while the button is held |

| Key | Action |
|---|---|
| `→` `V` / `←` `,` | Next / previous scene |
| `Tab` | Scene browser |
| `A` | Auto-advance on or off. The next scene starts on the first beat after 28 s, or at 34 s if no beat comes. With the Calm feel there are no beats, so it is always 34 s |
| `Space` | Pause or resume the track. With the microphone, test signal or system audio it starts the last track |
| `S` | Next audio source |
| `P` | Next palette |
| `B` | Next backdrop |
| `[` `]` | Previous / next feel: Calm, Normal, Live |
| `R` | Reset the view |
| `H` | Hide or show the controls |
| `Esc` | Close the open panel |
| `G` | Pin or unpin the stage (headset and AR) |
| `T` | Switch between passthrough and the Solid backdrop (headset and AR) |
| `K` | Show or hide the 3D Arcane Sound Pad deck &amp; World HUD |
| `J` / `Shift+J` | Toggle the 16-step Beat Generator / cycle groove (`House`, `Synthwave`, `Breakbeat`, `Ambient`) |
| `1`–`8` | Strike the 8 Arcane Sound Pads (`1–4` drums, `5–8` scale-locked synth chords) |

The scene browser filters by group (All, Spectrum, Waves, Light, Fractals, Creatures, Mobiles) and has a shuffle button. The arrow keys ignore the filter and step through all 80 scenes.

Calm, Normal and Live scale how strongly the scenes react. Calm switches off the beat-triggered bursts and cuts and drops every other reaction to 45%, so pick it if flashing lights bother you. It tones the flashing down but does not remove all of it. The first-run hint says so.

### Phone

Tap the scene to hide or show the controls. They also fade away by themselves after a few seconds, so a tap often brings them back. A tap while the browser or a sheet is open only closes it. Without AR, drag to orbit and pinch to zoom. In the creature scenes a one-finger drag touches the creatures, so only the pinch moves the view there. In AR the scene is placed in front of the camera when the app starts and stays fixed in the room as you move the phone. **Look > Recentre view** brings it back in front of you and unpins it.

### Headset

A world-anchored **VIBE VISION** control panel sits in front of you, a little below eye level: **Back, Next, Palette, Backdrop, Source, Feel, Recenter, Pin, Hide, Pads, Beat, Privacy**. Tracked hands and controllers project counter-rotating Eldritch rune mandalas, curved golden casting rays with spinning reticles, ember spark trails, and a two-hand energy tether when scaling a scene. Turn your left palm toward your eyes (~0.4 s) to summon or recenter the panel; flick a right-hand pinch left/right (or use the right controller thumbstick) to cast previous/next scene. Tap **Pads** to summon the curved 8-pad hexagonal VR Sound Pad deck (4 velocity-sensitive drums + 4 scale-locked harmonic chords + 16-step Beat Generator) and pinch-hold in open space to play the mid-air Arcane Harp. See [`docs/VR-INSTRUMENTS.md`](docs/VR-INSTRUMENTS.md).

The panel stays where it is in the room. It moves back in front of you when you press **Recenter**, when you are more than 1.3 m from it, or when it is more than 75 cm below your eyes. The scene hangs about 1.2 m above your eyes and a little ahead, so you can see it without looking straight up. You can grab the scene with a pinch (hands) or the grip or trigger (controllers) when your fingertip or controller is within about 0.55 m sideways and 0.75 m up or down of its centre, and two hands scale it between 0.45 and 2.4 times. At the default placement the centre is about 1.2 m above your eyes. **Pin** switches grabbing off. **Recenter** unpins the scene and puts it back overhead.

| Controller | Action |
|---|---|
| Right A / B | Next source / next scene |
| Left X / Y | Next palette / next backdrop |
| Menu (left controller) | Bring the panel back if it is hidden, otherwise put the scene back overhead. The scene does not move while it is pinned |

The panel reads hands while the hand-tracking subsystem is running and controllers while it is not. The word in its top-right corner says which. With controllers, aim at a button and pull the grip or trigger, or touch it with the controller tip. A, B, X, Y and Menu work either way. How the switch behaves on a real headset is not recorded.

The headset has no scene browser yet, so **Back**, **Next** and **B** step through the scenes. It has no volume control, and nothing in the app asks for the microphone there: allow it for the app in the headset's settings first.

## Scenes

| Group | Scenes |
|---|---|
| **Spectrum** | Crown Bars, Multi-Ring Spectrum, Spectrogram Canopy, Pillar Field, Synthwave Canopy, Hard-Cut Burst, Radial Bars, Spectrogram Panel, Kaleidoscope Fan, Skyline Equalizer, Crystal Garden, Room Surfaces, Light EQ, Vinyl Grooves, Radar Sweep |
| **Waves** | Ripple Terrain, Dual-Hub Wave Bridge, Jagged Neon Ribbons, Spiral Ribbons, Tiered Halos, Circular Wave Halo, Sphere Wave Cage, Aurora Ribbon Bloom, Wave Curtain, Aurora Veil, Ripple Pool, Silk Waves, Phosphor Scope, Halftone Pulse, Ink Marble, Rotating Corridor, Morph Wire, Flow Warp, Pulsar Ridge, Mobius Ridge |
| **Light** | Orbital Particle Orb, Pulse Starburst, Bloom Nova, Stem Band Layers, Feedback Trail Vortex, Particle Cascade Canopy, Spiral Galaxy, Resonance Orb, Portal Rings, Mandala, Beat Fireworks, Laser Hall, Flow Storm, Electric Star, Cosmic Gate, Tesla Magi, Flashlights |
| **Fractals** | Aestrethra, Mandelbulb, Mandelbox, Julia Orb |
| **Creatures** | Filament Meadow, Crimson Branch, Tendril Quartet, Lumen Trail, Wire Terrain, Neural Veil, Tónandi Grove, Spore Flock, Lantern School, Kite Swarm, Firefly Drift, Wave Ducks |
| **Mobiles** | Crystal Drops, Helix Lanterns, Pendulum Crown, Arc Lattice, Lotus Canopy, Comet Halo, Rain Veil, Gyro Gimbal, Constellation Mobile, Chroma Flower, Phosphor Chandelier, Spectral Totem |

**Phosphor Chandelier** wraps a crystal fixture in three loops of light. The current waveform leaves fading traces in space. Bass opens the loops and sends a pulse through the drops, while treble adds glints. Walk around it in XR or drag to orbit on a flat screen.

Within a group the scenes are listed in catalog order. The browser and the arrow keys use that order across all five groups, so the groups are mixed.

The creature scenes react to a mouse, a finger, hands or controllers. In a headset the stage hangs about 2 m above your head, so you reach up to touch the creature scenes and the higher ones are out of reach. Tónandi Grove is the exception: it stands on the floor around you, in a headset and in phone AR. See the [gap analysis](docs/GAP-ANALYSIS.md). The pages under [docs/tonandi](docs/tonandi/README.md) describe the first version of the Tónandi scenes, and their sizes and ranges are out of date.

Six palettes (Synthwave, Ocean, Ember, Aurora, Okabe-Ito, Mono) and up to five backdrops apply to every scene. Okabe-Ito is built from the Okabe-Ito colour-blind-friendly set. A desktop window or a phone without AR offers four backdrops (Solid, Gradient, Synthwave, Stars). Headsets and phone AR add Passthrough.

Desktop, phone and windowed visionOS remember your last scene, palette, backdrop, feel, volume, auto-advance setting and audio source. System audio is not restored. A headset starts the same way every time: Phosphor Chandelier, Synthwave, passthrough, Normal feel and the first bundled track.

## Audio

| Source | Where it works |
|---|---|
| Bundled tracks (seven) | Everywhere. They loop, and volume only affects tracks |
| Test signal | Everywhere. A built-in 120 bpm beat that makes no sound |
| Microphone | Wherever there is an input device and access is allowed. No run with a real microphone is recorded. Android phones ask when you pick it in the source list. macOS and iOS ask on first use (the usage text is set, but nobody has recorded the prompt). The headset panel never asks, and its Source button skips the microphone until access has been granted |
| System audio (loopback) | macOS through a virtual device such as BlackHole. It is read through the microphone API, so macOS microphone access applies. In the macOS editor it feeds the analyzer a simulated 220 Hz tone, with no sound, unless such a device is present. Other editors always use the tone. Unproven on Android and Quest (a Quest 3 reached the permission prompt and nothing after it is recorded), although the source is still offered there. Not offered on iOS, visionOS, Windows or Linux |

The headset panel calls these sources Demo signal, Loopback and Clip (file name).

The analyzer runs a 2048-sample FFT on the newest audio each frame and groups it into 48 log-spaced bands from 40 Hz to 16 kHz. It applies automatic gain, detects beats separately in the bass, mid and treble ranges, tracks a loudness envelope and estimates tempo from the gaps between bass beats. The tempo is folded into 80 to 160 bpm, so a slow track reads as its double.

### Loopback / system audio

Setup and platform limits are in [docs/LOOPBACK.md](docs/LOOPBACK.md). That page calls Quest best effort, and its platform matrix image labels Android as supported. No file in this repository records a successful capture of real system audio on any platform, so treat all of it as unproven.

## Platforms

| Target | Build menu | Output | State |
|---|---|---|---|
| Desktop window | Build Desktop Windowed Player | `Builds/Desktop/XRMusicViz.app` (macOS) | Built and run on macOS. The UI self-test passes in the built app |
| Quest 3 | Build Quest APK | `Builds/Quest/XRMusicViz.apk` | An earlier version ran its test tour on a Quest 3 (5 Dec 2026). A headset capture from that day shows the panel working in passthrough ([image](docs/ui/images/quest-world-hud.jpg)). The rule that moves the panel back to you came after that capture. The scenes, analyzer and look have changed too, and none of that has been run on a headset |
| Pico | Build Pico APK | `Builds/Pico/XRMusicViz.apk` | Khronos OpenXR, application id `com.mrhegemon.xrmusicviz.pico`, target SDK 34. No Pico SDK is vendored. No run on a Pico headset is recorded |
| Android AR | Build Android AR APK | `Builds/AndroidAR/XRMusicViz.apk` | Application id `com.mrhegemon.xrmusicviz.phone`, target SDK 36, then the build restores Quest. An earlier version started in the Android XR emulator. No run on a phone is recorded |
| Android XR | Build Android XR APK | `Builds/AndroidXR/XRMusicViz.apk` | Application id `com.mrhegemon.xrmusicviz.xr`, target SDK 34. Installs and starts on an XREAL Android XR puck. The window closes within a second, before the UI draws. The Android XR emulator cannot run Unity OpenXR sessions |
| iOS device | Build iOS Xcode Project | `Builds/iOS` | No run on an iPhone is recorded |
| iOS Simulator | Build iOS Simulator Xcode Project | `Builds/iOSSimulator` | An earlier version ran in the iPhone 17 Pro simulator, without the ARKit camera |
| visionOS | Build visionOS Xcode Project | `Builds/visionOS` | Windowed only, and the menu item builds for the simulator. An earlier version ran in the Apple Vision Pro simulator |
| Meta XR Simulator | Build macOS Simulator Player | `Builds/Simulator/XRMusicViz.app` | `docs/NOTES.md` records an undated pass for this build with the Meta XR Simulator runtime active. No run is described |

All menus are under **XR Music Viz**. Commands for batch builds, the flags they take and the launch steps for a Quest are in [docs/BUILDING.md](docs/BUILDING.md).

For store artifacts and submission steps for Quest, PICO, Google Play and iOS, see the [store release guide](docs/store/release.md).

- Menu builds are development builds. Batch builds are development builds unless you pass `-development 0` or `-storeBuild 1`. A store or release player build leaves the seven sample tracks out. Phone AR, Android XR, and Pico switch application id for that build only, then restore Quest (`com.mrhegemon.xrmusicviz`, target SDK 34). The Android XR Google Play bundle uses the phone app ID on a dedicated track, while the local Android XR APK keeps its own ID. Nothing here is store-ready: Android APKs are signed with Unity's default debug keystore, and the iOS and visionOS projects use automatic signing with the team set in `ProjectSetup.cs`. The macOS player's ad hoc signature does not survive the build; see BUILDING.md.
- Android AR, Android XR, and Pico restore the Quest OpenXR profile and the Quest launcher manifest when the build finishes. The Quest batch method also runs Apply Project Setup first.
- Install on a Quest in developer mode with `metavr app install Builds/Quest/XRMusicViz.apk`.
- **XR Music Viz > Apply Project Setup** sets player settings, the XR loaders and OpenXR features, imports the seven bundled tracks, applies the app icons (visionOS keeps Unity's placeholder) and updates `Assets/Scenes/Main.unity`. It creates the `Bar` and `TexturedUnlit` materials if they are missing and leaves existing ones alone. It is safe to run again, and each run overwrites hand-edited values for the settings it sets. **Apply App Icons** reassigns the icons. **Apply Apple Platform Capabilities** writes the microphone and camera usage strings into the iOS player settings and the matching project fields. iOS, visionOS and macOS builds also merge them into `Info.plist` after the build.

## Tests

Engine-free checks need the .NET 8 SDK:

```bash
dotnet run --project tools/EngineFreeChecks
```

They check the 74-scene catalog against `MusicVizApp.cs`, HUD wording, screen layout and stage placement rules, device classification, Android launch manifests, the creature and flock simulations, the music readout and the seven bundled tracks.

The Unity tests cover the FFT, the spectrum analyzer, the beat detector, the audio inputs, loopback, shader compilation and the creature simulations. The PlayMode tests run the real app on the test signal, as a headset and as a flat screen, and tick every scene. Do not add `-quit`, or the runner never starts. Unity cannot open a project that another Editor has open:

```bash
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile tests.log
```

```bash
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log
```

A development desktop player can drive its own on-screen controls with a virtual mouse and keyboard. It sets its own window size, logs `UI-SELFTEST PASS` with the number of checks and exits with 0 when every check passed. On a failed check it logs `UI-SELFTEST FAIL` and exits with 1. It exists only in development players and the editor, it fails on a headset surface because no on-screen controls are built there, and it does not cover touch:

```bash
"Builds/Desktop/XRMusicViz.app/Contents/MacOS/XR Music Viz" -uiSelfTest -logFile selftest.log
```

Add `-uiHandheld` to run it with the phone layout. To save screenshots of the controls, run the player with `-uiCapture <folder> -uiCaptureQuit`, and optionally `-uiCaptureSize 390x844 -uiHandheld` for a phone.

To render every scene to images (needs a GPU, so no `-nographics`, and no `-quit` either: the capture exits the editor itself with 0 on success, 1 on an error and 2 if it stalls):

```bash
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -executeMethod XrMusicViz.EditorTools.GalleryCapture.CaptureFromBatch -galleryDir Builds/Gallery
```

For each scene it writes five images: three stills framed on the scene (`-galleryFrames` sets how many), the app's own flat-screen view and the view of a headset user looking up at it. It also writes one `report.json` with renderer, triangle and particle counts, tick time and allocations. Add `-galleryThumbs Assets/XrMusicViz/Resources/Thumbs` to write the scene browser thumbnails, and `-galleryOnly 0,5,12` to render only some scenes.

To redraw the app icon: `python3 tools/icon/make_icon.py Assets/XrMusicViz/Icon` (needs Pillow and numpy). It writes six PNGs: icon-1024, icon-android-legacy, icon-adaptive-background, icon-adaptive-foreground, icon-round and icon-macos.

## Layout

```
Assets/
  Scenes/Main.unity    the only scene
  Plugins/             Android loopback class and manifest, Apple privacy files
  StreamingAssets/Audio  empty; a loader for your own tracks exists and is switched off in Main.unity
  XR/                  loader and settings assets
  XrMusicViz/
    Core/        engine-free code: analysis, the catalog, layout rules, creature and flock simulations
    Runtime/
      App/       app flow, on-screen controls (Ui/), headset panel and hands (Hands/)
      Audio/     microphone, bundled tracks, test signal, loopback
      Look/      palettes, backdrops, floor
      Visuals/   one file per scene (the four flocks share FlockVisuals.cs), plus shared drawing helpers
    Audio/       the seven bundled tracks
    Icon/        app icons
    Materials/
    Resources/   shaders, materials, UI styles and scene thumbnails
    Editor/      project setup, builds, captures
    Tests/
tools/         engine-free checks, the icon generator, SimGallery (renders the creature simulations to image frames)
docs/
```

## Privacy

Microphone and system audio are analysed on the device. The last four seconds sit in a memory buffer that new audio overwrites. The audio is never written to disk or sent anywhere. The app's own code makes no network calls. It does save your choices (scene, palette, backdrop, feel, volume, auto-advance, source and the first-run hint) in Unity PlayerPrefs. Android and Quest declare `RECORD_AUDIO`. The Quest manifest does not declare `CAMERA`. The phone AR manifest does. iOS includes a Privacy Manifest with tracking off and no collected data types. The listing policy, the deletion note, and the age-rating note are in [docs/privacy.md](docs/privacy.md).

In phone AR the camera image is drawn behind the scene. The app does not read camera frames in code or send them anywhere, and ARCore and ARKit use the camera for tracking. The screenshot switches (`-uiCapture`, `-captureDir`, an Android intent extra and a `ui-capture.request` file) save screen images to disk, and in AR those include the camera view.

On Android and Quest, system audio goes through Android's own capture prompt. On macOS it comes from a virtual input device that you install. The Android manifest declares RECORD_AUDIO, MODIFY_AUDIO_SETTINGS and CAMERA. Unity adds the INTERNET permission to Android development builds, and a release build may get it too, because the clip loader references UnityWebRequest (it reads local files only). Development builds also list the build machine's IP addresses in their `boot.config` and accept Unity profiler and script debugger connections. No release build has been made, so none has been inspected.

## Music and licence

The bundled tracks are other people's recordings. This project does not relicense them.

| Track | Artist | Copyright tag in the file |
|---|---|---|
| Dopamine | KV | all rights reserved |
| Elevation | Damtaro | CC BY-SA |
| Fading Horizon | Mehul Choudhary | CC BY-NC-SA |
| Lose You | Hotham | CC BY |
| Sunfade | Roa | CC BY |
| Te Quiero | Peyruis | all rights reserved |
| Teddy Bear | Sakura Girl | CC BY |

**Do not share a development build yet.** Editor and development builds include all seven tracks. A store or release player build (`-development 0` or `-storeBuild 1`) leaves them out. The owner described the set as CC0 on 3 Dec 2026, and none of the tags above says CC0. Two tracks are all rights reserved, five need the artist credited, and one of those also bars commercial use. Dopamine, one of the all-rights-reserved tracks, is the first track, so it plays on a first run and on every headset run of a development build. The on-screen controls list each track's title and artist and the headset panel shows only the file name. There is no credits screen. The tracks are committed to the repository, so making the repository public would publish them too. Details: [docs/LICENSING.md](docs/LICENSING.md).

The app code uses the [PolyForm Noncommercial License 1.0.0](LICENSE). The sample tracks in the public repository carry their own terms.

## More

- [Gap analysis](docs/GAP-ANALYSIS.md): what is weak or missing, app-wide and per scene
- [Building](docs/BUILDING.md): batch builds, flags and the Quest launch steps
- [Licensing](docs/LICENSING.md), [privacy](docs/privacy.md), [releases](docs/releases.md), and [loopback audio](docs/LOOPBACK.md)
- [UI screen audit](docs/ui/index.md): notes for seven devices, with screenshots from 5 Dec 2026 for desktop, iOS and visionOS (editor and simulator frames), taken before the current controls
- [Plan](docs/PLAN.md) and [notes](docs/NOTES.md): original design and history; parts are out of date
- [References](docs/REFERENCES.md): projects we learned from. No code is copied from them
- [Competitor review](docs/COMPETITORS.md), [current UI review](docs/ui/current.md), [launch prep](docs/marketing/LAUNCH.md)
- Promo site sources: [`site/`](site/index.html)

