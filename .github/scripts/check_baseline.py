#!/usr/bin/env python3
"""Gates 2 to 4 of docs/testing/test-architecture.md, section 10, as a ratchet, and the job summary of the
suite gates (.github/workflows/dotnet-ci.yml, job suite-gates).

  check_baseline.py --baseline docs/testing/baseline.json
      (--measured <file written by Measure baseline --output> | --not-measured REASON)
      [--base-ref REF] [--tests NAME=RESULTS ...] [--summary FILE]

Gate 2 (mutation score, UniTask build: regions none and NOPE_UNITASK), gate 3 (mutation score, region
NOPE_AWAITABLE, measured on the Awaitable double) and gate 4 (line and branch coverage, each build): no runtime
file and build region below its entry in baseline.json. A score is compared as a ratio (killed of mutants,
covered of lines or branches), so a file that grows needs tests for the new code to keep its score. A number
that varied between the runs of the baseline is a range [lowest, highest]; the gate takes the lowest ratio the
baseline allows and the highest the measurement allows, so the noise of the baseline does not fail a PR. A
denominator of 0 in the baseline counts as 100%: a file that had no mutants (or no branches) must kill (or
cover) the ones it gets. An entry that the measurement has and the baseline lacks, or the other way round,
fails too: the file and region list must match, so a new runtime file comes with its baseline entry.

A measured number above the baseline passes, with a notice: regenerate baseline.json in the same PR to raise
the ratchet (docs/testing/README.md, "Gates"). The measurement is uploaded as an artifact, so it can be
compared with a local run.

--base-ref (HEAD^1 in CI: the base branch for a pull request, the previous commit for a push) flags in the job
summary every change that loosens a gate: an entry of baseline.json with a lower ratio or removed, a line added
to docs/testing/not-yet-referenced.*.txt (gate 5) or dotnet/tests/flavor-parity-exceptions.txt (gate 6), a name
removed from dotnet/tests/unity-smoke-tests.json (gate 11), a floor lowered in dotnet/tests/test-floors.json.
These do not fail the job; CONTRIBUTING.md requires an issue labelled needs-approval for each.

--tests NAME=FILE (NUnit XML or TRX, repeatable) adds the test counts of a build to the summary.
--not-measured: the CI measures only a change that touches the runtime, the tests or the tools; for any other
change (documentation, say) the summary shows the baseline, the reason, and the flags.

Exit code 0 when gates 2 to 4 pass, 1 when they fail, 2 when an input cannot be read. Standard library only.
"""
import argparse
import json
import os
import re
import subprocess
import sys
from fractions import Fraction

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import result_names  # noqa: E402

# (label, numerator, denominator)
METRICS = (("mutation score", "killed", "mutants"),
           ("line coverage", "linesCovered", "lines"),
           ("branch coverage", "branchesCovered", "branches"))
BUILDS = (("UniTask build", ("none", "NOPE_UNITASK")), ("Awaitable build", ("NOPE_AWAITABLE",)))
LIST_LINE = re.compile(r"^(?P<name>.+?)\s+#(?P<issue>\d+)\b")
LOOSENING_FILES = {
    "baseline": "docs/testing/baseline.json",
    "unreferenced": ("docs/testing/not-yet-referenced.unitask.txt", "docs/testing/not-yet-referenced.awaitable.txt"),
    "parity": "dotnet/tests/flavor-parity-exceptions.txt",
    "smoke": "dotnet/tests/unity-smoke-tests.json",
    "floors": "dotnet/tests/test-floors.json",
}


def low(value):
    return value[0] if isinstance(value, list) else value


def high(value):
    return value[1] if isinstance(value, list) else value


def gate(metric, region):
    if metric == "mutation score":
        return "gate 3" if region == "NOPE_AWAITABLE" else "gate 2"
    return "gate 4"


def lowest_ratio(entry, num, den):
    """The lowest ratio an entry allows; 0 of 0 is 1 (nothing left to kill or cover)."""
    d = high(entry[den])
    return Fraction(1) if d == 0 else Fraction(low(entry[num]), d)


def highest_ratio(entry, num, den):
    d = low(entry[den])
    return Fraction(1) if d == 0 else Fraction(high(entry[num]), d)


def text(entry, num, den):
    n, d = entry[num], entry[den]
    show = (lambda v: "{}-{}".format(*v) if isinstance(v, list) else str(v))
    percent = "" if high(d) == 0 else " ({:.1f}%)".format(100.0 * low(n) / high(d))
    return "{} of {}{}".format(show(n), show(d), percent)


def read_entries(data, source):
    if not isinstance(data, dict) or not isinstance(data.get("entries"), list):
        raise ValueError("{}: expected an object with 'entries'".format(source))
    entries = {}
    for e in data["entries"]:
        key = (e["file"], e["region"])
        if key in entries:
            raise ValueError("{}: {} ({}) appears twice".format(source, *key))
        entries[key] = e
    return entries


