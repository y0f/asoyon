"""Every shipped scenario file loads, passes a run that behaves as specified and fails one that does not."""

import unittest
from pathlib import Path

from asoharness.codes import CODES
from asoharness.expect import FAIL, PASS, evaluate, load

from .synth import timeline

SCENARIOS = Path(__file__).resolve().parent.parent / "scenarios"


def each(clients, t, code, **fields):
    return [(client, t + index * 7, code, fields) for index, client in enumerate(clients)]


def spread(clients, count, start, step, code):
    return [(clients[index % len(clients)], start + index * step, code) for index in range(count)]


C3 = ("c1", "c2", "c3")
BLOCKED = {"class": "BLOCKED"}
INSECURE = {"class": "INSECURE"}
LOOP = [row for index in range(100) for row in each(C3, index * 3000, "SYNC.SEEK", cause="WRAP")]

# file -> (clients, rows that pass or {label: rows that pass}, {label: (rows that fail, the step that fails)})
RUNS = {
    "01-join.toml": (
        ["c1"],
        [("c1", 0, "LOAD.GRANT"), ("c1", 900, "LOAD.READY"), ("c1", 1500, "MEDIA.START")],
        {
            "never ready": ([("c1", 0, "LOAD.GRANT")], "ready"),
            "takeover": ([("c1", 0, "LOAD.READY"), ("c1", 10, "AUTH.TAKEOVER")], "no-takeover"),
            "error line": ([("c1", 0, "LOAD.READY"), ("c1", 10, "SUB.ERROR", {"level": "E"})], "no-error"),
        },
    ),
    "02-authority-quits.toml": (
        ["c1", "c2"],
        {
            "vrchat names the heir": [("c2", 20, "AUTH.CLAIM"), ("c2", 1100, "AUTH.BECOME"), ("c2", 9000, "MEDIA.ADVANCE")],
            "heir had to take over": [("c2", 0, "AUTH.TAKEOVER"), ("c2", 20, "AUTH.CLAIM"), ("c2", 1100, "AUTH.BECOME")],
        },
        {
            "two authorities": ([("c2", 1100, "AUTH.BECOME"), ("c1", 1200, "AUTH.BECOME")], "become"),
            "nobody acts": ([("c2", 20, "AUTH.CLAIM"), ("c1", 5, "LOAD.READY")], "become"),
            "takeover repeated": ([("c2", 0, "AUTH.TAKEOVER"), ("c2", 900, "AUTH.TAKEOVER"), ("c2", 1100, "AUTH.BECOME")],
                                  "takeover-once"),
            "double advance": ([("c2", 1100, "AUTH.BECOME"), ("c2", 2000, "MEDIA.ADVANCE"), ("c2", 2100, "MEDIA.ADVANCE")],
                               "one-advance"),
            "gave up": ([("c2", 1100, "AUTH.BECOME"), ("c1", 3000, "SYNC.GAVE_UP", {"level": "W"})], "no-gave-up"),
        },
    ),
    "03-enqueue-burst.toml": (
        C3,
        spread(C3, 8, 0, 250, "REQ.SEND") + spread(C3, 8, 300, 250, "REQ.RESULT"),
        {
            "seven sent": (spread(C3, 7, 0, 250, "REQ.SEND") + spread(C3, 8, 300, 250, "REQ.RESULT"), "sent"),
            "one unanswered": (spread(C3, 8, 0, 250, "REQ.SEND") + spread(C3, 7, 300, 250, "REQ.RESULT"), "answered"),
            "refused": (spread(C3, 8, 0, 250, "REQ.SEND") + spread(C3, 8, 300, 250, "REQ.RESULT")
                        + [("c2", 400, "REQ.REFUSE")], "no-refusal"),
            "event dropped": (spread(C3, 8, 0, 250, "REQ.SEND") + spread(C3, 8, 300, 250, "REQ.RESULT")
                              + [("c1", 500, "KERNEL.INBOX_FULL", {"level": "W"})], "no-drop"),
        },
    ),
    "04-skip-race.toml": (
        C3,
        each(C3, 0, "REQ.SEND", kind="ADVANCE") + [("c1", 400, "MEDIA.ADVANCE")] + each(C3, 2400, "LOAD.READY", media=2),
        {
            "two tracks skipped": (each(C3, 0, "REQ.SEND", kind="ADVANCE") + [("c1", 400, "MEDIA.ADVANCE"), ("c1", 900, "MEDIA.ADVANCE")]
                                   + each(C3, 2400, "LOAD.READY", media=2), "one-advance"),
            "nothing skipped": (each(C3, 0, "REQ.SEND", kind="ADVANCE") + each(C3, 2400, "LOAD.READY", media=2), "one-advance"),
            "one client did not follow": (each(C3, 0, "REQ.SEND", kind="ADVANCE") + [("c1", 400, "MEDIA.ADVANCE")]
                                          + each(C3[:2], 2400, "LOAD.READY", media=2), "next-ready"),
            "one client went elsewhere": (each(C3, 0, "REQ.SEND", kind="ADVANCE") + [("c1", 400, "MEDIA.ADVANCE")]
                                          + each(C3[:2], 2400, "LOAD.READY", media=2) + [("c3", 2400, "LOAD.READY", {"media": 3})], "next-ready"),
            "another request": (each(C3, 0, "REQ.SEND", kind="SEEK") + [("c1", 400, "MEDIA.ADVANCE")]
                                + each(C3, 2400, "LOAD.READY", media=2), "pressed"),
            "one client pressed late": (each(C3[:2], 0, "REQ.SEND", kind="ADVANCE") + [("c3", 2500, "REQ.SEND", {"kind": "ADVANCE"}), ("c1", 400, "MEDIA.ADVANCE")]
                                        + each(C3, 2400, "LOAD.READY", media=2), "pressed"),
        },
    ),
    "05-locked.toml": (
        ["c1"],
        [("c1", 0, "REQ.REFUSE"), ("c1", 900, "REQ.REFUSE")],
        {
            "nothing refused": ([("c1", 0, "REQ.SEND")], "refused"),
            "skip went through": ([("c1", 0, "REQ.REFUSE"), ("c1", 900, "MEDIA.ADVANCE")], "no-advance"),
            "load went through": ([("c1", 0, "REQ.REFUSE"), ("c1", 900, "LOAD.GRANT")], "no-load"),
            "play went through": ([("c1", 0, "REQ.REFUSE"), ("c1", 900, "MEDIA.START")], "no-start"),
        },
    ),
    "06-two-players.toml": (
        C3,
        each(C3, 300, "LOAD.GRANT") + each(C3, 1500, "LOAD.READY") + each(C3, 5549, "LOAD.GRANT") + each(C3, 7000, "LOAD.READY"),
        {
            "loads too close": (each(C3, 300, "LOAD.GRANT") + each(C3, 1500, "LOAD.READY")
                                + each(C3[:2], 5560, "LOAD.GRANT") + [("c3", 5510, "LOAD.GRANT")] + each(C3, 7000, "LOAD.READY"), "grants"),
            "second player never loads": (each(C3, 300, "LOAD.GRANT") + each(C3, 1500, "LOAD.READY"), "grants"),
            "rate limited": (each(C3, 300, "LOAD.GRANT") + each(C3, 5560, "LOAD.GRANT") + [("c1", 5600, "LOAD.FAIL")]
                             + each(C3, 7000, "LOAD.READY") + each(C3, 7100, "LOAD.READY"), "no-rate-limit"),
        },
    ),
    "07-dead-url.toml": (
        C3,
        [row for attempt in range(4) for row in each(C3, attempt * 12000, "LOAD.GRANT") + each(C3, attempt * 12000 + 900, "LOAD.FAIL")]
        + [("c1", 60000, "MEDIA.ADVANCE")] + each(C3, 60400, "LOAD.GRANT") + each(C3, 61500, "LOAD.READY"),
        {
            "reload loop": ([row for attempt in range(5) for row in each(C3, attempt * 6000, "LOAD.GRANT") + each(C3, attempt * 6000 + 900, "LOAD.FAIL")]
                            + [("c1", 60000, "MEDIA.ADVANCE")] + each(C3, 61500, "LOAD.READY"), "no-reload-loop"),
            "playlist stuck": (each(C3, 0, "LOAD.GRANT") + each(C3, 900, "LOAD.FAIL"), "advance"),
            "next entry never ready": (each(C3, 0, "LOAD.GRANT") + each(C3, 900, "LOAD.FAIL") + [("c2", 60000, "MEDIA.ADVANCE")], "next-ready"),
        },
    ),
    "08-untrusted.toml": (
        C3,
        [("c1", 0, "LOAD.FAIL", BLOCKED), ("c2", 800, "LOAD.READY"), ("c3", 900, "LOAD.READY"), ("c1", 70000, "MEDIA.ADVANCE")],
        {
            "media skipped": ([("c1", 0, "LOAD.FAIL", BLOCKED), ("c2", 800, "LOAD.READY"), ("c3", 900, "LOAD.READY")] + each(C3, 12000, "MEDIA.ADVANCE"), "not-skipped"),
            "another failure": ([("c1", 0, "LOAD.FAIL", {"class": "TIMEOUT"}), ("c2", 800, "LOAD.READY")], "blocked"),
            "nobody plays": ([("c1", 0, "LOAD.FAIL", BLOCKED), ("c2", 5, "LOAD.GRANT"), ("c3", 5, "LOAD.GRANT")], "others-play"),
        },
    ),
    "09-seek-storm.toml": (
        C3,
        spread(C3, 20, 0, 500, "REQ.SEND") + spread(C3, 30, 100, 400, "SYNC.SEEK"),
        {
            "gave up": (spread(C3, 20, 0, 500, "REQ.SEND") + [("c3", 9000, "SYNC.GAVE_UP", {"level": "W"})], "no-gave-up"),
            "too few seeks": (spread(C3, 19, 0, 500, "REQ.SEND") + each(C3, 100, "SYNC.SEEK"), "seeks"),
            "seek refused": (spread(C3, 20, 0, 500, "REQ.SEND") + [("c1", 300, "REQ.REFUSE")] + each(C3[1:], 100, "SYNC.SEEK"), "no-refusal"),
        },
    ),
    "10-ab-loop.toml": (
        C3,
        LOOP,
        {
            "double seek in a pass": (LOOP + [("c2", 30500, "SYNC.SEEK", {"cause": "WRAP"})], "passes"),
            "missed pass": ([row for row in LOOP if row[:2] != ("c3", 60014)], "passes"),
            "stopped looping": (LOOP[:120], "passes"),
            "drift, not a pass": (each(C3, 0, "LOAD.READY") + [(*row[:3], {"cause": "DRIFT"}) for row in LOOP], "passes"),
            "gave up": (LOOP + [("c1", 1000, "SYNC.GAVE_UP")], "no-gave-up"),
        },
    ),
    "11-subtitles.toml": (
        C3,
        each(C3, 0, "SUB.LOAD"),
        {
            "one client without": (each(C3[:2], 0, "SUB.LOAD") + [("c3", 0, "LOAD.READY")], "loaded"),
            "error": (each(C3, 0, "SUB.LOAD") + [("c3", 50, "SUB.ERROR")], "no-error"),
        },
    ),
    "14-quest-sleep.toml": (
        ["c1", "c2"],
        {
            "quest wakes as viewer": [("c1", 60000, "AUTH.TAKEOVER"), ("c1", 61100, "AUTH.BECOME"), ("c2", 70000, "LOAD.READY")],
            "quest wakes with a stale owner": [("c1", 60000, "AUTH.TAKEOVER"), ("c1", 61100, "AUTH.BECOME"),
                                               ("c2", 70000, "AUTH.PASSIVE")],
        },
        {
            "quest takes the role back": ([("c1", 60000, "AUTH.TAKEOVER"), ("c1", 61100, "AUTH.BECOME"),
                                           ("c2", 70000, "AUTH.PASSIVE"), ("c2", 76000, "AUTH.RESUME")], "quest-changes-nothing"),
            "quest writes state": ([("c1", 60000, "AUTH.TAKEOVER"), ("c1", 61100, "AUTH.BECOME"),
                                    ("c2", 70100, "NET.SERIALIZE")], "quest-changes-nothing"),
            "pc never acts": ([("c1", 60000, "AUTH.TAKEOVER"), ("c2", 70000, "LOAD.READY")], "become"),
            "no takeover": ([("c1", 0, "LOAD.READY"), ("c2", 70000, "AUTH.PASSIVE")], "takeover"),
        },
    ),
    "15-http-quest.toml": (
        ["c1", "c2"],
        [("c1", 0, "LOAD.GRANT"), ("c2", 10, "LOAD.FAIL", INSECURE), ("c1", 900, "LOAD.READY")],
        {
            "quest issued a load": ([("c1", 0, "LOAD.GRANT"), ("c2", 5, "LOAD.GRANT"), ("c2", 10, "LOAD.FAIL", INSECURE), ("c1", 900, "LOAD.READY")], "no-load-on-quest"),
            "pc failed too": ([("c1", 0, "LOAD.FAIL", INSECURE), ("c2", 10, "LOAD.FAIL", INSECURE)], "insecure"),
            "skipped for the pc": ([("c1", 0, "LOAD.GRANT"), ("c2", 10, "LOAD.FAIL", INSECURE), ("c1", 900, "LOAD.READY"), ("c1", 5000, "MEDIA.ADVANCE")], "not-skipped"),
        },
    ),
    "17-avpro-change-burst.toml": (
        C3,
        each(C3, 0, "LOAD.GRANT") + each(C3, 1200, "LOAD.READY"),
        {
            "reload per change": (each(C3, 0, "LOAD.GRANT") + [("c2", 5300, "LOAD.GRANT")] + each(C3, 6000, "LOAD.READY"), "one-reload"),
            "never ready": (each(C3, 0, "LOAD.GRANT"), "ready"),
            "load failed": (each(C3, 0, "LOAD.GRANT") + [("c1", 300, "LOAD.FAIL")] + each(C3, 1200, "LOAD.READY"), "no-fail"),
        },
    ),
}


