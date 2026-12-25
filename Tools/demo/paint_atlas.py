# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Paints the atlas of the demo room: house fronts, signs, leaves, fabrics, prints and the logo.

python paint_atlas.py <Atlas.png> <logo.svg> <font.ttf>     (needs numpy, scipy and pillow)
AsoDemoAtlas.cs has the same table of places, in pixels of an atlas of 2048; the picture has DENSE times as many.
The alpha of a house front is how much of the light behind a window it lets through. Elsewhere it says what does not glow in the dark.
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
PLACES.update(rug=(0, 1024, 512, 512), logo=(512, 1024, 368, 384), leaf=(896, 1024, 128, 512), blade=(1024, 1024, 128, 512),
              fabric=(1152, 1024, 256, 256), quilt=(1408, 1024, 256, 256), print0=(1664, 1024, 192, 256), print1=(1856, 1024, 192, 256),
              books=(1152, 1280, 512, 128), print2=(1664, 1280, 192, 256), brush=(1856, 1280, 192, 256),
              vent=(1152, 1408, 128, 128), phosphor=(1280, 1408, 64, 64), white=(1536, 1408, 64, 64),
              stripes=(1600, 1408, 64, 128), link=(0, 1792, 512, 256), code=(1280, 1792, 256, 256), wave=(512, 1408, 384, 128))
