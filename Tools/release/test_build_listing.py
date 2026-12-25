#!/usr/bin/env python3
# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Tests of build_listing.py: python -m unittest discover -s Tools/release -p "test_*.py" -v"""

import contextlib
import io
import json
import shutil
import sys
import tempfile
import unittest
import urllib.request
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_listing as listing  # noqa: E402
import build_release as release  # noqa: E402

NAME = release.PACKAGE_NAME
DOWNLOAD = "https://github.com/y0f/asoyon/releases/download"


def entry(version, **changes):
    result = {
        "name": NAME,
        "displayName": "asoyon",
        "version": version,
        "unity": "2022.3",
        "author": {"name": "y0f (jonathan)", "url": "https://github.com/y0f"},
        "vpmDependencies": {"com.vrchat.worlds": ">=3.10.7 <3.11.0"},
        "url": f"{DOWNLOAD}/v{version}/{NAME}-{version}.zip",
        "zipSHA256": f"{len(version):064x}",
    }
    result.update(changes)
    return result


def github_release(version, manifest=None, **fields):
    """A release as the GitHub API returns it, cut down to what the listing reads."""
    manifest = entry(version) if manifest is None else manifest
    zip_name = f"{NAME}-{version}.zip"
    result = {
        "tag_name": "v" + version, "draft": False, "prerelease": "-" in version,
        "assets": [
            {"name": zip_name, "url": f"https://api.github.invalid/assets/{version}/zip",
             "browser_download_url": f"{DOWNLOAD}/v{version}/{zip_name}", "digest": "sha256:" + f"{len(version):064x}"},
            {"name": "package.json", "url": f"https://api.github.invalid/assets/{version}/json",
             "browser_download_url": f"{DOWNLOAD}/v{version}/package.json", "content": manifest},
        ],
    }
    result.update(fields)
    return result


def read(asset):
    content = asset["content"]
    return content if isinstance(content, bytes) else json.dumps(content).encode("utf-8")


class ListingTests(unittest.TestCase):
    def build(self, *releases):
        return listing.from_releases(list(releases), read)

    def refused(self, text, *releases):
        with self.assertRaises(listing.ListingError) as caught:
            self.build(*releases)
        self.assertIn(text, str(caught.exception))

    def test_without_releases_the_listing_is_valid_and_has_no_versions(self):
        self.assertEqual(self.build(), {
            "name": "asoyon",
            "id": NAME,
            "url": "https://y0f.github.io/asoyon/index.json",
            "author": "y0f (jonathan)",
            "packages": {NAME: {"versions": {}}},
        })

    def test_every_release_is_a_version_with_its_manifest_url_and_hash(self):
        result = self.build(github_release("0.2.0-beta.1"), github_release("0.1.0"))
        versions = result["packages"][NAME]["versions"]
        self.assertEqual(list(versions), ["0.2.0-beta.1", "0.1.0"])
        self.assertEqual(versions["0.1.0"], entry("0.1.0"))
        self.assertEqual(versions["0.1.0"]["url"], f"{DOWNLOAD}/v0.1.0/{NAME}-0.1.0.zip")
        self.assertEqual(list(result["packages"]), [NAME])

    def test_a_draft_and_a_release_without_a_manifest_are_left_out(self):
        other = github_release("0.3.0")
        other["assets"] = other["assets"][:1]
        result = self.build(github_release("0.2.0", draft=True), other, github_release("0.1.0"))
        self.assertEqual(list(result["packages"][NAME]["versions"]), ["0.1.0"])

    def test_a_manifest_that_does_not_describe_its_release_is_refused(self):
        cases = (
            ("name is not", entry("0.1.0", name="io.github.other")),
            ("version is not", {**entry("0.1.0"), "version": "1.0"}),
            ("url is not an https address", entry("0.1.0", url="")),
            ("url is not an https address", entry("0.1.0", url=f"http://github.com/{NAME}-0.1.0.zip")),
            ("url is not the address of the attached", entry("0.1.0", url=f"{DOWNLOAD}/v0.0.9/{NAME}-0.1.0.zip")),
            ("zipSHA256 is not a SHA-256", entry("0.1.0", zipSHA256="")),
            ("zipSHA256 is not a SHA-256", entry("0.1.0", zipSHA256="A" * 64)),
            ("zipSHA256 is not the hash of the attached", entry("0.1.0", zipSHA256="b" * 64)),
            ("is not JSON", b"{"),
            ("name is not", []),
        )
        for text, manifest in cases:
            with self.subTest(text=text, manifest=manifest):
                self.refused(text, github_release("0.1.0", manifest))

    def test_a_manifest_of_another_version_than_its_zip_is_refused(self):
        self.refused("io.github.y0f.asoyon-0.1.1.zip is not attached", github_release("0.1.0", entry("0.1.1")))

    def test_a_version_released_twice_is_refused(self):
        self.refused("0.1.0 is released twice", github_release("0.1.0"), github_release("0.1.0", tag_name="again"))

    def test_an_asset_without_a_recorded_hash_is_accepted(self):
        old = github_release("0.1.0")
        del old["assets"][0]["digest"]
        self.assertEqual(list(self.build(old)["packages"][NAME]["versions"]), ["0.1.0"])

    def test_the_documents_give_the_address_of_the_listing(self):
        for path in ("README.md", "Tools/site/home.md"):
            self.assertIn(listing.LISTING["url"], (release.REPO_ROOT / path).read_text(encoding="utf-8"), path)


