# Marketing, documentation, video and tutorial prep

Prepared 25 Dec 2026. Public name for listings: **Vibe Vision**. Do not publish development builds. Sample tracks stay out of store players.

The promo site lives in [`site/`](../../site/index.html). GitHub Pages is set to deploy that folder from `main` through `.github/workflows/pages.yml`.

## Positioning

One line: music visuals that stand in the room, on a headset, a phone or a desktop.

Proof points that are true today:

- 74 authored scenes in six groups
- Phosphor Chandelier as the signature
- Six palettes, including Okabe-Ito
- Calm / Normal / Live
- On-device analysis, no account
- Desktop player with a scene browser

Claims to hold until a device pass:

- Real microphone on Quest or phone
- Phone AR on hardware
- System audio on Android or Quest
- Pico, Android XR, visionOS immersive

## Listing copy

**Short.** 74 music-reactive scenes for headset, phone and desktop.

**Headset.** Put on a Quest and watch a crystal chandelier draw the song in the air. Step through spectrum crowns, light halls, fractals and creatures. Use Calm if flashes bother you. Audio stays on the device.

**Phone.** Open a scene, pick a palette, and hide the controls with a tap. On a supported phone the scene can sit in the room in front of the camera.

**Desktop.** Orbit the scene, browse 74 looks, and leave the dock hidden while a track plays.

**Photosensitivity.** Some scenes flash. Calm reduces beat bursts. It does not remove every flash.

## Documentation still to finish

| Page | Use | State |
|---|---|---|
| `README.md` | Builder docs | Current controls; product title still Vibe Viz |
| `docs/ui/current.md` | UI inventory | Written this pass |
| `docs/COMPETITORS.md` | Market review | Written this pass |
| `docs/privacy.md` | Store policy | Ready to host; site has a short version |
| `docs/store/release.md` | Submission | Draft listings exist |
| `site/` | Public promo | Ready to publish from `main` |
| Tutorial videos | Store and site | Shot lists below; not filmed on a worn headset |

## Video shot list

Capture 16:9 for desktop and site, 9:16 for phone stores, and a Quest passthrough take for Horizon.

| # | Length | Shot | Notes |
|---|---|---|---|
| 1 | 3 s | Icon to Phosphor Chandelier | Signature open |
| 2 | 6 s | Crown Bars with panel hidden | Hide UI for beauty frames |
| 3 | 6 s | Laser Hall | Strongest light scene in the 24 Dec reel |
| 4 | 6 s | Ink Marble | Colour and waves |
| 5 | 5 s | Feedback Trail Vortex | Motion |
| 6 | 5 s | Bloom Nova, then Cut to Calm | Show the comfort control |
| 7 | 8 s | Desktop dock, Tab browser, Look | Tutorial, not beauty |
| 8 | 8 s | Phone tap-hide and palette | Needs a real phone |
| 9 | 10 s | Quest: panel, Hide, look up at chandelier | Needs a worn headset |
| 10 | 4 s | End card: Vibe Vision, platforms, privacy | No track titles from the uncleared set |

Existing material: `Builds/Promo/quest3/` simulator reel and clips from 24 Dec 2026. Those frames still show the XR MUSIC VIZ panel. Recapture after the title matches the listing.

Do not use `docs/media/quest-3-running.png` (broken stereo spectrogram) or the 5 Dec Quest HUD photo as current UI.

## Tutorial scripts

### Desktop, 45 seconds

1. Open the window. Phosphor Chandelier is already moving.
2. Press Tab, pick Laser Hall, close the browser.
3. Open Look, switch palette to Ocean, set Calm, close.
4. Press H. Move the mouse to bring Controls back.

### Phone, 40 seconds

1. Launch. Tap empty space to hide the dock.
2. Tap again, open Music, choose the test signal.
3. Open Look, pick a palette.
4. If AR is available, walk around the scene. Recentre from Look.

### Headset, 60 seconds

1. Allow the microphone in system settings before launch if you want room audio.
2. Read the panel: scene, palette, Feel.
3. Poke Next twice, then Palette.
4. Hide the panel. Press Menu to bring it back.
5. Pinch-grab the scene if it is in reach. Pin to lock it.

## Store media checklist

- Icon: `Assets/XrMusicViz/Icon/icon-1024.png`
- Feature graphic: chandelier or Laser Hall, panel hidden
- Screenshots: one per surface, current UI only
- Trailer: shots 1–6 and 10
- Privacy URL: publish `site/privacy.html` and then point `StoreIdentifiers.PrivacyPolicyUrl` at it

## Open decisions

- Public name: Vibe Vision vs Vibe Viz
- Whether the site may show simulator captures before a worn-Quest trailer
- When to recapture README stills
