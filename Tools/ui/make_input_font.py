# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Cuts the Latin letters out of IBM Plex Sans Medium for the link fields, which need a .ttf and not a TextMeshPro atlas.

python make_input_font.py <IBMPlexSans-Medium.ttf> <asoyon Sans Input.ttf>     (needs fonttools)
"Plex" is a reserved font name of its licence, so the subset gets another family name.
"""
import sys

from fontTools import subset, ttLib

FAMILY = "asoyon Sans Input"

source, target = sys.argv[1:]
font = ttLib.TTFont(source)
options = subset.Options(layout_features=[], hinting=True, name_IDs=[0, 1, 2, 3, 4, 5, 6, 13, 14], notdef_outline=True)
cutter = subset.Subsetter(options)
cutter.populate(unicodes=[*range(0x20, 0x7F), *range(0xA0, 0x180)])
cutter.subset(font)
names = {1: FAMILY, 2: "Regular", 3: FAMILY + " 1.0", 4: FAMILY, 6: FAMILY.replace(" ", "")}
for record in list(font["name"].names):
    if record.nameID in names:
        record.string = names[record.nameID]
font.save(target)
