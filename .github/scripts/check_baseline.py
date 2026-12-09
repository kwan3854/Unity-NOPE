#!/usr/bin/env python3
"""Gates 2 to 4 of docs/testing/test-architecture.md, section 10, as a ratchet, and the job summary of the
suite gates (.github/workflows/dotnet-ci.yml, job suite-gates).

  check_baseline.py --baseline docs/testing/baseline.json
      (--measured <file written by Measure baseline --output> | --not-measured REASON)
      [--tests NAME=RESULTS ...] [--summary FILE]

Gate 2 (mutation score, UniTask build: regions none and NOPE_UNITASK), gate 3 (mutation score, region
NOPE_AWAITABLE, measured on the Awaitable double) and gate 4 (line and branch coverage, each build): no runtime
file and build region below its entry in baseline.json. A score is compared as a ratio (killed of mutants,
covered of lines or branches), so a file that grows needs tests for the new code to keep its score. A number
that varied between the runs of the baseline is a range [lowest, highest]; the gate takes the lowest ratio the
baseline allows and the highest the measurement allows, so the noise of the baseline does not fail a PR. For a
covered count, Measure writes the range from its lowest single run to the union of its runs, where a line or branch
counts as covered when any run covered it (#139): the gate compares the union of the five CI runs, which does not
depend on which run was best, with the lowest single run of the baseline's twenty. A
denominator of 0 in the baseline counts as 100%: a file that had no mutants (or no branches) must kill (or
cover) the ones it gets. An entry that the measurement has and the baseline lacks, or the other way round,
fails too: the file and region list must match, so a new runtime file comes with its baseline entry.

The analyzers of the package (#146) are measured by the same command and held to the same ratchet: their entries
are the files that start with NOPE.Analyzers/ (region none, relative to dotnet/src/). They are a build of their own
in the summary and in the check for an empty build, and the advice names --target analyzers. A baseline without
analyzer entries has no such build.

Nothing measured is never 100% (#133 review): a measurement (or a baseline) with no entry, or a build whose
entries add up to 0 mutants, 0 lines or 0 branches, fails; so does an entry measured with 0 mutants, lines or
branches where its baseline has more than 0 (a Stryker disable comment, [ExcludeFromCodeCoverage], a report
that lost the file). A file that really lost all of them regenerates its baseline entry, which the ratchet
(check_ratchet.py) flags. check_suite_sources.py exclusions fails each such comment or attribute in the runtime
that docs/testing/measurement-exclusions.txt does not list.

A measured number above the baseline passes, with a notice: regenerate baseline.json in the same PR to raise
the ratchet (docs/testing/README.md, "Gates"). The measurement is uploaded as an artifact, so it can be
compared with a local run.

What a change loosens (a lowered or removed entry of baseline.json, and the other gate files) is the job of
check_ratchet.py, which fails it unless the pull request carries the label ratchet-loosening.

--tests NAME=FILE (NUnit XML or TRX, repeatable) adds the test counts of a build to the summary.
--not-measured: the CI measures only a change that touches the runtime, the tests or the tools; for any other
change (documentation, say) the summary shows the baseline and the reason.

Exit code 0 when gates 2 to 4 pass, 1 when they fail, 2 when an input cannot be read. Standard library only.
"""
import argparse
import json
import os
import sys
from fractions import Fraction

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import result_names  # noqa: E402

# (label, numerator, denominator)
METRICS = (("mutation score", "killed", "mutants"),
           ("line coverage", "linesCovered", "lines"),
           ("branch coverage", "branchesCovered", "branches"))
# The prefix of every analyzer file (Target.AnalyzerFilePrefix in dotnet/tools/Measure), and of no runtime file.
ANALYZER_PREFIX = "NOPE.Analyzers/"
# (name, regions, analyzers): a runtime build takes the runtime files of its regions; the analyzers have region none.
BUILDS = (("UniTask build", ("none", "NOPE_UNITASK"), False), ("Awaitable build", ("NOPE_AWAITABLE",), False),
          ("Analyzers", ("none",), True))


