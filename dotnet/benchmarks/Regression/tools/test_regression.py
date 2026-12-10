#!/usr/bin/env python3
"""Tests of regression.py: the documented orders, the B-4 statistic, the gates and baseline.json (#97).

Run: python3 -B dotnet/benchmarks/Regression/tools/test_regression.py
Standard library only; nothing here starts dotnet.
"""
import argparse
import contextlib
import copy
import glob
import io
import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import regression as R  # noqa: E402

RUNTIME = {"name": "CoreCLR", "description": ".NET 9.0.0", "framework": ".NETCoreApp,Version=v9.0", "os": "Linux 6.8: x",
           "arch": "X64", "processors": 4, "gc": "workstation, Batch", "tiered_compilation": "default",
           "tiered_pgo": "default", "ready_to_run": "default", "configuration": "Release"}
# Verify runs with dynamic PGO off (regression.py VERIFY_PGO); the timing modes run the default.
VERIFY_RUNTIME = dict(RUNTIME, tiered_pgo="0")
COMMIT = "55ad50b07d69b83824b474239301ae9e544ac1bc"
BASELINE_SOURCE = "v1.6.0 (55ad50b07d69)"

# id, kind, zero_allocation, checksum, bytes in 64 calls
CATALOGUE = [
    ("S1.100", "sync", True, 655250, 0),
    ("S4", "sync", False, 80174, 64 * 160),
    ("A4", "async", False, 5509, 64 * 98),
    ("X1", "exceptional", False, -400, 64 * 100 * 568),
]
OPS = {"S1.100": 1000, "S4": 1, "A4": 1, "X1": 100}
DEFINES = {"A4": ["NOPE_UNITASK"]}


# H (Opus, #178): an unmarked scenario whose release reads 0 B; judged per framework (#182).
H_MESSAGE = ("{}: not marked zero-allocation on net9.0, but v1.6.0 allocates 0 B in 64 calls there: the measurement or "
             "the catalogue is wrong (a scenario the release holds at 0 B gets the mark, in baseline.json and "
             "Catalogue/*.cs; on one framework only, a list of it)")


def quiet(fn, *args):
    """fn(*args) without its output: an ::error line in a passing self-test would annotate the CI job."""
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        return fn(*args)


REGISTRATION = re.compile(
    r'(?:\bAdd|new ScenarioCase)\("(?P<id>[^"]*)", "(?:[^"\\]|\\.)*", [\w.]+, (?:\w+, )?'
    r'(?P<mark>true|false|ZeroAllocation\.All|ZeroAllocation\.None|ZeroAllocation\.On\((?P<on>[^)]*)\)), ')


def catalogue_source(folder):
    """[(id, {zero_allocation, symbols})] of the registrations in folder's *.cs, in file and line order: the mark as
    baseline.json spells it and the #if symbols around the registration. AssertionError for what it cannot read."""
    found = []
    for name in sorted(n for n in os.listdir(folder) if n.endswith(".cs")):
        stack = []
        with open(os.path.join(folder, name), encoding="utf-8") as fh:
            for k, line in enumerate(fh, 1):
                code = line.strip()
                where = "{}:{}".format(name, k)
                if code.startswith("#if "):
                    symbol = code[4:].strip()
                    assert re.fullmatch(r"[A-Z][A-Z0-9_]*", symbol), "{}: the self-test reads `#if SYMBOL` only".format(where)
                    stack.append(symbol)
                elif code.startswith("#endif"):
                    assert stack, "{}: #endif without #if".format(where)
                    stack.pop()
                elif code.startswith(("#else", "#elif")):
                    raise AssertionError("{}: the self-test reads `#if SYMBOL` and `#endif` only".format(where))
                if not re.search(r'(?:\bAdd|new ScenarioCase)\("', code):
                    continue
                m = REGISTRATION.search(code)
                assert m, "{}: cannot read the registration {!r}".format(where, code)
                mark = m.group("mark")
                if m.group("on") is not None:
                    assert re.fullmatch(r'\s*"[^"\\]*"(?:\s*,\s*"[^"\\]*")*\s*', m.group("on")), (
                        "{}: ZeroAllocation.On takes string literals here, which the self-test can read".format(where))
                    mark = re.findall(r'"([^"]*)"', m.group("on"))
                else:
                    mark = mark in ("true", "ZeroAllocation.All")
                found.append((m.group("id"), {"zero_allocation": mark, "symbols": list(stack), "file": name}))
        assert not stack, "{}: #if without #endif".format(name)
    return found


def catalogue_mismatches(source, expected):
    """How the registrations (catalogue_source) differ from baseline.json's catalogue: the ids, each mark, the #if
    symbols (the scenario's defines, and NOPE_SINCE_X_Y_Z for a `since`), and the order of the registrations within each
    file, which is the catalogue's order (#183 review, Neon 3), here without building anything. The order across files
    (Scenarios.cs calls AddAsync between C1 and X1) is the report's to check: each verify file records its variant's
    whole catalogue, the `since` scenarios that run apart included (#186, D2)."""
    out = []
    ids = [sid for sid, _ in source]
    if sorted(ids) != sorted(expected):
        out.append("the sources register {}, baseline.json lists {}".format(sorted(ids), sorted(expected)))
    for sid, found in source:
        e = expected.get(sid)
        if e is None:
            continue
        if found["zero_allocation"] != e["zero_allocation"]:
            out.append("{}: marked {} in the sources, {} in baseline.json".format(
                sid, json.dumps(found["zero_allocation"]), json.dumps(e["zero_allocation"])))
        symbols = set(e.get("defines", [])) | ({R.since_symbol(e["since"])} if "since" in e else set())
        if set(found["symbols"]) != symbols:
            out.append("{}: inside #if {} in the sources, but baseline.json says {}".format(
                sid, sorted(found["symbols"]), sorted(symbols)))
    for name in sorted({f["file"] for _, f in source}):
        here = [sid for sid, f in source if f["file"] == name]
        listed = [sid for sid in expected if sid in here]
        if listed != here:
            out.append("{}: registers {} in this order, baseline.json lists them as {}".format(name, here, listed))
    return out


def expected_catalogue():
    out = {}
    for sid, kind, zero, _, _ in CATALOGUE:
        out[sid] = {"kind": kind, "ops": OPS[sid], "zero_allocation": zero}
        if sid in DEFINES:
            out[sid]["defines"] = DEFINES[sid]
    return out


def cfg(**extra):
    c = {"release": "v1.6.0", "commit": COMMIT, "catalogue": expected_catalogue(), "allocation_ceilings": [],
         "allocation_increases": [], "declared": []}
    c.update(extra)
    return c


def verify_file(role, variant, source, overrides=None, drop=()):
    rows = []
    for sid, kind, zero, checksum, nbytes in CATALOGUE:
        if sid in drop:
            continue
        row = {"id": sid, "name": sid + " scenario", "kind": kind, "ops": OPS[sid], "zero_allocation": zero,
               "checksum": checksum, "checksum_stable": True, "alloc_bytes": nbytes, "alloc_bytes_again": nbytes,
               "alloc_calls": 64, "alloc_b_op": nbytes / (64 * OPS[sid])}
        row.update((overrides or {}).get(sid, {}))
        rows.append(row)
    return {"schema": 1, "mode": "verify", "runtime": VERIFY_RUNTIME, "role": role, "variant": variant, "source": source,
            "rows": rows}


def iso_row(role, sid, median, lo=None, hi=None, variant=None, **extra):
    row = {"role": role, "variant": variant or role.title(), "id": sid, "median_ns": median, "min_ns": median,
           "mean_ns": median, "ci_lower_ns": median - 0.1 if lo is None else lo,
           "ci_upper_ns": median + 0.1 if hi is None else hi, "iterations": 30, "launch_medians_ns": [median] * 3}
    row.update(extra)
    return row


class Run:
    """A run directory as regression.py run writes it, with times chosen by the test."""

    def __init__(self, test, aa=False, passes=3):
        self.dir = tempfile.mkdtemp(prefix="regression-test-")
        test.addCleanup(shutil.rmtree, self.dir)
        self.aa = aa
        self.passes = passes
        self.verify = {"baseline": verify_file("baseline", "Baseline", BASELINE_SOURCE),
                       "candidate": verify_file("candidate", "Baseline" if aa else "Candidate",
                                                BASELINE_SOURCE if aa else "working tree")}
        # time_ns[(order, vorder, role, pass)][id]
        self.times = {}
        self.isolated = None
        self.env = {}

    def time(self, sid, role, ns, order=None, vorder=None, passno=None):
        for o, v, r, p in self.cells():
            if r == role and order in (None, o) and vorder in (None, v) and passno in (None, p):
                self.times.setdefault((o, v, r, p), {})[sid] = ns

    def cells(self):
        for p, o, v, r in R.mixed_plan(self.passes):
            yield o, v, r, p

    def path(self, name):
        return os.path.join(self.dir, name)

    def dump(self, name, data):
        with open(self.path(name), "w", encoding="utf-8") as fh:
            json.dump(data, fh)

    def edit(self, name, change):
        with open(self.path(name), encoding="utf-8") as fh:
            data = json.load(fh)
        change(data)
        self.dump(name, data)

    def write(self):
        env = {"schema": 2, "framework": "net9.0", "aa": self.aa, "passes": self.passes, "quick": False, "event": "local",
               "modes": {"verify": "done", "mixed": "done" if self.passes else "skipped",
                         "isolated": "skipped" if self.isolated is None else "done"},
               "isolated_scenarios": list(dict.fromkeys(r["id"] for r in self.isolated)) if self.isolated else None,
               "machine": {"cpu": "Test CPU", "cores": 4, "os": "Linux", "host": "local", "ci": False},
               "candidate_commit": "c" * 40, "candidate_describe": "c test", "candidate_head": None,
               "candidate_changes": False, "release": "v1.6.0", "release_commit": COMMIT, "durations_s": {}, "github": {}}
        env.update(self.env)
        self.dump("environment.json", env)
        # The candidate's scenarios that it runs apart (`since`) have a verify process of their own and no mixed rows.
        apart = env.get("since_scenarios") or []
        for role, data in self.verify.items():
            # The host records the variant's whole catalogue in its order (#186, D2): the rows' ids, unless a test sets it.
            data = dict(data, catalogue=data.get("catalogue", list(dict.fromkeys(r["id"] for r in data["rows"]))))
            if role == "candidate" and apart:
                self.dump("verify-candidate.json", dict(data, rows=[r for r in data["rows"] if r["id"] not in apart]))
                self.dump(R.VERIFY_SINCE, dict(data, rows=[r for r in data["rows"] if r["id"] in apart]))
            else:
                self.dump("verify-{}.json".format(role), data)
        for (o, v, r, p) in self.cells():
            rows = []
            for row in self.verify[r]["rows"] + [{"id": "calibration", "kind": "sync", "checksum": 7}]:
                if row["kind"] == "exceptional" or row["id"] in apart:
                    continue
                sid = row["id"]
                ns = self.times.get((o, v, r, p), {}).get(sid, 10.0)
                rows.append({"id": sid, "name": sid, "kind": row["kind"], "ops": OPS.get(sid, 1000),
                             "zero_allocation": True, "checksum": row["checksum"], "median_ns": ns, "min_ns": ns,
                             "p90_ns": ns, "calls_per_round": 100})
            self.dump(R.mixed_name(p, o, v, r),
                      {"schema": 1, "mode": "mixed", "runtime": RUNTIME, "role": r,
                       "variant": self.verify[r]["variant"], "source": self.verify[r]["source"], "order": o,
                       "variant_order": v, "pass": p, "rows": rows})
        if self.isolated is not None:
            self.dump("isolated.json", {"schema": 1, "mode": "isolated", "runtime": RUNTIME, "bdn_job": "ci",
                                        "rows": self.isolated})
        return self.dir


def analyse(test, run, config=None, event=None):
    return R.analyse(run.write(), config or cfg(), event)


