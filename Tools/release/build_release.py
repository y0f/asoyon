#!/usr/bin/env python3
# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Builds the release zip of the asoyon package.

    python Tools/release/build_release.py --version 1.0.0 --repository y0f/asoyon --out dist

Writes <name>-<version>.zip, package.json (the VPM listing entry) and release-notes.md into --out,
and prints name=value lines for the workflow on standard output.
"""

import argparse
import hashlib
import json
import os
import re
import shutil
import sys
import zipfile
from pathlib import Path

PACKAGE_NAME = "io.github.y0f.asoyon"
REPO_ROOT = Path(__file__).resolve().parents[2]
PACKAGE_DIR = REPO_ROOT / "Packages" / PACKAGE_NAME

SEMVER = re.compile(r"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?$")
GUID = re.compile(r"guid: ([0-9a-f]{32})")

# Removed from a release together with their .meta files.
REMOVED = ("Tests", "Editor/Dev")
# Copied from the root of the repository. The GUIDs must stay the same in every release.
FROM_ROOT = {"LICENSE.md": ("LICENSE", "462cc6e1a325d2f48808ce862ca1dcac")}
# Files that refer to other assets by GUID.
REFERRING = {".prefab", ".asset", ".unity", ".mat", ".controller", ".overrideController", ".anim", ".playable", ".shadervariants"}



class ReleaseError(Exception):
    pass


def stage(package_dir, staging):
    """Copies the package and prepares it for release. Returns the GUIDs of what was removed."""
    if staging.exists():
        shutil.rmtree(staging)
    shutil.copytree(package_dir, staging)
    for name, (source, guid) in FROM_ROOT.items():
        shutil.copyfile(REPO_ROOT / source, staging / name)
        (staging / (name + ".meta")).write_text(f"fileFormatVersion: 2\nguid: {guid}\n", encoding="utf-8", newline="\n")

    removed = set()
    for relative in REMOVED:
        target = staging / relative
        meta = staging / (relative + ".meta")
        if target.is_dir():
            for path in target.rglob("*.meta"):
                removed.update(GUID.findall(path.read_text(encoding="utf-8", errors="replace")))
            shutil.rmtree(target)
        if meta.is_file():
            removed.update(GUID.findall(meta.read_text(encoding="utf-8")))
            meta.unlink()

    samples = staging / "Samples"
    if samples.is_dir():
        samples.rename(staging / "Samples~")
    samples_meta = staging / "Samples.meta"
    if samples_meta.is_file():
        samples_meta.unlink()
    return removed


def write_manifest(staging, version, url):
    if not SEMVER.match(version):
        raise ReleaseError(f"'{version}' is not a semantic version")
    path = staging / "package.json"
    manifest = json.loads(path.read_text(encoding="utf-8"))
    manifest["version"] = version
    manifest["url"] = url
    path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    return manifest


def check_manifest(manifest):
    """The rules that hold for the committed manifest and for a released one."""
    problems = []
    if manifest.get("name") != PACKAGE_NAME:
        problems.append(f"name is not {PACKAGE_NAME}")
    if not SEMVER.match(str(manifest.get("version", ""))):
        problems.append("version is not a semantic version")
    if manifest.get("unity") != "2022.3":
        problems.append("unity is not 2022.3")
    if manifest.get("license") != "MPL-2.0":
        problems.append("license is not MPL-2.0")
    if list(manifest.get("vpmDependencies", {})) != ["com.vrchat.worlds"]:
        problems.append("vpmDependencies must hold com.vrchat.worlds and nothing else")
    if manifest.get("dependencies"):
        problems.append("dependencies must be empty: the SDK brings TextMeshPro")
    for key in ("displayName", "description", "author", "changelogUrl", "licensesUrl", "samples"):
        if not manifest.get(key):
            problems.append(f"{key} is missing")
    for key in ("url", "documentationUrl"):
        if key not in manifest:
            problems.append(f"{key} is missing")
    return problems


def _visible(staging):
    """Every path Unity imports: nothing hidden and nothing inside a folder that ends in '~'."""
    found = []
    for root, dirs, files in os.walk(staging):
        dirs[:] = sorted(d for d in dirs if not d.startswith(".") and not d.endswith("~"))
        for name in dirs + sorted(files):
            if not name.startswith("."):
                found.append((Path(root) / name).relative_to(staging).as_posix())
    return found


def check_tree(staging, manifest, removed_guids):
    problems = check_manifest(manifest)

    for relative in REMOVED + ("Samples",):
        for path in (relative, relative + ".meta"):
            if (staging / path).exists():
                problems.append(f"{path} must not be in a release")

    visible = set(_visible(staging))
    for path in sorted(visible):
        if path.endswith(".meta"):
            if path[:-5] not in visible:
                problems.append(f"orphan meta: {path}")
        elif path + ".meta" not in visible:
            problems.append(f"no meta: {path}")

    for path in sorted(visible):
        full = staging / path
        if path.endswith(".asmdef"):
            name = json.loads(full.read_text(encoding="utf-8-sig")).get("name", "")
            if ".Tests" in name:
                problems.append(f"test assembly in a release: {path}")
        elif full.suffix in REFERRING and removed_guids:
            used = set(GUID.findall(full.read_text(encoding="utf-8", errors="replace")))
            for guid in sorted(used & removed_guids):
                problems.append(f"{path} refers to {guid}, which is removed from a release")

    for name in ("package.json", "LICENSE.md", "README.md", "CHANGELOG.md"):
        if not (staging / name).is_file():
            problems.append(f"{name} is missing")

    for sample in manifest.get("samples", []):
        path = sample.get("path", "")
        if not path.startswith("Samples~/"):
            problems.append(f"sample path {path} is not under Samples~")
        elif not (staging / path).is_dir():
            problems.append(f"sample {path} is listed in package.json and is not in the package")
    return problems


def make_zip(staging, zip_path):
    """A zip with package.json at its root. Same input, same bytes: sorted names, one fixed time."""
    names = sorted(p.relative_to(staging).as_posix() for p in staging.rglob("*") if p.is_file())
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for name in names:
            path = staging / name
            info = zipfile.ZipInfo(name, date_time=(1980, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            archive.writestr(info, path.read_bytes())
    return hashlib.sha256(zip_path.read_bytes()).hexdigest()


def release_notes(changelog, version):
    """The body of the '## [version]' section of a Keep a Changelog file."""
    lines = changelog.replace("\r\n", "\n").split("\n")
    start = next((i for i, line in enumerate(lines) if re.match(r"^## \[" + re.escape(version) + r"\]", line)), None)
    if start is None:
        raise ReleaseError(f"CHANGELOG.md has no section '## [{version}]'")
    end = next((i for i in range(start + 1, len(lines)) if lines[i].startswith("## ")), len(lines))
    body = "\n".join(lines[start + 1:end]).strip("\n")
    if not body.strip():
        raise ReleaseError(f"the section '## [{version}]' of CHANGELOG.md is empty")
    return body + "\n"


def build(package_dir, out, version, repository="", tag="", require_notes=True):
    package_dir, out = Path(package_dir), Path(out)
    tag = tag or "v" + version
    zip_name = f"{PACKAGE_NAME}-{version}.zip"
    url = f"https://github.com/{repository}/releases/download/{tag}/{zip_name}" if repository else ""

    out.mkdir(parents=True, exist_ok=True)
    staging = out / PACKAGE_NAME
    removed = stage(package_dir, staging)
    manifest = write_manifest(staging, version, url)
    problems = check_tree(staging, manifest, removed)
    if problems:
        raise ReleaseError("the package is not fit for release:\n  " + "\n  ".join(problems))

    notes = ""
    try:
        notes = release_notes((staging / "CHANGELOG.md").read_text(encoding="utf-8"), version)
    except ReleaseError:
        if require_notes:
            raise
    (out / "release-notes.md").write_text(notes, encoding="utf-8", newline="\n")

    zip_path = out / zip_name
    digest = make_zip(staging, zip_path)
    entry = dict(manifest)
    entry["zipSHA256"] = digest
    (out / "package.json").write_text(json.dumps(entry, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    shutil.rmtree(staging)
    return {"zip": zip_path, "sha256": digest, "url": url, "tag": tag, "version": version}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--version", required=True, help="semantic version, without a leading v")
    parser.add_argument("--repository", default="", help="owner/name on GitHub; empty leaves the url empty (dry run)")
    parser.add_argument("--tag", default="", help="release tag; default v<version>")
    parser.add_argument("--out", default="dist")
    parser.add_argument("--package", default=str(PACKAGE_DIR))
    parser.add_argument("--allow-missing-notes", action="store_true")
    args = parser.parse_args(argv)
    try:
        result = build(args.package, args.out, args.version.removeprefix("v"), args.repository, args.tag,
                       not args.allow_missing_notes)
    except ReleaseError as error:
        print(f"error: {error}", file=sys.stderr)
        return 1
    for key in ("version", "tag", "zip", "sha256", "url"):
        value = result[key]
        print(f"{key}={value.as_posix() if isinstance(value, Path) else value}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
