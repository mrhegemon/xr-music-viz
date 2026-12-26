# Vibe Vision store release

Use one Vibe Vision app record for Google Play. The mobile bundle goes on the mobile track and the OpenXR bundle goes on the dedicated Android XR track. Both use the same upload key.

| Edition | Artifact | Identifier | First distribution step |
| --- | --- | --- | --- |
| Meta Quest | Release-signed APK, API 34 | `com.mrhegemon.xrmusicviz` | Upload to the existing Vibe Vision app's Alpha channel and run the Horizon VRC checks on supported headsets. [Meta Horizon release manifests](https://developers.meta.com/vr/resources/publish-mobile-manifest/) |
| PICO | Release-signed APK | `com.mrhegemon.xrmusicviz.pico` | Select the Consumer Store and the device families validated on hardware. [PICO build upload](https://developer.picoxr.com/document/distribute/upload-a-build/) |
| Android XR | Upload-key-signed AAB, API 34 | `com.mrhegemon.xrmusicviz.phone` | Enable the dedicated Android XR form factor and use its testing track. The merged manifest must require OpenXR and start in Full Space. [Google Android XR distribution](https://developer.android.com/develop/xr/package-and-distribute) |
| Android phones | Upload-key-signed AAB, API 36 | `com.mrhegemon.xrmusicviz.phone` | Use the mobile internal testing track. Validate ARCore on a supported phone, the flat fallback, and 16 KB page-size compatibility. [Play target API requirements](https://support.google.com/googleplay/android-developer/answer/11926878) |
| iOS | App Store distribution archive | `com.mrhegemon.xrmusicviz` | Use Apple team `68U45V853Y` and test the signed build in TestFlight. [Vibe Vision: Music Visualizer draft](https://appstoreconnect.apple.com/apps/6847382364/distribution/ios/version/inflight) |

PICO's first-build review checks the SDK version metadata in the merged manifest. Install PICO Unity SDK 6.3.2 in a separate release checkout using Package Manager → Install package from git URL and the URL below. The PICO build enables PICO XR Support, the PICO 4 and 4 Ultra controller profiles and the SDK's required Activity launcher. Verify the finished APK contains the SDK's `pvr.sdk.version` and `pxr.sdk.version_code` metadata. Validate head pose, controller and hand input, audio and performance on the PICO model going in the listing. [PICO first version release](https://developer.picoxr.com/document/distribute/app-publish-first-version/)

```text
https://github.com/Pico-Developer/PICO-Unity-SDK.git?path=/XR#a4010e79840d27b66e1dc564784217f7a1ea6654
```

In the PICO checkout, use [Unity OpenXR mode](https://developer.picoxr.com/document/pico-unity-quickstart/import-the-sdk-and-select-a-rendering-mode/). The SDK must compile with its Android scripting define `ENABLE_PICO_OPENXR_SDK` before running the batch build. Leave the PICO checkout's SDK and scripting define out of the other release projects.

## Build

Use Unity 6000.3.14f1 with Android and iOS build support. Run one Unity build at a time per checkout. For each row below, replace the script and output values in this command.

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

Either `-development 0` or `-storeBuild 1` forces a release build. The store flag overrides `-development 1`. The Unity project includes no sample recordings in development or release builds. Screenshot and promo commands, Android UI capture triggers and detailed hand and head pose logging are confined to the Editor and development players.

Unity's Android default signing key is a debug key. Configure the matching release or Play upload key outside version control and verify the certificate on the completed artifact. For iOS, archive the generated `Unity-iPhone` scheme for a generic iOS device, then export an IPA using App Store Connect distribution signing. Increment the build number or version code above any build on the destination record.

For each fresh Quest upload, choose a version code higher than every build already uploaded to that Meta app. Run Quest’s batch build with `-questVersionCode 2` for the second upload. In the submission, choose a draft build from the Production channel.

For a matched Google Play release, use an Android version code greater than the highest previously uploaded code for either track. The phone build uses that code and the Android XR bundle adds one. Local Android XR APKs keep `com.mrhegemon.xrmusicviz.xr` for sideloading alongside the Play app. Test both Android XR formats in an immersive session. Both use the `VIBEVIZ_ANDROID_XR` build profile to request missing `android.permission.HAND_TRACKING` permission. Verify that the phone, Quest, PICO and flat fallback paths skip that request.

### Audit before upload

The phase 2 Android XR test bundle declared `INTERNET`, `BLUETOOTH` and `SCENE_UNDERSTANDING_COARSE` in the merged manifest. It also required `android.hardware.xr.input.hand_tracking`. Verify the intended permissions and device eligibility in the final bundle before signing for distribution.

1. Keep the Unity build log and populated packed-assets report. The release checks inspect the source tree, reject packed `AudioClip` entries and scan the Unity output. Look for `Vibe Vision release audio checks passed` in the log.
2. Scan each signed APK, AAB or IPA from the repository root with .NET 8. Replace the example path with the exact file you plan to upload. The Unity check on an iOS export covers only the Xcode project.

   ```sh
   dotnet run --project tools/EngineFreeChecks -- --inspect Builds/Store/VibeVision-Quest.apk
   ```

3. Save the scan result alongside the Unity report. The final scan checks filenames and common audio headers. Clips serialized into Unity data require the packed-assets report. Stop the upload if either check fails or lacks evidence.

## Draft listing copy

Check each feature on the target device before using the copy for that edition. The iOS touch controls have no pad deck or air harp.

### Name

Vibe Vision

### Short description (80 chars max — Google Play / PICO / universal)

80 music-reactive XR scenes, built-in VR synth, 16-step beat maker & sound pads.

### Apple App Store (iOS)

- **App Name (<=30):** `Vibe Vision: Music Visualizer`
- **Subtitle (<=30):** `80 XR Scenes, Synth & Beats`
- **Promotional Text (<=170):** `Explore 80 music-reactive 3D scenes. Start with Arcane Synth, choose Silent for motion without sound or use your microphone to react to the room.`
- **Keywords (<=100):** `music visualizer,audio reactive,ar,synth,3d visuals,fractal,edm,ambient`
- **What's New:**
  - Added 6 new Pulsr-inspired 3D scenes (80 total): Pulsar Ridge, Mobius Ridge, Vinyl Grooves, Radar Sweep, Spectral Totem, and Wave Ducks.
  - Arcane Synth starts on first launch. The app remembers your choice between Arcane Synth and Silent.
  - Updated Calm / Normal / Live reactivity controls and refreshed visuals across all 6 palettes.

### Headset description (Meta Quest / PICO / Android XR)

Walk around a crystal chandelier as it spins live sound into fading loops of light, or perform your own grooves inside 80 music-reactive 3D scenes across six groups: Spectrum, Waves, Light, Fractals, Creatures, and Mobiles — including Pulsar Ridge, Mobius Ridge, Vinyl Grooves, Radar Sweep, Spectral Totem, Wave Ducks, Laser Hall, Mandelbulb, and Room Surfaces.

Summon the world-anchored VIBE VISION control panel with a Doctor Strange–inspired left palm-up gesture, project counter-rotating Eldritch rune mandalas and curved golden casting rays from your hands or controllers, flick-cast between scenes, and stretch a two-hand energy tether to scale 3D sculptures in passthrough or virtual backdrops.

**Arcane Synth** starts on first launch. Tap **Pads** to play a curved deck of four drums and four scale-locked chords, or use **Beat** to toggle the 16-step generator. Try House, Synthwave, Breakbeat and Ambient grooves or play the mid-air Arcane Harp. Choose **Silent** for motion without sound or select **Microphone** for live room sound.

Six palettes (including color-blind-friendly Okabe-Ito) and Calm / Normal / Live comfort modes apply to every scene. Microphone and system audio are analyzed in memory on the device. Some scenes contain rhythmic flashes and bright pulses. Select Calm to disable beat-triggered bursts and lower intensity.

### Phone description (iOS / Android AR)

Turn live sound or generated beats into 80 music-reactive 3D scenes, from Phosphor Chandelier and Laser Hall to Pulsar Ridge, Mobius Ridge, Vinyl Grooves, Mandelbulb, and interactive Creatures you can touch. Pick from six palettes (including Okabe-Ito), choose Calm, Normal, or Live reactivity, and tap to hide the controls for a clean full-screen show.

On compatible devices, use the camera in AR to place 3D music sculptures directly in your room and walk around them. Start with the built-in **Arcane Synth** or choose **Silent** for motion without sound. Select **Microphone** to react to live room sound. On Android phones with a document picker, **Open a file** copies your selected song to the app cache for playback. Audio analysis stays on the device. Some scenes contain rhythmic flashes and bright pulses. Choose Calm to reduce their intensity.

### Reviewer notes

On a fresh install, check that **Arcane Synth** starts without microphone access. Choose **Silent** from the source list and confirm that the visuals continue without playback. Relaunch to check that the last choice of **Arcane Synth** or **Silent** persists. Microphone, system audio and local files require a new selection each session. Choose **Microphone** to test permission and live response. **Open a file** appears in the on-screen controls only with a supported picker (Android, macOS or the Unity Editor). On a supported phone, try the camera-based AR experience. Open **Look → Privacy Policy** on a phone or desktop or the **Privacy** button on the headset panel. The app has no user accounts, ads or reviewer login.

## Store media & trailers

The [landscape trailer](../media/vision-reel.mp4) and [portrait edit](../media/vision-portrait.mp4) use existing simulator footage and a continuous synth soundtrack. The table lists the earlier simulator clips and stills for reference. Use current device captures for store review and identify simulator footage clearly.

The revised `-promoReel` capture path generates a synth soundtrack alongside the image sequence. Verify audio timing against a new Unity render before claiming frame synchronization. The existing videos predate that change.

| Asset | Aspect / Resolution | Length | Web copy (repo) | Original local master path | Original intended use |
| --- | --- | --- | --- | --- | --- |
| Main dynamic trailer | 16:9 (`1280×720`) | 22 s | [`docs/media/quest-sim-reel.mp4`](../media/quest-sim-reel.mp4) | `Builds/Promo/vibe-vision-dynamic-reel.mp4` | Horizon / PICO / Play landscape trailer, hero reel |
| Doctor Strange Arcane Hands & World UI | 16:9 (`1280×720`) | 12 s | [`docs/media/arcane-hands-ui.mp4`](../media/arcane-hands-ui.mp4) | `Builds/Promo/vibe-vision-arcane-hands.mp4` | XR UX feature clip (palm-up summon, rays, two-hand tether) |
| VR Synth, 16-Step Beat Maker & 8-Pad Deck | 16:9 (`1280×720`) | 14 s | [`docs/media/vr-synth-pads.mp4`](../media/vr-synth-pads.mp4) | `Builds/Promo/vibe-vision-vr-synth-pads.mp4` | VR instrument feature clip (drums, chords, grooves, Air Harp) |
| Pulsr-Inspired 3D Scenes Beauty Reel | 16:9 (`1280×720`) | 15 s | [`docs/media/pulsr-scenes.mp4`](../media/pulsr-scenes.mp4) | `Builds/Promo/vibe-vision-pulsr-scenes.mp4` | Clean unobstructed 3D beauty clip (all 6 Pulsr scenes) |
| Portrait mobile preview | 9:16 (`720×1280`) | 12 s | [`docs/media/store-portrait-preview.mp4`](../media/store-portrait-preview.mp4) | `Builds/Promo/vibe-vision-portrait-9x16.mp4` | Apple App Store & Google Play vertical preview |
| Hero stills | 16:9 & 9:16 PNG | — | `docs/assets/arcane-hands-pads.png`, `arcane-tether.png`, `vr-synth-pads.png`, `pulsar-ridge.png`, `mobius-ridge.png`, `vinyl-grooves.png`, `spectral-totem.png`, `wave-ducks.png`, `store-portrait.png` | Same | Store screenshots & feature graphics |

## Before review

- Link the public [Vibe Vision privacy policy](https://github.com/mrhegemon/VibeViz/blob/main/docs/privacy.md) in each listing. Set the publisher's verified support contact and verify that the policy link opens from each release build.
- Complete each store's privacy and content questionnaires based on the shipped build. The policy describes on-device audio and camera handling. Disclose the flashing visuals when asked.
- Capture current screenshots from each edition. Use the [in-app icon](../../Assets/XrMusicViz/Icon/icon-1024.png) as the source for platform-specific icon sizes and check media dimensions in each console. Keep headset captures specific to the model and behavior advertised (label simulator renders accurately if used prior to a worn-headset pass). [Quest media](https://developers.meta.com/vr/resources/asset-guidelines/), [PICO media](https://developer.picoxr.com/document/distribute/app-publish-first-version/), [Google Play media](https://support.google.com/googleplay/android-developer/answer/9866151), [Apple screenshots](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications)
- Confirm publisher, pricing, distribution rights and store terms before review. The [licensing notes](../LICENSING.md) cover the code and the earlier recordings that remain in repository history.
