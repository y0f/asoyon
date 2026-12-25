# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Expectation files: steps of regular expressions over log lines with ordering and time-window constraints."""

import re
import tomllib
from dataclasses import dataclass, field, replace

PASS, FAIL, WAIT, HOLD = "pass", "fail", "wait", "hold"

_SCOPES = ("all", "any", "one")
_CLIENT = re.compile(r"c[1-9]\d*")
_TOP = {"name", "procedure", "clients", "timeout_s", "panel", "begin", "end", "ordered", "step"}
_STEP = {
    "id", "note", "code", "match", "fields", "on", "except", "as", "min", "max", "count",
    "after", "delay", "before", "within", "span", "min_gap", "max_gap", "same",
}


class ExpectationError(ValueError):
    pass


@dataclass
class Step:
    id: str
    note: str = ""
    code: str = None
    match: re.Pattern = None
    fields: dict = field(default_factory=dict)
    on: str = "all"
    exclude: str = None
    bind: str = None
    min: int = 1
    max: int = None
    after: str = None
    delay: int = 0
    before: str = None
    within: int = None
    span: int = None
    min_gap: int = None
    max_gap: int = None
    same: tuple = ()

    def matches(self, event):
        if self.code is not None and event.code != self.code:
            return False
        if self.match is not None and not self.match.search(event.text):
            return False
        for key, want in self.fields.items():
            value = event.get(key)
            if value is None:
                return False
            if isinstance(want, tuple):
                if not re.fullmatch(r"-?\d+", value) or not want[0] <= int(value) <= want[1]:
                    return False
            elif not want.fullmatch(value):
                return False
        return True

    @property
    def open_ended(self):
        """True when a later match can still break a satisfied step."""
        return self.max is not None or self.min_gap is not None or self.max_gap is not None \
            or bool(self.same) or self.on == "one"


@dataclass
class Scenario:
    name: str
    steps: list
    procedure: str = ""
    clients: int = 1
    timeout_s: float = 120.0
    panel: int = None
    begin: re.Pattern = None
    end: re.Pattern = None


@dataclass
class StepResult:
    step: Step
    status: str = WAIT
    reason: str = ""
    counts: dict = field(default_factory=dict)
    events: list = field(default_factory=list)
    first: object = None
    done: object = None


@dataclass
class Report:
    scenario: Scenario
    verdict: str
    reason: str
    results: list
    clients: list
    aliases: dict


def load(path):
    try:
        with open(path, "rb") as handle:
            data = tomllib.load(handle)
    except tomllib.TOMLDecodeError as error:
        raise ExpectationError(f"{path}: {error}") from None
    try:
        return parse(data)
    except ExpectationError as error:
        raise ExpectationError(f"{path}: {error}") from None


def parse(data):
    _known(data, _TOP, "file")
    name = _typed(data, "name", str, None, "file")
    if not name:
        raise ExpectationError("file: `name` is required")
    raw_steps = data.get("step")
    if not isinstance(raw_steps, list) or not raw_steps:
        raise ExpectationError("file: at least one [[step]] is required")
    begin = _regex(data.get("begin"), "file: begin")
    if "panel" in data and ("begin" in data or "end" in data):
        raise ExpectationError("file: `panel` excludes `begin` and `end`")
    ordered = _typed(data, "ordered", bool, False, "file")
    steps, anchors, aliases, previous = [], {}, set(), None
    for index, raw in enumerate(raw_steps):
        step = _step(raw, index, anchors, aliases, begin is not None, previous)
        if ordered and step.min > 0:
            previous = step
        steps.append(step)
        anchors[step.id] = step
        if step.bind:
            aliases.add(step.bind)
    return Scenario(
        name=name,
        steps=steps,
        procedure=_typed(data, "procedure", str, "", "file").strip(),
        clients=_count(data, "clients", 1, "file", least=1),
        timeout_s=float(_typed(data, "timeout_s", (int, float), 120, "file")),
        panel=_count(data, "panel", None, "file"),
        begin=begin,
        end=_regex(data.get("end"), "file: end"),
    )


