"""Rebuild the website trailers with Python 3, ffmpeg (x264/AAC/WebP) and ffprobe.

Run python3 tools/media/build_reels.py from the repository root. All shots and
sound are from the existing simulator captures. The vertical edit alternates
native portrait shots with centre details from the landscape scene showcase.
"""
import json
from pathlib import Path
import subprocess


MEDIA = Path(__file__).resolve().parents[2] / "docs" / "media"
HANDS = "arcane-hands-ui"
SCENES = "pulsr-scenes"
PADS = "vr-synth-pads"
PHONE = "store-portrait-preview"
SOUND = "quest-sim-reel"
FPS = 30
BPM = 112

# Each shot is (capture, first frame, beats). Keep the original 30 fps motion.
REEL = [
    (HANDS, 4, 6),      # Chandelier and palm summon
    (SCENES, 5, 4),     # Pulsar Ridge
    (PADS, 29, 4),      # Laser Hall
    (PADS, 96, 3),      # Flow Storm
    (PADS, 266, 3),     # Crystal Garden and Aurora palette change
    (SCENES, 156, 2),   # Vinyl Grooves
    (SCENES, 228, 2),   # Radar Sweep
    (SCENES, 330, 2),   # Spectral Totem
    (SCENES, 382, 4),   # Wave Ducks
    (HANDS, 256, 6),    # Two-hand scaling
    (SCENES, 81, 4),    # Mobius Ridge without the HUD
]
PORTRAIT = [
    (PHONE, 8, 4),      # Phosphor Chandelier
    (PHONE, 94, 4),     # Pulsar Ridge
    (SCENES, 170, 2),   # Vinyl Grooves
    (SCENES, 236, 2),   # Radar Sweep
    (SCENES, 305, 4),   # Spectral Totem
    (SCENES, 391, 2),   # Wave Ducks
    (PHONE, 207, 3),    # Laser Hall
    (PHONE, 294, 3),    # Mandelbulb
]


def ffmpeg(*args):
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", *args],
                   check=True)


def make_reel(name, shots, poster_frame, portrait=False):
    inputs = []
    filters = []
    beats = frames = 0
    # Seek each clip independently so an out-of-order edit never queues a
    # whole decoded source. Round cumulative beat positions to avoid drift.
    for index, (source, first, length) in enumerate(shots):
        beats += length
        cut = round(beats * 60 * FPS / BPM)
        inputs += ["-threads", "2", "-ss", f"{first / FPS:.6f}",
                   "-i", MEDIA / f"{source}.mp4"]
        framing = ""
        if portrait and source == SCENES:
            framing = "crop=406:720,scale=720:1280:flags=lanczos,"
        filters.append(f"[{index}:v]trim=end_frame={cut - frames},"
                       f"setpts=PTS-STARTPTS,{framing}setsar=1[v{index}]")
        frames = cut

    # One continuous Arcane Synth performance. Skip the silent lead-in.
    # Preserve stereo and leave headroom for AAC peaks on consumer devices.
    inputs += ["-i", MEDIA / f"{SOUND}.mp4"]
    duration = frames / FPS
    filters.append(f"[{len(shots)}:a]atrim=start=0.13:duration={duration},"
                   f"asetpts=PTS-STARTPTS,volume=-3dB,afade=in:d=0.005,"
                   f"afade=out:st={duration - 0.7}:d=0.7[audio]")
    sequence = "".join(f"[v{i}]" for i in range(len(shots)))
    filters.append(f"{sequence}concat=n={len(shots)}:v=1:a=0,"
                   f"fade=out:s={frames - 14}:n=13[video]")

    movie = MEDIA / f"{name}.mp4"
    ffmpeg(*inputs, "-filter_complex_threads", "4", "-filter_complex", ";".join(filters),
           "-map", "[video]", "-map", "[audio]", "-r", str(FPS),
           "-c:v", "libx264", "-pix_fmt", "yuv420p", "-threads", "8", "-g", "60",
           "-crf", "25", "-preset", "slow", "-maxrate", "4M", "-bufsize", "6M",
           "-c:a", "aac", "-b:a", "160k",
           "-movflags", "+faststart", movie)

    data = subprocess.check_output([
        "ffprobe", "-v", "error", "-show_streams", "-of", "json", movie])
    video, audio = json.loads(data)["streams"]
    size = (720, 1280) if portrait else (1280, 720)
    if ((video["width"], video["height"]) != size or
            int(video["nb_frames"]) != frames or
            abs(float(audio["duration"]) - duration) > 1 / FPS):
        raise RuntimeError(f"Check capture lengths and framing for {movie.name}")
    ffmpeg("-ss", f"{poster_frame / FPS:.6f}", "-i", movie, "-frames:v", "1",
           "-c:v", "libwebp", "-quality", "85", movie.with_suffix(".webp"))
    print(f"{name}: {frames} frames, {duration:.2f}s, {movie.stat().st_size / 1e6:.2f} MB")


def feature_posters():
    # Small web stills keep the original high-resolution captures out of the
    # page request. These timecodes show the HUD, the pads and the open ridge.
    for source, seconds in [("hand-controls", 3), (HANDS, 9.1), (PADS, 4.2), (SCENES, .8), (SOUND, 2)]:
        ffmpeg("-ss", str(seconds), "-i", MEDIA / f"{source}.mp4",
               "-frames:v", "1", "-vf", "scale=760:-2:flags=lanczos",
               "-c:v", "libwebp", "-quality", "84", MEDIA / f"{source}.webp")


if __name__ == "__main__":
    feature_posters()
    make_reel("vision-reel", REEL, poster_frame=3)
    make_reel("vision-portrait", PORTRAIT, poster_frame=144, portrait=True)
