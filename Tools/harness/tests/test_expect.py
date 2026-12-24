import tomllib
import unittest

from asoharness.expect import FAIL, HOLD, PASS, WAIT, ExpectationError, evaluate, parse

from .synth import timeline


def scenario(text):
    return parse(tomllib.loads('name = "t"\n' + text))


def statuses(report):
    return {result.step.id: result.status for result in report.results}


class Parse(unittest.TestCase):
    def test_defaults(self):
        scn = scenario('[[step]]\ncode = "A.B"\n[[step]]\ncode = "A.C"\nmax = 3\n[[step]]\ncode = "A.D"\ncount = 2')
        self.assertEqual(["s1", "s2", "s3"], [step.id for step in scn.steps])
        self.assertEqual([(1, None), (0, 3), (2, 2)], [(step.min, step.max) for step in scn.steps])
        self.assertEqual((1, 120.0, "all"), (scn.clients, scn.timeout_s, scn.steps[0].on))

    def test_ordered_chains_the_steps_that_must_match(self):
        scn = scenario(
            'ordered = true\n[[step]]\nid = "a"\ncode = "A.A"\n[[step]]\nid = "no"\ncode = "A.X"\nmax = 0\n'
            '[[step]]\nid = "b"\ncode = "A.B"\n[[step]]\nid = "c"\ncode = "A.C"\nafter = "a"'
        )
        self.assertEqual([None, "a", "a", "a"], [step.after for step in scn.steps])
        scn = scenario('ordered = true\n[[step]]\nid = "a"\ncode = "A.A"\n[[step]]\nid = "b"\ncode = "A.B"\n[[step]]\ncode = "A.C"')
        self.assertEqual([None, "a", "b"], [step.after for step in scn.steps])

    def test_rejected(self):
        cases = {
            "no steps": "",
            "unknown top key": 'colour = 1\n[[step]]\ncode = "A.B"',
            "unknown step key": '[[step]]\ncode = "A.B"\nwithn = 3',
            "empty step": '[[step]]\nid = "a"',
            "bad regex": "[[step]]\nmatch = '('",
            "bad field regex": '[[step]]\nfields = { a = "(" }',
            "bad field range": '[[step]]\nfields = { a = [3, 1] }',
            "bad field type": '[[step]]\nfields = { a = 3 }',
            "count with min": '[[step]]\ncode = "A.B"\ncount = 1\nmin = 1',
            "min above max": '[[step]]\ncode = "A.B"\nmin = 3\nmax = 2',
            "negative": '[[step]]\ncode = "A.B"\nmin = -1',
            "bool as number": '[[step]]\ncode = "A.B"\nmin = true',
            "float as number": '[[step]]\ncode = "A.B"\nwithin = 1.5',
            "duplicate id": '[[step]]\nid = "a"\ncode = "A.B"\n[[step]]\nid = "a"\ncode = "A.B"',
            "reserved id": '[[step]]\nid = "all"\ncode = "A.B"',
            "client id": '[[step]]\nid = "c2"\ncode = "A.B"',
            "unknown scope": '[[step]]\ncode = "A.B"\non = "host"',
            "alias bound later": '[[step]]\ncode = "A.B"\non = "x"\n[[step]]\ncode = "A.B"\nas = "x"',
            "except on a client": '[[step]]\ncode = "A.B"\non = "c1"\nexcept = "c2"',
            "unknown except": '[[step]]\ncode = "A.B"\nexcept = "x"',
            "alias taken": '[[step]]\ncode = "A.B"\nas = "x"\n[[step]]\ncode = "A.B"\nas = "x"',
            "alias on a forbid": '[[step]]\ncode = "A.B"\nmax = 0\nas = "x"',
            "after a later step": '[[step]]\ncode = "A.B"\nafter = "b"\n[[step]]\nid = "b"\ncode = "A.B"',
            "after itself": '[[step]]\nid = "a"\ncode = "A.B"\nafter = "a"',
            "after a forbid": '[[step]]\nid = "a"\ncode = "A.B"\nmax = 0\n[[step]]\ncode = "A.B"\nafter = "a"',
            "before a forbid": '[[step]]\nid = "a"\ncode = "A.B"\nmax = 0\n[[step]]\ncode = "A.B"\nbefore = "a"',
            "within without anchor": '[[step]]\ncode = "A.B"\nwithin = 5',
            "delay without anchor": '[[step]]\ncode = "A.B"\ndelay = 5',
            "within below delay": '[[step]]\nid = "a"\ncode = "A.B"\n[[step]]\ncode = "A.B"\nafter = "a"\ndelay = 9\nwithin = 5',
            "same not a list": '[[step]]\ncode = "A.B"\nsame = 3',
            "clients zero": 'clients = 0\n[[step]]\ncode = "A.B"',
            "timeout type": 'timeout_s = "x"\n[[step]]\ncode = "A.B"',
        }
        for label, text in cases.items():
            with self.subTest(label):
                with self.assertRaises(ExpectationError):
                    scenario(text)

    def test_name_is_required(self):
        with self.assertRaises(ExpectationError):
            parse({"step": [{"code": "A.B"}]})

    def test_within_without_anchor_is_allowed_with_begin(self):
        scenario("begin = 'TEST\\.BEGIN'\n[[step]]\ncode = \"A.B\"\nwithin = 5")


