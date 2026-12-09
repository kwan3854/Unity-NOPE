#!/usr/bin/env python3
"""Tests of regression.py: the documented orders, the B-4 statistic, the gates and baseline.json (#97).

Run: python3 -B dotnet/benchmarks/Regression/tools/test_regression.py
Standard library only; nothing here starts dotnet.
"""
import contextlib
import copy
import io
import json
import math
import os
import shutil
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import regression as R  # noqa: E402

RUNTIME = {"name": "CoreCLR", "description": ".NET 9.0.0", "framework": ".NETCoreApp,Version=v9.0", "os": "Linux 6.8: x",
           "arch": "X64", "processors": 4, "gc": "workstation, Batch", "tiered_compilation": "default",
           "tiered_pgo": "default", "ready_to_run": "default", "configuration": "Release"}

# id, kind, zero_allocation, checksum, bytes in 64 calls
CATALOGUE = [
    ("S1.100", "sync", True, 655250, 0),
    ("S4", "sync", False, 80174, 64 * 160),
    ("A4", "async", False, 5509, 64 * 98),
    ("X1", "exceptional", False, -400, 64 * 100 * 568),
]
OPS = {"S1.100": 1000, "S4": 1, "A4": 1, "X1": 100}


def quiet(fn, *args):
    """fn(*args) without its output: an ::error line in a passing self-test would annotate the CI job."""
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        return fn(*args)


def cfg(**extra):
    c = {"release": "v1.6.0", "allocation_increases": [], "declared": []}
    c.update(extra)
    return c


def verify_file(role, variant, source, overrides=None):
    rows = []
    for sid, kind, zero, checksum, nbytes in CATALOGUE:
        row = {"id": sid, "name": sid + " scenario", "kind": kind, "ops": OPS[sid], "zero_allocation": zero,
               "checksum": checksum, "checksum_stable": True, "alloc_bytes": nbytes, "alloc_bytes_again": nbytes,
               "alloc_calls": 64, "alloc_b_op": nbytes / (64 * OPS[sid])}
        row.update((overrides or {}).get(sid, {}))
        rows.append(row)
    return {"schema": 1, "mode": "verify", "runtime": RUNTIME, "role": role, "variant": variant, "source": source,
            "rows": rows}


class Run:
    """A run directory as regression.py run writes it, with times chosen by the test."""

    def __init__(self, test, aa=False, passes=3):
        self.dir = tempfile.mkdtemp(prefix="regression-test-")
        test.addCleanup(shutil.rmtree, self.dir)
        self.aa = aa
        self.passes = passes
        self.verify = {"baseline": verify_file("baseline", "Baseline", "v1.6.0 (55ad50b07d69)"),
                       "candidate": verify_file("candidate", "Baseline" if aa else "Candidate",
                                                "v1.6.0 (55ad50b07d69)" if aa else "working tree")}
        # time_ns[(order, vorder, role, pass)][id]
        self.times = {}
        self.isolated = None

    def time(self, sid, role, ns, order=None, vorder=None, passno=None):
        for o, v, r, p in self.cells():
            if r == role and order in (None, o) and vorder in (None, v) and passno in (None, p):
                self.times.setdefault((o, v, r, p), {})[sid] = ns

    def cells(self):
        for p, o, v, r in R.mixed_plan(self.passes):
            yield o, v, r, p

    def write(self):
        def dump(name, data):
            with open(os.path.join(self.dir, name), "w", encoding="utf-8") as fh:
                json.dump(data, fh)
        dump("environment.json", {"schema": 1, "framework": "net9.0", "aa": self.aa, "passes": self.passes,
                                  "quick": False, "machine": {"cpu": "Test CPU", "cores": 4, "os": "Linux", "host": "local",
                                                              "ci": False},
                                  "candidate_commit": "c" * 40, "candidate_describe": "c test", "candidate_head": None,
                                  "candidate_changes": False, "release": "v1.6.0", "durations_s": {}, "github": {}})
        for role, data in self.verify.items():
            dump("verify-{}.json".format(role), data)
        for (o, v, r, p) in self.cells():
            rows = []
            for sid, kind, zero, checksum, _ in CATALOGUE + [("calibration", "sync", True, 7, 0)]:
                if kind == "exceptional":
                    continue
                ns = self.times.get((o, v, r, p), {}).get(sid, 10.0)
                rows.append({"id": sid, "name": sid, "kind": kind, "ops": OPS.get(sid, 1000), "zero_allocation": zero,
                             "checksum": checksum, "median_ns": ns, "min_ns": ns, "p90_ns": ns, "calls_per_round": 100})
            dump("mixed-{}-{}-p{}-{}.json".format(o, v, p, r),
                 {"schema": 1, "mode": "mixed", "runtime": RUNTIME, "role": r,
                  "variant": self.verify[r]["variant"], "source": self.verify[r]["source"], "order": o,
                  "variant_order": v, "pass": p, "rows": rows})
        if self.isolated is not None:
            dump("isolated.json", {"schema": 1, "mode": "isolated", "runtime": RUNTIME, "bdn_job": "regression",
                                   "rows": self.isolated})
        return self.dir


