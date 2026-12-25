#!/usr/bin/env python3
# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Builds the documentation site from docs/*.md and home.md.

Usage: python Tools/site/build_site.py [--out _site]
Needs the package 'markdown' (requirements.txt). The result is plain HTML with one style sheet. Only walk.html runs a
script: the walk through the demo room in Tools/site/walk, which AsoDemoWeb.cs and Tools/demo/pack_walk.py export. Its
script y0f.js is made from walk/src by bundle_walk.py and kept in the repository, so that this build needs no other tool.
"""

import argparse
import html
import re
import shutil
import sys
import xml.etree.ElementTree as etree
from pathlib import Path
from urllib.parse import urlsplit

import markdown
from markdown.extensions import Extension
from markdown.treeprocessors import Treeprocessor

SITE_DIR = Path(__file__).resolve().parent
REPO = SITE_DIR.parent.parent
DOCS = REPO / "docs"
WALK = SITE_DIR / "walk"

NAME = "asoyon"
AUTHOR = "y0f (jonathan)"
AUTHOR_URL = "https://github.com/y0f"
SOURCE_URL = "https://github.com/y0f/asoyon"
BASE_URL = "https://y0f.github.io/asoyon/"
LICENCE = "MPL-2.0"
TAGLINE = "Synced video player for VRChat worlds"
PICTURES = ("logo.svg", "demo.jpg", "controls.png")
DEMO_ALT = "The asoyon demo scene: a neon-lit room high above a rainy city, with a screen and the player controls"

# The order of the navigation. A page that is not listed here follows in alphabetical order.
ORDER = ("getting-started", "playlists", "permissions", "screens-and-speakers", "subtitles", "integrations", "scripting",
         "troubleshooting", "codes")

HEADINGS = ("h1", "h2", "h3", "h4", "h5", "h6")


def slug(text, used):
    """The id GitHub gives a heading, so that a link works there and here."""
    base = re.sub(r"[^\w\- ]", "", text.strip().lower()).replace(" ", "-")
    count = used.get(base, 0)
    used[base] = count + 1
    return f"{base}-{count}" if count else base


def site_link(href):
    """Turns a link between the Markdown files into a link between the pages."""
    parts = urlsplit(href)
    if parts.scheme or parts.netloc or not parts.path.endswith(".md"):
        return href
    name = Path(parts.path).stem
    page = "index" if name.lower() == "readme" else name
    return f"{page}.html" + (f"#{parts.fragment}" if parts.fragment else "")


class SiteTree(Treeprocessor):
    def run(self, root):
        used = {}
        for parent in list(root.iter()):
            for index, element in enumerate(list(parent)):
                if element.tag in HEADINGS:
                    element.set("id", slug("".join(element.itertext()), used))
                elif element.tag == "a" and element.get("href"):
                    element.set("href", site_link(element.get("href")))
                elif element.tag == "table":
                    self.wrap(parent, index, element)

    @staticmethod
    def wrap(parent, index, table):
        # A wide table scrolls by itself, and the keyboard has to reach it to scroll.
        box = etree.Element("div", {"class": "table", "tabindex": "0", "role": "region", "aria-label": "Table"})
        box.tail, table.tail = table.tail, None
        parent.remove(table)
        box.append(table)
        parent.insert(index, box)


class SiteExtension(Extension):
    def extendMarkdown(self, md):
        # After the inline pass (20), so that links and the text of headings exist.
        md.treeprocessors.register(SiteTree(md), "asoyon-site", 5)


def render(text):
    return markdown.Markdown(extensions=["tables", "fenced_code", SiteExtension()], output_format="html").convert(text)


def plain(fragment):
    return html.unescape(re.sub(r"<[^>]+>", "", fragment)).strip()


def title_of(body):
    return plain(re.search(r"<h1[^>]*>(.*?)</h1>", body, re.S).group(1))


def description_of(body, limit=300):
    text = " ".join(plain(re.search(r"<p>(.*?)</p>", body, re.S).group(1)).split())
    if len(text) <= limit:
        return text
    return text[:limit].rsplit(" ", 1)[0].rstrip(".,:;") + "..."


def doc_names():
    names = sorted(path.stem for path in DOCS.glob("*.md"))
    return [name for name in ORDER if name in names] + [name for name in names if name not in ORDER]


def page(layout, root, name, title, description, nav, body, indexed=True, head=""):
    """root is the path to the site from the page: empty beside it, absolute for the 404 page, which is served anywhere."""
    url = BASE_URL + ("" if name == "index" else name + ".html")
    links = "".join(
        '<li><a href="{}{}.html"{}>{}</a></li>'.format(root, other, ' aria-current="page"' if other == name else "",
                                                       html.escape(label))
        for other, label in nav)
    head = (f'<link rel="canonical" href="{url}">' if indexed else '<meta name="robots" content="noindex">') + head
    values = {
        "title": html.escape(title), "description": html.escape(description, quote=True), "head": head, "url": url,
        "root": root, "home": root or "./", "nav": links, "body": body, "name": NAME, "author": AUTHOR,
        "author_url": AUTHOR_URL, "source_url": SOURCE_URL, "licence": LICENCE, "base_url": BASE_URL,
        "demo_alt": html.escape(DEMO_ALT, quote=True),
    }
    return re.sub(r"\{\{(\w+)\}\}", lambda match: values[match.group(1)], layout)


def build(out):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    layout = (SITE_DIR / "layout.html").read_text(encoding="utf-8")

    bodies = {name: render((DOCS / f"{name}.md").read_text(encoding="utf-8")) for name in doc_names()}
    nav = [(name, title_of(body)) for name, body in bodies.items()]

    home = render((SITE_DIR / "home.md").read_text(encoding="utf-8"))
    home += '<h2 id="documentation">Documentation</h2>\n<ul class="pages">\n' + "".join(
        f'<li><a href="{name}.html">{html.escape(title)}</a></li>\n' for name, title in nav) + "</ul>\n"

    pages = {"index": page(layout, "", "index", f"{NAME} - {TAGLINE}", description_of(home), nav, home)}
    for name, body in bodies.items():
        pages[name] = page(layout, "", name, f"{title_of(body)} - {NAME}", description_of(body), nav, body)
    missing = '<h1 id="page-not-found">Page not found</h1>\n<p>This page does not exist. The pages are listed above.</p>\n'
    root = urlsplit(BASE_URL).path
    pages["404"] = page(layout, root, "404", f"Page not found - {NAME}", "This page does not exist.", nav, missing, False)

    # The walk has the head of the other pages and a body of its own, which fills the window. A phone loads the pictures
    # at half their size only.
    first = sum(path.stat().st_size for path in WALK.iterdir() if path.is_file() and "-sharp" not in path.name) / 1e6
    sharp = sum(path.stat().st_size for path in WALK.glob("*-sharp.*")) / 1e6
    walk = (SITE_DIR / "walk.html").read_text(encoding="utf-8")
    walk = walk.replace("{{walk_first}}", f"{first:.1f}").replace("{{walk_sharp}}", f"{sharp:.1f}")
    pages["walk"] = page(layout[:layout.index("<body>")] + walk, "", "walk", f"{title_of(walk)} - {NAME}",
                         description_of(walk), nav, "", head='\n<link rel="stylesheet" href="walk/walk.css">')

    for name, text in pages.items():
        (out / f"{name}.html").write_text(text, encoding="utf-8", newline="\n")
    shutil.copyfile(SITE_DIR / "site.css", out / "site.css")
    # The readable modules stay in the repository: the page loads the one script made from them.
    shutil.copytree(WALK, out / "walk", dirs_exist_ok=True, ignore=shutil.ignore_patterns("src"))
    for picture in PICTURES:
        shutil.copyfile(REPO / ".github" / picture, out / picture)
    return sorted(pages)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--out", default=str(REPO / "_site"))
    args = parser.parse_args(argv)
    names = build(args.out)
    print(f"{len(names)} pages in {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
