# Visual catalog

> Out of date. The placement table and the controls table below describe the first version: a headset now hangs the stage 2 m above the head and 0.25 m forward (set on `Main.unity`; the code defaults are 1.75 m and 0.85 m), the desktop camera orbits instead of mapping the mouse into the stage, and a tap on a phone hides or shows the controls instead of changing the scene. See the note on [README.md](README.md).

Cycle with **[V]**, a tap, the world-HUD Visual button, or the right controller B button. Indices 0–21 are the set that was already on `main`. 22–28 are appended. The list below stops at 28: the app now has 60 scenes (indices 29–59 were added later), and the [README](../../README.md#scenes) lists all of them.

The on-screen panel and the world HUD both show the current visual's name.

## Full list

| # | Name | Cluster | Picture in this repo |
|---|---|---|---|
| 0 | Crown Bars | Spectrum | [device still](../media/viz-crown-bars.png) |
| 1 | Multi-Ring Spectrum | Spectrum | [device still](../media/viz-multi-ring.png) |
| 2 | Ripple Terrain | Waves | — |
| 3 | Dual-Hub Wave Bridge | Waves | — |
| 4 | Orbital Particle Orb | Particles | — |
| 5 | Jagged Neon Ribbons | Particles | — |
| 6 | Spiral Ribbons | Stem | — |
| 7 | Tiered Halos | Stem | — |
| 8 | Pulse Starburst | Particles | — |
| 9 | Spectrogram Canopy | Waves | — |
| 10 | Pillar Field | Spectrum | — |
| 11 | Synthwave Canopy | Waves | — |
| 12 | Circular Wave Halo | Waves | — |
| 13 | Sphere Wave Cage | Waves | — |
| 14 | Hard-Cut Burst | Particles | — |
| 15 | Bloom Nova | Particles | [preview](../asap-viz/bloom-nova-preview.jpg) |
| 16 | Stem Band Layers | Stem | [preview](../asap-viz/stem-band-layers-preview.jpg) |
| 17 | Feedback Trail Vortex | Stem | [preview](../asap-viz/feedback-trail-vortex-preview.jpg) |
| 18 | Particle Cascade Canopy | Particles | [preview](../asap-viz/particle-cascade-canopy-preview.jpg) |
| 19 | Aurora Ribbon Bloom | Particles | [preview](../asap-viz/aurora-ribbon-bloom-preview.jpg) |
| 20 | Radial Bars | Spectrum | [device still](../media/viz-radial-bars.png) |
| 21 | Spectrogram Panel | Waves | — |
| 22 | Filament Meadow | Tónandi | [sim clip](creatures.md#filament-meadow) |
| 23 | Crimson Branch | Tónandi | [sim clip](creatures.md#crimson-branch) |
| 24 | Tendril Quartet | Tónandi | [sim clip](creatures.md#tendril-quartet) |
| 25 | Lumen Trail | Tónandi | [sim clip](hands.md#lumen-trail) |
| 26 | Wire Terrain | Tónandi | [sim clip](hands.md#wire-terrain) |
| 27 | Neural Veil | Tónandi | [sim clip](hands.md#neural-veil) |
| 28 | Tónandi Grove | Tónandi | [sim clip](devices.md#grove) |

## Where the stage sits

| Surface | Anchor | Background |
|---|---|---|
| AR passthrough | 1.75 m above the head, 0.85 m forward | Room shows through. Only emissive geometry draws. |
| VR room | Same anchor | Solid or gradient, plus the floor cue |
| Desktop player | Same anchor | Same visuals. Mouse maps into the chandelier volume. |

![VR room, Crown Bars](../media/viz-vr-room.png)

## Controls

| Action | Hands | Keyboard | Touch | Quest controllers |
|---|---|---|---|---|
| Next source | Poke Source | S | | Right A |
| Next visual | Poke Visual | V | Tap | Right B |
| Next palette | Poke Palette | P | | Left X |
| Background | Poke Backdrop | B | | Left Y |
| Recenter | Poke Recenter | R | | Menu |
| Pin stage | Poke Pin | | | |
| Move stage | Pinch near the stage | | | Grip near the stage |
| Draw / push organisms | Pointer in the volume | Mouse, left button pinches | | Grip or trigger |

Hands also press a HUD button by starting a pinch while pointing at it, and controllers do the same with grip or trigger while the hand-tracking subsystem is not running. Recenter on the world HUD also unpins the stage and brings the HUD panel back in front of the viewer. `R` and the Menu button move the stage only, and do nothing while it is pinned.

## Audio sources

| Source | What it is |
|---|---|
| Microphone | Live mic, analysed on device |
| Demo | Deterministic synthetic signal |
| Loopback | System audio where the OS allows it |
| Clips | Inspector and StreamingAssets loops |

Analyzer, shared by every visual: 48 log bands, waveform, RMS, loudness, bass / mid / treble, flux, centroid, bass / mid / treble beats, pulse. The new organisms do not add a capture path.

## Device stills already in the tree

| Surface | Still |
|---|---|
| Quest 3 | ![Quest](../media/quest-3-running.png) |
| Android AR | ![Android AR](../media/android-ar-running.png) |
| Android XR flat | ![Android XR](../media/android-xr-flat-running.png) |
| visionOS simulator | ![visionOS](../media/visionos-simulator-running.png) |
| iOS simulator | ![iOS](../media/ios-simulator-home.png) |
