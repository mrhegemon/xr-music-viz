# Desktop / macOS windowed

**When:** 5 Dec 2026, about 9:19am America/Los_Angeles  
**How:** Unity editor Game view, Play mode, **Flat**, **1600×900**. Meta XR Simulator was the system OpenXR runtime; this capture left that runtime in place and did not start XR, so the view is the windowed panel, not an immersive session.  
**Build:** the editor player of current `main`, not a separate `Builds/Desktop/XRMusicViz.app` launch.

**Built player, 8 Dec 2026:** `Builds/Desktop/XRMusicViz.app` from `DesktopWindowBuild` was launched on macOS. Run with `-uiSelfTest`, it drove the on-screen controls with a virtual mouse and keyboard and passed all 15 checks, in the desktop layout and with `-uiHandheld`. The screenshots below are older and show the previous panel.

The on-screen panel is the primary control. The world HUD is the same actions as poke buttons in front of the camera. Shots isolate one surface. These PNGs predate the current controls. The headset world HUD is the Quest photo in [quest-3.md](quest-3.md).

## On-screen panel

Title reads **XR Music Viz · on-screen Flat**. Rows: Source, Visual, Palette, Background, Pin, Recenter, Feel. Footer: `S` source, `V` next, `,` previous, `P` palette, `B` background, `G` pin, `R` recenter, `[` `]` feel.

Rest state after boot: source **Clip (dopamine-by-kv)**, visual **Crown Bars**, palette **Synthwave**, background **Solid**, pin **free**, recenter **overhead**, feel **Normal** with an empty meter (`B---- M---- T----  -- bpm`). The bundled clip had not filled the meter yet.

![On-screen panel at rest](images/desktop-macos/onscreen-panel.png)

## World HUD

Same rest state, drawn as a world-space panel. Status text (source, visual, palette, background, Solid / free, the meter) shares the panel with the hint "Recenter places it overhead" and the buttons **Source**, **Visual**, **Palette**, **Background**, **Recenter**, and **Pin**. The lines overlap. That is how the mesh sits in this Game view, not a crop error.

![World HUD](images/desktop-macos/world-hud.png)

## Source

**Next** on Source moved from `dopamine-by-kv` to **Clip (elevation-by-damtaro)**. There is no separate picker window. The Source row is the picker.

![Source row after Next](images/desktop-macos/source.png)

## Visual catalog and palette

**Next** on Visual and Palette: **Multi-Ring Spectrum**, palette **Ocean**. The catalog is the visual list behind those buttons (45 visuals when this was captured, 60 now). This shot is that control, not a contact sheet of every visual.

![Visual and palette](images/desktop-macos/visual-palette.png)

## Feel

The Feel row is the name plus the meter. **Cycle** walks Calm → Normal → Live. These three frames are still on the clip, so the bars stay empty. The words change.

![Feel Calm](images/desktop-macos/feel-calm.png)

![Feel Normal](images/desktop-macos/feel-normal.png)

![Feel Live](images/desktop-macos/feel-live.png)

## Music meter

Switched to **Demo signal** and waited for a beat frame. The row reads **Normal  B###- M#--- T#---  60 bpm  BEAT**. The manifest recorded `music-beat-frame: True` and `music-bpm: 60`.

![Music meter on a beat](images/desktop-macos/music-meter.png)

## Background

**Next** moved background from **Solid** to **Gradient**. The row is the control. This crop does not include the dome.

![Background Gradient](images/desktop-macos/background.png)

## Recenter

**Place** calls the same recentering as the `R` key. The row stays **overhead**. Pin stays **free**.

![Recenter](images/desktop-macos/recenter.png)

## Loopback

**Loopback** was selected. Under the panel: **Loopback [Simulated]: capturing — Simulated loopback capturing.** The editor uses the simulated backend when no BlackHole device is required for the tour. Source row reads **Loopback**.

![Loopback status](images/desktop-macos/loopback-status.png)
