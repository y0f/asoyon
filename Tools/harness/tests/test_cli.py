import contextlib
import io
import json
import tempfile
import threading
import time
import unittest
from pathlib import Path

from asoharness.cli import EXIT_FAIL, EXIT_PASS, EXIT_USAGE, main

from .synth import vrchat_line, write_log

SCENARIO = """
name = "skip race"
procedure = "Press skip on both clients."
clients = 2
timeout_s = 5

[[step]]
id = "pressed"
code = "REQ.SEND"
span = 2000

[[step]]
id = "one-advance"
code = "MEDIA.ADVANCE"
count = 1
after = "pressed"
within = 300
note = "one track is skipped"
"""

GOOD = (
    [(1000, "REQ.SEND", {"kind": "9"}), (1100, "MEDIA.ADVANCE")],
    [(1010, "REQ.SEND", {"kind": "9"}), (1120, "MEDIA.ADVANCE")],
)
BAD = (GOOD[0] + [(1200, "MEDIA.ADVANCE")], GOOD[1])


class Cli(unittest.TestCase):
    def setUp(self):
        holder = tempfile.TemporaryDirectory()
        self.addCleanup(holder.cleanup)
        self.dir = Path(holder.name)
        self.logs = self.dir / "logs"
        self.logs.mkdir()
        self.scenario = self.dir / "scenario.toml"
        self.scenario.write_text(SCENARIO)

    def write(self, runs, day=1):
        paths = []
        for index, rows in enumerate(runs):
            paths.append(self.logs / f"output_log_2026-01-0{day}_00-00-0{index}.txt")
            write_log(paths[-1], rows)
        return paths

    def run_cli(self, *argv):
        out = io.StringIO()
        code = main([str(arg) for arg in argv], out)
        return code, out.getvalue()

    def test_check_passes(self):
        self.write(GOOD)
        code, text = self.run_cli("check", self.scenario, self.logs)
        self.assertEqual(EXIT_PASS, code, text)
        self.assertIn("PASS  pressed      all  c1=1 c2=1", text)
        self.assertTrue(text.rstrip().endswith("PASS: skip race: 2 steps passed"), text)

    def test_check_fails_with_the_offending_line_and_the_note(self):
        first, second = self.write(BAD)
        code, text = self.run_cli("check", self.scenario, first, second)
        self.assertEqual(EXIT_FAIL, code)
        self.assertIn("FAIL  one-advance  all  c1=2 c2=1  2 matches, at most 1 allowed: c1 +200ms I MEDIA.ADVANCE t=1200 p=Main", text)
        self.assertIn("one track is skipped", text)
        self.assertIn(f"c1 = {first.name}", text)

    def test_check_takes_the_newest_logs_of_a_directory(self):
        self.write(BAD, day=1)
        self.write(GOOD, day=2)
        self.assertEqual(EXIT_PASS, self.run_cli("check", self.scenario, self.logs)[0])
        self.assertEqual(EXIT_FAIL, self.run_cli("check", self.scenario, self.logs, "--clients", "4")[0])

    def test_missing_client(self):
        first, _ = self.write(GOOD)
        code, text = self.run_cli("check", self.scenario, first)
        self.assertEqual(EXIT_FAIL, code)
        self.assertIn("1 of 2 clients have logged", text)

    def test_strict_fails_on_a_malformed_line(self):
        first, _ = self.write(GOOD)
        with open(first, "a") as handle:
            handle.write("2026.01.02 03:04:05 Debug      -  [asoyon] I REQ.SEND p=Main\n")
        code, text = self.run_cli("check", self.scenario, self.logs)
        self.assertEqual(EXIT_PASS, code)
        self.assertIn("malformed: c1 line 9: I REQ.SEND p=Main", text)
        code, text = self.run_cli("check", self.scenario, self.logs, "--strict")
        self.assertEqual(EXIT_FAIL, code)
        self.assertIn("FAIL: skip race: 1 malformed lines", text)

    def test_check_reads_a_utf16_capture(self):
        first, second = self.write(GOOD)
        second.write_bytes(b"\xff\xfe" + second.read_bytes().decode().encode("utf-16-le"))
        code, text = self.run_cli("check", self.scenario, first, second, "--strict")
        self.assertEqual(EXIT_PASS, code, text)

    def test_since_drops_the_lines_before_the_last_match(self):
        earlier = [(-5000, "REQ.SEND"), (-4000, "MEDIA.START")]
        paths = self.write([earlier + GOOD[0], GOOD[1]])
        self.assertEqual(EXIT_FAIL, self.run_cli("check", self.scenario, *paths)[0])
        code, text = self.run_cli("check", self.scenario, *paths, "--since", r"MEDIA\.START")
        self.assertEqual(EXIT_PASS, code, text)
        code, text = self.run_cli("check", self.scenario, *paths, "--since", "NO.SUCH")
        self.assertEqual(EXIT_FAIL, code)
        self.assertIn("the begin pattern has not matched", text)
        self.assertEqual(EXIT_USAGE, self.run_cli("check", self.scenario, *paths, "--since", "(")[0])

    def marked(self):
        """A run between the marks of board 4, with a skip before Begin, one after End and the marks of another board."""
        self.scenario.write_text(SCENARIO.replace("clients = 2", "clients = 2\npanel = 4"))
        first = [(-9000, "REQ.SEND"), (-8000, "MEDIA.ADVANCE"), (-7000, "TEST.BEGIN", {"n": 4}), (-6000, "TEST.BEGIN", {"n": 14}),
                 *GOOD[0], (2000, "TEST.END", {"n": 41}), (3000, "TEST.END", {"n": 4}), (3500, "MEDIA.ADVANCE")]
        return self.write([first, GOOD[1]])

    def test_check_counts_what_lies_between_begin_and_end_of_the_board(self):
        paths = self.marked()
        code, text = self.run_cli("check", self.scenario, *paths)
        self.assertEqual(EXIT_PASS, code, text)

    def test_check_counts_every_line_of_a_log_without_the_board(self):
        self.scenario.write_text(SCENARIO.replace("clients = 2", "clients = 2\npanel = 4"))
        self.write(GOOD)
        self.assertEqual(EXIT_PASS, self.run_cli("check", self.scenario, self.logs)[0])
        self.write(BAD, day=2)
        self.assertEqual(EXIT_FAIL, self.run_cli("check", self.scenario, self.logs)[0])

    def test_watch_waits_for_the_board(self):
        paths = self.marked()
        fast = ("--from-start", "--poll", "0.01", "--slack-ms", "0", "--timeout", "0.2")
        code, text = self.run_cli("watch", self.scenario, self.logs, *fast)
        self.assertEqual(EXIT_PASS, code, text)
        self.assertIn("Lines count from Begin", text)
        for path in paths:
            path.write_bytes(path.read_bytes().replace(b"TEST.BEGIN", b"TEST.OTHER"))
        code, text = self.run_cli("watch", self.scenario, self.logs, *fast)
        self.assertEqual(EXIT_FAIL, code)
        self.assertIn("the begin pattern has not matched", text)
        self.write(GOOD)
        code, text = self.run_cli("watch", self.scenario, self.logs, *fast, "--no-panel")
        self.assertEqual(EXIT_PASS, code, text)

    def test_strict_dump_knows_the_marks(self):
        self.write([[(1000, "TEST.BEGIN", {"n": 4}), (2000, "TEST.END", {"n": 4})]])
        self.assertEqual(EXIT_PASS, self.run_cli("dump", self.logs, "--strict")[0])
        self.write([[(1000, "TEST.BEGIN")]])
        self.assertEqual(EXIT_FAIL, self.run_cli("dump", self.logs, "--strict")[0])

    def test_json_and_verbose(self):
        self.write(BAD)
        code, text = self.run_cli("check", self.scenario, self.logs, "--json")
        data = json.loads(text)
        self.assertEqual(("fail", EXIT_FAIL), (data["verdict"], code))
        self.assertEqual(["pass", "fail"], [step["status"] for step in data["steps"]])
        self.assertEqual({"c1": 2, "c2": 1}, data["steps"][1]["counts"])
        self.assertEqual(3, len(data["steps"][1]["matches"]))
        _, text = self.run_cli("check", self.scenario, self.logs, "-v")
        self.assertIn("        c2 +120ms I MEDIA.ADVANCE t=1120 p=Main", text)

    def test_usage_errors(self):
        broken = self.dir / "broken.toml"
        broken.write_text('name = "x"\n[[step]]\ncode = "A.B"\nafter = "nowhere"\n')
        invalid = self.dir / "invalid.toml"
        invalid.write_text("name = ")
        both = self.dir / "both.toml"
        both.write_text(SCENARIO.replace("clients = 2", "clients = 2\npanel = 4\nbegin = 'A'"))
        for argv in (
            ("check", broken, self.logs),
            ("check", invalid, self.logs),
            ("check", both, self.logs),
            ("check", self.dir / "absent.toml", self.logs),
            ("check", self.scenario, self.dir / "absent.txt"),
            ("watch", self.scenario, self.dir / "absent"),
            ("dump", self.logs, "--grep", "("),
        ):
            with self.subTest(argv=argv), contextlib.redirect_stderr(io.StringIO()) as err:
                self.assertEqual(EXIT_USAGE, self.run_cli(*argv)[0])
                self.assertTrue(err.getvalue().startswith("error: "))

    def test_dump_merges_by_server_time(self):
        self.write(GOOD)
        code, text = self.run_cli("dump", self.logs, "--grep", "MEDIA|kind=9")
        self.assertEqual(EXIT_PASS, code)
        self.assertEqual(
            [
                "c1 +0ms I REQ.SEND t=1000 p=Main kind=9",
                "c2 +10ms I REQ.SEND t=1010 p=Main kind=9",
                "c1 +100ms I MEDIA.ADVANCE t=1100 p=Main",
                "c2 +120ms I MEDIA.ADVANCE t=1120 p=Main",
            ],
            text.splitlines(),
        )

    def test_watch_from_start(self):
        self.write(GOOD)
        code, text = self.run_cli("watch", self.scenario, self.logs, "--from-start", "--poll", "0.01", "--slack-ms", "0")
        self.assertEqual(EXIT_PASS, code, text)
        self.assertIn("Press skip on both clients.", text)

    def test_watch_sees_lines_written_while_it_runs(self):
        old = self.write(BAD, day=1)
        paths = [self.logs / f"output_log_2026-01-02_00-00-0{index}.txt" for index in range(2)]

        def clients():
            time.sleep(0.15)
            for rows in zip(*GOOD):
                for path, (t, code, *rest) in zip(paths, rows):
                    with open(path, "ab") as handle:
                        handle.write((vrchat_line(t, code, **(rest[0] if rest else {})) + "\r\n").encode())
                time.sleep(0.05)

        writer = threading.Thread(target=clients)
        writer.start()
        try:
            code, text = self.run_cli("watch", self.scenario, self.logs, "--poll", "0.01", "--slack-ms", "0", "-v")
        finally:
            writer.join()
        self.assertEqual(EXIT_PASS, code, text)
        self.assertNotIn(old[0].name, text)
        self.assertIn(f"c1 = {paths[0].name}", text)

    def test_watch_times_out(self):
        self.write(GOOD)
        started = time.monotonic()
        code, text = self.run_cli("watch", self.scenario, self.logs, "--timeout", "0.1", "--poll", "0.01")
        self.assertEqual(EXIT_FAIL, code)
        self.assertLess(time.monotonic() - started, 3)
        self.assertIn("FAIL: skip race: 2 of 2 steps failed (timed out)", text)


if __name__ == "__main__":
    unittest.main()