def by_id(a):
    return {s["id"]: s for s in a["scenarios"]}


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
        self.assertEqual(a["warnings"], [])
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
        self.assertTrue(by_id(a)["S4"]["mixed"]["slower"])
        self.assertEqual(a["blocking"], [])
        self.assertIn("Marked slower: S4.", R.markdown(a))

    def test_checksum_mismatch_blocks(self):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree", {"S4": {"checksum": 1}})
        a = analyse(self, run)
        self.assertTrue(any(b.startswith("S4: checksum mismatch") for b in a["blocking"]), a["blocking"])

    def test_checksum_mismatch_in_a_mixed_process_blocks(self):
        run = Run(self)
        run.write()

        def bump(data):
            data["rows"][0]["checksum"] += 1
        run.edit("mixed-reversed-candidate-first-p2-candidate.json", bump)
        a = R.analyse(run.dir, cfg())
        self.assertTrue(any(b.startswith("S1.100: checksum mismatch") for b in a["blocking"]), a["blocking"])

    def test_an_unstable_checksum_blocks(self):
        run = Run(self)
        run.verify["baseline"] = verify_file("baseline", "Baseline", BASELINE_SOURCE, {"A4": {"checksum_stable": False}})
        a = analyse(self, run)
        self.assertTrue(any(b.startswith("A4: checksum mismatch") for b in a["blocking"]), a["blocking"])

    def test_any_byte_in_a_zero_allocation_scenario_blocks(self):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                              {"S1.100": {"alloc_bytes": 24, "alloc_bytes_again": 24}})
        a = analyse(self, run)
        self.assertTrue(any("S1.100: zero-allocation scenario allocates" in b for b in a["blocking"]), a["blocking"])
        self.assertIn("**fail**", R.markdown(a))

    def test_a_zero_allocation_scenario_that_the_baseline_breaks_is_a_catalogue_error(self):
        run = Run(self)
        run.verify["baseline"] = verify_file("baseline", "Baseline", BASELINE_SOURCE,
                                             {"S1.100": {"alloc_bytes": 64, "alloc_bytes_again": 64}})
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
                self.assertEqual(by_id(a)["S4"]["allocation"]["verdict"], "fail" if blocks else "recorded")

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
        self.assertEqual(by_id(a)["S4"]["allocation"]["verdict"], "less")

    def test_a_baseline_from_another_release_or_commit_blocks(self):
        for source in ("v1.5.0 (0123456789ab)", "v1.6.0 (0123456789ab)", "v1.6.0"):
            with self.subTest(source=source):
                run = Run(self)
                run.verify["baseline"]["source"] = source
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
        for (b, c), marked in ((((10.0, 9.9, 10.1), (11.0, 10.9, 11.1)), True),
                               (((10.0, 9.0, 11.0), (11.0, 10.5, 11.5)), False)):
            with self.subTest(b=b, c=c):
                run = Run(self)
                run.isolated = [iso_row("baseline", "S4", *b), iso_row("candidate", "S4", *c)]
                s4 = by_id(analyse(self, run))["S4"]
                self.assertAlmostEqual(s4["isolated"]["ratio"], 1.1)
                self.assertEqual(s4["isolated"]["slower"], marked)

    def test_many_call_site_scenarios_are_not_marked_in_isolated_mode(self):
        global CATALOGUE
        saved = CATALOGUE
        CATALOGUE = saved + [("M2.class", "sync", True, 81770, 0)]
        OPS["M2.class"] = 1000
        try:
            run = Run(self)
            run.isolated = [iso_row("baseline", "M2.class", 20.0), iso_row("candidate", "M2.class", 47.0),
                            iso_row("baseline", "S4", 10.0), iso_row("candidate", "S4", 12.0)]
            a = analyse(self, run)
        finally:
            CATALOGUE = saved
        by = by_id(a)
        self.assertFalse(by["M2.class"]["isolated"]["slower"])
        self.assertEqual(by["M2.class"]["isolated"]["gated_by"], "mixed")
        self.assertTrue(by["S4"]["isolated"]["slower"])
        floor = R.noise_floor([json.loads(json.dumps(a))])["net9.0"]
        self.assertEqual(floor["isolated_many_call_sites_range"], [2.35, 2.35])
        self.assertEqual(floor["isolated_range"], [1.2, 1.2])

    def test_exceptional_scenarios_are_reported_apart(self):
        a = analyse(self, Run(self))
        self.assertNotIn("mixed", by_id(a)["X1"])
        self.assertIn("Reported separately", R.markdown(a))

    def test_the_tables_are_json(self):
        a = analyse(self, Run(self))
        again = json.loads(json.dumps(a, allow_nan=False))
        self.assertEqual(again["schema"], 2)
        self.assertEqual(again["environment"]["framework"], "net9.0")
        self.assertIn("candidate_commit", again["environment"])


class CatalogueTests(unittest.TestCase):
    """Item 2 of the review round on #178 (Opus B1, Neon 2): the measured catalogue must be baseline.json's."""

    def blocking(self, change):
        run = Run(self)
        for role in R.ROLES:
            change(run.verify[role])
        return analyse(self, run)["blocking"]

    def test_a_scenario_removed_from_both_variants_blocks(self):
        def drop(v):
            v["rows"] = [r for r in v["rows"] if r["id"] != "S4"]
        b = self.blocking(drop)
        self.assertTrue(any("lacks S4 of baseline.json's catalogue" in x for x in b), b)

    def test_a_lost_define_drops_the_async_scenarios_and_blocks(self):
        def drop(v):
            v["rows"] = [r for r in v["rows"] if r["kind"] != "async"]
        b = self.blocking(drop)
        self.assertTrue(any("lacks A4" in x and "NOPE_UNITASK" in x for x in b), b)

    def test_a_renamed_scenario_blocks(self):
        def rename(v):
            v["rows"][1]["id"] = "S4.renamed"
        b = self.blocking(rename)
        self.assertTrue(any("lacks S4 " in x for x in b), b)
        self.assertTrue(any("has S4.renamed, which baseline.json's catalogue does not list" in x for x in b), b)

    def test_a_scenario_added_without_its_entry_blocks(self):
        def add(v):
            v["rows"].append(dict(v["rows"][0], id="S8"))
        b = self.blocking(add)
        self.assertTrue(any("has S8" in x for x in b), b)

    def test_a_repeated_scenario_blocks(self):
        # Neon: a failing S1.100 row ahead of a passing one passed when the rows went through a dict.
        def repeat(v):
            v["rows"].insert(0, dict(v["rows"][0], alloc_bytes=9999, alloc_bytes_again=9999))
        b = self.blocking(repeat)
        self.assertTrue(any("S1.100 more than once" in x for x in b), b)

    def test_an_empty_catalogue_blocks(self):
        def empty(v):
            v["rows"] = []
        b = self.blocking(empty)
        self.assertTrue(any("catalogue is empty" in x for x in b), b)
        self.assertFalse(any("passed" in x for x in b))

    def test_a_cleared_zero_allocation_flag_blocks(self):
        def clear(v):
            v["rows"][0]["zero_allocation"] = False
        b = self.blocking(clear)
        self.assertTrue(any("S1.100: 'zero_allocation' is false" in x for x in b), b)

    def test_a_changed_kind_ops_or_order_blocks(self):
        def kind(v):
            v["rows"][1]["kind"] = "exceptional"

        def ops(v):
            v["rows"][1]["ops"] = 2

        def order(v):
            v["rows"][0], v["rows"][1] = v["rows"][1], v["rows"][0]
        self.assertTrue(any("S4: 'kind'" in x for x in self.blocking(kind)))
        self.assertTrue(any("S4: 'ops'" in x for x in self.blocking(ops)))
        self.assertTrue(any("order differs" in x for x in self.blocking(order)))

    def test_one_variant_without_a_scenario_blocks(self):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree", drop=("S4",))
        b = analyse(self, run)["blocking"]
        self.assertTrue(any("the candidate variant lacks S4" in x for x in b), b)


class FailClosedTests(unittest.TestCase):
    """Item 3 (Neon 3, Opus N5): every input of the gates is checked; a bad one is a GateError, never a pass."""

    def assertCannotJudge(self, run, message, config=None):
        with self.assertRaises(R.GateError) as caught:
            R.analyse(run.dir, config or cfg())
        self.assertIn(message, str(caught.exception))
        return str(caught.exception)

    def written(self, **kwargs):
        run = Run(self, **kwargs)
        run.write()
        return run

    def test_a_missing_mixed_file_with_three_passes(self):
        run = self.written(passes=3)
        os.remove(run.path("mixed-reversed-candidate-first-p3-baseline.json"))
        self.assertCannotJudge(run, "mixed-reversed-candidate-first-p3-baseline.json is missing")

    def test_every_mixed_file_missing(self):
        run = self.written()
        for name in os.listdir(run.dir):
            if name.startswith("mixed-"):
                os.remove(run.path(name))
        self.assertCannotJudge(run, "is missing: environment.json says 3 pass(es)")

    def test_a_stray_mixed_file(self):
        run = self.written(passes=1)
        shutil.copy(run.path("mixed-catalogue-baseline-first-p1-baseline.json"),
                    run.path("mixed-catalogue-baseline-first-p2-baseline.json"))
        self.assertCannotJudge(run, "not a process of the documented plan")

    def test_a_mixed_file_of_another_process(self):
        run = self.written(passes=1)
        run.edit("mixed-catalogue-baseline-first-p1-candidate.json", lambda d: d.update(variant="Baseline"))
        self.assertCannotJudge(run, "'variant' is 'Baseline'")

    def test_mixed_mode_that_failed_or_did_not_finish(self):
        for state in ("failed", "pending"):
            with self.subTest(state=state):
                run = Run(self)
                run.env["modes"] = {"verify": "done", "mixed": state, "isolated": "pending"}
                run.write()
                self.assertCannotJudge(run, "mixed mode did not finish ({})".format(state))

    def test_verify_mode_that_failed_or_a_missing_verify_file(self):
        run = Run(self)
        run.env["modes"] = {"verify": "failed", "mixed": "pending", "isolated": "pending"}
        run.write()
        self.assertCannotJudge(run, "verify mode did not finish (failed)")
        run = self.written()
        os.remove(run.path("verify-candidate.json"))
        self.assertCannotJudge(run, "no verify-candidate.json")

    def test_a_verify_file_without_its_catalogue(self):
        # #186, D2: the report compares each variant's whole catalogue with baseline.json's; the host records it.
        for change, message in (
                (lambda d: d.pop("catalogue"), "verify-baseline.json: 'catalogue' must list the variant's scenarios in "
                                               "its order, each once: the file was not written by this suite's host"),
                (lambda d: d.update(catalogue="S1.100,S4,A4,X1"), "verify-baseline.json: 'catalogue' must list"),
                (lambda d: d.update(catalogue=["S1.100", "S4", "A4", "X1", "S4"]), "verify-baseline.json: 'catalogue' "
                                                                                    "must list"),
                (lambda d: d.update(catalogue=["S1.100", "S4", "X1"]), "verify-baseline.json, row 3 (A4): the process "
                                                                        "ran A4, which its variant's catalogue does not "
                                                                        "have")):
            with self.subTest(message=message):
                run = self.written()
                run.edit("verify-baseline.json", change)
                self.assertCannotJudge(run, message)
        # The candidate's two verify processes run one variant: one catalogue.
        run, config = since_run(self)
        run.write()
        run.edit(R.VERIFY_SINCE, lambda d: d.update(catalogue=["S1.100", "S4", "A4", "X1", "N1"]))
        self.assertCannotJudge(run, "verify-candidate-since.json: 'catalogue' is [\"S1.100\", \"S4\", \"A4\", \"X1\", "
                                    "\"N1\"], but verify-candidate.json's is [\"S1.100\", \"N1\", \"S4\", \"A4\", "
                                    "\"X1\"]", config)

    def test_a_missing_isolated_file_when_the_mode_finished(self):
        run = Run(self)
        run.isolated = [iso_row("baseline", "S4", 10.0), iso_row("candidate", "S4", 10.0)]
        run.write()
        os.remove(run.path("isolated.json"))
        self.assertCannotJudge(run, "isolated.json is missing, although environment.json says isolated mode finished")

    def test_an_isolated_file_without_a_case(self):
        run = Run(self)
        run.isolated = [iso_row("baseline", "S4", 10.0), iso_row("candidate", "S4", 10.0)]
        run.env["isolated_scenarios"] = ["S4", "A4"]
        run.write()
        self.assertCannotJudge(run, "isolated.json lacks A4 (baseline), A4 (candidate)")

    def test_isolated_mode_that_did_not_finish(self):
        run = Run(self)
        run.env["modes"] = {"verify": "done", "mixed": "done", "isolated": "pending"}
        run.write()
        self.assertCannotJudge(run, "isolated mode did not finish (pending)")

    def test_the_not_counted_sentinel_and_other_byte_counts(self):
        for value in (-1, 1.5, "64", None, True):
            for key in ("alloc_bytes", "alloc_bytes_again"):
                with self.subTest(key=key, value=value):
                    run = Run(self)
                    run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree", {"S1.100": {key: value}})
                    run.write()
                    self.assertCannotJudge(run, "'{}' is {!r}, which is not a byte count".format(key, value))

    def test_zero_or_missing_calls_and_ops(self):
        for key, value in (("alloc_calls", 0), ("alloc_calls", -64), ("ops", 0), ("ops", None)):
            with self.subTest(key=key, value=value):
                run = Run(self)
                run.verify["baseline"] = verify_file("baseline", "Baseline", BASELINE_SOURCE, {"S4": {key: value}})
                run.write()
                self.assertCannotJudge(run, "'{}' is {!r}".format(key, value))

    def test_non_finite_numbers_in_a_file(self):
        for constant in ("NaN", "Infinity", "-Infinity"):
            with self.subTest(constant=constant):
                run = self.written()
                name = run.path("mixed-catalogue-baseline-first-p1-baseline.json")
                with open(name, encoding="utf-8") as fh:
                    text = fh.read()
                with open(name, "w", encoding="utf-8") as fh:
                    fh.write(text.replace('"median_ns": 10.0', '"median_ns": ' + constant, 1))
                self.assertCannotJudge(run, "is not a number (JSON has no NaN or Infinity)")

    def test_zero_or_null_timings(self):
        for value in (0, 0.0, -1.0, None, "10"):
            with self.subTest(value=value):
                run = self.written(passes=1)
                run.edit("mixed-reversed-candidate-first-p1-candidate.json",
                         lambda d: d["rows"][0].update(median_ns=value))
                self.assertCannotJudge(run, "'median_ns' is {!r}, which is not a time".format(value))
        for key, value in (("median_ns", None), ("median_ns", 0), ("ci_lower_ns", None), ("launch_medians_ns", [])):
            with self.subTest(key=key, value=value):
                run = Run(self)
                run.isolated = [iso_row("baseline", "S4", 10.0), iso_row("candidate", "S4", 10.0, **{key: value})]
                run.write()
                self.assertCannotJudge(run, "'{}' is {!r}".format(key, value))

    def test_a_repeated_key(self):
        run = self.written()
        with open(run.path("verify-baseline.json"), encoding="utf-8") as fh:
            text = fh.read()
        with open(run.path("verify-baseline.json"), "w", encoding="utf-8") as fh:
            fh.write(text.replace('"alloc_calls": 64', '"alloc_calls": 64, "alloc_calls": 1', 1))
        self.assertCannotJudge(run, "the key 'alloc_calls' appears twice")

    def test_a_file_that_is_not_json_or_not_a_result(self):
        run = self.written()
        with open(run.path("verify-candidate.json"), "w", encoding="utf-8") as fh:
            fh.write("{ not json")
        self.assertCannotJudge(run, "verify-candidate.json: not valid JSON")
        run = self.written()
        run.dump("verify-candidate.json", {"rows": None})
        self.assertCannotJudge(run, "not a result file of verify mode")

    def test_an_environment_that_this_script_did_not_write(self):
        for key, value in (("aa", "yes"), ("passes", -1), ("modes", {"verify": "done"}), ("framework", "net7.0")):
            with self.subTest(key=key):
                run = Run(self)
                run.env[key] = value
                run.write()
                self.assertCannotJudge(run, "environment.json: '{}' must be".format(key))

    def test_malformed_baseline_json_shapes(self):
        run = self.written()
        for config in ([], {}, cfg(catalogue=[]), cfg(allocation_increases=None), cfg(declared={"kind": "worst-case"}),
                       cfg(allocation_ceilings=["S4"]), cfg(catalogue={"S4": "sync"})):
            with self.subTest(config=config):
                with self.assertRaises(R.GateError):
                    R.analyse(run.dir, config)

    def test_baseline_json_files_that_do_not_load(self):
        tmp = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, tmp)
        path = os.path.join(tmp, "baseline.json")
        for text, message in (("", "not valid JSON"), ("[]", "must be a JSON object"),
                              ('{"release": "v1.6.0", "release": "v1.5.0"}', "appears twice"),
                              (json.dumps(cfg())[:-1] + ', "x": NaN}', "JSON has no NaN")):
            with self.subTest(text=text[:30]):
                with open(path, "w", encoding="utf-8") as fh:
                    fh.write(text)
                with self.assertRaises(R.GateError) as caught:
                    R.load_baseline(path)
                self.assertIn(message, str(caught.exception))

    def test_the_report_says_why_it_cannot_judge(self):
        run = self.written()
        os.remove(run.path("mixed-catalogue-baseline-first-p1-baseline.json"))
        summary = os.path.join(run.dir, "summary.md")
        with mock.patch.object(R, "load_baseline", return_value=cfg()):
            self.assertEqual(quiet(R.main, ["report", run.dir, "--summary", summary]), 1)
        with open(summary, encoding="utf-8") as fh:
            text = fh.read()
        self.assertIn("Blocking gates: **failed**", text)
        self.assertIn("The run cannot be judged: mixed-catalogue-baseline-first-p1-baseline.json is missing", text)

    # Review of 2a4e557 (Neon 2): the optional fields of environment.json and the noise floor.

    def report(self, run_dir, noise_json=None):
        """report through main(): (exit code, stdout, job summary)."""
        summary = os.path.join(run_dir, "summary.md")
        out = io.StringIO()
        with mock.patch.object(R, "load_baseline", return_value=cfg()), \
                mock.patch.object(R, "NOISE_JSON", noise_json or R.NOISE_JSON), \
                contextlib.redirect_stdout(out), contextlib.redirect_stderr(io.StringIO()):
            code = R.main(["report", run_dir, "--summary", summary])
        with open(summary, encoding="utf-8") as fh:
            return code, out.getvalue(), fh.read()

    def test_optional_fields_of_the_environment(self):
        for key, value in (("isolated_scenarios", 123), ("isolated_scenarios", "S4"), ("isolated_scenarios", ["S4", 5]),
                           ("candidate_head", 12345), ("candidate_head", ""), ("event", 5), ("isolated_error", ["x"]),
                           ("candidate_changes", "yes"), ("durations_s", []), ("github", "x")):
            with self.subTest(key=key, value=value):
                run = Run(self)
                run.env[key] = value
                run.write()
                self.assertCannotJudge(run, "environment.json: '{}' must be null or".format(key))
                code, out, summary = self.report(run.dir)
                self.assertEqual(code, 1)
                self.assertIn("::error title=Benchmark regression::environment.json: '{}' must be null".format(key), out)
                self.assertIn("The run cannot be judged: environment.json: '{}'".format(key), summary)
        for key in ("isolated_scenarios", "candidate_head", "event", "isolated_error", "candidate_changes",
                    "durations_s", "github"):
            with self.subTest(key=key, value=None):
                run = Run(self)
                run.env[key] = None
                self.assertEqual(analyse(self, run)["blocking"], [])

    def test_a_noise_floor_that_cannot_be_read(self):
        tmp = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, tmp)
        path = os.path.join(tmp, "noise-floor.json")
        run = self.written()
        for text, message in (("{ not json", "not valid JSON"), ("[]", "an object per framework"),
                              ('{"net9.0": 5}', "an object per framework"), ('{"net9.0": {"mixed": NaN}}', "NaN")):
            with self.subTest(text=text):
                with open(path, "w", encoding="utf-8") as fh:
                    fh.write(text)
                code, out, summary = self.report(run.dir, noise_json=path)
                self.assertEqual(code, 1)
                self.assertIn("::error title=Benchmark regression::", out)
                self.assertIn("noise-floor.json", out)
                self.assertIn("The run cannot be judged: ", summary)
                self.assertIn(message, summary)
                os.remove(os.path.join(run.dir, "summary.md"))  # report appends to the summary
        code, out, summary = self.report(run.dir)  # the committed floor
        self.assertEqual(code, 0, out)
        self.assertIn("The noise floor (results/noise-floor.json", summary)


