# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Paints the atlas of the demo room: house fronts, surfaces, leaves, signs and the framed picture.

python paint_atlas.py <Atlas.png> <picture.png> <font.ttf>     (needs numpy, scipy and pillow)
AsoDemoAtlas.cs has the same table of places, in pixels of an atlas of 2048; the picture has DENSE times as many.
The alpha of a house front is how much of the light behind a window it lets through, that of a sign its halo.
Elsewhere it says what does not glow in the dark.
"""
import re
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter

SIZE = 2048
DENSE = 2
S = 8

PLACES = {}  # name: x, y, width, height from the upper left
for i in range(8): PLACES["front%d" % i] = (i % 4 * 512, i // 4 * 512, 512, 512)
# Signs lie at the bottom, away from the surfaces of the room: their dark alpha would glow there in the smaller mip levels.
PLACES.update(picture=(0, 1024, 512, 512), steel=(512, 1024, 512, 512), concrete=(1024, 1024, 512, 512), leaf=(1536, 1024, 128, 512),
              fabric=(1792, 1024, 256, 256), white=(1984, 1280, 64, 64), phosphor=(1984, 1376, 64, 64),
              link=(0, 1536, 880, 256), code=(880, 1536, 256, 256), wool=(1136, 1536, 256, 256), wood=(1392, 1536, 256, 512), end=(1648, 1536, 256, 64),
              ramen=(368, 1792, 512, 192), bowl=(880, 1792, 256, 256), hotel=(1904, 1568, 128, 448))


def rgb(value, alpha=255):
    return value >> 16 & 255, value >> 8 & 255, value & 255, alpha


def colour(value):
    return np.array(rgb(value)[:3], float)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (b - a) * np.asarray(t)[..., None]


def noise(shape, size, seed):
    field = gaussian_filter(np.random.default_rng(seed).normal(0, 1, shape), size, mode="wrap")
    return field / field.std()


def canvas(name, colour=(0, 0, 0, 0)):
    _, _, w, h = PLACES[name]
    image = Image.new("RGBA", (w * S, h * S), colour)
    return image, ImageDraw.Draw(image), w * S, h * S


def fit(image, name):
    _, _, w, h = PLACES[name]
    return image.resize((w * DENSE, h * DENSE), Image.LANCZOS)


def shade(w, h, top, bottom, alpha=None):
    """A soft upright gradient."""
    t = np.linspace(0, 1, h)[:, None, None]
    out = np.zeros((h, w, 4))
    out[:] = np.array(rgb(top)) * (1 - t) + np.array(rgb(bottom)) * t
    if alpha is not None: out[..., 3] = alpha
    return Image.fromarray(out.astype(np.uint8))


# Four by four windows of 128 pixels in grey lilac. The colour of a house comes from its vertices.
def front(kind):
    name = "front%d" % kind
    random = np.random.default_rng(100 + kind)
    image, draw, w, h = canvas(name, rgb(0xB9AECB, 0))
    cell = w // 4
    u = cell / 128
    light = Image.new("L", (w, h), 0)
    lamp = ImageDraw.Draw(light)

    def pane(x0, y0, x1, y1, glass=0x3B3166, low=0x6E5794, top=255, foot=150, radius=0):
        gradient = shade(int(x1 - x0), int(y1 - y0), glass, low, 0)
        mask = Image.new("L", gradient.size, 0)
        ImageDraw.Draw(mask).rounded_rectangle((0, 0, gradient.width - 1, gradient.height - 1), radius * u, fill=255)
        image.paste(gradient, (int(x0), int(y0)), mask)
        fall = Image.fromarray(np.broadcast_to(np.linspace(top, foot, gradient.height)[:, None], (gradient.height, gradient.width)).astype(np.uint8))
        light.paste(fall, (int(x0), int(y0)), mask)

    def dim(shape, by):
        """What stands in a lit window as a shape."""
        lamp.rectangle([int(v) for v in shape], fill=by)

    for j in range(4):
        for i in range(4):
            x, y = i * cell, j * cell
            box = lambda a, b, c, d, colour: draw.rectangle((x + a * u, y + b * u, x + c * u, y + d * u), fill=rgb(colour, 0))
            if kind == 0:  # flats with balconies
                box(0, 0, 128, 128, 0xB4A8C8)
                box(0, 0, 128, 7, 0xD9CDE6)
                box(0, 7, 128, 14, 0x8274A0)
                pane(x + 22 * u, y + 24 * u, x + 106 * u, y + 96 * u)
                box(62, 24, 66, 96, 0x8F82AC)
                curtain = random.integers(3)
                if curtain == 0: dim((x + 22 * u, y + 24 * u, x + 38 * u, y + 96 * u), 110)
                if curtain == 1: dim((x + 84 * u, y + 24 * u, x + 106 * u, y + 96 * u), 95)
                dim((x + 62 * u, y + 24 * u, x + 66 * u, y + 96 * u), 0)
                box(10, 92, 118, 97, 0xE2D7EE)
                lamp.rectangle((x + 10 * u, y + 92 * u, x + 118 * u, y + 122 * u), fill=0)
                box(10, 97, 118, 122, 0x8D7FAC)
                for k in range(9): box(14 + k * 12, 99, 18 + k * 12, 120, 0xA497C0)
                box(0, 122, 128, 128, 0x7B6D99)
            elif kind == 1:  # offices with long bands of glass
                box(0, 0, 128, 128, 0xA89CBE)
                box(0, 34, 128, 38, 0x6F6290)
                pane(x, y + 38 * u, x + 128 * u, y + 100 * u, 0x3A3068, 0x77609E, 255, 120)
                box(0, 100, 128, 106, 0xDDD1EA)
                for k in (0, 42, 85): 
                    box(k, 38, k + 3, 100, 0x867AA4)
                    dim((x + k * u, y + 38 * u, x + (k + 3) * u, y + 100 * u), 0)
                for k in range(3):
                    tall = random.integers(6, 30)
                    left = 8 + k * 42 + random.integers(0, 14)
                    dim((x + left * u, y + (100 - tall) * u, x + (left + random.integers(8, 20)) * u, y + 100 * u), 55)
            elif kind == 2:  # a glass front
                box(0, 0, 128, 128, 0x6D5F92)
                for k in range(2): pane(x + (3 + k * 64) * u, y + 4 * u, x + (61 + k * 64) * u, y + 116 * u, 0x453A74, 0x5E4C8A, 235, 130)
                box(0, 0, 128, 4, 0xB9ACD0)
                box(0, 116, 128, 128, 0x51447A)
                if random.random() < 0.5: dim((x + 3 * u, y + 4 * u, x + 125 * u, y + random.integers(18, 50) * u), 120)
            elif kind == 3:  # upright fins
                box(0, 0, 128, 128, 0x9A8DB4)
                for k in range(3):
                    pane(x + (12 + k * 42) * u, y, x + (34 + k * 42) * u, y + 118 * u, 0x3C326A, 0x55467F, 240, 170)
                    box(34 + k * 42, 0, 40 + k * 42, 128, 0xD6CAE4)
                    box(40 + k * 42, 0, 46 + k * 42, 128, 0x75689A)
                box(0, 118, 128, 128, 0x7C6F9C)
                for k in range(3): dim((x + (12 + k * 42) * u, y + 118 * u, x + (34 + k * 42) * u, y + 128 * u), 0)
            elif kind == 4:  # an old wall with air conditioners
                box(0, 0, 128, 128, 0xAC9FC0)
                box(0, 120, 128, 124, 0x8A7DA4)
                pane(x + 20 * u, y + 28 * u, x + 70 * u, y + 88 * u)
                box(16, 88, 74, 94, 0xE0D4EC)
                box(43, 28, 46, 88, 0x7D709B)
                dim((x + 43 * u, y + 28 * u, x + 46 * u, y + 88 * u), 0)
                if random.random() < 0.6:
                    box(84, 60, 116, 88, 0xD2C6E0)
                    box(84, 88, 116, 92, 0x786B98)
                    draw.ellipse((x + 89 * u, y + 63 * u, x + 111 * u, y + 85 * u), fill=rgb(0x85789F, 0))
                if random.random() < 0.5: dim((x + 20 * u, y + 28 * u, x + 70 * u, y + 50 * u), 130)
            elif kind == 5:  # round corners
                box(0, 0, 128, 128, 0xBDB1CE)
                draw.rounded_rectangle((x + 14 * u, y + 16 * u, x + 114 * u, y + 112 * u), 34 * u, fill=rgb(0xE9DEF3, 0))
                draw.rounded_rectangle((x + 19 * u, y + 21 * u, x + 109 * u, y + 107 * u), 30 * u, fill=rgb(0x7A6C9B, 0))
                pane(x + 23 * u, y + 25 * u, x + 105 * u, y + 103 * u, radius=26)
                if random.random() < 0.5:
                    lamp.ellipse((x + 40 * u, y + 74 * u, x + 78 * u, y + 116 * u), fill=70)
                    lamp.rectangle((x + 20 * u, y + 104 * u, x + 109 * u, y + 118 * u), fill=0)
            elif kind == 6:  # a windowless wall of plates
                box(0, 0, 128, 128, 0xA598BA)
                box(0, 0, 128, 3, 0xCFC3DE)
                box(0, 0, 3, 128, 0xC2B5D3)
                box(0, 124, 128, 128, 0x7E7199)
                box(124, 0, 128, 128, 0x857899)
                if (i + j) % 3 == 0:
                    for k in range(5): box(30, 36 + k * 11, 98, 41 + k * 11, 0x766991)
            else:  # a wet roof
                box(0, 0, 128, 128, 0x9184A9)
                box(0, 0, 128, 2, 0x7A6D94)
                box(0, 0, 2, 128, 0x7A6D94)
                if random.random() < 0.6:
                    a, b = random.integers(14, 60), random.integers(20, 80)
                    draw.ellipse((x + a * u, y + b * u, x + (a + 56) * u, y + (b + 20) * u), fill=rgb(0xD8B4DC, 0))
                    draw.ellipse((x + (a + 8) * u, y + (b + 3) * u, x + (a + 48) * u, y + (b + 13) * u), fill=rgb(0xE9C9E6, 0))
    out = np.asarray(fit(image.convert("RGB"), name)).astype(float)
    alpha = np.asarray(fit(light, name)).astype(float)
    # Brush strokes. They wrap around the edges, because the front repeats.
    strokes = gaussian_filter(random.normal(0, 1, (512 * DENSE,) * 2), (16 * DENSE, 4 * DENSE), mode="wrap")
    out *= 1 + 0.035 * (strokes / strokes.std())[..., None]
    # Soot in broad patches and rain marks below the ledges.
    soot = gaussian_filter(random.normal(0, 1, (512 * DENSE,) * 2), (30 * DENSE, 22 * DENSE), mode="wrap")
    tone = out.mean(2)
    ledge = np.clip(np.roll(tone, 2 * DENSE, 0) - tone - 22, 0, 60)
    marks = gaussian_filter(random.normal(0, 1, (512 * DENSE,) * 2), (12 * DENSE, 0.8 * DENSE), mode="wrap")
    marks = np.clip(marks / marks.std(), 0, 2) * sum(np.roll(gaussian_filter(ledge, (4 * DENSE, 0), mode="wrap"), k * 6 * DENSE, 0) * 0.6 ** k for k in range(4))
    wall = 1 - alpha / 255
    out *= (1 - wall * np.clip(0.07 * soot / soot.std() + 0.05 + marks * 0.014, 0, 0.45))[..., None]
    return Image.fromarray(np.dstack([np.clip(out, 0, 255), alpha]).astype(np.uint8))


# One stroke letters for bent tubes, in a box of 1 by 1.
LETTERS = {
    "ラ": [[(0.2, 0.14), (0.8, 0.14)], [(0.12, 0.42), (0.86, 0.42), (0.8, 0.62), (0.62, 0.8), (0.34, 0.95)]],
    "ー": [[(0.06, 0.5), (0.94, 0.5)]],
    "メ": [[(0.8, 0.08), (0.68, 0.4), (0.44, 0.7), (0.12, 0.93)], [(0.26, 0.34), (0.82, 0.8)]],
    "ン": [[(0.14, 0.18), (0.38, 0.34)], [(0.14, 0.9), (0.46, 0.79), (0.72, 0.56), (0.9, 0.22)]],
    "ホ": [[(0.1, 0.3), (0.9, 0.3)], [(0.5, 0.06), (0.5, 0.95), (0.38, 0.87)], [(0.28, 0.48), (0.12, 0.8)], [(0.72, 0.48), (0.88, 0.8)]],
    "テ": [[(0.24, 0.12), (0.76, 0.12)], [(0.08, 0.4), (0.92, 0.4)], [(0.52, 0.4), (0.48, 0.68), (0.28, 0.94)]],
    "ル": [[(0.3, 0.14), (0.3, 0.5), (0.24, 0.72), (0.08, 0.92)], [(0.6, 0.1), (0.6, 0.9), (0.8, 0.76), (0.94, 0.54)]]}


def tube(name, strokes, wide):
    """White light tubes with a soft halo in the alpha, which ends before the edge of the part. The colour comes from the vertices."""
    image, draw, w, h = canvas(name)
    ink = (255,) * 4
    for stroke in strokes:
        points = [(x * S, y * S) for x, y in stroke]
        draw.line(points, fill=ink, width=int(wide * S), joint="curve")
        for x, y in points: draw.ellipse((x - wide * S / 2, y - wide * S / 2, x + wide * S / 2, y + wide * S / 2), fill=ink)
    core = np.asarray(fit(image.getchannel("A"), name)) / 255
    halo = sum(gaussian_filter(core, s * DENSE) * k for s, k in ((3, 0.5), (8, 0.55), (18, 0.5)))
    y, x = np.mgrid[0:core.shape[0], 0:core.shape[1]]
    edge = np.clip(np.minimum(np.minimum(x, core.shape[1] - 1 - x), np.minimum(y, core.shape[0] - 1 - y)) / (16 * DENSE), 0, 1)
    core = np.clip(gaussian_filter(core, 0.8 * DENSE) * 1.1, 0, 1)
    return Image.fromarray((np.dstack([core, core, core, np.maximum(core, np.clip(halo, 0, 1) * smooth(0, 1, edge))]) * 255).astype(np.uint8))


def letter(sign, x, y, wide, high):
    return [[(x + a * wide, y + b * high) for a, b in stroke] for stroke in LETTERS[sign]]


def ramen():
    strokes = [stroke for k, sign in enumerate("ラーメン") for stroke in letter(sign, 46 + k * 108, 34, 95, 98)]
    return tube("ramen", strokes + [[(35, 152), (477, 152)]], 8)


def hotel():
    strokes = [stroke for k, sign in enumerate("ホテル") for stroke in letter(sign, 28, 52 + k * 122, 72, 86)]
    return tube("hotel", strokes + [[(18, 22), (110, 22)], [(18, 426), (110, 426)]], 7)


def curve(x, y, rx, ry, start=0, end=360):
    return [(x + rx * np.cos(t), y + ry * np.sin(t)) for t in np.radians(np.linspace(start, end, 60))]


def steam(x):
    return [(x + 6.4 * np.sin(t * 6.3), 102 - 43 * t) for t in np.linspace(0, 1, 20)]


def bowl():
    return tube("bowl", [[(46, 128), (210, 128)], curve(128, 128, 77, 72, 0, 180), [(102, 108), (200, 46)], [(128, 108), (215, 64)], steam(72), steam(97)], 8.7)


def opaque(pixels, alpha=255):
    return Image.fromarray(np.dstack([np.clip(pixels, 0, 255), np.broadcast_to(alpha, pixels.shape[:2])]).astype(np.uint8))


def leaf():
    _, _, w, h = PLACES["leaf"]
    v, u = np.mgrid[0:h * S, 0:w * S]
    u, v = (u + 0.5) / (w * S) * 2 - 1, 1 - (v + 0.5) / (h * S)
    base = np.array([0.23, 0.42, 0.40]) * (0.62 + 0.55 * v[..., None]) + np.array([0.10, 0.0, 0.07]) * v[..., None]
    # Slanted veins, each with a lit and a shaded side.
    run = v * 9 - np.abs(u) * 1.6
    side = run - np.floor(run)
    base *= (0.84 + 0.30 * side)[..., None]
    vein = np.clip((side - 0.86) / 0.08, 0, 1) * np.clip((1 - side) / 0.04, 0, 1)
    base += (vein * 0.06)[..., None] * np.array([0.8, 1, 0.95])
    base *= np.where(u > 0, 1.14, 0.88)[..., None]
    middle = np.exp(-(u / 0.045) ** 2)
    base = base * (1 - middle[..., None]) + np.array([0.62, 0.72, 0.66]) * middle[..., None]
    edge = np.clip((np.abs(u) - 0.86) / 0.1, 0, 1)
    base += edge[..., None] * np.array([0.20, 0.13, 0.17])
    return fit(opaque(base * 255), "leaf")


def fabric():
    """A plain weave with uneven threads."""
    size = 256 * DENSE
    yy, xx = np.mgrid[0:size, 0:size]
    over = (xx // 4 + yy // 4) % 2
    warp, weft = np.abs(np.sin((xx + 0.5) * np.pi / 4)), np.abs(np.sin((yy + 0.5) * np.pi / 4))
    tone = 0.84 + 0.13 * np.where(over, warp, weft) - 0.05 * over
    tone += 0.022 * noise((size, size), (9, 0.8), 7) + 0.022 * noise((size, size), (0.8, 9), 8) + 0.018 * noise((size, size), 26, 9)
    return opaque(np.repeat(tone[..., None], 3, 2) * 255)


def wool():
    """The short loops of a rug. It repeats in both directions."""
    size = 256 * DENSE
    yy, xx = np.mgrid[0:size, 0:size]
    row = yy // 8
    loop = np.abs(np.sin((xx + (row % 2) * 4 + 0.5) * np.pi / 8)) ** 0.6 * np.abs(np.sin((yy + 0.5) * np.pi / 8)) ** 0.6
    tone = 0.56 + 0.34 * loop + 0.05 * noise((size, size), 2.5, 10) + 0.022 * noise((size, size), 24, 11)
    return opaque(np.repeat(tone[..., None], 3, 2) * 255)


def wood():
    """Walnut veneer of 0.7 by 1.4 metres, the grain upright. It has no joints, because each top is one piece."""
    shape = 512 * DENSE, 256 * DENSE
    run = np.arange(shape[1])[None, :] / DENSE + noise(shape, (150, 24), 40) * 5
    ring = np.sin(run * 0.62 + 1.6 * np.sin(run * 0.07)) * 0.5 + 0.5
    out = mix(np.zeros(shape + (3,)) + colour(0xAB917A), colour(0x967A69), ring ** 2 * 0.45)
    out *= (1 + 0.022 * noise(shape, (44, 0.7), 50) + 0.028 * noise(shape, (150, 34), 70) - 0.07 * np.clip(noise(shape, (10, 0.5), 60) - 1.9, 0, 1.2))[..., None]
    return opaque(out)


def end():
    """The sawn end of the same board: long arcs and open pores, darker than the sides."""
    shape = 64 * DENSE, 256 * DENSE
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]] / DENSE
    ring = np.sin(np.hypot(xx - 128, yy + 160) * 0.9 + noise(shape, 12, 80) * 0.5) * 0.5 + 0.5
    out = mix(np.zeros(shape + (3,)) + colour(0x8A7060), colour(0x75594C), ring * 0.6)
    out *= (1 - 0.12 * np.clip(noise(shape, 0.8, 81) - 1, 0, 2))[..., None]
    return opaque(out)


def steel():
    """Painted steel: soft clouds, the strokes of the roller and a few fine scratches."""
    shape = 512 * DENSE, 512 * DENSE
    image, draw, w, h = canvas("steel")
    random = np.random.default_rng(11)
    for _ in range(16):
        x, y, turn, long = random.uniform(0, w), random.uniform(0, h), random.normal(0.5, 0.6), (random.exponential(12) + 3) * S
        draw.line((x, y, x + np.cos(turn) * long, y + np.sin(turn) * long), fill=(255, 255, 255, int(random.uniform(50, 170))), width=2)
    out = colour(0xA9A3B8) * (1 + noise(shape, 60, 16) * 0.04 + noise(shape, 14, 17) * 0.014 + noise(shape, (0.6, 9), 18) * 0.012)[..., None]
    return opaque(mix(out, colour(0xE4DCEC), np.asarray(fit(image.getchannel("A"), "steel")) / 255 * 0.5))


def concrete():
    """Smooth cast concrete: soft clouds and hardly any grain. The tie holes are modelled."""
    shape = 512 * DENSE, 512 * DENSE
    out = colour(0xA7A1B2) * (1 + noise(shape, 110, 24) * 0.04 + noise(shape, 26, 23) * 0.014 + noise(shape, (4, 30), 25) * 0.008 + noise(shape, 0.8, 26) * 0.007)[..., None]
    return opaque(mix(out, out * colour(0x8B83A6) / 255, smooth(0.6, 1.9, noise(shape, (120, 60), 28)) * 0.12))


def picture(source):
    """The framed picture, without the dark strip on its left edge."""
    photo = Image.open(source).convert("RGB")
    return opaque(np.asarray(photo.crop((8, 0, *photo.size)).resize((512 * DENSE,) * 2, Image.BICUBIC)).astype(float))


# The GitHub mark as GitHub publishes it, 98 by 96. Its shape must not be changed.
MARK = ("M48.854 0C21.839 0 0 22 0 49.217c0 21.756 13.993 40.172 33.405 46.69 2.427.49 3.316-1.059 3.316-2.362 0-1.141-.08-5.052-.08-9.127-13.59 2.934-16.42-5.867-16.42-5.867"
        "-2.184-5.704-5.42-7.17-5.42-7.17-4.448-3.015.324-3.015.324-3.015 4.934.326 7.523 5.052 7.523 5.052 4.367 7.496 11.404 5.378 14.235 4.074.404-3.178 1.699-5.378 3.074-6.6"
        "-10.839-1.141-22.243-5.378-22.243-24.283 0-5.378 1.94-9.778 5.014-13.2-.485-1.222-2.184-6.275.486-13.038 0 0 4.125-1.304 13.426 5.052a46.97 46.97 0 0 1 12.214-1.63"
        "c4.125 0 8.33.571 12.213 1.63 9.302-6.356 13.427-5.052 13.427-5.052 2.67 6.763.97 11.816.485 13.038 3.155 3.422 5.015 7.822 5.015 13.2 0 18.905-11.404 23.06-22.324 24.283"
        " 1.78 1.548 3.316 4.481 3.316 9.126 0 6.6-.08 11.897-.08 13.526 0 1.304.89 2.853 3.316 2.364 19.412-6.52 33.405-24.935 33.405-46.691C97.707 22 75.788 0 48.854 0z")

# https://github.com/y0f/asoyon as a QR code: version 3, error correction Q, a number for each row of 29.
CODE = (534619775, 274440001, 391603549, 392033629, 391380573, 273672001, 534074751, 1805824, 225102431, 397697509, 239973391, 78748106, 535698272, 320206307, 164112551, 171653473,
        466118090, 212822471, 365740187, 187116640, 293247482, 2022163, 534632279, 273275153, 391149049, 390789532, 391724605, 273750442, 533004251)


def outline(path):
    """The points of a path of curves, with its one arc as a shallow curve."""
    points, at = [], np.zeros(2)
    for command, data in re.findall(r"([MCcaz])([^MCcaz]*)", path):
        v = [float(n) for n in re.findall(r"-?(?:\d+\.\d+|\.\d+|\d+)", data)]
        if command == "M": at = np.array(v)
        elif command == "a":
            end = at + v[5:]
            chord = end - at
            bulge = (at + end) / 2 + np.array([chord[1], -chord[0]]) * np.hypot(*chord) / 4 / v[0]
            points += [at * (1 - t) ** 2 + bulge * 2 * t * (1 - t) + end * t * t for t in np.linspace(0, 1, 9)]
            at = end
        elif command in "Cc":
            for k in range(0, len(v), 6):
                a, b, end = (np.array(v[k + n:k + n + 2]) + (at if command == "c" else 0) for n in (0, 2, 4))
                points += [at * (1 - t) ** 3 + a * 3 * t * (1 - t) ** 2 + b * 3 * t * t * (1 - t) + end * t ** 3 for t in np.linspace(0, 1, 17)]
                at = end
    return points


def link(font):
    """The sign at the door: where the source is, in letters that can be read from the sofa. They glow in the dark."""
    _, _, w, h = canvas("link")
    ink = Image.new("L", (w, h), 0)
    pen = ImageDraw.Draw(ink)
    size, left = h * 0.56 / 96, h * 0.25
    pen.polygon([(left + x * size, h * 0.22 + y * size) for x, y in outline(MARK)], fill=255)
    letters = ImageFont.truetype(font, int(h * 0.33))
    for line, y in (("github.com/", 0.32), ("y0f/asoyon", 0.68)): pen.text((left + 98 * size + h * 0.2, h * y), line, font=letters, fill=255, anchor="lm", stroke_width=int(h * 0.004))
    ink = np.asarray(fit(ink, "link"))[..., None] / 255
    return opaque(np.array(rgb(0x1D1328)[:3]) * (1 - ink) + np.array(rgb(0xFFEAF3)[:3]) * ink, 255 - 255 * ink[..., 0])


def code():
    _, _, w, h = PLACES["code"]
    out = np.full((h * DENSE, w * DENSE, 3), rgb(0xFFF8FB)[:3], np.uint8)
    cell = w * DENSE // 37
    edge = (w * DENSE - 29 * cell) // 2
    for y, row in enumerate(CODE):
        for x in range(29):
            if row >> 28 - x & 1: out[edge + y * cell:edge + (y + 1) * cell, edge + x * cell:edge + (x + 1) * cell] = rgb(0x1A1022)[:3]
    return opaque(out)


def paint(photo, font):
    atlas = Image.new("RGBA", (SIZE * DENSE,) * 2, (255, 255, 255, 255))
    parts = {"picture": lambda: picture(photo), "link": lambda: link(font),
             "white": lambda: Image.new("RGBA", (64 * DENSE,) * 2, (255,) * 4), "phosphor": lambda: Image.new("RGBA", (64 * DENSE,) * 2, (255, 255, 255, 0))}
    for part in (steel, concrete, leaf, fabric, wool, wood, end, code, ramen, hotel, bowl): parts[part.__name__] = part
    for i in range(8): parts["front%d" % i] = lambda i=i: front(i)
    for name, (x, y, w, h) in PLACES.items():
        part = parts[name]()
        assert part.size == (w * DENSE, h * DENSE), name
        atlas.paste(part, (x * DENSE, y * DENSE))
    return atlas


if __name__ == "__main__":
    paint(*sys.argv[2:4]).save(sys.argv[1])