class Matching(unittest.TestCase):
    def check(self, step_text, fields, want):
        scn = scenario("[[step]]\n" + step_text)
        tl = timeline(("c1", 0, "LOAD.FAIL", fields))
        self.assertEqual(want, evaluate(scn, tl, final=True).verdict, step_text)

    def test_code_match_and_fields(self):
        fields = {"cls": "6", "err": "-120", "host": "a.example#1f"}
        cases = (
            ('code = "LOAD.FAIL"', PASS),
            ('code = "LOAD.FAI"', FAIL),
            ("match = '^I LOAD\\.FAIL t=0 p=Main cls=6 '", PASS),
            ("match = 'cls=7'", FAIL),
            ('code = "LOAD.FAIL"\nmatch = "cls=6"\nfields = { err = [-200, 200] }', PASS),
            ('fields = { err = [-119, 200] }', FAIL),
            ('fields = { err = [-120, -120] }', PASS),
            ('fields = { host = [0, 9] }', FAIL),
            ('fields = { cls = "6|7" }', PASS),
            ('fields = { cls = "" }', FAIL),
            ('fields = { host = "a\\\\.example" }', FAIL),
            ('fields = { host = "a\\\\.example#.*" }', PASS),
            ('fields = { missing = ".*" }', FAIL),
            ('fields = { p = "Main", level = "I", code = "LOAD\\\\..*" }', PASS),
            ('fields = { p = "Other" }', FAIL),
        )
        for text, want in cases:
            self.check(text, fields, want)


