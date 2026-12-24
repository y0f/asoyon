#!/usr/bin/env python3
"""Tests of the verdict of check_import.py; the import itself needs Unity."""

import hashlib
import io
import json
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import check_import as check  # noqa: E402

GOOD = {
    "udonSharpError": False,
    "assemblies": ["Asoyon.Editor", "Asoyon.Core", "Asoyon.Runtime", "Asoyon.Authoring"],
    "programs": ["Packages/io.github.y0f.asoyon/Runtime/Udon/AsoPlayer.asset"],
    "unbuilt": [],
}


class JudgeTests(unittest.TestCase):
    def judge(self, report, exit_code=0, log=""):
        with tempfile.TemporaryDirectory() as temp:
            if report is not None:
                (Path(temp) / check.REPORT).write_text(json.dumps(report), encoding="utf-8")
            return check.judge(Path(temp), exit_code, log)

    def test_a_clean_import_has_no_problem(self):
        self.assertEqual(self.judge(GOOD), [])

    def test_each_part_of_the_exit_rule_is_checked(self):
        cases = {
            "test assembly": dict(GOOD, assemblies=GOOD["assemblies"] + ["Asoyon.Tests.Editor"]),
            "Asoyon.Runtime is missing": dict(GOOD, assemblies=["Asoyon.Core", "Asoyon.Authoring", "Asoyon.Editor"]),
            "test program asset": dict(GOOD, programs=["Packages/io.github.y0f.asoyon/Tests/Udon/AsoCoreProbe.asset"]),
            "no program asset": dict(GOOD, programs=[]),
            "UdonSharp reports": dict(GOOD, udonSharpError=True),
            "no program for Packages/io.github.y0f.asoyon/Runtime/Udon/AsoPlayer.asset": dict(GOOD, unbuilt=GOOD["programs"]),
        }
        for expected, report in cases.items():
            with self.subTest(expected):
                self.assertTrue(any(expected in problem for problem in self.judge(report)))

    def test_compile_errors_and_the_exit_code_are_reported(self):
        log = ("noise\n"
               "Packages\\io.github.y0f.asoyon\\Editor\\X.cs(1,1): error CS0246: The type 'Y' could not be found\n"
               "[<color=#FF00FF>UdonSharp</color>] Packages/io.github.y0f.asoyon/Runtime/Udon/AsoUI.cs(3,5): Bad thing\n")
        problems = self.judge(None, 1, log)
        self.assertTrue(any("error CS0246" in problem for problem in problems))
        self.assertTrue(any("AsoUI.cs(3,5)" in problem for problem in problems))
        self.assertIn("Unity exited with code 1", problems)
        self.assertIn("the project did not compile far enough to run the check", problems)

    def test_an_udonsharp_error_of_another_package_fails_the_check(self):
        foreign = "[<color=#FF00FF>UdonSharp</color>] Packages/at.pimaker.ltcgi/LightVolumes/LightVolumeLTCGI.cs(70,1): Bad thing\n"
        own = "[<color=#FF00FF>UdonSharp</color>] Packages/io.github.y0f.asoyon/Runtime/Udon/AsoUI.cs(3,5): Bad thing\n"
        failed = dict(GOOD, udonSharpError=True)
        stopped = ("UdonSharp stopped outside the package, so the package was not compiled: "
                   "Packages/at.pimaker.ltcgi/LightVolumes/LightVolumeLTCGI.cs(70,1): Bad thing")
        self.assertEqual(self.judge(failed, log=foreign), [stopped])
        self.assertEqual(self.judge(failed, log=foreign + own),
                         ["Packages/io.github.y0f.asoyon/Runtime/Udon/AsoUI.cs(3,5): Bad thing", stopped])
        self.assertEqual(self.judge(failed), ["UdonSharp reports a compile error"])


def package_zip(name):
    data = io.BytesIO()
    with zipfile.ZipFile(data, "w") as archive:
        archive.writestr("package.json", json.dumps({"name": name}))
        archive.writestr("Runtime/A.cs", "class A {}")
    return data.getvalue()


class PackageTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.temp = Path(temp.name)
        self.packages = self.temp / "Packages"
        self.zip = self.temp / "download.zip"
        self.zip.write_bytes(package_zip("com.example.light"))
        self.entry = {"name": "com.example.light", "url": self.zip.as_uri(),
                      "sha256": hashlib.sha256(self.zip.read_bytes()).hexdigest()}

    def test_a_download_with_the_pinned_hash_is_unpacked_under_its_name(self):
        check.fetch(self.entry, self.packages)
        self.assertTrue((self.packages / "com.example.light" / "Runtime" / "A.cs").is_file())

    def test_a_download_with_another_hash_or_name_is_refused(self):
        for change in ({"sha256": "0" * 64}, {"name": "com.example.other"}):
            with self.subTest(change), self.assertRaises(SystemExit):
                check.fetch(dict(self.entry, **change), self.packages)
            self.assertFalse(self.packages.exists())

    def test_the_pinned_packages_are_complete(self):
        entries = json.loads(check.OPTIONAL.read_text(encoding="utf-8"))
        self.assertEqual([entry["name"] for entry in entries],
                         ["com.llealloo.audiolink", "at.pimaker.ltcgi", "red.sim.lightvolumes"])
        for entry in entries:
            self.assertTrue(entry["url"].startswith("https://"))
            self.assertRegex(entry["sha256"], r"^[0-9a-f]{64}$")


if __name__ == "__main__":
    unittest.main()
