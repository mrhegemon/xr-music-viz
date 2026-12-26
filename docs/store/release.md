# Vibe Vision store release

Use one Vibe Vision app record for Google Play. The mobile bundle goes on the mobile track and the OpenXR bundle goes on the dedicated Android XR track. Both use the same upload key and the package name `com.mrhegemon.xrmusicviz.phone`.

Paste-ready listing copy for every store is in [listings.md](listings.md). Quest dashboard clicks stay in [horizon-submit.md](../horizon-submit.md).

Public privacy URL: [https://lab.liambroza.com/VibeViz/privacy.html](https://lab.liambroza.com/VibeViz/privacy.html)

| Edition | Artifact | Identifier | First distribution step |
| --- | --- | --- | --- |
| Meta Quest | Release-signed APK, API 34 | `com.mrhegemon.xrmusicviz` | Upload to the existing Vibe Vision app's Alpha channel and run the Horizon VRC checks on supported headsets. [Meta Horizon release manifests](https://developers.meta.com/vr/resources/publish-mobile-manifest/) |
| PICO | Release-signed APK | `com.mrhegemon.xrmusicviz.pico` | Select the Consumer Store and the device families validated on hardware. [PICO first version release](https://developer.picoxr.com/document/distribute/app-publish-first-version/) |
| Android XR | Upload-key-signed AAB, API 34 | `com.mrhegemon.xrmusicviz.phone` | Enable the dedicated Android XR form factor and use its testing track. The merged manifest must declare OpenXR. [Google Android XR distribution](https://developer.android.com/develop/xr/package-and-distribute) |
| Android phones | Upload-key-signed AAB, API 36 | `com.mrhegemon.xrmusicviz.phone` | Use the mobile internal testing track. Validate ARCore on a supported phone, the flat fallback, and 16 KB page-size compatibility. [Play target API requirements](https://support.google.com/googleplay/android-developer/answer/11926878) |
| iOS | App Store distribution archive | `com.mrhegemon.xrmusicviz` | Use Apple team `68U45V853Y` and test the signed build in TestFlight. [Vibe Vision: Music Visualizer draft](https://appstoreconnect.apple.com/apps/6847382364/distribution/ios/version/inflight) |
| visionOS | App Store distribution archive, windowed | `com.mrhegemon.xrmusicviz` | Add visionOS to the existing iOS App Store Connect record. Same bundle ID, separate Xcode target. Do not describe the windowed build as an immersive space. [Add platforms](https://developer.apple.com/help/app-store-connect/create-an-app-record/add-platforms) |
| Steam | Windows and macOS desktop depots | `com.mrhegemon.xrmusicviz` | Create the Steamworks app, upload desktop builds, and submit the store page for review. This listing is the flat desktop player, not SteamVR. [Steam review process](https://partner.steamgames.com/doc/store/review_process) |

PICO's first-build review checks the SDK version metadata in the merged manifest. Install PICO Unity SDK 6.3.2 in a separate release checkout using Package Manager → Install package from git URL and the URL below. The PICO build enables PICO XR Support, the PICO 4 and 4 Ultra controller profiles and the SDK's required Activity launcher. Verify the finished APK contains the SDK's `pvr.sdk.version` and `pxr.sdk.version_code` metadata. Validate head pose, controller and hand input, audio and performance on the PICO model going in the listing. The current PICO player still uses Khronos OpenXR and has no recorded headset run. An OpenXR PICO package must declare `pvr.sdk.version` or `pxr.sdk.version_code`.

```text
https://github.com/Pico-Developer/PICO-Unity-SDK.git?path=/XR#a4010e79840d27b66e1dc564784217f7a1ea6654
```

In the PICO checkout, use [Unity OpenXR mode](https://developer.picoxr.com/document/pico-unity-quickstart/import-the-sdk-and-select-a-rendering-mode/). The SDK must compile with its Android scripting define `ENABLE_PICO_OPENXR_SDK` before running the batch build. Leave the PICO checkout's SDK and scripting define out of the other release projects.

Android XR on Play uses the phone package name on the dedicated XR track. Local sideload APKs keep `com.mrhegemon.xrmusicviz.xr`. The dedicated XR track requires `android.software.xr.api.openxr`. The current Android XR manifest declares that feature with `required=false`. Confirm the merged Play bundle before upload. No Android XR session that kept a window is recorded.

visionOS stays windowed on Unity Personal. Immersive visionOS needs Unity Pro, Enterprise, or Industry. The visionOS icon is still Unity's placeholder until a store icon is assigned.

Steam has no Steamworks project in this repository. Build the desktop window player, sign and notarize the macOS app, and upload Windows and macOS depots. Do not advertise VR support on the Steam page.

## Build

Use Unity 6000.3.14f1 with Android, iOS, visionOS, and desktop build support. Run one Unity build at a time per checkout. For each row below, replace the script and output values in this command.

```sh
"$UNITY" -batchmode -nographics -projectPath "$PWD" -buildTarget "$PLATFORM" \
  -executeMethod "XrMusicViz.EditorTools.${SCRIPT}.BuildFromBatch" \
  -development 0 -storeBuild 1 -buildOutput "$PWD/Builds/Store/$OUTPUT" \
  -logFile - -quit
```

| Platform | Script | Output |
| --- | --- | --- |
| Android | `QuestBuild` | `VibeVision-Quest.apk` |
| Android | `PicoBuild` | `VibeVision-Pico.apk` |
| Android | `AndroidXrBuild` | `VibeVision-AndroidXR.aab` |
| Android | `AndroidArBuild` | `VibeVision-AndroidPhone.aab` |
| iOS | `IosBuild` | `VibeVision-iOS-Xcode` |
| visionOS | `VisionOsBuild` | `VibeVision-visionOS-Xcode` |
| Windows / macOS | `DesktopWindowBuild` | `VibeVision-Desktop` |

The store flags exclude the seven sample recordings. Before any upload, check the Unity build log for the exclusion and inspect the package contents. Unity's Android default signing key is a debug key. Configure the matching release or Play upload key outside version control and verify the certificate on the completed artifact. For iOS and visionOS, archive the generated Xcode project for a generic device, then export or upload using App Store Connect distribution signing. Increment the build number or version code above any build on the destination record.

For each fresh Quest upload, choose a version code higher than every build already uploaded to that Meta app. Run Quest's batch build with `-questVersionCode 2` for the second upload. In the submission, choose a draft build from the Production channel.

For a matched Google Play release, use an Android version code greater than the highest previously uploaded code for either track. The phone build uses that code and the Android XR bundle adds one. Local Android XR APKs keep `com.mrhegemon.xrmusicviz.xr` for sideloading alongside the Play app.

Pass `-simulator 0` to `VisionOsBuild.BuildFromBatch` for a device archive. The default visionOS batch build is the simulator.

## Listing copy

Use [listings.md](listings.md) for the paste blocks. The older shared lines below stay as a quick check.

### Name

Vibe Vision

### Short description (80 chars max — Google Play / universal)

80 music-reactive XR scenes, built-in VR synth, beat maker, and sound pads

### Apple App Store (iOS and visionOS)

- **App Name (<=30):** `Vibe Vision: Music Visualizer`
- **Subtitle (<=30):** `80 XR Scenes, Synth and Beats`
- **Promotional Text (<=170):** `80 music-reactive 3D scenes, a built-in synth with 16-step beats and playable sound pads, and Calm mode for flashing scenes.`
- **Keywords (<=100 bytes):** `music visualizer,audio reactive,ar,synth,beat maker,drum pads,3d visuals,fractal,edm,ambient`

### Headset description (Meta Quest / PICO / Android XR)

Walk around a crystal chandelier as it spins live sound into fading loops of light, or perform your own grooves inside 80 music-reactive 3D scenes across six groups: Spectrum, Waves, Light, Fractals, Creatures, and Mobiles — including Pulsar Ridge, Mobius Ridge, Vinyl Grooves, Radar Sweep, Spectral Totem, Wave Ducks, Laser Hall, Mandelbulb, and Room Surfaces.

Summon the world-anchored VIBE VISION control panel with a left palm-up gesture, use Eldritch hand rays or controllers, flick between scenes, and stretch a two-hand tether to scale 3D sculptures in passthrough or virtual backdrops.

Tap **Pads** or **Beat** to play the built-in **Arcane Synth**: a 16-step Beat Generator, a curved 8-pad drum and chord deck, and a mid-air Arcane Harp. Play immediately with no external tracks or microphone required, or switch to the microphone or the silent demo signal.

Six palettes (including Okabe-Ito) and Calm / Normal / Live comfort modes apply to every scene. Audio is analyzed in memory on the device — never recorded, stored, or uploaded, with no accounts or servers. Some scenes contain rhythmic flashes and bright pulses; select Calm to disable beat-triggered bursts and lower intensity.

### Phone description (iOS / Android AR)

Turn live sound — or your own beats — into 80 music-reactive 3D scenes, from Phosphor Chandelier and Laser Hall to Pulsar Ridge, Mobius Ridge, Vinyl Grooves, Mandelbulb, and interactive Creatures you can touch. Pick from six palettes (including Okabe-Ito), choose Calm, Normal, or Live reactivity, and tap to hide the controls for a clean full-screen show.

On compatible devices, use the camera in AR to place 3D music sculptures directly in your room and walk around them. Start right away with the built-in Arcane Synth (16-step Beat Generator + 8 playable Sound Pads) or the silent demo beat with no microphone access required, open your own local audio files, or switch to the microphone for live room sound. Audio is analyzed on-device in memory only — no accounts, no cloud uploads. Some scenes contain rhythmic flashes and bright pulses; choose Calm to tone down flashes.

### Reviewer notes

Launch the app with the built-in **Arcane Synth** (tap **Pads** or **Beat** on the headset panel, or press `K` / `J` / `1–8` on desktop) or the silent **Test signal / Demo signal** to verify all 80 visuals and interactive audio reactivity without granting microphone access. Choose **Microphone** in the source controls to test the microphone permission and live response. On the phone, try the camera-based AR experience on a supported device. The privacy policy is [https://lab.liambroza.com/VibeViz/privacy.html](https://lab.liambroza.com/VibeViz/privacy.html). The app has no user accounts, no ads, and no reviewer login.

## Store media & trailers

Fresh 30 fps simulator renders with synchronized stereo procedural audio (rendered 26 Dec 2026 — zero uncleared sample tracks):

| Asset | Aspect / Resolution | Length | Web copy (repo) | High-bitrate store master (local) | Use |
| --- | --- | --- | --- | --- | --- |
| Main dynamic trailer | 16:9 (`1280×720`) | 22 s | [`docs/media/quest-sim-reel.mp4`](../media/quest-sim-reel.mp4) | `Builds/Promo/vibe-vision-dynamic-reel.mp4` | Horizon / PICO / Play / Steam landscape trailer, hero reel |
| Doctor Strange Arcane Hands & World UI | 16:9 (`1280×720`) | 12 s | [`docs/media/arcane-hands-ui.mp4`](../media/arcane-hands-ui.mp4) | `Builds/Promo/vibe-vision-arcane-hands.mp4` | XR UX feature clip (palm-up summon, rays, two-hand tether) |
| VR Synth, 16-Step Beat Maker & 8-Pad Deck | 16:9 (`1280×720`) | 14 s | [`docs/media/vr-synth-pads.mp4`](../media/vr-synth-pads.mp4) | `Builds/Promo/vibe-vision-vr-synth-pads.mp4` | VR instrument feature clip (drums, chords, grooves, Air Harp) |
| Pulsr-Inspired 3D Scenes Beauty Reel | 16:9 (`1280×720`) | 15 s | [`docs/media/pulsr-scenes.mp4`](../media/pulsr-scenes.mp4) | `Builds/Promo/vibe-vision-pulsr-scenes.mp4` | Clean unobstructed 3D beauty clip (all 6 Pulsr scenes) |
| Portrait mobile preview | 9:16 (`720×1280`) | 12 s | [`docs/media/store-portrait-preview.mp4`](../media/store-portrait-preview.mp4) | `Builds/Promo/vibe-vision-portrait-9x16.mp4` | Apple App Store & Google Play vertical preview |
| Hero stills | 16:9 & 9:16 PNG | — | `docs/assets/arcane-hands-pads.png`, `arcane-tether.png`, `vr-synth-pads.png`, `pulsar-ridge.png`, `mobius-ridge.png`, `vinyl-grooves.png`, `spectral-totem.png`, `wave-ducks.png`, `store-portrait.png` | Same | Store screenshots & feature graphics |

## Before review

- Link the public privacy page [https://lab.liambroza.com/VibeViz/privacy.html](https://lab.liambroza.com/VibeViz/privacy.html) in each listing. Set the publisher's verified support contact and verify that the policy link opens from each release build.
- Complete each store's privacy and content questionnaires based on the shipped build. The policy describes on-device audio and camera handling. Disclose the flashing visuals when asked.
- Capture current screenshots from each edition. Use the [in-app icon](../../Assets/XrMusicViz/Icon/icon-1024.png) as the source for platform-specific icon sizes and check media dimensions in each console. Keep headset captures specific to the model and behavior advertised (label simulator renders accurately if used prior to a worn-headset pass). [Quest media](https://developers.meta.com/vr/resources/asset-guidelines/), [PICO media](https://developer.picoxr.com/document/distribute/app-publish-first-version/), [Google Play media](https://support.google.com/googleplay/android-developer/answer/9866151), [Apple screenshots](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications), [Steam assets](https://partner.steamgames.com/doc/store/assets)
- Confirm publisher, pricing, distribution rights and store terms before review. The [licensing notes](../LICENSING.md) describe which assets ship and the code license. The public repository contains the original sample recordings. Store builds exclude them.
- Nothing in this repository has been uploaded to Quest, PICO, Play, Apple, or Steam.