def between_marks(scenario):
    """The scenario judged by the lines between Begin and End of its board in the test world."""
    if scenario.panel is None:
        return scenario
    begin, end = (re.compile(rf"\bTEST\.{mark} .*\bn={scenario.panel}(?!\d)") for mark in ("BEGIN", "END"))
    return replace(scenario, begin=begin, end=end)


def _step(raw, index, anchors, aliases, has_begin, previous):
    where = f"step {index + 1}"
    if not isinstance(raw, dict):
        raise ExpectationError(f"{where}: not a table")
    step_id = _typed(raw, "id", str, f"s{index + 1}", where)
    where = f"step `{step_id}`"
    _known(raw, _STEP, where)
    if step_id in anchors or step_id in _SCOPES or _CLIENT.fullmatch(step_id):
        raise ExpectationError(f"{where}: the id is taken or reserved")

    step = Step(id=step_id, note=_typed(raw, "note", str, "", where), code=_typed(raw, "code", str, None, where))
    step.match = _regex(raw.get("match"), f"{where}: match")
    for key, want in _typed(raw, "fields", dict, {}, where).items():
        if isinstance(want, str):
            step.fields[key] = _regex(want, f"{where}: fields.{key}")
        elif isinstance(want, list) and len(want) == 2 and all(type(n) is int for n in want) and want[0] <= want[1]:
            step.fields[key] = tuple(want)
        else:
            raise ExpectationError(f"{where}: fields.{key} must be a regular expression or [min, max]")
    if step.code is None and step.match is None and not step.fields:
        raise ExpectationError(f"{where}: needs `code`, `match` or `fields`")

    if "count" in raw:
        if "min" in raw or "max" in raw:
            raise ExpectationError(f"{where}: `count` excludes `min` and `max`")
        step.min = step.max = _count(raw, "count", 0, where)
    else:
        step.max = _count(raw, "max", None, where)
        step.min = _count(raw, "min", 1 if step.max is None else 0, where)
        if step.max is not None and step.min > step.max:
            raise ExpectationError(f"{where}: min exceeds max")

    step.on = _typed(raw, "on", str, "all", where)
    if step.on not in _SCOPES and not _CLIENT.fullmatch(step.on) and step.on not in aliases:
        raise ExpectationError(f"{where}: `on` must be all, any, one, a client (c1, c2, ...) or an alias bound above")
    step.exclude = _typed(raw, "except", str, None, where)
    if step.exclude is not None:
        if step.on not in _SCOPES:
            raise ExpectationError(f"{where}: `except` needs on = all, any or one")
        if not _CLIENT.fullmatch(step.exclude) and step.exclude not in aliases:
            raise ExpectationError(f"{where}: `except` must be a client or an alias bound above")
    step.bind = _typed(raw, "as", str, None, where)
    if step.bind is not None:
        if step.bind in _SCOPES or _CLIENT.fullmatch(step.bind) or step.bind in aliases or step.bind in anchors:
            raise ExpectationError(f"{where}: alias `{step.bind}` is taken or reserved")
        if step.min < 1:
            raise ExpectationError(f"{where}: `as` needs min >= 1")

    step.after = _typed(raw, "after", str, previous.id if previous else None, where)
    step.before = _typed(raw, "before", str, None, where)
    for key, target in (("after", step.after), ("before", step.before)):
        if target is None:
            continue
        if target not in anchors:
            raise ExpectationError(f"{where}: `{key}` must name a step defined above")
        if anchors[target].min < 1:
            raise ExpectationError(f"{where}: `{key}` names step `{target}`, which may match nothing")
    step.delay = _count(raw, "delay", 0, where)
    step.within = _count(raw, "within", None, where)
    if step.after is None and not has_begin and (step.delay or step.within is not None):
        raise ExpectationError(f"{where}: `delay` and `within` need `after`, or a `begin` pattern in the file")
    if step.within is not None and step.within < step.delay:
        raise ExpectationError(f"{where}: within is shorter than delay")

    step.span = _count(raw, "span", None, where)
    step.min_gap = _count(raw, "min_gap", None, where)
    step.max_gap = _count(raw, "max_gap", None, where)
    same = raw.get("same", [])
    if isinstance(same, str):
        same = [same]
    if not isinstance(same, list) or not all(isinstance(key, str) for key in same):
        raise ExpectationError(f"{where}: `same` must be a list of field names")
    step.same = tuple(same)
    return step