def analyse(test, run, config=None):
    return R.analyse(run.write(), config or cfg())


class OrderTests(unittest.TestCase):
    def test_mixed_plan_is_the_documented_order(self):
        plan = list(R.mixed_plan(2))
        self.assertEqual(len(plan), 16)
        self.assertEqual(plan[:8], [
            (1, "catalogue", "baseline-first", "baseline"), (1, "catalogue", "baseline-first", "candidate"),
            (1, "catalogue", "candidate-first", "candidate"), (1, "catalogue", "candidate-first", "baseline"),
            (1, "reversed", "baseline-first", "baseline"), (1, "reversed", "baseline-first", "candidate"),
            (1, "reversed", "candidate-first", "candidate"), (1, "reversed", "candidate-first", "baseline")])
        self.assertEqual([p[1:] for p in plan[8:]], [p[1:] for p in plan[:8]])
        self.assertEqual({p[0] for p in plan[8:]}, {2})


class B4Tests(unittest.TestCase):
    @staticmethod
    def cells(values):
        """values: {(order, vorder): (baseline, candidate)}"""
        out = {}
        for (o, v), (b, c) in values.items():
            out[(o, v, "baseline")] = b
            out[(o, v, "candidate")] = c
        return out

    def test_geometric_mean_over_variant_orders_and_the_worse_scenario_order(self):
        stat = R.b4(self.cells({("catalogue", "baseline-first"): (10.0, 11.0),
                                ("catalogue", "candidate-first"): (10.0, 9.0),
                                ("reversed", "baseline-first"): (10.0, 10.5),
                                ("reversed", "candidate-first"): (10.0, 10.5)}))
        self.assertAlmostEqual(stat["orders"]["catalogue"]["ratio"], math.sqrt(1.1 * 0.9))
        self.assertAlmostEqual(stat["orders"]["reversed"]["ratio"], 1.05)
        self.assertEqual(stat["worse_order"], "reversed")
        self.assertAlmostEqual(stat["statistic"], 1.05)
        self.assertAlmostEqual(stat["delta_ns"], 0.5)

    def test_a_missing_cell_gives_no_statistic(self):
        values = {("catalogue", "baseline-first"): (10.0, 11.0), ("catalogue", "candidate-first"): (10.0, 9.0),
                  ("reversed", "baseline-first"): (10.0, 10.5)}
        self.assertIsNone(R.b4(self.cells(values)))

    def test_slower_needs_both_thresholds(self):
        self.assertTrue(R.slower(1.06, 0.6))
        self.assertFalse(R.slower(1.06, 0.4))  # 6% of a 7 ns pipeline: below 0.5 ns
        self.assertFalse(R.slower(1.05, 5.0))  # exactly 5%: not above it
        self.assertFalse(R.slower(None, 5.0))