def failed(report):
    return {result.step.id: result.reason for result in report.results if result.status == FAIL}


def build(clients, rows):
    rows = sorted(rows, key=lambda row: row[1])
    return timeline(*rows, clients=clients)


class Shipped(unittest.TestCase):
    def test_every_file_has_runs(self):
        self.assertEqual(sorted(RUNS), sorted(path.name for path in SCENARIOS.glob("*.toml")))

    def test_runs(self):
        for name, (clients, good, bad) in RUNS.items():
            scenario = load(SCENARIOS / name)
            for label, rows in (good if isinstance(good, dict) else {"as specified": good}).items():
                with self.subTest(name, run=label):
                    report = evaluate(scenario, build(clients, rows), final=True)
                    self.assertEqual(PASS, report.verdict, failed(report))
            for label, (rows, step) in bad.items():
                with self.subTest(name, run=label):
                    self.assertIn(step, failed(report := evaluate(scenario, build(clients, rows), final=True)), report.reason)

    def test_only_codes_and_keys_of_the_log_contract_are_used(self):
        for path in SCENARIOS.glob("*.toml"):
            for step in load(path).steps:
                with self.subTest(path.name, step=step.id):
                    if step.code is None:
                        self.assertIsNotNone(step.match)
                        self.assertEqual(({}, ()), (step.fields, step.same))
                        continue
                    entry = CODES[step.code]
                    self.assertLessEqual({*step.fields, *step.same}, {*entry["keys"], *entry.get("optional", ())})


if __name__ == "__main__":
    unittest.main()
