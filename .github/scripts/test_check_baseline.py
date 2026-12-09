#!/usr/bin/env python3
"""Unit tests for check_baseline.py (gates 2 to 4 and the job summary) and suite_gates_scope.py.
Run: python3 .github/scripts/test_check_baseline.py"""
import contextlib
import copy
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_baseline as cb  # noqa: E402
import suite_gates_scope as scope  # noqa: E402


def entry(file, region="NOPE_UNITASK", mutants=10, killed=8, lines=20, covered=18, branches=10, bcovered=6, members=3, unref=1):
    return {"file": file, "region": region, "mutants": mutants, "killed": killed, "lines": lines, "linesCovered": covered,
            "branches": branches, "branchesCovered": bcovered, "members": members, "unreferenced": unref}


BASE = {"about": "test", "entries": [entry("Result/Map.cs"), entry("Result/Map.cs", "NOPE_AWAITABLE", 6, 1),
                                     entry("Maybe/Maybe.cs", "none", branches=14, bcovered=[12, 13])]}


def entries(data):
    return cb.read_entries(data, "test")


class CompareTests(unittest.TestCase):
    def run_compare(self, change):
        measured = copy.deepcopy(BASE)
        change(measured["entries"])
        return cb.compare(entries(BASE), entries(measured))

    def test_the_same_numbers_pass(self):
        self.assertEqual(self.run_compare(lambda e: None), ([], []))

    def test_a_lower_score_fails_with_the_gate_of_its_region(self):
        def weaken(e):
            e[0]["killed"] = 7          # gate 2: one mutant survives that did not
            e[1]["killed"] = 0          # gate 3: the Awaitable region
            e[2]["linesCovered"] = 17   # gate 4: line coverage
            e[2]["killed"] = 9          # better than the baseline: a notice
        problems, notices = self.run_compare(weaken)
        self.assertEqual(len(problems), 3, problems)
        self.assertEqual(problems[0], "gate 4: the line coverage of Maybe/Maybe.cs (none) fell below its baseline: 17 of 20 (85.0%) "
                                      "now, baseline 18 of 20 (90.0%). Cover the new code (in dotnet/: dotnet run -c Release "
                                      "--project tools/Measure -- coverage --target unitask --configuration Debug)")
        self.assertIn("gate 3: the mutation score of Result/Map.cs (NOPE_AWAITABLE) fell below its baseline: 0 of 6", problems[1])
        self.assertIn("--target awaitable --survivors", problems[1])
        self.assertIn("gate 2: the mutation score of Result/Map.cs (NOPE_UNITASK) fell below its baseline: 7 of 10 (70.0%) now, "
                      "baseline 8 of 10 (80.0%)", problems[2])
        self.assertEqual(len(notices), 1, notices)
        self.assertIn("mutation score of Maybe/Maybe.cs (none) is above its baseline", notices[0])

    def test_a_score_is_a_ratio_so_new_code_needs_its_tests(self):
        def grow(e):
            e[0]["mutants"], e[0]["killed"] = 20, 16    # 80% as before: passes
            e[1]["mutants"], e[1]["killed"] = 12, 1     # 1 of 6 before, 1 of 12 now: fails
        problems, _ = self.run_compare(grow)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("Result/Map.cs (NOPE_AWAITABLE)", problems[0])

    def test_the_range_of_the_baseline_absorbs_its_noise(self):
        for covered, expect in ((12, 0), (13, 0), (11, 1)):
            problems, notices = self.run_compare(lambda e: e[2].__setitem__("branchesCovered", covered))
            self.assertEqual(len(problems), expect, (covered, problems))
            self.assertEqual(notices, [])

    def test_a_denominator_of_zero_in_the_baseline_counts_as_all_killed(self):
        others = [entry("B.cs", "NOPE_AWAITABLE"), entry("C.cs")]
        base = {"entries": [entry("A.cs", mutants=0, killed=0)] + others}
        for killed, expect in ((3, 0), (2, 1)):
            measured = {"entries": [entry("A.cs", mutants=3, killed=killed)] + others}
            self.assertEqual(len(cb.compare(entries(base), entries(measured))[0]), expect)

    # Fable, PR #133: "0 of 0" was 100%, so an empty report or an excluded file passed as above the baseline.
    def test_an_entry_that_measured_nothing_fails(self):
        def exclude(e):
            # What `// Stryker disable all` and [ExcludeFromCodeCoverage] on one file gave in a real Measure run.
            for key in ("mutants", "killed", "lines", "linesCovered", "branches", "branchesCovered"):
                e[0][key] = 0
        problems, notices = self.run_compare(exclude)
        self.assertEqual(len(problems), 3, problems)
        self.assertEqual(notices, [])
        self.assertIn("gate 4: the line coverage of Result/Map.cs (NOPE_UNITASK) measured nothing: 0 of 0 now, baseline "
                      "18 of 20 (90.0%). Nothing measured is not 100%", problems[1])
        self.assertIn("gate 2: the mutation score of Result/Map.cs (NOPE_UNITASK) measured nothing", problems[0])
        self.assertIn("gate 4: the branch coverage of Result/Map.cs (NOPE_UNITASK) measured nothing", problems[2])

    def test_a_measurement_with_every_number_zero_fails(self):
        def zero(e):
            for item in e:
                for key in ("mutants", "killed", "lines", "linesCovered", "branches", "branchesCovered"):
                    item[key] = 0
        problems, notices = self.run_compare(zero)
        self.assertEqual(notices, [])
        self.assertEqual(len([p for p in problems if "the measurement is empty" in p]), 6, problems)
        self.assertEqual(len([p for p in problems if "measured nothing" in p]), 9, problems)

    def test_an_empty_measurement_or_baseline_fails(self):
        problems, _ = cb.compare(entries(BASE), entries({"entries": []}))
        self.assertIn("the measurement has no entry: nothing was measured", problems[0])
        problems, _ = cb.compare(entries({"entries": []}), entries({"entries": []}))
        self.assertEqual(problems[0], "docs/testing/baseline.json has no entry: nothing was measured, and nothing measured is not 100%")

    def test_a_build_with_nothing_to_measure_fails(self):
        base = {"entries": [entry("A.cs"), entry("B.cs", "NOPE_AWAITABLE", branches=0, bcovered=0)]}
        problems, _ = cb.compare(entries(base), entries(base))
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("the Awaitable build (NOPE_AWAITABLE) has 0 branches in all: the measurement is empty", problems[0])

    def test_a_new_or_a_missing_entry_fails(self):
        def change(e):
            e.pop(0)
            e.append(entry("Result/New.cs"))
        problems, _ = self.run_compare(change)
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("Result/Map.cs (NOPE_UNITASK) has a baseline entry but was not measured", problems[0])
        self.assertIn("Result/New.cs (NOPE_UNITASK) has no entry in docs/testing/baseline.json", problems[1])

    def test_an_entry_twice_cannot_be_read(self):
        with self.assertRaises(ValueError):
            entries({"entries": [entry("A.cs"), entry("A.cs")]})

    def test_an_analyzer_file_below_its_baseline_names_the_analyzers_target(self):
        base = copy.deepcopy(BASE)
        base["entries"].append(entry("NOPE.Analyzers/Rules.cs", "none", members=0, unref=0))
        weaker = copy.deepcopy(base)
        weaker["entries"][3]["killed"] = 7
        weaker["entries"][3]["branchesCovered"] = 5
        problems, _ = cb.compare(entries(base), entries(weaker))
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("gate 2: the mutation score of NOPE.Analyzers/Rules.cs (none) fell below its baseline", problems[0])
        self.assertIn("-- mutation --target analyzers --survivors", problems[0])
        self.assertIn("gate 4: the branch coverage of NOPE.Analyzers/Rules.cs (none) fell below its baseline", problems[1])
        self.assertIn("-- coverage --target analyzers --configuration Debug", problems[1])

    def test_analyzer_entries_that_add_up_to_nothing_fail_and_none_at_all_pass(self):
        base = copy.deepcopy(BASE)
        base["entries"].append(entry("NOPE.Analyzers/Rules.cs", "none", branches=0, bcovered=0, members=0, unref=0))
        problems, _ = cb.compare(entries(base), entries(base))
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("the Analyzers (NOPE.Analyzers/) has 0 branches in all: the measurement is empty (a report without "
                      "the analyzers", problems[0])
        self.assertEqual(cb.compare(entries(BASE), entries(BASE)), ([], []))


