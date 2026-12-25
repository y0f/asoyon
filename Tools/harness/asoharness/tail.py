# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Finding and following VRChat log files. Read-only."""

import codecs
import os
import time
from pathlib import Path

from .log import PREFIX, Timeline

PATTERN = "output_log_*.txt"


def default_log_dir():
    home = Path.home()
    candidates = [
        home / "AppData" / "LocalLow" / "VRChat" / "VRChat",
        home / ".local/share/Steam/steamapps/compatdata/438100/pfx/drive_c/users/steamuser/AppData/LocalLow/VRChat/VRChat",
    ]
    profile = os.environ.get("USERPROFILE")
    if profile:
        candidates.insert(0, Path(profile) / "AppData" / "LocalLow" / "VRChat" / "VRChat")
    return next((path for path in candidates if path.is_dir()), candidates[0])


def find_logs(directory):
    """Log files of a directory, oldest client first (the file name carries the start time)."""
    return sorted(Path(directory).glob(PATTERN), key=lambda path: path.name)


def resolve_logs(paths, newest=None):
    """Expand files and directories to log files; of each directory only the `newest` files, when given."""
    logs = []
    for raw in paths:
        path = Path(raw)
        if path.is_dir():
            found = find_logs(path)
            logs.extend(found[-newest:] if newest else found)
        elif path.is_file():
            logs.append(path)
        else:
            raise FileNotFoundError(f"no such log file or directory: {path}")
    return logs


def _encoding(head):
    """PowerShell 5.1 redirects (`adb logcat > quest.txt`) write UTF-16; VRChat writes UTF-8."""
    if head[:2] == b"\xff\xfe":
        return "utf-16-le"
    if head[:2] == b"\xfe\xff":
        return "utf-16-be"
    if b"\0" in head:
        return "utf-16-le" if head[1:2] == b"\0" else "utf-16-be"
    return "utf-8"


class LogFile:
    """Reads the complete lines appended to one file since the last call."""

    def __init__(self, path, offset=0):
        self.path = Path(path)
        self.offset = offset
        self.lineno = 0
        self._partial = ""
        self._decoder = None

    def read_new(self):
        try:
            size = self.path.stat().st_size
            if size < self.offset:
                self.offset, self._partial, self._decoder = 0, "", None
            if size == self.offset:
                return []
            with open(self.path, "rb") as handle:
                if self._decoder is None:
                    head = handle.read(64)
                    if len(head) < 2:
                        return []
                    encoding = _encoding(head)
                    self._decoder = codecs.getincrementaldecoder(encoding)("replace")
                    if encoding != "utf-8":
                        self.offset -= self.offset % 2
                handle.seek(self.offset)
                chunk = handle.read()
        except OSError:
            return []
        self.offset += len(chunk)
        *lines, self._partial = (self._partial + self._decoder.decode(chunk)).split("\n")
        return [self._number(line) for line in lines]

    def flush(self):
        """The unterminated last line, for a file that will not grow any more."""
        if self._decoder is not None:
            self._partial += self._decoder.decode(b"", final=True)
        if not self._partial:
            return []
        line, self._partial = self._partial, ""
        return [self._number(line)]

    def _number(self, line):
        self.lineno += 1
        return self.lineno, line.removeprefix("\ufeff").rstrip("\r")


def read_all(paths):
    """A timeline of whole files; client c1 is the first path, whether or not it logged anything."""
    timeline = Timeline()
    for index, path in enumerate(paths, 1):
        client = f"c{index}"
        timeline.add_client(client)
        log = LogFile(path)
        for lineno, line in log.read_new() + log.flush():
            timeline.feed(client, lineno, line)
    return timeline


class Follower:
    """Tails every log file of a directory. A file becomes a client with its first asoyon line."""

    def __init__(self, directory, from_start=0, clock=time.monotonic):
        self.directory = Path(directory)
        self.timeline = Timeline()
        self.names = {}
        self._clock = clock
        self._files = {}
        self._last = None
        existing = find_logs(self.directory)
        rewind = set(existing[-from_start:]) if from_start else set()
        for path in existing:
            self._files[path] = LogFile(path, 0 if path in rewind else path.stat().st_size)

    def poll(self):
        """Read what was appended; return the new events."""
        for path in find_logs(self.directory):
            if path not in self._files:
                self._files[path] = LogFile(path)
        fresh = []
        for path, log in self._files.items():
            for lineno, line in log.read_new():
                if PREFIX not in line:
                    continue
                name = self.names.setdefault(path, f"c{len(self.names) + 1}")
                event = self.timeline.feed(name, lineno, line)
                if event is not None:
                    fresh.append(event)
        if fresh:
            newest = max(event.rel for event in fresh)
            running = self.now()
            self._last = (newest if running is None else max(newest, running), self._clock())
        return fresh

    def now(self, slack_ms=0):
        """The log clock: the newest server time seen, advanced by the local time since then."""
        if self._last is None:
            return None
        rel, at = self._last
        return rel + int((self._clock() - at) * 1000) - slack_ms