class AllocationCeilingTests(unittest.TestCase):
    """Item 4 (Opus N1): a gain made during the cycle is kept; item 5 (Neon 4): the two measurements must agree."""

    CEILING = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 100, "issue": 200,
               "reason": "the closure is cached"}

    def run_at(self, candidate_bytes, baseline=None):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                              {"S4": {"alloc_bytes": 64 * candidate_bytes,
                                                      "alloc_bytes_again": 64 * candidate_bytes}})
        if baseline:
            run.verify["baseline"] = verify_file("baseline", "Baseline", BASELINE_SOURCE, {"S4": baseline})
        return run

    def test_back_to_the_release_after_a_recorded_gain_blocks(self):
        # PR A brought S4 from 160 to 100 B/op and recorded the ceiling; PR B goes back to 160, the v1.6.0 level,
        # which is not more than the release: without the ceiling it would pass.
        a = analyse(self, self.run_at(160), cfg(allocation_ceilings=[self.CEILING]))
        self.assertTrue(any(b.startswith("S4: allocates 160.000 B/op, above the 100 B/op that #200 reached") for b in
                            a["blocking"]), a["blocking"])
        self.assertIn("(ceiling 100, #200)", R.markdown(a))
        self.assertEqual(analyse(self, self.run_at(160))["blocking"], [])

    def test_at_or_below_the_ceiling_passes(self):
        for measured in (100, 90):
            with self.subTest(measured=measured):
                a = analyse(self, self.run_at(measured), cfg(allocation_ceilings=[self.CEILING]))
                self.assertEqual(a["blocking"], [])
                self.assertEqual(by_id(a)["S4"]["allocation"]["ceiling_b_op"], 100)

    def test_a_ceiling_for_the_other_framework_does_not_count(self):
        ceiling = dict(self.CEILING, framework="net8.0")
        self.assertEqual(analyse(self, self.run_at(160), cfg(allocation_ceilings=[ceiling]))["blocking"], [])

    def test_a_ceiling_that_locks_nothing_in_is_noted(self):
        a = analyse(self, self.run_at(160), cfg(allocation_ceilings=[dict(self.CEILING, bytes_per_op=170)]))
        self.assertEqual(a["blocking"], [])
        self.assertTrue(any("locks nothing in" in n for n in a["notes"]), a["notes"])

    def test_ceilings_are_checked_like_records(self):
        problems = R.validate_baseline
        self.assertEqual(problems(cfg(allocation_ceilings=[self.CEILING])), [])
        for bad in (dict(self.CEILING, scenario="S1.100"), dict(self.CEILING, against="v1.5.0"),
                    dict(self.CEILING, bytes_per_op=-1), dict(self.CEILING, bytes_per_op=float("inf")),
                    dict(self.CEILING, issue=True), {k: v for k, v in self.CEILING.items() if k != "issue"}):
            with self.subTest(bad=bad):
                self.assertTrue(problems(cfg(allocation_ceilings=[bad])))

    def test_the_baseline_measurements_must_agree(self):
        # Neon 4: the larger of a spiking baseline's two measurements would have raised what the candidate may allocate.
        a = analyse(self, self.run_at(200, baseline={"alloc_bytes": 64 * 160, "alloc_bytes_again": 64 * 240}))
        self.assertTrue(any("S4: the baseline's two allocation measurements differ (10240 and 15360 B in 64 calls)" in b
                            for b in a["blocking"]), a["blocking"])

    def test_the_candidate_measurements_must_agree(self):
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                              {"S1.100": {"alloc_bytes": 0, "alloc_bytes_again": 24}})
        a = analyse(self, run)
        self.assertTrue(any("S1.100: the candidate's two allocation measurements differ" in b for b in a["blocking"]))
        self.assertEqual(by_id(a)["S1.100"]["allocation"]["verdict"], "fail")

    def test_a_baseline_at_0_bytes_in_an_allocating_scenario_blocks(self):
        # Opus H: a PR that breaks the measurement so that it reads 0 B would make every allocation gate vacuous
        # (0 <= 0 in S4, A4, X1). The release's bytes never change, so 0 B there means the measurement or the
        # catalogue is wrong.
        zero = {sid: {"alloc_bytes": 0, "alloc_bytes_again": 0} for sid in OPS}
        run = Run(self)
        run.verify = {"baseline": verify_file("baseline", "Baseline", BASELINE_SOURCE, zero),
                      "candidate": verify_file("candidate", "Candidate", "working tree", zero)}
        a = analyse(self, run)
        for sid in ("S4", "A4", "X1"):
            self.assertIn(H_MESSAGE.format(sid), a["blocking"])
            self.assertEqual(by_id(a)[sid]["allocation"]["verdict"], "fail")
        self.assertEqual(len(a["blocking"]), 3, a["blocking"])  # S1.100 is marked: 0 B is what it should read
        # Only the baseline at 0 B: the candidate allocating more than it is not what blocks here.
        run = Run(self)
        run.verify["baseline"] = verify_file("baseline", "Baseline", BASELINE_SOURCE, {"S4": zero["S4"]})
        self.assertEqual([b for b in analyse(self, run)["blocking"] if b.startswith("S4")], [H_MESSAGE.format("S4")])


class PullRequestTests(unittest.TestCase):
    """Item 9 (Opus N6, Neon 8): a pull request is never an A/A run, and duplicate records are refused."""

    def test_a_pull_request_is_never_an_aa_run(self):
        a = analyse(self, Run(self, aa=True), event="pull_request")
        self.assertTrue(any("never an A/A run" in b for b in a["blocking"]), a["blocking"])
        run = Run(self, aa=True)
        run.env["event"] = "pull_request"
        self.assertTrue(any("never an A/A run" in b for b in analyse(self, run)["blocking"]))
        self.assertEqual(analyse(self, Run(self, aa=True), event="workflow_dispatch")["blocking"], [])

    def test_the_candidate_role_runs_the_working_tree(self):
        for variant, source in (("Baseline", BASELINE_SOURCE), ("Candidate", BASELINE_SOURCE)):
            with self.subTest(variant=variant, source=source):
                run = Run(self)
                for role in ("candidate",):
                    run.verify[role]["variant"], run.verify[role]["source"] = variant, source
                b = analyse(self, run, event="pull_request")["blocking"]
                self.assertTrue(any("the candidate role must run the Candidate variant" in x for x in b), b)

    def test_a_pull_request_runs_mixed_mode_with_the_full_settings(self):
        b = analyse(self, Run(self, passes=0), event="pull_request")["blocking"]
        self.assertTrue(any("must run mixed mode" in x for x in b), b)
        run = Run(self)
        run.env["quick"] = True
        self.assertTrue(any("not --quick" in x for x in analyse(self, run, event="pull_request")["blocking"]))
        self.assertEqual(analyse(self, Run(self, passes=0))["blocking"], [])

    def test_the_report_reads_the_event_of_the_job(self):
        run = Run(self, aa=True)
        run.write()
        with mock.patch.dict(os.environ, {"GITHUB_EVENT_NAME": "pull_request"}), \
                mock.patch.object(R, "load_baseline", return_value=cfg()):
            self.assertEqual(quiet(R.main, ["report", run.dir]), 1)
        with mock.patch.dict(os.environ, {"GITHUB_EVENT_NAME": "workflow_dispatch"}), \
                mock.patch.object(R, "load_baseline", return_value=cfg()):
            self.assertEqual(quiet(R.main, ["report", run.dir]), 0)

    def test_duplicate_records_are_refused(self):
        record = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 184, "reason": "why", "issue": 97}
        ceiling = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 100, "issue": 97}
        for entries in ({"allocation_increases": [record, dict(record, bytes_per_op=500)]},
                        {"allocation_increases": [record, dict(record, framework="net9.0", bytes_per_op=500)]},
                        {"allocation_ceilings": [ceiling], "allocation_increases": [record]},
                        {"allocation_ceilings": [ceiling, dict(ceiling, framework="net8.0")]}):
            with self.subTest(entries=entries):
                problems = R.validate_baseline(cfg(**entries))
                self.assertTrue(any("is already covered by" in p for p in problems), problems)
        both = [dict(record, framework="net8.0"), dict(record, framework="net9.0", bytes_per_op=200)]
        self.assertEqual(R.validate_baseline(cfg(allocation_increases=both)), [])

    def test_a_refused_file_allows_nothing(self):
        # With a duplicate, no record counts: the increase blocks on its own, besides the baseline.json problem.
        record = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 184, "reason": "why", "issue": 97}
        run = Run(self)
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree",
                                              {"S4": {"alloc_bytes": 64 * 184, "alloc_bytes_again": 64 * 184}})
        b = analyse(self, run, cfg(allocation_increases=[record, record]))["blocking"]
        self.assertTrue(any(x.startswith("S4: allocates 184.000 B/op") for x in b), b)