def is_analyzer(file):
    return file.startswith(ANALYZER_PREFIX)


def in_build(key, regions, analyzers):
    return key[1] in regions and is_analyzer(key[0]) == analyzers


def build_label(name, regions, analyzers):
    return "{} ({})".format(name, ANALYZER_PREFIX if analyzers else ", ".join(regions))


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


def empty(entries, source):
    """Problems of a measurement or a baseline that holds nothing: no entry, or a build with nothing to measure."""
    if not entries:
        return ["{} has no entry: nothing was measured, and nothing measured is not 100%".format(source)]
    problems = []
    for build, regions, analyzers in BUILDS:
        members = [e for key, e in entries.items() if in_build(key, regions, analyzers)]
        if analyzers and not members:
            continue
        for label, num, den in METRICS:
            if sum(high(e[den]) for e in members) == 0:
                problems.append("{}: the {} has 0 {} in all: the measurement is empty (a report without the {}, "
                                "or every file excluded), and nothing measured is not 100%".format(
                                    source, build_label(build, regions, analyzers), den,
                                    "analyzers" if analyzers else "runtime"))
    return problems


def compare(baseline, measured):
    """(problems, notices) of gates 2 to 4."""
    problems, notices = empty(baseline, "docs/testing/baseline.json") + empty(measured, "the measurement"), []
    for key in sorted(set(baseline) - set(measured)):
        problems.append("{} ({}) has a baseline entry but was not measured: the file or region is gone. "
                        "Regenerate docs/testing/baseline.json (Measure baseline) in this PR".format(*key))
    for key in sorted(set(measured) - set(baseline)):
        problems.append("{} ({}) has no entry in docs/testing/baseline.json. A new runtime file or region comes with "
                        "its baseline: regenerate the file (Measure baseline) in this PR".format(*key))
    for key in sorted(set(baseline) & set(measured)):
        b, m = baseline[key], measured[key]
        for label, num, den in METRICS:
            if low(m[den]) == 0 and high(b[den]) > 0:
                problems.append("{}: the {} of {} ({}) measured nothing: {} now, baseline {}. Nothing measured is not 100%: "
                                "a Stryker disable comment or [ExcludeFromCodeCoverage] hides the code, or the report "
                                "lost the file".format(gate(label, key[1]), label, key[0], key[1], text(m, num, den),
                                                       text(b, num, den)))
            elif highest_ratio(m, num, den) < lowest_ratio(b, num, den):
                problems.append("{}: the {} of {} ({}) fell below its baseline: {} now, baseline {}. {}".format(
                    gate(label, key[1]), label, key[0], key[1], text(m, num, den), text(b, num, den), advice(label, key)))
            elif lowest_ratio(m, num, den) > highest_ratio(b, num, den):
                notices.append("{} of {} ({}) is above its baseline: {} now, baseline {}; regenerate baseline.json to raise "
                               "the ratchet".format(label, key[0], key[1], text(m, num, den), text(b, num, den)))
    return problems, notices


def advice(label, key):
    target = "analyzers" if is_analyzer(key[0]) else "awaitable" if key[1] == "NOPE_AWAITABLE" else "unitask"
    if label == "mutation score":
        return ("Kill the new survivors (in dotnet/: dotnet run -c Release --project tools/Measure -- mutation --target {} "
                "--survivors lists them)".format(target))
    return ("Cover the new code (in dotnet/: dotnet run -c Release --project tools/Measure -- coverage --target {} "
            "--configuration Debug)".format(target))


# --- Summary -----------------------------------------------------------------------------------------------------