class FetchTests(unittest.TestCase):
    def test_the_releases_are_read_page_by_page(self):
        pages = {1: [{"tag_name": str(number)} for number in range(100)], 2: [{"tag_name": "last"}]}
        asked = []

        def get(url, accept, token):
            asked.append((url, accept, token))
            return json.dumps(pages[len(asked)]).encode("utf-8")

        original, listing._get = listing._get, get
        self.addCleanup(setattr, listing, "_get", original)
        releases = listing.fetch_releases("y0f/asoyon", "secret")
        self.assertEqual(len(releases), 101)
        self.assertEqual([url for url, _, _ in asked], [
            "https://api.github.com/repos/y0f/asoyon/releases?per_page=100&page=1",
            "https://api.github.com/repos/y0f/asoyon/releases?per_page=100&page=2"])
        self.assertEqual(asked[0][1:], ("application/vnd.github+json", "secret"))

    def test_the_token_is_not_sent_on_to_another_host(self):
        request = urllib.request.Request("https://api.github.com/a", headers={"Authorization": "Bearer secret"})
        handler = listing._Redirect()
        away = handler.redirect_request(request, io.BytesIO(), 302, "Found", {}, "https://objects.example.invalid/b")
        same = handler.redirect_request(request, io.BytesIO(), 302, "Found", {}, "https://api.github.com/c")
        self.assertIsNone(away.get_header("Authorization"))
        self.assertEqual(same.get_header("Authorization"), "Bearer secret")


class DistTests(unittest.TestCase):
    """The listing of what build_release.py writes for the committed package."""

    @classmethod
    def setUpClass(cls):
        cls.source = tempfile.TemporaryDirectory()
        cls.addClassCleanup(cls.source.cleanup)
        cls.built = release.build(release.PACKAGE_DIR, Path(cls.source.name), "0.0.0", "y0f/asoyon", require_notes=False)

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.dist = Path(temp.name) / "dist"
        shutil.copytree(self.source.name, self.dist)

    def refused(self, text):
        with self.assertRaises(listing.ListingError) as caught:
            listing.from_dist(self.dist)
        self.assertIn(text, str(caught.exception))

    def rewrite(self, **changes):
        path = self.dist / "package.json"
        path.write_text(json.dumps({**json.loads(path.read_text(encoding="utf-8")), **changes}), encoding="utf-8")

    def test_a_build_gives_a_listing_of_its_version(self):
        version = listing.from_dist(self.dist)["packages"][NAME]["versions"]["0.0.0"]
        self.assertEqual(version["url"], f"{DOWNLOAD}/v0.0.0/{NAME}-0.0.0.zip")
        self.assertEqual(version["zipSHA256"], self.built["sha256"])
        self.assertEqual(version["samples"][0]["path"], "Samples~/Demo")
        # The same entry, attached to a release, is accepted from GitHub.
        result = listing.from_releases([github_release("0.0.0", version, assets=[
            {"name": self.built["zip"].name, "browser_download_url": self.built["url"],
             "digest": "sha256:" + self.built["sha256"]},
            {"name": "package.json", "content": version}])], read)
        self.assertEqual(result, listing.from_dist(self.dist))

    def test_a_build_without_a_repository_is_refused(self):
        self.rewrite(url="")
        self.refused("url is not an https address")

    def test_a_zip_that_changed_after_the_build_is_refused(self):
        with (self.dist / self.built["zip"].name).open("ab") as archive:
            archive.write(b"\0")
        self.refused("zipSHA256 is not the hash")

    def test_an_entry_that_differs_from_the_manifest_in_the_zip_is_refused(self):
        self.rewrite(description="Another one.")
        self.refused("differs from the one in")

    def test_the_command_line_writes_the_file(self):
        out = self.dist / "site" / "index.json"
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            self.assertEqual(listing.main(["--dist", str(self.dist), "--out", str(out)]), 0)
        self.assertIn("1 versions", printed.getvalue())
        self.assertEqual(json.loads(out.read_text(encoding="utf-8")), listing.from_dist(self.dist))
        self.rewrite(zipSHA256="0" * 64)
        with contextlib.redirect_stderr(io.StringIO()) as errors:
            self.assertEqual(listing.main(["--dist", str(self.dist), "--out", str(out)]), 1)
        self.assertIn("error: zipSHA256", errors.getvalue())


if __name__ == "__main__":
    unittest.main()