class Scopes(unittest.TestCase):
    ROWS = (("c1", 0, "A.X"), ("c2", 10, "A.X"), ("c2", 20, "A.X"), ("c1", 30, "A.Y"))

    def verdict(self, step_text, rows=None, clients=("c1", "c2", "c3")):
        scn = scenario("[[step]]\n" + step_text)
        return evaluate(scn, timeline(*(rows or self.ROWS), clients=clients), final=True)

    def test_table(self):
        cases = (
            ('code = "A.X"', FAIL),
            ('code = "A.X"\nexcept = "c3"', PASS),
            ('code = "A.X"\non = "any"', PASS),
            ('code = "A.X"\non = "any"\ncount = 3', PASS),
            ('code = "A.X"\non = "any"\nmax = 2', FAIL),
            ('code = "A.X"\non = "any"\nmin = 4', FAIL),
            ('code = "A.X"\non = "one"', FAIL),
            ('code = "A.Y"\non = "one"', PASS),
            ('code = "A.X"\non = "one"\nexcept = "c1"\ncount = 2', PASS),
            ('code = "A.Z"\non = "one"', FAIL),
            ('code = "A.X"\non = "c2"\ncount = 2', PASS),
            ('code = "A.X"\non = "c1"\ncount = 2', FAIL),
            ('code = "A.X"\non = "c3"\nmax = 0', PASS),
            ('code = "A.X"\non = "c4"\nmax = 0', FAIL),
            ('code = "A.Z"\nmax = 0', PASS),
            ('code = "A.X"\nmax = 1', FAIL),
            ('code = "A.X"\nmax = 2', PASS),
        )
        for text, want in cases:
            with self.subTest(text):
                self.assertEqual(want, self.verdict(text).verdict)

    def test_counts_and_reasons(self):
        report = self.verdict('code = "A.X"')
        self.assertEqual({"c1": 1, "c2": 2, "c3": 0}, report.results[0].counts)
        self.assertEqual("missing on c3 0/1", report.results[0].reason)
        self.assertIn("matched on c1, c2", self.verdict('code = "A.X"\non = "one"').results[0].reason)
        self.assertIn("at most 1 allowed: c2 +20ms I A.X", self.verdict('code = "A.X"\nmax = 1').results[0].reason)

    def test_alias_follows_the_client_that_matched(self):
        text = (
            '[[step]]\nid = "take"\ncode = "AUTH.TAKEOVER"\non = "one"\nas = "heir"\n'
            '[[step]]\nid = "become"\ncode = "AUTH.BECOME"\non = "heir"\nafter = "take"\nwithin = 100\n'
            '[[step]]\nid = "others"\ncode = "AUTH.BECOME"\nexcept = "heir"\nmax = 0\n'
        )
        good = timeline(("c2", 0, "AUTH.TAKEOVER"), ("c2", 50, "AUTH.BECOME"), ("c1", 60, "A.B"))
        report = evaluate(scenario(text), good, final=True)
        self.assertEqual((PASS, {"heir": "c2"}), (report.verdict, report.aliases))
        late = timeline(("c2", 0, "AUTH.TAKEOVER"), ("c2", 150, "AUTH.BECOME"), ("c1", 60, "A.B"))
        self.assertEqual({"take": PASS, "become": FAIL, "others": PASS}, statuses(evaluate(scenario(text), late, final=True)))
        both = timeline(("c2", 0, "AUTH.TAKEOVER"), ("c2", 50, "AUTH.BECOME"), ("c1", 60, "AUTH.BECOME"))
        self.assertEqual({"take": PASS, "become": PASS, "others": FAIL}, statuses(evaluate(scenario(text), both, final=True)))
        nobody = timeline(("c1", 60, "A.B"))
        report = evaluate(scenario(text), nobody, final=True)
        self.assertEqual({"take": FAIL, "become": FAIL, "others": FAIL}, statuses(report))
        self.assertEqual("client `heir` is not known", report.results[1].reason)

    def test_required_client_count(self):
        scn = scenario('clients = 3\n[[step]]\ncode = "A.X"\non = "any"')
        tl = timeline(*self.ROWS)
        self.assertEqual(WAIT, evaluate(scn, tl).verdict)
        report = evaluate(scn, tl, final=True)
        self.assertEqual((FAIL, "2 of 3 clients have logged"), (report.verdict, report.reason))


