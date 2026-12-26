# Competitor review

Reviewed 25 Dec 2026 from public store pages, vendor sites and 2026 roundups. No competitor binary was installed. Facts below are listing claims, not a hands-on score.

Vibe Vision is the product name in `ProjectSettings`. The README still says Vibe Viz. The headset panel in the 24 Dec simulator capture still says XR MUSIC VIZ.

## What the market splits into

| Job | Typical products | Buyer expectation |
|---|---|---|
| Desktop live presets | MilkDrop 3, projectM, BeatDrop, Plane9, G-Force, Kauna | Play anything already on the computer. Hide the UI. Thousands of looks or one polished house style. |
| Desktop performance | Synesthesia, Resolume, VDMX | MIDI, scene decks, projector or stream output |
| Phone export | Avee Player, Spectra, AudioViz, Vizzy, Freebeat | Pick a song, pick a template, export a clip |
| Phone companion | Muviz Edge | Visuals over other music apps, no player of its own |
| Quest mixed reality | XRDrop, Roomlight | Passthrough, room scan, own files, radio, mic, Calm, hands |
| Quest sit-back player | Resonaut, Evryway Visualiser, Visual Music player | Local files, DLNA or radio, comfort modes, saved looks |

Vibe Vision is trying to be one authored 3D catalog on headset, phone and desktop. That is rare. The cost is that each surface is judged against the specialist on that surface.

## Desktop