class IsolatedFailureTests(unittest.TestCase):
    """Item 13 (Opus N9): isolated mode feeds no blocking gate, so its failure is a warning; the rest still blocks."""

    def test_a_failed_isolated_mode_is_a_warning(self):
        run = Run(self)
        run.env["modes"] = {"verify": "done", "mixed": "done", "isolated": "failed"}
        run.env["isolated_error"] = "NOPE.Regression isolated: S4: run failed"
        a = analyse(self, run)
        self.assertEqual(a["blocking"], [])
        self.assertTrue(a["warnings"][0].startswith("isolated mode failed (NOPE.Regression isolated: S4: run failed)"))
        self.assertIn("- **warning:** isolated mode failed", R.markdown(a))
        run.write()
        with mock.patch.object(R, "load_baseline", return_value=cfg()):
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                self.assertEqual(R.main(["report", run.dir]), 0)
        self.assertIn("::warning title=Benchmark regression::isolated mode failed", out.getvalue())

    def test_the_other_gates_still_block_when_isolated_mode_failed(self):
        run = Run(self)
        run.env["modes"] = {"verify": "done", "mixed": "done", "isolated": "failed"}
        run.verify["candidate"] = verify_file("candidate", "Candidate", "working tree", {"S4": {"checksum": 1}})
        self.assertTrue(analyse(self, run)["blocking"])

    def fake_run(self, fail):
        """run() with the dotnet processes replaced: `fail` names the mode whose process fails."""
        fixture = Run(self, passes=1)
        fixture.write()
        out = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, out)

        def process(cmd, log, timeout=None, env=None):
            mode = cmd[2] if len(cmd) > 2 else "build"
            if mode == fail:
                raise R.GateError("dotnet NOPE.Regression.dll {} exited with 1:\nNOPE.Regression {}: it broke".format(
                    mode, mode))
            if mode in ("verify", "mixed"):
                target = cmd[cmd.index("--out") + 1]
                shutil.copy(os.path.join(fixture.dir, os.path.basename(target)), target)
            return 1.0

        args = argparse.Namespace(
            framework="net9.0", out=out, passes=1, aa=False, quick=False, no_build=True, skip_mixed=False,
            skip_isolated=False, scenarios=None)
        with mock.patch.object(R, "run_process", process), mock.patch.object(R, "load_baseline", return_value=cfg()):
            try:
                code = quiet(R.run, args)
            except R.GateError:
                code = "raised"
        with open(os.path.join(out, "environment.json"), encoding="utf-8") as fh:
            return code, json.load(fh)

    def test_run_goes_on_when_isolated_mode_fails(self):
        code, env = self.fake_run("isolated")
        self.assertEqual(code, 0)
        self.assertEqual(env["modes"], {"verify": "done", "mixed": "done", "isolated": "failed"})
        self.assertEqual(env["isolated_error"], "NOPE.Regression isolated: it broke")

    def test_run_fails_when_verify_or_mixed_fails(self):
        for mode in ("verify", "mixed"):
            with self.subTest(mode=mode):
                code, env = self.fake_run(mode)
                self.assertEqual(code, "raised")
                self.assertEqual(env["modes"][mode], "failed")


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

    def test_the_committed_floor_comes_from_the_committed_tables(self):
        tables = sorted(glob.glob(os.path.join(R.SUITE, "results", "*", "regression-*.json")))
        self.assertEqual(len(tables), 6)
        self.assertEqual(R.noise_floor([R.load(p) for p in tables]), R.load(R.NOISE_JSON))


WORST_CASE = {
    "kind": "worst-case",
    "scenario": "S4",
    "against": "v1.6.0",
    "issue": 97,
    "bound": 0.08,
    "work": "one extra type test on the failure path",
    "targets": ["S1.100"],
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
        return R.validate_baseline(cfg(**extra))

    # No test here validates the committed baseline.json (#182 item 3): whether it is valid depends on the release it
    # names (each `against`, each `since`, the marks against the records), and a release move changes that under an open
    # pull request. This file runs before the scope step on every pull request, so it reads only what a release move
    # cannot invalidate; the job checks the committed file when it measures (check-baseline, then report).
    # StaleBranchTests reproduces the case.

    def test_the_committed_catalogue_is_the_catalogue_source(self):
        # The C# sources add the scenarios; baseline.json lists what they must add (the report compares the two, as
        # the variants ran them). Here, without dotnet: the ids, each zero-allocation mark, and the #if around each
        # registration, which is the scenario's `defines` plus NOPE_SINCE_X_Y_Z for a `since`. Step 5 of a release
        # changes a mark and removes a `since` in both files in one commit, so a release move does not desynchronize them.
        source = catalogue_source(os.path.join(R.SUITE, "Catalogue"))
        self.assertEqual(catalogue_mismatches(source, R.load_baseline()["catalogue"]), [])

    def test_the_catalogue_source_reader(self):
        folder = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, folder)
        with open(os.path.join(folder, "A.cs"), "w", encoding="utf-8") as fh:
            fh.write('Add("S1", "a, \\"b\\"", Sync, true, Run);\n#if NOPE_SINCE_1_7_0\n'
                     '            Add("N1", "new", Sync, ZeroAllocation.On("net9.0"), Run);\n#endif\n'
                     '#if NOPE_UNITASK\nlist.Add(new ScenarioCase("A1", "x", Async, N, false, Run));\n#endif\n')
        source = catalogue_source(folder)
        self.assertEqual(source, [
            ("S1", {"zero_allocation": True, "symbols": [], "file": "A.cs"}),
            ("N1", {"zero_allocation": ["net9.0"], "symbols": ["NOPE_SINCE_1_7_0"], "file": "A.cs"}),
            ("A1", {"zero_allocation": False, "symbols": ["NOPE_UNITASK"], "file": "A.cs"})])
        expected = {"S1": {"zero_allocation": True}, "N1": {"zero_allocation": ["net9.0"], "since": "v1.7.0"},
                    "A1": {"zero_allocation": False, "defines": ["NOPE_UNITASK"]}}
        self.assertEqual(catalogue_mismatches(source, expected), [])
        # A `since` scenario listed elsewhere than it is registered: the report would see it only at step 5.
        moved = {sid: expected[sid] for sid in ("N1", "S1", "A1")}
        self.assertEqual(catalogue_mismatches(source, moved), [
            "A.cs: registers ['S1', 'N1', 'A1'] in this order, baseline.json lists them as ['N1', 'S1', 'A1']"])
        wrong = dict(expected, N1={"zero_allocation": True, "since": "v1.8.0"})
        self.assertEqual(catalogue_mismatches(source, wrong), [
            'N1: marked ["net9.0"] in the sources, true in baseline.json',
            "N1: inside #if ['NOPE_SINCE_1_7_0'] in the sources, but baseline.json says ['NOPE_SINCE_1_8_0']"])
        for text in ('Add("S1", "a", Sync, IsZero(), Run);\n', '#if A && B\nAdd("S1", "a", Sync, true, Run);\n#endif\n',
                     '#if A\n#else\n#endif\n', '#endif\n', '#if A\n',
                     'Add("S1", "a", Sync, ZeroAllocation.On(Net9), Run);\n',
                     'Add("S1", "a", Sync, ZeroAllocation.On("net9.0", Net8), Run);\n'):
            with self.subTest(text=text):
                with open(os.path.join(folder, "A.cs"), "w", encoding="utf-8") as fh:
                    fh.write(text)
                with self.assertRaises(AssertionError):
                    catalogue_source(folder)

    def test_the_fixture_is_valid(self):
        self.assertEqual(self.problems(declared=[WORST_CASE, TRADE]), [])

    def test_the_pin_and_the_catalogue_are_checked(self):
        self.assertTrue(any("'commit'" in p for p in self.problems(commit="55ad50b")))
        self.assertTrue(any("'commit' is missing" in p for p in R.validate_baseline(
            {k: v for k, v in cfg().items() if k != "commit"})))
        self.assertTrue(any("'catalogue' is empty" in p for p in self.problems(catalogue={})))
        bad = expected_catalogue()
        bad["S4"] = {"kind": "slow", "ops": 0, "zero_allocation": "no", "defines": ["nope unitask"], "note": 1}
        found = self.problems(catalogue=bad)
        for key in ("'kind'", "'ops'", "'zero_allocation'", "'defines'", "unknown keys note"):
            self.assertTrue(any(key in p for p in found), (key, found))

    def test_a_worst_case_bound_is_capped(self):
        e = dict(WORST_CASE, bound=0.2)
        self.assertTrue(any("'bound'" in p for p in self.problems(declared=[e])))
        e = dict(WORST_CASE, player_bound=0.12)
        self.assertTrue(any("player_bound" in p for p in self.problems(declared=[e])))
        e = dict(WORST_CASE, bound=float("nan"))
        self.assertTrue(any("'bound'" in p for p in self.problems(declared=[e])))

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

    def test_declarations_are_against_the_release_and_unique(self):
        e = dict(WORST_CASE, against="v1.5.0")
        self.assertTrue(any("'against'" in p for p in self.problems(declared=[e])))
        self.assertTrue(any("a second worst-case entry for S4" in p for p in self.problems(declared=[WORST_CASE] * 2)))

    def test_unknown_kinds_and_keys_are_problems(self):
        self.assertTrue(self.problems(declared=[dict(WORST_CASE, kind="speedup")]))
        self.assertTrue(self.problems(declared=[dict(WORST_CASE, note="x")]))
        self.assertTrue(R.validate_baseline(dict(cfg(), extra=1)))
        self.assertTrue(R.validate_baseline(dict(cfg(), release="latest")))

    def test_allocation_records(self):
        good = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 184, "reason": "why", "issue": 97}
        self.assertEqual(self.problems(allocation_increases=[good]), [])
        for bad in (dict(good, scenario="S1.100"), dict(good, scenario="nope"), dict(good, against="v1.5.0"),
                    dict(good, reason=" "), dict(good, issue="#97"), dict(good, issue=True), dict(good, framework="net7.0"),
                    dict(good, bytes_per_op=-1), dict(good, bytes_per_op=float("inf")), dict(good, bytes_per_op=True),
                    {k: v for k, v in good.items() if k != "reason"}):
            with self.subTest(bad=bad):
                self.assertTrue(self.problems(allocation_increases=[bad]))

    def test_a_malformed_file_blocks_the_report_without_crashing_it(self):
        a = analyse(self, Run(self), cfg(declared=[{"kind": "worst-case", "scenario": "S4"}]))
        self.assertTrue(any(b.startswith("baseline.json: ") for b in a["blocking"]))
        self.assertEqual(a["declared"], [])

    def test_declarations_are_evaluated(self):
        run = Run(self)
        run.time("S4", "candidate", 10.5)
        run.time("S1.100", "candidate", 9.0)
        a = analyse(self, run, cfg(declared=[WORST_CASE, TRADE]))
        self.assertEqual(a["blocking"], [])
        worst, trade = a["declared"]
        checks = {c[0]: c for c in worst["checks"]}
        self.assertTrue(checks["mixed"][2])  # 1.05 <= 1.08
        self.assertTrue(checks["mixed target S1.100"][2])  # 10% faster, the worst case loses 5%
        self.assertIn("pending", checks["mono"][1])
        self.assertTrue(all(c[2] for c in trade["checks"] if c[0] in ("mono", "il2cpp-release")))
        self.assertIn("Declared trades", R.markdown(a))