class Windows(unittest.TestCase):
    ORDER = '[[step]]\nid = "a"\ncode = "A.A"\n[[step]]\nid = "b"\ncode = "A.B"\nafter = "a"\n'

    def test_after_needs_the_order(self):
        cases = (
            ((("c1", 0, "A.A"), ("c1", 10, "A.B")), PASS),
            ((("c1", 0, "A.B"), ("c1", 10, "A.A")), FAIL),
            ((("c1", 0, "A.A"), ("c2", 10, "A.B")), PASS),
            ((("c2", 10, "A.B"), ("c1", 20, "A.A")), FAIL),
            ((("c1", 5, "A.A"), ("c1", 5, "A.B")), PASS),
            ((("c1", 5, "A.B"), ("c1", 5, "A.A")), FAIL),
        )
        for rows, want in cases:
            with self.subTest(rows=rows):
                scn = scenario(self.ORDER.replace('code = "A.A"', 'code = "A.A"\non = "any"') + 'on = "any"')
                self.assertEqual(want, evaluate(scn, timeline(*rows), final=True).verdict)

    def test_after_all_waits_for_the_last_client(self):
        scn = scenario(self.ORDER)
        rows = (("c1", 0, "A.A"), ("c1", 10, "A.B"), ("c2", 20, "A.A"), ("c2", 30, "A.B"))
        report = evaluate(scn, timeline(*rows), final=True)
        self.assertEqual((FAIL, "missing on c1 0/1"), (report.verdict, report.results[1].reason))

    def test_after_on_one_client_is_file_order_when_the_clock_steps_back(self):
        scn = scenario(self.ORDER)
        self.assertEqual(PASS, evaluate(scn, timeline(("c1", 1000, "A.A"), ("c1", 997, "A.B")), final=True).verdict)
        self.assertEqual(FAIL, evaluate(scn, timeline(("c1", 997, "A.B"), ("c1", 1000, "A.A")), final=True).verdict)

    def test_same_pattern_twice_needs_two_lines(self):
        text = '[[step]]\nid = "a"\ncode = "A.A"\n[[step]]\nid = "b"\ncode = "A.A"\nafter = "a"\n'
        self.assertEqual(FAIL, evaluate(scenario(text), timeline(("c1", 0, "A.A")), final=True).verdict)
        self.assertEqual(PASS, evaluate(scenario(text), timeline(("c1", 0, "A.A"), ("c1", 0, "A.A")), final=True).verdict)

    def test_delay_and_within(self):
        text = self.ORDER + "delay = 100\nwithin = 200\n"
        for t, want in ((99, FAIL), (100, PASS), (200, PASS), (201, FAIL)):
            with self.subTest(t=t):
                tl = timeline(("c1", 1000, "A.A"), ("c1", 1000 + t, "A.B"))
                self.assertEqual(want, evaluate(scenario(text), tl, final=True).verdict)

    def test_window_across_the_clock_wrap(self):
        text = self.ORDER + "within = 500\n"
        tl = timeline(("c1", 2147483600, "A.A"), ("c1", -2147483600, "A.B"))
        self.assertEqual(PASS, evaluate(scenario(text), tl, final=True).verdict)

    def test_before(self):
        text = (
            '[[step]]\nid = "a"\ncode = "A.A"\non = "any"\n[[step]]\nid = "z"\ncode = "A.Z"\non = "any"\nafter = "a"\n'
            '[[step]]\nid = "no"\ncode = "A.X"\nafter = "a"\nbefore = "z"\nmax = 0\n'
        )
        cases = (
            ((("c1", 0, "A.X"), ("c1", 10, "A.A"), ("c1", 20, "A.Z"), ("c1", 30, "A.X")), PASS),
            ((("c1", 10, "A.A"), ("c1", 15, "A.X"), ("c1", 20, "A.Z")), FAIL),
            ((("c1", 10, "A.A"), ("c2", 15, "A.X"), ("c1", 20, "A.Z")), FAIL),
            ((("c1", 10, "A.A"), ("c1", 20, "A.Z"), ("c2", 20, "A.X")), PASS),
            ((("c1", 10, "A.A"), ("c1", 20, "A.X"), ("c1", 20, "A.Z")), FAIL),
        )
        for rows, want in cases:
            with self.subTest(rows=rows):
                self.assertEqual(want, evaluate(scenario(text), timeline(*rows), final=True).verdict)

    def test_span_counts_one_burst(self):
        text = '[[step]]\ncode = "REQ.SEND"\non = "any"\ncount = 3\nspan = 2000\n'
        burst = [("c1", 0, "REQ.SEND"), ("c2", 900, "REQ.SEND"), ("c1", 2000, "REQ.SEND")]
        self.assertEqual(PASS, evaluate(scenario(text), timeline(*burst, ("c2", 2001, "REQ.SEND")), final=True).verdict)
        self.assertEqual(FAIL, evaluate(scenario(text), timeline(*burst[:2], ("c2", 2001, "REQ.SEND")), final=True).verdict)
        self.assertEqual(FAIL, evaluate(scenario(text), timeline(*burst, ("c2", 1999, "REQ.SEND")), final=True).verdict)

    def test_gaps(self):
        rows = (("c1", 0, "LOAD.GRANT"), ("c2", 100, "LOAD.GRANT"), ("c1", 5250, "LOAD.GRANT"), ("c2", 5350, "LOAD.GRANT"))
        cases = (
            ("min_gap = 5250", PASS),
            ("max_gap = 5250", PASS),
            ("max_gap = 5249", FAIL),
            ("min_gap = 5251", FAIL),
            ('on = "any"\nmin_gap = 100', PASS),
            ('on = "any"\nmin_gap = 101', FAIL),
            ('on = "any"\nmax_gap = 5149', FAIL),
        )
        for extra, want in cases:
            with self.subTest(extra):
                scn = scenario('[[step]]\ncode = "LOAD.GRANT"\n' + extra)
                self.assertEqual(want, evaluate(scn, timeline(*rows), final=True).verdict)

    def test_same(self):
        text = '[[step]]\ncode = "MEDIA.ADVANCE"\nsame = ["media"]\n'
        cases = (
            (({"media": "7"}, {"media": "7"}), PASS),
            (({"media": "7"}, {"media": "8"}), FAIL),
            (({"media": "7"}, {}), FAIL),
        )
        for (one, two), want in cases:
            with self.subTest(two=two):
                tl = timeline(("c1", 0, "MEDIA.ADVANCE", one), ("c2", 5, "MEDIA.ADVANCE", two))
                self.assertEqual(want, evaluate(scenario(text), tl, final=True).verdict)

    def test_begin_and_end_cut_the_run(self):
        text = "begin = 'TEST\\.BEGIN'\nend = 'TEST\\.END'\n" + '[[step]]\ncode = "A.X"\non = "any"\ncount = 1\nwithin = 100\n'
        rows = [
            ("c1", 0, "A.X"), ("c1", 10, "TEST.BEGIN"), ("c1", 20, "TEST.END"),
            ("c1", 1000, "TEST.BEGIN"), ("c2", 1050, "A.X"), ("c1", 2000, "TEST.END"), ("c1", 2010, "A.X"),
        ]
        self.assertEqual(PASS, evaluate(scenario(text), timeline(*rows), final=True).verdict)
        self.assertEqual(FAIL, evaluate(scenario(text), timeline(*rows[:4], ("c2", 1101, "A.X"), rows[5]), final=True).verdict)
        self.assertEqual(WAIT, evaluate(scenario(text), timeline(rows[0])).verdict)
        report = evaluate(scenario(text), timeline(rows[0]), final=True)
        self.assertEqual((FAIL, "the begin pattern has not matched"), (report.verdict, report.reason))