def _known(table, allowed, where):
    unknown = sorted(set(table) - allowed)
    if unknown:
        raise ExpectationError(f"{where}: unknown key {', '.join(unknown)}")


def _typed(table, key, kind, default, where):
    value = table.get(key, default)
    if value is not default and (not isinstance(value, kind) or (isinstance(value, bool) and kind is not bool)):
        raise ExpectationError(f"{where}: `{key}` has the wrong type")
    return value


def _count(table, key, default, where, least=0):
    value = table.get(key, default)
    if value is default:
        return value
    if type(value) is not int or value < least:
        raise ExpectationError(f"{where}: `{key}` must be an integer >= {least}")
    return value


def _regex(source, where):
    if source is None:
        return None
    if not isinstance(source, str):
        raise ExpectationError(f"{where} must be a string")
    try:
        return re.compile(source)
    except re.error as error:
        raise ExpectationError(f"{where}: {error}") from None


def _order(event):
    return (event.rel, event.client, event.seq)


def _is_after(event, anchor, delay):
    if event.client == anchor.client and event.seq <= anchor.seq:
        return False
    return event.rel >= anchor.rel + delay


def _is_before(event, anchor):
    if event.client == anchor.client:
        return event.seq < anchor.seq
    return event.rel < anchor.rel


def evaluate(scenario, timeline, now=None, final=False):
    """Check a scenario against the events seen so far.

    `now` is the log clock (same unit as Event.rel); a window counts as closed once `now` has passed it.
    With `final`, nothing more will arrive: open windows close and waiting steps fail.
    """
    events = sorted(timeline.events, key=_order)
    clients = list(timeline.clients)
    begin = None
    if scenario.begin is not None:
        for event in events:
            if scenario.begin.search(event.text):
                begin = event
        if begin is None:
            verdict = FAIL if final else WAIT
            return Report(scenario, verdict, "the begin pattern has not matched", [], clients, {})
        events = [e for e in events if _is_after(e, begin, 0)]
    if scenario.end is not None:
        end = next((e for e in events if scenario.end.search(e.text)), None)
        if end is not None:
            events = [e for e in events if _is_before(e, end)]
            # Another client may not have flushed its lines before the marker yet.
            final = final or (now is not None and now > end.rel)

    results, aliases = {}, {}
    for step in scenario.steps:
        result = _evaluate_step(step, events, clients, results, aliases, begin, now, final)
        results[step.id] = result
        if step.bind and result.first is not None:
            aliases[step.bind] = result.first.client

    ordered = list(results.values())
    failed = [r for r in ordered if r.status == FAIL]
    if failed:
        verdict, reason = FAIL, f"{len(failed)} of {len(ordered)} steps failed"
    elif len(clients) < scenario.clients:
        verdict = FAIL if final else WAIT
        reason = f"{len(clients)} of {scenario.clients} clients have logged"
    elif all(r.status == PASS for r in ordered):
        verdict, reason = PASS, f"{len(ordered)} steps passed"
    else:
        verdict, reason = WAIT, "waiting"
    return Report(scenario, verdict, reason, ordered, clients, aliases)


def _resolve(name, clients, aliases):
    name = aliases.get(name, name)
    return name if name in clients else None