def read_json(path):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def compare(baseline, measured):
    """(problems, notices) of gates 2 to 4."""
    problems, notices = [], []
    for key in sorted(set(baseline) - set(measured)):
        problems.append("{} ({}) has a baseline entry but was not measured: the file or region is gone. "
                        "Regenerate docs/testing/baseline.json (Measure baseline) in this PR".format(*key))
    for key in sorted(set(measured) - set(baseline)):
        problems.append("{} ({}) has no entry in docs/testing/baseline.json. A new runtime file or region comes with "
                        "its baseline: regenerate the file (Measure baseline) in this PR".format(*key))
    for key in sorted(set(baseline) & set(measured)):
        b, m = baseline[key], measured[key]
        for label, num, den in METRICS:
            if highest_ratio(m, num, den) < lowest_ratio(b, num, den):
                problems.append("{}: the {} of {} ({}) fell below its baseline: {} now, baseline {}. {}".format(
                    gate(label, key[1]), label, key[0], key[1], text(m, num, den), text(b, num, den), advice(label, key[1])))
            elif lowest_ratio(m, num, den) > highest_ratio(b, num, den):
                notices.append("{} of {} ({}) is above its baseline: {} now, baseline {}; regenerate baseline.json to raise "
                               "the ratchet".format(label, key[0], key[1], text(m, num, den), text(b, num, den)))
    return problems, notices


def advice(label, region):
    target = "awaitable" if region == "NOPE_AWAITABLE" else "unitask"
    if label == "mutation score":
        return ("Kill the new survivors (in dotnet/: dotnet run -c Release --project tools/Measure -- mutation --target {} "
                "--survivors lists them)".format(target))
    return ("Cover the new code (in dotnet/: dotnet run -c Release --project tools/Measure -- coverage --target {} "
            "--configuration Debug)".format(target))


# --- Summary -----------------------------------------------------------------------------------------------------

def totals(entries, regions, num, den):
    n = sum(low(e[num]) for (f, r), e in entries.items() if r in regions)
    d = sum(high(e[den]) for (f, r), e in entries.items() if r in regions)
    return n, d


def percent(n, d):
    return "–" if d == 0 else "{:.1f}%".format(100.0 * n / d)


def delta(new, old):
    if new[1] == 0 or old[1] == 0:
        return ""
    diff = 100.0 * new[0] / new[1] - 100.0 * old[0] / old[1]
    return "±0.0" if abs(diff) < 0.05 else "{:+.1f}".format(diff)


def test_counts(specs):
    rows = []
    for spec in specs:
        name, _, path = spec.partition("=")
        cases = result_names.read(path)
        passed = sum(1 for c in cases.values() if c.result == "Passed")
        rows.append((name, passed, len(cases)))
    return rows


def summary(baseline, measured, problems, notices, flags, tests, not_measured=None):
    out = ["## Suite gates", ""]
    if measured is None:
        out += ["Mutation score and coverage were not measured: {}. The table shows the baseline.".format(not_measured), ""]
        measured = baseline
    if tests:
        out += ["| Build | Tests passed |", "|---|---:|"]
        out += ["| {} | {} of {} |".format(n, p, t) for n, p, t in tests]
        out.append("")
    out += ["| Build | Mutation score | Line coverage | Branch coverage | Members no test references |",
            "|---|---|---|---|---|"]
    for build, regions in BUILDS:
        cells = []
        for _, num, den in METRICS + (("members", "unreferenced", "members"),):
            now, then = totals(measured, regions, num, den), totals(baseline, regions, num, den)
            if num == "unreferenced":
                cells.append("{} of {} (baseline {} of {})".format(now[0], now[1], then[0], then[1]))
            else:
                cells.append("{} ({} of {}; baseline {}, {})".format(
                    percent(*now), now[0], now[1], percent(*then), delta(now, then) or "–"))
        out.append("| {} ({}) | {} |".format(build, ", ".join(regions), " | ".join(cells)))
    if not not_measured:
        out += ["", "Measured with five coverage runs (the gate takes the highest count of each) and one mutation run; "
                "the baseline holds the lowest of its five runs. "
                "The measurement and the Stryker reports are the artifact `suite-gates-measurement`."]
    sections = (("Gates 2 to 4: below the baseline", problems),
                ("Lowered or loosened by this change (each needs an issue labelled `needs-approval`, CONTRIBUTING.md)", flags),
                ("Above the baseline (regenerate `docs/testing/baseline.json` to raise the ratchet)", notices))
    for title, lines in sections:
        out += ["", "### {} ({})".format(title, len(lines))]
        out += ["- " + line for line in lines[:50]] or ["None."]
        if len(lines) > 50:
            out.append("- … and {} more (see the log)".format(len(lines) - 50))
    return "\n".join(out) + "\n"


# --- What a change loosens ---------------------------------------------------------------------------------------

def git_show(root, ref, path):
    """The file at ref, or None when it did not exist there."""
    r = subprocess.run(["git", "-C", root, "show", "{}:{}".format(ref, path)], capture_output=True, text=True)
    return r.stdout if r.returncode == 0 else None


