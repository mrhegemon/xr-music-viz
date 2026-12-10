# Android phone AR (ARCore)

**Not run this pass.**

`metavr device list` showed a Quest 3 and an Android XR puck. No phone. The phone AVD `Medium_Phone_API_36.1` was not booted. `AndroidArBuild` was not run, so there is no ARCore APK of this UI.

The on-screen panel is the primary control on Augmented (ARKit/ARCore) the same way it is on the desktop Flat view. Phone AR would show the camera background when ARCore is actually tracking. Since 8 Dec 2026 the headset panel (world HUD) is built visible only in a headset session; when this page was written it would also have shown in front of the camera. A stock phone emulator does not provide that camera. This page would have said so if the UI had been launched there.

No phone frame is in the repo. The closest on-screen tour is the desktop capture. It still shows the earlier Next / Toggle / Place / Cycle controls. The current world HUD is the Quest photo.

![Desktop on-screen tour, not a phone capture](images/desktop-macos/onscreen-panel.png)

![Quest world HUD, not a phone capture](images/quest-world-hud.jpg)

Loader rule: the ARCore APK is built by `AndroidArBuild`, which assigns ARCore alone for that build and restores the Quest OpenXR loader and the Quest launcher manifest afterward. It is not combined with the Android XR loader in source control. That build sets application id `com.mrhegemon.xrmusicviz.phone` and target SDK 36, then restores Quest (`com.mrhegemon.xrmusicviz`, target SDK 34, OpenXR only). The phone manifest is the one that declares `CAMERA`.