class GateTests(unittest.TestCase):
    def test_identical_variants_pass(self):
        a = analyse(self, Run(self))
        self.assertEqual(a["blocking"], [])
        verdicts = {s["id"]: s["allocation"]["verdict"] for s in a["scenarios"]}
        self.assertEqual(verdicts, {"S1.100": "ok", "S4": "ok", "A4": "ok", "X1": "ok"})
        self.assertAlmostEqual(a["scenarios"][0]["mixed"]["statistic"], 1.0)
        self.assertAlmostEqual(a["calibration"]["statistic"], 1.0)
        text = R.markdown(a)
        self.assertIn("Blocking gates: passed", text)
        self.assertIn("Marked slower: none.", text)

    def test_mixed_takes_the_median_over_passes(self):
        # One process per cell in a rare JIT state (here: twice as fast) must not move the statistic.
        run = Run(self, passes=3)
        run.time("S1.100", "baseline", 5.0, order="reversed", vorder="candidate-first", passno=2)
        run.time("S1.100", "candidate", 20.0, order="catalogue", vorder="baseline-first", passno=1)
        a = analyse(self, run)
        self.assertAlmostEqual(a["scenarios"][0]["mixed"]["statistic"], 1.0)
        run = Run(self, passes=3)
        run.time("S1.100", "candidate", 11.0, passno=1)
        run.time("S1.100", "candidate", 11.0, passno=3)
        self.assertAlmostEqual(analyse(self, run)["scenarios"][0]["mixed"]["statistic"], 1.1)

    def test_slower_scenario_is_marked_but_does_not_block(self):
        run = Run(self)
        run.time("S4", "candidate", 12.0)
        a = analyse(self, run)
        s4 = next(s for s in a["scenarios"] if s["id"] == "S4")
        self.assertTrue(s4["mixed"]["slower"])
        self.assertEqual(a["blocking"], [])
        self.assertIn("Marked slower: S4.", R.markdown(a))

    def test_checksum_mismatch_blocks(self):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree", {"S4": {"checksum": 1}})
        a = analyse(self, run)
        self.assertTrue(any(b.startswith("S4: checksum mismatch") for b in a["blocking"]), a["blocking"])

    def test_checksum_mismatch_in_a_mixed_process_blocks(self):
        run = Run(self)
        path = run.write()
        name = os.path.join(path, "mixed-reversed-candidate-first-p2-candidate.json")
        with open(name, encoding="utf-8") as fh:
            data = json.load(fh)
        data["rows"][0]["checksum"] += 1
        with open(name, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        a = R.analyse(path, cfg())
        self.assertTrue(any(b.startswith("S1.100: checksum mismatch") for b in a["blocking"]), a["blocking"])

    def test_an_unstable_checksum_blocks(self):
        run = Run(self)
        run.verify["baseline"] = verify_file("baseline", "Baseline", "v1.6.0 (55ad50b07d69)",
                                             {"A4": {"checksum_stable": False}})
        a = analyse(self, run)
        self.assertTrue(any(b.startswith("A4: checksum mismatch") for b in a["blocking"]), a["blocking"])

    def test_any_byte_in_a_zero_allocation_scenario_blocks(self):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                              {"S1.100": {"alloc_bytes_again": 24}})
        a = analyse(self, run)
        self.assertTrue(any("S1.100: zero-allocation scenario allocates" in b for b in a["blocking"]), a["blocking"])
        self.assertIn("**fail**", R.markdown(a))

    def test_a_zero_allocation_scenario_that_the_baseline_breaks_is_a_catalogue_error(self):
        run = Run(self)
        run.verify["baseline"] = verify_file("baseline", "Baseline", "v1.6.0 (55ad50b07d69)",
                                             {"S1.100": {"alloc_bytes": 64}})
        a = analyse(self, run)
        self.assertTrue(any("the catalogue is wrong" in b for b in a["blocking"]), a["blocking"])

    def test_an_allocation_increase_without_a_record_blocks(self):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                              {"S4": {"alloc_bytes": 64 * 184, "alloc_bytes_again": 64 * 184}})
        a = analyse(self, run)
        self.assertTrue(any(b.startswith("S4: allocates 184.000 B/op, 24.000 more") for b in a["blocking"]),
                        a["blocking"])

    def test_a_recorded_increase_passes_up_to_its_bytes(self):
        record = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 184, "reason": "a cached delegate", "issue": 97}
        for measured, blocks in ((184, False), (192, True)):
            with self.subTest(measured=measured):
                run = Run(self)
                run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                                      {"S4": {"alloc_bytes": 64 * measured,
                                                              "alloc_bytes_again": 64 * measured}})
                a = analyse(self, run, cfg(allocation_increases=[record]))
                self.assertEqual(bool(a["blocking"]), blocks, a["blocking"])
                s4 = next(s for s in a["scenarios"] if s["id"] == "S4")
                self.assertEqual(s4["allocation"]["verdict"], "fail" if blocks else "recorded")

    def test_a_record_for_the_other_framework_does_not_count(self):
        record = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 184, "reason": "net8.0 only", "issue": 97,
                  "framework": "net8.0"}
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                              {"S4": {"alloc_bytes": 64 * 184, "alloc_bytes_again": 64 * 184}})
        a = analyse(self, run, cfg(allocation_increases=[record]))
        self.assertTrue(a["blocking"])

    def test_less_allocation_passes(self):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                              {"S4": {"alloc_bytes": 0, "alloc_bytes_again": 0}})
        a = analyse(self, run)
        self.assertEqual(a["blocking"], [])
        self.assertEqual(next(s for s in a["scenarios"] if s["id"] == "S4")["allocation"]["verdict"], "less")

    def test_a_baseline_from_another_release_blocks(self):
        run = Run(self)
        run.verify["baseline"]["source"] = "v1.5.0 (0123456789ab)"
        a = analyse(self, run)
        self.assertTrue(any("run fetch-baseline again" in b for b in a["blocking"]), a["blocking"])

    def test_an_aa_run_gives_both_roles_the_same_variant(self):
        a = analyse(self, Run(self, aa=True))
        self.assertEqual(a["blocking"], [])
        self.assertTrue(a["aa"])
        self.assertIn("A/A", a["environment"]["line"])
        run = Run(self, aa=True)
        run.verify["candidate"]["variant"] = "Candidate"
        self.assertTrue(analyse(self, run)["blocking"])

    def test_isolated_marks_only_when_the_intervals_are_disjoint(self):
        def row(role, median, lo, hi):
            return {"role": role, "variant": role.title(), "id": "S4", "median_ns": median, "min_ns": median,
                    "mean_ns": median, "ci_lower_ns": lo, "ci_upper_ns": hi, "iterations": 10, "alloc_b_op": 160}
        for (b, c), marked in ((((10.0, 9.9, 10.1), (11.0, 10.9, 11.1)), True),
                               (((10.0, 9.0, 11.0), (11.0, 10.5, 11.5)), False)):
            with self.subTest(b=b, c=c):
                run = Run(self)
                run.isolated = [row("baseline", *b), row("candidate", *c)]
                s4 = next(s for s in analyse(self, run)["scenarios"] if s["id"] == "S4")
                self.assertAlmostEqual(s4["isolated"]["ratio"], 1.1)
                self.assertEqual(s4["isolated"]["slower"], marked)

    def test_many_call_site_scenarios_are_not_marked_in_isolated_mode(self):
        def row(role, sid, median):
            return {"role": role, "variant": role.title(), "id": sid, "median_ns": median, "min_ns": median,
                    "mean_ns": median, "ci_lower_ns": median - 0.1, "ci_upper_ns": median + 0.1, "iterations": 30,
                    "launch_medians_ns": [median] * 3}
        global CATALOGUE
        saved = CATALOGUE
        CATALOGUE = saved + [("M2.class", "sync", True, 81770, 0)]
        OPS["M2.class"] = 1000
        try:
            run = Run(self)
            run.isolated = [row("baseline", "M2.class", 20.0), row("candidate", "M2.class", 47.0),
                            row("baseline", "S4", 10.0), row("candidate", "S4", 12.0)]
            a = analyse(self, run)
        finally:
            CATALOGUE = saved
        by = {s["id"]: s for s in a["scenarios"]}
        self.assertFalse(by["M2.class"]["isolated"]["slower"])
        self.assertEqual(by["M2.class"]["isolated"]["gated_by"], "mixed")
        self.assertTrue(by["S4"]["isolated"]["slower"])
        floor = R.noise_floor([json.loads(json.dumps(a))])["net9.0"]
        self.assertEqual(floor["isolated_many_call_sites_range"], [2.35, 2.35])
        self.assertEqual(floor["isolated_range"], [1.2, 1.2])

    def test_exceptional_scenarios_are_reported_apart(self):
        a = analyse(self, Run(self))
        x1 = next(s for s in a["scenarios"] if s["id"] == "X1")
        self.assertNotIn("mixed", x1)
        self.assertIn("Reported separately", R.markdown(a))

    def test_the_tables_are_json(self):
        a = analyse(self, Run(self))
        again = json.loads(json.dumps(a))
        self.assertEqual(again["schema"], 1)
        self.assertEqual(again["environment"]["framework"], "net9.0")
        self.assertIn("candidate_commit", again["environment"])


