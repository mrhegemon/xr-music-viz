# Quest 3

**Device:** Quest 3 `2G0YC1ZF8G02NG` (eureka), Android 14, connected over USB.  
**Build:** `Builds/Quest/XRMusicViz.apk` from this branch, installed with `metavr app install` on 5 Dec 2026 (America/Los_Angeles).  
**Launch:** `metavr app launch com.mrhegemon.xrmusicviz --cold-start --wait-for-idle` reported the package focused. An earlier `am start` with only `LAUNCHER` left the activity paused behind another panel.

## World HUD

Passthrough photo already in the repo. The panel is the current lectern: Source **Clip (elevation-by-damtaro)**, Visual **Crown Bars**, Palette **Ocean**, Backdrop **Passthrough**, a meter line under those rows, and plates **Source**, **Visual**, **Palette**, **Backdrop**, **Normal** (the Feel plate), **Recenter**, and **Pin**. Hands are in frame. This is not one of the black game-view files below.

![Quest world HUD in passthrough](images/quest-world-hud.jpg)

## Game-view tour

This tour is **not** a worn-headset capture. Metacam and `screencap` while the package was focused returned a black frame. Unity's own screenshots of the eye buffer were black too. Passthrough is an OpenXR composition layer, and the clear color does not include that layer. The same limit is called out for Meta XR Simulator frames. These shots are not simulator frames either. They are empty game-view files from the connected headset.

The tour did run. `manifest.txt` pulled from `/sdcard/Download/xrmusicviz-ui/` records:

| State | What the HUD was set to |
|---|---|
| Mode | **Immersive**, 4128×2208, primary surface world HUD |
| On-screen panel / world HUD | Source **Clip (dopamine-by-kv)**, **Crown Bars**, **Synthwave**, background **Passthrough**, Feel **Normal**, meter empty |
| Source | **Clip (elevation-by-damtaro)** |
| Visual / palette | **Multi-Ring Spectrum**, **Ocean** |
| Feel | Calm, then Normal, then Live (meter still empty on the clip) |
| Music meter | **Demo signal**, `Normal  B###- M##-- T#---  144 bpm  BEAT` (`music-beat-frame: True`) |
| Background | **Passthrough** → **Gradient** |
| Recenter | `PlaceStage` |
| Loopback | Selected. **Loopback [Quest]: awaiting permission — Waiting for MediaProjection consent…** |

The panel copy matches the desktop shots. Quest-only differences in that manifest: mode Immersive, boot background Passthrough, loopback waiting on MediaProjection, and a higher demo BPM (144 vs 60) because the beat window differed.

The black PNGs are not embedded. Putting eleven identical black frames in the page would not show the UI.

Meta XR Simulator was the system OpenXR runtime. It was not deactivated (`metavr xrsim runtime deactivate` needs an administrator password in this session). No simulator framebuffer was recorded for Quest. A simulator frame would also omit composition layers and would have to be labeled as a simulator frame.
