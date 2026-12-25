#!/usr/bin/env python3
"""Tests of build_release.py: python -m unittest discover -s Tools/release -p "test_*.py" -v"""

import json
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_release as release  # noqa: E402

MANIFEST = {
    "name": release.PACKAGE_NAME,
    "displayName": "asoyon",
    "version": "0.1.0",
    "unity": "2022.3",
    "description": "Synced video player for VRChat worlds: YouTube, Twitch, live streams, playlists, a shared queue and subtitles. Recovers from failed loads by itself.",
    "author": {"name": "y0f (jonathan)", "url": "https://github.com/y0f"},
    "license": "MPL-2.0",
    "vpmDependencies": {"com.vrchat.worlds": ">=3.10.7 <3.11.0"},
    "url": "",
    "changelogUrl": "https://example.invalid/CHANGELOG.md",
    "documentationUrl": "",
    "licensesUrl": "https://example.invalid/LICENSE.md",
    "samples": [{"displayName": "Demo scene", "description": "A lounge with a screen, a playlist, subtitles and a light switch.", "path": "Samples~/Demo"}],
}

CHANGELOG = "# Changelog\n\n## [Unreleased]\n\n## [1.2.3] - 2026-12-23\n\n### Added\n\n- A thing.\n\n## [1.2.2]\n\n- Older.\n"


def guid(number):
    return f"{number:032x}"


class Tree:
    """A small package with the shape of the real one. Every file gets a .meta with its own GUID."""

    def __init__(self, root):
        self.root = Path(root) / "pkg"
        self.root.mkdir()
        self.count = 0
        self.guids = {}
        self.write("package.json", json.dumps(MANIFEST, indent=2))
        self.write("README.md", "# asoyon")
        self.write("CHANGELOG.md", CHANGELOG)
        self.write("Runtime/Core/Asoyon.Core.asmdef", '{ "name": "Asoyon.Core" }')
        self.write("Runtime/Core/AsoK.cs", "class AsoK {}")
        self.write("Runtime/Prefabs/asoyon.prefab", "m_Script: {fileID: 11500000, guid: %s, type: 3}" % guid(9000))
        self.write("Editor/Asoyon.Editor.asmdef", '{ "name": "Asoyon.Editor" }')
        self.write("Editor/Resolver/AsoYtDlp.cs", "class AsoYtDlp {}")
        self.write("Editor/Dev/AsoDevSkeleton.cs", "class AsoDevSkeleton {}")
        self.write("Tests/Editor/Asoyon.Tests.Editor.asmdef", '{ "name": "Asoyon.Tests.Editor" }')
        self.write("Tests/Udon/AsoCoreProbe.cs", "class AsoCoreProbe {}")
        self.write("Tests/Udon/AsoCoreProbe.asset", "serialized")
        self.write("Samples/Demo/Demo.unity", "scene")

    def write(self, relative, text):
        path = self.root / relative
        for parent in reversed(path.relative_to(self.root).parents):
            if str(parent) != ".":
                self.meta(self.root / parent)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8", newline="\n")
        self.meta(path)

    def meta(self, path):
        meta = Path(str(path) + ".meta")
        if meta.exists():
            return
        meta.parent.mkdir(parents=True, exist_ok=True)
        self.count += 1
        self.guids[path.relative_to(self.root).as_posix()] = guid(self.count)
        meta.write_text("fileFormatVersion: 2\nguid: %s\n" % guid(self.count), encoding="utf-8", newline="\n")


class BuildTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.tree = Tree(self.temp.name)
        self.out = Path(self.temp.name) / "dist"

    def build(self, **options):
        options.setdefault("version", "1.2.3")
        options.setdefault("repository", "y0f/asoyon")
        return release.build(self.tree.root, self.out, **options)

    def names(self, result):
        with zipfile.ZipFile(result["zip"]) as archive:
            return archive.namelist()

    def read(self, result, name):
        with zipfile.ZipFile(result["zip"]) as archive:
            return archive.read(name).decode("utf-8")

    def test_the_zip_holds_the_package_at_its_root_without_tests_and_dev(self):
        result = self.build()
        names = self.names(result)
        self.assertEqual(result["zip"].name, "io.github.y0f.asoyon-1.2.3.zip")
        self.assertIn("package.json", names)
        self.assertIn("Runtime/Core/AsoK.cs", names)
        self.assertIn("Runtime/Core/AsoK.cs.meta", names)
        self.assertIn("Editor/Resolver/AsoYtDlp.cs", names)
        self.assertIn("Editor.meta", names)
        for name in names:
            self.assertFalse(name.startswith(("Tests", "Editor/Dev", "Samples/", "Samples.meta")), name)
        self.assertEqual(names, sorted(names))

    def test_samples_are_renamed_and_lose_their_folder_meta(self):
        names = self.names(self.build())
        self.assertIn("Samples~/Demo/Demo.unity", names)
        self.assertIn("Samples~/Demo/Demo.unity.meta", names)
        self.assertNotIn("Samples.meta", names)
        self.assertNotIn("Samples~.meta", names)

    def test_version_url_and_listing_entry(self):
        result = self.build()
        url = "https://github.com/y0f/asoyon/releases/download/v1.2.3/io.github.y0f.asoyon-1.2.3.zip"
        inside = json.loads(self.read(result, "package.json"))
        self.assertEqual(inside["version"], "1.2.3")
        self.assertEqual(inside["url"], url)
        self.assertNotIn("zipSHA256", inside)
        self.assertEqual(list(inside), list(MANIFEST))

        entry = json.loads((self.out / "package.json").read_text(encoding="utf-8"))
        self.assertEqual(entry["zipSHA256"], release.hashlib.sha256(result["zip"].read_bytes()).hexdigest())
        self.assertEqual({k: v for k, v in entry.items() if k != "zipSHA256"}, inside)
        self.assertEqual(json.loads((self.tree.root / "package.json").read_text(encoding="utf-8")), MANIFEST)

    def test_a_tag_other_than_v_version_is_used_in_the_url(self):
        self.assertIn("/download/release-1/", self.build(tag="release-1")["url"])

    def test_the_same_input_gives_the_same_bytes(self):
        first = self.build()["sha256"]
        self.assertEqual(first, self.build()["sha256"])

    def test_release_notes_are_the_section_of_the_version(self):
        self.build()
        self.assertEqual((self.out / "release-notes.md").read_text(encoding="utf-8"), "### Added\n\n- A thing.\n")

    def test_a_version_without_a_changelog_section_is_refused_unless_allowed(self):
        with self.assertRaises(release.ReleaseError):
            self.build(version="9.9.9")
        self.build(version="9.9.9", require_notes=False)
        self.assertEqual((self.out / "release-notes.md").read_text(encoding="utf-8"), "")

    def test_an_empty_changelog_section_is_refused(self):
        with self.assertRaises(release.ReleaseError):
            release.release_notes("## [1.0.0]\n\n## [0.9.0]\n- x\n", "1.0.0")

    def test_a_version_that_is_not_semantic_is_refused(self):
        for version in ("1.2", "v1.2.3", "1.02.3", "1.2.3+build", ""):
            with self.subTest(version), self.assertRaises(release.ReleaseError):
                self.build(version=version)
        self.build(version="1.2.3-rc.1", require_notes=False)

    def test_a_listed_sample_that_is_missing_is_refused(self):
        release.shutil.rmtree(self.tree.root / "Samples")
        (self.tree.root / "Samples.meta").unlink()
        with self.assertRaises(release.ReleaseError) as raised:
            self.build()
        self.assertIn("Samples~/Demo", str(raised.exception))

    def test_a_file_without_meta_and_a_meta_without_file_are_refused(self):
        (self.tree.root / "Runtime/Core/AsoK.cs.meta").unlink()
        (self.tree.root / "Runtime/Core/Gone.cs.meta").write_text("guid: " + guid(500))
        with self.assertRaises(release.ReleaseError) as raised:
            self.build()
        self.assertIn("no meta: Runtime/Core/AsoK.cs", str(raised.exception))
        self.assertIn("orphan meta: Runtime/Core/Gone.cs.meta", str(raised.exception))

    def test_a_reference_to_a_removed_asset_is_refused(self):
        probe = self.tree.guids["Tests/Udon/AsoCoreProbe.cs"]
        self.tree.write("Runtime/Prefabs/Bad.prefab", "m_Script: {fileID: 11500000, guid: %s, type: 3}" % probe)
        with self.assertRaises(release.ReleaseError) as raised:
            self.build()
        self.assertIn("Runtime/Prefabs/Bad.prefab refers to " + probe, str(raised.exception))

    def test_a_test_assembly_outside_tests_is_refused(self):
        self.tree.write("Runtime/Extra/Asoyon.Tests.Extra.asmdef", '{ "name": "Asoyon.Tests.Extra" }')
        with self.assertRaises(release.ReleaseError) as raised:
            self.build()
        self.assertIn("test assembly", str(raised.exception))

    def test_a_manifest_that_breaks_the_contract_is_refused(self):
        cases = {
            "name": ("name", "com.example.other"),
            "unity": ("unity", "6000.0"),
            "license": ("license", "GPL-3.0"),
            "vpmDependencies": ("vpmDependencies", {"com.vrchat.worlds": "x", "com.llealloo.audiolink": "x"}),
            "dependencies": ("dependencies", {"com.unity.textmeshpro": "3.0.6"}),
        }
        for label, (key, value) in cases.items():
            manifest = dict(MANIFEST)
            manifest[key] = value
            with self.subTest(label):
                self.assertTrue(any(label in problem for problem in release.check_manifest(manifest)))
        self.assertEqual(release.check_manifest(MANIFEST), [])

    def test_the_command_line_prints_the_values_for_the_workflow(self):
        import contextlib
        import io
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            code = release.main(["--version", "v1.2.3", "--repository", "y0f/asoyon", "--out", str(self.out), "--package", str(self.tree.root)])
        self.assertEqual(code, 0)
        values = dict(line.split("=", 1) for line in output.getvalue().splitlines())
        self.assertEqual(values["version"], "1.2.3")
        self.assertEqual(values["tag"], "v1.2.3")
        self.assertTrue(values["zip"].endswith("/io.github.y0f.asoyon-1.2.3.zip"))
        self.assertEqual(len(values["sha256"]), 64)

        with contextlib.redirect_stderr(io.StringIO()) as errors:
            self.assertEqual(release.main(["--version", "nope", "--out", str(self.out), "--package", str(self.tree.root)]), 1)
        self.assertIn("error:", errors.getvalue())


