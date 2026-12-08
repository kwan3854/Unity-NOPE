#!/usr/bin/env python3
"""Unit tests for check_baseline.py (gates 2 to 4, and the flags of the job summary).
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
        base = {"entries": [entry("A.cs", mutants=0, killed=0)]}
        for killed, expect in ((3, 0), (2, 1)):
            measured = {"entries": [entry("A.cs", mutants=3, killed=killed)]}
            self.assertEqual(len(cb.compare(entries(base), entries(measured))[0]), expect)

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


def git(root, *args):
    subprocess.run(["git", "-C", root, "-c", "user.name=t", "-c", "user.email=t@t", *args], check=True, capture_output=True)


class LoosenedTests(unittest.TestCase):
    FILES = {
        "docs/testing/baseline.json": json.dumps(BASE),
        "docs/testing/not-yet-referenced.unitask.txt": "// header\nA::B()  #64 File.cs\n",
        "docs/testing/not-yet-referenced.awaitable.txt": "",
        "dotnet/tests/flavor-parity-exceptions.txt": "N.T.A_UniTask_B  #63 why\n",
        "dotnet/tests/unity-smoke-tests.json": json.dumps({"unitask": ["S.One", "S.Two"], "awaitable": ["S.Three"]}),
        "dotnet/tests/test-floors.json": json.dumps({"projects": {"P": {"frameworks": ["net8.0", "net9.0"], "minPassed": 10}},
                                                     "unity": {"ci-mono": {"editmode": 0, "playmode": 9}}}),
    }

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = self.tmp.name
        git(self.root, "init", "-q")
        for path, content in self.FILES.items():
            self.write(path, content)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "base")

    def tearDown(self):
        self.tmp.cleanup()

    def write(self, path, content):
        full = Path(self.root, path)
        full.parent.mkdir(parents=True, exist_ok=True)
        full.write_text(content, encoding="utf-8")

    def test_nothing_changed_flags_nothing(self):
        self.assertEqual(cb.loosened(self.root, "HEAD"), [])

    def test_every_loosening_is_flagged_and_tightening_is_not(self):
        lowered = copy.deepcopy(BASE)
        lowered["entries"][0]["killed"] = 5                 # lowered
        lowered["entries"][1]["killed"] = 6                 # raised: not flagged
        lowered["entries"].pop(2)                           # removed
        self.write("docs/testing/baseline.json", json.dumps(lowered))
        self.write("docs/testing/not-yet-referenced.unitask.txt", "A::B()  #64 File.cs\nA::C()  #64 File.cs\n")
        self.write("docs/testing/not-yet-referenced.awaitable.txt", "")
        self.write("dotnet/tests/flavor-parity-exceptions.txt", "")      # shrinking: not flagged
        self.write("dotnet/tests/unity-smoke-tests.json", json.dumps({"unitask": ["S.One"], "awaitable": ["S.Three", "S.Four"]}))
        self.write("dotnet/tests/test-floors.json", json.dumps({"projects": {"P": {"frameworks": ["net8.0", "net9.0"],
                                                                                    "minPassed": {"net8.0": 10, "net9.0": 8}}},
                                                                "unity": {"ci-mono": {"editmode": 0, "playmode": 7}}}))
        flags = cb.loosened(self.root, "HEAD")
        self.assertEqual(flags, [
            "baseline.json: the entry Maybe/Maybe.cs (none) was removed",
            "baseline.json: the mutation score of Result/Map.cs (NOPE_UNITASK) was lowered from 8 of 10 (80.0%) to 5 of 10 (50.0%)",
            "not-yet-referenced.unitask.txt: A::C() was added",
            "unity-smoke-tests.json: the unitask smoke test S.Two was removed",
            "test-floors.json: the floor of P (net9.0) was lowered from 10 to 8",
            "test-floors.json: the floor of ci-mono playmode was lowered from 9 to 7",
        ])

    def test_a_list_that_is_new_is_flagged_once(self):
        os.remove(os.path.join(self.root, "dotnet/tests/flavor-parity-exceptions.txt"))
        git(self.root, "commit", "-q", "-am", "no list")
        self.write("dotnet/tests/flavor-parity-exceptions.txt", "N.T.A_UniTask_B  #63 why\nN.T.C_UniTask_D  #63 why\n")
        self.assertEqual(cb.loosened(self.root, "HEAD"), ["dotnet/tests/flavor-parity-exceptions.txt is new in this change (2 lines)"])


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

    def test_not_measured_shows_the_baseline_and_passes(self):
        (self.dir / "base.json").write_text(json.dumps(BASE), encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()) as out:
            code = cb.main(["--baseline", str(self.dir / "base.json"), "--not-measured", "documentation only",
                            "--summary", str(self.dir / "summary.md")])
        self.assertEqual(code, 0, out.getvalue())
        summary = (self.dir / "summary.md").read_text(encoding="utf-8")
        self.assertIn("were not measured: documentation only.", summary)
        self.assertIn("| UniTask build (none, NOPE_UNITASK) | 80.0% (16 of 20; baseline 80.0%, ±0.0)", summary)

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
