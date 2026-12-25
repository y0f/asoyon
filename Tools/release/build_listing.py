#!/usr/bin/env python3
# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Builds the VPM listing, the index.json that the VRChat Creator Companion reads.

    python Tools/release/build_listing.py --repository y0f/asoyon --out _site/index.json
    python Tools/release/build_listing.py --dist dist --out dist/index.json

The first form collects the package.json that build_release.py attached to every published GitHub release, so the
listing needs no committed state. The second checks the output of build_release.py against its zip and lists that one
version, without the network.
"""

import argparse
import hashlib
import io
import json
import os
import re
import sys
import urllib.request
import zipfile
from pathlib import Path
from urllib.parse import urlsplit

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_release import PACKAGE_NAME, SEMVER  # noqa: E402

LISTING = {
    "name": "asoyon",
    "id": PACKAGE_NAME,
    "url": "https://y0f.github.io/asoyon/index.json",
    "author": "y0f (jonathan)",
}
ENTRY = "package.json"
API = "https://api.github.com"
SHA256 = re.compile(r"^[0-9a-f]{64}$")


class ListingError(Exception):
    pass


def check_entry(entry, where):
    """The fields a listing entry needs. Returns the name of its zip."""
    if not isinstance(entry, dict) or entry.get("name") != PACKAGE_NAME:
        raise ListingError(f"{where}: name is not {PACKAGE_NAME}")
    version = str(entry.get("version", ""))
    if not SEMVER.match(version):
        raise ListingError(f"{where}: version is not a semantic version")
    zip_name = f"{PACKAGE_NAME}-{version}.zip"
    url = urlsplit(str(entry.get("url", "")))
    if url.scheme != "https" or not url.netloc or url.path.rsplit("/", 1)[-1] != zip_name:
        raise ListingError(f"{where}: url is not an https address of {zip_name}")
    if not SHA256.match(str(entry.get("zipSHA256", ""))):
        raise ListingError(f"{where}: zipSHA256 is not a SHA-256 in lower case")
    return zip_name


def release_entry(release, read):
    """The entry of one GitHub release, or None when the release is a draft or holds no package.json."""
    tag = release.get("tag_name", "")
    assets = {asset["name"]: asset for asset in release.get("assets", [])}
    if release.get("draft") or ENTRY not in assets:
        return None
    try:
        entry = json.loads(read(assets[ENTRY]).decode("utf-8-sig"))
    except ValueError as error:
        raise ListingError(f"release {tag}: {ENTRY} is not JSON: {error}") from error
    zip_name = check_entry(entry, f"release {tag}")
    if zip_name not in assets:
        raise ListingError(f"release {tag}: {zip_name} is not attached")
    if entry["url"] != assets[zip_name]["browser_download_url"]:
        raise ListingError(f"release {tag}: url is not the address of the attached {zip_name}")
    # GitHub records the hash of an asset when it is uploaded. Older assets have none.
    digest = assets[zip_name].get("digest")
    if digest and digest != "sha256:" + entry["zipSHA256"]:
        raise ListingError(f"release {tag}: zipSHA256 is not the hash of the attached {zip_name}")
    return entry


def listing(entries):
    versions = {}
    for entry in entries:
        if entry["version"] in versions:
            raise ListingError(f"version {entry['version']} is released twice")
        versions[entry["version"]] = entry
    # A package is listed only once it has a version, as the generator of VRChat does.
    return {**LISTING, "packages": {PACKAGE_NAME: {"versions": versions}} if versions else {}}


def from_releases(releases, read):
    entries = (release_entry(release, read) for release in releases)
    return listing([entry for entry in entries if entry is not None])


def from_dist(dist):
    """The listing of one build, after checking that the entry describes the zip beside it."""
    dist = Path(dist)
    entry = json.loads((dist / ENTRY).read_text(encoding="utf-8"))
    zip_name = check_entry(entry, str(dist / ENTRY))
    data = (dist / zip_name).read_bytes()
    if hashlib.sha256(data).hexdigest() != entry["zipSHA256"]:
        raise ListingError(f"zipSHA256 is not the hash of {zip_name}")
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        if ENTRY not in archive.namelist():
            raise ListingError(f"{zip_name} has no {ENTRY} at its root")
        manifest = json.loads(archive.read(ENTRY).decode("utf-8"))
    if {**manifest, "zipSHA256": entry["zipSHA256"]} != entry:
        raise ListingError(f"{ENTRY} differs from the one in {zip_name}")
    return listing([entry])


class _Redirect(urllib.request.HTTPRedirectHandler):
    # An asset is served from another host, by a signed address that refuses a second authorization.
    def redirect_request(self, request, fp, code, msg, headers, newurl):
        new = super().redirect_request(request, fp, code, msg, headers, newurl)
        if new is not None and urlsplit(newurl).hostname != urlsplit(request.full_url).hostname:
            new.remove_header("Authorization")
        return new


def _get(url, accept, token):
    headers = {"Accept": accept, "X-GitHub-Api-Version": "2022-11-28", "User-Agent": "asoyon-listing"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    opener = urllib.request.build_opener(_Redirect)
    with opener.open(urllib.request.Request(url, headers=headers), timeout=60) as response:
        return response.read()


def fetch_releases(repository, token):
    releases, page = [], 1
    while True:
        batch = json.loads(_get(f"{API}/repos/{repository}/releases?per_page=100&page={page}",
                                "application/vnd.github+json", token))
        releases += batch
        if len(batch) < 100:
            return releases
        page += 1


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("--repository", help="owner/name on GitHub; reads its releases, with GH_TOKEN when it is set")
    source.add_argument("--dist", help="a folder written by build_release.py")
    parser.add_argument("--out", required=True, help="the file to write, index.json")
    args = parser.parse_args(argv)
    try:
        if args.dist:
            result = from_dist(args.dist)
        else:
            token = os.environ.get("GH_TOKEN") or os.environ.get("GITHUB_TOKEN") or ""
            result = from_releases(fetch_releases(args.repository, token),
                                   lambda asset: _get(asset["url"], "application/octet-stream", token))
    except (ListingError, OSError, ValueError) as error:
        print(f"error: {error}", file=sys.stderr)
        return 1
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(result, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    versions = result["packages"].get(PACKAGE_NAME, {}).get("versions", {})
    print(f"{len(versions)} versions in {out.as_posix()}" + (": " + ", ".join(versions) if versions else ""))
    return 0


if __name__ == "__main__":
    sys.exit(main())