class NoiseFloorTests(unittest.TestCase):
    def test_the_floor_spans_every_timed_row_of_every_run(self):
        first, second = Run(self, aa=True), Run(self, aa=True)
        first.time("S4", "candidate", 10.6)
        second.time("S1.100", "candidate", 9.7)
        tables = [json.loads(json.dumps(analyse(self, r))) for r in (first, second)]
        floor = R.noise_floor(tables)["net9.0"]
        self.assertEqual(len(floor["runs"]), 2)
        self.assertEqual(floor["mixed_range"], [0.97, 1.06])
        self.assertEqual(floor["marked_slower"], ["S4"])
        self.assertIn("(largest S4)", floor["mixed"])
        self.assertNotIn("isolated", floor)

    def test_only_runs_of_the_same_code_count(self):
        path = os.path.join(tempfile.mkdtemp(prefix="regression-test-"), "t.json")
        self.addCleanup(shutil.rmtree, os.path.dirname(path))
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(json.loads(json.dumps(analyse(self, Run(self)))), fh)
        self.assertEqual(quiet(R.main, ["noise", path]), 1)
        self.assertEqual(quiet(R.main, ["noise", path, "--identical"]), 0)


CATALOGUE_ROWS = {sid: {"id": sid, "kind": kind, "zero_allocation": zero} for sid, kind, zero, _, _ in CATALOGUE}
CATALOGUE_ROWS["M2.class"] = {"id": "M2.class", "kind": "sync", "zero_allocation": True}

