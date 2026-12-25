# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Packs the pictures of the walk on the website as WebP, after AsoDemoWeb.cs has written them as PNG to Library/Walk.

python pack_walk.py     (needs pillow)
"""
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parent.parent.parent
# None keeps every pixel as it is: the light map holds numbers, not a picture, and lossy WebP halves the colour of sharp edges.
QUALITY = {"atlas": 90, "view": 88, "room": 86, "room-dark": 86, "film": None, "controls": None, "light": None}
# AsoDemoWeb.cs writes these at half their size, and at their own under the second name.
SHARP = {"atlas": None, "view": None, "room": 86, "room-dark": 86, "controls": None}

for name, quality in list(QUALITY.items()) + [(f"{name}-sharp", quality) for name, quality in SHARP.items()]:
    picture = Image.open(REPO / "Library" / "Walk" / f"{name}.png")
    if picture.mode == "RGBA" and picture.getextrema()[3][0] == 255:
        picture = picture.convert("RGB")
    # exact: the alpha of the atlas says what glows, and the colour under it counts.
    target = REPO / "Tools" / "site" / "walk" / f"{name}.webp"
    picture.save(target, lossless=quality is None, quality=quality or 100, method=6, exact=True)
    print(f"{target.name} {picture.width}x{picture.height} {target.stat().st_size} bytes")