def _evaluate_step(step, events, clients, results, aliases, begin, now, final):
    result = StepResult(step)

    def blocked(reason):
        result.status, result.reason = (FAIL if final else WAIT), reason
        return result

    if step.on in _SCOPES:
        scope = list(clients)
        if step.exclude is not None:
            excluded = _resolve(step.exclude, clients, aliases)
            if excluded is None:
                return blocked(f"client `{step.exclude}` is not known")
            scope.remove(excluded)
    else:
        named = _resolve(step.on, clients, aliases)
        if named is None:
            return blocked(f"client `{step.on}` is not known")
        scope = [named]

    start = begin
    if step.after is not None:
        start = results[step.after].done
        if start is None:
            return blocked(f"step `{step.after}` has not completed")
    stop = results[step.before].first if step.before is not None else None
    limit = start.rel + step.within if step.within is not None else None

    per = {client: [] for client in scope}
    for event in events:
        if event.client not in per or not step.matches(event):
            continue
        if start is not None and not _is_after(event, start, step.delay):
            continue
        if limit is not None and event.rel > limit:
            continue
        if stop is not None and not _is_before(event, stop):
            continue
        per[event.client].append(event)

    result.events = sorted((e for found in per.values() for e in found), key=_order)
    if result.events:
        result.first = result.events[0]
        if step.span is not None:
            burst = result.first.rel + step.span
            limit = burst if limit is None else min(limit, burst)
            per = {client: [e for e in found if e.rel <= limit] for client, found in per.items()}
            result.events = [e for e in result.events if e.rel <= limit]
    result.counts = {client: len(found) for client, found in per.items()}

    pooled = step.on == "any"
    groups = [result.events] if pooled else list(per.values())
    if step.on == "one":
        hit = [client for client, found in per.items() if found]
        if len(hit) > 1:
            result.status, result.reason = FAIL, f"matched on {', '.join(hit)}; expected one client"
            return result
        groups = [per[hit[0]]] if hit else []

    problems = []
    satisfied = bool(groups) or (step.on == "one" and step.min == 0)
    for group in groups:
        if len(group) < step.min:
            satisfied = False
        if step.max is not None and len(group) > step.max:
            problems.append(f"{len(group)} matches, at most {step.max} allowed: {group[step.max]}")
        for earlier, later in zip(group, group[1:]):
            gap = later.rel - earlier.rel
            if step.min_gap is not None and gap < step.min_gap:
                problems.append(f"gap of {gap} ms, at least {step.min_gap} required: {later}")
            if step.max_gap is not None and gap > step.max_gap:
                problems.append(f"gap of {gap} ms, at most {step.max_gap} allowed: {later}")
    for key in step.same:
        values = {event.get(key) for event in result.events}
        if None in values:
            problems.append(f"field `{key}` is missing on a match")
        elif len(values) > 1:
            problems.append(f"field `{key}` differs: {', '.join(sorted(values))}")

    if satisfied and step.min > 0:
        result.done = max((group[step.min - 1] for group in groups), key=_order)

    closed = final
    if not closed and now is not None:
        ends = [bound for bound in (limit, stop.rel if stop is not None else None) if bound is not None]
        closed = bool(ends) and now > min(ends)

    if problems:
        result.status, result.reason = FAIL, "; ".join(problems[:3])
    elif satisfied:
        result.status = PASS if closed or not step.open_ended else HOLD
    elif closed:
        result.status, result.reason = FAIL, _shortfall(step, per, pooled)
    else:
        result.reason = _shortfall(step, per, pooled)
    return result


def _shortfall(step, per, pooled):
    if not per:
        return "no client in scope"
    if pooled:
        return f"{sum(len(found) for found in per.values())} of {step.min} matches"
    if step.on == "one":
        return f"no client matched {step.min} times"
    short = [f"{client} {len(found)}/{step.min}" for client, found in per.items() if len(found) < step.min]
    return "missing on " + ", ".join(short)