SIGNS = (0, 1, 2, 3, 4, 6, 10, 11, 12)
for i in SIGNS: PLACES["sign%d" % i] = (i % 8 * 256, 1536 + i // 8 * 256, 256, 256)


BAYER = np.array([[0]])
for _ in range(3): BAYER = np.block([[4 * BAYER, 4 * BAYER + 2], [4 * BAYER + 3, 4 * BAYER + 1]])
BAYER = (BAYER + 0.5) / 64


def rgb(value, alpha=255):
    return value >> 16 & 255, value >> 8 & 255, value & 255, alpha


def blocks(level, size):
    """The ordered dither of the logo: 1 where the level passes the matrix, in square blocks."""
    h, w = level.shape
    y, x = np.mgrid[0:h, 0:w] // size
    coarse = level[np.minimum(y * size + size // 2, h - 1), np.minimum(x * size + size // 2, w - 1)]
    return (coarse > BAYER[y % 8, x % 8]).astype(float)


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


# Light tubes in white with a soft halo in the alpha. The colour comes from the vertices.
def sign(index):
    image, draw, w, h = canvas("sign%d" % index)
    thick = int(w * 0.034)
    pt = lambda *v: [(x * w, y * h) for x, y in zip(v[::2], v[1::2])]

    def line(*v, close=False):
        points = pt(*v) + (pt(*v)[:1] if close else [])
        draw.line(points, fill=(255,) * 4, width=thick, joint="curve")
        for x, y in points: draw.ellipse((x - thick / 2, y - thick / 2, x + thick / 2, y + thick / 2), fill=(255,) * 4)

    def curve(x, y, rx, ry, start=0, end=360):
        line(*[c for t in np.linspace(np.radians(start), np.radians(end), 60) for c in (x + rx * np.cos(t), y + ry * np.sin(t))])

    if index == 0:  # cup
        line(0.24, 0.42, 0.29, 0.76, 0.6, 0.76, 0.65, 0.42, close=True)
        curve(0.68, 0.55, 0.09, 0.1, -100, 100)
        for x in (0.36, 0.52): line(*[c for t in np.linspace(0, 1, 20) for c in (x + 0.03 * np.sin(t * 6.3), 0.33 - 0.17 * t)])
    elif index == 1:  # fish
        line(*[c for t in np.linspace(0, 6.283, 60) for c in (0.44 + 0.25 * np.cos(t), 0.5 + 0.17 * np.sin(t))])
        line(0.69, 0.5, 0.84, 0.34, 0.8, 0.5, 0.84, 0.66, 0.69, 0.5)
        curve(0.32, 0.46, 0.018, 0.018)
        curve(0.42, 0.5, 0.06, 0.12, -70, 70)
    elif index == 2:  # moon and star
        curve(0.46, 0.52, 0.28, 0.28, 50, 310)
        curve(0.60, 0.52, 0.235, 0.235, 78, 282)
        line(*[c for k in range(11) for c in (0.7 + (0.1 if k % 2 == 0 else 0.042) * np.sin(k * np.pi / 5), 0.5 - (0.1 if k % 2 == 0 else 0.042) * np.cos(k * np.pi / 5))])
    elif index == 3:  # bowl with sticks
        line(0.18, 0.5, 0.82, 0.5)
        curve(0.5, 0.5, 0.3, 0.28, 0, 180)
        line(0.4, 0.42, 0.78, 0.18)
        line(0.5, 0.42, 0.84, 0.25)
        for x in (0.28, 0.38): line(*[c for t in np.linspace(0, 1, 20) for c in (x + 0.025 * np.sin(t * 6.3), 0.4 - 0.17 * t)])
    elif index == 4:  # note
        curve(0.34, 0.7, 0.09, 0.07)
        curve(0.66, 0.63, 0.09, 0.07)
        line(0.43, 0.7, 0.43, 0.28, 0.75, 0.21, 0.75, 0.63)
        line(0.43, 0.38, 0.75, 0.31)
    elif index == 6:  # flower
        for k in range(5): curve(0.5 + 0.17 * np.sin(k * 1.2566), 0.5 - 0.17 * np.cos(k * 1.2566), 0.115, 0.115)
        curve(0.5, 0.5, 0.05, 0.05)
    elif index == 10:  # glass with a straw
        line(0.3, 0.32, 0.36, 0.8, 0.62, 0.8, 0.68, 0.32, close=True)
        line(0.5, 0.32, 0.58, 0.12, 0.7, 0.12)
        line(0.325, 0.46, 0.655, 0.46)
        curve(0.44, 0.6, 0.035, 0.035)
        curve(0.54, 0.68, 0.035, 0.035)
    elif index == 11:  # wave
        for k in range(3): line(*[c for t in np.linspace(0, 1, 60) for c in (0.16 + 0.68 * t, 0.34 + k * 0.16 + 0.05 * np.sin(t * 12.6))])
    else:  # rings in water
        for r in (0.3, 0.2, 0.1): curve(0.5, 0.5, r, r)
    tube = np.asarray(fit(image.getchannel("A"), "sign%d" % index)).astype(float) / 255
    halo = sum(gaussian_filter(tube, s * DENSE) * k for s, k in ((3, 0.5), (9, 0.55), (20, 0.5)))
    y, x = np.mgrid[0:len(tube), 0:len(tube)]
    border = np.minimum(np.minimum(x, y), len(tube) - 1 - np.maximum(x, y)) / (22 * DENSE)
    halo = np.clip(halo, 0, 1) * np.clip(border, 0, 1)
    core = np.clip(gaussian_filter(tube, 0.8 * DENSE) * 1.1, 0, 1)
    return Image.fromarray((np.dstack([core, core, core, np.maximum(core, halo)]) * 255).astype(np.uint8))


def rug():
    image, draw, w, h = canvas("rug", rgb(0x1E142C))
    line = lambda inset, colour, radius: draw.rounded_rectangle((inset * S, inset * S, w - inset * S, h - inset * S), radius * S, fill=rgb(colour))
    line(14, 0xB04A8E, 26)
    line(20, 0x2A1B3C, 22)
    line(44, 0x8C5AA0, 14)
    line(47, 0x2A1B3C, 12)
    # A field that dissolves from the window side to the bar side in the blocks of the logo.
    image = fit(image, "rug")
    v, u = np.mgrid[0:512 * DENSE, 0:512 * DENSE] / DENSE
    inside = (np.maximum(np.abs(u - 256), np.abs(v - 256)) < 196)[..., None]
    field = np.where(blocks(np.clip((u * 0.8 + v * 0.6 - 90) / 520, 0, 1), 8 * DENSE)[..., None] > 0, rgb(0x24305E)[:3], rgb(0x7E2A68)[:3])
    image = Image.fromarray(np.where(inside, field, np.asarray(image.convert("RGB"))).astype(np.uint8))
    out = np.asarray(image).astype(float)
    yy, xx = np.mgrid[0:len(out), 0:len(out)]
    out *= 1 + 0.05 * np.sin(yy * np.pi / 3)[..., None] + 0.03 * np.sin(xx * np.pi / 4)[..., None]
    # The thin inner line glows in the dark.
    plain = Image.new("L", (w, h), 255)
    thread = ImageDraw.Draw(plain)
    thread.rounded_rectangle((44 * S, 44 * S, w - 44 * S, h - 44 * S), 14 * S, fill=0)
    thread.rounded_rectangle((47 * S, 47 * S, w - 47 * S, h - 47 * S), 12 * S, fill=255)
    return opaque(out, np.asarray(fit(plain, "rug")))


def opaque(pixels, alpha=255):
    return Image.fromarray(np.dstack([np.clip(pixels, 0, 255), np.broadcast_to(alpha, pixels.shape[:2])]).astype(np.uint8))


def logo(svg):
    art = np.full((48, 46, 4), rgb(0xF6E3EC), np.uint8)
    for colour, data in re.findall(r'<path fill="#([0-9a-f]{6})" d="([^"]+)"', open(svg, encoding="utf-8").read()):
        for x, y, w, h in re.findall(r"M(\d+) (\d+)h(\d+)v(\d+)", data): art[int(y):int(y) + int(h), int(x):int(x) + int(w)] = rgb(int(colour, 16), 0 if colour == "38203f" else 255)
    return Image.fromarray(art).resize((368 * DENSE, 384 * DENSE), Image.NEAREST)


def leaf(name):
    _, _, w, h = PLACES[name]
    broad = name == "leaf"
    v, u = np.mgrid[0:h * S, 0:w * S]
    u, v = (u + 0.5) / (w * S) * 2 - 1, 1 - (v + 0.5) / (h * S)
    base = np.array([0.23, 0.42, 0.40]) * (0.62 + 0.55 * v[..., None]) + np.array([0.10, 0.0, 0.07]) * v[..., None]
    # Slanted veins, each with a lit and a shaded side.
    run = v * (9 if broad else 5) - np.abs(u) * (1.6 if broad else 1.2)
    side = run - np.floor(run)
    base *= (0.84 + 0.30 * side)[..., None]
    vein = np.clip((side - 0.86) / 0.08, 0, 1) * np.clip((1 - side) / 0.04, 0, 1)
    base += (vein * 0.06)[..., None] * np.array([0.8, 1, 0.95])
    base *= np.where(u > 0, 1.14, 0.88)[..., None]
    middle = np.exp(-(u / 0.045) ** 2)
    base = base * (1 - middle[..., None]) + np.array([0.62, 0.72, 0.66]) * middle[..., None]
    edge = np.clip((np.abs(u) - 0.86) / 0.1, 0, 1)
    base += edge[..., None] * np.array([0.20, 0.13, 0.17])
    return fit(opaque(base * 255), name)


def fabric():
    """Cloth with a few soft folds that come from the seams."""
    random = np.random.default_rng(7)
    size = 256 * DENSE
    v, u = np.mgrid[0:size, 0:size] / (size - 1)
    tone = np.full((size, size), 0.86)
    for _ in range(9):
        x, y, turn, long, wide = random.random(), random.choice([0.04, 0.96]), random.normal(0, 0.5), random.uniform(0.18, 0.42), random.uniform(0.018, 0.04)
        along = (v - y) * (1 if y < 0.5 else -1)
        across = u - x - along * turn - 0.05 * np.sin(along * 9)
        tone += np.exp(-(across / wide) ** 2) * np.clip(1 - along / long, 0, 1) * np.clip(along / 0.03, 0, 1) * 0.12
        tone -= np.exp(-((across + wide * 1.5) / wide) ** 2) * np.clip(1 - along / long, 0, 1) * np.clip(along / 0.03, 0, 1) * 0.12
    rim = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v))
    tone -= 0.16 * np.exp(-((rim - 0.035) / 0.008) ** 2)
    tone += 0.10 * np.exp(-((rim - 0.055) / 0.012) ** 2)
    tone += 0.10 * (1 - v) - 0.05
    # The weave.
    yy, xx = np.mgrid[0:size, 0:size]
    tone *= 1 + 0.022 * np.sin(xx * np.pi / 2.5) * np.sin(yy * np.pi / 2.5)
    return opaque(np.repeat(tone[..., None], 3, 2) * 255)


def quilt():
    """A woven throw: two threads that mix in ordered blocks, from edge to edge and back."""
    v, u = np.mgrid[0:256 * DENSE, 0:256 * DENSE] / DENSE
    mixed = blocks(0.5 - 0.5 * np.cos(v / 128 * 2 * np.pi), 8 * DENSE)[..., None]
    out = np.where(mixed > 0, rgb(0xEE6FA8)[:3], rgb(0x4A2860)[:3]) * (0.94 + 0.06 * np.sin(u * np.pi / 2) * np.sin(v * np.pi / 2))[..., None]
    return opaque(out)


def picture(index):
    """Framed prints in two inks and ordered blocks: a planet, a hill, and a tower in the haze."""
    _, _, w, h = PLACES["print%d" % index]
    v, u = np.mgrid[0:h * DENSE, 0:w * DENSE] / DENSE
    if index == 0:
        paper, ink = 0xF0D9E4, 0x3A1D5C
        away = np.hypot(u - 96, v - 112)
        level = np.where(away < 58, 0.15 + 0.85 * np.clip((u - 60 + (v - 80) * 0.7) / 90, 0, 1), 0)
        ring = np.hypot((u - 96) * 0.9 + (v - 112) * 0.44, ((v - 112) * 0.9 - (u - 96) * 0.44) * 4)
        level = np.where((np.abs(ring - 78) < 4) & ((away > 58) | (v - 112 > (u - 96) * 0.49)), 1, level)
        level = np.where(v > 214, 0, level)
    elif index == 1:
        paper, ink = 0x16122A, 0x5AD2E8
        crest = 128 + 34 * np.sin(u / 192 * 7 + 0.6) + 12 * np.sin(u / 192 * 17)
        level = np.where(v > crest, 0.95 - (v - crest) / 120, 0)
    else:
        paper, ink = 0x2A1444, 0xFF6FAE
        level = np.clip((v - 24) / 230, 0, 0.94)
        for x, wide, top in ((14, 44, 128), (134, 44, 104), (70, 52, 44)): level = np.where((np.abs(u - x - wide / 2) < wide / 2) & (v > top), 0, level)
        lamp = (np.abs(u - 96) < 20) & (v > 54) & (v < 230) & (u % 10 < 5) & (v % 12 < 6) & (np.sin(u // 10 * 12.9 + v // 12 * 78.2) > -0.2)
        level = np.where(lamp, 1, level)
    dots = blocks(np.clip(level, 0, 1), 4 * DENSE)[..., None]
    out = np.where(dots > 0, rgb(ink)[:3], rgb(paper)[:3])
    border = np.minimum(np.minimum(u, w - u), np.minimum(v, h - v)) < 12
    return opaque(np.where(border[..., None], rgb(0xEBDCE6)[:3], out))


def books():
    image, draw, w, h = canvas("books", rgb(0x1E1326))
    random = np.random.default_rng(16)
    covers = [0xE97FB0, 0x6C4A94, 0xF2D9CF, 0x3F6F7C, 0xA84C86, 0xF0B27A, 0x4A3470, 0xC9A6D8, 0x8C3E6C, 0x74B6BC]
    x = 4 * S
    k = 0
    while x < w - 24 * S:
        wide, tall = random.integers(12, 25) * S, h * random.uniform(0.72, 0.98)
        colour = np.array(rgb(covers[k % len(covers)])[:3])
        for column in range(wide):
            t = column / wide
            draw.line((x + column, h - tall, x + column, h), fill=tuple((colour * (1.12 - 0.42 * t if t > 0.12 else 1.28)).clip(0, 255).astype(int)) + (255,))
        light = tuple((colour * 0.55 + 110).clip(0, 255).astype(int)) + (255,)
        if k % 3 == 0: draw.rectangle((x + wide * 0.2, h - tall * 0.86, x + wide * 0.8, h - tall * 0.62), fill=light)
        elif k % 3 == 1:
            for y in (0.86, 0.8, 0.16): draw.rectangle((x, h - tall * y, x + wide, h - tall * y + 2 * S), fill=light)
        else: draw.ellipse((x + wide * 0.25, h - tall * 0.3, x + wide * 0.75, h - tall * 0.3 + wide * 0.5), fill=light)
        x += wide + S
        k += 1
    return fit(image, "books")


def vent():
    image, draw, w, h = canvas("vent", rgb(0xCFC6DA))
    draw.rounded_rectangle((w * 0.08, h * 0.08, w * 0.92, h * 0.92), w * 0.04, fill=rgb(0x4A4058))
    for k in range(7):
        y = h * (0.13 + k * 0.112)
        draw.rectangle((w * 0.12, y, w * 0.88, y + h * 0.05), fill=rgb(0xC3B9D0))
        draw.rectangle((w * 0.12, y + h * 0.05, w * 0.88, y + h * 0.066), fill=rgb(0x7C7090))
    for x in (0.04, 0.96):
        for y in (0.04, 0.96): draw.ellipse((w * x - w * 0.018, h * y - h * 0.018, w * x + w * 0.018, h * y + h * 0.018), fill=rgb(0x6A5F7C))
    return fit(image, "vent")


def wave():
    image, draw, w, h = canvas("wave", rgb(0x150D1E))
    random = np.random.default_rng(4)
    for k in range(32):
        tall = h * (0.08 + 0.36 * abs(np.sin(k * 0.37) * np.sin(k * 0.9 + 1)) + 0.05 * random.random())
        t = k / 31
        colour = tuple(int(a + (b - a) * t) for a, b in zip(rgb(0xFF7DB8), rgb(0x8AD9F2)))
        draw.rounded_rectangle((w * (0.02 + k * 0.03), h / 2 - tall, w * (0.036 + k * 0.03), h / 2 + tall), w * 0.006, fill=colour)
    return fit(image, "wave")


def brush():
    """Wide soft strokes, for large quiet walls."""
    random = np.random.default_rng(3)
    tone = gaussian_filter(random.normal(0, 1, (256 * DENSE, 192 * DENSE)), (26 * DENSE, 5 * DENSE), mode="wrap")
    tone = 0.88 + 0.045 * tone / tone.std()
    return opaque(np.repeat(tone[..., None], 3, 2) * 255)


def stripes():
    v, _ = np.mgrid[0:128 * DENSE, 0:64 * DENSE] / DENSE
    return opaque(np.repeat((0.8 + 0.2 * np.sin(v * np.pi / 4))[..., None], 3, 2) * 255)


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
    """The sign at the door: where the source is. Its letters glow in the dark."""
    _, _, w, h = canvas("link")
    ink = Image.new("L", (w, h), 0)
    pen = ImageDraw.Draw(ink)
    size = h * 0.40 / 96
    pen.polygon([(w / 2 + (x - 48.854) * size, h * 0.14 + y * size) for x, y in outline(MARK)], fill=255)
    letters = ImageFont.truetype(font, int(w * 0.082))
    pen.text((w / 2, h * 0.76), "github.com/y0f/asoyon", font=letters, fill=255, anchor="mm", stroke_width=w // 420)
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


def paint(svg, font):
    atlas = Image.new("RGBA", (SIZE * DENSE,) * 2, (255, 255, 255, 255))
    parts = {"rug": rug, "logo": lambda: logo(svg), "leaf": lambda: leaf("leaf"), "blade": lambda: leaf("blade"), "fabric": fabric, "quilt": quilt,
             "books": books, "vent": vent, "wave": wave, "brush": brush, "stripes": stripes, "link": lambda: link(font), "code": code, "white": lambda: Image.new("RGBA", (64 * DENSE,) * 2, (255,) * 4),
             "phosphor": lambda: Image.new("RGBA", (64 * DENSE,) * 2, (255, 255, 255, 0))}
    for i in range(8): parts["front%d" % i] = lambda i=i: front(i)
    for i in range(3): parts["print%d" % i] = lambda i=i: picture(i)
    for i in SIGNS: parts["sign%d" % i] = lambda i=i: sign(i)
    for name, (x, y, w, h) in PLACES.items():
        part = parts[name]()
        assert part.size == (w * DENSE, h * DENSE), name
        atlas.paste(part, (x * DENSE, y * DENSE))
    return atlas


if __name__ == "__main__":
    paint(sys.argv[2], sys.argv[3]).save(sys.argv[1])