class ScopeTests(unittest.TestCase):
    def test_only_a_change_to_what_is_measured_measures(self):
        for paths, expected in (
                (["README.md", "docs/testing/README.md", "Packages/Unity-NOPE/CHANGELOG.md"], False),
                (["ProjectSettings/ProjectSettings.asset", ".github/workflows/unity-tests.yml"], False),
                (["docs/testing/not-yet-referenced.unitask.txt"], False),
                (["README.md", "Packages/Unity-NOPE/Runtime/Core/Result/Result.cs"], True),
                (["Assets/Tests/Suite/Result/MapTests.cs"], True),
                (["dotnet/tools/Measure/Program.cs"], True),
                (["docs/testing/baseline.json"], True),
                ([".github/scripts/check_baseline.py"], True),
                ([".github/workflows/dotnet-ci.yml"], True),
                ([], False)):
            self.assertEqual(scope.needs_measurement(paths), expected, paths)

    def scope_of(self, change):
        root = tempfile.mkdtemp()
        def git(*args):
            subprocess.run(["git", "-C", root, "-c", "user.name=t", "-c", "user.email=t@example.invalid"] + list(args),
                           check=True, capture_output=True)
        git("init", "-q")
        Path(root, "Assets/Tests/Suite").mkdir(parents=True)
        Path(root, "Assets/Tests/Suite/TapTests.cs").write_text("class T { }\n", encoding="utf-8")
        Path(root, "README.md").write_text("x\n", encoding="utf-8")
        git("add", ".")
        git("commit", "-q", "-m", "base")
        change(root, git)
        git("add", "-A")
        git("commit", "-q", "-m", "change")
        return scope.changed_files("HEAD^1", root)

    # Fable and Neon, PR #133: a renamed file printed only its new path, and a non-ASCII path was quoted.
    def test_a_moved_test_file_counts_where_it_was(self):
        def move(root, git):
            Path(root, "docs/attic").mkdir(parents=True)
            git("mv", "Assets/Tests/Suite/TapTests.cs", "docs/attic/TapTests.cs.txt")
        files = self.scope_of(move)
        self.assertEqual(sorted(files), ["Assets/Tests/Suite/TapTests.cs", "docs/attic/TapTests.cs.txt"])
        self.assertTrue(scope.needs_measurement(files))

    def test_a_non_ascii_path_is_not_quoted(self):
        files = self.scope_of(lambda root, git: Path(root, "Assets/Tests/Suite/Caf\u00e9Tests.cs").write_text("x", encoding="utf-8"))
        self.assertEqual(files, ["Assets/Tests/Suite/Caf\u00e9Tests.cs"])
        self.assertTrue(scope.needs_measurement(files))

    def test_a_base_that_does_not_exist_fails(self):
        with self.assertRaises(subprocess.CalledProcessError):
            scope.changed_files("no-such-ref", tempfile.mkdtemp())

    def test_a_push_always_measures(self):
        out = Path(tempfile.mkdtemp(), "out")
        with contextlib.redirect_stdout(io.StringIO()):
            scope.main(["--base", "HEAD^1", "--event", "push", "--github-output", str(out)])
        self.assertIn("measure=true\n", out.read_text(encoding="utf-8"))


class CommandLineTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name)

    def tearDown(self):
        self.tmp.cleanup()

    def run_main(self, measured, *extra):
        (self.dir / "base.json").write_text(json.dumps(BASE), encoding="utf-8")
        (self.dir / "measured.json").write_text(json.dumps(measured), encoding="utf-8")
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = cb.main(["--baseline", str(self.dir / "base.json"), "--measured", str(self.dir / "measured.json"),
                            "--summary", str(self.dir / "summary.md"), *extra])
        return code, out.getvalue()

    def test_pass_fail_and_the_summary(self):
        (self.dir / "t.xml").write_text('<test-run><test-case fullname="A.B" result="Passed" />'
                                        '<test-case fullname="A.C" result="Failed" /></test-run>', encoding="utf-8")
        code, out = self.run_main(BASE, "--tests", "UniTask={}".format(self.dir / "t.xml"))
        self.assertEqual(code, 0, out)
        summary = (self.dir / "summary.md").read_text(encoding="utf-8")
        self.assertIn("| UniTask | 1 of 2 |", summary)
        self.assertIn("| UniTask build (none, NOPE_UNITASK) | 80.0% (16 of 20; baseline 80.0%, ±0.0)", summary)
        self.assertIn("| Awaitable build (NOPE_AWAITABLE) | 16.7% (1 of 6;", summary)
        weaker = copy.deepcopy(BASE)
        weaker["entries"][0]["killed"] = 6
        code, out = self.run_main(weaker)
        self.assertEqual(code, 1)
        self.assertIn("::error title=Gates 2 to 4 (baseline)::gate 2: the mutation score of Result/Map.cs", out)
        self.assertIn("70.0% (14 of 20; baseline 80.0%, -10.0)", (self.dir / "summary.md").read_text(encoding="utf-8"))

    def test_the_analyzers_are_a_build_of_their_own_in_the_summary(self):
        with_analyzers = copy.deepcopy(BASE)
        with_analyzers["entries"].append(entry("NOPE.Analyzers/Rules.cs", "none", mutants=50, killed=50, members=0, unref=0))
        code, out = self.run_main(with_analyzers)
        self.assertEqual(code, 1, out)  # the measured entry has no baseline entry
        self.assertIn("NOPE.Analyzers/Rules.cs (none) has no entry in docs/testing/baseline.json", out)
        (self.dir / "base.json").write_text(json.dumps(with_analyzers), encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            code = cb.main(["--baseline", str(self.dir / "base.json"), "--measured", str(self.dir / "base.json"),
                            "--summary", str(self.dir / "summary.md")])
        self.assertEqual(code, 0, printed.getvalue())
        summary = (self.dir / "summary.md").read_text(encoding="utf-8")
        self.assertIn("| UniTask build (none, NOPE_UNITASK) | 80.0% (16 of 20; baseline 80.0%, ±0.0)", summary)
        self.assertIn("| Analyzers (NOPE.Analyzers/) | 100.0% (50 of 50; baseline 100.0%, ±0.0)", summary)
        code, _ = self.run_main(BASE)
        self.assertEqual(code, 0)
        last = (self.dir / "summary.md").read_text(encoding="utf-8").split("## Suite gates")[-1]
        self.assertIn("| UniTask build", last)
        self.assertNotIn("| Analyzers", last)

    def test_not_measured_shows_the_baseline_and_passes(self):
        (self.dir / "base.json").write_text(json.dumps(BASE), encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()) as out:
            code = cb.main(["--baseline", str(self.dir / "base.json"), "--not-measured", "documentation only",
                            "--summary", str(self.dir / "summary.md")])
        self.assertEqual(code, 0, out.getvalue())
        summary = (self.dir / "summary.md").read_text(encoding="utf-8")
        self.assertIn("were not measured: documentation only.", summary)
        self.assertIn("| UniTask build (none, NOPE_UNITASK) | 80.0% (16 of 20; baseline 80.0%, ±0.0)", summary)

    def test_an_empty_baseline_fails_even_when_nothing_is_measured(self):
        (self.dir / "base.json").write_text(json.dumps({"entries": []}), encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()) as out:
            code = cb.main(["--baseline", str(self.dir / "base.json"), "--not-measured", "documentation only"])
        self.assertEqual(code, 1, out.getvalue())
        self.assertIn("has no entry", out.getvalue())

    def test_the_summary_shows_the_best_measured_run(self):
        best = copy.deepcopy(BASE)
        best["entries"][2]["branchesCovered"] = [12, 14]
        code, out = self.run_main(best)
        self.assertEqual(code, 0, out)
        self.assertIn("83.3% (20 of 24; baseline 75.0%, +8.3)", (self.dir / "summary.md").read_text(encoding="utf-8"))

    def test_unreadable_input(self):
        code, out = self.run_main({"no": "entries"})
        self.assertEqual(code, 2)
        self.assertIn("cannot read the inputs", out)

    def test_the_repository_baseline_passes_against_itself(self):
        root = Path(__file__).resolve().parents[2]
        path = str(root / "docs/testing/baseline.json")
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(cb.main(["--baseline", path, "--measured", path, "--summary", str(self.dir / "s.md")]), 0)


if __name__ == "__main__":
    unittest.main()
