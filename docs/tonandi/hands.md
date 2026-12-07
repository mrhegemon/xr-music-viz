# Hands

The app already tracks a pointer in `HandsPointer`: XR hands when the subsystem is running, otherwise the controller tip. Creature code only receives that sample, plus a desktop fallback. The world HUD reads the same sample but applies its own press rules (see [Controls in the root README](../../README.md#controls)).

| Pointer | When it counts as contact | Pinch |
|---|---|---|
| XR hand | Tracked. Presence is enough to draw the trail (`Direct`). | Thumb–index, or the Meta aim pinch |
| Controller | Grip or trigger | Same buttons. Strength is the larger of grip and trigger |
| Desktop mouse | Always mapped into the chandelier volume | Left button. Hover is a light touch (strength 0.35) |

The mouse is a viewport map, not a ray at the overhead plane. A level gaze is parallel to that plane, so a ray would miss.

## Lumen Trail

An XR hand draws by presence. A controller or the mouse draws only while pinching, so a desktop cursor does not paint just by hovering. RMS sets the thickness (`spectrum` on the footer is that width). The footer `hand` number is how many points are in the stroke.

| Time in the clip | Stroke |
|---|---|
| Before 0.25 s | Idle wisp only. Count stays 0 |
| After 0.25 s | Pinch lays a curve. The head is the bright bead |

![Early wisp](media/lumen-trail-early.png)

![Stroke on a beat](media/lumen-trail-beat.png)

![Stroke](media/lumen-trail-hand.png)

![Clip](media/lumen-trail.gif)

<video src="media/lumen-trail.mp4" controls width="800"></video>

[MP4](media/lumen-trail.mp4)

## Wire Terrain

A tracked pointer raises a mound (a push). A pinch pulls the same wires higher. In the clip the pointer slides across the sheet and starts pinching after 2.4 s. The peak under the dot is the pinch.

| Gesture | Extra height at the pointer |
|---|---|
| Absent | 0 |
| Push (hover / tracked, not pinching) | up to about 0.28 m |
| Pinch | up to about 0.85 m |

![Audio only](media/wire-terrain-early.png)

![Beat, before the pinch](media/wire-terrain-beat.png)

![Pinch peak](media/wire-terrain-hand.png)

![Clip](media/wire-terrain.gif)

<video src="media/wire-terrain.mp4" controls width="800"></video>

[MP4](media/wire-terrain.mp4)

## Neural Veil

Treble sets filament length. A pointer inside 2.6 m draws the membrane toward that point. A pinch pulls harder. The gold discs are the membrane. The cyan lines are the filaments.

![Early](media/neural-veil-early.png)

![Beat](media/neural-veil-beat.png)

![Hand](media/neural-veil-hand.png)

![Clip](media/neural-veil.gif)

<video src="media/neural-veil.mp4" controls width="800"></video>

[MP4](media/neural-veil.mp4)

## The other three

Filament Meadow, Crimson Branch, and Tendril Quartet also answer a nearby pointer (part, bend, reach) so the same hand sample is tested on every organism. The three above are the ones whose stills are the touch interaction.
