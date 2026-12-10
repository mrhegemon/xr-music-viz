"""
XR Music Viz app icon: spectrum crystals hanging from a halo (the overhead chandelier).

    python3 tools/icon/make_icon.py Assets/XrMusicViz/Icon

Writes every size the platforms need from one drawing. Needs Pillow and numpy.
Rendering is 2x supersampled; output is deterministic.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

S = 2048
U = S / 1024.0
SPECTRUM = [(255, 45, 170), (150, 70, 255), (70, 130, 255), (40, 225, 255)]

# Geometry in 1024 units.
CX, CY, RX, RY = 512.0, 282.0, 356.0, 104.0
BAR_W = 62.0
DEGREES = [160.0, 137.0, 113.5, 90.0, 66.5, 43.0, 20.0]
LENGTHS = [140.0, 272.0, 206.0, 384.0, 240.0, 306.0, 126.0]


def ramp(t):
    t = max(0.0, min(1.0, t))
    p = t * (len(SPECTRUM) - 1)
    i = min(int(p), len(SPECTRUM) - 2)
    a, b = SPECTRUM[i], SPECTRUM[i + 1]
    return tuple(a[k] + (b[k] - a[k]) * (p - i) for k in range(3))


def rgba(color, alpha=255):
    return (int(color[0]), int(color[1]), int(color[2]), int(alpha))


def transparent():
    return Image.new("RGBA", (S, S), (0, 0, 0, 0))


def capsule(draw, x0, y0, x1, y1, width, fill):
    draw.line([(x0 * U, y0 * U), (x1 * U, y1 * U)], fill=fill, width=max(1, int(width * U)))
    r = width / 2.0
    for x, y in ((x0, y0), (x1, y1)):
        draw.ellipse([(x - r) * U, (y - r) * U, (x + r) * U, (y + r) * U], fill=fill)


def gradient_capsule(base, x, top, bottom, width, top_color, bottom_color):
    mask = Image.new("L", (S, S), 0)
    capsule(ImageDraw.Draw(mask), x, top, x, bottom, width, 255)
    y = np.arange(S, dtype=np.float32) / U
    t = np.clip((y - top) / max(1.0, bottom - top), 0, 1)[:, None]
    a, b = np.array(top_color, np.float32), np.array(bottom_color, np.float32)
    column = (a + (b - a) * t).astype(np.uint8)
    gradient = Image.fromarray(np.repeat(column[:, None, :], S, axis=1)).convert("RGBA")
    base.paste(gradient, (0, 0), mask)


def arc(draw, a0, a1, width, alpha, steps=260):
    previous = None
    for i in range(steps + 1):
        a = math.radians(a0 + (a1 - a0) * i / steps)
        point = (CX + RX * math.cos(a), CY + RY * math.sin(a))
        if previous is not None:
            t = (point[0] - (CX - RX)) / (2 * RX)
            capsule(draw, previous[0], previous[1], point[0], point[1], width, rgba(ramp(t), alpha))
        previous = point


def chandelier():
    """The foreground drawing on transparency."""
    image = transparent()
    draw = ImageDraw.Draw(image)

    # Suspension line fading in from the ceiling.
    for i in range(60):
        y0 = (CY - RY) * i / 60.0
        y1 = (CY - RY) * (i + 1) / 60.0
        capsule(draw, CX, y0, CX, y1, 9, (196, 176, 255, int(190 * (i / 60.0) ** 1.4)))

    arc(draw, 180, 360, 18, 175)    # far side of the halo

    for degrees, length in zip(DEGREES, LENGTHS):
        a = math.radians(degrees)
        x, y = CX + RX * math.cos(a), CY + RY * math.sin(a)
        base = ramp((x - (CX - RX)) / (2 * RX))
        top = [v * 0.55 for v in base]
        bottom = [min(255, v * 0.6 + 108) for v in base]
        gradient_capsule(image, x, y + BAR_W * 0.30, y + length, BAR_W, top, bottom)
        draw = ImageDraw.Draw(image)
        cy = y + length + 76
        r = 29.0
        diamond = [(x, cy - r * 1.35), (x + r, cy), (x, cy + r * 1.35), (x - r, cy)]
        draw.polygon([(px * U, py * U) for px, py in diamond],
                     fill=rgba([min(255, v * 0.42 + 158) for v in base]))

    arc(draw, 0, 180, 26, 255)      # near side of the halo, over the bar tops
    return image


def background(size=S):
    u = size / 1024.0
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / u
    d = np.clip(np.sqrt((x - 512) ** 2 + (y - 360) ** 2) / 760.0, 0, 1)[..., None]
    inner, outer = np.array([46, 19, 96], np.float32), np.array([6, 4, 20], np.float32)
    image = inner + (outer - inner) * (d ** 0.9)
    floor = np.exp(-(((x - 512) / 420.0) ** 2 + ((y - 1012) / 170.0) ** 2))[..., None]
    image = image + floor * np.array([120, 20, 110], np.float32) * 0.55
    return np.clip(image, 0, 255)


def glow_layers(foreground):
    for blur, strength in ((70, 0.85), (22, 0.75)):
        yield foreground.filter(ImageFilter.GaussianBlur(blur * U)), strength


def scaled(foreground, scale, dy=0.0):
    if scale == 1.0 and dy == 0.0:
        return foreground
    w = int(round(S * scale))
    small = foreground.resize((w, w), Image.LANCZOS)
    out = transparent()
    offset = ((S - w) // 2, (S - w) // 2 + int(dy * U))
    out.paste(small, offset, small)
    return out


def full_bleed(foreground, scale=1.0):
    """Opaque square: background, screen-blended glow, drawing."""
    fg = scaled(foreground, scale)
    image = background()
    for glow, strength in glow_layers(fg):
        a = np.asarray(glow, np.float32) / 255.0
        add = np.clip(a[..., :3] * a[..., 3:4] * strength, 0, 1)
        image = 255.0 - (255.0 - image) * (1.0 - add)
    out = Image.fromarray(image.astype(np.uint8)).convert("RGBA")
    out.alpha_composite(fg)
    return out.convert("RGB")


def foreground_with_glow(foreground, scale):
    """Transparent layer for Android adaptive icons: the glow carries its own alpha."""
    fg = scaled(foreground, scale)
    out = transparent()
    for glow, strength in glow_layers(fg):
        a = np.asarray(glow, np.float32).copy()
        a[..., 3] *= strength * 0.8
        out.alpha_composite(Image.fromarray(a.astype(np.uint8)))
    out.alpha_composite(fg)
    return out


def rounded_mask(size, inset, radius):
    mask = Image.new("L", (size * 4, size * 4), 0)
    d = ImageDraw.Draw(mask)
    d.rounded_rectangle([inset * 4, inset * 4, (size - inset) * 4, (size - inset) * 4], radius=radius * 4, fill=255)
    return mask.resize((size, size), Image.LANCZOS)


def main(out):
    os.makedirs(out, exist_ok=True)
    fg = chandelier()

    def save(image, name, size=1024):
        image.resize((size, size), Image.LANCZOS).save(os.path.join(out, name), optimize=True)

    square = full_bleed(fg)
    save(square, "icon-1024.png")                                 # iOS, visionOS, default
    save(full_bleed(fg, 0.90), "icon-android-legacy.png")         # legacy launcher square

    # Android adaptive layers: content must sit inside the middle 66 of 108 units.
    save(Image.fromarray(background().astype(np.uint8)), "icon-adaptive-background.png", 432)
    save(foreground_with_glow(fg, 0.68), "icon-adaptive-foreground.png", 432)

    round_icon = full_bleed(fg, 0.86).resize((1024, 1024), Image.LANCZOS).convert("RGBA")
    circle = Image.new("L", (4096, 4096), 0)
    ImageDraw.Draw(circle).ellipse([0, 0, 4095, 4095], fill=255)
    round_icon.putalpha(circle.resize((1024, 1024), Image.LANCZOS))
    save(round_icon, "icon-round.png")

    # macOS: rounded square with the usual margin.
    mac = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    inner = full_bleed(fg, 0.92).resize((824, 824), Image.LANCZOS).convert("RGBA")
    inner.putalpha(rounded_mask(824, 0, 186))
    mac.alpha_composite(inner, (100, 100))
    save(mac, "icon-macos.png")
    print("wrote icons to", out)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "Assets/XrMusicViz/Icon")
