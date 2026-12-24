import tempfile
import unittest
from pathlib import Path

from asoharness.tail import Follower, LogFile, find_logs, read_all, resolve_logs

from .synth import payload, vrchat_line, write_log


class Temp(unittest.TestCase):
    def setUp(self):
        holder = tempfile.TemporaryDirectory()
        self.addCleanup(holder.cleanup)
        self.dir = Path(holder.name)

    def log(self, stamp):
        return self.dir / f"output_log_{stamp}.txt"


class Files(Temp):
    def test_find_orders_by_start_time_and_ignores_other_files(self):
        for name in ("output_log_2026-01-02_10-00-00.txt", "output_log_2026-01-01_23-00-00.txt", "notes.txt", "output_log.bak"):
            (self.dir / name).write_text("")
        self.assertEqual(
            ["output_log_2026-01-01_23-00-00.txt", "output_log_2026-01-02_10-00-00.txt"],
            [path.name for path in find_logs(self.dir)],
        )

    def test_resolve(self):
        paths = [self.log(f"2026-01-0{day}_00-00-00") for day in (1, 2, 3)]
        for path in paths:
            path.write_text("")
        loose = self.dir / "quest.txt"
        loose.write_text("")
        self.assertEqual(paths[1:], resolve_logs([self.dir], 2))
        self.assertEqual(paths, resolve_logs([self.dir]))
        self.assertEqual([loose, paths[0]], resolve_logs([loose, paths[0]], 1))
        with self.assertRaises(FileNotFoundError):
            resolve_logs([self.dir / "absent.txt"])

    def test_read_all_names_clients_by_position(self):
        first, silent, third = (self.log(f"2026-01-0{day}_00-00-00") for day in (1, 2, 3))
        write_log(first, [(100, "LOAD.GRANT"), (200, "LOAD.READY", {"ms": "100"})])
        silent.write_text("2026.01.02 03:04:05 Debug      -  nothing of ours\n")
        third.write_bytes((vrchat_line(150, "LOAD.GRANT") + "\n" + payload(160, "LOAD.READY")).encode())
        timeline = read_all([first, silent, third])
        self.assertEqual(["c1", "c2", "c3"], timeline.clients)
        self.assertEqual(
            [("c1", 0, 3), ("c1", 100, 7), ("c3", 50, 1), ("c3", 60, 2)],
            [(event.client, event.rel, event.line) for event in timeline.events],
        )


class Tailing(Temp):
    def test_only_complete_lines_are_returned(self):
        path = self.log("a")
        path.write_bytes(b"one\r\ntw")
        log = LogFile(path)
        self.assertEqual([(1, "one")], log.read_new())
        self.assertEqual([], log.read_new())
        with open(path, "ab") as handle:
            handle.write("o\nthr\u00e9e\n".encode())
        self.assertEqual([(2, "two"), (3, "thr\u00e9e")], log.read_new())
        self.assertEqual([], log.flush())

    def test_split_utf8_sequence_and_truncation(self):
        path = self.log("a")
        encoded = "caf\u00e9\n".encode()
        path.write_bytes(encoded[:4])
        log = LogFile(path)
        self.assertEqual([], log.read_new())
        with open(path, "ab") as handle:
            handle.write(encoded[4:])
        self.assertEqual([(1, "caf\u00e9")], log.read_new())
        path.write_bytes(b"new\n")
        self.assertEqual([(2, "new")], log.read_new())

    def test_utf16_and_bom(self):
        text = "\r\n".join((vrchat_line(100, "LOAD.GRANT"), "caf\u00e9", payload(200, "LOAD.READY")))
        for label, data in (
            ("powershell redirect", b"\xff\xfe" + text.encode("utf-16-le")),
            ("big endian", b"\xfe\xff" + text.encode("utf-16-be")),
            ("no bom", text.encode("utf-16-le")),
            ("utf-8 bom", b"\xef\xbb\xbf" + text.encode()),
        ):
            with self.subTest(label):
                path = self.log("a")
                path.write_bytes(data)
                log = LogFile(path)
                self.assertEqual([(1, vrchat_line(100, "LOAD.GRANT")), (2, "caf\u00e9")], log.read_new())
                self.assertEqual([(3, payload(200, "LOAD.READY"))], log.flush())
                self.assertEqual(["LOAD.GRANT", "LOAD.READY"], [event.code for event in read_all([path]).events])

    def test_utf16_split_inside_a_character_and_tailed_from_the_end(self):
        path = self.log("a")
        encoded = b"\xff\xfe" + "one\r\ntwo\r\n".encode("utf-16-le")
        path.write_bytes(encoded[:9])
        log = LogFile(path)
        self.assertEqual([], log.read_new())
        with open(path, "ab") as handle:
            handle.write(encoded[9:])
        self.assertEqual([(1, "one"), (2, "two")], log.read_new())
        tail = LogFile(path, len(encoded))
        with open(path, "ab") as handle:
            handle.write("three\r\n".encode("utf-16-le"))
        self.assertEqual([(1, "three")], tail.read_new())

    def test_missing_file_reads_as_empty(self):
        self.assertEqual([], LogFile(self.log("absent")).read_new())


class Following(Temp):
    def setUp(self):
        super().setUp()
        self.time = 0.0

    def follower(self, **kwargs):
        return Follower(self.dir, clock=lambda: self.time, **kwargs)

    def append(self, path, *rows):
        with open(path, "ab") as handle:
            for t, code in rows:
                handle.write((vrchat_line(t, code) + "\r\n").encode())

    def test_old_lines_are_skipped_and_new_files_are_read_whole(self):
        old = self.log("2026-01-01_00-00-00")
        self.append(old, (5, "A.OLD"))
        follower = self.follower()
        self.assertEqual([], follower.poll())
        self.assertIsNone(follower.now())

        fresh = self.log("2026-01-02_00-00-00")
        self.append(fresh, (1000, "A.NEW"))
        self.append(old, (1010, "A.MORE"))
        self.assertEqual({("c1", "A.MORE"), ("c2", "A.NEW")}, {(e.client, e.code) for e in follower.poll()})
        self.assertEqual({old: "c1", fresh: "c2"}, follower.names)
        self.assertEqual([], follower.poll())

    def test_from_start_rewinds_the_newest_files(self):
        paths = [self.log(f"2026-01-0{day}_00-00-00") for day in (1, 2, 3)]
        for index, path in enumerate(paths):
            self.append(path, (index, "A.OLD"))
        follower = self.follower(from_start=2)
        follower.poll()
        self.assertEqual({paths[1]: "c1", paths[2]: "c2"}, follower.names)

    def test_a_file_without_our_lines_is_no_client(self):
        self.log("2026-01-01_00-00-00").write_text("")
        follower = self.follower()
        self.log("2026-01-02_00-00-00").write_text("2026.01.02 03:04:05 Debug      -  [Behaviour] hello\n")
        self.assertEqual([], follower.poll())
        self.assertEqual([], follower.timeline.clients)

    def test_log_clock_runs_on_between_lines(self):
        path = self.log("2026-01-01_00-00-00")
        path.write_text("")
        follower = self.follower()
        self.append(path, (5000, "A.A"), (5400, "A.B"))
        follower.poll()
        self.assertEqual(400, follower.now())
        self.time = 2.5
        self.assertEqual(2900, follower.now())
        self.assertEqual(-100, follower.now(slack_ms=3000))
        self.append(path, (5100, "A.LATE"))
        follower.poll()
        self.assertEqual(2900, follower.now())


if __name__ == "__main__":
    unittest.main()
