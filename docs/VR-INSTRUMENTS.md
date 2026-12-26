# VR Musical Instruments, Beat Generators & Spatial Sound Pads

Design notes & implementation overview for playable music creation inside **Vibe Vision**, reviewed 26 Dec 2026.

## Why add playable instruments to a music visualizer?

Most XR visualizers are passive receivers (mic, local files, or radio). Adding lightweight, low-latency spatial instruments turns Vibe Vision from a passive light show into a **tactile audiovisual sanctuary** where every drum strike, chord pad, and mid-air arcane gesture immediately sculpts all 80 3D visualizations around you.

## Prior art & VR ergonomics benchmark

| App | Platform | What works brilliantly | Ergonomic lesson for Vibe Vision |
|---|---|---|---|
| **Virtuoso** | Quest / PCVR | Floating scale-locked pads (`Empads`), mid-air harp (`Oorgan`), waist-height curved instruments, built-in looper | Quantize every harmonic instrument to a musical scale so beginners never play a wrong note; curve pads around the body at relaxed forearm height. |
| **Paradiddle** | Quest / PCVR | Velocity-sensitive spatial drum kits, mixed-reality passthrough placement | Map fingertip/controller speed at impact to strike velocity and visual shockwave energy; keep strike cooldowns crisp (~140 ms) to avoid double triggers without losing rolls. |
| **PatchWorld / SynthVR** | Quest | Modular spatial synthesis & visual audio feedback right on the instrument | Make every pad visibly pulse, depress, and emit an expanding rune ring so hand-tracking users get clear visual confirmation even without controller haptics. |
| **Tribe XR / Electronauts** | Quest | Beat-quantized groove generators where users jam over an always-in-time rhythm | Ship built-in 16-step groove presets (`House`, `Synthwave`, `Breakbeat`, `Ambient`) so the room is musically alive the instant you open **Pads** or tap **Beat**. |

## What ships now in Vibe Vision

### 1. Real-Time Procedural DSP (`Assets/XrMusicViz/Runtime/Audio/ArcaneSynthInput.cs`)
- Zero-plugin, zero-allocation stereo PCM synthesizer running inside Unity (`OnAudioFilterRead`) and writing mono directly into Vibe Vision's `PcmRingBuffer` → `SpectrumAnalyzer` (all 80 scenes react with zero latency!).
- **16-Step Beat Generator:** 4 switchable groove presets (**House** 124 BPM, **Synthwave** 112 BPM, **Breakbeat** 130 BPM, **Ambient** 96 BPM) driving Kick, Snare, Hi-Hat, and Scale-locked Sub/Acid Bass.
- **8 Playable Sound Pads:**
  - Left 4 (warm amber-crimson runes): **KICK**, **SNARE**, **HAT**, **CLAP** (velocity-sensitive from hand/controller strike speed).
  - Right 4 (luminous teal-gold runes): **ROOT**, **3RD**, **5TH**, **OCT** lush detuned-saw & FM-shimmer triads locked to selectable scales (**A Minor Pentatonic**, **D Dorian**, **F Lydian**, **E Phrygian**).
- **Stereo Ping-Pong Delay Tail:** adds lush room-filling ambience to melodic chords and harp gestures.

### 2. Floating 3D Spatial Sound Pad Deck (`Assets/XrMusicViz/Runtime/App/Hands/ArcanePadRig.cs`)
- Anchors ergonomically in a **gentle curved semi-circle** directly below the World HUD (tilted toward the wrists to prevent shoulder fatigue).
- Supports **direct fingertip/controller strikes**, **far aim-ray pinch triggering**, and **desktop keys `1`–`8`** (`K` toggles the 3D pad deck, `J` toggles the Beat Generator, `Shift+J` cycles Groove).
- Displays a live **16-step LED sequencer arc** along the top edge and fires expanding golden shockwave rings + ember bursts on every hit.

### 3. Hand and controller input

The native player samples the left and right sides independently. Each side uses tracked joints when available, then checks for a tracked controller. A steadier aim gets stronger smoothing than a fast motion. Pinching begins when the thumb and index tips are closer than 25 mm and releases at 35 mm, with valid device pinch signals considered separately.

- **Show the panel.** Hold your left palm toward your eyes for 420 ms. Turn it away for 160 ms before repeating. Losing a palm pose does not count as turning away.
- **Select.** Point and pinch or press a trigger. For a direct press, touch the button and withdraw by at least 12 mm. A nearby finger takes priority over a distant ray. Hovering shows what the control does.
- **Change scene.** Start a right pinch in open air, move at least 10 cm sideways and release within 500 ms. The panel shows a release cue once the motion qualifies. Each right-stick deflection also steps one scene.
- **Play the harp.** With Arcane Synth active, hold a right pinch steady in open air for 280 ms. Lift to raise pitch or move sideways to change the filter. Releasing a note leaves the scene in place.
- **Move or resize.** Grab near an unpinned sculpture. The second hand changes the grip to scaling without snapping the sculpture to a new center. Let go with one hand to continue moving it.

A pinch stays with its starting target until release. Interruption cancels a gesture. Test reach, latency and recovery on a physical headset before claiming tracking quality for that device.

## Next-Phase Roadmap for VR Instruments
1. **4-Bar Live Overdub Looper:** record pad strikes and Air Harp melodies quantized to the 16-step Beat Generator grid with Undo/Clear buttons on the deck.
2. **Spatial Step-Sequencer Matrix:** optional expandable 4×16 floating rune grid to toggle individual kick/snare/hat/bass steps by poking them in mid-air.
3. **Quest Controller Haptics & Passthrough Drum Placement:** pulse `InputDevice.SendHapticImpulse` proportional to strike velocity and allow pinning individual sound pads onto real room tables via MRUK `Room Surfaces`.
4. **MIDI / OSC Bridge:** optional BLE-MIDI or network OSC output so Quest hand gestures can also drive external DAWs (Ableton / Logic).
