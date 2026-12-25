# Current UI review

Reviewed 25 Dec 2026 from `ScreenUi.cs`, `WorldSpaceHud.cs`, `HudCopy.cs`, the README control list, README stills, and Meta XR Simulator promo frames from 24 Dec 2026. Phone taps and a fresh worn-Quest pass are still unrecorded.

The 5 Dec audit in [index.md](index.md) describes the old IMGUI rows. Use this page for the controls that ship now.

## Surfaces

| Surface | Chrome | Input |
|---|---|---|
| Desktop / windowed | Bottom dock, scene browser, Music sheet, Look sheet, toast, notice, first-run hint | Mouse, keys |
| Phone / tablet | Same dock, stacked; no volume slider | Tap, drag, pinch |
| Phone AR | Same phone dock; AR hint | Tap; walk to look |
| Headset | World panel 0.36 × 0.248 m, lectern tilt | Hands or controllers |

## Desktop and phone elements

| Element | What it shows or does | Review |
|---|---|---|
| Scene chip | Thumb, name, group, `n of 74` | Primary browse target. Thumb is empty for almost every scene. |
| Prev / next / auto | Step catalog; auto waits for a beat after 28 s | Clear. Arrow keys ignore the browser filter, which the README already says. |
| Transport | Prev, play/pause, next | Play is track-only. Fine. Phone has no volume; hardware buttons cover it. |
| Now playing | Title and artist, or Microphone / Test signal / System audio; bpm when found | Stronger than the headset, which still shows file names. |
| Meters | Bass, mid, treble | Small but enough. |
| Volume | Desktop slider, tracks only | Hidden on phones. |
| Music | Opens source sheet, including Open a file | Matches phone and desktop habit. |
| Look | Palette swatches, backdrop, Calm/Normal/Live, Recentre, Surprise me, Privacy | The right grouping. Recentre spelling differs from headset Recenter. |
| Hide / Controls | Eye button; H; Controls chip when hidden | Discoverable on desktop. Phone relies on tap. |
| Browser | All, Spectrum, Waves, Light, Fractals, Creatures, Mobiles; shuffle; close | Fractals is in code. README stills still show six chips and 53 scenes. |
| Hint | Desktop keys or tap/AR line, plus flash notice | 12 s, then gone. No Help to recall it. |
| Toast | Scene name and group | Useful after auto-advance. |
| Notice | Mic or capture problems | Screens only. |
| AR privacy | Google Privacy Policy and ARCore data use | Present on Android AR Look sheet. |

Idle: dock fades after 6 s without pointer movement and stays up while a sheet is open.

## Headset panel elements

| Element | Current copy | Review |
|---|---|---|
| Title | XR MUSIC VIZ in the 24 Dec capture; code says VIBE VISION | Pick one public name and recapture. |
| Input mode | `hands` or `controllers` | Useful, easy to miss. |
| Source / Scene / Palette / Backdrop | Labels plus values | Readable. Source still uses Demo signal, Loopback, Clip (file). |
| Music line | Feel, meters, tempo, beat flag | Compact. No title or artist. |
| Back, Next | Step scenes | Only browse path. 74 scenes is a long walk. |
| Palette, Backdrop | Cycle | Same as keys P and B. |
| Source | Cycle | Skips microphone until permission exists. No prompt. |
| Feel | Shows Calm / Normal / Live | Good. |
| Recenter, Pin / Unpin | Move panel and stage; lock grab | Needed. |
| Hide, Privacy | Put panel away; open policy | Hide is new versus the 5 Dec photo. |
| Fingertip dots, aim ray | Show tracking | Needed for first-time hands. |

The 5 Dec Quest photo still shows the older panel without Hide and Privacy. Do not use it as the current store shot.

## Cross-surface problems

1. Three names in UI, README and player settings.
2. Headset has less UI than screens: no browser, no transport, no volume, no persistence, no flash notice.
3. Browser tiles have no pictures, so the catalog looks unfinished.
4. README and store stills lag the dock, the 74-scene count and the headset Hide/Privacy row.
5. Promo frames from 24 Dec are usable, but Aestrethra and Flow Warp first frames are nearly black. Those scenes cannot lead a reel until the opening beat is brighter.
6. Creature touch is explained in the README and barely hinted on screen.

## What is already in good shape

- Dock information density is close to a desktop player.
- Look sheet palettes are labelled, including Okabe-Ito.
- Phone layout stacks instead of shrinking desktop chrome.
- Headset buttons are large plates with hover and press states.
- Privacy is reachable from Look and from the headset panel.

## Recapture list before store or ads

1. Desktop dock, browser with Fractals, Look sheet, Music sheet, current 74 count, no Development Build if the capture build can hide it.
2. Phone portrait of the same four states, plus one AR frame on a real phone.
3. Quest passthrough of the current panel, hidden panel, and Phosphor Chandelier at the shipped height.
4. Generate the missing scene thumbnails with GalleryCapture.
