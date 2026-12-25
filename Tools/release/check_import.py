#!/usr/bin/env python3
# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Imports a release zip into an empty SDK project and checks that it holds:
no asoyon test assembly, no test program asset, no compile error, no UdonSharp error, and a compiled program for
every program asset of the package.

    python Tools/release/check_import.py --zip dist/io.github.y0f.asoyon-1.0.0.zip --unity <Unity.exe> --project <new folder>

The SDK is restored with `vpm resolve project`, or copied from --sdk (a Packages folder that holds com.vrchat.base and
com.vrchat.worlds). --with adds one more package, a folder or a package zip. --optional downloads the packages of
optional-packages.json: AudioLink, LTCGI, and VRC Light Volumes, without which LTCGI's own scripts stop UdonSharp.
Packages are copied, not linked: Unity writes into the packages of the project it opens. The project folder is left
in place.
"""

import argparse
import hashlib
import io
import json
import re
import shutil
import subprocess
import sys
import urllib.request
import zipfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
PACKAGE_NAME = "io.github.y0f.asoyon"
SDK = ("com.vrchat.base", "com.vrchat.worlds")
EXPECTED = ("Asoyon.Core", "Asoyon.Runtime", "Asoyon.Authoring", "Asoyon.Editor")
REPORT = "aso-import-check.json"
OPTIONAL = Path(__file__).resolve().parent / "optional-packages.json"

# Runs inside the checked project: compiles UdonSharp and reports the result.
PROBE = r"""
using System;
using System.Collections.Generic;
using System.IO;
using UdonSharp;
using UdonSharp.Compiler;
using UnityEditor;
using UnityEngine;
using VRC.Udon;

public static class AsoImportCheck
{
    [Serializable]
    private class Report
    {
        public bool udonSharpError;
        public List<string> assemblies = new List<string>();
        public List<string> programs = new List<string>();
        public List<string> unbuilt = new List<string>();
    }

    private static string Serialized(string programPath)
    {
        return "Assets/SerializedUdonPrograms/" + AssetDatabase.AssetPathToGUID(programPath) + ".asset";
    }

    public static void Run()
    {
        Report report = new Report();
        foreach (UdonSharpProgramAsset program in UdonSharpProgramAsset.GetAllUdonSharpPrograms())
        {
            string path = AssetDatabase.GetAssetPath(program);
            if (path.StartsWith("Packages/io.github.y0f.asoyon/")) report.programs.Add(path);
        }
        // UdonSharp writes no program at all when any script of the project fails. What an earlier compile left is
        // removed, so a program that is there afterwards is one of this compile.
        foreach (string path in report.programs) AssetDatabase.DeleteAsset(Serialized(path));

        UdonSharpCompilerV1.CompileSync(new UdonSharpCompileOptions());
        report.udonSharpError = UdonSharpProgramAsset.AnyUdonSharpScriptHasError();
        foreach (string path in report.programs)
        {
            AbstractSerializedUdonProgramAsset serialized = AssetDatabase.LoadAssetAtPath<AbstractSerializedUdonProgramAsset>(Serialized(path));
            if (serialized == null || serialized.RetrieveProgram() == null) report.unbuilt.Add(path);
        }
        foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            string name = assembly.GetName().Name;
            if (name.StartsWith("Asoyon")) report.assemblies.Add(name);
        }
        File.WriteAllText("aso-import-check.json", JsonUtility.ToJson(report, true));
        EditorApplication.Exit(0);
    }
}
"""


def copy(source, to):
    shutil.copytree(source, to, ignore=shutil.ignore_patterns(".git"))


def package_name(text):
    return json.loads(text.decode("utf-8-sig"))["name"]


def unzip(data, packages, expected=""):
    """Extracts a package zip, which holds package.json at its root, into Packages/<its name>."""
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        name = package_name(archive.read("package.json"))
        if expected and name != expected:
            raise SystemExit(f"error: the zip holds {name}, not {expected}")
        archive.extractall(packages / name)


def fetch(entry, packages):
    with urllib.request.urlopen(entry["url"], timeout=120) as response:
        data = response.read()
    digest = hashlib.sha256(data).hexdigest()
    if digest != entry["sha256"]:
        raise SystemExit(f"error: {entry['url']} has SHA-256 {digest}, expected {entry['sha256']}")
    unzip(data, packages, entry["name"])


def prepare(project, zip_path, sdk, extra, optional=()):
    if project.exists() and any(project.iterdir()):
        raise SystemExit(f"error: {project} is not empty")
    packages = project / "Packages"
    packages.mkdir(parents=True)
    (project / "Assets" / "Editor").mkdir(parents=True)
    for name in ("manifest.json", "vpm-manifest.json"):
        shutil.copy(REPO_ROOT / "Packages" / name, packages / name)
    # These settings hold the SDK's scripting defines, which packages such as AudioLink need to compile.
    shutil.copytree(REPO_ROOT / "ProjectSettings", project / "ProjectSettings")
    (project / "Assets" / "Editor" / "AsoImportCheck.cs").write_text(PROBE, encoding="utf-8")

    if sdk:
        for name in SDK:
            copy(Path(sdk) / name, packages / name)
    else:
        subprocess.run(["vpm", "resolve", "project", str(project)], check=True)
    for source in map(Path, extra):
        if source.is_file():
            unzip(source.read_bytes(), packages)
        else:
            copy(source, packages / package_name((source / "package.json").read_bytes()))
    for entry in optional:
        fetch(entry, packages)

    with zipfile.ZipFile(zip_path) as archive:
        archive.extractall(packages / PACKAGE_NAME)


def launch(unity, project, log_name, *arguments):
    return subprocess.run([unity, "-batchmode", "-nographics", "-quit", "-projectPath", str(project),
                           "-logFile", str(project / log_name), *arguments]).returncode


def udonsharp_errors(log):
    """UdonSharp's error lines, split into those of the package and those of other packages."""
    lines = sorted(set(re.findall(r"^\[<color=#FF00FF>UdonSharp</color>\] (.*\(\d+,\d+\): .*)$", log, re.MULTILINE)))
    own = [line for line in lines if line.startswith(f"Packages/{PACKAGE_NAME}/")]
    return own, [line for line in lines if line not in own]


