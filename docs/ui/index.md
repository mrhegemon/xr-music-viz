# UI screen audit archive

See [Controls and gestures](current.md) for the redesigned dock, headset panel and current input tests. The images below document earlier builds.

Captured **5 Dec 2026, morning** (America/Los_Angeles) on LiamBook, Unity **6000.3.14f1**, from `origin/main` (`e860caa`).

The desktop, iOS AR, and visionOS PNGs are that 5 Dec tour. They show the earlier on-screen rows (a separate Next, Toggle, Place, or Cycle control) and the earlier world HUD, including the "Recenter places it overhead" hint. They have not been re-captured. At the time of the audit each on-screen row is the button, and the world HUD is the lectern in the Quest photo [images/quest-world-hud.jpg](images/quest-world-hud.jpg): Backdrop, a Feel plate that shows the current feel, Recenter, and Pin. That photo is on [quest-3.md](quest-3.md). The square logo is [docs/store/icon-1024.png](../store/icon-1024.png).

On 8 Dec 2026 the on-screen panel was replaced by UI Toolkit controls: a bottom dock, a scene browser, and Look and source sheets. A built desktop player drove them with a virtual mouse and keyboard and passed all 15 checks of its UI self-test, in the desktop layout and with the phone layout. The headset panel stayed the same in that build. The pages below predate that change. See also [docs/media](../media/).

Each file below is one device. Shots are one UI surface or one panel state, not a single frame of the whole scene. Where a target did not produce pixels, the page says so.

| Device | What was captured | Page |
|---|---|---|
| Desktop / macOS windowed | Editor Game view, Flat, 1600×900. On-screen panel, world HUD, source, visual/palette, Feel, meter, loopback, background, recenter | [desktop-macos.md](desktop-macos.md) |
| Quest 3 (`2G0YC1ZF8G02NG`) | Tour ran on the headset (Immersive). Game-view PNGs were black and are not embedded. A passthrough photo of the original world HUD is in the repo | [quest-3.md](quest-3.md) |
| Android phone AR (ARCore) | Not run. No phone connected, emulator not booted, ARCore APK not rebuilt | [android-phone-ar.md](android-phone-ar.md) |
| Android XR | Profile APK built and installed on the XREAL puck. OpenXR started, then the 1536×960 window was removed before the UI drew. Screencap black. Emulator not booted | [android-xr.md](android-xr.md) |
| iOS AR | iPhone 17 Pro Simulator, Flat 1206×2622. Panel states are readable. No ARKit camera. Loopback line overlaps the palette row | [ios-ar.md](ios-ar.md) |
| visionOS windowed | Apple Vision Pro Simulator, Flat 1280×720. Panel states are readable. Unity Personal, so no immersive space | [visionos.md](visionos.md) |
| XREAL optical see-through | No XREAL loader profile. Puck `V1L66AP118619B` is XREAL hardware. Android XR APK installed; UI did not stay on screen. Not a worn-glasses shot | [xreal.md](xreal.md) |

## Run the tour again

**XR Music Viz > Capture UI Screens** enters Play mode on `Assets/Scenes/Main.unity`, forces a 1600×900 Game view, and writes one PNG per state under `Builds/UiScreens/editor`.

On this Mac the system OpenXR runtime is Meta XR Simulator (`/usr/local/share/openxr/1/active_runtime.json`). `metavr xrsim runtime deactivate` needs an administrator password, so the menu turns Standalone XR startup off for that play session and turns it back on when the capture exits. That keeps the desktop shots Flat.

Batch, with a display (no `-nographics`, no `-quit`; the capture closes the editor):

```bash
/Applications/Unity/Hub/Editor/6000.3.14f1/Unity.app/Contents/MacOS/Unity \
  -projectPath . \
  -executeMethod XrMusicViz.EditorTools.UiScreenCapture.CaptureFromBatch \
  -uiCaptureDir docs/ui/images/desktop-macos \
  -uiCaptureNote "editor flat windowed" \
  -logFile Logs/ui-capture.log
```

Any player build:

```bash
-uiCapture <directory> -uiCaptureQuit -uiCaptureHold 0.2 -uiCaptureNote "label"
```

Android, including Quest:

```bash
am start -n com.mrhegemon.xrmusicviz/com.unity3d.player.UnityPlayerGameActivity \
  -a android.intent.action.MAIN -c com.oculus.intent.category.VR \
  --es uiCapture persistent --es uiCaptureQuit 1 --es uiCaptureNote "quest-3"
```

`uiCapture=persistent` writes `ui-screens/` under the app's external files directory and copies the same files to `/sdcard/Download/xrmusicviz-ui/` when that directory is writable. A file named `ui-capture.request` in persistent data also starts the tour.

States, in order: on-screen panel, world HUD, source, visual + palette, Feel Calm, Feel Normal, Feel Live, music meter (demo signal, waits for a BEAT frame), background, recenter, loopback. On Flat and Augmented, panel shots hide the world HUD and the world-HUD shot hides the screen panel, so each file is one surface. In play the on-screen panel is drawn on Flat and Augmented. Since 8 Dec 2026 the world HUD is shown only in an Immersive session; when this was captured it was in the scene in every mode. In an Immersive session with an active XR device the on-screen panel is not drawn, and the world HUD is the UI.

Do not pass `-quit` to `-runTests`. Do not enable the Quest OpenXR, ARCore, and Android XR loaders in one Android settings asset. Do not assign SimulationLoader beside the Standalone OpenXR loader.
