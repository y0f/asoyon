"""Synthetic VRChat logs for the tests."""

import datetime

from asoharness.log import Timeline

_START = datetime.datetime(2026, 1, 2, 3, 4, 5)


def payload(t, code, level="I", p="Main", **fields):
    tail = "".join(f" {key}={value}" for key, value in fields.items())
    return f"[asoyon] {level} {code} t={t} p={p}{tail}"


def vrchat_line(t, code, **kwargs):
    stamp = (_START + datetime.timedelta(milliseconds=t % 86_400_000)).strftime("%Y.%m.%d %H:%M:%S")
    return f"{stamp} Debug      -  {payload(t, code, **kwargs)}"


def timeline(*rows, clients=()):
    """rows: (client, t, code[, fields]) in the order the lines were written."""
    out = Timeline()
    for name in clients:
        out.add_client(name)
    for lineno, (client, t, code, *rest) in enumerate(rows, 1):
        assert out.feed(client, lineno, vrchat_line(t, code, **(rest[0] if rest else {}))) is not None
    return out


def write_log(path, rows, noise=True):
    """rows: (t, code[, fields]). Written the way VRChat does: CRLF, blank lines, foreign lines in between."""
    lines = []
    for t, code, *rest in rows:
        if noise:
            lines += ["2026.01.02 03:04:05 Debug      -  [Behaviour] Something unrelated", ""]
        lines += [vrchat_line(t, code, **(rest[0] if rest else {})), ""]
    path.write_bytes("\r\n".join(lines).encode() + b"\r\n")
