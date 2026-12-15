# Vibe Vision visual direction

Make Phosphor Chandelier the first scene people see. The signature is a recognizable fixture in the room with sweeping, elastic music trails. Let the bass move the large shapes, the melody draw the paths and the high end add small details. Keep each scene recognizable from across a room.

## Audit and priorities

| Area | What to improve | How to verify it |
| --- | --- | --- |
| Color | Phosphor's thin pastels wash out against the simulator's curtains. Give trails a saturated core and softer echoes. Keep the neutral fixture readable, and use a separate palette for dim rooms. | Compare the same frames in bright and dim rooms and with color filters enabled. Keep the guide legible against light walls. |
| Animation | Broad ribbons and spinning crystals can compete. Give the body a slow motion cycle, smooth the response between beats and limit sudden brightness changes. Offer a reduced-motion preset that keeps audio response. | Watch a whole track at seated distance. Check rests, loud choruses and cutovers. Profile frame times on each headset before raising trail quality. |
| Visuals | Keep Phosphor, Prism Fractal and a quiet ambient scene distinct. The visionOS prototype pairs Prism Fractal's recursive tetrahedra with the same fixture. A later fractal can unfold into new layers across musical phrases. | Compare with the same isolated kick, hi-hat and sustained chord. The large and small structures should respond to different parts of the music. |
| Demo music | Ship original seamless loops with clear differences between ambient, acoustic and beat-driven material. The visionOS prototype currently has one excerpt. Existing third-party development tracks have mixed rights and are excluded from store builds. | Listen across each loop boundary and from a fresh launch. Check that a quiet track still moves the scene and a dense mix has headroom. |
| Connections | Use built-in demos and user-picked audio files as the dependable inputs. Keep microphone as a clear permission-based input. Show live signal and actionable source status. On Android and Quest present playback capture where the OS and source allow it. iOS and visionOS have no general cross-app audio source. | Test with headphones, silence, permission denial, interrupted playback and unsupported source apps. Verify any future service integration against its playback and analysis permissions. |
| Placement and scale | Start with a visible preview and give people repeatable placement plus Small, Medium and Large. The visionOS prototype uses a fixed-depth plane. Add real surface-aware placement and session persistence after testing fit and reach on hardware. | Test seated and standing in small and large rooms. Check placement, repositioning, scale and relaunch on actual devices. |

## Shared sessions

Start with private room codes and the built-in demo on every device. A host picks the track, scene, palette and intensity. The room sends the track version and hash, a seed, play or pause state, the track position at an authoritative timestamp and the versioned visual parameters. Each device plays the identical local asset against the shared clock and renders the same preset. Let each participant choose local placement and scale. Remote users can join the same show in differently sized rooms.

Use a WebSocket room service with expiring room codes and host authority. Send a full snapshot on join or reconnect. Use clock-offset samples to schedule starts slightly ahead, followed by periodic drift checks. If a guest joins mid-track, seek to the current shared position. Apply host changes at a scheduled time and reject commands from an older room revision.

For the first cross-platform test, run one Quest host and one visionOS or phone guest through start, pause, late join and reconnect. Measure audio-to-visual latency and clock drift. Target a start error below about 80 ms across devices. Add two later modes only after this test. In a same-room mode, align individual stage coordinates from a shared anchor or a calibration point. In a live input mode, send a short stream of derived band energies and beat events with host opt-in. Keep microphone samples and camera frames on the originating device.