class DeclaredTests(unittest.TestCase):
    """Item 10 (Neon 6)."""

    @staticmethod
    def scenarios(worst, target, mode="mixed", target_id="S1.100", worst_id="S4"):
        key = "statistic" if mode == "mixed" else "ratio"
        return {worst_id: {mode: {key: worst}}, target_id: {mode: {key: target}}}

    def checks(self, worst, target, **kwargs):
        e = dict(WORST_CASE, targets=[kwargs.get("target_id", "S1.100")], scenario=kwargs.get("worst_id", "S4"))
        return {c[0]: c[2] for c in R.evaluate_declared(e, self.scenarios(worst, target, **kwargs))["checks"]}

    def test_a_slower_target_fails_even_when_the_worst_case_is_faster(self):
        self.assertFalse(self.checks(0.95, 1.02)["mixed target S1.100"])  # was -0.02 > -0.05: passed
        self.assertFalse(self.checks(0.95, 1.00)["mixed target S1.100"])
        self.assertTrue(self.checks(0.95, 0.99)["mixed target S1.100"])
        self.assertTrue(self.checks(1.04, 0.95)["mixed target S1.100"])
        self.assertFalse(self.checks(1.06, 0.95)["mixed target S1.100"])  # faster by 5%, loses 6%

    def test_many_call_site_scenarios_are_judged_in_mixed_mode_only(self):
        checks = self.checks(1.30, 1.30, mode="isolated", worst_id="M2.class")
        self.assertIsNone(checks["isolated"])
        checks = self.checks(1.0, 1.30, mode="isolated", target_id="M1.int")
        self.assertIsNone(checks["isolated target M1.int"])
        self.assertFalse(self.checks(1.0, 1.30, target_id="M1.int")["mixed target M1.int"])


class FetchBaselineTests(unittest.TestCase):
    """Item 11 (Opus N7): the baseline is pinned by tag and commit."""

    def setUp(self):
        self.repo = tempfile.mkdtemp(prefix="regression-test-repo-")
        self.addCleanup(shutil.rmtree, self.repo)
        self.out = os.path.join(self.repo, "out")

        def g(*args):
            return subprocess.run(["git", "-C", self.repo, "-c", "user.name=t", "-c", "user.email=t@example.invalid"]
                                  + list(args), check=True, capture_output=True, text=True).stdout.strip()
        self.g = g
        g("init", "-q")
        os.makedirs(os.path.join(self.repo, R.RUNTIME_PATH, "Core"))
        with open(os.path.join(self.repo, R.RUNTIME_PATH, "Core", "Result.cs"), "w", encoding="utf-8") as fh:
            fh.write("namespace N { }\n")
        g("add", ".")
        g("commit", "-q", "-m", "release")
        self.released = g("rev-parse", "HEAD")
        g("tag", "v1.6.0")
        g("commit", "-q", "--allow-empty", "-m", "later")
        self.later = g("rev-parse", "HEAD")

    def fetch(self, commit):
        return quiet(R.fetch_baseline, None, self.repo, self.out, cfg(commit=commit))

    def test_the_tag_at_the_pinned_commit_is_extracted(self):
        self.assertEqual(self.fetch(self.released), 0)
        with open(os.path.join(self.out, "SOURCE"), encoding="utf-8") as fh:
            self.assertEqual(fh.read(), "v1.6.0 ({})\n".format(self.released[:12]))
        self.assertTrue(os.path.exists(os.path.join(self.out, R.RUNTIME_PATH, "Core", "Result.cs")))

    def test_a_tag_that_resolves_elsewhere_is_refused(self):
        self.g("tag", "-f", "v1.6.0", self.later)
        with self.assertRaises(R.GateError) as caught:
            self.fetch(self.released)
        self.assertIn("the tag v1.6.0 resolves to {}, but baseline.json pins {}".format(self.later, self.released),
                      str(caught.exception))
        self.assertFalse(os.path.exists(self.out))

    def test_a_malformed_pin_or_a_missing_tag_is_refused(self):
        for commit in ("55ad50b", None, self.released.upper()):
            with self.subTest(commit=commit):
                with self.assertRaises(R.GateError):
                    self.fetch(commit)
        self.g("tag", "-d", "v1.6.0")
        with self.assertRaises(R.GateError) as caught:  # no origin to fetch it from
            self.fetch(self.released)
        self.assertIn("cannot fetch the tag v1.6.0", str(caught.exception))

    def test_the_committed_pin_is_the_release_tag(self):
        cfg_ = R.load_baseline()
        commit = R.tag_commit(cfg_["release"], R.REPO)
        if commit is None:
            self.skipTest("this checkout has no tag {} (CI fetches it in fetch-baseline)".format(cfg_["release"]))
        self.assertEqual(commit, cfg_["commit"])


class ReadmeTests(unittest.TestCase):
    def test_the_examples_of_the_readme_are_valid(self):
        with open(os.path.join(R.SUITE, "README.md"), encoding="utf-8") as fh:
            text = fh.read()
        blocks = [b.split("```", 1)[0] for b in text.split("```json\n")[1:]]
        examples = [json.loads(part) for b in blocks for part in b.strip().split("\n\n")]
        records = [e for e in examples if "bytes_per_op" in e and "reason" in e]
        ceilings = [e for e in examples if "bytes_per_op" in e and "reason" not in e]
        self.assertEqual((len(records), len(ceilings)), (2, 1))
        declared = [e for e in examples if "kind" in e and "against" in e]
        self.assertTrue(records and ceilings and len(declared) == 2 and any("release" in e for e in examples))
        catalogue = expected_catalogue()
        for sid in ("S5", "S6.params", "S6.tuple", "A1", "A2", "A3"):
            catalogue[sid] = {"kind": "sync", "ops": 1000, "zero_allocation": False}
        self.assertEqual(R.validate_baseline(cfg(catalogue=catalogue, allocation_increases=records,
                                                 allocation_ceilings=ceilings, declared=declared)), [])
        # The file's own example, with a mark on one framework and a scenario for new API (#182).
        full = [e for e in examples if "release" in e]
        self.assertEqual(len(full), 1)
        self.assertEqual(R.validate_baseline(full[0]), [])
        marks = [e["zero_allocation"] for e in full[0]["catalogue"].values()]
        self.assertIn(["net9.0"], marks)
        self.assertTrue(any("since" in e for e in full[0]["catalogue"].values()))


class ScopeTests(unittest.TestCase):
    def test_what_is_measured(self):
        for path in ("Packages/Unity-NOPE/Runtime/Core/Result/Result.cs", "dotnet/benchmarks/Regression/baseline.json",
                     ".github/workflows/benchmark-regression.yml", "Assets/Tests/TestKit/AllocAssert.cs",
                     "dotnet/Directory.Packages.props", "dotnet/global.json",
                     # what MSBuild, NuGet and the SDK read above the suite (Opus N4, Neon 7)
                     "Directory.Build.props", "Directory.Build.targets", "dotnet/Directory.Build.targets",
                     "dotnet/benchmarks/Directory.Build.props", "dotnet/benchmarks/Directory.Build.targets",
                     "dotnet/Directory.Build.rsp", "global.json", "NuGet.Config", "dotnet/nuget.config",
                     "dotnet/NuGet.config", ".editorconfig", "dotnet/.editorconfig", "dotnet/x.globalconfig",
                     "dotnet/benchmarks/Regression/Variants/Variant.targets",
                     "dotnet/benchmarks/Regression/Host/packages.lock.json"):
            self.assertTrue(R.needs_run([path]), path)
        for path in ("README.md", "docs/design/07-benchmark-methodology.md", "Assets/Tests/Suite/ResultTests.cs",
                     "dotnet/benchmarks/NOPE.Benchmarks/Program.cs", ".github/workflows/dotnet-ci.yml",
                     "Packages/Unity-NOPE/package.json", "dotnet/tests/Directory.Build.props",
                     "dotnet/benchmarks/NOPE.Benchmarks/Directory.Build.props", "Assets/.editorconfig",
                     "dotnet/build/BannedSymbols.txt"):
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

    def test_a_missing_scope_output_measures(self):
        # Opus N3: with `== 'true'`, a scope step that wrote no output skipped every measured step, and the job passed.
        conditions = re.findall(r"steps\.scope\.outputs\.run [!=]= '\w+'", self.text)
        self.assertNotIn("steps.scope.outputs.run == 'true'", conditions)
        self.assertNotIn("steps.scope.outputs.run != 'true'", conditions)
        self.assertEqual(conditions.count("steps.scope.outputs.run == 'false'"), 1)  # "Not measured" only
        self.assertGreaterEqual(conditions.count("steps.scope.outputs.run != 'false'"), 5)

    def test_the_committed_baseline_is_checked_only_when_the_job_measures(self):
        # #182 item 3: the self-test step runs before scope on every pull request and reads nothing a release move can
        # invalidate; check-baseline, after scope and only when the job measures, judges the committed file.
        steps = self.text.split("\n    steps:\n", 1)[1].split("\n      - ")
        names = [next((line.split("name: ", 1)[1] for line in step.splitlines() if "name: " in line), "") for step in steps]
        selftest = names.index("Self-tests of the suite's script")
        scope = names.index("What the change touches")
        check = names.index("baseline.json is well formed")
        self.assertLess(selftest, scope)
        self.assertLess(scope, check)
        self.assertNotIn("check-baseline", steps[selftest])
        self.assertIn("if: steps.scope.outputs.run != 'false'", steps[check])
        self.assertIn("regression.py check-baseline", steps[check])

    def test_an_unfinished_run_fails_the_report_cleanly(self):
        empty = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, empty)
        self.assertEqual(quiet(R.main, ["report", empty]), 1)


def marked(mark, sid="S4"):
    """cfg() and both variants' rows with sid's zero-allocation mark set to mark."""
    catalogue = expected_catalogue()
    catalogue[sid]["zero_allocation"] = mark
    return catalogue


class PerFrameworkMarkTests(unittest.TestCase):
    """#182 item 1 (Opus N1): zero_allocation is true, false or the frameworks where it holds; H and the zero-allocation
    gate are judged on the run's framework."""

    def run_on(self, framework, mark, base_bytes, cand_bytes, sid="S4"):
        run = Run(self)
        run.env["framework"] = framework
        run.verify = {
            "baseline": verify_file("baseline", "Baseline", BASELINE_SOURCE, {sid: {
                "zero_allocation": mark, "alloc_bytes": base_bytes, "alloc_bytes_again": base_bytes}}),
            "candidate": verify_file("candidate", "Candidate", "working tree", {sid: {
                "zero_allocation": mark, "alloc_bytes": cand_bytes, "alloc_bytes_again": cand_bytes}})}
        return analyse(self, run, cfg(catalogue=marked(mark, sid)))

    def test_the_marks_baseline_json_reads(self):
        for mark in (True, False, ["net8.0"], ["net9.0"]):
            with self.subTest(mark=mark):
                self.assertEqual(R.validate_baseline(cfg(catalogue=marked(mark))), [])
        for mark in ([], ["net8.0", "net9.0"], ["net9.0", "net8.0"], ["net9.0", "net9.0"], ["net7.0"], "net9.0", None,
                     1, [1], [["net9.0"]], {"net9.0": True}):
            with self.subTest(mark=mark):
                found = R.validate_baseline(cfg(catalogue=marked(mark)))
                self.assertTrue(any("catalogue.S4: 'zero_allocation' must be true, false, or the frameworks" in p
                                    for p in found), found)

    def test_a_scenario_at_0_bytes_on_one_framework_only_has_a_valid_state(self):
        # The split of the issue: 0 B on net9.0 (a box on the stack), 160 B/op on net8.0, in the release and the PR.
        alloc = 64 * 160
        split = {"net8.0": alloc, "net9.0": 0}
        for mark, verdicts in ((["net9.0"], {"net8.0": [], "net9.0": []}),
                               (True, {"net8.0": ["S4: zero-allocation scenario allocates 160.000 B/op"],
                                       "net9.0": []}),
                               (False, {"net8.0": [], "net9.0": ["S4: not marked zero-allocation on net9.0"]})):
            for framework, wanted in verdicts.items():
                with self.subTest(mark=mark, framework=framework):
                    a = self.run_on(framework, mark, split[framework], split[framework])
                    found = [b for b in a["blocking"] if b.startswith("S4")]
                    self.assertEqual(len(found), len(wanted), found)
                    for text in wanted:
                        self.assertTrue(any(b.startswith(text) for b in found), found)

    def test_a_marked_framework_blocks_any_byte_and_the_other_one_does_not(self):
        a = self.run_on("net8.0", ["net8.0"], 64 * 160, 64 * 160)
        self.assertEqual(a["blocking"], ["S4: zero-allocation scenario allocates 160.000 B/op (10240 B in 64 calls) on "
                                         "net8.0 (zero_allocation: [\"net8.0\"])"])
        self.assertTrue(by_id(a)["S4"]["zero_allocation"])
        a = self.run_on("net8.0", ["net8.0"], 64 * 160, 0)  # the release allocates there: the mark is wrong
        self.assertEqual(a["blocking"], ["S4: marked zero-allocation on net8.0 (zero_allocation: [\"net8.0\"]), but the "
                                         "baseline allocates 160.000 B/op: the catalogue is wrong on net8.0"])
        a = self.run_on("net9.0", ["net8.0"], 64 * 160, 64 * 160)
        self.assertEqual(a["blocking"], [])
        s4 = by_id(a)["S4"]
        self.assertFalse(s4["zero_allocation"])
        self.assertEqual(s4["zero_allocation_mark"], ["net8.0"])
        self.assertIn("| — (net8.0 only) |", R.markdown(a))
        self.assertIn("| yes (net8.0 only) |", R.markdown(self.run_on("net8.0", ["net8.0"], 0, 0)))
        # An increase on the framework that is not marked is judged as usual.
        a = self.run_on("net9.0", ["net8.0"], 64 * 160, 64 * 170)
        self.assertTrue(any(b.startswith("S4: allocates 170.000 B/op, 10.000 more than v1.6.0") for b in a["blocking"]))

    def test_the_variants_must_run_the_mark_of_baseline_json(self):
        run = Run(self)
        for role in R.ROLES:
            run.verify[role]["rows"][1]["zero_allocation"] = ["net9.0"]
        b = analyse(self, run)["blocking"]
        self.assertTrue(any("S4: 'zero_allocation' is [\"net9.0\"] in the baseline variant, but baseline.json's catalogue "
                            "says false" in x for x in b), b)
        run.verify["candidate"]["rows"][1]["zero_allocation"] = "net9.0"
        with self.assertRaises(R.GateError):
            analyse(self, run)

    def test_a_record_or_ceiling_on_a_marked_framework_is_refused(self):
        record = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 200, "reason": "r", "issue": 9}
        ceiling = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 100, "issue": 9}
        net8 = marked(["net8.0"])
        self.assertEqual(R.validate_baseline(cfg(catalogue=net8, allocation_increases=[dict(record, framework="net9.0")],
                                                 allocation_ceilings=[])), [])
        self.assertEqual(R.validate_baseline(cfg(catalogue=net8, allocation_ceilings=[dict(ceiling, framework="net9.0")])),
                         [])
        for entries, text in (({"allocation_increases": [record]}, "nothing lets it allocate"),
                              ({"allocation_increases": [dict(record, framework="net8.0")]}, "nothing lets it allocate"),
                              ({"allocation_ceilings": [ceiling]}, "it may allocate nothing already")):
            with self.subTest(entries=entries):
                found = R.validate_baseline(cfg(catalogue=net8, **entries))
                self.assertTrue(any("S4 is a zero-allocation scenario on net8.0; " + text in p for p in found), found)