WORST_CASE = {
    "kind": "worst-case",
    "scenario": "S4",
    "against": "v1.6.0",
    "issue": 97,
    "bound": 0.08,
    "work": "one extra type test on the failure path",
    "targets": ["M2.class"],
}
TRADE = {
    "kind": "cross-runtime-trade",
    "scenario": "S4",
    "against": "v1.6.0",
    "issue": 97,
    "statement": "a struct enumerator: slower on CoreCLR, faster on Mono and IL2CPP",
    "players": {"mono": {"ratio": 0.8, "table": "results/players/mono.md"},
                "il2cpp-release": {"ratio": 0.9, "table": "results/players/il2cpp.md"}},
}


class BaselineJsonTests(unittest.TestCase):
    def problems(self, **extra):
        return R.validate_baseline(cfg(**extra), CATALOGUE_ROWS)

    def test_the_committed_file_is_valid(self):
        self.assertEqual(R.validate_baseline(R.load_baseline(), R.AnyScenario()), [])
        self.assertEqual(quiet(R.main, ["check-baseline"]), 0)

    def test_valid_declarations(self):
        self.assertEqual(self.problems(declared=[WORST_CASE, TRADE]), [])

    def test_a_worst_case_bound_is_capped(self):
        e = dict(WORST_CASE, bound=0.2)
        self.assertTrue(any("'bound'" in p for p in self.problems(declared=[e])))
        e = dict(WORST_CASE, player_bound=0.12)
        self.assertTrue(any("player_bound" in p for p in self.problems(declared=[e])))

    def test_a_worst_case_names_its_targets_and_work(self):
        for key in ("targets", "work"):
            e = {k: v for k, v in WORST_CASE.items() if k != key}
            self.assertTrue(any("'{}' is missing".format(key) in p for p in self.problems(declared=[e])), key)
        e = dict(WORST_CASE, targets=["S4"])
        self.assertTrue(self.problems(declared=[e]))

    def test_a_trade_must_win_on_mono_and_il2cpp(self):
        e = copy.deepcopy(TRADE)
        e["players"]["mono"]["ratio"] = 1.0
        self.assertTrue(any("faster there" in p for p in self.problems(declared=[e])))
        e = copy.deepcopy(TRADE)
        del e["players"]["il2cpp-release"]
        self.assertTrue(any("needs players.il2cpp-release" in p for p in self.problems(declared=[e])))

    def test_declarations_are_against_the_release(self):
        e = dict(WORST_CASE, against="v1.5.0")
        self.assertTrue(any("'against'" in p for p in self.problems(declared=[e])))

    def test_unknown_kinds_and_keys_are_problems(self):
        self.assertTrue(self.problems(declared=[dict(WORST_CASE, kind="speedup")]))
        self.assertTrue(self.problems(declared=[dict(WORST_CASE, note="x")]))
        self.assertTrue(R.validate_baseline({"release": "v1.6.0", "extra": 1}, CATALOGUE_ROWS))
        self.assertTrue(R.validate_baseline({"release": "latest"}, CATALOGUE_ROWS))

    def test_allocation_records(self):
        good = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 184, "reason": "why", "issue": 97}
        self.assertEqual(self.problems(allocation_increases=[good]), [])
        for bad in (dict(good, scenario="S1.100"), dict(good, scenario="nope"), dict(good, against="v1.5.0"),
                    dict(good, reason=" "), dict(good, issue="#97"), dict(good, framework="net7.0"),
                    dict(good, bytes_per_op=-1), {k: v for k, v in good.items() if k != "reason"}):
            with self.subTest(bad=bad):
                self.assertTrue(self.problems(allocation_increases=[bad]))

    def test_a_malformed_file_blocks_the_report_without_crashing_it(self):
        a = analyse(self, Run(self), cfg(declared=[{"kind": "worst-case", "scenario": "S4"}]))
        self.assertTrue(any(b.startswith("baseline.json: ") for b in a["blocking"]))
        self.assertEqual(a["declared"], [])

    def test_declarations_are_evaluated(self):
        run = Run(self)
        run.time("S4", "candidate", 10.5)
        a = analyse(self, run, cfg(declared=[dict(WORST_CASE, targets=["S1.100"]), TRADE]))
        self.assertEqual(a["blocking"], [])
        worst, trade = a["declared"]
        checks = {c[0]: c for c in worst["checks"]}
        self.assertTrue(checks["mixed"][2])  # 1.05 <= 1.08
        self.assertIn("pending", checks["mono"][1])
        self.assertTrue(all(c[2] for c in trade["checks"] if c[0] in ("mono", "il2cpp-release")))
        self.assertIn("Declared trades", R.markdown(a))


