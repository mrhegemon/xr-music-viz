# Building

The **XR Music Viz** build menus make development players. Batch methods in `Assets/XrMusicViz/Editor` use the `XrMusicViz.EditorTools` namespace and accept `-buildOutput <path>`. They default to development builds. Either `-development 0` or `-storeBuild 1` forces a release build. The store flag takes precedence even with `-development 1`.

Run a batch build from the repository root with Unity closed. This example builds a Quest development APK.

```bash
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -executeMethod XrMusicViz.EditorTools.QuestBuild.BuildFromBatch -quit -logFile Logs/build.log
```

Builds need `-quit`. Omit it for test runs as described in the README. `-nographics` is optional for builds.

| Target | Menu item | Batch method | Default output | Project setup |
|---|---|---|---|---|
| Quest 3 | Build Quest APK | `QuestBuild.BuildFromBatch` | `Builds/Quest/XRMusicViz.apk` | The batch method runs Apply Project Setup first. The menu item does not. Application id `com.mrhegemon.xrmusicviz` |
| Pico | Build Pico APK | `PicoBuild.BuildFromBatch` | `Builds/Pico/XRMusicViz.apk` | Khronos OpenXR, application id `com.mrhegemon.xrmusicviz.pico`, target SDK 34. Restores the Quest profile and launcher manifest when the build finishes |
| Android AR | Build Android AR APK | `AndroidArBuild.BuildFromBatch` | `Builds/AndroidAR/XRMusicViz.apk` | ARCore, application id `com.mrhegemon.xrmusicviz.phone`, target SDK 36. Restores Quest when the build finishes |
| Android XR | Build Android XR APK | `AndroidXrBuild.BuildFromBatch` | `Builds/AndroidXR/XRMusicViz.apk` | Android XR OpenXR, application id `com.mrhegemon.xrmusicviz.xr`, target SDK 34. Restores Quest when the build finishes |
| iOS | Build iOS Xcode Project, Build iOS Simulator Xcode Project | `IosBuild.BuildFromBatch` builds for a device; add `-simulator 1` for the simulator | `Builds/iOS`. The simulator menu item writes `Builds/iOSSimulator` | iOS setup on every build |
| visionOS | Build visionOS Xcode Project | `VisionOsBuild.BuildFromBatch` builds for the simulator; add `-simulator 0` for a device. The menu item always builds for the simulator | `Builds/visionOS` | visionOS setup on every build |
| Desktop window | Build Desktop Windowed Player | `DesktopWindowBuild.BuildFromBatch` | `Builds/Desktop/XRMusicViz.app` on macOS, `.exe` on Windows, no extension on Linux | None. It turns XR start-up off for this build only, so the player stays on the flat screen. It also forces windowed and resizable for the build and restores both afterwards |
| Meta XR Simulator | Build macOS Simulator Player | `SimulatorBuild.BuildMacFromBatch` | `Builds/Simulator/XRMusicViz.app` | The batch method runs Apply Project Setup first. The menu item does not |

The editor you build from decides the desktop target. `-simulator 1` on `IosBuild.BuildFromBatch` still writes `Builds/iOS` unless you also pass `-buildOutput`.

## What each setup menu does

- **Apply Project Setup** sets player settings, the XR loaders and OpenXR features (Quest on Android, ARKit on iOS, OpenXR for standalone players), applies the app icons and updates `Assets/Scenes/Main.unity`. It creates the scene and the `Bar` and `TexturedUnlit` materials if they are missing and does not change materials that already exist. It is safe to run again. Each run overwrites hand-edited values for the settings it sets and puts Android back on the Quest profile. Run `XrMusicViz.EditorTools.ProjectSetup.ApplyFromBatch` without player build options to apply setup from the command line.
- **Apply App Icons** reassigns the icons from `Assets/XrMusicViz/Icon`. visionOS keeps Unity's placeholder icon.
- **Apply Apple Platform Capabilities** writes the microphone and camera usage strings into the iOS player settings and the matching project fields. Every iOS, visionOS and macOS build also merges the same strings into `Info.plist` after the build, with or without this menu item.