class DynamicPgoTests(unittest.TestCase):
    """#182: verify measures with dynamic PGO off, so that a scenario's exact bytes do not depend on which scenarios ran
    before it in the process (X1 read 568 B/op after S5 and 400 without it on net9.0 with PGO on, 568 either way with it
    off); the timing modes run the default configuration."""

    def test_run_sets_it_for_verify_only(self):
        catalogue = expected_catalogue()
        catalogue["S4"]["since"] = "v1.7.0"
        out = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, out)
        seen = []

        def process(cmd, log, timeout=None, env=None):
            seen.append((cmd[2], {k: v for k, v in (env or {}).items() if k in R.PGO_VARIABLES}, env is not None))
            return 0.0

        args = argparse.Namespace(framework="net9.0", out=out, passes=1, aa=False, quick=False, no_build=True,
                                  skip_mixed=False, skip_isolated=False, scenarios=None)
        # Whatever the caller's shell says, verify gets DOTNET_TieredPGO=0 and the timing modes get no setting at all.
        with mock.patch.object(R, "run_process", process), \
                mock.patch.object(R, "load_baseline", return_value=cfg(catalogue=catalogue)), \
                mock.patch.dict(os.environ, {"DOTNET_TieredPGO": "1", "COMPlus_TieredPGO": "0"}):
            quiet(R.run, args)
        self.assertEqual(sorted({m for m, _, _ in seen}), ["isolated", "mixed", "verify"])
        for mode, pgo, has_env in seen:
            with self.subTest(mode=mode):
                self.assertTrue(has_env)
                self.assertEqual(pgo, {"DOTNET_TieredPGO": "0"} if mode == "verify" else {})
        self.assertEqual(len([m for m, _, _ in seen if m == "verify"]), 3)  # both roles, and the since process

    def test_the_report_requires_it(self):
        run = Run(self)
        run.verify["candidate"]["runtime"] = RUNTIME
        b = analyse(self, run)["blocking"]
        self.assertIn("the candidate role's verify process ran with tiered_pgo \"default\": verify measures with "
                      "DOTNET_TieredPGO=0, so that a scenario's bytes do not depend on which scenarios ran before it in "
                      "the process (README, \"Modes\"); run the suite with this script's run command", b)
        self.assertFalse(any("baseline role's verify" in x for x in b))
        run = Run(self)
        run.write()
        name = R.mixed_name(2, "reversed", "candidate-first", "baseline")
        run.edit(name, lambda m: m["runtime"].update(tiered_pgo="0"))
        self.assertIn(name + " ran with a dynamic-PGO setting: the timing modes run the default configuration (README, "
                      "\"Modes\")", R.analyse(run.dir, cfg())["blocking"])
        # The since process runs as the candidate's shared one does.
        run, config = since_run(self)
        run.write()
        run.edit(R.VERIFY_SINCE, lambda d: d.update(runtime=RUNTIME))
        with self.assertRaises(R.GateError) as caught:
            R.analyse(run.dir, config)
        self.assertIn("verify-candidate-since.json: 'runtime' is", str(caught.exception))

    def test_the_table_names_the_setting_of_its_times_and_of_its_bytes(self):
        # #186 (Neon, the delta review of #183): environment.runtime.tiered_pgo said "0", verify's, for times measured
        # with the default.
        for passes, isolated, timed in ((3, None, "default"), (0, [iso_row("baseline", "S4", 10.0),
                                                                   iso_row("candidate", "S4", 10.0)], "default"),
                                        (0, None, None)):
            with self.subTest(passes=passes, isolated=bool(isolated)):
                run = Run(self, passes=passes)
                run.isolated = isolated
                e = analyse(self, run)["environment"]
                self.assertEqual((e["runtime"]["tiered_pgo"], e["verify_tiered_pgo"]), (timed, "0"))
                self.assertEqual(e["runtime"]["description"], ".NET 9.0.0")


def since_run(test, kind="sync", zero=True, nbytes=0, aa=False, framework="net9.0", baseline_runs_it=False):
    """A run whose catalogue has N1, a scenario of API that arrives with v1.7.0 (`since`), after S1.100."""
    catalogue = {}
    for sid, e in expected_catalogue().items():
        catalogue[sid] = e
        if sid == "S1.100":
            catalogue["N1"] = {"kind": kind, "ops": 1000, "zero_allocation": zero, "since": "v1.7.0"}
    run = Run(test, aa=aa)
    run.env["framework"] = framework
    row = {"id": "N1", "name": "N1 scenario", "kind": kind, "ops": 1000, "zero_allocation": zero, "checksum": 4242,
           "checksum_stable": True, "alloc_bytes": nbytes, "alloc_bytes_again": nbytes, "alloc_calls": 64}
    for role in R.ROLES:
        if role == "candidate" and not aa or baseline_runs_it:
            run.verify[role]["rows"].insert(1, dict(row))
    run.env["since_scenarios"] = [] if aa else ["N1"]
    return run, cfg(catalogue=catalogue)


