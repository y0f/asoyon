# asoyon by y0f (jonathan)
"""Paints the far view of the demo room: sky, moon, clouds and the skyline across the bay.

python paint_view.py <Far View.png> [scale]     (needs numpy, scipy and pillow)
200 degrees wide and from 5 degrees below the horizon to 45 above it, 40.96 pixels per degree. Night.shader reads it by direction.
"""
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, gaussian_filter1d, map_coordinates

WIDE, HIGH = 8192, 2048
LEFT, BOTTOM, SPAN, RISE = -100.0, -5.0, 200.0, 50.0
MOON = (14.0, 9.2, 4.6)
SHORE = -4.3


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
        warm = ramp(self.el, [(-5, 0xCC6099), (0, 0xBE5294), (4, 0x9E3F8B), (9, 0x76307E), (16, 0x4D2167), (25, 0x311850), (36, 0x1D1038), (45, 0x140B2A)])
        cool = ramp(self.el, [(-5, 0x7A56AC), (0, 0x68489E), (4, 0x50398C), (9, 0x3B2D78), (16, 0x291F5C), (25, 0x1B1542), (36, 0x130D30), (45, 0x0E0924)])
        self.pixels = mix(cool[:, None, :] * np.ones((1, self.w, 1), np.float32), warm[:, None, :], near)
        wash = self.noise(26, 3, 0.35, 3) - 0.5
        self.pixels *= 1 + 0.22 * wash[..., None]

    def stars(self):
        glow = np.zeros((self.h, self.w), np.float32)
        for _ in range(420):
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
        self.pixels += (np.exp(-np.maximum(away - r, 0) / 3.0) * 0.24)[..., None] * rgb(0xFFA0B8) + (np.exp(-np.maximum(away - r, 0) / 12) * 0.14)[..., None] * rgb(0xFF6F9C)
        inside = smooth(r + 0.06, r - 0.06, away)
        seas = smooth(0.47, 0.6, self.noise(3.4, 12, 0.9, 3))
        face = ramp(self.el, [(e - r, 0xFF9CC6), (e - r * 0.2, 0xFFC6DA), (e + r, 0xFFF0E8)])[:, None, :] * np.ones((1, self.w, 1), np.float32)
        face = mix(face, face * rgb(0xF3B6D4), seas * 0.55)
        # A brighter edge on the upper left, as painted.
        edge = smooth(r * 0.72, r, away) * smooth(-0.2, 0.9, ((self.E - e) - (self.A - a) * 0.6) / r)
        face = mix(face, rgb(0xFFFBF4), edge * 0.6)
        self.pixels = mix(self.pixels, face, inside)

    def cloud(self, seed, a, e, wide, tall, dark, lit, rim, veil):
        """One bank of cumulus, painted puff over puff from the back to the front: a crisp lit top on each, and a foot that melts into the haze."""
        random = np.random.default_rng(seed)
        side = np.clip((MOON[0] - a) / 25, -1, 1)
        light = np.array([side * 0.75, 0.75]) / np.hypot(side * 0.75, 0.75)
        puffs = []

        def grow(x, y, r, depth):
            puffs.append((r + (y - e) * 0.12, x, y, r))
            if depth == 0: return
            for _ in range(5):
                angle = random.uniform(0.02, 0.98) * np.pi
                small = r * random.uniform(0.34, 0.6)
                grow(x + np.cos(angle) * r * 0.86, y + np.sin(angle) * r * 0.72, small, depth - 1)

        for i in range(17):
            t = (i + random.uniform(0.1, 0.9)) / 8.5 - 1
            hill = (1 - abs(t) ** 1.6) * tall
            grow(a + t * wide / 2, e + hill * random.uniform(0.1, 0.6), tall * random.uniform(0.2, 0.34) * (1.1 - 0.5 * abs(t)), 2)
        puffs = [p for p in puffs if p[3] * self.ppd > 4]
        puffs.sort(reverse=True)
        bend = self.bend
        for _, cx, cy, r in puffs:
            x0, x1 = int((cx - r * 1.15 - LEFT) * self.ppd), int((cx + r * 1.15 - LEFT) * self.ppd) + 1
            y0, y1 = int((BOTTOM + RISE - cy - r * 1.15) * self.ppd), int((BOTTOM + RISE - cy + r * 1.15) * self.ppd) + 1
            x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, self.w), min(y1, self.h)
            if x1 - x0 < 2 or y1 - y0 < 2: continue
            u, v = (self.A[y0:y1, x0:x1] - cx) / r, (self.E[y0:y1, x0:x1] - cy) / r
            away = np.hypot(u, v) + bend[y0:y1, x0:x1] * 0.22
            facing = u * light[0] + v * light[1]
            up = smooth(-0.1, 1.1, (self.E[y0:y1, x0:x1] - e) / tall)
            colour = mix(np.ones(u.shape + (3,), np.float32) * rgb(dark), rgb(lit), (0.3 + 0.7 * smooth(0.1, 0.45, facing)) * (0.1 + 0.9 * up))
            colour = mix(colour, rgb(rim), smooth(0.6, 0.9, facing) * smooth(0.78, 0.96, away) * up * 0.8)
            fog = 0.035 / r
            cover = smooth(1, 1 - max(fog, 0.05), away) * smooth(-0.85, 0.15, facing) * smooth(e - tall * 0.1, e + tall * 0.42, self.E[y0:y1, x0:x1]) * veil
            self.pixels[y0:y1, x0:x1] = mix(self.pixels[y0:y1, x0:x1], colour, cover)

    def clouds(self):
        self.bend = self.noise(1.6, 9, 1, 3) - 0.5
        far = [(1, -72, 6, 44, 6), (2, -38, 5, 36, 7.5), (3, 38, 4.5, 34, 8), (4, 74, 6, 46, 9), (5, 5, 3.5, 26, 3.6)]
        for seed, a, e, wide, tall in far:
            self.cloud(seed, a, e, wide, tall, 0x552A78, 0x8C3F90, 0xDD83B8, 0.8)
        high = [(11, -55, 17, 40, 8), (12, 44, 19, 38, 10), (13, 88, 15, 30, 7), (14, -14, 24, 22, 3.6)]
        for seed, a, e, wide, tall in high:
            self.cloud(seed, a, e, wide, tall, 0x35205E, 0x643383, 0xC76CB0, 0.85)
        # Long thin veils across the moon.
        for e, a, wide, thick, strong in [(13.6, 26, 18, 0.3, 0.4), (15.5, -22, 24, 0.4, 0.35), (21, 22, 28, 0.5, 0.25)]:
            wave = (self.noise(9, int(e * 10), 1, 3)[0] - 0.5) * 1.2
            t = (self.A - a) / (wide / 2)
            body = np.exp(-((self.E - e - wave[None, :]) / (thick * np.sqrt(np.maximum(1 - t * t, 1e-4)))) ** 2) * (np.abs(t) < 1)
            self.pixels = mix(self.pixels, rgb(0x9C4694), smooth(0.05, 0.95, body.astype(np.float32)) * strong)

    def hills(self):
        for seed, base, tall, colour in [(31, -4.3, 7.2, 0xA94C9E), (32, -4.3, 5.2, 0x8E4096)]:
            line = np.zeros(self.w, np.float32)
            random = np.random.default_rng(seed)
            for o in range(5):
                size = 34 / 2 ** o
                grid = random.random(int(SPAN / size) + 4)
                line += np.interp((self.az - LEFT) / size, np.arange(len(grid)), grid).astype(np.float32) * 0.52 ** o
            line = line / 1.95
            fade = 0.25 + 0.75 * smooth(10, 50, np.abs(self.az - 8))
            top = base + tall * line * fade
            body = smooth(-0.04, 0.04, top[None, :] - self.E)
            tone = mix(np.ones((self.h, self.w, 3), np.float32) * rgb(colour), self.pixels, 0.35)
            haze = smooth(4, -4.3, self.E) * 0.75
            self.pixels = mix(self.pixels, mix(tone, self.horizon(), haze), body)

    def horizon(self):
        near = np.exp(-((self.az - MOON[0]) / 40) ** 2)[None, :, None]
        return rgb(0x6A4C9C) * (1 - near) + rgb(0xC85C9A) * near

    # The skyline: three rows, each darker and crisper than the one behind it.
    def skyline(self):
        self.lights = np.zeros((self.h, self.w, 3), np.float32)
        rows = [(41, 0xB658A8, 0.30, 2.4, 4.6, 0.55), (42, 0x84409A, 0.42, 1.7, 4.4, 0.75), (43, 0x4E2A78, 0.55, 1.1, 3.6, 1.0)]
        for seed, tone, width, low, tall, clear in rows:
            random = np.random.default_rng(seed)
            a = -99.0
            while a < 99:
                wide = width * random.choice([0.6, 1, 1.4, 2.1], p=[0.25, 0.4, 0.25, 0.1])
                crowd = 0.35 + 0.65 * np.exp(-((a + 16) / 15) ** 2) + 0.55 * np.exp(-((a - 38) / 13) ** 2) + 0.4 * np.exp(-((a + 62) / 14) ** 2)
                crowd *= 1 - 0.55 * np.exp(-((a - MOON[0]) / 5) ** 2)
                high = low * random.uniform(0.35, 0.8) + tall * crowd * random.random() ** 1.6
                self.tower(random, a, a + wide, SHORE + high, tone, clear)
                a += wide * random.uniform(0.75, 1.25)
        random = np.random.default_rng(44)
        for kind, a, top in [("needle", -13.5, 6.6), ("steps", -21.5, 4.3), ("twins", 31.5, 5.0), ("blade", 40.5, 5.8), ("needle", -58, 4.6), ("steps", 66, 4.2), ("blade", -36, 3.6)]:
            self.landmark(random, kind, a, top)

    def box(self, a0, a1, top, bottom=SHORE - 0.2):
        x0, x1 = int(round((a0 - LEFT) * self.ppd)), int(round((a1 - LEFT) * self.ppd))
        y0, y1 = int(round((BOTTOM + RISE - top) * self.ppd)), int(round((BOTTOM + RISE - bottom) * self.ppd))
        return max(x0, 0), max(min(x1, self.w), 0), max(y0, 0), min(y1, self.h)

    def tower(self, random, a0, a1, top, tone, clear, bottom=SHORE - 0.2, windows=True, crown=None):
        x0, x1, y0, y1 = self.box(a0, a1, top, bottom)
        if x1 - x0 < 2 or y1 - y0 < 2: return
        E = self.E[y0:y1, x0:x1]
        base = rgb(tone) * random.uniform(0.9, 1.1)
        haze = np.clip(smooth(top + 1.5, SHORE, E) * (1.05 - 0.45 * clear) + (1 - clear) * 0.35, 0, 1)
        body = mix(np.ones(E.shape + (3,), np.float32) * base, self.horizon()[:, x0:x1], haze)
        # The side towards the moon catches the light.
        moonward = MOON[0] > (a0 + a1) / 2
        turn = max(int((x1 - x0) * random.uniform(0.22, 0.4)), 1)
        lit = body[:, -turn:] if moonward else body[:, :turn]
        lit += (rgb(0xFF9CCB) - lit) * 0.24 * clear
        line = max(int(0.028 * self.ppd), 1)
        edge = body[:, -line:] if moonward else body[:, :line]
        edge += (rgb(0xFFC4DF) - edge) * 0.6 * clear
        body[:line] += (rgb(0xFFC4DF) - body[:line]) * 0.45 * clear
        self.pixels[y0:y1, x0:x1] = body
        if windows:
            step_x, step_y = 0.105, 0.125
            colours = [rgb(0xFFD9B8), rgb(0xFF9AC8), rgb(0xFFE9F2), rgb(0x8FE6F5), rgb(0xFF6FB4)]
            own = colours[random.choice(5, p=[0.34, 0.26, 0.2, 0.1, 0.1])]
            columns, lines = int((a1 - a0) / step_x), int((top - bottom - 0.25) / step_y)
            share = random.uniform(0.12, 0.5)
            ww, wh = max(int(0.055 * self.ppd), 1), max(int(0.06 * self.ppd), 1)
            for i in range(columns):
                for j in range(lines):
                    if random.random() > share: continue
                    x = x0 + int((i + 0.3) * step_x * self.ppd)
                    y = y0 + int((j * step_y + 0.12) * self.ppd)
                    if x + ww >= x1 or y + wh >= y1: continue
                    fade = (0.35 + 0.65 * clear) * random.uniform(0.45, 1) * (1 - 0.55 * haze[min(y - y0, haze.shape[0] - 1), 0])
                    patch = self.pixels[y:y + wh, x:x + ww]
                    patch += (own - patch) * fade
        if crown is not None:
            thick = max(int(0.07 * self.ppd), 1)
            self.pixels[y0:y0 + thick, x0:x1] = crown
            self.lights[y0:y0 + thick, x0:x1] = crown
        elif random.random() < 0.22 * clear and a1 - a0 > 0.3:
            colour = [rgb(0xFF5FB0), rgb(0x79E4F7), rgb(0xFFB3D6)][random.integers(3)]
            thick = max(int(0.05 * self.ppd), 1)
            self.pixels[y0 + thick:y0 + 2 * thick, x0:x1] = colour
            self.lights[y0 + thick:y0 + 2 * thick, x0:x1] = colour * 0.7

    def landmark(self, random, kind, a, top):
        dark = 0x43246E
        if kind == "needle":
            self.tower(random, a - 0.13, a + 0.13, top - 1.6, dark, 1, windows=False)
            self.tower(random, a - 0.035, a + 0.035, top, dark, 1, windows=False)
            for e, r in [(top - 2.0, 0.62), (top - 2.35, 0.46), (top - 5.2, 0.34)]:
                self.tower(random, a - r, a + r, e + 0.14, dark, 1, e - 0.1, False, rgb(0xFF8FC6))
        elif kind == "steps":
            for i, r in enumerate([1.25, 0.95, 0.65, 0.35]):
                self.tower(random, a - r, a + r, SHORE + (top - SHORE) * (0.52 + 0.16 * i), dark, 1, crown=rgb(0xFFC68F) if i > 1 else None)
        elif kind == "twins":
            for side in (-1, 1): self.tower(random, a + side * 0.62 - 0.36, a + side * 0.62 + 0.36, top - (side > 0) * 0.7, dark, 1, crown=rgb(0x7FE8FA))
            self.tower(random, a - 0.4, a + 0.4, top - 2.6, dark, 1, top - 2.85, False, rgb(0xFFB3D6))
        else:
            for i in range(9): self.tower(random, a - 0.5 + i * 0.1, a - 0.38 + i * 0.1, top - (8 - i) * 0.17, dark, 1, windows=i % 2 == 0)

    def shore(self):
        """The lights along the water and the haze over them."""
        random = np.random.default_rng(51)
        glow = np.exp(-((self.E - SHORE) / 1.0) ** 2)[..., None] * (0.35 + 0.3 * np.exp(-((self.A - MOON[0]) / 45) ** 2))[..., None]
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
    for step in (picture.sky, picture.stars, picture.moon, picture.clouds, picture.hills, picture.skyline, picture.shore, picture.grain): step()
    image = Image.fromarray((np.clip(picture.pixels, 0, 1) * 255 + 0.5).astype(np.uint8))
    return image.resize((WIDE, HIGH), Image.LANCZOS)


if __name__ == "__main__":
    paint(int(sys.argv[2]) if len(sys.argv) > 2 else 1).save(sys.argv[1])
