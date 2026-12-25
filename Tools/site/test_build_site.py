#!/usr/bin/env python3
# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Tests of build_site.py: python -m unittest discover -s Tools/site -p "test_*.py" -v"""

import json
import re
import sys
import tempfile
import unittest
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import urlsplit

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_site as site  # noqa: E402
import bundle_walk  # noqa: E402


class Page(HTMLParser):
    def __init__(self, text):
        super().__init__()
        self.ids, self.links, self.files, self.meta, self.rel, self.lang = set(), [], [], {}, {}, None
        self.feed(text)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if "id" in attrs:
            self.ids.add(attrs["id"])
        if tag == "html":
            self.lang = attrs.get("lang")
        elif tag == "a":
            self.links.append(attrs["href"])
        elif tag in ("img", "script"):
            self.files.append(attrs["src"])
        elif tag == "meta":
            self.meta[attrs.get("name") or attrs.get("property")] = attrs.get("content")
        elif tag == "link":
            self.rel[attrs["rel"]] = attrs["href"]
            if attrs["rel"] in ("stylesheet", "icon"):
                self.files.append(attrs["href"])


class SlugTest(unittest.TestCase):
    def test_ids_match_github(self):
        cases = [
            ("ASO0052", "aso0052"),
            ("A player per room", "a-player-per-room"),
            ("Quest, phones & more", "quest-phones--more"),
            ("What `Sync` does", "what-sync-does"),
            ("Über_uns - jetzt", "über_uns---jetzt"),
        ]
        for text, expected in cases:
            with self.subTest(text=text):
                self.assertEqual(site.slug(text, {}), expected)

    def test_a_repeated_heading_is_numbered(self):
        used = {}
        self.assertEqual([site.slug("Setup", used) for _ in range(3)], ["setup", "setup-1", "setup-2"])


class LinkTest(unittest.TestCase):
    def test_links_between_the_files_become_links_between_the_pages(self):
        cases = [
            ("codes.md", "codes.html"),
            ("codes.md#aso0052", "codes.html#aso0052"),
            ("../README.md#install", "index.html#install"),
            ("#a-player-per-room", "#a-player-per-room"),
            ("https://example.invalid/a.md", "https://example.invalid/a.md"),
        ]
        for href, expected in cases:
            with self.subTest(href=href):
                self.assertEqual(site.site_link(href), expected)

    def test_render(self):
        body = site.render("# One\n\n## Two `x`\n\nSee [codes](codes.md#aso0001).\n\n| a | b |\n|---|---|\n| 1 | 2 |\n")
        self.assertIn('<h1 id="one">One</h1>', body)
        self.assertIn('<h2 id="two-x">', body)
        self.assertIn('href="codes.html#aso0001"', body)
        self.assertRegex(body, r'<div [^>]*class="table"[^>]*><table>')


class BuildTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp = tempfile.TemporaryDirectory()
        cls.out = Path(cls.temp.name) / "site"
        site.build(cls.out)
        cls.pages = {path.name: Page(path.read_text(encoding="utf-8")) for path in cls.out.glob("*.html")}

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    def test_every_docs_page_is_rendered(self):
        docs = {path.stem + ".html" for path in site.DOCS.glob("*.md")}
        self.assertTrue(docs)
        self.assertEqual(set(self.pages), docs | {"index.html", "404.html", "walk.html"})

    def test_links_and_anchors_resolve(self):
        root = urlsplit(site.BASE_URL).path
        for name, page in self.pages.items():
            for href in page.links + page.files:
                parts = urlsplit(href)
                if parts.scheme:
                    continue
                path = parts.path.removeprefix(root) if name == "404.html" else parts.path
                target = "index.html" if path in ("", "./") and not parts.fragment else path or name
                with self.subTest(page=name, href=href):
                    self.assertTrue((self.out / target).is_file(), "no such file")
                    if parts.fragment:
                        self.assertIn(parts.fragment, self.pages[target].ids)

    def test_the_anchors_of_the_docs_links_exist(self):
        # The same links as GitHub shows them: the heading ids have to match there and here.
        found = 0
        for source in site.DOCS.glob("*.md"):
            for target, fragment in re.findall(r"\]\(([\w\-]+)\.md#([^)\s]+)\)", source.read_text(encoding="utf-8")):
                found += 1
                with self.subTest(source=source.name, link=f"{target}.md#{fragment}"):
                    self.assertIn(fragment, self.pages[target + ".html"].ids)
        self.assertTrue(found)

    def test_no_list_or_table_is_left_as_text(self):
        # GitHub starts a list or a table right after a paragraph. This renderer needs an empty line before it.
        for path in self.out.glob("*.html"):
            with self.subTest(page=path.name):
                self.assertNotRegex(path.read_text(encoding="utf-8"), r"(?m)<p>[^<]*(?:\n[^<]*)*\n(?:[-*] |\d+\. |\|)")

    def test_every_page_names_the_author(self):
        for name, page in self.pages.items():
            with self.subTest(page=name):
                self.assertEqual(page.lang, "en")
                self.assertEqual(page.meta["author"], "y0f (jonathan)")
                self.assertEqual(page.rel["author"], "https://github.com/y0f")
                self.assertIn("https://github.com/y0f", page.links)
                self.assertTrue(page.meta["description"])
                self.assertEqual(page.meta["og:image"], site.BASE_URL + "demo.jpg")

    def test_canonical_urls(self):
        self.assertEqual(self.pages["index.html"].rel["canonical"], site.BASE_URL)
        self.assertEqual(self.pages["codes.html"].rel["canonical"], site.BASE_URL + "codes.html")
        self.assertNotIn("canonical", self.pages["404.html"].rel)
        self.assertEqual(self.pages["404.html"].meta["robots"], "noindex")

    def test_one_script_and_nothing_from_another_site(self):
        for path in self.out.glob("*.html"):
            text = path.read_text(encoding="utf-8")
            with self.subTest(page=path.name):
                # Only the walk runs a script, and no other page loads a byte of it.
                if path.name == "walk.html":
                    self.assertEqual(re.findall(r"<script[^>]*>", text), ['<script type="module" src="walk/y0f.js">'])
                else:
                    self.assertNotIn("<script", text)
                    self.assertNotIn("walk/", text)
                self.assertFalse(re.findall(r'(?:src|href)="https?://[^"]+\.(?:css|js|woff2?|png|jpg|svg)"', text))
        self.assertEqual([path.relative_to(self.out).as_posix() for path in self.out.rglob("*.js")], ["walk/y0f.js"])
        for sheet in ("site.css", "walk/walk.css"):
            self.assertNotRegex((self.out / sheet).read_text(encoding="utf-8"), r"@import|url\(")

    def test_the_home_page_leads_to_the_walk(self):
        # The picture of the room is the button, not a line of text under it.
        self.assertIn('<a class="walk-entry" href="walk.html"><img src="demo.jpg"', (self.out / "index.html").read_text(encoding="utf-8"))

    def test_the_walk_fills_the_window(self):
        text = (self.out / "walk.html").read_text(encoding="utf-8")
        self.assertIn('<body class="walk-page">', text)
        for part in ("<nav", "<footer", "{{"):
            with self.subTest(part=part):
                self.assertNotIn(part, text)
        self.assertEqual(text.count("<body"), 1)
        self.assertEqual(self.pages["walk.html"].links[0], "./")

    def test_the_walk_names_its_size_only_where_it_runs(self):
        # The script shows the sentence together with the start button. Without WebGL 2 nothing loads, and nothing says so.
        self.assertIn('<p class="walk-size" hidden>', (self.out / "walk.html").read_text(encoding="utf-8"))