class SinceTests(unittest.TestCase):
    """#182 item 2 (Opus N2): a scenario of API newer than the release (`since`) runs in the candidate only."""

    def test_since_is_a_later_release(self):
        catalogue = expected_catalogue()
        catalogue["S4"]["since"] = "v1.7.0"
        self.assertEqual(R.validate_baseline(cfg(catalogue=catalogue)), [])
        for since, text in (("1.7.0", "'since' must be the release tag"), ("v1.7", "'since' must be the release tag"),
                            ("v1.7.0\n", "'since' must be the release tag"), (170, "'since' must be the release tag"),
                            ("v1.6.0", "'since' is v1.6.0, but the baseline is v1.6.0 already: remove 'since' and the "
                                       "scenario's #if NOPE_SINCE_1_6_0"),
                            ("v1.5.9", "'since' is v1.5.9, but the baseline is v1.6.0 already")):
            with self.subTest(since=since):
                catalogue["S4"]["since"] = since
                found = R.validate_baseline(cfg(catalogue=catalogue))
                self.assertTrue(any(text in p for p in found), found)
        catalogue["S4"]["since"] = "v1.7.0"
        catalogue["S4"]["defines"] = ["NOPE_SINCE_1_7_0"]
        self.assertTrue(any("comes from 'since'" in p for p in R.validate_baseline(cfg(catalogue=catalogue))))

    def test_what_cannot_be_compared_with_the_release_is_refused(self):
        catalogue = expected_catalogue()
        catalogue["S4"]["since"] = "v1.7.0"
        record = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 200, "reason": "r", "issue": 9}
        ceiling = {"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 200, "issue": 9}
        self.assertEqual(R.validate_baseline(cfg(catalogue=catalogue, allocation_ceilings=[ceiling])), [])
        self.assertTrue(any("an increase compares with the release" in p
                            for p in R.validate_baseline(cfg(catalogue=catalogue, allocation_increases=[record]))))
        catalogue["A4"] = dict(catalogue["A4"], since="v1.7.0")
        for declared in (dict(WORST_CASE), dict(WORST_CASE, scenario="S1.100", targets=["A4"])):
            with self.subTest(declared=declared):
                found = R.validate_baseline(cfg(catalogue=catalogue, declared=[declared]))
                self.assertTrue(any("nothing to compare its time with" in p for p in found), found)

    def test_the_symbols_the_candidate_defines(self):
        catalogue = expected_catalogue()
        catalogue["S4"]["since"] = "v1.10.0"
        catalogue["A4"]["since"] = "v1.7.0"
        catalogue["X1"]["since"] = "v1.7.0"
        self.assertEqual(R.since_symbols(cfg(catalogue=catalogue)), ["NOPE_SINCE_1_7_0", "NOPE_SINCE_1_10_0"])
        self.assertEqual(R.since_symbols(cfg()), [])
        # run reads the file before anything validates it: what is not a tag is a GateError, not a traceback.
        for since in ([], {}, ["v1.7.0"], None, 170, "1.7.0", "v1.7"):
            with self.subTest(since=since):
                catalogue["S4"]["since"] = since
                with self.assertRaises(R.GateError) as caught:
                    R.since_symbols(cfg(catalogue=catalogue))
                self.assertIn("catalogue.S4: 'since' must be the release tag that brings the scenario's API, such as "
                              "v1.7.0, not " + json.dumps(since), str(caught.exception))

    def test_the_candidate_runs_it_alone_and_the_report_says_so(self):
        run, config = since_run(self)
        a = analyse(self, run, config)
        self.assertEqual(a["blocking"], [])
        n1 = by_id(a)["N1"]
        self.assertEqual((n1["ran_in"], n1["since"], n1["allocation"]["verdict"]), (["candidate"], "v1.7.0", "ok"))
        self.assertEqual(n1["checksum"], {"baseline": None, "candidate": 4242, "ok": True})
        self.assertNotIn("mixed", n1)
        self.assertEqual(by_id(a)["S4"]["ran_in"], ["baseline", "candidate"])
        text = R.markdown(a)
        self.assertIn("Ran in the candidate only, since v1.6.0 lacks their API (baseline.json `since`; judged on their "
                      "own checksum, zero-allocation mark and ceiling, in a verify process of their own and timed in no "
                      "mode, so that every other scenario follows the same scenarios in both roles): N1 (API of "
                      "v1.7.0).", text)
        self.assertIn("| N1 | N1 scenario | ok 4242 | yes | — (not in it) | 0 | ok |", text)

    def test_the_baseline_must_not_run_it_and_the_candidate_must(self):
        run, config = since_run(self, baseline_runs_it=True)
        b = analyse(self, run, config)["blocking"]
        self.assertTrue(any(x.startswith("the baseline variant ran N1, which baseline.json says arrives with a later "
                                         "release") for x in b), b)
        run, config = since_run(self)
        run.verify["candidate"]["rows"] = [r for r in run.verify["candidate"]["rows"] if r["id"] != "N1"]
        run.env["since_scenarios"] = []
        b = analyse(self, run, config)["blocking"]
        self.assertTrue(any("the candidate variant lacks N1" in x and "they need NOPE_SINCE_1_7_0, which `regression.py "
                            "run` defines for the Candidate variant" in x for x in b), b)
        # Order: the baseline's catalogue is baseline.json's without N1.
        run, config = since_run(self)
        rows = run.verify["baseline"]["rows"]
        rows[0], rows[1] = rows[1], rows[0]
        self.assertTrue(any("the baseline variant's catalogue order differs" in x
                            for x in analyse(self, run, config)["blocking"]))

    def test_its_checksum_and_allocation_are_judged_in_the_candidate(self):
        run, config = since_run(self)
        run.verify["candidate"]["rows"][1]["checksum_stable"] = False
        self.assertTrue(any(x.startswith("N1: checksum mismatch (candidate only 4242")
                            for x in analyse(self, run, config)["blocking"]))
        run, config = since_run(self)
        run.verify["candidate"]["rows"][1]["alloc_bytes"] = 64
        self.assertTrue(any(x.startswith("N1: the candidate's two allocation measurements differ")
                            for x in analyse(self, run, config)["blocking"]))
        run, config = since_run(self, nbytes=64 * 1000 * 24)
        self.assertIn("N1: zero-allocation scenario allocates 24.000 B/op (1536000 B in 64 calls)",
                      analyse(self, run, config)["blocking"])

    def test_an_allocating_one_needs_a_ceiling(self):
        # Nothing compares it with a release until the release has its API: without a ceiling, a later pull request
        # could raise its bytes unnoticed.
        run, config = since_run(self, zero=False, nbytes=64 * 1000 * 24)
        b = analyse(self, run, config)["blocking"]
        self.assertTrue(any(x.startswith("N1: runs in the candidate only (its API arrives with v1.7.0; v1.6.0 lacks it) "
                                         "and allocates 24.000 B/op on net9.0 with no ceiling") for x in b), b)
        ceiling = {"scenario": "N1", "against": "v1.6.0", "bytes_per_op": 24, "issue": 101}
        config["allocation_ceilings"] = [ceiling]
        a = analyse(self, run, config)
        self.assertEqual(a["blocking"], [])
        self.assertFalse(any("locks nothing in" in n for n in a["notes"]))
        config["allocation_ceilings"] = [dict(ceiling, bytes_per_op=20)]
        self.assertTrue(any(x.startswith("N1: allocates 24.000 B/op, above the 20 B/op that #101 recorded")
                            for x in analyse(self, run, config)["blocking"]))
        # An exception path gets no ceiling (its bytes move with servicing updates): reported, not gated.
        run, config = since_run(self, kind="exceptional", zero=False, nbytes=64 * 1000 * 500)
        a = analyse(self, run, config)
        self.assertEqual(a["blocking"], [])
        self.assertTrue(any(n.startswith("N1: an exception path that runs in the candidate only") for n in a["notes"]))

    def test_an_aa_run_runs_it_in_neither_role(self):
        run, config = since_run(self, aa=True)
        a = analyse(self, run, config)
        self.assertEqual(a["blocking"], [])
        self.assertNotIn("N1", by_id(a))
        self.assertIn("N1: not run; it needs API that arrives with v1.7.0 (`since`), and both roles ran v1.6.0",
                      a["notes"])

    def test_run_defines_the_symbols_for_the_candidate(self):
        catalogue = expected_catalogue()
        catalogue["S4"]["since"] = "v1.7.0"
        out = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, out)
        commands = []

        def process(cmd, log, timeout=None, env=None):
            commands.append(cmd)
            raise R.GateError("stop after the build")

        args = argparse.Namespace(framework="net9.0", out=out, passes=1, aa=False, quick=False, no_build=False,
                                  skip_mixed=False, skip_isolated=False, scenarios=None)
        for config, wanted in ((cfg(catalogue=catalogue), ["-p:NopeSinceDefines=NOPE_SINCE_1_7_0"]), (cfg(), [])):
            with self.subTest(wanted=wanted):
                commands.clear()
                with mock.patch.object(R, "run_process", process), \
                        mock.patch.object(R, "load_baseline", return_value=config):
                    with self.assertRaises(R.GateError):
                        quiet(R.run, args)
                self.assertEqual(commands[0][:3], ["dotnet", "build", R.HOST_PROJECT])
                self.assertEqual([c for c in commands[0] if c.startswith("-p:")], wanted)
                with open(os.path.join(out, "environment.json"), encoding="utf-8") as fh:
                    self.assertEqual(json.load(fh)["since_defines"], [w.split("=")[1] for w in wanted])

    def test_run_runs_it_apart_from_the_shared_scenarios(self):
        # Seeded CI run (#182): with `since` on S5, the baseline no longer ran S5 before X1 (both use MapSafe), and X1
        # read 424 B/op there and 640 in the candidate, which still ran S5 first: an increase that no change had made.
        catalogue = expected_catalogue()
        catalogue["S4"]["since"] = "v1.7.0"
        catalogue["A4"]["since"] = "v1.8.0"
        out = tempfile.mkdtemp(prefix="regression-test-")
        self.addCleanup(shutil.rmtree, out)
        commands = []

        def process(cmd, log, timeout=None, env=None):
            commands.append(cmd)
            return 0.0

        for aa in (False, True):
            with self.subTest(aa=aa):
                commands.clear()
                args = argparse.Namespace(framework="net9.0", out=out, passes=1, aa=aa, quick=False, no_build=True,
                                          skip_mixed=False, skip_isolated=True, scenarios=None)
                with mock.patch.object(R, "run_process", process), \
                        mock.patch.object(R, "load_baseline", return_value=cfg(catalogue=catalogue)):
                    quiet(R.run, args)
                with open(os.path.join(out, "environment.json"), encoding="utf-8") as fh:
                    self.assertEqual(json.load(fh)["since_scenarios"], [] if aa else ["S4", "A4"])
                def chosen(c):
                    flags = [x for x in c if x in ("--except", "--scenarios")]
                    return [flags[0], c[c.index(flags[0]) + 1]] if flags else []
                selection = [(c[2], c[c.index("--role") + 1], os.path.basename(c[c.index("--out") + 1]), chosen(c))
                             for c in commands]
                verify = [x for x in selection if x[0] == "verify"]
                if aa:
                    self.assertEqual(verify, [("verify", "baseline", "verify-baseline.json", []),
                                              ("verify", "candidate", "verify-candidate.json", [])])
                    self.assertTrue(all(not x[3] for x in selection))
                    continue
                self.assertEqual(verify, [("verify", "baseline", "verify-baseline.json", []),
                                          ("verify", "candidate", "verify-candidate.json", ["--except", "S4,A4"]),
                                          ("verify", "candidate", R.VERIFY_SINCE, ["--scenarios", "S4,A4"])])
                mixed = [x for x in selection if x[0] == "mixed"]
                self.assertEqual(len(mixed), 8)
                for _, role, _, chosen in mixed:
                    self.assertEqual(chosen, ["--except", "S4,A4"] if role == "candidate" else [])

    def test_a_run_that_did_not_run_it_apart_cannot_pass(self):
        # The candidate ran N1 with the shared scenarios: their history differs from the baseline's.
        run, config = since_run(self)
        run.env["since_scenarios"] = []
        b = analyse(self, run, config)["blocking"]
        self.assertIn("the candidate ran nothing apart from the shared scenarios, but baseline.json's scenarios that only "
                      "the candidate runs are N1: each runs in a verify process of its own and in no mixed process, so "
                      "that every other scenario follows the same scenarios in both roles (run the suite again with "
                      "this script's run command)", b)
        # Its mixed rows: the candidate's mixed processes leave it out.
        run, config = since_run(self)
        run.write()
        name = R.mixed_name(1, "catalogue", "baseline-first", "candidate")
        run.edit(name, lambda m: m["rows"].insert(0, dict(m["rows"][0], id="N1")))
        with self.assertRaises(R.GateError) as caught:
            R.analyse(run.dir, config)
        self.assertIn("{}: the process ran ['A4', 'N1', 'S1.100', 'S4', 'calibration'], but the candidate variant's timed "
                      "scenarios and the calibration loop are ['A4', 'S1.100', 'S4', 'calibration']".format(name),
                      str(caught.exception))
        # Its verify process: the one the environment names, of the candidate, with nothing else.
        for change, message in (
                (lambda d: d["rows"].pop(), "verify-candidate-since.json: the process ran nothing, but environment.json "
                                            "says the candidate runs N1 apart"),
                (lambda d: d.update(variant="Baseline"), "verify-candidate-since.json: 'variant' is \"Baseline\", but "
                                                         "verify-candidate.json's is \"Candidate\""),
                (lambda d: d["rows"].append(dict(d["rows"][0], id="S4")), "the process ran N1, S4, but")):
            with self.subTest(message=message):
                run, config = since_run(self)
                run.write()
                run.edit(R.VERIFY_SINCE, change)
                with self.assertRaises(R.GateError) as caught:
                    R.analyse(run.dir, config)
                self.assertIn(message, str(caught.exception))
        run, config = since_run(self)
        run.write()
        os.remove(run.path(R.VERIFY_SINCE))
        with self.assertRaises(R.GateError) as caught:
            R.analyse(run.dir, config)
        self.assertIn("no verify-candidate-since.json", str(caught.exception))
        run = Run(self)
        run.write()
        run.dump(R.VERIFY_SINCE, run.verify["candidate"])
        with self.assertRaises(R.GateError) as caught:
            R.analyse(run.dir, cfg())
        self.assertIn("verify-candidate-since.json: environment.json says the candidate ran no scenario apart",
                      str(caught.exception))
        # The shared process ran it too.
        run, config = since_run(self)
        run.write()
        run.edit("verify-candidate.json", lambda d: d["rows"].insert(1, dict(run.verify["candidate"]["rows"][1])))
        self.assertIn("the candidate variant's catalogue has N1 more than once", R.analyse(run.dir, config)["blocking"])

    def test_the_players_share_the_reader_of_the_process_apart_and_the_run_apart_rule(self):
        # #189: players.py reads its verify files through read_verify's read_file, so the process apart is held to the
        # same checks on CoreCLR and in the players, and both reports apply apart_problems.
        run, config = since_run(self)
        run.write()
        env = R.read_environment(run.dir)
        names = []

        def reader(run_dir, name):
            names.append(name)
            return R.read_verify_file(run_dir, name)
        self.assertEqual([r["id"] for r in R.read_verify(run.dir, "candidate", env, read_file=reader)["rows"]],
                         ["S1.100", "S4", "A4", "X1", "N1"])
        self.assertEqual(names, ["verify-candidate.json", R.VERIFY_SINCE])
        verify = {role: R.read_verify(run.dir, role, env) for role in R.ROLES}
        self.assertEqual(R.apart_problems(env, verify, config), [])
        self.assertEqual(R.apart_problems(dict(env, since_scenarios=[]), verify, config), [
            "the candidate ran nothing apart from the shared scenarios, but baseline.json's scenarios that only the "
            "candidate runs are N1: each runs in a verify process of its own and in no mixed process, so that every "
            "other scenario follows the same scenarios in both roles (run the suite again with this script's run "
            "command)"])
        # A candidate that runs the release (A/A) runs none of them apart.
        aa = dict(verify, candidate=dict(verify["candidate"], variant="Baseline"))
        self.assertEqual(R.apart_problems(dict(env, since_scenarios=[]), aa, config), [])
        self.assertTrue(R.apart_problems(env, aa, config)[0].startswith(
            "the candidate ran N1 apart from the shared scenarios, but baseline.json's scenarios that only the "
            "candidate runs are none"))
        # The message of a candidate without them names what defines their symbols on both runtimes.
        self.assertTrue(any("`regression.py run` defines for the Candidate variant from baseline.json's `since`, and "
                            "`players.py setup` for the Candidate player" in p
                            for p in R.catalogue_problems(config["catalogue"], verify["baseline"]["rows"], "candidate")))

    def test_its_place_in_the_catalogue_is_checked_before_step_5(self):
        # #186, D2 (Opus, the delta review of #183): a scenario registered after A4 with `since` but listed after X1 in
        # baseline.json. It runs apart, after the others, so the rows alone match baseline.json; the order the variant
        # registers its scenarios in is what shows the mistake, on the pull request instead of at release step 5.
        run, config = since_run(self)
        run.write()
        self.assertEqual(R.analyse(run.dir, config)["blocking"], [])
        config["catalogue"]["N1"] = config["catalogue"].pop("N1")
        self.assertEqual(R.validate_baseline(config), [])
        self.assertEqual(R.analyse(run.dir, config)["blocking"], [
            "the candidate variant registers its scenarios as S1.100, N1, S4, A4, X1, but baseline.json lists them as "
            "S1.100, S4, A4, X1, N1: the catalogue lists them in the order of the registrations, the `since` scenarios "
            "too (they run apart until the release has their API, then in their place)"])
        # The Baseline variant leaves the `since` scenarios out; the rest is in baseline.json's order.
        run, config = since_run(self)
        run.verify["baseline"]["catalogue"] = ["S4", "S1.100", "A4", "X1"]
        run.verify["baseline"]["rows"].sort(key=lambda r: run.verify["baseline"]["catalogue"].index(r["id"]))
        self.assertTrue(any(x.startswith("the baseline variant's catalogue order differs from baseline.json's")
                            for x in analyse(self, run, config)["blocking"]))
        # Two scenarios that run apart, in another order than baseline.json's: judged as the order, not as the process.
        run, config = since_run(self)
        config["catalogue"] = {sid: (dict(e, since="v1.7.0") if sid == "S4" else e)
                               for sid, e in config["catalogue"].items()}
        run.env["since_scenarios"] = ["N1", "S4"]
        rows = run.verify["candidate"]["rows"]
        rows[1], rows[2] = rows[2], rows[1]
        run.verify["baseline"]["rows"] = [r for r in run.verify["baseline"]["rows"] if r["id"] != "S4"]
        b = analyse(self, run, config)["blocking"]
        self.assertIn("the candidate variant's catalogue order differs from baseline.json's (mixed mode runs it in this "
                      "order): S1.100, A4, X1, S4, N1", b)

    def test_the_variants_define_it_for_the_candidate_only(self):
        variants = os.path.join(R.SUITE, "Variants")
        with open(os.path.join(variants, "Variant.targets"), encoding="utf-8") as fh:
            targets = fh.read()
        self.assertIn("<DefineConstants Condition=\"'$(NopeVariantHasUnreleasedApi)' == 'true' and '$(NopeSinceDefines)' "
                      "!= ''\">$(DefineConstants);$(NopeSinceDefines.Trim().Replace(' ', ';'))</DefineConstants>", targets)
        for name, has in (("Candidate", True), ("Baseline", False)):
            with open(os.path.join(variants, name, "NOPE.Regression.{}.csproj".format(name)), encoding="utf-8") as fh:
                self.assertEqual("<NopeVariantHasUnreleasedApi>true</NopeVariantHasUnreleasedApi>" in fh.read(), has)

NESTED = "NOPE_REGRESSION_NESTED"


