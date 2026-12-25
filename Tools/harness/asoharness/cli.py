# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Command line: watch a live run, check finished logs, or dump the merged timeline."""

import argparse
import json
import re
import sys
import time
from pathlib import Path

from .codes import problem
from .expect import FAIL, PASS, ExpectationError, between_marks, evaluate, load
from .tail import Follower, default_log_dir, read_all, resolve_logs

EXIT_PASS, EXIT_FAIL, EXIT_USAGE = 0, 1, 2


def main(argv=None, out=None):
    out = out or sys.stdout
    parser = argparse.ArgumentParser(
        prog="harness.py",
        description="Checks asoyon log lines of one or more VRChat clients against a scenario file. Only reads logs.",
    )
    sub = parser.add_subparsers(dest="command", required=True)

    watch = sub.add_parser("watch", help="tail the logs of the running clients until the scenario passes or fails")
    watch.add_argument("scenario", type=Path)
    watch.add_argument("logs", nargs="?", type=Path, help="log directory (default: the VRChat log directory)")
    watch.add_argument("--from-start", action="store_true",
                       help="read the newest log files (one per expected client) from their start, not only new lines")
    watch.add_argument("--timeout", type=float, metavar="S", help="override timeout_s of the scenario")
    watch.add_argument("--poll", type=float, default=0.5, metavar="S")
    watch.add_argument("--slack-ms", type=int, default=3000,
                       help="how long after a time window a late log write is still awaited (default 3000)")
    watch.add_argument("--no-panel", action="store_true", help="count every line, for a world without the boards of the test world")
    _common(watch)

    check = sub.add_parser("check", help="check finished log files")
    check.add_argument("scenario", type=Path)
    check.add_argument("logs", nargs="*", type=Path,
                       help="log files, one per client, or directories (default: the VRChat log directory)")
    check.add_argument("--clients", type=int, metavar="N",
                       help="log files taken from a directory, newest first (default: clients of the scenario)")
    check.add_argument("--since", metavar="REGEX",
                       help="only lines after the last asoyon line that matches count (replaces `begin` and the board of the scenario)")
    _common(check)

    dump = sub.add_parser("dump", help="print the asoyon lines of several logs as one timeline")
    dump.add_argument("logs", nargs="*", type=Path)
    dump.add_argument("--clients", type=int, metavar="N", help="log files taken from a directory, newest first")
    dump.add_argument("--grep", metavar="REGEX", help="only lines that match")
    dump.add_argument("--strict", action="store_true", help="fail on a line that does not parse or fit codes.toml")

    args = parser.parse_args(argv)
    try:
        return {"watch": _watch, "check": _check, "dump": _dump}[args.command](args, out)
    except (ExpectationError, FileNotFoundError, re.error) as error:
        print(f"error: {error}", file=sys.stderr)
        return EXIT_USAGE


def _common(parser):
    parser.add_argument("--strict", action="store_true", help="fail on an asoyon line that does not parse")
    parser.add_argument("--json", action="store_true", help="print the result as JSON")
    parser.add_argument("-v", "--verbose", action="store_true", help="print the matched lines of every step")


def _watch(args, out):
    scenario = load(args.scenario)
    if not args.no_panel:
        scenario = between_marks(scenario)
    directory = args.logs or default_log_dir()
    if not directory.is_dir():
        raise FileNotFoundError(f"no such log directory: {directory}")
    follower = Follower(directory, from_start=scenario.clients if args.from_start else 0)
    if not args.json:
        print(f"Scenario: {scenario.name}", file=out)
        if scenario.procedure:
            print(scenario.procedure, file=out)
        print(f"Watching {directory}", file=out)
        if scenario.begin is not None and not args.no_panel:
            print("Lines count from Begin on the board of the test world. Without that world, use --no-panel.", file=out)
        out.flush()

    deadline = time.monotonic() + (scenario.timeout_s if args.timeout is None else args.timeout)
    try:
        while True:
            for event in follower.poll():
                if args.verbose and not args.json:
                    print(f"  {event}", file=out, flush=True)
            report = evaluate(scenario, follower.timeline, now=follower.now(args.slack_ms))
            if report.verdict in (PASS, FAIL):
                break
            if time.monotonic() >= deadline:
                report = evaluate(scenario, follower.timeline, final=True)
                report.reason += " (timed out)"
                break
            time.sleep(args.poll)
    except KeyboardInterrupt:
        report = evaluate(scenario, follower.timeline, final=True)
        report.reason += " (interrupted)"
    sources = {name: path.name for path, name in follower.names.items()}
    return _finish(report, follower.timeline, sources, args, out)


