# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Paints the parts of the demo room: the framed picture, worn surfaces, equipment, signs and holograms.

python paint_parts.py <Parts.png> <picture.png> <font.ttf>     (needs numpy, scipy and pillow)
AsoDemoAtlas.cs has the same table of places, in pixels of 4096 from the upper left.
Surfaces, equipment and the picture: 1 - alpha is how much a pixel shines by itself.
Signs and holograms: white tubes with a soft halo in the alpha, as in Atlas.png. The colour comes from the vertices.
"""
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter

from paint_atlas import blocks, opaque, rgb

SIZE = 4096
S = 3

PLACES = {  # name: x, y, width, height from the upper left
    "picture": (0, 0, 1024, 1024), "metal": (1536, 0, 1024, 1024), "concrete": (2560, 0, 1024, 1024), "door": (3584, 0, 512, 1024),
    "grille": (2048, 1024, 512, 512), "fan": (2048, 1536, 512, 512),
    "cables": (2560, 1024, 1024, 256), "hazard": (2560, 1536, 1024, 128), "mesh": (2560, 1664, 1024, 384),
    "patch": (3584, 1024, 512, 512), "meters": (3584, 1536, 512, 512),
    "ramen": (0, 2048, 1024, 384), "noodles": (1024, 2048, 1024, 256), "open": (2048, 2048, 1024, 256), "cinema": (3072, 2048, 1024, 256),
    "hotel": (0, 2432, 256, 896), "bar": (256, 2432, 256, 896), "floor": (512, 2688, 512, 640),
    "word": (1024, 2304, 1024, 512), "globe": (2048, 2304, 1024, 1024), "koi": (3072, 2304, 1024, 1024),
    "dial": (1024, 3328, 768, 768), "play": (3584, 3328, 512, 512)}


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


class Sheet:
    """A drawing at S times the size, in pixels of the part."""

    def __init__(self, name, fill=0):
        self.w, self.h = PLACES[name][2:]
        self.image = Image.new("L", (self.w * S, self.h * S), fill)
        self.pen = ImageDraw.Draw(self.image)

    def box(self, x0, y0, x1, y1, fill=255, radius=0):
        self.pen.rounded_rectangle([v * S for v in (x0, y0, x1, y1)], radius * S, fill=fill)
        return self

    def disc(self, x, y, r, fill=255):
        self.pen.ellipse([v * S for v in (x - r, y - r, x + r, y + r)], fill=fill)
        return self

    def line(self, points, wide, fill=255):
        points = [(x * S, y * S) for x, y in points]
        self.pen.line(points, fill=fill, width=int(wide * S), joint="curve")
        for x, y in (points[0], points[-1]): self.pen.ellipse([v for v in (x - wide * S / 2, y - wide * S / 2, x + wide * S / 2, y + wide * S / 2)], fill=fill)
        return self

    def text(self, x, y, words, font, size, fill=255, anchor="mm"):
        self.pen.text((x * S, y * S), words, font=ImageFont.truetype(font, int(size * S)), fill=fill, anchor=anchor)
        return self

    def done(self):
        return np.asarray(self.image.resize((self.w, self.h), Image.LANCZOS)) / 255


def relief(height, strong=1.0):
    """Light from the upper left on a height in pixels, and the dirt that collects in its corners."""
    dy, dx = np.gradient(gaussian_filter(height, 0.7))
    light = 1 + np.clip(dx * 0.34 + dy * 0.62, -0.75, 0.75) * strong
    corner = np.clip(gaussian_filter(height, 7) - height, 0, None)
    return light * np.exp(-corner * 0.10 * strong)


def drips(shape, seed, share=0.9985, long=90):
    """Water marks that run down from single points."""
    random = np.random.default_rng(seed)
    starts = (random.random(shape) > share) * random.random(shape)
    tail = np.zeros(shape)
    for k, size in enumerate((long * 0.25, long * 0.5, long)):
        tail += np.roll(gaussian_filter(starts, (size, 1.2 + k), mode="wrap"), int(size), 0)
    return np.clip(tail / np.quantile(tail, 0.995), 0, 1)


def scratches(name, seed, count):
    random = np.random.default_rng(seed)
    sheet = Sheet(name)
    for _ in range(count):
        x, y, turn, long = random.uniform(0, sheet.w), random.uniform(0, sheet.h), random.normal(0.5, 0.6), random.exponential(28) + 5
        sheet.line([(x, y), (x + np.cos(turn) * long, y + np.sin(turn) * long)], random.choice([0.35, 0.6, 1]), int(random.uniform(50, 200)))
    return sheet.done()


def bolts(sheet, places, r=8):
    for x, y in places: sheet.disc(x, y, r, 160).disc(x, y, r * 0.62, 235)
    return sheet


def slots(name, places, r=5):
    sheet = Sheet(name)
    for k, (x, y) in enumerate(places):
        turn = k * 2.4
        sheet.line([(x - np.cos(turn) * r, y - np.sin(turn) * r), (x + np.cos(turn) * r, y + np.sin(turn) * r)], 2)
    return sheet.done()


def worn(name, height, tone, seed, strong=1.0, edges=0.6):
    """Painted steel: the relief, rubbed bright edges, rust that runs from the seams, scratches and stains."""
    shape = height.shape
    base = colour(tone) * relief(height, strong)[..., None]
    cloud = noise(shape, 60, seed) * 0.05 + noise(shape, 14, seed + 1) * 0.025 + noise(shape, (0.6, 9), seed + 2) * 0.018
    base *= 1 + cloud[..., None]
    rim = np.clip(height - gaussian_filter(height, 3), 0, None)
    rub = smooth(0.4, 2.4, rim) * smooth(-0.3, 1.1, noise(shape, 9, seed + 3)) * edges
    base = mix(base, colour(0xEDE6F2), rub)
    pit = smooth(0.4, 2.2, np.clip(gaussian_filter(height, 5) - height, 0, None))
    rust = np.clip(pit * smooth(0.2, 1.5, noise(shape, 22, seed + 4)) + drips(shape, seed + 5) * smooth(0.1, 1.4, noise(shape, 70, seed + 6)) * 0.7, 0, 1)
    base = mix(base, base * colour(0xB07A78) / 255, rust * 0.8)
    base = mix(base, colour(0xE4DCEC), scratches(name, seed + 7, height.size // 9000) * 0.35)
    return base


def metal():
    """One wall plate of 1024: a large sheet, two narrow ones and a hatch, so that a row of them can be turned and mirrored."""
    sheet = Sheet("metal", 60)
    plates = [(6, 6, 662, 700), (674, 6, 1018, 344), (674, 356, 1018, 700), (6, 712, 1018, 1018)]
    for box in plates: sheet.box(*box, 190, 5)
    sheet.box(716, 398, 976, 658, 120, 14).box(724, 406, 968, 650, 215, 10)
    for y in range(744, 994, 32): sheet.box(60, y, 420, y + 14, 90, 7)
    places = [(x, y) for a, b, c, d in plates for x in (a + 26, c - 26) for y in (b + 26, d - 26)]
    places += [(334, 32), (334, 674), (512, 738), (512, 992), (742, 424), (950, 424), (742, 632), (950, 632)]
    bolts(sheet, places)
    sheet.box(936, 508, 950, 548, 255, 4)
    height = sheet.done() * 16
    out = worn("metal", height, 0xA9A3B8, 11)
    out *= 1 - 0.7 * slots("metal", places)[..., None]
    return opaque(out)


def concrete():
    """Cast concrete: the joints of the boards, tie holes, pores and damp from above."""
    shape = (1024, 1024)
    sheet = Sheet("concrete", 200)
    sheet.box(0, 0, 1024, 4, 70).box(0, 0, 4, 1024, 70).box(0, 510, 1024, 514, 120).box(510, 0, 513, 510, 130)
    for x in (128, 384, 640, 896):
        for y in (128, 384, 640, 896): sheet.disc(x, y, 15, 90).disc(x, y + 1, 11, 20)
    random = np.random.default_rng(21)
    for _ in range(420): sheet.disc(random.uniform(0, 1024), random.uniform(0, 1024), random.exponential(1.1) + 0.5, int(random.uniform(90, 160)))
    height = sheet.done() * 12 + noise(shape, 2.2, 22) * 0.16 + noise(shape, 30, 23) * 0.6
    out = colour(0xA7A1B2) * relief(height, 0.8)[..., None]
    out *= (1 + noise(shape, 110, 24) * 0.05 + noise(shape, (5, 40), 25) * 0.022 + noise(shape, 0.7, 26) * 0.02)[..., None]
    damp = drips(shape, 27, 0.9992, 170) * 0.5 + smooth(0.6, 1.9, noise(shape, (120, 34), 28)) * 0.35
    out = mix(out, out * colour(0x8B83A6) / 255, np.clip(damp, 0, 1))
    lime = drips(shape, 29, 0.9997, 60) * smooth(0, 1, noise(shape, 80, 30))
    return opaque(mix(out, colour(0xD8D4E0), lime * 0.35))


def door(font):
    """The door of the riser: where the power of the floor comes in."""
    sheet = Sheet("door", 60)
    sheet.box(8, 8, 504, 1016, 150, 8).box(24, 24, 488, 1000, 205, 6)
    sheet.box(64, 72, 448, 330, 90, 8)
    for y in range(86, 316, 24): sheet.box(76, y, 436, y + 13, 190, 5)
    sheet.box(64, 700, 448, 952, 175, 8).box(400, 500, 446, 610, 110, 10).box(414, 520, 432, 590, 255, 8)
    places = [(40, y) for y in (60, 512, 964)] + [(472, y) for y in (60, 964)] + [(84, 720), (428, 720), (84, 932), (428, 932)]
    bolts(sheet, places, 7)
    out = worn("door", sheet.done() * 16, 0x8E88A2, 31)
    out *= 1 - 0.7 * slots("door", places, 4)[..., None]
    label = Sheet("door").box(92, 420, 340, 640, 255, 6).done() * (1 - 0.6 * smooth(2.0, 2.4, noise((1024, 512), 1.6, 33) * 0.8 + noise((1024, 512), 30, 35)))
    out = mix(out, colour(0xD8E03A), label)
    ink = Sheet("door")
    ink.pen.polygon([(x * S, y * S) for x, y in ((222, 438), (178, 512), (210, 512), (196, 566), (254, 488), (220, 488), (240, 438))], fill=255)
    ink.text(216, 588, "HIGH VOLTAGE", font, 27).text(216, 617, "KEEP CLOSED", font, 22)
    out = mix(out, colour(0x17121F), ink.done() * 0.92)
    out = mix(out, colour(0xE9E4F0), Sheet("door").text(256, 826, "42", font, 190).done() * smooth(-1.9, -1.3, noise((1024, 512), 1.5, 34) * 0.7 + noise((1024, 512), 24, 36)) * 0.75)
    return opaque(out)


def grille():
    sheet = Sheet("grille", 60).box(6, 6, 506, 506, 170, 14).box(44, 44, 468, 468, 30, 8)
    for k in range(11):
        y = 54 + k * 38
        for t in range(22): sheet.box(48, y + t, 464, y + t + 1.5, 60 + t * 8)
    sheet.box(250, 44, 262, 468, 215)
    places = [(x, y) for x in (26, 486) for y in (26, 256, 486)]
    out = worn("grille", bolts(sheet, places, 7).done() * 16, 0xA49DB4, 41)
    deep = Sheet("grille")
    for k in range(11): deep.box(48, 76 + k * 38, 464, 91 + k * 38)
    out *= 1 - 0.82 * gaussian_filter(deep.done(), 1.5)[..., None]
    return opaque(out * (1 - 0.7 * slots("grille", places, 4)[..., None]))


def fan():
    """An extractor behind a wire guard."""
    v, u = np.mgrid[0:512, 0:512] - 255.5
    away, turn = np.hypot(u, v), np.arctan2(v, u)
    blade = (turn * 7 / (2 * np.pi) + away * 0.0042) % 1
    out = colour(0x4B4560) * (0.25 + 1.5 * blade * smooth(1, 0.9, blade))[..., None] * smooth(232, 190, away)[..., None]
    sheet = Sheet("fan", 0).box(4, 4, 508, 508, 190, 20).disc(256, 256, 222, 0)
    rim = sheet.done()
    places = [(38, 38), (474, 38), (38, 474), (474, 474)]
    plate = worn("fan", bolts(sheet, places, 9).done() * 16, 0x9A93AC, 43)
    out = mix(out, plate, smooth(0.2, 0.7, rim))
    wire = Sheet("fan")
    for r in range(40, 226, 26):
        wire.pen.ellipse([v * S for v in (256 - r, 256 - r, 256 + r, 256 + r)], outline=255, width=4 * S)
    for k in range(4): wire.line([(256 + s * 232 * np.cos(k * np.pi / 4 + 0.4), 256 + s * 232 * np.sin(k * np.pi / 4 + 0.4)) for s in (-1, 1)], 6)
    wire = wire.disc(256, 256, 42).done()
    shadow = np.roll(gaussian_filter(wire, 3), (6, 4), (0, 1))
    out *= (1 - 0.55 * shadow * (1 - smooth(0.2, 0.7, rim)))[..., None]
    out = mix(out, colour(0xAFA8C0) * relief(gaussian_filter(wire, 1) * 8)[..., None], wire)
    return opaque(out)


def round_rows(name, rows, seed, wander=0.0):
    """Tubes along x as (centre, half the width, colour). They repeat from left to right."""
    w, h = PLACES[name][2:]
    y, x = np.mgrid[0:h, 0:w].astype(float)
    out, cover = np.zeros((h, w, 3)), np.zeros((h, w))
    random = np.random.default_rng(seed)
    for middle, r, tone in rows:
        a, b = random.uniform(0, 6.28, 2)
        path = middle + wander * (np.sin(x / w * 6.283 + a) + 0.5 * np.sin(x / w * 12.566 + b))
        t = (y - path) / r
        body = smooth(1.03, 0.94, np.abs(t))
        shine = 0.30 + 0.75 * np.sqrt(np.clip(1 - t * t, 0, 1)) - 0.34 * t + 0.55 * np.exp(-((t + 0.42) / 0.14) ** 2)
        under = np.exp(-np.clip(np.abs(t - 0.25) - 1, 0, None) * r / 5) * (1 - body)
        out *= (1 - 0.6 * under)[..., None]
        out = mix(out, colour(tone) * shine[..., None], body)
        cover = np.maximum(cover, body)
    return out, cover


def cables():
    """A bundle of leads on a tray, tied in places. It repeats from left to right."""
    y = np.mgrid[0:256, 0:1024][0]
    base = colour(0x5C566C) * (0.5 + 0.12 * noise((256, 1024), (1, 30), 51))[..., None]
    base *= np.where((y < 16) | (y > 240), 2.0, 1.0)[..., None]
    tones = [0x2F2A3D, 0x3A3450, 0x2A2636, 0xB03A78, 0x322C44, 0x2B7F93, 0x37314A, 0x292534, 0xA9AF3A, 0x342E46, 0x2C2839, 0x4A3E6E]
    random = np.random.default_rng(52)
    rows = [(30 + k * 17.5 + random.uniform(-4, 4), random.uniform(8, 13), tone) for k, tone in enumerate(tones)]
    out, cover = round_rows("cables", [rows[k] for k in random.permutation(len(rows))], 53, 4)
    out = mix(base, out, cover)
    tie = Sheet("cables")
    for x in (150, 660): tie.box(x, 14, x + 13, 242, 255, 3)
    tie = tie.done()
    out *= (1 - 0.5 * np.roll(gaussian_filter(tie, 4), 6, 1))[..., None]
    out = mix(out, colour(0xC9C3D4) * (0.6 + 0.5 * np.sin(y / 256 * np.pi))[..., None], tie)
    return opaque(out)


def hazard():
    """A worn warning edge, for steps and the border of the platform."""
    y, x = np.mgrid[0:128, 0:1024]
    stripe = smooth(-0.06, 0.06, np.sin((x + y) / 128 * 2 * np.pi))
    out = mix(np.zeros((128, 1024, 3)) + colour(0x1C1826), colour(0xCDD42E), stripe)
    bare = smooth(1.5, 1.9, noise((128, 1024), 2.2, 61) * 0.8 + noise((128, 1024), (30, 60), 62) + 0.5 * (np.abs(y - 64) > 48))
    out = mix(out, colour(0x6E677E), bare * 0.85)
    return opaque(out * (1 + 0.05 * noise((128, 1024), 20, 63))[..., None] * np.where((y < 4) | (y > 123), 0.55, 1)[..., None])


def mesh():
    """Expanded metal with the dark behind it."""
    y, x = np.mgrid[0:384, 0:1024].astype(float)
    a, b = x / 32, y / 24
    wire = np.minimum(np.abs((a + b) % 1 - 0.5), np.abs((a - b) % 1 - 0.5))
    body = smooth(0.16, 0.10, wire)
    out = mix(np.zeros((384, 1024, 3)) + colour(0x120E1A), colour(0x8D86A0) * relief(body * 5)[..., None], body)
    return opaque(out * (1 + 0.07 * noise((384, 1024), 24, 64))[..., None])


LAMPS = {"cyan": 0x5FEAFF, "pink": 0xFF5FB4, "amber": 0xFFB45A, "acid": 0xDDF23E}


class Front:
    """An equipment front: a relief in paint, with print and lamps on it."""

    def __init__(self, name, tone, seed):
        self.name, self.tone, self.seed = name, tone, seed
        self.height, self.print, self.black = Sheet(name, 120), Sheet(name), Sheet(name)
        self.lamps = {key: Sheet(name) for key in LAMPS}

    def done(self):
        out = worn(self.name, self.height.done() * 14, self.tone, self.seed, 0.9, 0.35)
        out = mix(out, colour(0x0B0812), self.black.done() * 0.92)
        out = mix(out, colour(0xB9B2C8), self.print.done() * 0.8)
        shine = np.zeros(out.shape[:2])
        for key, sheet in self.lamps.items():
            lamp = sheet.done()
            halo = gaussian_filter(lamp, 5) * 0.5
            out = np.clip(out + halo[..., None] * colour(LAMPS[key]), 0, 255)
            out = mix(out, colour(LAMPS[key]), lamp)
            shine = np.maximum(shine, np.maximum(lamp, halo * 0.7))
        return opaque(out, 255 - 255 * np.clip(shine, 0, 1))


def patch(font):
    """The patch bay with leads from one socket to another."""
    front = Front("patch", 0x5A536C, 75)
    front.height.box(6, 6, 506, 506, 200, 8)
    bolts(front.height, [(28, 28), (484, 28), (28, 484), (484, 484)], 7)
    spot = lambda i, j: (66 + i * 54.4, 96 + j * 92)
    for j in range(5):
        for i in range(8):
            front.height.disc(*spot(i, j), 17, 250)
            front.black.disc(*spot(i, j), 9)
            front.print.text(spot(i, j)[0], spot(i, j)[1] - 30, str(j * 8 + i + 1), font, 13)
    front.print.text(256, 32, "PATCH BAY", font, 22)
    for i in (1, 4, 6): front.lamps["cyan"].disc(spot(i, 0)[0] + 21, spot(i, 0)[1] - 30, 3)
    image = front.done()
    out, alpha = np.asarray(image)[..., :3].astype(float), np.asarray(image)[..., 3]
    for a, b, tone, sag in [((0, 0), (3, 2), 0xC23C86, 90), ((1, 1), (6, 1), 0x2E93A8, 120), ((5, 0), (7, 3), 0x3A3352, 80), ((2, 2), (4, 3), 0xB5BC38, 90), ((0, 3), (6, 4), 0x3A3352, 36)]:
        (x0, y0), (x1, y1) = spot(*a), spot(*b)
        path = [(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t + sag * 4 * t * (1 - t)) for t in np.linspace(0, 1, 60)]
        lead = Sheet("patch").line(path, 11).disc(x0, y0, 13).disc(x1, y1, 13).done()
        out *= (1 - 0.5 * np.roll(gaussian_filter(lead, 5), (8, 5), (0, 1)))[..., None]
        out = mix(out, colour(tone) * relief(gaussian_filter(lead, 2.5) * 13)[..., None], lead)
    return opaque(out, alpha)


def meters(font):
    """A small screen: the levels of the sound as blocks, with an ordered dither below the peaks."""
    out = np.zeros((512, 512, 3)) + colour(0x0C0916)
    level = np.zeros((512, 512))
    random = np.random.default_rng(77)
    for i in range(24):
        tall = int(16 * (0.35 + 0.4 * abs(np.sin(i * 0.42 + 0.6)) + 0.25 * random.random()))
        x = 40 + i * 18
        for k in range(tall):
            y = 392 - k * 18
            level[y:y + 13, x:x + 13] = 0.35 + 0.65 * (k / 16)
    v = np.mgrid[0:512, 0:512][0]
    tone = mix(np.zeros((512, 512, 3)) + colour(0x3FD6F0), colour(0xFF5FB4), smooth(330, 140, v))
    lit = (level > 0) * np.maximum(blocks(level * 1.05, 4), 0.25)
    ink = Sheet("meters").box(40, 420, 472, 423)
    for k, words in enumerate(("60", "250", "1k", "4k", "16k")): ink.text(58 + k * 99, 452, words, font, 24)
    ink = ink.done()
    out = mix(mix(out, tone, lit), colour(0xC9F4FF), ink * 0.85)
    out *= np.where(v % 4 == 3, 0.72, 1)[..., None]
    return opaque(out, 255 - 235 * np.maximum(lit, ink))


# One stroke letters for bent tubes, in a box of 1 by 1. Numbers are points of a line, a tuple in front is an arc: middle, radii, from, to.
def arc(x, y, rx, ry, start, end):
    return [(x + rx * np.cos(t), y + ry * np.sin(t)) for t in np.radians(np.linspace(start, end, 24))]


LETTERS = {
    "A": [[(0, 1), (0.5, 0), (1, 1)], [(0.2, 0.64), (0.8, 0.64)]],
    "B": [[(0, 0)] + arc(0.6, 0.24, 0.32, 0.24, -90, 90) + [(0, 0.48)], [(0, 0), (0, 1)] + arc(0.62, 0.74, 0.38, 0.26, 90, -90)],
    "C": [arc(0.55, 0.36, 0.55, 0.36, -25, -180) + arc(0.55, 0.64, 0.55, 0.36, 180, 25)],
    "D": [[(0, 0)] + arc(0.4, 0.4, 0.6, 0.4, -90, 0) + arc(0.4, 0.6, 0.6, 0.4, 0, 90) + [(0, 1), (0, 0)]],
    "E": [[(0.92, 0), (0, 0), (0, 1), (0.92, 1)], [(0, 0.48), (0.76, 0.48)]],
    "F": [[(0.92, 0), (0, 0), (0, 1)], [(0, 0.48), (0.76, 0.48)]],
    "I": [[(0.5, 0), (0.5, 1)], [(0.2, 0), (0.8, 0)], [(0.2, 1), (0.8, 1)]],
    "L": [[(0, 0), (0, 1), (0.88, 1)]],
    "M": [[(0, 1), (0, 0), (0.5, 0.62), (1, 0), (1, 1)]],
    "N": [[(0, 1), (0, 0), (1, 1), (1, 0)]],
    "O": [arc(0.5, 0.36, 0.5, 0.36, -180, 0) + arc(0.5, 0.64, 0.5, 0.36, 0, 180) + [(0, 0.36)]],
    "P": [[(0, 1), (0, 0)] + arc(0.62, 0.28, 0.38, 0.28, -90, 90) + [(0, 0.56)]],
    "R": [[(0, 1), (0, 0)] + arc(0.62, 0.27, 0.38, 0.27, -90, 90) + [(0, 0.54)], [(0.5, 0.54), (1, 1)]],
    "S": [arc(0.5, 0.25, 0.48, 0.25, -20, -270) + arc(0.5, 0.75, 0.5, 0.25, -90, 160)],
    "H": [[(0, 0), (0, 1)], [(1, 0), (1, 1)], [(0, 0.48), (1, 0.48)]],
    "T": [[(0, 0), (1, 0)], [(0.5, 0), (0.5, 1)]],
    "2": [arc(0.5, 0.3, 0.48, 0.3, -165, 25) + [(0, 1), (1, 1)]],
    "4": [[(0.74, 1), (0.74, 0), (0, 0.7), (1, 0.7)]],
    "ラ": [[(0.2, 0.14), (0.8, 0.14)], [(0.12, 0.42), (0.86, 0.42), (0.8, 0.62), (0.62, 0.8), (0.34, 0.95)]],
    "ー": [[(0.06, 0.5), (0.94, 0.5)]],
    "メ": [[(0.8, 0.08), (0.68, 0.4), (0.44, 0.7), (0.12, 0.93)], [(0.26, 0.34), (0.82, 0.8)]],
    "ン": [[(0.14, 0.18), (0.38, 0.34)], [(0.14, 0.9), (0.46, 0.79), (0.72, 0.56), (0.9, 0.22)]],
    "ホ": [[(0.1, 0.3), (0.9, 0.3)], [(0.5, 0.06), (0.5, 0.95), (0.38, 0.87)], [(0.28, 0.48), (0.12, 0.8)], [(0.72, 0.48), (0.88, 0.8)]],
    "テ": [[(0.24, 0.12), (0.76, 0.12)], [(0.08, 0.4), (0.92, 0.4)], [(0.52, 0.4), (0.48, 0.68), (0.28, 0.94)]],
    "ル": [[(0.3, 0.14), (0.3, 0.5), (0.24, 0.72), (0.08, 0.92)], [(0.6, 0.1), (0.6, 0.9), (0.8, 0.76), (0.94, 0.54)]]}


def tubes(sheet, words, x, y, wide, high, gap, thick):
    """A row of letters with its upper left corner at x, y."""
    for letter in words:
        for stroke in LETTERS.get(letter, []): sheet.line([(x + a * wide, y + b * high) for a, b in stroke], thick)
        x += (0.6 if letter == " " else 1) * wide + gap
    return sheet


def glow(core, fade=26, strong=1.0, fine=False):
    """White tubes and their halo, which ends before the edge of the part."""
    h, w = core.shape
    halo = sum(gaussian_filter(core, s) * k for s, k in (((2, 0.5), (8, 0.3)) if fine else ((5, 0.5), (15, 0.55), (34, 0.5)))) * strong
    y, x = np.mgrid[0:h, 0:w]
    edge = np.clip(np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y)) / fade, 0, 1)
    core = np.clip(core, 0, 1) * np.clip(edge * 4, 0, 1)
    return Image.fromarray((np.dstack([core, core, core, np.maximum(core, np.clip(halo, 0, 1) * smooth(0, 1, edge))]) * 255).astype(np.uint8))


def row(name, words, high, thick, wide=0.62, gap=0.26):
    """One line of tube letters in the middle of its part."""
    w, h = PLACES[name][2:]
    wide, gap = high * wide, high * gap
    long = sum((0.6 if c == " " else 1) * wide + gap for c in words) - gap
    return glow(tubes(Sheet(name), words, (w - long) / 2, (h - high) / 2, wide, high, gap, thick).done())


def column(name, words, size, thick):
    w, h = PLACES[name][2:]
    sheet = Sheet(name)
    step = (h - 110) / len(words)
    for k, letter in enumerate(words): tubes(sheet, letter, (w - size) / 2, 55 + (k + 0.5) * step - size * 0.58, size, size * 1.16, 0, thick)
    sheet.line([(26, 34), (w - 26, 34)], 6).line([(26, h - 34), (w - 26, h - 34)], 6)
    return glow(sheet.done())


def ramen():
    sheet = tubes(Sheet("ramen"), "ラーメン", 92, 94, 190, 196, 26, 17)
    return glow(sheet.line([(70, 330), (954, 330)], 7).done())


def floor():
    sheet = tubes(Sheet("floor"), "FLOOR", 90, 78, 50, 76, 20, 9)
    return glow(tubes(sheet, "42", 86, 236, 145, 300, 50, 22).done())


def dots(level, size, share=0.62):
    """A picture made of square points, as a hologram shows it."""
    h, w = level.shape
    y, x = np.mgrid[0:h, 0:w]
    edge = size * (1 - share) / 2
    inside = ((x % size) >= edge) & ((x % size) < size - edge) & ((y % size) >= edge) & ((y % size) < size - edge)
    coarse = np.asarray(Image.fromarray(level.astype(np.float32)).resize((w // size, h // size), Image.BOX))
    coarse = np.repeat(np.repeat(coarse, size, 0), size, 1)
    coarse = np.pad(coarse, ((0, h - coarse.shape[0]), (0, w - coarse.shape[1])))
    return gaussian_filter(inside * coarse, 0.6)


def shift(picture, rows):
    """Shifts chosen rows sideways, as (from, to, by). What leaves the part is lost."""
    out = picture.copy()
    for a, b, by in rows:
        out[a:b] = 0
        if by > 0: out[a:b, by:] = picture[a:b, :-by]
        else: out[a:b, :by] = picture[a:b, -by:]
    return out


def word(font):
    body = Sheet("word").text(512, 236, "asoyon", font, 290).done()
    y = np.mgrid[0:512, 0:1024][0]
    solid = body * np.maximum(smooth(252, 248, y), blocks(np.where(body > 0.5, 0.3 + 0.7 * smooth(400, 230, y), 0), 8))
    return glow(shift(solid, [(168, 184, 24), (184, 192, -16), (280, 296, -32)]), strong=0.55)


def globe():
    """A turning globe of points with parallels, a ring and the arc of a flight."""
    v, u = np.mgrid[0:1024, 0:1024] / 512 - 1
    r = np.hypot(u, v) / 0.68
    z = np.sqrt(np.clip(1 - r * r, 0, 1))
    x, y = u / 0.68, v / 0.68
    tilt = 0.4
    lat = np.arcsin(np.clip(y * np.cos(tilt) - z * np.sin(tilt), -1, 1))
    lon = np.arctan2(x, y * np.sin(tilt) + z * np.cos(tilt))
    random = np.random.default_rng(83)
    land = sum(random.normal() * np.cos(lat * a + random.uniform(0, 6)) * np.cos(lon * b + random.uniform(0, 6)) / np.hypot(a, b) for a in range(2, 11) for b in range(2, 11))
    land = smooth(0.3, 0.5, land / land.std())
    inside = smooth(1, 0.985, r)
    core = dots(np.where(r < 1, land * (0.35 + 0.65 * z), 0), 12)
    line = lambda value, step, px: np.clip(1 - np.abs((value / step + 0.5) % 1 - 0.5) * step / np.clip(px, 1e-4, None), 0, 1)
    slope = 0.0052 / np.clip(z, 0.16, 1)
    core = np.maximum(core, inside * line(lat, np.pi / 9, slope) * 0.42 + inside * line(lon, np.pi / 9, slope / np.clip(np.cos(lat), 0.2, 1)) * 0.3)
    core = np.maximum(core, np.exp(-((r - 1) / 0.006) ** 2) * 0.9)
    ring = np.hypot(u * np.cos(0.32) + v * np.sin(0.32), (v * np.cos(0.32) - u * np.sin(0.32)) * 4.2)
    front = (v * np.cos(0.32) - u * np.sin(0.32) > 0) | (r > 1)
    core = np.maximum(core, front * (np.exp(-((ring - 0.9) / 0.006) ** 2) * 0.9 + np.exp(-((ring - 0.84) / 0.004) ** 2) * 0.4))
    return glow(core, 40, fine=True)


def koi():
    """A carp seen from above, bent in a turn, in ordered dither."""
    h = 1024
    v, u = np.mgrid[0:h, 0:h].astype(float)
    t = np.linspace(0, 1, 260)
    sx, sy = 300 + 470 * t + 40 * np.sin(t * 5), 250 + 560 * t ** 1.1 + 105 * np.sin(t * 5.4)
    half = np.interp(t, [0, 0.05, 0.16, 0.34, 0.6, 0.84, 1], [18, 58, 92, 104, 72, 30, 16])
    body, along, side = np.zeros((h, h)), np.zeros((h, h)), np.zeros((h, h))
    nx, ny = np.gradient(sx), np.gradient(sy)
    long = np.hypot(nx, ny)
    best = np.full((h, h), 9.0)
    for k in range(len(t)):
        dx, dy = u - sx[k], v - sy[k]
        away = np.hypot(dx, dy) / half[k]
        near = away < best
        best[near], along[near] = away[near], t[k]
        side[near] = ((dx * -ny[k] + dy * nx[k]) / long[k] / half[k])[near]
    body = best < 1
    fins = Image.new("L", (h, h), 0)
    pen = ImageDraw.Draw(fins)

    def fin(k, turn, reach, spread, strong):
        heading = np.arctan2(ny[k], nx[k]) + turn
        root = np.array([sx[k], sy[k]]) + np.array([np.cos(heading), np.sin(heading)]) * half[k] * 0.55
        rim = [root + reach * (1 + 0.1 * np.cos(a * 9)) * np.cos(a / spread * 1.1) * np.array([np.cos(heading + a), np.sin(heading + a)]) for a in np.linspace(-spread, spread, 40)]
        pen.polygon([tuple(root)] + [tuple(p) for p in rim], fill=strong)
        for p in rim[3:-3:4]: pen.line([tuple(root), tuple(p)], fill=min(strong + 90, 255), width=5)

    fin(74, 1.0, 215, 0.62, 95)
    fin(74, -1.0, 215, 0.62, 95)
    fin(158, 0.8, 110, 0.5, 80)
    fin(158, -0.8, 110, 0.5, 80)
    fin(252, 0.34, 250, 0.42, 110)
    fin(252, -0.34, 220, 0.42, 110)
    fins = np.asarray(fins) / 255
    scale = np.abs(np.sin(along * 62 + (np.round(side * 4) % 2) * 1.57)) * np.abs(np.cos(side * 4 * np.pi))
    spots = smooth(0.1, 0.5, noise((h, h), 42, 88) - 0.1)
    shade = (0.3 + 0.35 * np.sqrt(np.clip(1 - best ** 2, 0, 1)) + 0.4 * spots) * (0.72 + 0.28 * scale)
    level = np.where(body, shade, fins)
    level = np.where(body & (np.abs(side) < 0.05) & (along > 0.14) & (along < 0.9), 1, level)
    core = blocks(level, 6) * dots(np.ones((h, h)), 6, 0.72)
    core = np.maximum(core, np.exp(-((best - 1) / 0.025) ** 2) * (along > 0.01) * 0.85)
    for s in (-1, 1):
        a, b = sx[17] - ny[17] / long[17] * s * 48, sy[17] + nx[17] / long[17] * s * 48
        eye = np.hypot(u - a, v - b)
        core = np.where(eye < 17, 0, np.maximum(core, np.exp(-((eye - 17) / 2.5) ** 2)))
        core = np.maximum(core, smooth(8, 6, eye))
    whisker = Sheet("koi")
    head = np.arctan2(-ny[0], -nx[0])
    for s in (-1, 1): whisker.line([(sx[0] + np.cos(head + s * (0.55 + q * 0.5)) * (12 + 85 * q), sy[0] + np.sin(head + s * (0.55 + q * 0.5)) * (12 + 85 * q)) for q in np.linspace(0, 1, 20)], 4)
    return glow(np.maximum(core, whisker.done()), 40, fine=True)


def dial():
    """Rings with marks, for the lamp above the table or a hatch."""
    v, u = np.mgrid[0:768, 0:768] - 383.5
    r, turn = np.hypot(u, v), (np.degrees(np.arctan2(u, -v)) + 360) % 360
    ring = lambda at, wide: smooth(wide / 2 + 1, wide / 2 - 1, np.abs(r - at))
    core = ring(330, 3) * 0.7 + ring(300, 14) * ((turn % 6) < 1.4) + ring(262, 22) * (turn < 212) + ring(262, 3) * 0.45
    core += ring(222, 8) * ((turn + 20) % 90 < 62) * 0.8 + ring(150, 2) * 0.6 + ring(186, 24) * blocks(np.where((turn > 212), 0.4, 0.0), 6)
    core += (np.abs(u) < 1.5) * (r > 60) * (r < 130) * 0.6 + (np.abs(v) < 1.5) * (r > 60) * (r < 130) * 0.6
    return glow(np.clip(core, 0, 1), 34, fine=True)


def play(font):
    sheet = Sheet("play")
    sheet.pen.polygon([(x * S, y * S) for x, y in ((190, 110), (190, 330), (370, 220))], fill=255)
    core = sheet.done()
    y = np.mgrid[0:512, 0:512][0]
    core = np.maximum(core * (y < 220), blocks(np.where(core > 0.5, smooth(350, 200, y), 0), 10))
    return glow(np.maximum(core, Sheet("play").text(256, 410, "press play", font, 64).done()), 30, 0.7)


# The outline of the person in the picture, from the end of the scarf over the hair to the fur.
def picture(source):
    """The framed picture, without the dark strip on its left edge."""
    photo = Image.open(source).convert("RGB")
    return opaque(np.asarray(photo.crop((8, 0, *photo.size)).resize(PLACES["picture"][2:], Image.BICUBIC)).astype(float))


def paint(source, font):
    atlas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    parts = {"picture": lambda: picture(source), "metal": metal, "concrete": concrete, "door": lambda: door(font), "grille": grille, "fan": fan,
             "cables": cables, "hazard": hazard, "mesh": mesh, "patch": lambda: patch(font), "meters": lambda: meters(font),
             "ramen": ramen, "noodles": lambda: row("noodles", "NOODLES", 140, 14), "open": lambda: row("open", "OPEN LATE", 118, 12), "cinema": lambda: row("cinema", "CINEMA", 140, 14, 0.7, 0.34),
             "hotel": lambda: column("hotel", "ホテル", 150, 15), "bar": lambda: column("bar", "BAR", 118, 15), "floor": floor, "word": lambda: word(font),
             "globe": globe, "koi": koi, "dial": dial, "play": lambda: play(font)}
    for part, (x, y, w, h) in PLACES.items():
        image = parts[part]()
        assert image.size == (w, h), part
        atlas.paste(image, (x, y))
    return atlas


if __name__ == "__main__":
    paint(*sys.argv[2:4]).save(sys.argv[1])
