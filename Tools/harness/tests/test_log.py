import unittest

from asoharness.log import Malformed, Timeline, delta_ms, parse_line


class ParseLine(unittest.TestCase):
    def test_vrchat_line(self):
        event = parse_line("2026.12.23 10:32:01 Debug      -  [asoyon] W SYNC.GAVE_UP t=-2147483648 p=Main tol=5000 host=a.example#1f2e\r")
        self.assertEqual(("W", "SYNC.GAVE_UP", -2147483648, "Main"), (event.level, event.code, event.t, event.player))
        self.assertEqual({"tol": "5000", "host": "a.example#1f2e"}, event.fields)
        self.assertEqual("W SYNC.GAVE_UP t=-2147483648 p=Main tol=5000 host=a.example#1f2e", event.text)
        self.assertEqual("Main", event.get("p"))
        self.assertEqual("SYNC.GAVE_UP", event.get("code"))
        self.assertIsNone(event.get("absent"))

    def test_bare_and_logcat_lines(self):
        for line in (
            "[asoyon] I LOAD.GRANT t=12 p=Screen_2",
            "12-23 10:32:01.123  4242  4260 I Unity   : [asoyon] I LOAD.GRANT t=12 p=Screen_2",
        ):
            with self.subTest(line=line):
                event = parse_line(line)
                self.assertEqual(("LOAD.GRANT", 12, "Screen_2", {}), (event.code, event.t, event.player, event.fields))

    def test_empty_value_and_equals_in_value(self):
        event = parse_line("[asoyon] V NET.BYTES t=1 p=P title= q=a=b")
        self.assertEqual({"title": "", "q": "a=b"}, event.fields)

    def test_foreign_lines(self):
        for line in ("", "2026.12.23 10:32:01 Debug      -  [Behaviour] OnPlayerJoined x", "[Asoyon] I A.B t=1 p=P"):
            with self.subTest(line=line):
                self.assertIsNone(parse_line(line))

    def test_malformed(self):
        for text in (
            "Created 3 UdonSharp assets.",
            "X SYNC.SEEK t=1 p=P",
            "I sync.seek t=1 p=P",
            "I SYNCSEEK t=1 p=P",
            "I SYNC.SEEK p=P t=1",
            "I SYNC.SEEK t=1.5 p=P",
            "I SYNC.SEEK t=1 p=",
            "I SYNC.SEEK t=1 p=P stray",
            "I SYNC.SEEK t=1 p=P a=1 a=2",
            "I SYNC.SEEK t=1 p=P t=2",
            "I SYNC.SEEK t=1 p=P  a=1",
        ):
            with self.subTest(text=text):
                with self.assertRaises(Malformed):
                    parse_line("[asoyon] " + text)


class Clock(unittest.TestCase):
    def test_delta_wraps_like_int32_milliseconds(self):
        cases = (
            (5, 3, 2),
            (3, 5, -2),
            (-2147483648, 2147483647, 1),
            (2147483647, -2147483648, -1),
            (-2147483000, 2147483000, 1296),
            (0, 0, 0),
        )
        for now, then, want in cases:
            with self.subTest(now=now, then=then):
                self.assertEqual(want, delta_ms(now, then))

    def test_timeline_is_continuous_across_the_wrap(self):
        timeline = Timeline()
        lines = (("c1", 2147483000), ("c2", 2147483600), ("c1", -2147483296), ("c3", 2147482900))
        for number, (client, t) in enumerate(lines, 1):
            timeline.feed(client, number, f"[asoyon] I A.B t={t} p=P")
        self.assertEqual([0, 600, 1000, -100], [event.rel for event in timeline.events])
        self.assertEqual([1, 1, 2, 1], [event.seq for event in timeline.events])
        self.assertEqual(["c1", "c2", "c3"], timeline.clients)

    def test_a_clock_step_back_does_not_reorder_one_client(self):
        timeline = Timeline()
        for number, (client, t) in enumerate((("c1", 1000), ("c1", 997), ("c2", 990), ("c1", 1004)), 1):
            timeline.feed(client, number, f"[asoyon] I A.B t={t} p=P")
        self.assertEqual([0, 0, -10, 4], [event.rel for event in timeline.events])

    def test_timeline_keeps_malformed_lines_apart(self):
        timeline = Timeline()
        self.assertIsNone(timeline.feed("c1", 7, "[asoyon] nonsense"))
        self.assertIsNone(timeline.feed("c1", 8, "unrelated"))
        self.assertEqual([("c1", 7, "nonsense")], timeline.malformed)
        self.assertEqual([], timeline.events)


if __name__ == "__main__":
    unittest.main()
