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

The store flags exclude the seven sample recordings. Before any upload, check the Unity build log for the exclusion and inspect the package contents. Unity's Android default signing key is a debug key. Configure the matching release or Play upload key outside version control and verify the certificate on the completed artifact. For iOS, archive the generated `Unity-iPhone` scheme for a generic iOS device, then export or upload using App Store Connect distribution signing. Increment the build number or version code above any build on the destination record.

For each fresh Quest upload, choose a version code higher than every build already uploaded to that Meta app. Run Quest’s batch build with `-questVersionCode 2` for the second upload. In the submission, choose a draft build from the Production channel.

For a matched Google Play release, use an Android version code greater than the highest previously uploaded code for either track. The phone build uses that code and the Android XR bundle adds one. Local Android XR APKs keep `com.mrhegemon.xrmusicviz.xr` for sideloading alongside the Play app.

## Listing copy

### Name

Vibe Vision

### Short description

Music-reactive chandeliers, phosphor trails and a built-in demo beat.

### Headset description

Walk around a crystal chandelier as it spins waveforms into fading loops of light. Explore 62 scenes, pick a color palette and adjust how strongly the scene reacts. Use your microphone for live sound or start with the built-in demo beat. Some scenes contain rhythmic flashes and bright pulses.

### Phone description

Turn live sound into a chandelier of crystal and light. Explore 62 scenes, pick a palette and adjust the intensity. On compatible devices, use the camera to place visuals in your room. The built-in demo beat works without microphone access. Some scenes contain rhythmic flashes and bright pulses.

### Reviewer notes

Launch the app with the built-in demo signal to verify the visuals without granting microphone access. Choose Microphone in the source controls to test the microphone permission and live response. On the phone, try the camera-based AR experience on a supported device. Open Look → Privacy Policy on a phone or the Privacy button on the headset panel. The app has no user accounts or reviewer login.

## Before review

- Link the public [Vibe Vision privacy policy](https://github.com/mrhegemon/xr-music-viz/blob/main/docs/privacy.md) in each listing. Set the publisher's verified support contact and verify that the policy link opens from each release build.
- Complete each store's privacy and content questionnaires based on the shipped build. The policy describes on-device audio and camera handling. Disclose the flashing visuals when asked.
- Capture current screenshots from each edition. Use the [in-app icon](../../Assets/XrMusicViz/Icon/icon-1024.png) as the source for platform-specific icon sizes and check media dimensions in each console. Keep headset captures specific to the model and behavior advertised. [Quest media](https://developers.meta.com/vr/resources/asset-guidelines/), [PICO media](https://developer.picoxr.com/document/distribute/app-publish-first-version/), [Google Play media](https://support.google.com/googleplay/android-developer/answer/9866151), [Apple screenshots](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications)
- Confirm publisher, pricing, distribution rights and store terms before review. The [licensing notes](../LICENSING.md) describe which assets ship and the code license. The public repository contains the original sample recordings. Store builds exclude them.
