# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Draws the pictures the screen shows without a video: the logo, with a sign beside it that tells the state.

python draw_states.py     (needs pillow)
The gray ones go into Tools/ui/icons/states and the package, the pink ones into the demo room.
"""
import re
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
PACKAGE = ROOT / "Packages/io.github.y0f.asoyon"
CELL = 8
GRID = (160, 90)
LOGO = (57, 21)
SIGN = (94, 13)
EYES = (10, 25)
EYES_TOP = 17

GRAY = {"ground": "#111111", "light": "#f2f2f2", "shade": "#a0a0a0", "warn": "#ffc27a"}
PINK = {"ground": "#17101d", "light": "#ff9fca", "shade": "#ff74b0", "warn": "#ffc27a"}

OPEN = """
.#####.
#######
#oo####
#oo####
#oo####
#######
#######
#######
#######
.#####."""
HAPPY = """
.......
.......
.......
..###..
.#####.
##...##
##...##"""
CROSSED = """
.......
.......
##...##
###.###
.#####.
..###..
.#####.
###.###
##...##"""

DOTS = """
...................
...................
...................
...................
...................
...................
.###....###....###.
#####..#####..#####
#####..#####..#####
#####..#####..#####
.###....###....###."""
CLOCK = """
.....#######.....
...###########...
..#####...#####..
.###.........###.
.##....##.....##.
###....##.....###
##.....##......##
##.....##......##
##.....##......##
##.....######..##
##.....######..##
###...........###
.##...........##.
.###.........###.
..#####...#####..
...###########...
.....#######....."""
NOTE = """
.....############
.....############
.....############
.....############
.....###......###
.....###......###
.....###......###
.....###......###
.....###......###
.....###......###
.....###......###
..######...######
.#######..#######
########.########
########.########
.######...######.
..####.....####.."""
BLOCKED = """
.....#######.....
...###########...
..#####...#####..
.#####.......###.
.######.......##.
###.####......###
##...####......##
##....####.....##
##.....####....##
##......####...##
##.......####..##
###.......####.##
.##........#####.
.###........####.
..#####...#####..
...###########...
.....#######....."""
CROSS = """
.................
..##.........##..
.####.......####.
.#####.....#####.
..#####...#####..
...#####.#####...
....#########....
.....#######.....
......#####......
.....#######.....
....#########....
...#####.#####...
..#####...#####..
.#####.....#####.
.####.......####.
..##.........##.."""

# Eyes, how far they look towards the sign, sign and its colour.
STATES = {
    "Standby": (OPEN, 0, "", "light"),
    "Loading": (OPEN, 2, DOTS, "light"),
    "Rate Limited": (OPEN, 2, CLOCK, "light"),
    "Audio Only": (HAPPY, 0, NOTE, "light"),
    "Blocked": (OPEN, 2, BLOCKED, "warn"),
    "Error": (CROSSED, 0, CROSS, "warn"),
}


def logo():
    """The cells of the logo without its eyes."""
    svg = (ROOT / ".github/logo.svg").read_text(encoding="utf-8")
    light, eyes, _, shade = (
        {(x, int(y)) for left, y, width in re.findall(r"M(\d+) (\d+)h(\d+)v1", path) for x in range(int(left), int(left) + int(width))}
        for path in re.findall(r' d="([^"]+)"', svg))
    body = {**dict.fromkeys(light, "light"), **dict.fromkeys(shade, "shade")}
    # The dither repeats every 4 cells, so it goes on behind the eyes.
    return body | {(x, y): body[x - 8, y] for x in range(10, 32) for y in range(17, 27) if (x, y) not in body}


def draw(state, colours):
    eyes, look, sign, tone = STATES[state]
    image = Image.new("RGB", GRID, colours["ground"])

    def stamp(art, left, top, colour):
        for y, row in enumerate(art.strip().split("\n")):
            for x, cell in enumerate(row):
                if cell != ".":
                    image.putpixel((left + x, top + y), (255, 255, 255) if cell == "o" else colour)

    def rgb(name):
        return tuple(bytes.fromhex(colours[name][1:]))

    for (x, y), name in logo().items():
        image.putpixel((LOGO[0] + x, LOGO[1] + y), rgb(name))
    for eye in EYES:
        stamp(eyes, LOGO[0] + eye + look, LOGO[1] + EYES_TOP - look, rgb("ground"))
    stamp(sign, *SIGN, rgb(tone))
    return image.resize((GRID[0] * CELL, GRID[1] * CELL), Image.NEAREST)


if __name__ == "__main__":
    for state in STATES:
        name = f"asoyon {state}.png"
        for folder in (ROOT / "Tools/ui/icons/states", PACKAGE / "Runtime/Textures"):
            draw(state, GRAY).save(folder / name, optimize=True)
        draw(state, PINK).save(PACKAGE / "Samples/Demo/States" / name, optimize=True)