def nesting():
    """How deep this run of the self-test is: 0 as the workflow runs it, 1 inside a ScratchSuite test, and so on."""
    value = os.environ.get(NESTED, "")
    return int(value) if value.isdigit() else 0


def plain(e):
    """A scenario a test may change: sync, without `since` or defines, whatever its zero-allocation mark. A test sets the
    mark it needs (ScratchSuite.mark): 1.7.0 marks scenarios zero-allocation one by one (#98, #99, #100, #102, #82), so a
    test that looked for a scenario with a given mark failed on a valid file once two of S4, S5 and S6.params had the
    mark (#186, D1)."""
    return e["kind"] == "sync" and "since" not in e and not e.get("defines")


def mark_code(mark):
    """A zero-allocation mark as the C# sources spell it (Catalogue/Scenarios.cs)."""
    if isinstance(mark, list):
        return "ZeroAllocation.On({})".format(", ".join(json.dumps(fw) for fw in mark))
    return "true" if mark else "false"


class ScratchSuite(unittest.TestCase):
    """A scratch git repository with a copy of the suite and its workflow, where the self-test runs as the workflow runs
    it. Its baseline.json is built structurally from the committed one: only the catalogue is kept (the copied C# sources
    must match it), at release v1.6.0 with empty lists. So no test here depends on the committed file's lists, release
    or text (#183 review, B1: a test that edited the committed text failed both required checks once any increase was
    recorded). DEEPEST: the deepest nesting at which the class's tests run; each runs the self-test one level deeper.
    MARKED: None keeps the committed catalogue's marks; true or false gives every scenario that mark in the scratch's
    first commit, so a test sees a committed catalogue with every scenario marked, or none (Neon's review of #187)."""

    DEEPEST = 0
    MARKED = None

    def setUp(self):
        if nesting() > self.DEEPEST:
            self.skipTest("the self-test inside a scratch suite (nesting {})".format(nesting()))
        self.repo = tempfile.mkdtemp(prefix="regression-test-scratch-")
        self.addCleanup(shutil.rmtree, self.repo)
        suite = os.path.relpath(R.SUITE, R.REPO)
        shutil.copytree(R.SUITE, os.path.join(self.repo, suite),
                        ignore=shutil.ignore_patterns("obj", "bin", "__pycache__", "artifacts"))
        workflow = os.path.join(".github", "workflows", "benchmark-regression.yml")
        os.makedirs(os.path.join(self.repo, os.path.dirname(workflow)))
        shutil.copy(os.path.join(R.REPO, workflow), os.path.join(self.repo, workflow))
        self.baseline = os.path.join(self.repo, suite, "baseline.json")
        self.tools = os.path.join(self.repo, suite, "tools")
        self.sources = os.path.join(self.repo, suite, "Catalogue")
        scratch = {"release": "v1.6.0", "commit": COMMIT, "catalogue": self.load()["catalogue"]}
        scratch.update((key, []) for key in R.BASELINE_LISTS)
        if self.MARKED is not None:
            for sid in scratch["catalogue"]:
                self.mark(scratch, sid, self.MARKED)
        self.save(scratch)
        self.git("init", "-q")
        self.git("switch", "-q", "-c", "develop")
        self.commit("develop, measured against v1.6.0")

    def git(self, *args):
        # No signing, no hooks: the developer's git setup must not block or hang the test.
        return subprocess.run(["git", "-C", self.repo, "-c", "user.name=t", "-c", "user.email=t@example.invalid",
                               "-c", "commit.gpgsign=false", "-c", "core.hooksPath=/dev/null"] + list(args),
                              capture_output=True, text=True)

    def commit(self, message):
        self.git("add", "-A")
        done = self.git("commit", "-q", "-m", message)
        self.assertEqual(done.returncode, 0, done.stdout + done.stderr)

    def load(self):
        with open(self.baseline, encoding="utf-8") as fh:
            return json.load(fh)

    def save(self, config):
        with open(self.baseline, "w", encoding="utf-8") as fh:
            json.dump(config, fh, indent=2)
            fh.write("\n")

    def pick(self, count, test):
        """`count` scenario ids of the scratch catalogue that pass test(entry), in catalogue order."""
        found = [sid for sid, e in self.load()["catalogue"].items() if test(e)]
        self.assertGreaterEqual(len(found), count, "the catalogue lacks the scenarios this test changes")
        return found[:count]

    def mark(self, config, sid, mark):
        """Gives sid the zero-allocation mark `mark` in config's catalogue and in the C# sources, which the self-test
        compares with it. The scratch's lists are empty, so any mark is valid there."""
        config["catalogue"][sid]["zero_allocation"] = mark
        self.registration(sid, lambda line, m: line[:m.start("mark")] + mark_code(mark) + line[m.end("mark"):])

    def registration(self, sid, change):
        """Replaces the C# line that registers sid with change(line, match of REGISTRATION)."""
        for name in sorted(n for n in os.listdir(self.sources) if n.endswith(".cs")):
            path = os.path.join(self.sources, name)
            with open(path, encoding="utf-8") as fh:
                lines = fh.readlines()
            for k, line in enumerate(lines):
                m = REGISTRATION.search(line)
                if m and m.group("id") == sid:
                    lines[k] = change(line, m)
                    with open(path, "w", encoding="utf-8") as fh:
                        fh.writelines(lines)
                    return
        self.fail("no registration of " + sid)

    def script(self, *args, env=None):
        return subprocess.run([sys.executable, "-B"] + list(args), cwd=self.repo, capture_output=True, text=True,
                              env=dict(os.environ, **(env or {})))

    def check_baseline(self):
        return self.script(os.path.join(self.tools, "regression.py"), "check-baseline")

    def self_test(self):
        """The workflow's step "Self-tests of the suite's script", in the scratch repository, one level deeper."""
        tests = self.script(os.path.join(self.tools, "test_regression.py"), "-v", env={NESTED: str(nesting() + 1)})
        self.assertEqual(tests.returncode, 0, tests.stdout[-3000:] + tests.stderr[-3000:])
        # One level down, StaleBranchTests runs on this scratch's committed file; it does not merely skip.
        self.assertRegex(tests.stderr, r"test_a_pr_branched_before_the_move_merges_after_it \(.*StaleBranchTests.*\) "
                                       r"\.\.\. ok")


class StaleBranchTests(ScratchSuite):
    """#182 item 3 (Opus N3, reproduced with git): a pull request branched before a release move adds an increase
    against the release, the move lands on develop, and the pull request still merges cleanly (develop does not require
    branches to be up to date). develop's baseline.json is then invalid. A pull request that touches nothing of the suite
    must still pass both required checks; one that measures fails in check-baseline until the entry is re-pointed.

    It also runs one level down, in the self-test that ScratchSuite tests start: there its scratch is built from the
    outer scratch's committed file (stale, with every list filled, or with every scenario marked), which is what B1 of
    the #183 review was about, and D1 of #186."""

    DEEPEST = 1

    def test_a_pr_branched_before_the_move_merges_after_it(self):
        (sid,) = self.pick(1, plain)
        # 0. An increase is for a scenario that is not marked zero-allocation: develop unmarks it if it is marked.
        config = self.load()
        if config["catalogue"][sid]["zero_allocation"] is not False:
            self.mark(config, sid, False)
            self.save(config)
            self.commit("develop: {} allocates".format(sid))
        # 1. A pull request, branched before the move, records an increase against the release it was measured with.
        self.git("switch", "-q", "-c", "pr")
        config = self.load()
        release = config["release"]
        config["allocation_increases"].append({"scenario": sid, "against": release, "bytes_per_op": 120,
                                               "reason": "a stale record", "issue": 182})
        self.save(config)
        check = self.check_baseline()
        self.assertEqual(check.returncode, 0, check.stdout + check.stderr)  # valid where it was made
        self.commit("PR: an increase against " + release)
        # 2. Step 5 moves develop past the release (and past every `since`): only the release and commit change.
        self.git("switch", "-q", "develop")
        config = self.load()
        tags = [config["release"]] + [e["since"] for e in config["catalogue"].values() if "since" in e]
        moved = "v{}.0.0".format(max(R.version_key(t)[0] for t in tags) + 1)
        config.update(release=moved, commit="7" * 40)
        self.save(config)
        self.commit("Move the benchmark baseline to " + moved)
        # 3. The pull request merges cleanly.
        merged = self.git("merge", "-q", "--no-ff", "--no-edit", "pr")
        self.assertEqual(merged.returncode, 0, merged.stdout + merged.stderr)
        config = self.load()
        self.assertEqual((config["release"], [e["against"] for e in config["allocation_increases"]]), (moved, [release]))

        # 4. develop's file is invalid, and the job says so when it measures (check-baseline, then report).
        check = self.check_baseline()
        self.assertEqual(check.returncode, 1, check.stdout + check.stderr)
        self.assertIn("allocation_increases[0]: 'against' must be the release of baseline.json ({})".format(moved),
                      check.stdout)

        # 5. A docs-only pull request on top: the self-test step passes, and the scope step does not measure, so both
        # required checks pass without reading the file. One level down, the self-test runs this test again on this
        # stale file, without going a level deeper.
        with open(os.path.join(self.repo, "NOTES.md"), "w", encoding="utf-8") as fh:
            fh.write("docs\n")
        self.commit("docs only")
        if nesting() == 0:
            self.self_test()
        output = os.path.join(self.repo, "github-output")
        scope = self.script(os.path.join(self.tools, "regression.py"), "scope", "--base", "HEAD^1", "--event",
                            "pull_request", "--github-output", output)
        self.assertEqual(scope.returncode, 0, scope.stdout + scope.stderr)
        with open(output, encoding="utf-8") as fh:
            self.assertIn("run=false\n", fh.read())


class FilledBaselineTests(ScratchSuite):
    """#183 review, B1: the self-test step passes on a committed baseline.json with an entry in every list, a mark on
    one framework and a scenario for new API (`since`). It runs the whole step, StaleBranchTests included. #186, D1: it
    does so whatever the committed catalogue's marks are, every scenario marked included (the goal of 1.7.0).
    EveryScenarioMarkedTests and NoScenarioMarkedTests run both tests on a committed catalogue with every scenario
    marked and with none."""

    def fill(self):
        """Fills every list of the scratch's baseline.json, on four plain scenarios of its catalogue, and commits it. Each
        gets the mark its entries need, in baseline.json and in the C# sources, which the self-test compares."""
        config = self.load()
        # target first: it keeps its mark, so one level down StaleBranchTests picks a scenario with a mark.
        target, marked, since, increased = self.pick(4, plain)
        self.mark(config, marked, ["net9.0"])  # zero on net9.0 only, with a ceiling on net8.0
        self.mark(config, since, False)  # new API that allocates: it needs a ceiling
        self.mark(config, increased, False)  # an increase is for a scenario that is not marked zero-allocation
        config["catalogue"][since]["since"] = "v1.7.0"
        self.registration(since, lambda line, m: "#if NOPE_SINCE_1_7_0\n" + line + "#endif\n")
        config["allocation_ceilings"] = [
            {"scenario": since, "against": "v1.6.0", "bytes_per_op": 200, "issue": 182},
            {"scenario": marked, "framework": "net8.0", "against": "v1.6.0", "bytes_per_op": 24, "issue": 182}]
        config["allocation_increases"] = [{"scenario": increased, "against": "v1.6.0", "bytes_per_op": 400,
                                           "reason": "a recorded cost", "issue": 182}]
        config["declared"] = [dict(WORST_CASE, scenario=increased, targets=[target]), dict(TRADE, scenario=increased)]
        self.save(config)
        self.assertTrue(all(config[key] for key in R.BASELINE_LISTS))
        check = self.check_baseline()
        self.assertEqual(check.returncode, 0, check.stdout + check.stderr)
        self.commit("every list filled")

    def test_the_self_test_step_passes_with_every_list_filled(self):
        self.fill()
        self.self_test()

    def test_the_self_test_step_passes_with_every_scenario_marked(self):
        # #186, D1: with S5 and S6.params marked, the test above found one unmarked plain scenario where it needed two, and
        # failed on a valid file; with S4 marked as well, StaleBranchTests found none. Here every scenario is marked: the
        # self-test step runs on that file (StaleBranchTests one level down), and the lists are filled on it. Only the
        # scenarios not marked yet change, and a catalogue marked already is committed as it is: an empty commit fails
        # (Neon's review of #187; EveryScenarioMarkedTests).
        config = self.load()
        unmarked = [sid for sid, e in config["catalogue"].items() if e["zero_allocation"] is not True]
        for sid in unmarked:
            self.mark(config, sid, True)
        self.save(config)
        check = self.check_baseline()
        self.assertEqual(check.returncode, 0, check.stdout + check.stderr)
        if unmarked:
            self.commit("every scenario marked zero-allocation")
        self.assertEqual(self.git("status", "--porcelain").stdout, "")
        self.self_test()
        self.fill()


class EveryScenarioMarkedTests(FilledBaselineTests):
    """FilledBaselineTests on a committed catalogue with every scenario marked already, the goal of 1.7.0. Neon's review
    of #187: the test that marks every scenario then has nothing to commit, and its empty commit would fail both
    required checks on every pull request."""

    MARKED = True


class NoScenarioMarkedTests(FilledBaselineTests):
    """FilledBaselineTests on a committed catalogue with no scenario marked."""

    MARKED = False


if __name__ == "__main__":
    unittest.main()