def list_names(text_):
    return {m.group("name") for m in (LIST_LINE.match(line.strip()) for line in text_.splitlines()
                                      if line.strip() and not line.strip().startswith("//")) if m}


def read_text(root, path):
    try:
        with open(os.path.join(root, path), encoding="utf-8") as fh:
            return fh.read()
    except OSError:
        return None


def loosened(root, ref):
    """Lines for the job summary: what the working tree loosens compared with ref."""
    flags = []

    def pair(path):
        return git_show(root, ref, path), read_text(root, path)

    old, new = pair(LOOSENING_FILES["baseline"])
    if old is not None and new is not None:
        before = read_entries(json.loads(old), ref + ":" + LOOSENING_FILES["baseline"])
        after = read_entries(json.loads(new), LOOSENING_FILES["baseline"])
        for key in sorted(set(before) - set(after)):
            flags.append("baseline.json: the entry {} ({}) was removed".format(*key))
        for key in sorted(set(before) & set(after)):
            for label, num, den in METRICS:
                if lowest_ratio(after[key], num, den) < lowest_ratio(before[key], num, den):
                    flags.append("baseline.json: the {} of {} ({}) was lowered from {} to {}".format(
                        label, key[0], key[1], text(before[key], num, den), text(after[key], num, den)))

    for path in LOOSENING_FILES["unreferenced"] + (LOOSENING_FILES["parity"],):
        old, new = pair(path)
        if new is None:
            continue
        if old is None:
            flags.append("{} is new in this change ({} lines)".format(path, len(list_names(new))))
            continue
        for name in sorted(list_names(new) - list_names(old)):
            flags.append("{}: {} was added".format(os.path.basename(path), name))

    old, new = pair(LOOSENING_FILES["smoke"])
    if old is not None and new is not None:
        before, after = json.loads(old), json.loads(new)
        for flavor in ("unitask", "awaitable"):
            for name in sorted(set(before.get(flavor) or []) - set(after.get(flavor) or [])):
                flags.append("unity-smoke-tests.json: the {} smoke test {} was removed".format(flavor, name))

    old, new = pair(LOOSENING_FILES["floors"])
    if old is not None and new is not None:
        before, after = json.loads(old), json.loads(new)
        for name, spec in sorted((before.get("projects") or {}).items()):
            now = (after.get("projects") or {}).get(name)
            for framework, floor in floors_of(spec):
                lowered = None if now is None else dict(floors_of(now)).get(framework)
                if now is not None and lowered is not None and lowered < floor:
                    flags.append("test-floors.json: the floor of {} ({}) was lowered from {} to {}".format(
                        name, framework, floor, lowered))
        for job, platforms in sorted((before.get("unity") or {}).items()):
            for platform, floor in sorted(platforms.items()):
                now = ((after.get("unity") or {}).get(job) or {}).get(platform)
                if isinstance(now, int) and isinstance(floor, int) and now < floor:
                    flags.append("test-floors.json: the floor of {} {} was lowered from {} to {}".format(job, platform, floor, now))
    return flags


def floors_of(spec):
    value = spec.get("minPassed") if isinstance(spec, dict) else None
    if isinstance(value, dict):
        return sorted(value.items())
    return [(f, value) for f in (spec.get("frameworks") or [])] if isinstance(value, int) else []


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--baseline", required=True)
    group = p.add_mutually_exclusive_group(required=True)
    group.add_argument("--measured")
    group.add_argument("--not-measured", metavar="REASON")
    p.add_argument("--base-ref")
    p.add_argument("--root", default=".")
    p.add_argument("--tests", action="append", default=[], metavar="NAME=FILE")
    p.add_argument("--summary")
    args = p.parse_args(argv)
    try:
        baseline = read_entries(read_json(args.baseline), args.baseline)
        measured = read_entries(read_json(args.measured), args.measured) if args.measured else None
        tests = test_counts(args.tests)
        flags = loosened(os.path.abspath(args.root), args.base_ref) if args.base_ref else []
    except (OSError, ValueError, KeyError) as e:
        print("::error title=Gates 2 to 4 (baseline)::cannot read the inputs: {}".format(e))
        return 2
    problems, notices = compare(baseline, measured) if measured is not None else ([], [])
    for line in problems:
        print("::error title=Gates 2 to 4 (baseline)::{}".format(line))
    for line in flags:
        print("::warning title=Loosened by this change (needs-approval)::{}".format(line))
    for line in notices:
        print("::notice title=Above the baseline::{}".format(line))
    text_ = summary(baseline, measured, problems, notices, flags, tests, args.not_measured)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as fh:
            fh.write(text_)
    else:
        print(text_)
    if measured is None:
        print("gates 2 to 4: not measured ({})".format(args.not_measured))
        return 0
    print("gates 2 to 4: {} entries, {}".format(len(measured), "FAILED ({} problem(s))".format(len(problems)) if problems else "OK"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
