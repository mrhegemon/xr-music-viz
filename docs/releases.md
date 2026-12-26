# Release downloads

Checked **9 Dec 2026** (America/Los_Angeles) on this commit. No player binary was on the machine, so this commit does not add a `releases/` folder.

`Builds/`, `*.apk`, `*.aab`, `*.ipa`, and `*.app` are gitignored. A binary produced by the menus below stays out of git unless it is copied somewhere that ignore rule does not cover. None of these files are in this commit.

Application ids are the ones the build applies. The checked-in Android player setting stays on the Quest id; phone AR and Android XR switch for that build only, then restore Quest.

| Target | Artifact | Application id | In this commit | Build menu |
|---|---|---|---|---|
| Quest | `XRMusicViz.apk` (`Builds/Quest/XRMusicViz.apk`) | `com.mrhegemon.xrmusicviz` | No. The file is not in this commit. | **XR Music Viz > Build Quest APK** |
| Pico | `XRMusicViz.apk` (`Builds/Pico/XRMusicViz.apk`) | `com.mrhegemon.xrmusicviz.pico` | No. The file is not in this commit. | **XR Music Viz > Build Pico APK** |
| Android XR | `XRMusicViz.apk` (`Builds/AndroidXR/XRMusicViz.apk`) | `com.mrhegemon.xrmusicviz.xr` | No. The file is not in this commit. | **XR Music Viz > Build Android XR APK** |
| Android phone AR | `XRMusicViz.apk` (`Builds/AndroidAR/XRMusicViz.apk`) | `com.mrhegemon.xrmusicviz.phone` | No. The file is not in this commit. | **XR Music Viz > Build Android AR APK** |
| iOS | Xcode project at `Builds/iOS` (device) or `Builds/iOSSimulator` (simulator). The menu does not write an `.ipa`. | `com.mrhegemon.xrmusicviz` | No. Neither the Xcode project nor an `.ipa` is in this commit. | **XR Music Viz > Build iOS Xcode Project** (device). **XR Music Viz > Build iOS Simulator Xcode Project** (simulator). |
| visionOS | Xcode project at `Builds/visionOS`. Windowed only. | `com.mrhegemon.xrmusicviz` | No. The Xcode project is not in this commit. | **XR Music Viz > Build visionOS Xcode Project** |
| Steam / desktop | `Builds/Desktop/XRMusicViz.app` on macOS, `.exe` on Windows | `com.mrhegemon.xrmusicviz` | No. The desktop player is not in this commit. | **XR Music Viz > Build Desktop Windowed Player** |

Store and release player builds pass `-development 0` or `-storeBuild 1` on the batch entry points. Those builds leave the seven sample tracks out. Editor menu builds are development builds and still include the tracks. See [LICENSING.md](LICENSING.md).

Other menus, also with no binary in this commit: **XR Music Viz > Build macOS Simulator Player** (`Builds/Simulator/XRMusicViz.app`). Store listing copy for Quest, PICO, Play, Android XR, iOS, visionOS, and Steam is in [store/listings.md](store/listings.md).
