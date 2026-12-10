# iOS AR (ARKit)

**When:** 5 Dec 2026, about 10:01am America/Los_Angeles  
**Device:** iPhone 17 Pro Simulator (`0C787016-987A-4D73-BB0F-28377A0FBE85`), iOS 27, booted on this Mac.  
**Build:** `IosBuild` with `-simulator 1`, then `xcodebuild` Debug for `iphonesimulator`. Installed with `simctl`. Not a physical iPhone.

The tour reported **Flat**, **1206×2622**, primary surface the on-screen panel. There is **no ARKit camera** in these frames. These PNGs predate the current lectern. The world HUD on current main is the Quest photo in [quest-3.md](quest-3.md). On current main each on-screen row is the button. The Simulator cannot show the camera background, so the app stays on a solid clear instead of a live room. Background starts at **Solid**, not Passthrough.

The loopback line is drawn on every panel shot, because the iOS backend is **unsupported** rather than idle. It ignores the top safe area, so it cuts across the Palette row: **Loopback [iOS]: unsupported — iOS / visionOS: system audio capture is unavailable for third-party apps.** Loopback was not selected (`loopback-selected: False`).

## On-screen panel

**Clip (dopamine-by-kv)**, **Crown Bars**, **Synthwave**, **Solid**, pin **free**, recenter **overhead**, Feel **Normal** with an empty meter.

![iOS Simulator on-screen panel](images/ios-ar/onscreen-panel.png)

## World HUD

Same rest state. Status text and the poke buttons overlap, same layout as the desktop world HUD. In the captured build a development console sits under the panel. It shows the error `Cannot get data on compressed samples for audio clip "dopamine-by-kv"` (Unity advises Decompress On Load) between repeated `Particle Velocity curves must all be in the same mode` errors. The audio importer and the particle velocity curves were changed after this capture. That console is the development player, not a product control.

![iOS Simulator world HUD](images/ios-ar/world-hud.png)

## Source

Next source: **Clip (elevation-by-damtaro)**.

![iOS source](images/ios-ar/source.png)

## Visual and palette

**Multi-Ring Spectrum**, palette **Ocean**.

![iOS visual and palette](images/ios-ar/visual-palette.png)

## Feel

Calm, Normal, and Live. The bars stay empty because the source is still the clip. The Normal frame is the same pixels as the visual/palette shot, because Feel was already Normal.

![Feel Calm](images/ios-ar/feel-calm.png)

![Feel Live](images/ios-ar/feel-live.png)

## Music meter

**Demo signal**, beat frame: **Normal  B###- M##-- T#---  120 bpm  BEAT**.

![iOS music meter](images/ios-ar/music-meter.png)

## Background

**Solid** to **Gradient**.

![iOS background](images/ios-ar/background.png)

## Recenter

**Place** ran. The row still reads **overhead**.

![iOS recenter](images/ios-ar/recenter.png)

## Loopback

The status line is the platform limit, not a capture. Source stays **Demo signal**.

![iOS loopback status](images/ios-ar/loopback-status.png)
