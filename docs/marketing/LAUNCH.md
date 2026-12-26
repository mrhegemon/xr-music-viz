# Marketing, documentation, video and tutorial prep

Updated 26 Dec 2026. Use **Vibe Vision** in listings. Unity builds generate sound with Arcane Synth. The [licensing inventory](../LICENSING.md) covers the recordings in older versions. Keep development builds private and check each release package before distribution.

The promo site lives in [`docs/`](../index.html). GitHub Pages deploys directly from `main` (`/docs`).

## Website and new media

Use [the landscape film](../media/vision-reel.mp4) for the trailer and [the vertical film](../media/vision-portrait.mp4) for portrait viewing. Both are edits of the simulator captures below with a continuous Arcane Synth soundtrack, assembled at 30 fps using a 112 BPM cut grid. They are not worn-headset or phone recordings.

| Asset | Size | Duration | Contents |
|---|---|---|---|
| [Hand controls](../media/hand-controls.mp4) · [poster](../media/hand-controls.webp) | 1280 × 720 | 12 s | Scripted Unity preview of the updated panel, scene changes and two-handed scaling with Arcane Synth |
| [Landscape](../media/vision-reel.mp4) · [poster](../media/vision-reel.webp) | 1280 × 720 | 21.43 s | Palm controls, pads, scene changes and a two-hand gesture |
| [Portrait](../media/vision-portrait.mp4) · [poster](../media/vision-portrait.webp) | 720 × 1280 | 12.87 s | Four vertical shots and four center crops from the landscape showcase |
| [Share image](../media/vibe-vision.jpg) | 1200 × 630 | Still | Web identity and the Mobius Ridge particle effect |

[Rebuild and verification instructions](../../tools/web/README.md) cover the cuts, thumbnails and share art. The homepage and gallery link directly into the 12 browser scenes. The full 80-scene catalog and native simulator films are separate from the live browser player.

## Positioning

One line: 80 music-reactive 3D scenes and a playable Eldritch VR synth that stand in your room — on headset, phone, or desktop.

Proof points that are true today:

- 80 authored 3D scenes in six groups (including 6 Pulsr-inspired scenes: Pulsar Ridge, Mobius Ridge, Vinyl Grooves, Radar Sweep, Spectral Totem, Wave Ducks)
- Phosphor Chandelier as the signature centerpiece
- Doctor Strange–inspired Eldritch hand & controller UX: counter-rotating palm mandalas, left palm-up HUD summon, curved golden casting rays, right pinch-flick scene casting, controller thumbsticks, and braided two-hand energy scaling tether
- Built-in procedural **Arcane Synth**: 16-step Beat Generator (House, Synthwave, Breakbeat, Ambient), curved 8-pad hexagonal 3D Sound Pad deck (4 velocity-sensitive drums + 4 scale-locked synth chords), and mid-air Arcane Harp
- Six palettes, including color-blind-friendly Okabe-Ito
- Calm / Normal / Live reactivity modes
- On-device audio analysis, no account, no cloud upload
- Desktop player with a scene browser

Claims to hold until a worn-hardware pass:

- Real microphone on Quest or phone
- Phone AR on hardware
- System audio on Android or Quest
- Pico, Android XR, visionOS immersive

## Listing copy

**Short (80 chars).** 80 music-reactive XR scenes, built-in VR synth, 16-step beat maker & sound pads.

**Headset.** Put on a Quest and conjure a crystal chandelier, Pulsar Ridge, or Mandelbulb in the air with Eldritch hand mandalas. Tap Pads or Beat to play the built-in 16-step VR synth, 8-pad hexagonal drum & chord deck, and mid-air Arcane Harp. Step through 80 scenes across 6 palettes. Use Calm if flashes bother you. Audio stays on the device.

**Phone.** Turn live sound or built-in procedural beats into 80 music-reactive 3D scenes, pick a palette, and tap to hide controls. On a supported phone, place visuals in your room with AR.

**Desktop.** Orbit 80 music-reactive 3D scenes, browse by group, jam on the built-in Arcane Synth (`K`, `J`, `1–8`), and hide the dock while a track plays.

**Photosensitivity.** Some scenes flash. Calm disables beat bursts and reduces intensity. It does not remove every flash.

## Documentation state

| Page | Use | State |
|---|---|---|
| `README.md` | Builder & user docs | Updated 26 Dec 2026: Vibe Vision, 80 scenes, Arcane Hands, VR Synth/Pads, feature video commands |
| `docs/VR-INSTRUMENTS.md` | VR instrument design & roadmap | Written 26 Dec 2026 |
| `docs/ui/current.md` | UI inventory | Updated 26 Dec 2026 for 80 scenes, VIBE VISION panel, Pads/Beat & Eldritch hands |
| `docs/COMPETITORS.md` | Market review | Updated 26 Dec 2026 |
| `docs/privacy.md` | Store policy | Ready to host; site has `docs/privacy.html` |
| `docs/store/release.md` | Multi-store submission | Updated 26 Dec 2026 with iOS, Google Play, PICO, Quest copy & full video manifest |
| `docs/horizon-submit.md` | Meta Horizon submission | Updated 26 Dec 2026 for 80 scenes, Arcane Synth & Eldritch hands |
| `docs/index.html` / `scenes.html` / `guide.html` | Public promo site | Updated 26 Dec 2026 with all 5 rendered feature videos & stills; deployed via GitHub Pages `/docs` |

