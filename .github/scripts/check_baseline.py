#!/usr/bin/env python3
"""Gates 2 to 4 of docs/testing/test-architecture.md, section 10, as a ratchet, and the job summary of the
suite gates (.github/workflows/dotnet-ci.yml, job suite-gates).

  check_baseline.py --baseline docs/testing/baseline.json
      (--measured <file written by Measure baseline --output> [--coverage-differences FILE] | --not-measured REASON)
      [--tests NAME=RESULTS ...] [--summary FILE]

Gate 2 (mutation score, UniTask build: regions none and NOPE_UNITASK), gate 3 (mutation score, region
NOPE_AWAITABLE, measured on the Awaitable double) and gate 4 (line and branch coverage, each build): no runtime
file and build region below its entry in baseline.json. A score is compared as a ratio (killed of mutants,
covered of lines or branches), so a file that grows needs tests for the new code to keep its score. A number
that varied between the runs of the baseline is a range [lowest, highest] of single runs; the gate takes the
lowest ratio the baseline allows and the highest the measurement allows, so the noise of the baseline does not fail
a PR. For coverage that is the best single CI run of five against the lowest single run of the baseline's twenty;
runs are never united for the comparison (#139, #177). A
denominator of 0 in the baseline counts as 100%: a file that had no mutants (or no branches) must kill (or
cover) the ones it gets. An entry that the measurement has and the baseline lacks, or the other way round,
fails too: the file and region list must match, so a new runtime file comes with its baseline entry.

The gate is exact only while the measurement is deterministic. Where the coverage runs differ (an await that finds
its UniTask completed in one run and pending in the next takes a different branch each time, #139), the best of
five decides, and luck can pass or fail an entry. --coverage-differences (written by Measure baseline
--coverage-differences) lists the entries on which the five CI runs reached different lines or branches: each run's
covered counts, the union of the runs (a line or branch any run covered) and what only some runs reached. Each
entry becomes a ::warning and a section of the job summary, and the job does not fail on a warning alone; the union
there is information and changes no comparison. The file must agree with the measurement, or the inputs cannot be
read (exit 2): it lists every entry whose covered count is a range, and the lowest and highest run of each entry it
lists are the measurement's.

The analyzers of the package (#146) are measured by the same command and held to the same ratchet: their entries
are the files that start with NOPE.Analyzers/ (region none, relative to dotnet/src/). They are a build of their own
in the summary and in the check for an empty build, and the advice names --target analyzers. A baseline without
analyzer entries has no such build. The same holds for their code fixes (#305): the files that start with
NOPE.Analyzers.CodeFixes/, a build of their own, --target codefixes.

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
# The prefix of every file of the analyzers' code fixes (Target.CodeFixFilePrefix, #305), and of no other file.
CODE_FIX_PREFIX = "NOPE.Analyzers.CodeFixes/"
# prefix -> (what a message calls the files, the --target of Measure). None is the runtime, whose target is its region's.
PREFIXES = {ANALYZER_PREFIX: ("analyzers", "analyzers"), CODE_FIX_PREFIX: ("code fixes", "codefixes")}
# (name, regions, prefix): a runtime build (prefix None) takes the runtime files of its regions; the analyzers and
# their code fixes have region none and are told apart by their prefix.
BUILDS = (("UniTask build", ("none", "NOPE_UNITASK"), None), ("Awaitable build", ("NOPE_AWAITABLE",), None),
          ("Analyzers", ("none",), ANALYZER_PREFIX), ("Code fixes", ("none",), CODE_FIX_PREFIX))


def prefix_of(file):
    """The prefix of a file of the analyzers or of their code fixes; None for a runtime file."""
    return next((prefix for prefix in PREFIXES if file.startswith(prefix)), None)


def is_analyzer(file):
    """True for a file below dotnet/src/ (the analyzers and their code fixes), false for a runtime file."""
    return prefix_of(file) is not None


def in_build(key, regions, prefix):
    return key[1] in regions and prefix_of(key[0]) == prefix


def build_label(name, regions, prefix):
    return "{} ({})".format(name, prefix or ", ".join(regions))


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


# The numbers of an entry, in a baseline and in a measurement alike.
NUMBERS = ("mutants", "killed", "lines", "linesCovered", "branches", "branchesCovered", "members", "unreferenced")


def number_ends(entry, field, where):
    """(lowest, highest) of a number of an entry: a whole number of at least 0, or a range [lowest, highest] of two
    such numbers. Anything else, or no such field, is a ValueError: the gates that read the numbers fail closed."""
    if field not in entry:
        raise ValueError("{} has no {}".format(where, field))
    value = entry[field]
    ends = value if isinstance(value, list) else [value, value]
    if (len(ends) != 2 or not all(isinstance(v, int) and not isinstance(v, bool) and v >= 0 for v in ends)
            or ends[0] > ends[1]):
        raise ValueError("{}: {} is not a whole number of at least 0 or a [lowest, highest] range: {!r}".format(
            where, field, value))
    return ends[0], ends[1]


def read_entries(data, source):
    """The entries by (file, region). Every number of every entry is checked (number_ends), so no reader of the
    entries sees a negative number, a range of one or three, or a field that is missing."""
    if not isinstance(data, dict) or not isinstance(data.get("entries"), list):
        raise ValueError("{}: expected an object with 'entries'".format(source))
    entries = {}
    for e in data["entries"]:
        if not isinstance(e, dict) or not isinstance(e.get("file"), str) or not isinstance(e.get("region"), str):
            raise ValueError("{}: an entry without a file and a region: {!r}".format(source, e))
        key = (e["file"], e["region"])
        if key in entries:
            raise ValueError("{}: {} ({}) appears twice".format(source, *key))
        for field in NUMBERS:
            number_ends(e, field, "{}: {} ({})".format(source, *key))
        entries[key] = e
    return entries


def read_json(path):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


# (covered count per run, the union's, the total), as Measure baseline --coverage-differences writes them.
DIFFERENCE_COUNTS = (("linesCovered", "linesUnited", "lines"), ("branchesCovered", "branchesUnited", "branches"))


def _is_int(value):
    return isinstance(value, int) and not isinstance(value, bool)


def read_differences(data, measured, source):
    """(runs, entries) of a --coverage-differences file, checked against the measurement it belongs to (#139, #161)."""
    if (not isinstance(data, dict) or not isinstance(data.get("entries"), list) or not _is_int(data.get("runs"))
            or data["runs"] < 2):
        raise ValueError("{}: expected an object with 'runs' (2 or more) and 'entries'".format(source))
    runs, differences = data["runs"], {}
    for index, e in enumerate(data["entries"]):
        if not isinstance(e, dict) or not isinstance(e.get("file"), str) or not isinstance(e.get("region"), str):
            raise ValueError("{}: entry {} is not an object with string 'file' and 'region'".format(source, index))
        key = (e["file"], e["region"])
        where = "{}: {} ({})".format(source, *key)
        if key in differences:
            raise ValueError("{} appears twice".format(where))
        if key not in measured:
            raise ValueError("{} is not in the measurement".format(where))
        m = measured[key]
        partial = e.get("partial")
        if not isinstance(partial, list) or not partial or not all(isinstance(line, str) for line in partial):
            raise ValueError("{} names nothing that only some runs reached".format(where))
        for counts, united, total in DIFFERENCE_COUNTS:
            if counts not in e:
                raise ValueError("{}: missing '{}'".format(where, counts))
            values = e[counts]
            if not isinstance(values, list) or len(values) != runs or not all(_is_int(v) for v in values):
                raise ValueError("{}: {} is not one count for each of the {} runs".format(where, counts, runs))
            if total not in e or not _is_int(e[total]):
                raise ValueError("{}: {} is not an integer count".format(where, total))
            if united not in e or not _is_int(e[united]):
                raise ValueError("{}: {} is not an integer count".format(where, united))
            if (min(values), max(values)) != (low(m[counts]), high(m[counts])) or (e[total], e[total]) != (low(m[total]), high(m[total])):
                raise ValueError("{}: the runs ({} {} of {}) do not match the measurement ({} {} of {})".format(
                    where, counts, ", ".join(map(str, values)), e[total], counts, m[counts], m[total]))
            if not max(values) <= e[united] <= e[total]:
                raise ValueError("{}: {} {} is below the best run or above the total".format(where, united, e[united]))
        differences[key] = e
    for key, m in measured.items():
        if key not in differences and any(isinstance(m[counts], list) for counts, _, _ in DIFFERENCE_COUNTS):
            raise ValueError("{}: the coverage of {} ({}) differed between the runs, but the file does not list it".format(source, *key))
    return runs, [differences[key] for key in sorted(differences)]


def difference_text(e):
    """One entry of --coverage-differences: what each run covered, the union, and what the gate counts."""
    parts = ["{} covered {} of {} (united {})".format(
        "lines" if counts == "linesCovered" else "branches", ", ".join(map(str, e[counts])), e[total], e[united])
        for counts, united, total in DIFFERENCE_COUNTS]
    return "{} ({}): the coverage runs differed: {}. Gate 4 counts the best single run (lines {}, branches {}); the union is " \
           "information".format(e["file"], e["region"], "; ".join(parts), max(e["linesCovered"]), max(e["branchesCovered"]))


def command_data(text):
    """Escapes the message of a workflow command (::warning::), as the GitHub Actions toolkit does."""
    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def empty(entries, source):
    """Problems of a measurement or a baseline that holds nothing: no entry, or a build with nothing to measure."""
    if not entries:
        return ["{} has no entry: nothing was measured, and nothing measured is not 100%".format(source)]
    problems = []
    for build, regions, prefix in BUILDS:
        members = [e for key, e in entries.items() if in_build(key, regions, prefix)]
        if prefix and not members:
            continue
        for label, num, den in METRICS:
            if sum(high(e[den]) for e in members) == 0:
                problems.append("{}: the {} has 0 {} in all: the measurement is empty (a report without the {}, "
                                "or every file excluded), and nothing measured is not 100%".format(
                                    source, build_label(build, regions, prefix), den,
                                    PREFIXES[prefix][0] if prefix else "runtime"))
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
    prefix = prefix_of(key[0])
    target = PREFIXES[prefix][1] if prefix else "awaitable" if key[1] == "NOPE_AWAITABLE" else "unitask"
    if label == "mutation score":
        return ("Kill the new survivors (in dotnet/: dotnet run -c Release --project tools/Measure -- mutation --target {} "
                "--survivors lists them)".format(target))
    return ("Cover the new code (in dotnet/: dotnet run -c Release --project tools/Measure -- coverage --target {} "
            "--configuration Debug)".format(target))


# --- Summary -----------------------------------------------------------------------------------------------------

def totals(entries, regions, prefix, num, den, best=False):
    """The sum of a build: the lowest counts a baseline allows, or (best) the highest a measurement reached."""
    n = sum((high if best else low)(e[num]) for key, e in entries.items() if in_build(key, regions, prefix))
    d = sum((low if best else high)(e[den]) for key, e in entries.items() if in_build(key, regions, prefix))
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


def summary(baseline, measured, problems, notices, tests, not_measured=None, differences=None):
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
    for build, regions, prefix in BUILDS:
        if prefix and not any(in_build(key, regions, prefix) for key in list(measured) + list(baseline)):
            continue
        cells = []
        for _, num, den in METRICS + (("members", "unreferenced", "members"),):
            now, then = totals(measured, regions, prefix, num, den, best), totals(baseline, regions, prefix, num, den)
            if num == "unreferenced":
                cells.append("{} of {} (baseline {} of {})".format(now[0], now[1], then[0], then[1]))
            else:
                cells.append("{} ({} of {}; baseline {}, {})".format(
                    percent(*now), now[0], now[1], percent(*then), delta(now, then) or "–"))
        out.append("| {} | {} |".format(build_label(build, regions, prefix), " | ".join(cells)))
    if not not_measured:
        out += ["", "Measured with five coverage runs (the gate and this table take the best single run of each entry, "
                "never their union) and one mutation run; the baseline's numbers are the lowest of its runs. "
                "The measurement, the coverage differences and the Stryker reports are the artifact `suite-gates-measurement`."]
    sections = (("Gates 2 to 4: below the baseline", problems),
                ("Above the baseline (regenerate `docs/testing/baseline.json` to raise the ratchet)", notices))
    for title, lines in sections:
        out += ["", "### {} ({})".format(title, len(lines))]
        out += ["- " + line for line in lines[:50]] or ["None."]
        if len(lines) > 50:
            out.append("- … and {} more (see the log)".format(len(lines) - 50))
    if differences is not None:
        runs, listed = differences
        out += ["", "### Coverage that differed between the {} runs ({})".format(runs, len(listed))]
        if not listed:
            out.append("None: every run reached the same lines and branches, so gate 4 is exact.")
        else:
            out += ["Information, not a failure (#139). Gate 4 compares the best single run with the baseline's lowest; "
                    "the union of the runs (a line or branch any run covered) is not counted. Where the runs differ, the "
                    "gate is only as exact as the best of {} runs: a branch that only some runs take is how the coverage of "
                    "asynchronous code varies (an `await` that finds its task completed or not).".format(runs), "",
                    "| File | Region | Lines covered, each run | Lines united | Branches covered, each run | Branches united |",
                    "|---|---|---|---|---|---|"]
            for e in listed:
                out.append("| {} | {} | {} of {} | {} | {} of {} | {} |".format(
                    e["file"], e["region"], ", ".join(map(str, e["linesCovered"])), e["lines"], e["linesUnited"],
                    ", ".join(map(str, e["branchesCovered"])), e["branches"], e["branchesUnited"]))
            out += ["", "Reached by only some of the runs:", ""]
            for e in listed:
                # coverlet names methods as IL does (<SelectMany>d__12, DisplayClass5_0`3): code, not Markdown or HTML.
                out += ["- `` {} ``".format(line) for line in e["partial"]]
    return "\n".join(out) + "\n"


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--baseline", required=True)
    group = p.add_mutually_exclusive_group(required=True)
    group.add_argument("--measured")
    group.add_argument("--not-measured", metavar="REASON")
    p.add_argument("--coverage-differences", metavar="FILE")
    p.add_argument("--tests", action="append", default=[], metavar="NAME=FILE")
    p.add_argument("--summary")
    args = p.parse_args(argv)
    if args.coverage_differences and not args.measured:
        p.error("--coverage-differences belongs to a measurement (--measured)")
    try:
        baseline = read_entries(read_json(args.baseline), args.baseline)
        measured = read_entries(read_json(args.measured), args.measured) if args.measured else None
        differences = (read_differences(read_json(args.coverage_differences), measured, args.coverage_differences)
                       if args.coverage_differences else None)
        tests = test_counts(args.tests)
    except (OSError, ValueError, KeyError, TypeError) as e:
        print("::error title=Gates 2 to 4 (baseline)::cannot read the inputs: {}".format(e))
        return 2
    problems, notices = compare(baseline, measured) if measured is not None else (empty(baseline, args.baseline), [])
    for e in (differences[1] if differences else []):
        print("::warning title=Coverage differed between the runs (#139)::{}".format(
            command_data(difference_text(e) + ". Only some runs reached: " + "; ".join(e["partial"]))))
    for line in problems:
        print("::error title=Gates 2 to 4 (baseline)::{}".format(line))
    for line in notices:
        print("::notice title=Above the baseline::{}".format(line))
    text_ = summary(baseline, measured, problems, notices, tests, args.not_measured, differences)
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