class RepositoryTests(unittest.TestCase):
    """The package as it is committed."""

    def test_the_committed_manifest_holds(self):
        manifest = json.loads((release.PACKAGE_DIR / "package.json").read_text(encoding="utf-8"))
        self.assertEqual(release.check_manifest(manifest), [])
        self.assertEqual(list(manifest), list(MANIFEST))
        self.assertEqual(manifest["displayName"], "asoyon")
        self.assertEqual(manifest["description"], MANIFEST["description"])
        self.assertEqual(manifest["author"], MANIFEST["author"])
        self.assertEqual(manifest["vpmDependencies"], {"com.vrchat.worlds": ">=3.10.7 <3.11.0"})
        self.assertEqual(manifest["url"], "", "the release workflow writes the url")
        self.assertEqual(manifest["samples"], MANIFEST["samples"])
        self.assertTrue(manifest["changelogUrl"].endswith("/Packages/io.github.y0f.asoyon/CHANGELOG.md"))
        self.assertTrue(manifest["licensesUrl"].endswith("/main/LICENSE"))

    def test_a_release_carries_the_licence(self):
        with tempfile.TemporaryDirectory() as temp:
            result = release.build(release.PACKAGE_DIR, Path(temp), "0.0.0", require_notes=False)
            with zipfile.ZipFile(result["zip"]) as archive:
                licence = archive.read("LICENSE.md").decode("utf-8")
        self.assertIn("Copyright (c) 2026 y0f", licence)

    def test_the_committed_package_builds(self):
        with tempfile.TemporaryDirectory() as temp:
            result = release.build(release.PACKAGE_DIR, Path(temp), "0.0.0", require_notes=False)
            with zipfile.ZipFile(result["zip"]) as archive:
                names = archive.namelist()
            self.assertIn("Runtime/Prefabs/asoyon.prefab", names)
            self.assertTrue([name for name in names if name.startswith("Samples~/Demo/") and name.endswith(".unity")])
            self.assertIn("Editor/Resolver/AsoEditorUrlResolver.cs", names)
            self.assertFalse([name for name in names if name.startswith(("Tests", "Editor/Dev"))])


if __name__ == "__main__":
    unittest.main()
