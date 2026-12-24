# asoyon by y0f (jonathan)
"""The codes of the log with their levels and keys."""

import tomllib
from pathlib import Path

# Written by the scenario panel of the test world. codes.toml holds the codes of the player, and a test compares it with AsoK.
MARKERS = {code: {"level": "I", "keys": ["n"], "by": "the client on which the button was pressed"} for code in ("TEST.BEGIN", "TEST.END")}
CODES = tomllib.loads(Path(__file__).with_name("codes.toml").read_text(encoding="utf-8"))


def problem(event):
    """What is wrong with the code, level or keys of a parsed line, or None."""
    code = CODES.get(event.code) or MARKERS.get(event.code)
    if code is None:
        return "unknown code"
    if event.level not in code["level"] and event.level != "V":
        return f"level {event.level} instead of {code['level']}"
    missing = [key for key in code["keys"] if key not in event.fields]
    if missing:
        return "without " + ", ".join(missing)
    extra = [key for key in event.fields if key not in code["keys"] and key not in code.get("optional", ())]
    return "with " + ", ".join(extra) if extra else None
