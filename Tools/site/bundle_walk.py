#!/usr/bin/env python3
# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Packs the modules of the walk in walk/src into the one script that the page loads, walk/y0f.js.

Usage: python Tools/site/bundle_walk.py
Run it after a change in walk/src and commit the result: the site is built without it, and a test fails while y0f.js is
older than its sources. Needs Node.js, whose npx fetches the tool that packs. Nothing of that tool is kept here.
"""

import hashlib
import re
import subprocess
import sys
import tempfile
from pathlib import Path

SOURCES = Path(__file__).resolve().parent / "walk" / "src"
BUNDLE = SOURCES.parent / "y0f.js"
# y0f.js is minified with esbuild 0.25.12.
PACKER = "esbuild@0.25.12"

HEADER = """/*! asoyon by y0f (jonathan), https://github.com/y0f/asoyon
 * Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
 * This file is packed. The source to read is https://github.com/y0f/asoyon/tree/main/Tools/site/walk/src
 * Sources: {digest} */
"""

# A shader in the sources: a text between backticks, marked as GLSL, with nothing of JavaScript in it.
SHADER = re.compile(r"/\* glsl \*/ ?`([^`$\\]*)`")
TOKEN = re.compile(r"(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?[uU]?|[A-Za-z_]\w*|\+\+|--|\S")
WORD = re.compile(r"\w|\.\d")


def sources():
    return sorted(SOURCES.glob("*.js"))


def digest():
    """Names the sources as they are now. The line ends are those of the repository, whatever the checkout made of them."""
    sha = hashlib.sha256()
    for path in sources():
        sha.update(path.name.encode() + b"\0" + path.read_bytes().replace(b"\r\n", b"\n") + b"\0")
    return sha.hexdigest()


def squeeze(shader):
    """A shader without its comments and without the spaces and line ends it does not need.

    A line of the preprocessor stays as it is, on a line of its own. Elsewhere a space stays only between two names or
    numbers, and between two signs that would read as one, as in a - -b.
    """
    out, last = [], "\n"
    for line in shader.split("\n"):
        line = line.split("//")[0].strip()
        if line.startswith("#"):
            out.append(("" if last == "\n" else "\n") + line + "\n")
            last = "\n"
            continue
        for token in TOKEN.findall(line):
            if WORD.match(last) and WORD.match(token) or last[-1] + token[0] in ("++", "--"):
                out.append(" ")
            out.append(token)
            last = token
    return "".join(out) + ("" if last == "\n" else "\n")


def bundle():
    with tempfile.TemporaryDirectory() as folder:
        for path in sources():
            text = path.read_text(encoding="utf-8")
            packed, found = SHADER.subn(lambda match: "`" + squeeze(match.group(1)) + "`", text)
            if found != text.count("/* glsl */"):
                raise ValueError(f"{path.name}: a text marked as GLSL holds a backtick, a dollar sign or a backslash")
            (Path(folder) / path.name).write_text(packed, encoding="utf-8", newline="\n")
        command = ["npx", "--yes", PACKER, "walk.js", "--bundle", "--minify", "--format=esm", "--target=es2022", "--charset=utf8",
                   "--legal-comments=none", "--log-level=warning"]
        packed = subprocess.run(command, cwd=folder, check=True, capture_output=True, encoding="utf-8",
                                shell=sys.platform == "win32").stdout
    BUNDLE.write_text(HEADER.format(digest=digest()) + packed, encoding="utf-8", newline="\n")
    return sum(path.stat().st_size for path in sources()), BUNDLE.stat().st_size


if __name__ == "__main__":
    before, after = bundle()
    print(f"{BUNDLE.name}: {after} bytes from {before} bytes in {len(sources())} modules")
