# Android XR

**Profile:** `AndroidXrBuild` (OpenXR + Android XR features). APK built 5 Dec 2026, about 9:43am America/Los_Angeles: `Builds/AndroidXR/XRMusicViz.apk` (91 MB). Installed on the connected puck `V1L66AP118619B` with `metavr app install`. `metavr app launch --cold-start --wait-for-idle` reported the package focused.

Unity then loaded the OpenXR loader (`xrCreateInstance`, engine name Unity). The Android scene-mesh subsystem failed to initialize. A **1536×960** native window was created and, within the same second, removed (`APP_CMD_TERM_WINDOW`, `pauseUnity`) before `MusicVizApp` logged a mode. No `ui-screens/` directory was written. `screencap` was an 11 KB black frame. That frame is not embedded.

This was **not** a worn-glasses capture, and it was **not** the Android XR emulator. The emulator was not booted. Unity's notes in `docs/NOTES.md` already say that emulator does not support Unity OpenXR sessions. The puck is a physical Android XR device, and this profile's session still did not stay up long enough to show the panel.

No Android XR frame of the panel is in the repo. The current world HUD photo is from Quest passthrough, not from this puck.

![Quest world HUD, not an Android XR capture](images/quest-world-hud.jpg)

The same puck and the same gap are described from the hardware side in [xreal.md](xreal.md).

The Android XR build sets application id `com.mrhegemon.xrmusicviz.xr` and keeps target SDK 34, then restores the Quest id, target SDK 34, and the OpenXR loader. Quest is not raised to API 36. The Android XR manifest does not declare `CAMERA`.