def judge(project, exit_code, log):
    own, foreign = udonsharp_errors(log)
    problems = sorted(set(re.findall(r"^(?!\[<color).*error CS\d+.*$", log, re.MULTILINE)))[:20] + own[:20]
    if exit_code != 0:
        problems.append(f"Unity exited with code {exit_code}")
    report_path = project / REPORT
    if not report_path.is_file():
        return problems + ["the project did not compile far enough to run the check"]

    report = json.loads(report_path.read_text(encoding="utf-8"))
    # One failing script stops UdonSharp for all, so an error in another package, such as LTCGI without VRC Light Volumes, leaves asoyon unchecked.
    problems += [f"UdonSharp stopped outside the package, so the package was not compiled: {line}" for line in foreign[:20]]
    if report["udonSharpError"] and not own and not foreign:
        problems.append("UdonSharp reports a compile error")
    for path in report["unbuilt"]:
        problems.append(f"UdonSharp wrote no program for {path}")
    for name in report["assemblies"]:
        if ".Tests" in name:
            problems.append(f"test assembly {name} is in the release")
    for name in EXPECTED:
        if name not in report["assemblies"]:
            problems.append(f"assembly {name} is missing")
    for path in report["programs"]:
        if "/Tests/" in path:
            problems.append(f"test program asset {path} is in the release")
    if not report["programs"]:
        problems.append("no program asset of the package was found")
    return problems


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--zip", required=True)
    parser.add_argument("--unity", required=True, help="path of the Unity 2022.3 editor")
    parser.add_argument("--project", required=True, help="a folder that does not exist yet or is empty")
    parser.add_argument("--sdk", default="", help="a Packages folder to copy the VRChat SDK from, instead of vpm")
    parser.add_argument("--with", dest="extra", action="append", default=[], help="another package to add, a folder or a zip")
    parser.add_argument("--optional", action="store_true", help=f"download and add the packages of {OPTIONAL.name}")
    args = parser.parse_args(argv)

    project = Path(args.project).resolve()
    optional = json.loads(OPTIONAL.read_text(encoding="utf-8")) if args.optional else []
    prepare(project, Path(args.zip), args.sdk, args.extra, optional)
    # On the first start the SDK copies its UdonSharp scripts into Assets. They compile only on the next start, which is the check.
    launch(args.unity, project, "setup.log")
    exit_code = launch(args.unity, project, "import.log", "-executeMethod", "AsoImportCheck.Run")
    log_path = project / "import.log"
    log = log_path.read_text(encoding="utf-8", errors="replace") if log_path.is_file() else ""
    problems = judge(project, exit_code, log)
    for problem in problems:
        print(f"error: {problem}", file=sys.stderr)
    if not problems:
        report = json.loads((project / REPORT).read_text(encoding="utf-8"))
        print(f"ok: {len(report['assemblies'])} assemblies ({', '.join(sorted(report['assemblies']))}), {len(report['programs'])} program assets")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
