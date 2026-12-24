"""The key table against logs that AsoDiagnostics wrote: AsoDiagnosticsTests records them from simulated clients."""

import io
import tempfile
import unittest
from pathlib import Path

from asoharness.cli import EXIT_FAIL, EXIT_PASS, main
from asoharness.codes import CODES, problem
from asoharness.expect import PASS, evaluate, load
from asoharness.log import parse_line
from asoharness.tail import read_all

from .synth import payload

HERE = Path(__file__).resolve().parent
LOGS = HERE / "logs"
SCENARIOS = HERE.parent / "scenarios"


class Codes(unittest.TestCase):
    def runs(self):
        found = sorted(path for path in LOGS.iterdir() if path.is_dir())
        self.assertTrue(found)
        return found

    def test_every_recorded_line_fits_the_table(self):
        for run in self.runs():
            timeline = read_all(sorted(run.glob("c*.txt")))
            self.assertEqual([], timeline.malformed)
            self.assertTrue(timeline.events)
            for event in timeline.events:
                with self.subTest(run.name, line=event.text):
                    self.assertIsNone(problem(event))

    def test_the_recorded_runs_pass_their_scenario(self):
        judged = 0
        for run in self.runs():
            path = SCENARIOS / f"{run.name}.toml"
            if not path.exists():
                continue
            judged += 1
            with self.subTest(run.name):
                report = evaluate(load(path), read_all(sorted(run.glob("c*.txt"))), final=True)
                self.assertEqual(PASS, report.verdict, [result.reason for result in report.results])
        self.assertEqual(7, judged)

    def test_a_request_is_paired_with_its_result(self):
        for run in self.runs():
            timeline = read_all(sorted(run.glob("c*.txt")))
            for client in timeline.clients:
                events = [e for e in timeline.events if e.client == client]
                sent = {e.fields["id"]: e.fields["kind"] for e in events if e.code == "REQ.SEND"}
                done = [e for e in events if e.code in ("REQ.RESULT", "REQ.REFUSE") and e.fields["id"] != "0"]
                for event in done:
                    with self.subTest(run.name, line=event.text):
                        self.assertEqual(sent.get(event.fields["id"]), event.fields["kind"])

    def test_no_line_holds_a_url(self):
        for path in LOGS.glob("*/*.txt"):
            self.assertNotIn("://", path.read_text(encoding="utf-8"))

    def test_problems_are_named(self):
        cases = {
            "unknown code": payload(1, "FOO.BAR"),
            "level E instead of I": payload(1, "LOAD.STOP", level="E", media=1),
            "without lead, cause": payload(1, "SYNC.SEEK", err=3),
            "with extra": payload(1, "LOAD.STOP", media=1, extra=2),
        }
        for expected, line in cases.items():
            self.assertEqual(expected, problem(parse_line(line)))
        self.assertIsNone(problem(parse_line(payload(1, "LOAD.FAIL", level="W", media=1, **{"class": "PLAYER"}, attempt=1, retry=5000))))

    def test_dump_strict_reports_a_line_that_does_not_fit(self):
        out = io.StringIO()
        logs = sorted((LOGS / "04-skip-race").glob("c*.txt"))
        self.assertEqual(EXIT_PASS, main(["dump", "--strict", *map(str, logs)], out))
        with tempfile.TemporaryDirectory() as folder:
            bad = Path(folder) / "bad.txt"
            bad.write_text(payload(1, "LOAD.STOP") + "\n", encoding="utf-8")
            out = io.StringIO()
            self.assertEqual(EXIT_FAIL, main(["dump", "--strict", str(bad)], out))
            self.assertIn("c1 line 1 without media: I LOAD.STOP", out.getvalue())
            self.assertEqual(EXIT_PASS, main(["dump", str(bad)], io.StringIO()))

    def test_every_code_has_its_entry_complete(self):
        for code, entry in CODES.items():
            with self.subTest(code):
                self.assertLessEqual(set(entry), {"level", "keys", "optional", "by"})
                self.assertTrue(entry["keys"] and entry["by"] and set(entry["level"]) <= set("IWEV"))


if __name__ == "__main__":
    unittest.main()