Android AR, Android XR, and Pico switch profile for that build, then restore the Quest OpenXR loader, the Quest application id, and the Quest launcher manifest (`Assets/Plugins/Android/AndroidManifest.xml`). For Google Play, give the Android AR and Android XR batch methods an `.aab` output path. Both bundles use `com.mrhegemon.xrmusicviz.phone`. The Android XR APK and AAB both set `VIBEVIZ_ANDROID_XR` for that build. Only that profile requests `android.permission.HAND_TRACKING` when an immersive session starts and permission is missing.

## Audio and development tools

The Unity project bundles no sample recordings in either build mode. On first launch **Arcane Synth** generates the beat. Select **Silent** in the source list for animated visuals without playback. The last of these two choices persists. Microphone, system audio and local files require explicit selection each session.

The on-screen **Open a file** action supports MP3, WAV and OGG in the Unity Editor, macOS players with `osascript`, and Android players with an available document picker. Android copies selected files into the app cache. The immersive headset panel has no file picker.

Screenshot and promo automation (`-uiCapture`, `-captureDir`, `-promoReel`), Android capture triggers, UI self-tests and detailed hand and head pose logs are available only in the Editor and development builds.

## Signing

- Android APKs are signed with Unity's default debug keystore. No custom keystore is set up.
- iOS and visionOS projects use automatic signing. The bundle ID and the Apple developer team are constants in `ProjectSetup.cs`. Apply Project Setup, the Quest and Meta XR Simulator batch methods and every Android AR, Android XR, iOS and visionOS build write them into the player settings, so a team picked in the Unity UI is overwritten. The Quest and Simulator menu items and both desktop routes do not. Change the constants to build with another team.
- The macOS player gets an ad hoc signature that does not survive the build. `codesign --verify` on `Builds/Desktop/XRMusicViz.app` fails with "invalid Info.plist (plist or signature have been modified)", because the `Info.plist` merge runs after Unity signs the bundle. The app still runs when it is started on the Mac that built it. Sign it again after the build before you share it, for example with `codesign --force --deep --sign - XRMusicViz.app`. Notarization is not set up.

## Quest

Install and start the Quest APK with Meta's `metavr` command line tool, with the headset in developer mode:

```bash
metavr app install Builds/Quest/XRMusicViz.apk
metavr app launch com.mrhegemon.xrmusicviz --cold-start --wait-for-idle
```

With more than one device connected, name the one you want with `-d <serial>`; see `metavr --help`. On 5 Dec 2026 an earlier `am start` with only the LAUNCHER category left the activity paused behind another panel, while `metavr app launch` reported the package focused (`docs/ui/quest-3.md`).

## Prerequisites

- Unity Hub modules for 6000.3.14f1: Android Build Support (with the SDK and NDK), iOS Build Support and visionOS Build Support, for the targets you build. Only the Android, iOS and visionOS modules were installed on the Mac this was written on, so the Windows and Linux desktop builds were not possible there.
- The iOS and visionOS builds only export Xcode projects. Xcode builds and runs them.
- Batch runs need Unity Hub running for licensing. Android builds also need the Android SDK licences accepted. Other details from the first builds are in [NOTES.md](NOTES.md).

## Release builds

For store submissions, use the [platform-specific build and signing instructions](store/release.md). Release builds check the Unity source assets and scene, require a populated packed-assets report with no bundled `AudioClip` entries and scan the build output for audio files. Check the Unity log for `Vibe Vision release audio checks passed`.

After signing or exporting, scan the exact artifact you intend to distribute from the repository root with .NET 8. Replace the example path with the final APK, AAB, IPA or standalone player.

```bash
dotnet run --project tools/EngineFreeChecks -- --inspect Builds/Store/VibeVision-AndroidXR.aab
```

The package scan checks filenames and common audio headers. Only Unity's packed-assets report checks for clips serialized into player data. Keep both results with the release. An Xcode project check covers the export only, so scan the final IPA separately.
