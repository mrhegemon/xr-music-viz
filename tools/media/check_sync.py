"""Check frame numbering, duration and sample-for-sample equality of two native takes."""
import argparse
import hashlib
from pathlib import Path
import wave


def inspect_take(directory):
    images = sorted(directory.glob("frame_*.png"))
    if not images:
        raise ValueError(f"No frames in {directory}")
    for i, image in enumerate(images):
        if image.name != f"frame_{i:04}.png":
            raise ValueError(f"Expected frame {i} in {directory}, found {image.name}")
        with image.open("rb") as f:
            if f.read(8) != b"\x89PNG\r\n\x1a\n":
                raise ValueError(f"Invalid PNG signature in {image}")
    expected = 1600 * len(images)
    with wave.open(str(directory / "soundtrack.wav"), "rb") as audio:
        if (audio.getframerate(), audio.getnchannels(), audio.getsampwidth()) != (48000, 2, 2):
            raise ValueError(f"Expected 48 kHz 16-bit stereo in {directory}")
        if audio.getnframes() != expected:
            raise ValueError(f"{directory} has {audio.getnframes()} stereo frames, expected {expected}")
        pcm = audio.readframes(expected)
    if len(pcm) != 4 * expected or not any(pcm):
        raise ValueError(f"Truncated or silent audio in {directory}")
    return len(images), hashlib.sha256(pcm).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("takes", nargs=2, type=Path)
    args = parser.parse_args()
    try:
        if args.takes[0].samefile(args.takes[1]):
            parser.error("Choose two distinct takes")
        (count, digest), other = map(inspect_take, args.takes)
    except (OSError, EOFError, wave.Error, ValueError) as exc:
        parser.error(str(exc))
    if (count, digest) != other:
        parser.error("The takes differ in length or PCM data")
    print(f"Matched {count} pictures and {1600 * count} stereo frames in each take. PCM SHA-256 {digest}")


if __name__ == "__main__":
    main()