def _check(args, out):
    scenario = load(args.scenario)
    if args.since:
        scenario.begin = re.compile(args.since)
    paths = resolve_logs(args.logs or [default_log_dir()], args.clients or scenario.clients)
    timeline = read_all(paths)
    marked = between_marks(scenario)
    if not args.since and marked is not scenario and any(marked.begin.search(event.text) for event in timeline.events):
        scenario = marked
    report = evaluate(scenario, timeline, final=True)
    sources = {f"c{index}": path.name for index, path in enumerate(paths, 1)}
    return _finish(report, timeline, sources, args, out)


def _dump(args, out):
    pattern = re.compile(args.grep) if args.grep else None
    timeline = read_all(resolve_logs(args.logs or [default_log_dir()], args.clients))
    for event in sorted(timeline.events, key=lambda e: (e.rel, e.client, e.seq)):
        if pattern is None or pattern.search(event.text):
            print(event, file=out)
    for client, lineno, text in timeline.malformed:
        print(f"{client} line {lineno} MALFORMED {text}", file=out)
    wrong = [(event, problem(event)) for event in timeline.events if problem(event)] if args.strict else []
    for event, reason in wrong:
        print(f"{event.client} line {event.line} {reason}: {event.text}", file=out)
    return EXIT_FAIL if args.strict and (wrong or timeline.malformed) else EXIT_PASS


def _finish(report, timeline, sources, args, out):
    verdict, reason = report.verdict, report.reason
    if args.strict and timeline.malformed and verdict == PASS:
        verdict, reason = FAIL, f"{len(timeline.malformed)} malformed lines"
    if args.json:
        json.dump(_as_json(report, verdict, reason, timeline, sources), out, indent=2)
        print(file=out)
    else:
        _print(report, verdict, reason, timeline, sources, args.verbose, out)
    return EXIT_PASS if verdict == PASS else EXIT_FAIL


def _print(report, verdict, reason, timeline, sources, verbose, out):
    for name in report.clients:
        alias = [key for key, client in report.aliases.items() if client == name]
        print(f"  {name} = {sources.get(name, '?')}" + (f"  ({', '.join(alias)})" if alias else ""), file=out)
    width = max((len(result.step.id) for result in report.results), default=0)
    for result in report.results:
        step = result.step
        counts = " ".join(f"{client}={count}" for client, count in result.counts.items())
        line = f"  {result.status.upper():4}  {step.id:{width}}  {step.on:3}  {counts}"
        if result.reason:
            line += f"  {result.reason}"
        print(line.rstrip(), file=out)
        if step.note and result.status == FAIL:
            print(f"        {step.note}", file=out)
        if verbose:
            for event in result.events:
                print(f"        {event}", file=out)
    for client, lineno, text in timeline.malformed:
        print(f"  malformed: {client} line {lineno}: {text}", file=out)
    print(f"{verdict.upper()}: {report.scenario.name}: {reason}", file=out)


def _as_json(report, verdict, reason, timeline, sources):
    return {
        "scenario": report.scenario.name,
        "verdict": verdict,
        "reason": reason,
        "clients": {name: sources.get(name) for name in report.clients},
        "aliases": report.aliases,
        "malformed": [{"client": c, "line": n, "text": t} for c, n, t in timeline.malformed],
        "steps": [
            {
                "id": result.step.id,
                "status": result.status,
                "reason": result.reason,
                "counts": result.counts,
                "matches": [{"client": e.client, "line": e.line, "rel": e.rel, "text": e.text} for e in result.events],
            }
            for result in report.results
        ],
    }
