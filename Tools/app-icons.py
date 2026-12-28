#!/usr/bin/env python3
# AgOpenWeb
# Copyright (C) 2024-2026 AgOpenWeb Contributors
# SPDX-License-Identifier: Apache-2.0
"""Draw the app's icons on every platform: Horvatti's "tt" mark, white on ink.

  iOS      AppIcon.appiconset/appicon-1024.png                 the full square (iOS rounds it)
  Android  mipmap-<density>/icon.png                           48 dp, rounded (before Android 8)
           mipmap-<density>/icon_foreground.png                108 dp, the mark alone within the 66 dp
                                                               circle every mask keeps (over icon_background)
  Desktop  Assets/agopenweb.icns, .ico, .png                   rounded
  Web app  wwwroot/icons/appicon-192.png, appicon-512.png       rounded
           appicon-maskable-512.png, apple-touch-icon.png      the full square
  Start    wwwroot/icons/startup-logo.png                       512 px, the mark alone

Usage: Tools/app-icons.py    (needs Pillow)
"""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
IOS = ROOT / "Platforms/AgOpenWeb.iOS/Assets.xcassets/AppIcon.appiconset/appicon-1024.png"
ANDROID = ROOT / "Platforms/AgOpenWeb.Android/Resources"
DESKTOP = ROOT / "Platforms/AgOpenWeb.Desktop/Assets"
WEB = ROOT / "Shared/AgOpenWeb.RemoteServer/wwwroot/icons"
INK = (13, 13, 15, 255)
DENSITIES = {"mdpi": 1.0, "hdpi": 1.5, "xhdpi": 2.0, "xxhdpi": 3.0, "xxxhdpi": 4.0}
STROKE, CENTRE, WIDTH = 35, (1100, 132.5), 259   # the mark in the logo's own units (1330 x 260)
SS = 4                                           # drawn this much larger, then scaled down


def strokes():
    """The two t's of the logo as lines of points: each a stem with its curl, and a bar."""
    for dx in (0, 108):
        p = [(1020, 160), (1020, 192), (1043, 210), (1084, 210)]
        curl = []
        for i in range(41):
            t = i / 40
            k = ((1 - t) ** 3, 3 * t * (1 - t) ** 2, 3 * t * t * (1 - t), t ** 3)
            curl.append(tuple(sum(k[j] * p[j][a] for j in range(4)) for a in (0, 1)))
        yield [(x + dx, y) for x, y in [(1020, 55)] + curl]
        yield [(988 + dx, 92), (1104 + dx, 92)]


def icon(size, share, shape=None):
    """The mark `share` of the size wide, alone (None), or on an ink "square" or "rounded" one."""
    n = size * SS
    img = Image.new("RGBA", (n, n), (255, 255, 255, 0))
    d = ImageDraw.Draw(img)
    if shape == "square":
        d.rectangle((0, 0, n, n), fill=INK)
    elif shape == "rounded":
        d.rounded_rectangle((0, 0, n - 1, n - 1), radius=n * 52 / 256, fill=INK)
    s = n * share / WIDTH
    r = STROKE * s / 2
    for line in strokes():
        pts = [((x - CENTRE[0]) * s + n / 2, (y - CENTRE[1]) * s + n / 2) for x, y in line]
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            steps = max(1, int(max(abs(x1 - x0), abs(y1 - y0))))
            for i in range(steps + 1):
                x, y = x0 + (x1 - x0) * i / steps, y0 + (y1 - y0) * i / steps
                d.ellipse((x - r, y - r, x + r, y + r), fill="white")
    return img.resize((size, size), Image.LANCZOS)


def main():
    icon(1024, 0.62, "square").convert("RGB").save(IOS, optimize=True)
    for name, d in DENSITIES.items():
        icon(round(48 * d), 0.68, "rounded").save(ANDROID / f"mipmap-{name}/icon.png", optimize=True)
        icon(round(108 * d), 0.46).save(ANDROID / f"mipmap-{name}/icon_foreground.png", optimize=True)
    # Apple's grid leaves a margin round the shape.
    mac = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    mac.alpha_composite(icon(824, 0.68, "rounded"), (100, 100))
    mac.save(DESKTOP / "agopenweb.icns", sizes=[(s, s) for s in (16, 32, 64, 128, 256, 512, 1024)])
    big = icon(256, 0.68, "rounded")
    big.save(DESKTOP / "agopenweb.png", optimize=True)
    small = [icon(s, 0.74, "rounded") for s in (16, 24, 32, 48, 64, 128)]
    big.save(DESKTOP / "agopenweb.ico", sizes=[i.size for i in small + [big]], append_images=small)
    for px in (192, 512):
        icon(px, 0.68, "rounded").save(WEB / f"appicon-{px}.png", optimize=True)
    icon(512, 0.56, "square").convert("RGB").save(WEB / "appicon-maskable-512.png", optimize=True)
    icon(180, 0.62, "square").convert("RGB").save(WEB / "apple-touch-icon.png", optimize=True)
    icon(512, 0.7).save(WEB / "startup-logo.png", optimize=True)


if __name__ == "__main__":
    main()
