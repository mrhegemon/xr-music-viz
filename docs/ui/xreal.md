# XREAL optical see-through

**There is no XREAL loader profile** in this project. Android profiles are Quest OpenXR, ARCore, and Android XR. XREAL shows up as a draw budget in `XrDeviceBudget` and in the Tónandi notes, not as a build menu.

**Hardware that is here:** `V1L66AP118619B`, manufacturer **XREAL**, model **Android XR Puck**, brand `androidxr`, product `axros`, Android 14. That is the optical see-through class of device on this desk. It is not a worn-glasses photo.

**What was installed:** the Android XR profile APK from this branch (`Builds/AndroidXR/XRMusicViz.apk`, built the same morning). A Quest-profile APK was installed first and behaved the same way. Neither is a worn-glasses photo, and neither is the old `Builds/XrealAura` package from 30 Nov 2026.

**What the puck did:** install and `app launch --wait-for-idle` succeeded. OpenXR began (`xrCreateInstance`). The activity was a freeform home-space window, **1536×960**. Unity then logged `APP_CMD_TERM_WINDOW` and `pauseUnity` before the UI tour started. `XR Music Viz: mode=` never printed. `screencap` was a black 11 KB frame. The optical panels are not that screencap. Nothing is embedded, because the frame does not show the UI.

The Android XR emulator was not used. See [android-xr.md](android-xr.md).

Nothing from the puck is embedded. The current world HUD photo is from Quest passthrough.

![Quest world HUD, not an XREAL capture](images/quest-world-hud.jpg)
