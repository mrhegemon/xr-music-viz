# Devices and the grove

One high tier, shared. Ribbon meshes carry the density so the draw count stays inside the plan ceilings. Numbers below are the plan budgets in [PLAN.md](../PLAN.md) §11, not a new profile capture.

| Headset | Display | Frame | Plan ceiling | How this scene uses it |
|---|---|---|---|---|
| Quest 3 | XR2 Gen 2, about 110° | 72 Hz floor, 90 Hz target | 150 draws, 200k triangles, ≤ 8 ms GPU | Stereo. Ribbons instead of a line renderer per strand. Grove budgeted under 72 renderers. |
| Modern iPhone | A-series, one view or AR | 60–120 fps | 100 draws, 150k triangles, ≤ 10 ms GPU | Same meshes. A single view has more fill headroom than Quest stereo. |
| XREAL Aura | Reality Elite puck, Sony micro-OLED 1920×1200 per eye, 70° FOV, up to 120 Hz, 32 ppd, optical see-through, 1050 nits | Up to 120 Hz | Same mobile ceiling. See-through hates a solid slab. | Emissive ribbons. The 70° cone does not hold the 6.5 m meadow at once; you turn and walk. Wire fill alpha is about 0.07 so it does not fog the room. |

Aura facts are from XREAL’s specification page and the November 2026 reviews (Tom’s Hardware, Android Authority): dual 1920×1200 panels, 70° X Prism optics, X1S coprocessor in the glasses, Snapdragon Reality Elite in the puck, hand tracking, 6DoF.

## Grove

Index 28. Child offsets in metres, chandelier space:

| Organism | X | Y | Z |
|---|---|---|---|
| Filament Meadow | 0 | −0.35 | 0 |
| Crimson Branch | 2.8 | 0.1 | −0.55 |
| Tendril Quartet | 0 | 0.7 | 0 |
| Lumen Trail | 0 | −0.15 | 0 |
| Wire Terrain | 0 | −1.15 | 0.35 |
| Neural Veil | −2.2 | 1.05 | 0.45 |

Span, including the meadow width, is over 8 m. The pointer is shifted into each child before that child ticks, so a hand on the meadow does not also pinch the branch.

![Grove early](media/tonandi-grove-early.png)

![Grove on a beat](media/tonandi-grove-beat.png)

![Grove with the pointer](media/tonandi-grove-hand.png)

![Grove clip](media/tonandi-grove.gif)

<video src="media/tonandi-grove.mp4" controls width="800"></video>

[MP4](media/tonandi-grove.mp4)

## What is not in these pictures

| Missing | Why |
|---|---|
| Quest 3 framebuffer of the new organisms | Unity 6000.3.14f1 is not on the machine that rendered this gallery. Grove stills that are in the repo are [docs/ui/images/grove](../ui/images/grove/grove-wide.png). They are not a Quest capture. The Quest world HUD photo is [docs/ui/images/quest-world-hud.jpg](../ui/images/quest-world-hud.jpg) |
| iPhone or Aura passthrough | No headset on this machine |
| Particle motes and bloom shells | The sim raster draws the structural lines and a few dots. Particles are in the Unity visuals only |
| Palette colours | The raster uses fixed creature colours. In the player, colours come from the active palette |

The EditMode tests build the Unity ribbons and assert they move. They were not executed here, for the same reason.