| Product | Platforms | Price (listing) | UI pattern | Audio | Take for us |
|---|---|---|---|---|---|
| [MilkDrop 3](https://photism.app/learn/best-music-visualizer-software/) | Windows | Free | Fullscreen presets, hotkeys, almost no chrome | Any playing audio | Idle fade and H already hide our dock. We still lack a fullscreen "just the scene" default on first launch after the hint. |
| [projectM](https://freebeat.ai/articles/best-music-and-audio-visualizer-apps-and-software-for-pc-mac-and-mobile-in-2026) | Win, Mac, Linux, Android | Free | Frontend browser of MilkDrop presets | Audio input, tempo | Preset browsing is the desktop habit. Our Tab browser is the right analog. Thumbnails are still almost empty: only Phosphor Chandelier ships a thumb. |
| [BeatDrop 1.5](https://github.com/OfficialIncubo/BeatDrop-Music-Visualizer/releases) | Windows | Free | New Control Center: decks, lyrics, mouse/keyboard toys | MilkDrop engine | A second surface for VJs is out of scope. Lyrics and file drop are not. |
| [G-Force](https://www.soundspectrum.com/g-force/) | Win, Mac | Trial; Gold $20; Platinum $30 | Player plugin, standalone, screensaver, V-Bar | Line-in, mic, players | Ambient buyers want a composed look. Phosphor Chandelier is our G-Force-like hero. Marketing should lead with it. |
| [Plane9](https://www.plane9.com/) | Windows; legacy Rift/Vive | Free | Scene lists, playlists, 39 transitions | System audio, mic | Scene playlists and transitions. We have auto-advance, no crossfade. |
| [Synesthesia](https://freebeat.ai/articles/best-music-and-audio-visualizer-apps-and-software-for-pc-mac-and-mobile-in-2026) | Mac, Windows | $199 / $399 | Scene grid, live controls | DAW and live | Performance buyers want output routing. We do not. |
| [Photism](https://photism.app/learn/best-music-visualizer-software/) | Mac, Windows, browser, iPhone | $29 | Scenes and palettes, plugin parameters | Whatever it hears | Short setup is the ranking axis they publish. Our first-run hint is 12 seconds and then gone, with no Help control to bring it back. |
| [Pulsr](https://pulsrviz.app/) ([GitHub](https://github.com/1337raspberry/pulsrweb)) | Browser, macOS, Windows, Linux | Free (MIT) | Composable look slots (24 shapes × 43 lines × 16 scenes × 53 filters), 10 saved look slots, randomizer + undo, blackout/freeze, Splitclock | 64-band f64 IIR biquad filter bank (tab/screen/mic/files/system) | Strongest open-source web rival for playful style variety and bass-note separation (IIR filter bank beats fixed-window FFT in low bass). Lacks XR/AR, passthrough, room surfaces, and hand/touch creatures. Inspired six new Vibe Vision 3D scenes (`Pulsar Ridge`, `Mobius Ridge`, `Vinyl Grooves`, `Radar Sweep`, `Spectral Totem`, `Wave Ducks`). |
| [AriaTone Radio](https://radio.ariatone.com/) ([ariatone.com](https://ariatone.com/radio)) | Browser + **WebXR** (Quest Browser, desktop, phone) | Free (no sign-in; visuals kit licensed) | Minimal audiophile listening room in Dark/Light mode; 15 handcrafted looks; glass song card (lyrics, song facts, played log); WebXR VR button with zero install | Bit-exact lossless FLAC internet radio (Radio Paradise, Naim Radio, Czech Radio Jazz, custom stream URLs), 7-band parametric EQ, Crossfeed, Mono, speaker sync delay, lock-screen MediaSession | Closest **browser + WebXR** benchmark. Wins on zero-install WebXR reach, audiophile lossless FLAC radio playback, EQ/Crossfeed, speaker sync, and lyrics/song metadata. Lacks live room mic, playable VR instruments/sound pads/beat maker, passthrough/Room Surfaces, and large scene breadth (15 looks vs Vibe Vision's 80). Inspired our new GitHub Pages web + WebXR app ([`docs/play.html`](play.html)) with direct internet radio streams, Bit-Exact EQ bypass, Dark/Light mode, and Bluetooth speaker sync! |

Desktop UI lesson: hide chrome, show a browsable grid with real thumbnails, remember the last look, and make system audio boringly reliable. Our dock, Look sheet and remembered choices match that. Empty thumbs and unproven loopback do not.

## Mobile

| Product | Platforms | Price | UI pattern | Audio | Take for us |
|---|---|---|---|---|---|
| [Avee Player](https://aveeplayer.com/) | Android, Windows | Free + premium | Player, template editor, export | Own library | Phone users expect a library and a shareable video. We have neither export nor a real library. |
| [Spectra](https://apps.apple.com/us/app/spectra-music-visualizer/id1505140281) | iPhone, iPad, Mac | $1.99 | Pick file, customize, Create Video | Files and iTunes, not Apple Music | Share-sheet import is the iOS habit. |
| [AudioViz](https://apps.apple.com/us/app/audioviz/id6744921523) | iPhone, iPad, Mac | $7.99 | Templates, loops, record | Device, other apps, mic | Cross-app audio is the Apple differentiator. iOS cannot do general loopback; say so. |
| [Muviz Edge](https://play.google.com/store/apps/details?id=com.sparkine.muvizedge) | Android | Free + IAP | Overlay styles, live preview, sliders | Other music apps | Overlay is a different product. Do not chase it. |
| Freebeat | Browser, iOS, Android | Credits | Upload, style, export | Song structure | Export and "follows the drop" language sell. We should not claim phrase-aware cuts we do not have. |

Phone UI lesson: 44-pt targets, tap to hide, a source sheet, and a file picker. Our phone dock does the first three. Phone AR still has no recorded real-device run. The README stills show 53 scenes and a Development Build watermark, so they cannot go on a store page.

## Headsets

| Product | Price | Scenes | Audio UI | Comfort / hands | Take for us |
|---|---|---|---|---|---|
| [XRDrop](https://www.meta.com/experiences/xrdrop/1411297265410463/) | $9.99 | 46 worlds | Room mic, headset audio, own files, radio | Hand stir/trails/orbs; BLACKOUT; phrase changes; photosensitivity line | Closest Quest rival. Room projection and own-file + radio are the listing checklist. |
| [Roomlight](https://www.meta.com/experiences/roomlight/1697347223452692/) | $12.99 | 20 | Demo tracks, files, radio, mic | Hands or controllers; intensity; Calm; scene switch without stopping music | Calm and "switch scenes while the song plays" are table stakes. We have both on screens; headset has Feel and Next. |
| [Resonaut](https://www.meta.com/experiences/resonaut/28350109494684689/) | $14.99 | 20+ visuals, 100+ looks | Files, DLNA, 60k radio | Tablet-like hand menu; lying-down; sleep timer; reduced flashing | Saved looks and a comfort sheet. Headset currently saves nothing. |
| [Evryway Visualiser](https://www.meta.com/experiences/evryway-visualiser/3485430611585621/) | $4.99 | Many effects | Local files, DLNA, HearThis | Thumbs-up menu; laid-back; hide track info | Gesture to summon UI, and a hide-info option. Our Hide exists; discoverability on first wear does not. |
| [Visual Music player](https://www.meta.com/experiences/visual-music-player/1351478084720107/) | $1.99 | 10 surroundings | Local MP3/FLAC, playlists, search | Saved views | A real player UI. We are a visualizer first. |
| TRIPP | Subscription | Wellness journeys | Guided sessions | Comfort first | Different category. Do not market as meditation. |
| Plane9 VR | Free | 76 VR scenes | PC audio | Tethered Rift/Vive | Historical only. |

Quest listing language that already works: mixed reality, your room, your music, no account, flashing warning, Calm. Our store draft in `docs/store/release.md` is close. It should not claim a finished phone or Pico run.

## UI comparison against those products

| Control | Desktop specialists | Phone specialists | Quest specialists | Vibe Vision now |
|---|---|---|---|---|
| First launch | Play immediately | Permission then play | Welcome + flash choice | Screens: 12 s hint + flash line. Headset: no notice |
| Browse looks | Preset list or grid | Template gallery | World or scene list | Screens: Tab grid. Headset: Back/Next only |
| Transport | Player or system audio | In-app player | In-app player | Screens: play/pause, skip, volume. Headset: none |
| Own files | Expected | Expected | Expected on Quest 2026 listings | Screens: Open a file. Headset: no picker |
| Hide UI | Default after idle | Overlay or fullscreen | Menu or gesture | Screens: idle fade + H. Headset: Hide + Menu |
| Intensity | Sensitivity slider | Template params | Calm / intensity | Calm / Normal / Live |
| Room | Rare | AR optional | Room scan common | Room Surfaces + passthrough |
| Persist | Yes | Yes | Often saved looks | Screens yes. Headset no |

## Gaps that block honest marketing

1. Name drift: Vibe Vision / Vibe Viz / XR MUSIC VIZ / XR Music Viz.
2. Headset panel still reads like a status board: Source, Clip (file), ASCII-like meter.
3. Scene browser thumbs: one PNG in `Resources/Thumbs`.
4. README UI stills are an older 53-scene dock with Development Build.
5. Quest competitors ship own files, radio and room scan as the headline. We headline 80 scenes.
6. No export, no radio, no headset file browser.
7. Sample-track licences block sharing development builds.

## Sources checked

- Photism roundup, updated 15 Dec 2026
- Freebeat roundup, updated 4 Nov 2026
- Meta Store pages for XRDrop, Roomlight, Resonaut, Evryway, Visual Music player
- Avee, Spectra, AudioViz, Muviz Edge store pages
- G-Force and Plane9 vendor pages
- SoundSpectrum G-Force version history through 13 Nov 2026
- Pulsr (`pulsrviz.app`, `1337raspberry/pulsrweb`, r/creativecoding discussion), reviewed 26 Dec 2026
- AriaTone Radio (`radio.ariatone.com`, `ariatone.com/radio`, `ariatone.com/visuals`), reviewed 26 Dec 2026