class ReadmeTests(unittest.TestCase):
    def test_the_examples_of_the_readme_are_valid(self):
        with open(os.path.join(R.SUITE, "README.md"), encoding="utf-8") as fh:
            text = fh.read()
        blocks = [b.split("```", 1)[0] for b in text.split("```json\n")[1:]]
        examples = [json.loads(part) for b in blocks for part in b.strip().split("\n\n")]
        records = [e for e in examples if "bytes_per_op" in e]
        declared = [e for e in examples if "kind" in e]
        self.assertTrue(records and len(declared) == 2 and any("release" in e for e in examples))
        self.assertEqual(R.validate_baseline(cfg(allocation_increases=records, declared=declared), R.AnyScenario()), [])


class ScopeTests(unittest.TestCase):
    def test_what_is_measured(self):
        for path in ("Packages/Unity-NOPE/Runtime/Core/Result/Result.cs", "dotnet/benchmarks/Regression/baseline.json",
                     ".github/workflows/benchmark-regression.yml", "Assets/Tests/TestKit/AllocAssert.cs",
                     "dotnet/Directory.Packages.props", "dotnet/global.json"):
            self.assertTrue(R.needs_run([path]), path)
        for path in ("README.md", "docs/design/07-benchmark-methodology.md", "Assets/Tests/Suite/ResultTests.cs",
                     "dotnet/benchmarks/NOPE.Benchmarks/Program.cs", ".github/workflows/dotnet-ci.yml",
                     "Packages/Unity-NOPE/package.json"):
            self.assertFalse(R.needs_run([path]), path)


class WorkflowTests(unittest.TestCase):
    WORKFLOW = os.path.join(R.REPO, ".github", "workflows", "benchmark-regression.yml")

    def setUp(self):
        with open(self.WORKFLOW, encoding="utf-8") as fh:
            self.text = fh.read()

    def test_the_job_is_never_skipped_under_its_name(self):
        # GitHub counts a skipped job as passed and names its check after the if: expression (#136, #138).
        jobs = self.text.split("\njobs:\n", 1)[1]
        self.assertNotRegex(jobs, r"(?m)^    if:")
        self.assertIn("    name: Benchmark regression, CoreCLR (${{ matrix.framework }})\n", jobs)

    def test_pull_requests_have_no_path_filter(self):
        on = self.text.split("\non:\n", 1)[1].split("\npermissions:", 1)[0]
        self.assertNotIn("paths", on)

    def test_the_scope_covers_this_workflow(self):
        self.assertTrue(R.needs_run([os.path.relpath(self.WORKFLOW, R.REPO).replace(os.sep, "/")]))

    def test_an_unfinished_run_fails_the_report_cleanly(self):
        empty = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, empty)
        self.assertEqual(quiet(R.main, ["report", empty]), 1)


if __name__ == "__main__":
    unittest.main()