class Live(unittest.TestCase):
    """Verdicts while the logs still grow."""

    def test_progress_of_a_bounded_step(self):
        scn = scenario('[[step]]\nid = "a"\ncode = "A.A"\n[[step]]\nid = "b"\ncode = "A.B"\nafter = "a"\nwithin = 100\n')
        self.assertEqual({"a": WAIT, "b": WAIT}, statuses(evaluate(scn, timeline(clients=["c1"]), now=None)))
        started = timeline(("c1", 0, "A.A"))
        self.assertEqual((WAIT, {"a": PASS, "b": WAIT}), self.both(evaluate(scn, started, now=100)))
        self.assertEqual((FAIL, {"a": PASS, "b": FAIL}), self.both(evaluate(scn, started, now=101)))
        self.assertEqual(PASS, evaluate(scn, timeline(("c1", 0, "A.A"), ("c1", 40, "A.B")), now=41).verdict)

    def test_a_limit_holds_until_its_window_closes(self):
        scn = scenario('[[step]]\nid = "a"\ncode = "A.A"\n[[step]]\nid = "b"\ncode = "A.B"\nafter = "a"\nwithin = 100\ncount = 1\n')
        one = timeline(("c1", 0, "A.A"), ("c1", 40, "A.B"))
        self.assertEqual((WAIT, {"a": PASS, "b": HOLD}), self.both(evaluate(scn, one, now=100)))
        self.assertEqual(PASS, evaluate(scn, one, now=101).verdict)
        two = timeline(("c1", 0, "A.A"), ("c1", 40, "A.B"), ("c1", 50, "A.B"))
        self.assertEqual(FAIL, evaluate(scn, two, now=51).verdict)

    def test_an_unbounded_limit_holds_until_the_end(self):
        scn = scenario('[[step]]\nid = "no"\ncode = "SYNC.GAVE_UP"\nmax = 0\n')
        quiet = timeline(("c1", 0, "A.A"))
        self.assertEqual((WAIT, {"no": HOLD}), self.both(evaluate(scn, quiet, now=10**9)))
        self.assertEqual(PASS, evaluate(scn, quiet, final=True).verdict)
        self.assertEqual(FAIL, evaluate(scn, timeline(("c1", 0, "SYNC.GAVE_UP")), now=1).verdict)

    def test_span_closes_the_step(self):
        scn = scenario('[[step]]\ncode = "MEDIA.ADVANCE"\ncount = 1\nspan = 500\n')
        tl = timeline(("c1", 0, "MEDIA.ADVANCE"), ("c2", 30, "MEDIA.ADVANCE"))
        self.assertEqual(WAIT, evaluate(scn, tl, now=500).verdict)
        self.assertEqual(PASS, evaluate(scn, tl, now=501).verdict)

    def test_before_closes_the_step(self):
        scn = scenario(
            '[[step]]\nid = "z"\ncode = "A.Z"\n[[step]]\nid = "max"\ncode = "LOAD.GRANT"\nbefore = "z"\nmax = 4\n'
        )
        self.assertEqual({"z": WAIT, "max": HOLD}, statuses(evaluate(scn, timeline(("c1", 0, "LOAD.GRANT")), now=50)))
        tl = timeline(("c1", 0, "LOAD.GRANT"), ("c1", 60, "A.Z"))
        self.assertEqual({"z": PASS, "max": HOLD}, statuses(evaluate(scn, tl, now=60)))
        self.assertEqual(PASS, evaluate(scn, tl, now=61).verdict)

    def test_end_waits_for_the_late_lines_of_another_client(self):
        scn = scenario("end = 'TEST\\.END'\n" + '[[step]]\ncode = "MEDIA.ADVANCE"\n')
        early = timeline(("c1", 0, "MEDIA.ADVANCE"), ("c1", 50, "TEST.END"), clients=["c1", "c2"])
        self.assertEqual(WAIT, evaluate(scn, early).verdict)
        self.assertEqual(WAIT, evaluate(scn, early, now=50).verdict)
        self.assertEqual(FAIL, evaluate(scn, early, now=51).verdict)
        self.assertEqual(FAIL, evaluate(scn, early, final=True).verdict)
        late = timeline(("c1", 0, "MEDIA.ADVANCE"), ("c1", 50, "TEST.END"), ("c2", 20, "MEDIA.ADVANCE"))
        self.assertEqual(PASS, evaluate(scn, late, now=50).verdict)
        limit = scenario("end = 'TEST\\.END'\n" + '[[step]]\ncode = "MEDIA.ADVANCE"\ncount = 1\n')
        self.assertEqual(WAIT, evaluate(limit, late, now=50).verdict)
        self.assertEqual(PASS, evaluate(limit, late, now=51).verdict)

    @staticmethod
    def both(report):
        return report.verdict, statuses(report)


if __name__ == "__main__":
    unittest.main()
