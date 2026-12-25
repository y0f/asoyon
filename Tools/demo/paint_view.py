# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Paints the far view of the demo room: a low sky of clouds lit by the city, a veiled moon and the skyline across the bay.

python paint_view.py <Far View.png> [scale]     (needs numpy, scipy and pillow)
200 degrees wide and from 5 degrees below the horizon to 45 above it, 40.96 pixels per degree. Night.shader reads it by direction.
"""
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, map_coordinates

from paint_parts import LETTERS

WIDE, HIGH = 8192, 2048
LEFT, BOTTOM, SPAN, RISE = -100.0, -5.0, 200.0, 50.0
MOON = (14.0, 9.2, 4.6)
SHORE = -4.3
HAZE = 0x35316A, 0x8C3A78  # away from the moon and towards it; City.cginc has the same colours


def rgb(value):
    return np.array([value >> 16 & 255, value >> 8 & 255, value & 255], np.float32) / 255


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (b - a) * (t[..., None] if isinstance(t, np.ndarray) and t.ndim == 2 else t)


def ramp(x, stops):
    """Colours between stops of (position, 0xrrggbb)."""
    at = [s[0] for s in stops]
    return np.stack([np.interp(x, at, [rgb(s[1])[c] for s in stops]) for c in range(3)], -1).astype(np.float32)


class Picture:
    def __init__(self, scale):
        self.w, self.h = WIDE * scale, HIGH * scale
        self.ppd = self.w / SPAN
        self.az = LEFT + (np.arange(self.w, dtype=np.float32) + 0.5) / self.ppd
        self.el = BOTTOM + RISE - (np.arange(self.h, dtype=np.float32) + 0.5) / self.ppd
        self.A, self.E = np.meshgrid(self.az, self.el)
        self.random = np.random.default_rng(20)
        self.pixels = None

    def noise(self, size, seed, squash=1.0, octaves=4):
        """Soft noise from 0 to 1. The size is that of the largest shapes in degrees."""
        random = np.random.default_rng(seed)
        total, weight = np.zeros((self.h, self.w), np.float32), 0
        for o in range(octaves):
            step = size / 2 ** o
            grid = random.random((int(RISE / (step * squash)) + 5, int(SPAN / step) + 5)).astype(np.float32)
            y = (self.E - BOTTOM) / (step * squash) + 1
            x = (self.A - LEFT) / step + 1
            total += map_coordinates(grid, [y, x], order=2, mode="nearest") * 0.5 ** o
            weight += 0.5 ** o
        return total / weight

    def sky(self):
        near = np.exp(-((self.A - MOON[0]) / 34) ** 2)
        warm = ramp(self.el, [(-5, 0x8C3A78), (0, 0x84386F), (5, 0x6E2F68), (11, 0x4F255B), (18, 0x351B49), (27, 0x211336), (36, 0x150D26), (45, 0x0D081A)])
        cool = ramp(self.el, [(-5, 0x35316A), (0, 0x322E66), (5, 0x2A285B), (11, 0x20204C), (18, 0x18183C), (27, 0x10102C), (36, 0x0B0B20), (45, 0x080716)])
        self.pixels = mix(cool[:, None, :] * np.ones((1, self.w, 1), np.float32), warm[:, None, :], near)
        wash = self.noise(26, 3, 0.35, 3) - 0.5
        self.pixels *= 1 + 0.22 * wash[..., None]

    def stars(self):
        glow = np.zeros((self.h, self.w), np.float32)
        for _ in range(150):
            a, e = self.random.uniform(-98, 98), 12 + 33 * self.random.random() ** 0.8
            size = self.random.choice([0.035, 0.05, 0.075], p=[0.6, 0.32, 0.08])
            x, y, r = int((a - LEFT) * self.ppd), int((BOTTOM + RISE - e) * self.ppd), size * self.ppd
            reach = int(r * 3) + 2
            yy, xx = np.mgrid[-reach:reach + 1, -reach:reach + 1]
            if y - reach < 0 or x - reach < 0 or x + reach >= self.w: continue
            dot = np.exp(-(xx ** 2 + yy ** 2) / (r * r)) * self.random.uniform(0.35, 1) * smooth(12, 22, np.float32(e))
            glow[y - reach:y + reach + 1, x - reach:x + reach + 1] += dot
        self.pixels += glow[..., None] * rgb(0xFFE3F4) * 0.8

    def moon(self):
        a, e, r = MOON
        away = np.hypot(self.A - a, self.E - e)
        self.pixels += (np.exp(-np.maximum(away - r, 0) / 2.6) * 0.20)[..., None] * rgb(0xFFA0B8) + (np.exp(-np.maximum(away - r, 0) / 11) * 0.09)[..., None] * rgb(0xFF6F9C)
        inside = smooth(r + 0.06, r - 0.06, away)
        seas = smooth(0.47, 0.6, self.noise(3.4, 12, 0.9, 3))
        face = ramp(self.el, [(e - r, 0xC04A86), (e - r * 0.2, 0xEE8FAE), (e + r, 0xFFD9CC)])[:, None, :] * np.ones((1, self.w, 1), np.float32)
        face = mix(face, face * rgb(0xF3B6D4), seas * 0.55)
        # A brighter edge on the upper left.
        edge = smooth(r * 0.72, r, away) * smooth(-0.2, 0.9, ((self.E - e) - (self.A - a) * 0.6) / r)
        face = mix(face, rgb(0xFFEFE2), edge * 0.5)
        self.pixels = mix(self.pixels, face, inside)

    def clouds(self):
        """Rain clouds in long torn sheets, lit from below by the city and open around the moon."""
        for seed, size, squash, low, high, strong in [(9, 34, 0.24, 0.47, 0.66, 0.85), (10, 19, 0.20, 0.50, 0.64, 0.75), (11, 11, 0.16, 0.54, 0.68, 0.6)]:
            sheet = self.noise(size, seed, squash, 6)
            gap = 1 - 0.55 * np.exp(-(((self.A - MOON[0]) / 9) ** 2 + ((self.E - MOON[1] - 1) / 5) ** 2))
            cover = smooth(low, high, sheet) * smooth(3, 12, self.E) * strong * gap
            # The underside is where the sheet grows thicker upwards.
            under = np.clip(np.gradient(gaussian_filter(sheet, 0.12 * self.ppd), axis=0) * -self.ppd * size * squash * 0.55, 0, 1)
            height = smooth(34, 4, self.E)
            glow = self.horizon() * (0.30 + 0.75 * height)[..., None]
            tone = mix(rgb(0x0D0A1C) * np.ones_like(self.pixels) + self.horizon() * 0.14, glow, (under * (0.25 + 0.75 * height)))
            self.pixels = mix(self.pixels, tone, cover)

    def horizon(self):
        near = np.exp(-((self.az - MOON[0]) / 40) ** 2)[None, :, None]
        return rgb(HAZE[0]) * (1 - near) + rgb(HAZE[1]) * near

    def fog(self, seed, top, strong):
        """A bank of haze between two rows of houses, thicker in some places."""
        drift = self.noise(22, seed, 0.16, 3)
        cover = smooth(top, SHORE, self.E + (drift - 0.5) * 7) * strong
        self.pixels = mix(self.pixels, self.horizon() * (0.75 + 0.5 * drift[..., None]), np.clip(cover, 0, 1))

    # Five rows, each darker and crisper than the one behind it, with haze between them. The far ones are the tall ones.
    def skyline(self):
        self.lights = np.zeros((self.h, self.w, 3), np.float32)
        rows = [(41, 0x5E3A78, 3.6, 5.0, 17, 0.12, 0.45), (42, 0x49306C, 2.7, 3.6, 13, 0.28, 0.5), (43, 0x34245A, 1.9, 2.6, 9, 0.5, 0.5), (44, 0x221A44, 1.35, 1.7, 5.6, 0.75, 0.42), (45, 0x130F2B, 1.0, 0.9, 3.0, 1.0, 0)]
        for seed, tone, width, low, tall, clear, fog in rows:
            random = np.random.default_rng(seed)
            # The quarters: where a row stands high and where it leaves a gap.
            peaks = [(random.uniform(-95, 95), random.uniform(5, 13), random.uniform(0.5, 1)) for _ in range(7)]
            a = -100.5
            while a < 100:
                wide = width * random.uniform(0.45, 1.7)
                crowd = 0.18 + sum(k * np.exp(-((a - at) / size) ** 2) for at, size, k in peaks)
                crowd *= 1 - 0.75 * np.exp(-((a - MOON[0]) / 7) ** 2)
                high = low * random.uniform(0.4, 1) + tall * min(crowd, 1.15) * random.uniform(0.25, 1) ** 1.5
                self.tower(random, a, a + wide, SHORE + high, tone, clear)
                a += wide * random.uniform(0.8, 1.5 if random.random() < 0.8 else 3)
            if seed == 42: self.giants(0x33225A, 0.42)
            if fog: self.fog(seed + 20, SHORE + 3 + tall * 0.55, fog)
        self.signs()

    def giants(self, tone, clear):
        """The few buildings that give the quarter its outline."""
        random = np.random.default_rng(46)
        for a, top, wide, kind in [(-72, 17, 5.2, "slab"), (-43, 24, 4.4, "spire"), (-20.5, 15.5, 6.4, "gate"), (29, 20, 5.2, "spire"), (46, 16, 7.0, "slab"), (76, 19, 3.6, "spire")]:
            if kind == "gate":
                for side in (-1, 1): self.tower(random, a + side * wide * 0.33 - wide * 0.17, a + side * wide * 0.33 + wide * 0.17, top - (side > 0) * 1.2, tone, clear, roof=False)
                for e in (top - 3.2, top - 8.5): self.tower(random, a - wide * 0.2, a + wide * 0.2, e, tone, clear, e - 0.8, roof=False)
            elif kind == "slab":
                self.tower(random, a - wide / 2, a + wide / 2, top - 4, tone, clear, roof=False)
                self.tower(random, a - wide / 2, a + wide * 0.12, top, tone, clear)
                for e in np.arange(SHORE + 5, top - 4, 3.4): self.stripe(a - wide / 2, a + wide / 2, e, 0.10, rgb(0x5AC8E0) * 0.5)
            else:
                steps = random.integers(3, 6)
                for k in range(steps):
                    part, lean = 1 - 0.76 * k / (steps - 1), random.uniform(-0.1, 0.1) * (k < steps - 1)
                    rise = 0.94 - (0.94 - random.uniform(0.35, 0.6)) * ((steps - 1 - k) / (steps - 1)) ** random.uniform(0.8, 1.3)
                    self.tower(random, a + wide * (lean - part / 2), a + wide * (lean + part / 2), SHORE + (top - SHORE) * rise, tone, clear, roof=False)
                self.tower(random, a - 0.09, a + 0.09, top + 2.6, tone, clear, windows=False, roof=False)
                self.stripe(a - wide * 0.13, a + wide * 0.13, top - 1.6, 0.12, rgb(0xFF5FA8) * 0.7)
                self.stripe(a - 0.07, a + 0.07, top + 2.6, 0.12, rgb(0xFF4B5C))

    def box(self, a0, a1, top, bottom=SHORE - 0.2):
        x0, x1 = int(round((a0 - LEFT) * self.ppd)), int(round((a1 - LEFT) * self.ppd))
        y0, y1 = int(round((BOTTOM + RISE - top) * self.ppd)), int(round((BOTTOM + RISE - bottom) * self.ppd))
        return max(x0, 0), max(min(x1, self.w), 0), max(y0, 0), min(y1, self.h)

    def stripe(self, a0, a1, top, thick, colour):
        x0, x1, y0, y1 = self.box(a0, a1, top, top - thick)
        self.pixels[y0:y1, x0:x1] = colour
        self.lights[y0:y1, x0:x1] = colour

    def tower(self, random, a0, a1, top, tone, clear, bottom=SHORE - 0.2, windows=True, roof=True):
        x0, x1, y0, y1 = self.box(a0, a1, top, bottom)
        if x1 - x0 < 2 or y1 - y0 < 2: return
        horizon = self.horizon()[:, x0:x1]
        body = np.ones((y1 - y0, x1 - x0, 3), np.float32) * rgb(tone) * random.uniform(0.85, 1.12)
        # A narrower side towards the glow, and ledges between groups of floors.
        turn = max(int((x1 - x0) * random.uniform(0.2, 0.42)), 1)
        moonward = MOON[0] > (a0 + a1) / 2
        side = np.s_[:, -turn:] if moonward else np.s_[:, :turn]
        body[side] = mix(body[side], horizon[:, side[1]], 0.16 + 0.1 * clear)
        for _ in range(random.integers(0, 4)):
            y = random.integers(0, y1 - y0)
            body[y:y + max(int(0.05 * self.ppd), 1)] *= 1.3
        body = mix(body, horizon, 0.42 * (1 - clear))
        if windows:
            step_x, step_y = max(int(random.uniform(0.10, 0.17) * self.ppd), 3), max(int(random.uniform(0.13, 0.19) * self.ppd), 3)
            rows, columns = (y1 - y0) // step_y + 1, (x1 - x0) // step_x + 1
            # Light comes in whole floors, in columns of stairs and in single rooms.
            share = random.uniform(0.04, 0.3) * np.clip(random.normal(1, 0.8, (rows, 1)), 0.1, 3) * np.ones((1, columns))
            if random.random() < 0.3: share[:, random.integers(columns)] = 0.9
            on = (random.random((rows, columns)) < share) * random.uniform(0.25, 1, (rows, columns))
            tints = np.array([rgb(c) for c in (0xFFC08A, 0xFF7DB8, 0xBFE9FF, 0x58CFE8)])
            own = tints[random.choice(4, p=[0.42, 0.2, 0.22, 0.16])]
            pane = np.zeros((step_y, step_x))
            pane[step_y // 3:, step_x // 3:] = 1
            grid = np.kron(on, pane)[:y1 - y0, :x1 - x0] * (0.3 + 0.6 * clear)
            grid[:max(int(0.18 * self.ppd), 1)] = 0
            body = mix(body, own, grid.astype(np.float32))
        line = max(int(0.03 * self.ppd), 1)
        body[:line] = mix(body[:line], horizon * 1.3, 0.5)
        self.pixels[y0:y1, x0:x1] = body
        if not roof: return
        kind, middle = random.integers(6), (a0 + a1) / 2
        if kind < 2 and a1 - a0 > 0.8:  # a smaller house for the lifts
            self.tower(random, middle - (a1 - a0) * 0.24, middle + (a1 - a0) * 0.2, top + random.uniform(0.25, 0.7), tone, clear, top - 0.02, False, False)
        elif kind == 2:  # masts with a warning light
            for part in (0.3, 0.42):
                mast = top + random.uniform(0.7, 1.7)
                self.tower(random, a0 + (a1 - a0) * part - 0.03, a0 + (a1 - a0) * part + 0.03, mast, tone, clear, top - 0.02, False, False)
            self.stripe(a0 + (a1 - a0) * 0.42 - 0.05, a0 + (a1 - a0) * 0.42 + 0.05, mast, 0.09, rgb(0xFF4B5C) * (0.4 + 0.6 * clear))

    def signs(self):
        """Tall panels with real words, and screens that are too far to read. Each stands once."""
        ink = lambda value, strong=1.0: rgb(value) * strong
        boards = [(-88, 4.6, "HOTEL", 0xFF4F9E, 0.41), (-63.5, 6.8, "NOODLES", 0x54D8F0, 0.46), (-50, 1.9, "BAR", 0xFFB45A, 0.35), (-31, 7.6, "CINEMA", 0xFF4F9E, 0.54), (-9.5, 2.4, "ROOMS", 0xFFB45A, 0.32),
                  (24.5, 3.0, "LOANS", 0x54D8F0, 0.38), (38.5, 7.4, "ARCADE", 0xFF4F9E, 0.51), (54, 2.2, "BATHS", 0x54D8F0, 0.35), (65, 5.6, "RADIO", 0xDDF23E, 0.41), (89, 3.6, "TEA", 0xFFB45A, 0.41)]
        random = np.random.default_rng(47)
        for a, top, words, tone, size in boards:
            dark, tall = 0x150C26, size * 1.32
            self.tower(random, a - 1.1, a + 1.4, top + 0.5, 0x1B1438, 0.8)
            self.tower(random, a - size * 0.85, a + size * 0.85, top, dark, 1, top - tall * len(words) - size * 0.5, False, False)
            x0, x1, y0, y1 = self.box(a - size * 0.85, a + size * 0.85, top, top - tall * len(words) - size * 0.5)
            text = Image.new("L", ((x1 - x0) * 4, (y1 - y0) * 4), 0)
            pen = ImageDraw.Draw(text)
            for k, letter in enumerate(words):
                x, y, wide, high = (x1 - x0) * 1.12, (size * 0.36 + k * tall) * self.ppd * 4, (x1 - x0) * 1.76, size * self.ppd * 4
                for stroke in LETTERS[letter]: pen.line([(x + p * wide, y + q * high) for p, q in stroke], fill=255, width=max(int(size * self.ppd * 0.5), 2), joint="curve")
            shine = np.asarray(text.resize((x1 - x0, y1 - y0), Image.LANCZOS)) / 255
            self.pixels[y0:y1, x0:x1] = mix(self.pixels[y0:y1, x0:x1], ink(tone) * 0.65 + 0.35, shine.astype(np.float32))
            self.lights[y0:y1, x0:x1] = np.maximum(self.lights[y0:y1, x0:x1], shine[..., None] * ink(tone, 0.9))

    def beams(self):
        """Search lights that fade into the clouds."""
        for a, lean, tone, strong in [(-55, 0.16, 0x6FD9F0, 0.16), (-52, -0.07, 0x6FD9F0, 0.12), (57, -0.22, 0xFF7DB8, 0.15)]:
            rise = self.E - SHORE
            across = (self.A - a - rise * lean) / (0.12 + rise * 0.028)
            self.pixels += (np.exp(-across ** 2) * smooth(38, 4, rise) * smooth(3, 8, rise) * strong)[..., None] * rgb(tone)

    def shore(self):
        """The lights along the water and the haze over them."""
        random = np.random.default_rng(51)
        glow = np.exp(-((self.E - SHORE) / 1.0) ** 2)[..., None] * (0.3 + 0.2 * np.exp(-((self.A - MOON[0]) / 45) ** 2))[..., None]
        self.pixels = self.pixels + (self.horizon() * 1.05 - self.pixels) * np.clip(glow, 0, 1)
        for _ in range(520):
            a, e = random.uniform(-99, 99), SHORE + abs(random.normal(0, 0.16))
            colour = [rgb(0xFFE2C6), rgb(0xFF7DBE), rgb(0x9FEFFB), rgb(0xFFF2F8)][random.choice(4, p=[0.4, 0.3, 0.1, 0.2])]
            x0, x1, y0, y1 = self.box(a, a + random.choice([0.05, 0.09, 0.3], p=[0.6, 0.3, 0.1]), e + 0.05, e)
            self.pixels[y0:y1, x0:x1] = colour
            self.lights[y0:y1, x0:x1] = colour
        halo = sum(np.stack([gaussian_filter(self.lights[..., c], s * self.ppd) for c in range(3)], -1) * k for s, k in [(0.08, 0.7), (0.3, 1.1)])
        self.pixels = 1 - (1 - np.clip(self.pixels, 0, 1)) * (1 - np.clip(halo, 0, 1))
        below = self.E < SHORE - 0.02
        self.pixels[below] = (self.horizon() * np.ones((self.h, 1, 1), np.float32))[below]

    def grain(self):
        """The strokes of a wide brush, hardly visible."""
        strokes = gaussian_filter(np.random.default_rng(61).normal(0, 1, (self.h, self.w)).astype(np.float32), (0.05 * self.ppd, 0.9 * self.ppd))
        self.pixels *= 1 + 0.006 * (strokes / strokes.std())[..., None]


def paint(scale):
    picture = Picture(scale)
    for step in (picture.sky, picture.stars, picture.moon, picture.clouds, picture.beams, picture.skyline, picture.shore, picture.grain): step()
    image = Image.fromarray((np.clip(picture.pixels, 0, 1) * 255 + 0.5).astype(np.uint8))
    return image.resize((WIDE, HIGH), Image.LANCZOS)


if __name__ == "__main__":
    paint(int(sys.argv[2]) if len(sys.argv) > 2 else 1).save(sys.argv[1])