def totals(entries, regions, analyzers, num, den, best=False):
    """The sum of a build: the lowest counts a baseline allows, or (best) the highest a measurement reached."""
    n = sum((high if best else low)(e[num]) for key, e in entries.items() if in_build(key, regions, analyzers))
    d = sum((low if best else high)(e[den]) for key, e in entries.items() if in_build(key, regions, analyzers))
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


def summary(baseline, measured, problems, notices, tests, not_measured=None):
    out = ["## Suite gates", ""]
    best = measured is not None
    if measured is None:
        out += ["Mutation score and coverage were not measured: {}. The table shows the baseline.".format(not_measured), ""]
        measured = baseline
    if tests:
        out += ["| Build | Tests passed |", "|---|---:|"]
        out += ["| {} | {} of {} |".format(n, p, t) for n, p, t in tests]
        out.append("")
    out += ["| Build | Mutation score | Line coverage | Branch coverage | Members no test references |",
            "|---|---|---|---|---|"]
    for build, regions, analyzers in BUILDS:
        if analyzers and not any(in_build(key, regions, True) for key in list(measured) + list(baseline)):
            continue
        cells = []
        for _, num, den in METRICS + (("members", "unreferenced", "members"),):
            now, then = totals(measured, regions, analyzers, num, den, best), totals(baseline, regions, analyzers, num, den)
            if num == "unreferenced":
                cells.append("{} of {} (baseline {} of {})".format(now[0], now[1], then[0], then[1]))
            else:
                cells.append("{} ({} of {}; baseline {}, {})".format(
                    percent(*now), now[0], now[1], percent(*then), delta(now, then) or "–"))
        out.append("| {} | {} |".format(build_label(build, regions, analyzers), " | ".join(cells)))
    if not not_measured:
        out += ["", "Measured with five coverage runs, united (a line or branch counts as covered when any run covered "
                "it, #139), and one mutation run; the baseline's numbers are the lowest of its runs. The measurement "
                "and the Stryker reports are the artifact `suite-gates-measurement`; the job log lists what only some "
                "of the runs reached."]
    sections = (("Gates 2 to 4: below the baseline", problems),
                ("Above the baseline (regenerate `docs/testing/baseline.json` to raise the ratchet)", notices))
    for title, lines in sections:
        out += ["", "### {} ({})".format(title, len(lines))]
        out += ["- " + line for line in lines[:50]] or ["None."]
        if len(lines) > 50:
            out.append("- … and {} more (see the log)".format(len(lines) - 50))
    return "\n".join(out) + "\n"


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--baseline", required=True)
    group = p.add_mutually_exclusive_group(required=True)
    group.add_argument("--measured")
    group.add_argument("--not-measured", metavar="REASON")
    p.add_argument("--tests", action="append", default=[], metavar="NAME=FILE")
    p.add_argument("--summary")
    args = p.parse_args(argv)
    try:
        baseline = read_entries(read_json(args.baseline), args.baseline)
        measured = read_entries(read_json(args.measured), args.measured) if args.measured else None
        tests = test_counts(args.tests)
    except (OSError, ValueError, KeyError) as e:
        print("::error title=Gates 2 to 4 (baseline)::cannot read the inputs: {}".format(e))
        return 2
    problems, notices = compare(baseline, measured) if measured is not None else (empty(baseline, args.baseline), [])
    for line in problems:
        print("::error title=Gates 2 to 4 (baseline)::{}".format(line))
    for line in notices:
        print("::notice title=Above the baseline::{}".format(line))
    text_ = summary(baseline, measured, problems, notices, tests, args.not_measured)
    if args.summary:
        with open(args.summary, "a", encoding="utf-8") as fh:
            fh.write(text_)
    else:
        print(text_)
    if measured is None:
        print("gates 2 to 4: not measured ({}){}".format(args.not_measured, "; the baseline is empty" if problems else ""))
        return 1 if problems else 0
    print("gates 2 to 4: {} entries, {}".format(len(measured), "FAILED ({} problem(s))".format(len(problems)) if problems else "OK"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
