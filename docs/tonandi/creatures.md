# Creatures

Each clip is 4 seconds at 12 fps. The footer is the fake spectrum driving that frame: bass, mid, treble, beat, hand response, spectrum response. The pointer enters after about 1.1 s. These are sim renders, not headset captures.

| # | Name | Span | Strands | What audio does | What a hand does |
|---|---|---|---|---|---|
| 22 | Filament Meadow | 6.5 × 4.5 m | 640 blades, 12 stalks | Bass lengthens and sways, mids flutter, treble raises motes | Parts blades inside 0.55 m |
| 23 | Crimson Branch | ~2 m tall, ring ~1.8 m | 16 limbs, 4 seeds | Mids lengthen limbs, beats widen the ring, treble orbits seeds | Nearest limb bends toward the pointer |
| 24 | Tendril Quartet | ±1.85 m | 4 × 32 tendrils | Bass, low-mid, high-mid, treble, one creature each | Nearest creature reaches |
| 25 | Lumen Trail | stroke up to 200 points | 1 stroke + idle wisp | RMS thickens, centroid colours, beats spark | See [hands](hands.md) |
| 26 | Wire Terrain | 6.6 × 4.4 m | 45 × 29 sheet | Columns follow log bands | See [hands](hands.md) |
| 27 | Neural Veil | filaments up to ~1.5 m | 36 filaments, 6 blobs | Treble extends filaments, bass swells the body | See [hands](hands.md) |

## Filament Meadow

| Frame | What changed |
|---|---|
| Early | Short blades, little sway |
| Beat | Bass envelope lengthens the field |
| Hand | A gap opens around the pointer. Footer `hand` is the strongest part, in metres |

![Early](media/filament-meadow-early.png)

![Beat](media/filament-meadow-beat.png)

![Hand](media/filament-meadow-hand.png)

![Clip](media/filament-meadow.gif)

<video src="media/filament-meadow.mp4" controls width="800"></video>

[MP4](media/filament-meadow.mp4)

## Crimson Branch

The ring is the beat meter. Seeds are the four dots. The footer `hand` value is how far the nearest limb has turned toward the pointer (0 when the hand is absent).

![Early](media/crimson-branch-early.png)

![Beat](media/crimson-branch-beat.png)

![Hand](media/crimson-branch-hand.png)

![Clip](media/crimson-branch.gif)

<video src="media/crimson-branch.mp4" controls width="800"></video>

[MP4](media/crimson-branch.mp4)

## Tendril Quartet

| Creature | Place | Band group | Shape |
|---|---|---|---|
| Anemone | −X, +Z | Bass, bands 0–11 | Long rays |
| Bush | +X, +Z | Low mid, bands 12–23 | Curled rays |
| Jelly | −X, −Z | High mid, bands 24–35 | Drooping bell |
| Fan | +X, −Z | Treble, bands 36–47 | Forward wedge |

Centroid picks which core flares in the Unity visual. The sim render shows length, not the flare.

![Early](media/tendril-quartet-early.png)

![Beat](media/tendril-quartet-beat.png)

![Hand](media/tendril-quartet-hand.png)

![Clip](media/tendril-quartet.gif)

<video src="media/tendril-quartet.mp4" controls width="800"></video>

[MP4](media/tendril-quartet.mp4)
