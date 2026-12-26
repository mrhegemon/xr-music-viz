# Current UI review

Reviewed 26 Dec 2026 from `ScreenUi.cs`, `WorldSpaceHud.cs`, `ArcaneHandsVisual.cs`, `ArcanePadRig.cs`, `HudCopy.cs`, the README control list, and Meta XR Simulator feature videos rendered 26 Dec 2026. Phone taps and a fresh worn-Quest pass are still unrecorded.

The 5 Dec audit in [index.md](index.md) describes the old IMGUI rows. Use this page for the controls that ship now.

## Surfaces

| Surface | Chrome | Input |
|---|---|---|
| Desktop / windowed | Bottom dock, scene browser, Music sheet, Look sheet, toast, notice, first-run hint, optional 3D Sound Pad deck (`K`) | Mouse, keys (`K`, `J`, `1–8` for Arcane Synth) |
| Phone / tablet | Same dock, stacked; no volume slider | Tap, drag, pinch |
| Phone AR | Same phone dock; AR hint | Tap; walk to look |
| Headset | World panel 0.36 × 0.248 m (obsidian smoked glass + Eldritch gold trim, lectern tilt) + curved 8-pad hexagonal 3D Sound Pad deck &amp; 16-step LED arc | Hands (Eldritch mandalas, curved golden rays, palm-up summon, pinch-flick, Air Harp) or controllers (rays + thumbsticks) |

## Desktop and phone elements

| Element | What it shows or does | Review |
|---|---|---|
| Scene chip | Thumb, name, group, `n of 80` | Primary browse target. Thumb is empty for almost every scene. |
| Prev / next / auto | Step catalog; auto waits for a beat after 28 s | Clear. Arrow keys ignore the browser filter, which the README already says. |
| Transport | Prev, play/pause, next | Play is track-only. Fine. Phone has no volume; hardware buttons cover it. |
| Now playing | Title and artist, or Arcane Synth / Microphone / Test signal / System audio; bpm when found | Stronger than the headset, which still shows file names for clips. |
| Meters | Bass, mid, treble | Small but enough. |
| Volume | Desktop slider, tracks only | Hidden on phones. |
| Music | Opens source sheet, including Arcane Synth and Open a file | Matches phone and desktop habit. |
| Look | Palette swatches, backdrop, Calm/Normal/Live, Recentre, Surprise me, Privacy | The right grouping. Recentre spelling differs from headset Recenter. |
| Hide / Controls | Eye button; H; Controls chip when hidden | Discoverable on desktop. Phone relies on tap. |
| Browser | All, Spectrum, Waves, Light, Fractals, Creatures, Mobiles; shuffle; close | Fractals + 6 Pulsr scenes are in code (80 total). Desktop/phone stills still show the earlier 53-scene browser. |
| Hint | Desktop keys or tap/AR line, plus flash notice | 12 s, then gone. No Help to recall it. |
| Toast | Scene name and group | Useful after auto-advance. |
| Notice | Mic or capture problems | Screens only. |
| AR privacy | Google Privacy Policy and ARCore data use | Present on Android AR Look sheet. |

Idle: dock fades after 6 s without pointer movement and stays up while a sheet is open.

## Headset panel &amp; Arcane Hands elements

| Element | Current copy / behavior | Review |
|---|---|---|
| Title | `VIBE VISION` (updated in UI &amp; 26 Dec simulator captures) | Unified with public store listing name. |
| Input mode | `hands` or `controllers` | Useful, clear in top-right corner. |
| Source / Scene / Palette / Backdrop | Labels plus values (`Arcane Synth`, `Demo signal`, `Loopback`, `Clip`) | Readable over deep obsidian panel fill (`alpha 0.995`) with Eldritch gold trim. |
| Music line | Feel, meters, tempo, beat flag | Compact. |
| Row A: Back, Next, Palette, Backdrop | Step all 80 scenes; cycle palettes &amp; backdrops | Supplemented by right pinch-flick and right thumbstick X. |
| Row B: Source, Feel, Recenter, Pin | Cycle source, Calm/Normal/Live, recenter panel/stage, lock grab | Supplemented by left thumbstick Y for Feel and left palm-up (~0.42 s) for summon/recenter. |
| Row C: Hide, Pads, Beat, Privacy | Hide panel, toggle 8-pad 3D Sound Pad deck (`Pads On`), toggle 16-step Beat Generator (`Beat On`), open privacy policy | Newly wired &amp; verified in 26 Dec feature videos. |
| Eldritch hand UX (`ArcaneHandsVisual`) | Counter-rotating palm mandalas, curved Bezier golden casting rays + mini-mandala reticles, braided two-hand scaling tether, 36 pooled rising ember sparks | Strong spatial affordance and visual delight. |
| Curved 8-pad deck (`ArcanePadRig`) | 4 velocity-sensitive drums (`KICK`, `SNARE`, `HAT`, `CLAP`), 4 scale-locked harmonic chords (`ROOT`, `3RD`, `5TH`, `OCT`), center Groove chip, live 16-step LED bar | Anchored ergonomically beneath the HUD with shockwave rings on hit. |

The 5 Dec Quest photo still shows the older panel without Hide, Pads, Beat, or Privacy. Do not use it as the current store shot.

## Remaining cross-surface items

1. Headset still lacks a visual grid scene browser, track volume slider, and PlayerPrefs persistence (right pinch-flick and thumbsticks speed up stepping through 80 scenes).
2. Browser tiles on desktop/phone are still missing generated thumbnails (`GalleryCapture -galleryThumbs`).
3. Desktop and phone README stills still lag the 80-scene count; headset simulator captures are now current (26 Dec 2026).
4. Creature touch is explained in the README and only briefly hinted on screen.

## What is already in good shape

- Public name **Vibe Vision** is now unified across README, store docs, World HUD, and 26 Dec promo videos.
- Dock information density is close to a desktop player, and phone layout stacks cleanly.
- Headset World HUD has high-contrast obsidian/gold styling, spring summon bloom, Eldritch hand feedback, and playable 3D Sound Pads + Beat Generator right below the panel.
- Privacy is reachable from Look and from the headset panel.

## Recapture list remaining

1. Desktop dock, browser with all 80 scenes, Look sheet, Music sheet (without Development Build watermark).
2. Phone portrait of the same four states, plus one AR frame on a real phone.
3. Worn Quest 3 passthrough capture of the updated `VIBE VISION` panel, Eldritch hand mandalas, and 8-pad deck.
4. Generate missing scene thumbnails with `GalleryCapture`.