## Rendered feature videos (26 Dec 2026)

Captured at 30 fps in the standalone Meta XR Simulator player (`-promoReel <dir> [-promoClip <mode>] -promoQuit`) with 48 kHz stereo procedural audio from `ArcaneSynthInput` (no uncleared sample tracks):

| Clip | Mode flag | Format | Length | Web copy (`docs/media/`) | Store master (`Builds/Promo/`) | What it shows |
|---|---|---|---|---|---|---|
| Main Dynamic Trailer | `reel` (default) | 16:9 `1280×720` | 22 s | `quest-sim-reel.mp4` | `vibe-vision-dynamic-reel.mp4` | Natural orbit across 6 scenes, World HUD pokes, Eldritch mandalas, Sound Pads, two-hand tether, Air Harp |
| Doctor Strange Hands & UI | `arcane-hands` | 16:9 `1280×720` | 12 s | `arcane-hands-ui.mp4` | `vibe-vision-arcane-hands.mp4` | Left palm-up HUD summon bloom, curved golden casting rays, pinch-flick cast, braided two-hand tether |
| VR Synth & Sound Pads | `vr-synth` | 16:9 `1280×720` | 14 s | `vr-synth-pads.mp4` | `vibe-vision-vr-synth-pads.mp4` | 8-pad curved hexagonal deck (`KICK`..`OCT`), 16-step Beat Generator (`Synthwave`/`House`/`Breakbeat`), Air Harp |
| Pulsr 3D Scenes Beauty | `pulsr-scenes` | 16:9 `1280×720` | 15 s | `pulsr-scenes.mp4` | `vibe-vision-pulsr-scenes.mp4` | Unobstructed full-bleed beauty orbit of all 6 Pulsr scenes (`Pulsar Ridge`, `Mobius Ridge`, `Vinyl Grooves`, `Radar Sweep`, `Spectral Totem`, `Wave Ducks`) |
| Portrait Store Preview | `portrait-store` | 9:16 `720×1280` | 12 s | `store-portrait-preview.mp4` | `vibe-vision-portrait-9x16.mp4` | Vertical 9:16 Apple App Store & Google Play preview |

Do not use `docs/media/quest-3-running.png` (broken stereo spectrogram) or the 5 Dec Quest HUD photo as current UI.

## Tutorial scripts

### Browser, 30 seconds

1. On the homepage, enable the preview audio. Step from Mobius Ridge to Pulsar Ridge.
2. Choose Play live, then Start audio. Drag to move around the ridge.
3. Press S to select another scene, then 1–8 to add percussion and chords.
4. Press P to change colors. Press H to hide the controls and H again to bring them back.

### Native desktop, 45 seconds

1. Open the window. Phosphor Chandelier is already moving.
2. Press Tab, pick Pulsar Ridge or Laser Hall, close the browser.
3. Press `K` to show the 3D Sound Pad deck, `J` for the 16-step beat, and tap `1–8` to jam.
4. Open Look, switch palette to Ocean, set Calm, close.
5. Press H. Move the mouse to bring Controls back.

### Phone, 40 seconds

1. Launch. Tap empty space to hide the dock.
2. Tap again, open Music, choose Arcane Synth or Test signal.
3. Open Look, pick a palette.
4. If AR is available, walk around the scene. Recentre from Look.

### Headset, 60 seconds

1. Raise your left palm toward your eyes (~0.4 s) to summon the VIBE VISION panel with Eldritch hand mandalas.
2. Poke or cast curved golden rays at Next, Palette, and Feel.
3. Tap **Pads** and **Beat** to summon the curved 8-pad Sound Pad deck and 16-step Beat Generator; strike drums & chords or pinch-hold in open space for the mid-air Arcane Harp.
4. Two-hand pinch-grab to stretch the braided energy tether and scale the 3D sculpture; tap Pin to lock it.
5. Hide the panel; left palm-up or Menu brings it right back.

## Store media checklist

- Icon: `Assets/XrMusicViz/Icon/icon-1024.png`
- Feature graphic: `docs/assets/arcane-tether.png`, `docs/assets/vr-synth-pads.png`, or `docs/assets/pulsar-ridge.png`
- Landscape trailers: `Builds/Promo/vibe-vision-dynamic-reel.mp4` (+ feature cuts `arcane-hands`, `vr-synth-pads`, `pulsr-scenes`)
- Vertical mobile preview: `Builds/Promo/vibe-vision-portrait-9x16.mp4`
- Privacy URL: hosted `docs/privacy.md` / `docs/privacy.html`

## Open items before live store launch

- Replace or supplement simulator footage with a worn Quest 3 passthrough capture once a headset pass is recorded
- Recapture desktop & phone dock stills showing the full 80-scene browser (current desktop/phone dock stills show the earlier 53-scene browser)