class WalkTest(unittest.TestCase):
    # What a visitor may have to load after the start button, in bytes: at first, and with the sharp pictures of a computer.
    FIRST = 3_500_000
    BUDGET = 20_000_000

    @classmethod
    def setUpClass(cls):
        cls.manifest = json.loads((site.WALK / "room.json").read_text(encoding="utf-8"))
        cls.scripts = {path.name: path.read_text(encoding="utf-8") for path in bundle_walk.sources()}
        cls.bundle = bundle_walk.BUNDLE.read_text(encoding="utf-8")
        cls.first = {"room.json", cls.manifest["shapesFile"]} | {f"{picture}.webp" for picture in cls.manifest["pictures"]}
        cls.sharp = {f"{picture}-sharp.webp" for picture in cls.manifest["sharp"]}

    def test_the_folder_holds_what_the_room_names_and_nothing_else(self):
        self.assertLessEqual(set(self.manifest["sharp"]), set(self.manifest["pictures"]))
        self.assertEqual({path.name for path in site.WALK.iterdir()}, self.first | self.sharp | {"walk.css", "y0f.js", "src", "dreamland.mp3"})
        self.assertEqual({path.name for path in bundle_walk.SOURCES.iterdir()}, set(self.scripts))

    def test_the_sources_name_their_licence(self):
        header = (site.SITE_DIR / "build_site.py").read_text(encoding="utf-8").split("\n")[1:4]
        for name, text in self.scripts.items():
            with self.subTest(script=name):
                self.assertEqual(text.split("\n")[:3], [line.replace("#", "//", 1) for line in header])

    def test_the_script_is_made_from_the_sources_as_they_are(self):
        # After a change in walk/src: python Tools/site/bundle_walk.py
        self.assertIn(f"Sources: {bundle_walk.digest()} */", self.bundle)

    def test_the_script_names_its_licence_and_its_source(self):
        header = self.bundle[:self.bundle.index("*/")]
        self.assertTrue(header.startswith("/*! asoyon by y0f (jonathan), https://github.com/y0f/asoyon\n"))
        for part in ("Mozilla Public", "https://mozilla.org/MPL/2.0/", "https://github.com/y0f/asoyon/tree/main/Tools/site/walk/src"):
            with self.subTest(part=part):
                self.assertIn(part, header)
        self.assertNotRegex(self.bundle, r"""\bfrom\s*["']\./""")

    def test_a_packed_shader_keeps_what_it_needs(self):
        shader = "#version 300 es\nuniform float a; // one\n#define HALF (a * 0.5)\n\nfloat f(float b) {\n  for (int i = 0; i < 2; i++) b += .5;\n  return a - -b + 1.0e-4 * HALF;\n}\n"
        self.assertEqual(bundle_walk.squeeze(shader), "#version 300 es\nuniform float a;\n#define HALF (a * 0.5)\nfloat f(float b){for(int i=0;i<2;i++)b+=.5;return a- -b+1.0e-4*HALF;}\n")

    def test_the_scripts_load_only_the_room(self):
        for name, text in list(self.scripts.items()) + [("y0f.js", self.bundle)]:
            with self.subTest(script=name):
                self.assertLessEqual(set(re.findall(r"""['"`]([\w\-]+\.(?:webp|json|bin))['"`]""", text)), {"room.json"})
                for module in re.findall(r"""from '\./([\w\-]+\.js)'""", text):
                    self.assertIn(module, self.scripts)
                self.assertNotRegex(text, r"https?://(?!github\.com/y0f/asoyon|mozilla\.org/MPL)")

    def test_the_eight_shapes_are_described(self):
        self.assertEqual({shape["name"] for shape in self.manifest["shapes"]},
                         {"Floor", "Interior", "Props", "Lamps", "Houses", "Water", "Glass", "Halos"})
        for shape in self.manifest["shapes"]:
            names = [channel["name"] for channel in shape["channels"]]
            with self.subTest(shape=shape["name"]):
                self.assertIn("position", names)
                self.assertEqual(len(names), len(set(names)))
                self.assertEqual(shape["indexCount"] % 3, 0)

    def test_the_controls_are_described(self):
        panel = self.manifest["panel"]
        self.assertEqual(panel["title"], "Domain Expansion: Infinite Huff")
        parts = {part["name"] for part in panel["parts"]}
        keys = set(re.search(r"const KEYS = \[(.*?)\]", self.scripts["panel.js"]).group(1).replace("'", "").split(", "))
        self.assertEqual(len(keys), 10)
        self.assertLessEqual(keys | {"status", "seek", "seekKnob", "seekEnd", "volumeKnob", "volumeEnd"}, parts)
        self.assertEqual({field["name"] for field in panel["fields"]}, {"elapsed", "duration", "level"})
        for field in panel["fields"]:
            for cells in ("cellAt", "cellWide", "lead", "step"):
                with self.subTest(field=field["name"], cells=cells):
                    self.assertEqual(len(field[cells]), len(panel["glyphs"]))

    def test_the_download_is_within_budget(self):
        size = lambda names: sum((site.WALK / name).stat().st_size for name in names)
        scripts = size(["y0f.js", "walk.css"]) + (site.REPO / ".github" / "demo.jpg").stat().st_size
        self.assertLessEqual(scripts + size(self.first), self.FIRST)
        self.assertLessEqual(scripts + size(self.first) + size(self.sharp) + size(["dreamland.mp3"]), self.BUDGET)


if __name__ == "__main__":
    unittest.main()
