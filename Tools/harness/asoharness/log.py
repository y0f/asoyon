# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Parser for the log lines of the player."""

import re
from dataclasses import dataclass, field

PREFIX = "[asoyon] "

_EVENT = re.compile(
    r"(?P<level>[IWEV]) "
    r"(?P<code>[A-Z][A-Z0-9_]*(?:\.[A-Z0-9_]+)+) "
    r"t=(?P<t>-?\d+) "
    r"p=(?P<p>\S+)"
    r"(?P<rest>(?: [A-Za-z_][\w.]*=\S*)*)$"
)
_WRAP = 1 << 32
_HALF = 1 << 31


class Malformed(ValueError):
    """A line that carries the asoyon prefix but not the log format."""


@dataclass
class Event:
    level: str
    code: str
    t: int
    player: str
    fields: dict
    text: str
    client: str = ""
    seq: int = 0
    line: int = 0
    rel: int = 0
    _all: dict = field(default=None, repr=False, compare=False)

    def get(self, key):
        if self._all is None:
            self._all = {**self.fields, "level": self.level, "code": self.code, "t": str(self.t), "p": self.player}
        return self._all.get(key)

    def __str__(self):
        return f"{self.client} +{self.rel}ms {self.text}"


def delta_ms(now, then):
    """now - then for server times that wrap as int32 milliseconds."""
    return (now - then + _HALF) % _WRAP - _HALF


def parse_line(line):
    """Return the Event of a log line, None for a foreign line; raise Malformed for a broken asoyon line."""
    at = line.find(PREFIX)
    if at < 0:
        return None
    text = line[at + len(PREFIX):].rstrip()
    m = _EVENT.match(text)
    if m is None:
        raise Malformed(text)
    t = int(m["t"])
    fields = {}
    for token in m["rest"].split():
        key, _, value = token.partition("=")
        if key in fields or key in ("t", "p"):
            raise Malformed(text)
        fields[key] = value
    return Event(m["level"], m["code"], t, m["p"], fields, text)


class Timeline:
    """The events of all clients on one clock: `rel` is milliseconds of server time since the first event seen,
    never decreasing within one client."""

    def __init__(self):
        self.clients = []
        self.events = []
        self.malformed = []
        self._origin = None
        self._seq = {}
        self._last = {}

    def add_client(self, name):
        if name not in self._seq:
            self._seq[name] = 0
            self.clients.append(name)

    def feed(self, client, lineno, line):
        try:
            event = parse_line(line)
        except Malformed as error:
            self.malformed.append((client, lineno, str(error)))
            return None
        if event is None:
            return None
        self.add_client(client)
        if self._origin is None:
            self._origin = event.t
        self._seq[client] += 1
        event.client, event.seq, event.line = client, self._seq[client], lineno
        # The server clock can step back when it is resynchronised; within one client the file order counts.
        event.rel = self._last[client] = max(delta_ms(event.t, self._origin), self._last.get(client, -_HALF))
        self.events.append(event)
        return event
