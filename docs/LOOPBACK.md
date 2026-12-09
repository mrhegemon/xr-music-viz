# Loopback / system audio input

Checked **2026-12-02** (America/Los_Angeles). Stream ownership: Audio/ + platform loopback adapters. Review screenshots in [`docs/loopback-audio/`](loopback-audio/) (mirrored to Project store `docs/loopback-audio.md` + `media/asap-audio/`).

## Goal

Drive XR Music Viz from music playing in **YouTube / Spotify / browser** (or any other app) by capturing **system / loopback** audio into the existing `SpectrumAnalyzer` PCM path. Microphone, Demo signal, and clips stay first-class; **Loopback** is another `[S]` source.

## Architecture

```
[S] source list
  Microphone → MicrophoneInput
  Demo signal → SyntheticInput
  Loopback → LoopbackInput → ILoopbackCapture (platform)
  Clip (…) → ClipInput

ILoopbackCapture → PcmRingBuffer (mono float) → LoopbackInput.ReadLatest → SpectrumAnalyzer.Process
```

| Piece | Path |
|---|---|
| `IAudioInput` wrapper | `Assets/XrMusicViz/Runtime/Audio/Loopback/LoopbackInput.cs` |
| Platform factory | `LoopbackCaptureFactory.cs` |
| PCM ring | `Assets/XrMusicViz/Runtime/Audio/PcmRingBuffer.cs` |
| Android / Quest native | `Assets/Plugins/Android/com/xrmusicviz/loopback/LoopbackCapture.java` |
| HUD hook | `MusicVizApp.LoopbackHudLine` / `SelectLoopback()` (the on-screen OnGUI panel draws `LoopbackHudLine` under itself while Loopback is selected or not idle, except in an Immersive session with an active XR device; a world-space HUD could bind it, but none does yet) |

## Platform matrix

| Platform | Adapter | Behaviour |
|---|---|---|
| **Android 10+ (API 29+)** | `AndroidLoopbackCapture` | MediaProjection consent → `AudioPlaybackCapture` → PCM ring. Apps may **opt out** of capture. |
| **Quest / Android XR** | `QuestLoopbackCapture` | Same Android path with Quest-specific status strings. Best-effort; many titles opt out; headset OS may limit MediaProjection. |
| **macOS** | `MacLoopbackCapture` | Best-effort via virtual devices (**BlackHole**, Soundflower, Loopback, Multi-Output / Aggregate). ScreenCaptureKit guidance below. |
| **iOS / visionOS** | `IosLoopbackCapture` | **Unsupported.** Apple does not allow third-party apps to read other apps’ audio. Source stays out of the `[S]` list. |
| **Editor** | `SimulatedLoopbackCapture` (or Mac if BlackHole is present) | Exercisable in Play Mode / tests; optional auto tone when nothing pushes PCM. |

## How to use

1. Press **`[S]`** (or right primary / A on Quest) until **Source** reads **Loopback**.
2. Grant the platform prompt (Android/Quest MediaProjection) or ensure a macOS virtual device is routed.
3. Play music in another app that does **not** opt out of capture.
4. A line under the on-screen panel shows `Loopback [platform]: capturing — …` (or permission / device errors). The world HUD shows only the state, for example `Loopback (capturing)`, in its Source value; nothing binds the full line (`MusicVizApp.LoopbackHudLine`) to it. The on-screen panel is not drawn in an Immersive session with an active XR device.

## macOS setup (BlackHole)

1. Install [BlackHole](https://existential.audio/blackhole/) (2ch is enough).
2. Open **Audio MIDI Setup** → create a **Multi-Output Device** that includes **BlackHole** + your speakers/headphones (so you can still hear music).
3. Set that Multi-Output Device as the Mac system output.
4. Launch XR Music Viz → `[S]` → **Loopback**. The adapter picks a Microphone device whose name contains `BlackHole` / `Soundflower` / `Loopback` / `Multi-Output` / `Aggregate`.

### ScreenCaptureKit (guidance)

On macOS 13+, **ScreenCaptureKit** can capture system or per-app audio with user consent (`SCContentFilter` + `SCStream` audio). A production native `.mm` helper would:

1. Request screen-recording permission (System Settings → Privacy).
2. Create an `SCStream` with audio enabled and video disabled (or minimal).
3. Convert buffers to mono float PCM and push into `PcmRingBuffer`.

This repo ships the **BlackHole virtual-device path** as the working best-effort code path; ScreenCaptureKit remains the preferred longer-term native option when a helper is added.

## Android / Quest notes

- Consent uses a translucent `LoopbackPermissionActivity` declared in `Assets/Plugins/Android/AndroidManifest.xml`.
- Permissions: `RECORD_AUDIO`, `MODIFY_AUDIO_SETTINGS`. `FOREGROUND_SERVICE_MEDIA_PROJECTION` is intentionally **not** declared until a real MediaProjection foreground service is added (Play policy rejects unused FGS types). Some Android 14+ OEMs may still require an FGS for capture — treat device QA as required. The Quest and Android XR manifests do not declare `CAMERA`. The phone AR manifest does.
- Capture matches `USAGE_MEDIA` / `USAGE_GAME` / `USAGE_UNKNOWN`. DRM / opted-out players produce silence without failing the analyzer.
- Quest: same plugin; expect more opt-outs and possible MediaProjection gaps — Loopback is optional, never required.

## iOS limits

Documented in `IosLoopbackCapture.StatusMessage` and here: **no system-audio API for third-party App Store apps**. Use Microphone (room mic), Demo signal, or clips / future user-picked files.

## Privacy

Loopback PCM is analysed **on device** only (same as mic). It is not recorded, stored, or uploaded. Android shows the system MediaProjection disclosure; macOS relies on the user’s own virtual-device routing.

## Tests

| Suite | Coverage |
|---|---|
| EditMode `LoopbackAudioInputTests` | Ring buffer, synthetic PCM → analyzer, permission denial mock, iOS unsupported, source independence, HUD formatter |
| PlayMode `LoopbackPlayModeTests` | `SelectLoopback`, `[S]` cycle includes Loopback + Demo + Mic, denial HUD string |

## Review screenshots

| File | What it shows |
|---|---|
| [`loopback-audio/hud-loopback-capturing.svg`](loopback-audio/hud-loopback-capturing.svg) | Flat HUD with Loopback selected and capturing |
| [`loopback-audio/hud-loopback-permission.svg`](loopback-audio/hud-loopback-permission.svg) | Permission / consent status line |
| [`loopback-audio/platform-matrix.svg`](loopback-audio/platform-matrix.svg) | Platform support matrix at a glance |
| [`loopback-audio/source-cycle.svg`](loopback-audio/source-cycle.svg) | `[S]` source cycle including Loopback |

## Related

- Repo README section **Loopback / system audio**
- Plan backlog: `docs/PLAN.md` §4 (system audio spike)
- Coord: `internal/asap-upgrade-coord.md` (Loopback owns Audio/; avoid Visuals/ and hands)
