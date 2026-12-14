#!/usr/bin/env python3
"""Tests of headtohead.py (#86): the documented plan, the manifest, the checksums, the publication rules and their
refusals, the reproduction, the page.

Run: python3 -B dotnet/benchmarks/HeadToHead/tools/test_headtohead.py
Standard library only; nothing here starts dotnet. The runs are synthetic, built from the committed catalogue.json.
"""
import argparse
import ast
import collections
import contextlib
import copy
import glob
import io
import itertools
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import headtohead as H  # noqa: E402

R = H.R
# catalogue.json whole (the players' rows on Awaitable included), and as the CoreCLR host builds it (the CoreCLR runs'
# catalogue, which most of these tests fabricate).
FULL = H.load_catalogue()
CFG = H.coreclr_catalogue(FULL)
# The variants' defines in the players since #86 phase 2b (players-setup evaluates them with H2HPlayer=true).
PLAYER_DEFINES = {"nope": "NOPE_UNITASK;H2H_AWAITABLE;NOPE_AWAITABLE", "cfe": "NOPE_UNITASK;H2H_AWAITABLE"}
RUNTIME = {"name": "CoreCLR", "description": ".NET 9.0.0", "framework": ".NETCoreApp,Version=v9.0", "os": "Linux 6.8: x",
           "arch": "X64", "processors": 4, "gc": "workstation, Batch", "tiered_compilation": "default",
           "tiered_pgo": "default", "ready_to_run": "default", "configuration": "Release"}
VERIFY_RUNTIME = dict(RUNTIME, tiered_pgo="0")
SHA = {"NOPE.Regression.Harness": "1" * 64, "NOPE.HeadToHead": "2" * 64, "UniTask": "3" * 64,
       "NOPE.Regression.H2HNope": "4" * 64, "NOPE.Regression.H2HCfe": "5" * 64}
FAMILY_SUM = {f["id"]: 1000 + k for k, f in enumerate(CFG["families"])}


def quiet(fn, *args, **kwargs):
    with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
        return fn(*args, **kwargs)


def read(path, as_json=True):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh) if as_json else fh.read()


def base_time(row_id):
    """A synthetic time per row: hand-written 10 ns, NOPE 20, CFE 30 (Task 60, ValueTask 40), sync or async."""
    if row_id == H.CALIBRATION:
        return 1.5
    r = H.row_of(FULL)[row_id]
    return {"hand": 10.0, "nope": 20.0, "cfe": {"sync": 30.0, "task": 60.0, "valuetask": 40.0}.get(r["backend"], 30.0)}[
        r["library"]]


class Run:
    """A synthetic run directory as headtohead.py run writes it; tweak the dicts, then write()."""

    def __init__(self, root, framework="net9.0", passes=1):
        self.dir = root
        self.passes = passes
        self.env = {
            "schema": 1, "suite": "head-to-head", "framework": framework, "passes": passes, "quick": False,
            "event": "workflow_dispatch", "date": "2026-12-11", "modes": {m: "done" for m in H.MODES},
            "machine": {"cpu": "AMD EPYC 7763", "cores": 4, "os": "Linux", "host": "GitHub-hosted ubuntu24", "ci": True},
            "load_average": {"start": [1.0, 1.0, 1.0], "end": [2.0, 1.5, 1.0]},
            "commit": "a" * 40, "describe": "aaaaaaa x", "head": None, "changes": False, "nope_version": "1.6.0",
            "cfe": {"version": CFG["cfe"]["version"], "content_hash": CFG["cfe"]["content_hash"],
                    "pinned": CFG["cfe"]["version"]},
            "unitask": {"version": "2.5.10", "content_hash": "x"},
            "durations_s": {},
            "github": {"server_url": "https://github.com", "repository": "o/r", "run_id": "100", "run_attempt": "1",
                       "sha": "a" * 40, "ref": "refs/heads/b"},
        }
        self.inspect = {role: self.inspect_file(role) for role in H.ROLES}
        probe = lambda pid, off: {"id": pid, "source": "a source", "code": "code", "off_main": off, "trials": 20}
        self.probe = {role: {"schema": 1, "mode": "probe", "runtime": RUNTIME, "role": role,
                             "variant": CFG["variants"][role], "source": "x",
                             "rows": [probe("hand.task.run", 0), probe("hand.unitask.source", 20)]
                             + ([probe("nope.unitask.source", 20)] if role == "nope" else
                                [probe("cfe.task.source.context", 0), probe("cfe.valuetask.source", 1)])}
                      for role in H.ROLES}
        self.verify = {role: self.verify_file(role) for role in H.ROLES}
        # times[(role, id)] = list of (median, min) per mixed process, in plan order
        self.times = {}
        for p, order, vorder, role in H.mixed_plan(passes):
            for sid in H.expected_ids(CFG, role) + [H.CALIBRATION]:
                self.times.setdefault((role, sid), []).append((base_time(sid), base_time(sid) * 0.97))
        self.isolated = {role: {sid: [base_time(sid)] * 3 for sid in H.expected_ids(CFG, role)} for role in H.ROLES}

    def inspect_file(self, role):
        names = ["NOPE.Regression." + CFG["variants"][role]] + list(H.SHARED_ASSEMBLIES)
        assemblies = [{"name": n, "version": "1.0.0.0", "informational_version": "2.5.10+abc" if n == "UniTask" else "1.0.0",
                       "file": n + ".dll", "sha256": SHA[n], "debuggable": "IgnoreSymbolStoreSequencePoints",
                       "optimized": True} for n in names]
        if role == "cfe":
            assemblies.append({"name": H.CFE_ASSEMBLY, "version": "3.7.0.0", "informational_version": CFG["cfe"]["version"],
                               "file": "CSharpFunctionalExtensions.dll",
                               "sha256": CFG["cfe"]["dll_sha256"]["net8.0"], "debuggable": "IgnoreSymbolStoreSequencePoints",
                               "optimized": True})
        return {"schema": 1, "mode": "inspect", "runtime": RUNTIME, "role": role, "variant": CFG["variants"][role],
                "source": "x", "expected_cfe_version": CFG["cfe"]["version"], "assemblies": assemblies, "refusals": []}

    def verify_file(self, role):
        fam = H.family_of(CFG)
        ids = H.expected_ids(CFG, role)
        rows = [{"id": sid, "name": H.row_of(CFG)[sid]["label"], "kind": fam[sid]["kind"], "ops": 1024,
                 "zero_allocation": False, "checksum": FAMILY_SUM[fam[sid]["id"]], "checksum_stable": True,
                 "alloc_bytes": 0 if H.row_of(CFG)[sid]["library"] == "hand" else 64 * 1024 * 8,
                 "alloc_bytes_again": 0 if H.row_of(CFG)[sid]["library"] == "hand" else 64 * 1024 * 8, "alloc_calls": 64,
                 "alloc_b_op": 0 if H.row_of(CFG)[sid]["library"] == "hand" else 8} for sid in ids]
        return {"schema": 1, "mode": "verify", "runtime": VERIFY_RUNTIME, "role": role, "variant": CFG["variants"][role],
                "source": "working tree" if role == "nope" else "CSharpFunctionalExtensions 3.7.0", "catalogue": list(ids),
                "rows": rows}

    def set_time(self, role, sid, medians, mins=None):
        self.times[(role, sid)] = list(zip(medians, mins or [m * 0.97 for m in medians]))

    def write(self):
        os.makedirs(self.dir, exist_ok=True)
        for name in os.listdir(self.dir):
            os.remove(os.path.join(self.dir, name))

        def save(name, data):
            with open(os.path.join(self.dir, name), "w", encoding="utf-8") as fh:
                json.dump(data, fh)

        save("environment.json", self.env)
        for role in H.ROLES:
            save("inspect-{}.json".format(role), self.inspect[role])
            save("probe-{}.json".format(role), self.probe[role])
            save("verify-{}.json".format(role), self.verify[role])
        k = {role: 0 for role in H.ROLES}
        checks = {role: {r["id"]: r["checksum"] for r in self.verify[role]["rows"]} for role in H.ROLES}
        for p, order, vorder, role in H.mixed_plan(self.passes):
            i = k[role]
            k[role] += 1
            rows = []
            for sid in [r["id"] for r in self.verify[role]["rows"]] + [H.CALIBRATION]:
                median, minimum = self.times[(role, sid)][i]
                rows.append({"id": sid, "name": "", "kind": "sync", "ops": 1024, "zero_allocation": False,
                             "checksum": checks[role].get(sid, 7), "median_ns": median, "min_ns": minimum,
                             "p90_ns": median * 1.05, "calls_per_round": 100})
            save(H.mixed_name(p, order, vorder, role),
                 {"schema": 1, "mode": "mixed", "runtime": RUNTIME, "role": role, "variant": CFG["variants"][role],
                  "source": self.verify[role]["source"], "order": order, "variant_order": vorder, "pass": p,
                  "warmup_ms": 300, "pause_ms": 250, "rounds": 15, "round_ms": 10, "rows": rows})
        if self.env["modes"]["isolated"] == "done":
            for family, role in H.isolated_plan(CFG):
                rows = [{"role": role, "variant": CFG["variants"][role], "id": sid, "name": "", "kind": "sync",
                         "ops": 1024, "zero_allocation": False, "median_ns": sorted(v)[1], "launch_medians_ns": v,
                         "median_all_ns": sorted(v)[1], "min_ns": min(v) * 0.98, "mean_ns": sorted(v)[1],
                         "ci_lower_ns": min(v), "ci_upper_ns": max(v), "iterations": 30, "alloc_b_op": 0}
                        for sid, v in self.isolated[role].items() if H.family_of(CFG)[sid]["id"] == family]
                save(H.isolated_name(family, role),
                     {"schema": 1, "mode": "isolated", "runtime": RUNTIME, "bdn_job": "ci", "sources": [], "rows": rows})
        return self.dir


class Base(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-test-")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.run_ = Run(os.path.join(self.tmp, "run"))

    def analyse(self):
        return H.analyse(self.run_.write(), CFG)

    def problems(self):
        return self.analyse()["problems"]

    def assertProblem(self, pattern):
        problems = self.problems()
        self.assertTrue(any(re.search(pattern, p) for p in problems), "no problem matches {!r} in {}".format(pattern, problems))

    def comparison(self, tables, nope, cfe):
        for f in tables["families"]:
            for c in f["comparisons"]:
                if c["nope"] == nope and c["cfe"] == cfe:
                    return c
        raise AssertionError("no comparison {} / {}".format(nope, cfe))

    def row(self, tables, sid):
        for f in tables["families"]:
            for r in f["rows"]:
                if r["id"] == sid:
                    return r
        raise AssertionError(sid)


class CatalogueJsonTests(unittest.TestCase):
    def test_the_committed_catalogue_is_well_formed(self):
        self.assertEqual(H.catalogue_shape(FULL), [])
        self.assertEqual(H.catalogue_shape(CFG), [])

    def test_the_pin_agrees_with_the_lock_file_and_the_props(self):
        self.assertEqual(H.props_cfe_version(), CFG["cfe"]["version"])
        lock = H.lock_package(CFG["cfe"]["package"])
        self.assertEqual(lock["version"], CFG["cfe"]["version"])
        self.assertEqual(lock["content_hash"], CFG["cfe"]["content_hash"])
        self.assertEqual(sorted(CFG["cfe"]["dll_sha256"]), ["net8.0", "netstandard2.0"])

    def test_a_row_without_a_hand_written_twin_is_refused(self):
        cfg = copy.deepcopy(CFG)
        fam = next(f for f in cfg["families"] if f["kind"] == "async")
        fam["rows"] = [r for r in fam["rows"] if r["id"] != fam["id"] + ".task.hand"]
        self.assertTrue(any("no hand-written twin" in p for p in H.catalogue_shape(cfg)))

    def test_a_repeated_id_is_refused(self):
        cfg = copy.deepcopy(CFG)
        cfg["families"][0]["rows"].append(dict(cfg["families"][0]["rows"][1]))
        self.assertTrue(any("appears twice" in p for p in H.catalogue_shape(cfg)))

    def test_comparisons_pair_lambda_styles_and_name_the_twins_of_both_task_types(self):
        fam = {f["id"]: f for f in CFG["families"]}
        sync = H.comparisons(fam["P.enum.mixed"])
        self.assertEqual([(c["nope"], c["cfe"], c["controls"]) for c in sync], [
            ("P.enum.mixed.nope.capturing", "P.enum.mixed.cfe.capturing", ["P.enum.mixed.hand"]),
            ("P.enum.mixed.nope.static", "P.enum.mixed.cfe.static", ["P.enum.mixed.hand"])])
        asynchronous = H.comparisons(fam["A.suspended"])
        self.assertIn(("A.suspended.unitask.nope.static", "A.suspended.valuetask.cfe.static",
                       ["A.suspended.unitask.hand", "A.suspended.valuetask.hand"]),
                      [(c["nope"], c["cfe"], c["controls"]) for c in asynchronous])
        self.assertEqual(len(asynchronous), 4)


class PlanTests(unittest.TestCase):
    def test_the_mixed_plan_alternates_the_variants(self):
        plan = list(H.mixed_plan(2))
        self.assertEqual(len(plan), 16)
        self.assertEqual(plan[:4], [(1, "catalogue", "nope-first", "nope"), (1, "catalogue", "nope-first", "cfe"),
                                    (1, "catalogue", "cfe-first", "cfe"), (1, "catalogue", "cfe-first", "nope")])
        self.assertEqual(sum(1 for p in plan if p[3] == "nope"), 8)

    def test_the_isolated_plan_alternates_which_variant_goes_first(self):
        plan = list(H.isolated_plan(CFG))
        ids = [f["id"] for f in CFG["families"]]
        self.assertEqual(len(plan), 2 * len(ids))
        self.assertEqual(plan[:4], [(ids[0], "nope"), (ids[0], "cfe"), (ids[1], "cfe"), (ids[1], "nope")])
        # each family's two invocations follow each other
        self.assertEqual([f for f, _ in plan], [i for i in ids for _ in H.ROLES])


class GoodRunTests(Base):
    def test_a_good_run_is_published(self):
        t = self.analyse()
        self.assertEqual(t["problems"], [])
        c = self.comparison(t, "P.enum.mixed.nope.static", "P.enum.mixed.cfe.static")
        self.assertEqual(c["mixed"]["status"], H.PUBLISHED)
        self.assertAlmostEqual(c["mixed"]["ratio"], 20 / 30)
        self.assertEqual(c["mixed"]["twins"]["P.enum.mixed.hand"]["status"], H.WITHIN)
        r = self.row(t, "P.enum.mixed.cfe.static")
        self.assertAlmostEqual(r["vs_hand"]["mixed"]["ratio"], 3.0)
        self.assertEqual(r["vs_hand"]["isolated"]["status"], H.PUBLISHED)
        self.assertEqual(r["alloc_b_op"], {"cfe": 8})
        self.assertEqual(self.row(t, "P.enum.mixed.hand")["alloc_b_op"], {"nope": 0, "cfe": 0})
        a = self.comparison(t, "A.completed.unitask.nope.capturing", "A.completed.task.cfe.capturing")
        self.assertEqual(sorted(a["mixed"]["twins"]), ["A.completed.task.hand", "A.completed.unitask.hand"])
        self.assertIn("NOPE's time over CFE's", H.markdown(t))

    def test_a_quick_run_is_not_published(self):
        self.run_.env["quick"] = True
        self.assertProblem("--quick settings")

    def test_a_mode_that_did_not_finish_stops_the_report(self):
        self.run_.env["modes"]["mixed"] = "failed"
        with self.assertRaisesRegex(H.GateError, "mixed mode did not finish"):
            self.analyse()

    def test_a_missing_mixed_process_stops_the_report(self):
        path = self.run_.write()
        os.remove(os.path.join(path, H.mixed_name(1, "reversed", "cfe-first", "nope")))
        with self.assertRaisesRegex(H.GateError, "is missing"):
            H.analyse(path, CFG)

    def test_a_failed_isolated_mode_publishes_mixed_mode_with_a_warning(self):
        self.run_.env["modes"]["isolated"] = "failed"
        self.run_.env["isolated_error"] = "BenchmarkDotNet crashed"
        t = self.analyse()
        self.assertEqual(t["problems"], [])
        self.assertTrue(any("BenchmarkDotNet crashed" in w for w in t["warnings"]))
        self.assertIsNone(self.comparison(t, "P.enum.mixed.nope.static", "P.enum.mixed.cfe.static")["isolated"])


class RefusalTests(Base):
    # ---- unoptimized code (P-13)
    def test_an_unoptimized_assembly_is_refused(self):
        self.run_.inspect["cfe"]["assemblies"][0].update(optimized=False, debuggable="Default, DisableOptimizations")
        self.assertProblem(r"NOPE\.Regression\.H2HCfe was compiled without optimization")

    def test_an_assembly_without_a_debuggable_attribute_is_refused(self):
        self.run_.inspect["nope"]["assemblies"][1].update(debuggable="")
        self.assertProblem("carries no DebuggableAttribute")

    def test_a_process_that_refused_to_report_is_refused(self):
        self.run_.inspect["nope"]["refusals"] = ["UniTask was compiled without optimization"]
        self.assertProblem("refused to report")

    # ---- the manifest
    def test_another_cfe_version_is_refused(self):
        cfe = self.run_.inspect["cfe"]["assemblies"][-1]
        cfe["informational_version"] = "3.6.0+abc"
        self.assertProblem("CFE 3.6.0 was loaded, but catalogue.json pins 3.7.0")

    def test_another_cfe_binary_is_refused(self):
        self.run_.inspect["cfe"]["assemblies"][-1]["sha256"] = "f" * 64
        self.assertProblem(r"has SHA-256 f+, but catalogue.json pins")

    def test_a_lock_file_with_another_content_hash_is_refused(self):
        self.run_.env["cfe"]["content_hash"] = "other=="
        self.assertProblem("content hash of CFE")

    def test_cfe_in_nope_s_process_is_refused(self):
        self.run_.inspect["nope"]["assemblies"].append(copy.deepcopy(self.run_.inspect["cfe"]["assemblies"][-1]))
        self.assertProblem("but the nope process measures")

    def test_two_builds_of_the_harness_are_refused(self):
        self.run_.inspect["cfe"]["assemblies"][1]["sha256"] = "9" * 64
        self.assertProblem("NOPE.Regression.Harness differs between the two processes")

    def test_a_host_built_for_another_cfe_is_refused(self):
        self.run_.inspect["nope"]["expected_cfe_version"] = "3.6.0"
        self.assertProblem("the host was built for CFE '3.6.0'")

    def test_another_unitask_is_refused(self):
        self.run_.inspect["nope"]["assemblies"][3]["informational_version"] = "2.5.0+x"
        self.assertProblem("UniTask 2.5.0")

    def test_a_unitask_whose_version_only_starts_with_the_pin_is_refused(self):
        self.run_.inspect["nope"]["assemblies"][3]["informational_version"] = "2.5.100+x"
        self.assertProblem("UniTask 2.5.100")

    # ---- the catalogue and the checksums
    def test_a_catalogue_that_differs_from_catalogue_json_is_refused(self):
        v = self.run_.verify["cfe"]
        gone = "P.enum.ok.cfe.static"
        v["catalogue"].remove(gone)
        v["rows"] = [r for r in v["rows"] if r["id"] != gone]
        self.run_.times.pop(("cfe", gone))
        self.run_.isolated["cfe"].pop(gone)
        self.assertProblem("missing P.enum.ok.cfe.static")

    def test_a_row_with_another_checksum_than_its_family_is_refused(self):
        row = next(r for r in self.run_.verify["cfe"]["rows"] if r["id"] == "P.struct.mixed.cfe.static")
        row["checksum"] += 1
        self.assertProblem(r"P\.struct\.mixed\.cfe\.static \(cfe\) computes .* every row of P\.struct\.mixed")

    def test_a_checksum_that_changes_between_calls_is_refused(self):
        self.run_.verify["nope"]["rows"][0]["checksum_stable"] = False
        self.assertProblem("another checksum on its second call")

    def test_a_mixed_checksum_that_differs_from_verify_is_refused(self):
        path = self.run_.write()
        name = os.path.join(path, H.mixed_name(1, "catalogue", "nope-first", "nope"))
        data = read(name)
        data["rows"][0]["checksum"] += 5
        with open(name, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        self.assertTrue(any("in mixed mode" in p for p in H.analyse(path, CFG)["problems"]))

    def test_a_row_that_catalogue_json_does_not_list_is_refused_without_a_crash(self):
        v = self.run_.verify["nope"]
        extra = dict(v["rows"][0], id="P.enum.mixed.unknown")
        v["rows"].append(extra)
        v["catalogue"].append(extra["id"])
        self.run_.times[("nope", extra["id"])] = list(self.run_.times[("nope", v["rows"][0]["id"])])
        self.assertProblem("not in catalogue.json P.enum.mixed.unknown")

    def test_an_allocation_count_that_changes_between_its_two_counts_is_refused(self):
        row = next(r for r in self.run_.verify["cfe"]["rows"] if r["id"] == "P.enum.ok.hand")
        row["alloc_bytes_again"] += 64
        self.assertProblem(r"verify-cfe\.json: P\.enum\.ok\.hand allocated .* its B/op is not stable")

    def test_a_missing_isolated_invocation_stops_the_report(self):
        path = self.run_.write()
        os.remove(os.path.join(path, H.isolated_name("M.mixed", "cfe")))
        with self.assertRaisesRegex(H.GateError, "isolated-M.mixed-cfe.json is missing"):
            H.analyse(path, CFG)

    def test_an_isolated_file_outside_the_plan_stops_the_report(self):
        path = self.run_.write()
        shutil.copy(os.path.join(path, H.isolated_name("M.mixed", "cfe")), os.path.join(path, "isolated-cfe.json"))
        with self.assertRaisesRegex(H.GateError, "isolated-cfe.json: not an invocation of the documented isolated plan"):
            H.analyse(path, CFG)

    def test_an_isolated_invocation_that_ran_other_rows_stops_the_report(self):
        # one row short: an invocation runs every row of its family that the variant registers
        self.run_.isolated["nope"].pop("P.enum.fail.nope.static")
        with self.assertRaisesRegex(H.GateError, "isolated-P.enum.fail-nope.json: ran .* but the nope variant's rows"):
            self.analyse()

    def test_outcomes_that_do_not_add_up_to_the_operations_are_refused(self):
        cfg = copy.deepcopy(CFG)
        cfg["families"][0]["outcomes"]["ok"] += 1
        self.assertTrue(any("P.enum.mixed: 'outcomes'" in p for p in H.catalogue_shape(cfg)))
        self.assertEqual(H.catalogue_shape(CFG), [])

    def test_isolated_mode_on_another_runtime_than_verify_is_refused(self):
        path = self.run_.write()
        name = os.path.join(path, H.isolated_name("M.mixed", "cfe"))
        data = read(name)
        data["runtime"] = dict(data["runtime"], description=".NET 9.0.1")
        with open(name, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        problems = H.analyse(path, CFG)["problems"]
        self.assertTrue(any(re.search(r"isolated-M\.mixed-cfe\.json ran on \.NET 9\.0\.1, the verify processes on "
                                      r"\.NET 9\.0\.0", p) for p in problems), problems)

    def test_verify_with_dynamic_pgo_on_is_refused(self):
        self.run_.verify["nope"]["runtime"] = dict(RUNTIME)
        self.assertProblem("verify measures with DOTNET_TieredPGO=0")


class PublicationRuleTests(Base):
    def test_a_wide_row_is_marked_and_none_of_its_ratios_is_published(self):
        # median 20, minimum 15: more than 1.25 times
        self.run_.set_time("nope", "P.enum.mixed.nope.static", [20.0, 20.0, 20.0, 20.0], [15.0, 19, 19, 19])
        t = self.analyse()
        r = self.row(t, "P.enum.mixed.nope.static")
        self.assertEqual(r["mixed"]["nope"]["mark"], "wide")
        self.assertEqual(r["vs_hand"]["mixed"]["status"], H.MARKED)
        self.assertEqual(self.comparison(t, "P.enum.mixed.nope.static", "P.enum.mixed.cfe.static")["mixed"]["status"],
                         H.MARKED)
        self.assertIn("**wide**", H.markdown(t))

    def test_scenario_orders_that_disagree_mark_the_row(self):
        # catalogue order 20 ns, reversed 26 ns (30% apart); minimum kept close to the median
        self.run_.set_time("cfe", "M.mixed.cfe.static", [20.0, 20.0, 26.0, 26.0], [19.5, 19.5, 19.5, 19.5])
        t = self.analyse()
        self.assertEqual(self.row(t, "M.mixed.cfe.static")["mixed"]["cfe"]["mark"], "orders")
        self.assertEqual(self.comparison(t, "M.mixed.nope.static", "M.mixed.cfe.static")["mixed"]["status"], H.MARKED)

    def test_twins_that_disagree_make_the_comparison_not_comparable(self):
        # the cfe process's hand-written twin runs 20% slower than the nope process's: the processes disagree
        self.run_.set_time("cfe", "P.string.mixed.hand", [12.0] * 4)
        t = self.analyse()
        c = self.comparison(t, "P.string.mixed.nope.capturing", "P.string.mixed.cfe.capturing")
        self.assertEqual(c["mixed"]["status"], H.DISAGREE)
        # NOPE's process over CFE's, as the comparison itself and the legend: the nope twin is faster, so below 1
        nope_twin = self.row(t, "P.string.mixed.hand")["mixed"]["nope"]["median_ns"]
        cfe_twin = self.row(t, "P.string.mixed.hand")["mixed"]["cfe"]["median_ns"]
        self.assertAlmostEqual(c["mixed"]["twins"]["P.string.mixed.hand"]["ratio"], nope_twin / cfe_twin)
        self.assertAlmostEqual(c["mixed"]["twins"]["P.string.mixed.hand"]["ratio"], 10 / 12)
        self.assertEqual(H.fmt_ratio(c["mixed"]), "not comparable (processes disagree): raw 0.67×; twins 0.83×")
        # in-process ratios stand: each library against the floor of its own process
        self.assertEqual(self.row(t, "P.string.mixed.cfe.capturing")["vs_hand"]["mixed"]["status"], H.PUBLISHED)
        self.assertNotIn("P.string.mixed|", " ".join(H.published_ratios(t)))

    def test_a_marked_twin_marks_the_comparison(self):
        # the cfe process's twin is unsteady (wide): it cannot say whether the processes agree
        self.run_.set_time("cfe", "P.structeq.mixed.hand", [10.0] * 4, [7.5] * 4)
        t = self.analyse()
        c = self.comparison(t, "P.structeq.mixed.nope.static", "P.structeq.mixed.cfe.static")
        self.assertEqual(c["mixed"]["status"], H.MARKED)
        self.assertEqual(H.fmt_ratio(c["mixed"]), "marked (twin): raw 0.67×; twins 1.00×")

    def test_twins_that_agree_within_their_spread_allow_the_comparison(self):
        self.run_.set_time("nope", "P.enum.ok.hand", [9.5, 10.0, 10.5, 10.0])
        self.run_.set_time("cfe", "P.enum.ok.hand", [9.8, 10.2, 10.4, 10.3])
        t = self.analyse()
        c = self.comparison(t, "P.enum.ok.nope.capturing", "P.enum.ok.cfe.capturing")
        self.assertEqual(c["mixed"]["twins"]["P.enum.ok.hand"]["status"], H.WITHIN)
        self.assertEqual(c["mixed"]["status"], H.PUBLISHED)

    def test_a_ratio_within_the_spread_plus_the_twins_is_not_published(self):
        # twins 10 / 10.2 = 0.98 (within their spread); rows 20 / 20.8 = 0.96: 4% from 1, beyond the rows' spread (3%)
        # but not beyond it plus the twins' 2%
        self.run_.set_time("nope", "P.enum.ok.hand", [9.5, 10.0, 10.5, 10.0])
        self.run_.set_time("cfe", "P.enum.ok.hand", [10.2] * 4)
        self.run_.set_time("cfe", "P.enum.ok.cfe.capturing", [20.8] * 4)
        t = self.analyse()
        c = self.comparison(t, "P.enum.ok.nope.capturing", "P.enum.ok.cfe.capturing")
        self.assertEqual(c["mixed"]["twins"]["P.enum.ok.hand"]["status"], H.WITHIN)
        self.assertGreater(H.deviation(c["mixed"]["ratio"]), c["mixed"]["spread"])
        self.assertEqual(c["mixed"]["status"], H.WITHIN_TWINS)
        self.assertEqual(H.fmt_ratio(c["mixed"]), "within spread and twins (0.96×; twins 0.98×)")
        self.assertNotIn("mixed|P.enum.ok.nope.capturing|P.enum.ok.cfe.capturing", H.published_ratios(t))

    def test_a_ratio_and_its_inverse_get_the_same_status(self):
        def stats(median, spread):
            return {"median_ns": median, "spread": spread, "mark": None}
        for spread in (0.19, 0.25, 0.26):
            a, b = H.ratio(stats(10.0, spread), stats(8.0, spread)), H.ratio(stats(8.0, spread), stats(10.0, spread))
            self.assertEqual(a["status"], b["status"], spread)
        self.assertEqual(H.ratio(stats(8.0, 0.24), stats(10.0, 0.24))["status"], H.PUBLISHED)  # 0.80: 25% from 1
        self.assertEqual(H.ratio(stats(8.0, 0.25), stats(10.0, 0.25))["status"], H.WITHIN)

    def test_a_difference_within_the_spread_is_not_published(self):
        self.run_.set_time("cfe", "P.enum.fail.cfe.static", [19.0, 21.0, 20.5, 19.5])
        t = self.analyse()
        c = self.comparison(t, "P.enum.fail.nope.static", "P.enum.fail.cfe.static")
        self.assertEqual(c["mixed"]["status"], H.WITHIN)
        self.assertTrue(H.fmt_ratio(c["mixed"]).startswith("within spread"))

    def test_the_statistics(self):
        s = H.row_stats([10.0, 12.0, 11.0], 9.0, {"catalogue": 10.0, "reversed": 12.0})
        self.assertEqual(s["median_ns"], 11.0)
        self.assertAlmostEqual(s["spread"], 2 / 11)  # median to minimum: 1 - 9/11; half the range: 1/11
        # one slow process: half the range of the medians is the larger
        self.assertAlmostEqual(H.row_stats([10.0, 10.2, 16.0], 9.9)["spread"], 6 / 20.4)
        self.assertIsNone(s["mark"])
        self.assertEqual(H.row_stats([10.0], 7.9)["mark"], "wide")
        # one slow process: half the range is 30% of the median, though the median is close to the minimum
        self.assertEqual(H.row_stats([10.0, 10.0, 16.0], 9.9)["mark"], "wide")
        self.assertIsNone(H.row_stats([10.0, 10.0, 14.0], 9.9)["mark"])


class CompareTests(Base):
    def tables(self, scale=1.0):
        run = Run(os.path.join(self.tmp, "r{}".format(scale)))
        run.set_time("cfe", "P.enum.mixed.cfe.static", [30.0 * scale] * 4)
        return H.analyse(run.write(), CFG)

    KEY = "mixed|P.enum.mixed.nope.static|P.enum.mixed.cfe.static"

    def test_ratios_within_ten_percent_reproduce(self):
        rep = H.reproduction(self.tables(), self.tables(1.05))
        self.assertEqual(rep[self.KEY]["status"], H.REPRODUCED)
        self.assertEqual(rep["mixed|P.enum.mixed.cfe.static"]["status"], H.REPRODUCED)

    def test_ratios_beyond_ten_percent_do_not(self):
        a = self.tables()
        rep = H.reproduction(a, self.tables(1.2))
        self.assertEqual(rep[self.KEY]["status"], H.MOVED)
        self.assertEqual(rep["mixed|P.enum.mixed.nope.capturing|P.enum.mixed.cfe.capturing"]["status"], H.REPRODUCED)
        # printed as a status with both runs' ratios, not as a number
        entry = self.comparison(a, "P.enum.mixed.nope.static", "P.enum.mixed.cfe.static")["mixed"]
        self.assertEqual(H.fmt_ratio(entry, rep[self.KEY]), "not reproduced (moved more than 10%): 0.67× / 0.56×")

    def test_a_ratio_the_second_run_does_not_publish_is_withheld_in_run_2(self):
        b = Run(os.path.join(self.tmp, "b"))
        b.set_time("cfe", "P.enum.mixed.hand", [12.0] * 4)
        a = self.tables()
        rep = H.reproduction(a, H.analyse(b.write(), CFG))
        self.assertEqual(rep[self.KEY]["status"], H.WITHHELD)
        self.assertEqual(rep[self.KEY]["status2"], "processes disagree")
        entry = self.comparison(a, "P.enum.mixed.nope.static", "P.enum.mixed.cfe.static")["mixed"]
        self.assertEqual(H.fmt_ratio(entry, rep[self.KEY]),
                         "not reproduced (withheld in run 2: processes disagree): 0.67× / 0.67×")

    def test_a_ratio_on_the_other_side_of_1_is_not_reproduced_even_within_ten_percent(self):
        # 20/19 = 1.05 in run 1, 20/21 = 0.95 in run 2: 9.5% apart, but CFE faster in one and NOPE in the other
        a, b = Run(os.path.join(self.tmp, "a")), Run(os.path.join(self.tmp, "b"))
        a.set_time("cfe", "P.enum.mixed.cfe.static", [19.0] * 4)
        b.set_time("cfe", "P.enum.mixed.cfe.static", [21.0] * 4)
        ta, tb = H.analyse(a.write(), CFG), H.analyse(b.write(), CFG)
        self.assertEqual(self.comparison(tb, "P.enum.mixed.nope.static", "P.enum.mixed.cfe.static")["mixed"]["status"],
                         H.PUBLISHED)
        rep = H.reproduction(ta, tb)
        self.assertEqual(rep[self.KEY]["status"], H.SIDE)
        self.assertLess(abs(rep[self.KEY]["ratio2"] / (20 / 19) - 1), H.REPRODUCE)

    def test_ten_percent_counts_the_same_both_ways(self):
        # 0.80 in run 1, 0.725 in run 2: 9.4% below as a fraction of run 1, but 10.3% away as a ratio and its inverse
        a, b = Run(os.path.join(self.tmp, "a")), Run(os.path.join(self.tmp, "b"))
        a.set_time("cfe", "P.enum.mixed.cfe.static", [25.0] * 4)
        b.set_time("cfe", "P.enum.mixed.cfe.static", [27.6] * 4)
        ta, tb = H.analyse(a.write(), CFG), H.analyse(b.write(), CFG)
        self.assertEqual(H.reproduction(ta, tb)[self.KEY]["status"], H.MOVED)
        self.assertEqual(H.reproduction(tb, ta)[self.KEY]["status"], H.MOVED)

    def test_compare_names_each_case(self):
        a, b = os.path.join(self.tmp, "a.json"), os.path.join(self.tmp, "b.json")
        for path, t in ((a, self.tables()), (b, self.tables(1.2))):
            with open(path, "w", encoding="utf-8") as fh:
                H.dump(t, fh)
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            H.compare(argparse.Namespace(a=a, b=b, out=None))
        self.assertIn("2 moved more than 10%, 0 on the other side of 1, 0 withheld in run 2", out.getvalue())
        self.assertIn(self.KEY + ": moved more than 10% (0.67× / 0.56×)", out.getvalue())


class PageTests(Base):
    def publishable(self, run_id, scale=1.0, tweak=None, cpu=None):
        run = Run(os.path.join(self.tmp, "p" + run_id))
        run.env["github"]["run_id"] = run_id
        if cpu:
            run.env["machine"]["cpu"] = cpu
        run.set_time("cfe", "P.enum.mixed.cfe.static", [30.0 * scale] * 4)
        # CFE faster than NOPE in one comparison, so that "as good or better" has a line
        run.set_time("cfe", "M.mixed.cfe.capturing", [15.0] * 4)
        if tweak:
            tweak(run)
        return H.analyse(run.write(), CFG)

    def page_of(self, a, b, others=()):
        data, page = os.path.join(self.tmp, "data"), os.path.join(self.tmp, "head-to-head.md")
        self.write_tables(data, a, b, others)
        quiet(H.page, argparse.Namespace(check=False), data, page)
        return read(page, False)

    def cfe_section(self, text):
        return text.split("## Where CFE is as good or better")[1].split("## Async")[0]

    def cfe_line(self, text, family, rows):
        lines = [l for l in self.cfe_section(text).splitlines() if "| {} | {} |".format(family, rows) in l]
        self.assertEqual(len(lines), 1, "no line of {} / {} in the section".format(family, rows))
        return lines[0]

    def write_tables(self, data, a, b, others=(), record=None):
        os.makedirs(data, exist_ok=True)
        for name, t in (("run1", a), ("run2", b), ("runs", record or H.runs_record(a, b, list(others)))):
            with open(os.path.join(data, "coreclr-{}-{}.json".format(a["framework"], name)), "w") as fh:
                H.dump(t, fh)

    def test_the_page_is_generated_from_the_tables_and_checked(self):
        data, page = os.path.join(self.tmp, "data"), os.path.join(self.tmp, "head-to-head.md")
        self.write_tables(data, self.publishable("1"), self.publishable("2", 1.05))
        quiet(H.page, argparse.Namespace(check=False), data, page)
        text = read(page, False)
        for want in ("in runs of 2026-12-11", "CSharpFunctionalExtensions (CFE) 3.7.0 by Vladimir Khorikov, MIT",
                     "`CSharpFunctionalExtensions.dll` SHA-256 `{}`".format(CFG["cfe"]["dll_sha256"]["net8.0"]),
                     "7000.0.0a23, an alpha", "nothing here is a claim about Android", "[run 1](https://github.com/o/r/actions/runs/1)",
                     "(twins 1.00×; reproduced)", "## Where CFE is as good or better",
                     "**CFE faster**: NOPE takes 1.33× CFE's time (twins 1.00×)", "Not measured by this suite",
                     "`ToString()`", "## Async: the task types' floors", "## Thread affinity"):
            self.assertIn(want, text)
        # the header derives what it says: no release named in advance
        self.assertNotIn("1.7.0", text)
        # #225 review (Neon N4): a page of CoreCLR only says what #221 publishes later, as a page with players does.
        self.assertIn("are not published here yet. {} Pending (#221): the timed players on a macOS arm64 workstation, "
                      "Unity 7 (7000.0.0a23, an alpha; CoreCLR and IL2CPP) and Unity 6 (6000.0.85f2; Mono and IL2CPP), "
                      "and Unity 7's code sizes.\n".format(H.PHASE_2B), text)
        self.assertNotIn("is a later phase of #86", text)
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), data, page), 0)
        with open(page, "a", encoding="utf-8") as fh:
            fh.write("edited by hand\n")
        with self.assertRaisesRegex(H.GateError, "differ from what the committed tables give"):
            quiet(H.page, argparse.Namespace(check=True), data, page)
        csv_text = read(os.path.join(data, H.SAMPLES_CSV), False)
        self.assertTrue(csv_text.startswith("framework,run,github_run,mode,process,row,sample,time_ns\n"))

    def test_a_withheld_comparison_that_leans_to_cfe_is_listed_with_its_reason_and_raw_ratio(self):
        def tweak(run):
            # P.enum.ok static: CFE's row is wide (median 15, minimum 11) and 1.33 times as fast: marked, raw 1.33x,
            # beyond its 27% spread. CFE allocates more, so only the raw ratio of 1 or more lists the comparison.
            run.set_time("cfe", "P.enum.ok.cfe.static", [15.0] * 4, [11.0] * 4)
            # P.enum.mixed capturing: CFE's row is wide (median 24, minimum 17, a 29% spread); raw 0.83x is within it.
            # CFE allocates more, so only "within its spread" lists the comparison.
            run.set_time("cfe", "P.enum.mixed.cfe.capturing", [24.0] * 4, [17.0] * 4)
            # P.string.mixed capturing: CFE faster (raw 1.33x), but the twins disagree (10 against 12)
            run.set_time("cfe", "P.string.mixed.hand", [12.0] * 4)
            run.set_time("cfe", "P.string.mixed.cfe.capturing", [15.0] * 4)
            # P.enum.fail: CFE allocates more, NOPE faster: no cell leans to CFE, so the comparison is not listed
            for r in run.verify["cfe"]["rows"]:
                if r["id"] in ("P.enum.fail.cfe.static", "P.enum.ok.cfe.static", "P.enum.mixed.cfe.capturing"):
                    r["alloc_b_op"], r["alloc_bytes"], r["alloc_bytes_again"] = 16, 64 * 1024 * 16, 64 * 1024 * 16
        text = self.page_of(self.publishable("1", tweak=tweak), self.publishable("2", tweak=tweak))
        line = self.cfe_line(text, "P.enum.ok", "CFE, static lambdas against NOPE, static lambdas")
        # "withheld" and "NOPE faster" read differently: the isolated cell is a published, reproduced NOPE lead
        self.assertIn("| withheld (marked), raw 1.33× | NOPE faster (0.67×) | NOPE less: NOPE 8, CFE 16 |", line)
        # a raw ratio below 1 within its own spread is not "NOPE ahead": it says so
        line = self.cfe_line(text, "P.enum.mixed", "CFE, capturing lambdas against NOPE, capturing lambdas")
        self.assertIn("| withheld (marked), raw 0.83×, within its ±29% spread: no lead either way | NOPE faster (0.67×) "
                      "| NOPE less: NOPE 8, CFE 16 |", line)
        line = self.cfe_line(text, "P.string.mixed", "CFE Result<T>, capturing lambdas against NOPE Result<T, string>, "
                                                     "capturing lambdas")
        self.assertIn("| withheld (processes disagree; twins 0.83×), raw 1.33× |", line)
        self.assertNotIn("| P.enum.fail | CFE, static lambdas", self.cfe_section(text))
        self.assertIn("| P.enum.fail | CFE, capturing lambdas", self.cfe_section(text))  # same B/op: listed
        # the affinity probes give a line of their own
        self.assertIn("CFE on Task resumed on the main thread in 20 of 20 trials", self.cfe_section(text))
        self.assertIn("NOPE on UniTask resumed off the main thread in 20 of 20 trials", self.cfe_section(text))

    def test_a_ratio_that_did_not_reproduce_is_shown_as_such_and_quoted_nowhere(self):
        text = self.page_of(self.publishable("1"), self.publishable("2", 1.2))
        tables = text.split("### NOPE's time over CFE's")[1]
        self.assertIn("| NOPE, static lambdas | CFE, static lambdas | not reproduced (moved more than 10%): 0.67× / 0.56× |",
                      tables)
        # in the CFE section it is withheld, not "NOPE faster"
        line = self.cfe_line(text, "P.enum.mixed", "CFE, static lambdas against NOPE, static lambdas")
        self.assertIn("| withheld (not reproduced, moved more than 10%: 0.67× / 0.56×), raw 0.67× |", line)

    def test_the_async_summary_says_where_the_lead_comes_from(self):
        def floor(run):
            # UniTask's floor 4 ns, Task's 10: NOPE 20 ns is 5 times its floor, CFE 60 ns 6 times its own
            for role in H.ROLES:
                for fam in ("A.completed", "A.suspended"):
                    run.set_time(role, fam + ".unitask.hand", [4.0] * 4)
                    run.isolated[role][fam + ".unitask.hand"] = [4.0] * 3
        text = self.page_of(self.publishable("1", tweak=floor), self.publishable("2", tweak=floor))
        self.assertIn("| net9.0 | A.completed | mixed | capturing | 0.33× (twins Task 1.00×, UniTask 1.00×; reproduced) "
                      "| 0.40× | 0.83× | 4.00; 10.0 | 16.0; 50.0 |", text)
        # By ratio the floor makes most of the lead (0.40 against 0.83); in ns it makes 6 of 40 ns: the views disagree
        self.assertIn("Of the 8 published, reproduced comparisons in which NOPE on UniTask is faster than CFE on Task, "
                      "the lead comes mostly from UniTask's lower floor in 0 when it is split in ns, and in 8 when it is "
                      "split by ratio", text)
        self.assertIn("net9.0 A.completed mixed, capturing lambdas: a 40.0 ns lead, 6.00 ns (15%) from the floors and "
                      "34.0 ns (85%) from the combinators", text)
        self.assertIn("Over all 8 rows of the table, published or not: in ns, NOPE's combinators add less time over "
                      "UniTask's floor than CFE's add over Task's in 8 rows (4 of 4 A.completed rows, where NOPE's add "
                      "34.0 ns less; 4 of 4 A.suspended rows, where NOPE's add 34.0 ns less); by ratio, NOPE takes a larger multiple of its own floor than CFE takes of its own in 0 rows. "
                      "The two views disagree in 0 rows", text)
        text = self.page_of(self.publishable("1"), self.publishable("2"))
        self.assertIn("mostly from UniTask's lower floor in 0 when it is split in ns, and in 0 when it is split by ratio",
                      text)

    def test_what_nope_adds_over_its_floor_is_said_both_ways(self):
        self.assertEqual(H.added_range([-26.0, -89.0, -41.0]), "26.0 to 89.0 ns less")
        self.assertEqual(H.added_range([13.0, 61.0]), "13.0 to 61.0 ns more")
        self.assertEqual(H.added_range([-5.0, 20.0, 3.0]), "from 5.00 ns less to 20.0 ns more")

    def test_page_check_refuses_committed_tables_of_two_cpu_models(self):
        data, page = os.path.join(self.tmp, "data"), os.path.join(self.tmp, "head-to-head.md")
        a, b = self.publishable("1"), self.publishable("2")
        self.write_tables(data, a, b)
        quiet(H.page, argparse.Namespace(check=False), data, page)
        b["environment"]["machine"]["cpu"] = "AMD EPYC 9V74 80-Core Processor"
        self.write_tables(data, a, b)  # committed by hand, past publish
        with self.assertRaisesRegex(H.GateError, "different CPUs"):
            quiet(H.page, argparse.Namespace(check=True), data, page)

    def test_run_1_must_be_the_earlier_run(self):
        with self.assertRaisesRegex(H.GateError, "run 1 must be the earlier run, dispatched before run 2"):
            H.check_publishable(self.publishable("2"), self.publishable("1"), CFG)
        H.check_publishable(self.publishable("1"), self.publishable("2"), CFG)

    def test_the_pair_is_the_first_cpu_model_to_reach_two_runs(self):
        epyc, xeon = "AMD EPYC 7763 64-Core Processor", "INTEL(R) XEON(R) PLATINUM 8573C"
        r1, r2, r3, r4 = (self.publishable(str(i), cpu=c) for i, c in ((1, epyc), (2, xeon), (3, xeon), (4, epyc)))
        H.check_selection(r2, r3, H.runs_record(r2, r3, [r1, r4]))
        # the EPYC pair is also a pair of one model, but the Xeon reached two runs first
        with self.assertRaisesRegex(H.GateError, "the rule picks runs 2 and 3 .*, not runs 1 and 4"):
            H.check_selection(r1, r4, H.runs_record(r1, r4, [r2, r3]))
        # a run with problems does not count
        bad = Run(os.path.join(self.tmp, "bad"))
        bad.env["github"]["run_id"] = "2"
        bad.env["machine"]["cpu"] = xeon
        bad.inspect["cfe"]["assemblies"][-1]["sha256"] = "f" * 64
        H.check_selection(r1, r4, H.runs_record(r1, r4, [H.analyse(bad.write(), CFG), r3]))
        # a run of another commit is not a run of this experiment
        other = self.publishable("5", cpu=xeon)
        other["environment"]["commit"] = "b" * 40
        with self.assertRaisesRegex(H.GateError, "run 5 .* is not a run dispatched on the published commit"):
            H.check_selection(r2, r3, H.runs_record(r2, r3, [r1, r4, other]))

    def test_publish_lists_every_run_and_what_other_cpu_models_say(self):
        epyc, xeon = "AMD EPYC 7763 64-Core Processor", "INTEL(R) XEON(R) PLATINUM 8573C"
        paths = {}
        for i, cpu, m in ((1, epyc, 15.0), (2, xeon, 25.0), (3, epyc, 15.0), (4, epyc, 15.0)):
            # M.mixed capturing: CFE at 15 ns on the EPYC (NOPE takes 1.33x), at 25 ns on the Xeon (0.80x)
            t = self.publishable(str(i), cpu=cpu, tweak=lambda run, m=m: run.set_time("cfe", "M.mixed.cfe.capturing",
                                                                                      [m] * 4))
            paths[i] = os.path.join(self.tmp, "t{}.json".format(i))
            with open(paths[i], "w", encoding="utf-8") as fh:
                H.dump(t, fh)
        data, page = os.path.join(self.tmp, "data"), os.path.join(self.tmp, "head-to-head.md")
        with self.assertRaisesRegex(H.GateError, "the rule picks runs 1 and 3 .*, not runs 1 and 4"):
            quiet(H.publish, argparse.Namespace(run1=paths[1], run2=paths[4], also=[paths[2], paths[3]]), data, page)
        # --also takes CoreCLR runs' tables only: players-frames' tables are refused as compare's and publish's runs
        # are, not with a KeyError (#209 review).
        frames = os.path.join(self.tmp, "frames-player-il2cpp-release.json")
        with open(frames, "w", encoding="utf-8") as fh:
            H.dump({"schema": 1, "suite": "head-to-head", "kind": "frames", "config": "il2cpp-release",
                    "frame_slice_ops": [1024, 4096], "families": []}, fh)
        with self.assertRaisesRegex(H.GateError, re.escape(frames) + " is not a CoreCLR or player run's tables"):
            quiet(H.publish, argparse.Namespace(run1=paths[1], run2=paths[3], also=[paths[2], frames]),
                  os.path.join(self.tmp, "refused"), page)
        self.assertFalse(os.path.exists(os.path.join(self.tmp, "refused")))
        quiet(H.publish, argparse.Namespace(run1=paths[1], run2=paths[3], also=[paths[2], paths[4]]), data, page)
        text = read(page, False)
        self.assertIn("[run 2](https://github.com/o/r/actions/runs/2) (Intel Xeon Platinum 8573C), not used", text)
        self.assertIn("[run 1](https://github.com/o/r/actions/runs/1) (AMD EPYC 7763), run 1, published on 2026-12-11",
                      text)
        others = ("runs 1 and 2 on AMD EPYC 7763; in the runs not used: Intel Xeon Platinum 8573C 0.80× (published in that run), AMD EPYC 7763 1.33× "
                  "(published in that run))")
        self.assertIn("| M.mixed | NOPE, capturing lambdas | CFE, capturing lambdas | 1.33× (twins 1.00×; reproduced; "
                      + others + " |", text)
        self.assertIn("**CFE faster**: NOPE takes 1.33× CFE's time (twins 1.00×; " + others, self.cfe_section(text))
        # a comparison that every run puts on the same side of 1 says nothing of them
        self.assertNotIn("0.67× (twins 1.00×; reproduced; in the runs", text)
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), data, page), 0)
        # a list of runs edited by hand is refused
        record = read(os.path.join(data, "coreclr-net9.0-runs.json"))
        record["runs"] = [r for r in record["runs"] if r["run_id"] != "2"] + [dict(record["runs"][1], run_id="0")]
        with open(os.path.join(data, "coreclr-net9.0-runs.json"), "w", encoding="utf-8") as fh:
            H.dump(record, fh)
        with self.assertRaises(H.GateError):
            quiet(H.page, argparse.Namespace(check=True), data, page)

    def test_a_ratio_that_run_2_puts_on_the_other_side_of_1_leans_to_cfe(self):
        def tweak(cfe_ns):
            def t(run):
                # P.enum.ok capturing: NOPE 20 ns; CFE 21 ns in run 1 (0.95x, published), 19 ns in run 2 (1.05x)
                run.set_time("cfe", "P.enum.ok.cfe.capturing", [cfe_ns] * 4)
                for r in run.verify["cfe"]["rows"]:  # CFE allocates more: only run 2's ratio can list it
                    if r["id"] == "P.enum.ok.cfe.capturing":
                        r["alloc_b_op"], r["alloc_bytes"], r["alloc_bytes_again"] = 16, 64 * 1024 * 16, 64 * 1024 * 16
            return t
        text = self.page_of(self.publishable("1", tweak=tweak(21.0)), self.publishable("2", tweak=tweak(19.0)))
        line = self.cfe_line(text, "P.enum.ok", "CFE, capturing lambdas against NOPE, capturing lambdas")
        self.assertIn("| withheld (not reproduced, on the other side of 1: 0.95× / 1.05×), raw 0.95× | NOPE faster (0.67×) "
                      "| NOPE less: NOPE 8, CFE 16 |", line)

    def test_two_numbers_of_passes_are_not_a_reproduction(self):
        a, b = self.publishable("1"), self.publishable("2")
        b["environment"]["passes"] = 2
        with self.assertRaisesRegex(H.GateError, "number of passes"):
            H.check_publishable(a, b, CFG)

    def test_a_local_run_is_not_published(self):
        a, b = self.publishable("1"), self.publishable("2")
        a["environment"]["event"] = "local"
        # A workstation publishes its player runs only (#86 phase 3b): CoreCLR's local runs stay refused.
        with self.assertRaisesRegex(H.GateError, "and a workstation's player runs \\(headtohead.py local\\): not other "
                                                 "local runs"):
            H.check_publishable(a, b, CFG)

    def test_a_pull_request_s_merge_commit_is_not_published(self):
        a, b = self.publishable("1"), self.publishable("2")
        b["environment"]["event"] = "pull_request"
        with self.assertRaisesRegex(H.GateError, "merge commit"):
            H.check_publishable(a, b, CFG)

    def test_the_reproduction_must_be_another_run(self):
        with self.assertRaisesRegex(H.GateError, "another run"):
            H.check_publishable(self.publishable("1"), self.publishable("1"), CFG)

    def test_another_attempt_of_the_same_run_is_not_a_reproduction(self):
        a, b = self.publishable("1"), self.publishable("1")
        b["environment"]["github"]["run_attempt"] = "2"
        with self.assertRaisesRegex(H.GateError, "not another attempt of it"):
            H.check_publishable(a, b, CFG)

    def test_two_commits_are_not_a_reproduction(self):
        a, b = self.publishable("1"), self.publishable("2")
        b["environment"]["commit"] = "b" * 40
        with self.assertRaisesRegex(H.GateError, "different commits"):
            H.check_publishable(a, b, CFG)
        with self.assertRaisesRegex(H.GateError, "different commits"):
            H.reproduction(a, b)

    def test_a_pull_request_s_head_is_the_measured_commit(self):
        a = self.publishable("1")
        a["environment"]["head"] = "c" * 40
        self.assertEqual(H.measured_commit(a), "c" * 40)

    def test_two_cpu_models_are_not_published_as_a_reproduction(self):
        a, b = self.publishable("1"), self.publishable("2")
        b["environment"]["machine"]["cpu"] = "AMD EPYC 9V74 80-Core Processor"
        with self.assertRaisesRegex(H.GateError, "different CPUs"):
            H.check_publishable(a, b, CFG)

    def test_a_run_with_problems_is_not_published(self):
        run = Run(os.path.join(self.tmp, "bad"))
        run.inspect["cfe"]["assemblies"][-1]["sha256"] = "f" * 64
        with self.assertRaisesRegex(H.GateError, "with problems"):
            H.check_publishable(H.analyse(run.write(), CFG), self.publishable("2"), CFG)

    def test_the_committed_page_matches_the_committed_tables(self):
        if not H.data_runs():
            self.skipTest("no tables committed yet")
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True)), 0)


# ---------------------------------------------------------------------------------------------------- the players

P = H.P
PLAYER_RUNTIME = {"name": "IL2CPP", "description": "Mono 6.13.0", "framework": "Unity 6000.0.85f2 IL2CPP player",
                  "os": "Linux 6.8", "arch": "X64", "processors": 4, "cpu": "AMD EPYC 7763", "gc": "incremental",
                  "configuration": "Release", "unity_version": "6000.0.85f2", "scripting_backend": "IL2CPP",
                  "player_config": "il2cpp-release", "il2cpp_compiler_configuration": "Release",
                  "il2cpp_code_generation": "OptimizeSpeed", "managed_stripping": "Minimal",
                  "editor_code_optimization": "Release", "development_build": False}
OPTIMIZED = "IgnoreSymbolStoreSequencePoints"
CFE_DLL = b"the netstandard2.0 asset"


def sha(data):
    return H.hashlib.sha256(data).hexdigest()


def player_cfg():
    """catalogue.json with the netstandard2.0 pin of the fake DLLs these tests write."""
    cfg = copy.deepcopy(FULL)
    cfg["cfe"]["dll_sha256"][H.PLAYER_CFE_ASSET] = sha(CFE_DLL)
    return cfg


class PlayerRun:
    """A synthetic run directory as headtohead.py players-run writes it (one IL2CPP Release run, frame-sliced)."""

    def __init__(self, root, passes=1, frames=H.PLAYER_FRAMES):
        self.dir, self.passes, self.frame_ops = root, passes, frames
        self.cfg = player_cfg()
        self.pcfg = H.built_catalogue(self.cfg, {d for v in PLAYER_DEFINES.values() for d in v.split(";")})
        build = lambda role: {"config": "il2cpp-release", "variant": CFG["variants"][role], "result": "Succeeded",
                              "variant_defines": PLAYER_DEFINES[role], "target": "StandaloneLinux64",
                              "unity_version": "6000.0.85f2", "regression_assemblies": [CFG["variants"][role]]}
        self.env = {
            "schema": 1, "suite": "head-to-head", "kind": H.PLAYER_KIND, "config": "il2cpp-release", "passes": passes,
            "quick": False, "frame_slice_ops": frames, "event": "workflow_dispatch", "date": "2026-12-11",
            "modes": {"verify": "done", "mixed": "done"},
            "machine": {"cpu": "AMD EPYC 7763", "cores": 4, "os": "Linux", "host": "GitHub-hosted ubuntu24", "ci": True},
            "commit": "a" * 40, "describe": "aaaaaaa x", "head": None, "changes": False, "nope_version": "1.6.0",
            "cfe": {"version": CFG["cfe"]["version"], "content_hash": CFG["cfe"]["content_hash"],
                    "asset": H.PLAYER_CFE_ASSET, "dll_sha256": sha(CFE_DLL), "player_dll_sha256": ["f" * 64]},
            "unity_packages": {"com.cysharp.unitask": "2.5.11"},
            "builds": {role: build(role) for role in H.ROLES}, "refused": None, "durations_s": {},
            "github": {"server_url": "https://github.com", "repository": "o/r", "run_id": "200", "run_attempt": "1"},
        }
        self.assemblies = {role: dict({n: OPTIMIZED for n in P.MEASURED_ASSEMBLIES},
                                      **{"NOPE.Regression." + CFG["variants"][role]: OPTIMIZED},
                                      **({H.CFE_ASSEMBLY: OPTIMIZED} if role == "cfe" else {})) for role in H.ROLES}
        # As player_manifest records it: {role: {path under the build directory: SHA-256}} (run 48761637547 holds 46
        # and 48 DLLs in an IL2CPP player's BackUpThisFolder). Each role's files differ, as each build has its define.
        self.env["managed"] = {role: {"regression_BackUpThisFolder_ButDontShipItWithYourGame/Managed/{}.dll".format(n):
                                      sha((role + n).encode()) for n in self.assemblies[role]} for role in H.ROLES}
        self.ids = {role: H.expected_ids(self.pcfg, role) for role in H.ROLES}
        self.frames = {}  # (role, mixed file name or "verify"): frame_slice_ops written, when not the run's
        # #86 phase 2b: the GC-off measurement (None: a run from before it; else {(role, id): (bytes, ops, collections,
        # mode)} overrides of the default 0 B for twins and 48 B/op for library rows), and the probes (None: before them;
        # else the state players-run recorded).
        self.gc_off = None
        # False: setting GarbageCollector.GCMode threw in every GC-off measurement, as in a WebGL player (#214).
        self.gc_mode = True
        self.calibration = {role: {"gc_off.none": 0, "gc_off.longs3": 48, "gc_off.refs3": 48, "gc_off.longs7x2": 160}
                            for role in H.ROLES}
        self.probe = None
        self.probe_error = None  # players-run's reason, when the probes did not run

    def runtime(self, role):
        return dict(PLAYER_RUNTIME, assemblies=self.assemblies[role])

    def write(self):
        os.makedirs(self.dir, exist_ok=True)
        for name in os.listdir(self.dir):
            os.remove(os.path.join(self.dir, name))

        def save(name, data):
            with open(os.path.join(self.dir, name), "w", encoding="utf-8") as fh:
                json.dump(data, fh)

        fam = H.family_of(self.cfg)
        save("environment.json", self.env)
        for role in H.ROLES:
            rows = [{"id": sid, "name": "", "kind": fam[sid]["kind"], "ops": 1024, "zero_allocation": False,
                     "checksum": FAMILY_SUM[fam[sid]["id"]], "checksum_stable": True, "alloc_calls": 256,
                     "alloc_collections": 0, "alloc_collections_again": 0,
                     "alloc_heap_growth_bytes": 0 if H.row_of(self.cfg)[sid]["library"] == "hand" else 4 * 262144,
                     "alloc_heap_growth_bytes_again": 0 if H.row_of(self.cfg)[sid]["library"] == "hand" else 4 * 262144}
                    for sid in self.ids[role]]
            verify = {"schema": 1, "mode": "verify", "runtime": self.runtime(role), "role": role,
                      "variant": CFG["variants"][role], "source": "x", "catalogue": list(self.ids[role]), "rows": rows,
                      "frame_slice_ops": self.frames.get((role, "verify"), self.frame_ops)}
            if self.gc_off is not None:
                def gc(bpo, ops=65536, collections=0, mode=True):
                    if not self.gc_mode:
                        bpo, ops, mode = 0, 0, False
                    return {"gc_off_drain_ops": 65536, "gc_off_drain_heap_growth_bytes": 4096, "gc_off_ops": ops,
                            "gc_off_heap_growth_bytes": int(bpo * ops), "gc_off_collections": collections,
                            "gc_off_mode": mode}
                verify["gc_off_rows"] = [dict(gc(*self.gc_off.get((role, sid), (
                    0 if H.row_of(self.cfg)[sid]["library"] == "hand" else 48,))), id=sid) for sid in self.ids[role]]
                verify["gc_off_calibration"] = [dict(gc(got), id=cid, name=cid, expected_bytes_per_op=expected)
                                                for cid, expected, got in (
                    (c, e, self.calibration[role][c]) for c, e in (("gc_off.none", 0), ("gc_off.longs3", 48),
                                                                    ("gc_off.refs3", 48), ("gc_off.longs7x2", 160)))]
            save("verify-{}.json".format(role), verify)
        if self.probe is not None:
            self.env["probe"] = self.probe
            if self.probe != "done":
                self.env["probe_error"] = self.probe_error or (
                    "the player exited with 1 writing probe-nope.json:\nTimeoutException")
            save("environment.json", self.env)
        if self.probe == "done":
            for role in H.ROLES:
                lib = "nope" if role == "nope" else "cfe"
                save("probe-{}.json".format(role), {
                    "schema": 1, "mode": "probe", "runtime": dict(PLAYER_RUNTIME, assemblies={}), "role": role,
                    "variant": CFG["variants"][role], "source": "x",
                    "main_thread_context": "UnityEngine.UnitySynchronizationContext", "main_thread_id": 1, "frames": 900,
                    "rows": [{"id": "hand.task.source", "source": "s", "code": "hand-written async Task", "off_main": 0,
                              "trials": 20},
                             {"id": lib + ".x", "source": "s", "code": lib, "off_main": 20, "trials": 20}]})
        for p, order, vorder, role in H.mixed_plan(self.passes):
            name = H.mixed_name(p, order, vorder, role)
            rows = [{"id": sid, "name": "", "kind": "sync", "ops": 1024, "zero_allocation": False,
                     "checksum": FAMILY_SUM[fam[sid]["id"]] if sid != H.CALIBRATION else 7,
                     "median_ns": base_time(sid), "min_ns": base_time(sid) * 0.97, "p90_ns": base_time(sid) * 1.05,
                     "calls_per_round": 100} for sid in self.ids[role] + [H.CALIBRATION]]
            save(name, {"schema": 1, "mode": "mixed", "runtime": self.runtime(role), "role": role,
                        "variant": CFG["variants"][role], "source": "x", "order": order, "variant_order": vorder,
                        "pass": p, "warmup_ms": 300, "pause_ms": 250, "rounds": 15, "round_ms": 10, "rows": rows,
                        "frame_slice_ops": self.frames.get((role, name), self.frame_ops)})
        return self.dir


class PlayerTablesTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-players-")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.run_ = PlayerRun(os.path.join(self.tmp, "run"))

    def analyse(self):
        return H.analyse_player(self.run_.write(), self.run_.cfg)

    def assertProblem(self, pattern):
        problems = self.analyse()["problems"]
        self.assertTrue(any(re.search(pattern, p) for p in problems), "no problem matches {!r} in {}".format(pattern, problems))

    def test_a_good_run_has_tables_without_cfes_valuetask_rows(self):
        t = self.analyse()
        self.assertEqual(t["problems"], [])
        valuetask = [r["id"] for f in CFG["families"] for r in f["rows"] if r.get("define") == "H2H_CFE_VALUETASK"]
        self.assertTrue(valuetask)
        self.assertEqual(t["environment"]["left_out"], valuetask)
        ids = {r["id"] for f in t["families"] for r in f["rows"]}
        self.assertFalse(ids & set(valuetask))
        self.assertIn("A.completed.valuetask.hand", ids)  # the twins run in both players
        rows = {r["id"]: r for f in t["families"] for r in f["rows"]}
        # #82's reference pipeline: NOPE's UniTask rows over the hand-written UniTask twin, in the same process.
        self.assertEqual(rows["A.completed.unitask.nope.static"]["hand"], "A.completed.unitask.hand")
        self.assertAlmostEqual(rows["A.completed.unitask.nope.static"]["vs_hand"]["mixed"]["ratio"], 2.0)
        self.assertEqual(rows["A.completed.unitask.hand"]["alloc"]["nope"]["verdict"], "0 B")
        self.assertEqual(rows["A.completed.unitask.nope.static"]["alloc"]["nope"]["b_op"], 4.0)
        comps = [(c["nope"], c["cfe"]) for f in t["families"] for c in f["comparisons"]]
        self.assertFalse([c for c in comps if "valuetask" in c[1]])
        self.assertIn(("A.completed.unitask.nope.static", "A.completed.task.cfe.static"), comps)
        text = H.player_markdown(t)
        self.assertIn("## Unity 6000.0.85f2 IL2CPP (Release, OptimizeSpeed, stripping Minimal) player (il2cpp-release)",
                      text)
        self.assertIn("at most {} operations per frame".format(H.PLAYER_FRAMES), text)
        self.assertIn("[run 200](https://github.com/o/r/actions/runs/200)", text)
        self.assertIn("Not in the players: " + ", ".join(valuetask), text)
        self.assertIn(H.PHASE_2B, text)
        self.assertIn("| hand-written async UniTask | nope | 0 B |", text.replace(rows["A.completed.unitask.hand"]["label"],
                                                                                 "hand-written async UniTask"))
        self.assertIn("~4 B/op", text)

    def test_a_row_the_build_left_out_must_not_be_registered(self):
        self.run_.ids["cfe"] = H.expected_ids(self.run_.cfg, "cfe")  # the net8.0 catalogue: ValueTask rows registered
        self.assertProblem(r"the cfe variant registers \d+, but catalogue.json lists \d+ for it; not in catalogue.json "
                           r"A.completed.valuetask.cfe.capturing")

    def test_every_process_runs_frame_sliced_as_the_run(self):
        self.run_.frames[("cfe", H.mixed_name(1, "reversed", "cfe-first", "cfe"))] = None
        self.assertProblem(r"mixed-reversed-cfe-first-p1-cfe.json: ran with frame_slice_ops None, the run with "
                           + str(H.PLAYER_FRAMES))
        self.run_.frames = {("nope", "verify"): 64}
        self.assertProblem(r"verify-nope.json: ran with frame_slice_ops 64")

    def test_cfe_is_measured_in_cfes_processes_only(self):
        del self.run_.assemblies["cfe"][H.CFE_ASSEMBLY]
        self.assertProblem(r"verify-cfe.json: CSharpFunctionalExtensions is not listed, so its optimization is not "
                           r"confirmed")
        self.run_.assemblies["cfe"][H.CFE_ASSEMBLY] = OPTIMIZED
        self.run_.assemblies["nope"][H.CFE_ASSEMBLY] = OPTIMIZED
        self.assertProblem(r"verify-nope.json: CSharpFunctionalExtensions is listed but the nope process does not "
                           r"measure it")

    def test_an_unoptimized_assembly_is_refused(self):
        self.run_.assemblies["cfe"][H.CFE_ASSEMBLY] = "Default, DisableOptimizations"
        self.assertProblem(r"CSharpFunctionalExtensions is not known to be optimized")

    def test_another_cfe_than_the_pin_is_refused(self):
        self.run_.env["cfe"]["dll_sha256"] = "e" * 64
        self.assertProblem(r"the players' CFE DLL is the netstandard2.0 asset with SHA-256 e{64}, but catalogue.json pins")
        self.run_.env["cfe"]["dll_sha256"] = sha(CFE_DLL)
        self.run_.env["cfe"]["version"] = "3.6.0"
        self.assertProblem(r"the players were set up with CFE 3.6.0")

    def test_the_configuration_and_quick_settings(self):
        self.run_.env["quick"] = True
        self.assertProblem(r"--quick settings")
        self.run_.env["quick"] = False
        self.run_.env["config"] = "mono"
        self.assertProblem(r"verify-nope.json: player_config is 'il2cpp-release', but the mono configuration is 'mono'")

    def test_a_run_that_did_not_finish_or_was_refused_is_not_read(self):
        self.run_.env["modes"]["mixed"] = "failed"
        with self.assertRaisesRegex(H.GateError, "mixed mode of the il2cpp-release player run did not finish"):
            self.analyse()
        self.run_.env["refused"] = "NOPE.Regression.H2HCfe was compiled without optimization"
        with self.assertRaisesRegex(H.GateError, "refused to report: NOPE.Regression.H2HCfe"):
            self.analyse()
        self.run_.env["kind"] = "player"
        with self.assertRaisesRegex(H.GateError, "not the environment of a head-to-head player run"):
            self.analyse()

    def test_the_catalogue_keeps_a_row_whose_define_the_players_have(self):
        ids = {r["id"] for f in H.built_catalogue(FULL, set(H.ROW_DEFINES))["families"] for r in f["rows"]}
        self.assertEqual(ids, set(H.row_of(FULL)))
        coreclr = {r["id"] for f in H.built_catalogue(FULL, {"H2H_CFE_VALUETASK"})["families"] for r in f["rows"]}
        self.assertEqual(coreclr, set(H.row_of(CFG)))
        self.assertEqual(sorted(set(H.row_of(FULL)) - coreclr),
                         sorted(r["id"] for f in FULL["families"] for r in f["rows"] if r.get("define") == "H2H_AWAITABLE"))


class CfeLatestTests(unittest.TestCase):
    """#213: cfe-latest against a mocked NuGet. Exit 0: the pin is NuGet's newest stable version; 1: it is not; 2:
    NuGet could not be read or named no stable version, which the release tooling reports as unknown, never a pass.
    Before #213 a NuGet error was a traceback with exit 1, the same exit as a newer version."""

    CFG = {"cfe": {"package": "CSharpFunctionalExtensions", "version": "3.7.0"}}
    URL = "https://api.nuget.org/v3-flatcontainer/csharpfunctionalextensions/index.json"

    def cfe_latest(self, answer):
        def urlopen(url, timeout):
            self.assertEqual((url, timeout), (self.URL, 30))
            if isinstance(answer, BaseException):
                raise answer
            return io.BytesIO(answer if isinstance(answer, bytes) else json.dumps(answer).encode())
        with mock.patch.object(H, "load_catalogue", return_value=self.CFG), \
                mock.patch.object(H.urllib.request, "urlopen", urlopen), \
                contextlib.redirect_stdout(io.StringIO()) as out:
            code = H.main(["cfe-latest"])
        return code, out.getvalue()

    def test_current_and_newer(self):
        self.assertEqual(self.cfe_latest({"versions": ["3.6.0", "3.7.0", "3.8.0-preview.1"]}),
                         (0, "CFE on NuGet: 3.7.0; pinned: 3.7.0\n"))
        self.assertEqual(self.cfe_latest({"versions": ["3.7.0", "3.10.0", "3.9.0", "4.0.0-rc.1"]}),
                         (1, "CFE on NuGet: 3.10.0; pinned: 3.7.0 (update Directory.Packages.props, restore, then "
                             "cfe-pin)\n"))

    def test_versions_must_be_a_list_of_version_strings(self):
        # The review of #246: a dict or a string of versions iterated too, non-strings were skipped, int() took "+3",
        # "3_8", a trailing newline and non-ASCII digits, and JSON nested too deeply escaped as RecursionError (exit 1).
        cases = {"a dict": {"versions": {"3.7.0": "anything"}}, "a string": {"versions": "3"},
                 "non-strings": {"versions": [123, None, "3.7.0"]}, "a newline": {"versions": ["3.7.0", "3.8.0\n"]},
                 "a plus": {"versions": ["3.7.0", "+3.8.0"]}, "an underscore": {"versions": ["3.7.0", "3_8.0"]},
                 "Arabic-Indic digits": {"versions": ["3.7.0", "\u0663.\u0668.\u0660"]},
                 "a space": {"versions": ["3.7.0", " 3.8.0"]}, "one number": {"versions": ["3"]},
                 # A million levels: RecursionError on Python 3.12 (recursion limit) and 3.15 (C stack guard) alike.
                 "nested too deeply": b'{"versions": ' + b"[" * 1000000 + b"]" * 1000000 + b"}"}
        for name, answer in cases.items():
            with self.subTest(name):
                code, out = self.cfe_latest(answer)
                self.assertEqual(code, 2, out)
                self.assertTrue(out.startswith("CFE on NuGet: unknown ({} could not be read: ".format(self.URL)), out)
                self.assertEqual(len(out.splitlines()), 1, out)
        self.assertEqual(self.cfe_latest({"versions": ["3.7.0", "3.7.0.1", "4.0.0-rc.1"]}),  # NuGet's 4-part versions
                         (1, "CFE on NuGet: 3.7.0.1; pinned: 3.7.0 (update Directory.Packages.props, restore, then "
                             "cfe-pin)\n"))

    def test_nuget_out_of_reach_or_unreadable_is_unknown(self):
        import http.client
        import socket
        import urllib.error
        http_error = urllib.error.HTTPError(self.URL, 503, "Service Unavailable", {}, None)
        self.addCleanup(http_error.close)  # a file-like object: -W error::ResourceWarning
        cases = {"no network": urllib.error.URLError("[Errno 8] nodename nor servname provided, or not known"),
                 "a timeout": socket.timeout("timed out"),
                 "an HTTP error": http_error,
                 "a cut connection": http.client.IncompleteRead(b"{"),
                 "not JSON": b"<html>maintenance</html>",
                 "no versions": {"data": []},
                 "not an object": ["3.7.0"],
                 "no stable version": {"versions": ["3.8.0-rc.1"]},
                 "an empty list": {"versions": []},
                 "not X.Y.Z": {"versions": ["latest"]}}
        for name, answer in cases.items():
            with self.subTest(name):
                code, out = self.cfe_latest(answer)
                self.assertEqual(code, 2, out)
                self.assertTrue(out.startswith("CFE on NuGet: unknown ({} could not be read: ".format(self.URL)), out)
                self.assertTrue(out.endswith("); pinned: 3.7.0\n"), out)
                self.assertEqual(len(out.splitlines()), 1, out)


class PlayerBuildTests(unittest.TestCase):
    """players-setup's CFE DLL, the post-build check, players-run's plan."""

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-players-")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.cfg = player_cfg()

    def write(self, path, data=b"x"):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as fh:
            fh.write(data if isinstance(data, bytes) else json.dumps(data).encode())

    def cache(self, dll=CFE_DLL, content_hash=None, net8=None):
        folder = os.path.join(self.tmp, "nuget", "csharpfunctionalextensions", CFG["cfe"]["version"])
        self.write(os.path.join(folder, ".nupkg.metadata"), {"contentHash": content_hash or CFG["cfe"]["content_hash"]})
        self.write(os.path.join(folder, "lib", H.PLAYER_CFE_ASSET, "CSharpFunctionalExtensions.dll"), dll)
        if net8 is not None:
            self.write(os.path.join(folder, "lib", "net8.0", "CSharpFunctionalExtensions.dll"), net8)
        return os.path.join(self.tmp, "nuget")

    def test_unity_7s_cfe_dll_is_the_net8_asset_of_the_cache_as_catalogue_json_pins_it(self):
        # #218 review (Neon N6: M05, M27): the asset's own folder and its own SHA-256; (N4) an asset the catalogue does
        # not pin is refused even when the cache has no such file either.
        net8 = b"the net8.0 asset"
        self.cfg["cfe"]["dll_sha256"]["net8.0"] = sha(net8)
        with mock.patch.object(H, "nuget_cache", return_value=self.cache(net8=net8)):
            self.assertTrue(H.player_cfe_dll(self.cfg, "net8.0").endswith(os.path.join(
                "lib", "net8.0", "CSharpFunctionalExtensions.dll")))
        with mock.patch.object(H, "nuget_cache", return_value=self.cache(net8=CFE_DLL)):
            with self.assertRaisesRegex(H.GateError, "but catalogue.json pins {} for the net8.0 asset".format(sha(net8))):
                H.player_cfe_dll(self.cfg, "net8.0")
        shutil.rmtree(os.path.join(self.tmp, "nuget"))
        del self.cfg["cfe"]["dll_sha256"]["net8.0"]
        with mock.patch.object(H, "nuget_cache", return_value=self.cache()):
            with self.assertRaisesRegex(H.GateError, "SHA-256 None, but catalogue.json pins None for the net8.0 asset"):
                H.player_cfe_dll(self.cfg, "net8.0")

    def test_cfes_dll_comes_from_the_locked_package_in_the_cache(self):
        with mock.patch.object(H, "nuget_cache", return_value=self.cache()):
            self.assertTrue(H.player_cfe_dll(self.cfg).endswith(os.path.join("lib", "netstandard2.0",
                                                                             "CSharpFunctionalExtensions.dll")))
        with mock.patch.object(H, "nuget_cache", return_value=self.cache(dll=b"another build")):
            with self.assertRaisesRegex(H.GateError, "but catalogue.json pins {} for the netstandard2.0 asset".format(
                    sha(CFE_DLL))):
                H.player_cfe_dll(self.cfg)
        with mock.patch.object(H, "nuget_cache", return_value=self.cache(content_hash="other")):
            with self.assertRaisesRegex(H.GateError, "another content hash"):
                H.player_cfe_dll(self.cfg)
        with mock.patch.object(H, "nuget_cache", return_value=os.path.join(self.tmp, "empty")):
            with self.assertRaisesRegex(H.GateError, "restore the CFE variant with --locked-mode first"):
                H.player_cfe_dll(self.cfg)

    def project(self, plugin=CFE_DLL, resolved="2.5.11"):
        project = os.path.join(self.tmp, "Unity")
        self.write(os.path.join(project, "Assets", "Regression", "Plugins", "CSharpFunctionalExtensions",
                                "CSharpFunctionalExtensions.dll"), plugin)
        manifest = P.unity_manifest(list(H.PLAYER_PACKAGES))
        self.write(os.path.join(project, "Packages", "manifest.json"), manifest)
        self.write(os.path.join(project, "Packages", "packages-lock.json"),
                   {"dependencies": {n: {"version": resolved, "source": "registry"} for n in manifest["dependencies"]}})
        return project

    def builds(self, config="mono", cfe_in_player=CFE_DLL, cfe_in_nope=False, unity_version="6000.0.85f2"):
        builds = os.path.join(self.tmp, "Builds")
        shutil.rmtree(builds, True)
        managed = "regression_Data/Managed" if config == "mono" else \
            "regression_BackUpThisFolder_ButDontShipItWithYourGame/Managed"
        for role in H.ROLES:
            variant = CFG["variants"][role]
            d = os.path.join(builds, variant)
            for name in list(P.MEASURED_ASSEMBLIES) + ["NOPE.Regression." + variant, "mscorlib"] + (
                    [H.CFE_ASSEMBLY] if role == "cfe" or cfe_in_nope else []):
                self.write(os.path.join(d, managed, name + ".dll"),
                           cfe_in_player if name == H.CFE_ASSEMBLY else name.encode())
            self.write(os.path.join(d, "regression.x86_64"))
            self.write(os.path.join(d, "build.txt"), "config={}\nvariant={}\nresult=Succeeded\ntarget=StandaloneLinux64\n"
                       "executable=regression.x86_64\nvariant_defines=NOPE_UNITASK\nunity_version={}\n".format(
                           config, variant, unity_version).encode())
        return builds

    def dirs(self, builds):
        return {role: os.path.join(builds, CFG["variants"][role]) for role in H.ROLES}

    def test_the_post_build_check(self):
        unitask = P.unity_manifest(list(H.PLAYER_PACKAGES))["dependencies"]["com.cysharp.unitask"]
        project = self.project(resolved=unitask)
        m = H.player_manifest(self.cfg, "mono", project, self.dirs(self.builds()))
        self.assertEqual(m["cfe"]["dll_sha256"], sha(CFE_DLL))
        self.assertEqual(m["cfe"]["player_dll_sha256"], [sha(CFE_DLL)])
        self.assertEqual(m["unity_packages"], {"com.cysharp.unitask": unitask})
        self.assertIn("regression_Data/Managed/UniTask.dll", m["managed"]["nope"])
        # IL2CPP holds the linker's copy of CFE: recorded, not refused. A Mono player holds the DLL as it is.
        m = H.player_manifest(self.cfg, "il2cpp-release", project, self.dirs(self.builds("il2cpp-release", b"linked")))
        self.assertEqual(m["cfe"]["player_dll_sha256"], [sha(b"linked")])
        with self.assertRaisesRegex(H.GateError, "the Mono player's CSharpFunctionalExtensions.dll differs"):
            H.player_manifest(self.cfg, "mono", project, self.dirs(self.builds("mono", b"linked")))
        with self.assertRaisesRegex(H.GateError, "the nope player holds CSharpFunctionalExtensions"):
            H.player_manifest(self.cfg, "mono", project, self.dirs(self.builds(cfe_in_nope=True)))

    def test_the_post_build_check_refuses_another_project(self):
        builds = self.dirs(self.builds())
        unitask = P.unity_manifest(list(H.PLAYER_PACKAGES))["dependencies"]["com.cysharp.unitask"]
        with self.assertRaisesRegex(H.GateError, "the project's CSharpFunctionalExtensions.dll has SHA-256"):
            H.player_manifest(self.cfg, "mono", self.project(plugin=b"another", resolved=unitask), builds)
        with self.assertRaisesRegex(H.GateError, "resolved com.cysharp.unitask 0.0.1, but its manifest.json asks for"):
            H.player_manifest(self.cfg, "mono", self.project(resolved="0.0.1"), builds)
        project = self.project(resolved=unitask)
        self.write(os.path.join(project, "Packages", "manifest.json"), {"dependencies": {"com.unity.modules.ai": "1.0.0"}})
        with self.assertRaisesRegex(H.GateError, "is not the one players-setup writes"):
            H.player_manifest(self.cfg, "mono", project, builds)

    def test_the_build_toolchain_a_builder_adds_is_recorded(self):
        # game-ci adds Unity's Linux toolchain to manifest.json (run 48649304149); nothing else may change.
        builds = self.dirs(self.builds())
        manifest = P.unity_manifest(list(H.PLAYER_PACKAGES))
        unitask = manifest["dependencies"]["com.cysharp.unitask"]
        project = self.project(resolved=unitask)
        for extra, ok in (("com.unity.toolchain.linux-x86_64", True), ("com.unity.ai.navigation", False)):
            with self.subTest(extra=extra):
                changed = dict(manifest, dependencies=dict(manifest["dependencies"], **{extra: "2.0.11"}))
                self.write(os.path.join(project, "Packages", "manifest.json"), changed)
                self.write(os.path.join(project, "Packages", "packages-lock.json"), {"dependencies": {
                    "com.cysharp.unitask": {"version": unitask}, extra: {"version": "2.0.11"}}})
                if ok:
                    m = H.player_manifest(self.cfg, "mono", project, builds)
                    self.assertEqual(m["build_toolchain"], [extra])
                    self.assertEqual(m["unity_packages"][extra], "2.0.11")
                else:
                    with self.assertRaisesRegex(H.GateError, "is not the one players-setup writes"):
                        H.player_manifest(self.cfg, "mono", project, builds)

    def test_players_run_runs_the_documented_plan_frame_sliced(self):
        unitask = P.unity_manifest(list(H.PLAYER_PACKAGES))["dependencies"]["com.cysharp.unitask"]
        project, builds = self.project(resolved=unitask), self.builds()
        commands = []

        def process(cmd, log, out_file, timeout=None):
            commands.append(cmd)
            return 0.0

        out = os.path.join(self.tmp, "run")
        args = argparse.Namespace(config="mono", project=project, builds=builds, out=out, passes=1, frames=1024,
                                  quick=False, launcher=None, chrome=None)
        with mock.patch.object(P, "player_process", process), mock.patch.object(H, "load_catalogue",
                                                                                return_value=self.cfg):
            self.assertEqual(quiet(H.players_run, args), 0)
        arg = lambda cmd, name: cmd[cmd.index(name) + 1]
        timed, probes = commands[:-2], commands[-2:]
        self.assertEqual([(arg(c, "-regressionMode"), arg(c, "-regressionRole")) for c in timed[:2]],
                         [("verify", "nope"), ("verify", "cfe")])
        self.assertEqual([os.path.basename(arg(c, "-regressionOut")) for c in timed[2:]],
                         [H.mixed_name(*k) for k in H.mixed_plan(1)])
        self.assertTrue(all(arg(c, "-regressionFrames") == "1024" for c in timed))
        self.assertTrue(all(c[0].startswith(os.path.join(builds, CFG["variants"][arg(c, "-regressionRole")]))
                            for c in timed))
        # The probes on the players' main thread come last (#86 phase 2b): this suite's mode, no regression option.
        self.assertEqual([(arg(c, "-headToHeadMode"), arg(c, "-headToHeadRole"), os.path.basename(arg(c, "-headToHeadOut")))
                          for c in probes], [("probe", "nope", "probe-nope.json"), ("probe", "cfe", "probe-cfe.json")])
        self.assertFalse(any(a.startswith("-regression") for c in probes for a in c))
        self.assertTrue(all(c[0].startswith(os.path.join(builds, CFG["variants"][arg(c, "-headToHeadRole")]))
                            for c in probes))
        env = read(os.path.join(out, "environment.json"))
        self.assertEqual((env["kind"], env["frame_slice_ops"], env["modes"]), (H.PLAYER_KIND, 1024,
                                                                               {"verify": "done", "mixed": "done"}))
        self.assertEqual(env["probe"], "done")
        self.assertEqual(env["cfe"]["dll_sha256"], sha(CFE_DLL))
        self.assertEqual(env["builds"]["cfe"]["regression_assemblies"], ["H2HCfe"])
        self.assertEqual((env["unity_packages"], env["build_toolchain"]), ({"com.cysharp.unitask": unitask}, {}))
        # The SHA-256 of every DLL of both players, by role: what players-frames compares (#209 review), and what the
        # report reads back.
        self.assertEqual(env["managed"], {role: H.managed_files(d) for role, d in self.dirs(builds).items()})
        self.assertIn("regression_Data/Managed/UniTask.dll", env["managed"]["cfe"])
        self.assertEqual(H.read_player_run(out, self.cfg)["managed"], env["managed"])
        # #86 phase 3b: when the run started and ended (UTC), and the machine's load average from start to end.
        self.assertRegex(env["started"], r"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$")
        self.assertGreaterEqual(env["finished"], env["started"])
        self.assertEqual(env["load"]["interval_s"], H.LOAD_INTERVAL_S)
        self.assertGreaterEqual(len(env["load"]["samples"]), 2)
        self.assertTrue(all(len(x) == 2 and x[1] >= 0 for x in env["load"]["samples"]), env["load"])
        args.frames = 0
        with self.assertRaisesRegex(H.GateError, "--frames takes a number of operations per frame"):
            H.players_run(args)
        # #218 review (Neon N6: M14): a run that fails in mixed mode keeps when it ended and the load meanwhile.
        args.frames = 1024

        def crash(cmd, log, out_file, timeout=None):
            if "mixed" in cmd:
                raise H.GateError("the player crashed")
            return 0.0
        with mock.patch.object(P, "player_process", crash), mock.patch.object(H, "load_catalogue",
                                                                              return_value=self.cfg):
            with self.assertRaisesRegex(H.GateError, "the player crashed"):
                quiet(H.players_run, args)
        env = read(os.path.join(out, "environment.json"))
        self.assertEqual(env["modes"], {"verify": "done", "mixed": "failed"})
        # Read from the failed run's own record, before another run writes over it (#218 delta review, Neon B3).
        self.assertRegex(env["finished"] or "", r"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$")
        self.assertGreaterEqual(env["finished"], env["started"])
        self.assertGreaterEqual(len(env["load"]["samples"]), 2)
        # #218 review (Neon B3): players-run's "changes" is tree_changes(), every input of the players.
        for changed in (False, True):
            with mock.patch.object(P, "player_process", lambda *a, **k: 0.0), \
                    mock.patch.object(H, "load_catalogue", return_value=self.cfg), \
                    mock.patch.object(H, "tree_changes", return_value=changed):
                quiet(H.players_run, args)
            self.assertIs(read(os.path.join(out, "environment.json"))["changes"], changed)

    def test_players_run_checks_unity_7s_players_against_cfes_net8_asset(self):
        # #86 phase 3b: Unity 7 loads CFE's net8.0 asset, and its CoreCLR player is not stripped: it holds that DLL as
        # it is. Which asset applies comes from the players' build.txt, so both must come from one Editor.
        net8 = b"the net8.0 asset"
        self.cfg["cfe"]["dll_sha256"]["net8.0"] = sha(net8)
        unitask = P.unity_manifest(list(H.PLAYER_PACKAGES))["dependencies"]["com.cysharp.unitask"]
        project = self.project(plugin=net8, resolved=unitask)
        out = os.path.join(self.tmp, "run")

        def run(builds):
            args = argparse.Namespace(config="unity7-coreclr", project=project, builds=builds, out=out, passes=1,
                                      frames=4096, quick=False, launcher=None, chrome=None)
            with mock.patch.object(P, "player_process", lambda *a, **k: 0.0), \
                    mock.patch.object(H, "load_catalogue", return_value=self.cfg):
                return quiet(H.players_run, args)

        builds = self.builds(config="unity7-coreclr", cfe_in_player=net8, unity_version="7000.0.0a23")
        self.assertEqual(run(builds), 0)
        env = read(os.path.join(out, "environment.json"))
        self.assertEqual(env["config"], "unity7-coreclr")
        self.assertEqual({k: env["cfe"][k] for k in ("asset", "dll_sha256", "player_dll_sha256")},
                         {"asset": "net8.0", "dll_sha256": sha(net8), "player_dll_sha256": [sha(net8)]})
        with self.assertRaisesRegex(H.GateError, "the CoreCLR player's CSharpFunctionalExtensions.dll differs from the "
                                                 "project's"):
            run(self.builds(config="unity7-coreclr", cfe_in_player=b"linked", unity_version="7000.0.0a23"))
        # Unity 6's asset in a Unity 7 project: the project was set up for another Editor.
        with self.assertRaisesRegex(H.GateError, "catalogue.json pins {} for CFE {}'s net8.0 asset".format(
                sha(net8), CFG["cfe"]["version"])):
            self.project(plugin=CFE_DLL, resolved=unitask)
            run(self.builds(config="unity7-coreclr", cfe_in_player=CFE_DLL, unity_version="7000.0.0a23"))
        self.project(plugin=net8, resolved=unitask)
        builds = self.builds(config="unity7-coreclr", cfe_in_player=net8, unity_version="7000.0.0a23")
        nope_txt = os.path.join(builds, CFG["variants"]["nope"], "build.txt")
        with open(nope_txt, encoding="utf-8") as fh:
            text = fh.read()
        with open(nope_txt, "w", encoding="utf-8") as fh:
            fh.write(text.replace("unity_version=7000.0.0a23", "unity_version=6000.0.85f2"))
        with self.assertRaisesRegex(H.GateError, "the two players were built by Unity 6000.0.85f2 and 7000.0.0a23: one "
                                                 "Editor builds both"):
            run(builds)



class PlayerReviewTests(unittest.TestCase):
    """PR #205's reviews: the launcher, the post-build check's refusals, the tables' single-run status, notes, floors and
    heap growth, IL2CPP's A.suspended, and the records the report trusts."""

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-players-")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.build = PlayerBuildTests("test_the_post_build_check")
        self.build.tmp, self.build.cfg = self.tmp, player_cfg()
        self.unitask = P.unity_manifest(list(H.PLAYER_PACKAGES))["dependencies"]["com.cysharp.unitask"]

    def players_run(self, launcher):
        project, builds = self.build.project(resolved=self.unitask), self.build.builds()
        commands = []

        def process(cmd, log, out_file, timeout=None):
            commands.append(cmd)
            return 0.0

        out = os.path.join(self.tmp, "run")
        args = argparse.Namespace(config="mono", project=project, builds=builds, out=out, passes=1,
                                  frames=H.PLAYER_FRAMES, quick=False, launcher=launcher, chrome=None)
        with mock.patch.object(P, "player_process", process), mock.patch.object(H, "load_catalogue",
                                                                                return_value=self.build.cfg):
            self.assertEqual(quiet(H.players_run, args), 0)
        return commands, read(os.path.join(out, "environment.json")), builds

    def test_players_run_prefixes_every_process_with_the_launcher(self):
        commands, env, builds = self.players_run("xvfb-run --auto-servernum")
        self.assertEqual(len(commands), 2 + 8 + 2)
        for cmd in commands:
            self.assertEqual(cmd[:2], ["xvfb-run", "--auto-servernum"])
            self.assertTrue(cmd[2].startswith(builds) and cmd[2].endswith("regression.x86_64"), cmd[2])
            self.assertEqual(cmd[3], "-batchmode")
        self.assertEqual(env["launcher"], "xvfb-run --auto-servernum")
        commands, env, builds = self.players_run(None)
        self.assertTrue(all(cmd[0].startswith(builds) for cmd in commands))
        self.assertIsNone(env["launcher"])

    def builds_without(self, role, name):
        builds = self.build.builds()
        for path in glob.glob(os.path.join(builds, CFG["variants"][role], "**", name + ".dll"), recursive=True):
            os.remove(path)
        return self.build.dirs(builds)

    def test_the_post_build_check_refuses_a_player_without_what_it_measures(self):
        project = self.build.project(resolved=self.unitask)
        with self.assertRaisesRegex(H.GateError, "the cfe player does not hold CSharpFunctionalExtensions"):
            H.player_manifest(self.build.cfg, "mono", project, self.builds_without("cfe", H.CFE_ASSEMBLY))
        for name in ("UniTask", "NOPE.Regression.Harness"):
            for role in H.ROLES:
                with self.subTest(name=name, role=role):
                    with self.assertRaisesRegex(H.GateError, "{} is missing from the {} player".format(name, role)):
                        H.player_manifest(self.build.cfg, "mono", project, self.builds_without(role, name))
        self.assertIn("UniTask", P.MEASURED_ASSEMBLIES)
        self.assertIn("NOPE.Regression.Harness", P.MEASURED_ASSEMBLIES)
        os.remove(os.path.join(project, "Packages", "packages-lock.json"))
        with self.assertRaisesRegex(H.GateError, "resolved com.cysharp.unitask None, but its manifest.json asks for"):
            H.player_manifest(self.build.cfg, "mono", project, self.build.dirs(self.build.builds()))

    def tables(self, mono=False):
        run = PlayerRun(os.path.join(self.tmp, "tables"))
        if mono:
            run.env["config"] = "mono"
            run.env["cfe"]["player_dll_sha256"] = [sha(CFE_DLL)]
            for role in H.ROLES:
                run.env["builds"][role]["config"] = "mono"
            runtime = dict(PLAYER_RUNTIME, name="Mono", framework="Unity 6000.0.85f2 Mono player", scripting_backend="Mono",
                           player_config="mono", il2cpp_compiler_configuration=None, il2cpp_code_generation=None)
            run.runtime = lambda role: dict(runtime, assemblies=run.assemblies[role])
        t = H.analyse_player(run.write(), run.cfg)
        self.assertEqual(t["problems"], [])
        return t

    def test_every_table_says_it_is_one_run_with_notes_floors_and_heap_growth(self):
        for mono in (False, True):
            with self.subTest(mono=mono):
                t = self.tables(mono)
                text = H.player_markdown(t)
                lines = text.splitlines()
                self.assertEqual(lines[2], H.PLAYER_ONE_RUN)
                self.assertEqual(H.PLAYER_ONE_RUN, "One run; not reproduced: no ratio here is published.")
                self.assertIn(H.HEAP_GROWTH, lines)
                self.assertIn("not comparable across processes", H.HEAP_GROWTH)
                for f in CFG["families"]:
                    if f.get("note"):
                        self.assertIn(f["note"], lines)
                self.assertTrue([f for f in CFG["families"] if f.get("note")])
                self.assertIn("Nor do the players measure yet: desktop arm64", text)
                self.assertIn("heap bytes per operation with automatic collection off, behind a calibration check", text)
                self.assertIn("at 1,024 and at 4,096 operations per frame (players-frames)", text)
                self.assertIn("thread affinity on their own main thread; and a dispatch with sizes measures the code size "
                              "of each library per IL2CPP stripping level (Minimal, High). None of these is published here "
                              "yet.", text)
                # One floors line per async comparison with CFE on Task, as the page splits it.
                async_task = [(f["id"], c) for f in t["families"] if f["kind"] == "async" for c in f["comparisons"]
                              if H.row_of(FULL)[c["cfe"]]["backend"] == "task"]
                floors = [x for x in lines if x.startswith("- A.")]
                self.assertEqual(len(floors), len(async_task))
                # A family with NOPE on UniTask and on Awaitable names NOPE's task type in each bullet (#209 review):
                # one bullet per task type and lambdas, none left unnamed.
                self.assertFalse([x for x in floors if x.startswith("- A.completed, static lambdas: ")])
                split = [x for x in floors if x.startswith("- A.completed, NOPE on UniTask, static lambdas: ")]
                self.assertEqual(len(split), 1)
                self.assertEqual(len([x for x in floors if x.startswith("- A.completed, NOPE on Awaitable, static "
                                                                         "lambdas: ")]), 1)
                # So does a withheld family's (#209 delta review, X08): IL2CPP's A.suspended, not split.
                suspended = [x for x in floors if x.startswith("- A.suspended, ")]
                self.assertTrue(suspended)
                self.assertFalse([x for x in suspended if not x.startswith(("- A.suspended, NOPE on UniTask, ",
                                                                             "- A.suspended, NOPE on Awaitable, "))])
                for task_type in ("UniTask", "Awaitable"):
                    named = [x for x in suspended
                             if x.startswith("- A.suspended, NOPE on {}, static lambdas: ".format(task_type))]
                    self.assertEqual(len(named), 1, task_type)
                    self.assertEqual(named[0].endswith("; not split, as A.suspended is withheld here (below)."), not mono,
                                     named[0])
                # Synthetic times: twins 10 ns, NOPE 20, CFE on Task 60.
                self.assertEqual(split[0], "- A.completed, NOPE on UniTask, static lambdas: 0.33× (twins Task 1.00×, "
                                           "UniTask 1.00×) = floors 1.00× (10.0 ns UniTask twin / 10.0 ns Task twin) × "
                                           "combinators 0.33× (NOPE 2.00× its twin / CFE 6.00× its twin); added over its "
                                           "own twin: NOPE 10.0 ns, CFE 50.0 ns.")

    def test_il2cpps_suspended_family_is_withheld_whatever_its_statistics(self):
        il2cpp, mono = self.tables(), self.tables(mono=True)
        for t, held in ((il2cpp, True), (mono, False)):
            fam = {f["id"]: f for f in t["families"]}
            entries = [c["mixed"] for c in fam["A.suspended"]["comparisons"]] + [
                r["vs_hand"]["mixed"] for r in fam["A.suspended"]["rows"] if r.get("vs_hand")]
            completed = [c["mixed"]["status"] for c in fam["A.completed"]["comparisons"]]
            self.assertIn(H.PUBLISHED, completed)
            if held:
                self.assertEqual(fam["A.suspended"]["withheld"], H.HELD_FAMILIES[("IL2CPP", "A.suspended")])
                self.assertNotIn(H.PUBLISHED, [e["status"] for e in entries])
                self.assertIn(H.HELD, [e["status"] for e in entries])
                text = H.player_markdown(t)
                self.assertIn(fam["A.suspended"]["withheld"], text.splitlines())
                self.assertIn("not split, as A.suspended is withheld here (below)", text)
                self.assertIn("withheld until explained: raw ", text)
            else:
                self.assertIsNone(fam["A.suspended"]["withheld"])
                self.assertIn(H.PUBLISHED, [e["status"] for e in entries])
        # Within spread of their twins and of each other (10.2 against 10 ns): still withheld, as "within spread" claims
        # parity. Only "marked" stays marked, with its raw ratio and twins: here NOPE's capturing row, made wide.
        run = PlayerRun(os.path.join(self.tmp, "within"))
        run.write()
        library = {sid for sid, r in H.row_of(FULL).items() if sid.startswith("A.suspended.") and r["library"] != "hand"}
        wide = "A.suspended.unitask.nope.capturing"
        awaitable = {"A.suspended.awaitable.nope.capturing": H.HELD, "A.suspended.awaitable.nope.static": H.HELD}
        for path in glob.glob(os.path.join(run.dir, "mixed-*.json")):
            data = read(path)
            for r in data["rows"]:
                if r["id"] in library:
                    r["median_ns"], r["min_ns"] = 10.2, 5.0 if r["id"] == wide else 10.2 * 0.97
            with open(path, "w", encoding="utf-8") as fh:
                json.dump(data, fh)
        t = H.analyse_player(run.dir, run.cfg)
        self.assertEqual(t["problems"], [])
        fam = {f["id"]: f for f in t["families"]}["A.suspended"]
        self.assertEqual({c["nope"]: c["mixed"]["status"] for c in fam["comparisons"]},
                         dict({wide: H.MARKED, "A.suspended.unitask.nope.static": H.HELD}, **awaitable))
        self.assertEqual({r["id"]: r["vs_hand"]["mixed"]["status"] for r in fam["rows"] if r.get("vs_hand")},
                         dict({wide: H.MARKED, "A.suspended.unitask.nope.static": H.HELD,
                               "A.suspended.task.cfe.capturing": H.HELD, "A.suspended.task.cfe.static": H.HELD},
                              **awaitable))
        text = H.player_markdown(t)
        section = text.split("# A.suspended: ")[1].split("Calibration")[0]
        floors = [l for l in text.splitlines() if l.startswith("- A.suspended,")]
        rows = [l for l in text.splitlines() if l.startswith("| A.suspended |")]
        for line in [section] + floors + rows:
            self.assertNotIn(H.WITHIN, line)
        self.assertIn("| A.suspended | NOPE on UniTask, static lambdas | CFE on Task, static lambdas | withheld until "
                      "explained: raw 1.00×; twins Task 1.00×, UniTask 1.00× |", rows)
        self.assertIn("| withheld until explained: raw 1.02× |", section)

    def test_the_report_rechecks_the_records_it_trusts(self):
        run = PlayerRun(os.path.join(self.tmp, "records"))
        for bad in ([], ["F" * 64], ["f" * 63], "f" * 64, [None]):
            with self.subTest(player_dll_sha256=bad):
                run.env["cfe"]["player_dll_sha256"] = bad
                with self.assertRaisesRegex(H.GateError, "'cfe' must be CFE's pin and the DLL the players hold"):
                    H.analyse_player(run.write(), run.cfg)
        run.env["cfe"]["player_dll_sha256"] = ["f" * 64]
        run.env["cfe"]["dll_sha256"] = "not a hash"
        with self.assertRaisesRegex(H.GateError, "'cfe' must be CFE's pin"):
            H.analyse_player(run.write(), run.cfg)
        cfg, env = player_cfg(), copy.deepcopy(PlayerRun(self.tmp).env)
        self.assertEqual(H.player_pin_problems(cfg, env, "6000.0.85f2"), [])  # IL2CPP holds the linker's copy
        env["config"] = "mono"
        self.assertEqual(H.player_pin_problems(cfg, env, "6000.0.85f2"), [
            "the Mono player held CFE's DLL with SHA-256 {}, but catalogue.json pins {}: a Mono player holds it as it "
            "is".format("f" * 64, sha(CFE_DLL))])
        env["cfe"]["player_dll_sha256"] = [sha(CFE_DLL)]
        self.assertEqual(H.player_pin_problems(cfg, env, "6000.0.85f2"), [])
        # #86 phase 3b: Unity 7 loads CFE's net8.0 asset, and its CoreCLR player is not stripped either.
        self.assertEqual(H.player_pin_problems(cfg, dict(env, config="il2cpp-release"), "7000.0.0a23"), [
            "the players' CFE DLL is the netstandard2.0 asset with SHA-256 {}, but catalogue.json pins {} for "
            "net8.0".format(sha(CFE_DLL), cfg["cfe"]["dll_sha256"]["net8.0"])])
        env7 = dict(env, config="unity7-coreclr",
                    cfe=dict(env["cfe"], asset="net8.0", dll_sha256=cfg["cfe"]["dll_sha256"]["net8.0"]))
        self.assertEqual(H.player_pin_problems(cfg, env7, "7000.0.0a23"), [
            "the CoreCLR player held CFE's DLL with SHA-256 {}, but catalogue.json pins {}: a CoreCLR player holds it "
            "as it is".format(sha(CFE_DLL), cfg["cfe"]["dll_sha256"]["net8.0"])])
        env7["cfe"]["player_dll_sha256"] = [cfg["cfe"]["dll_sha256"]["net8.0"]]
        self.assertEqual(H.player_pin_problems(cfg, env7, "7000.0.0a23"), [])
        self.assertEqual(H.player_pin_problems(cfg, env7, None), [
            "the nope player's runtime names no Unity version (None): which CFE asset it loads is not known"])
        # #218 review (Neon N6: M04): text that is not a Unity version names none either.
        self.assertEqual(H.player_pin_problems(cfg, env7, "seven"), [
            "the nope player's runtime names no Unity version ('seven'): which CFE asset it loads is not known"])
        # #218 delta review (Neon B2): nor does text that starts as one; the report lists it as a problem.
        for bad in ("7000.0.0-custom", "7000.0.0/../x", "6000.0.85c1"):
            self.assertEqual(H.player_pin_problems(cfg, env7, bad), [
                "the nope player's runtime names no Unity version ({!r}): which CFE asset it loads is not known".format(
                    bad)])
        custom = PlayerRun(os.path.join(self.tmp, "custom"))
        custom.runtime = lambda role: dict(PLAYER_RUNTIME, assemblies=custom.assemblies[role],
                                           unity_version="7000.0.0-custom")
        self.assertIn("the nope player's runtime names no Unity version ('7000.0.0-custom'): which CFE asset it loads "
                      "is not known", H.analyse_player(custom.write(), custom.cfg)["problems"])
        env["unity_packages"] = {"com.cysharp.unitask": "0.0.1"}
        self.assertEqual(len(H.player_pin_problems(cfg, env, "6000.0.85f2")), 1)
        self.assertIn("the players resolved the Unity packages", H.player_pin_problems(cfg, env, "6000.0.85f2")[0])

    def test_compare_reads_a_player_series_and_publish_refuses_one_run_twice(self):
        # #86 phase 3: a player run's tables are a series of their own, which compare and publish read.
        path = os.path.join(self.tmp, "tables-player-mono.json")
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(self.tables(mono=True), fh)
        self.assertEqual(H.series(self.tables(mono=True)), "player-6000.0.85f2-mono-standalonelinux64")
        self.assertEqual(quiet(H.compare, argparse.Namespace(a=path, b=path, out=None)), 0)
        with self.assertRaisesRegex(H.GateError, "probes did not run|another run than the publication"):
            H.publish(argparse.Namespace(run1=path, run2=path, also=None), os.path.join(self.tmp, "data"),
                      os.path.join(self.tmp, "page.md"))
        self.assertFalse(os.path.exists(os.path.join(self.tmp, "data")))

    def write_json(self, name, data):
        path = os.path.join(self.tmp, name)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        return path

    def refused_by_both(self, first, second, pattern):
        with self.assertRaisesRegex(H.GateError, pattern):
            H.compare(argparse.Namespace(a=first, b=second, out=None))
        with self.assertRaisesRegex(H.GateError, pattern):
            H.publish(argparse.Namespace(run1=first, run2=second, also=None), os.path.join(self.tmp, "data"),
                      os.path.join(self.tmp, "page.md"))
        self.assertFalse(os.path.exists(os.path.join(self.tmp, "data")))

    def test_a_coreclr_run_with_problems_is_refused_for_its_problems(self):
        # report --tables writes a run with problems as {problems, warnings, environment}: its framework is under
        # environment, and compare and publish name its problems, not a player run's.
        run = Run(os.path.join(self.tmp, "bad"))
        run.inspect["cfe"]["assemblies"][-1]["sha256"] = "f" * 64
        bad = H.analyse(run.write(), CFG)
        self.assertTrue(bad["problems"])
        self.assertNotIn("framework", bad)
        good = H.analyse(Run(os.path.join(self.tmp, "good")).write(), CFG)
        self.assertEqual(good["problems"], [])
        bad_path, good_path = self.write_json("bad.json", bad), self.write_json("good.json", good)
        for first, second in ((bad_path, bad_path), (bad_path, good_path), (good_path, bad_path)):
            with self.subTest(first=first, second=second):
                self.refused_by_both(first, second, "with problems")

    def test_compare_and_publish_refuse_a_player_table_in_either_position(self):
        coreclr = self.write_json("coreclr.json", H.analyse(Run(os.path.join(self.tmp, "c")).write(), CFG))
        player = self.write_json("player.json", self.tables())
        # Neither a CoreCLR run's tables nor a player run's: no framework, or one that is not a CoreCLR framework.
        unknown = self.write_json("unknown.json", {"schema": 1, "families": []})
        unity = self.write_json("unity.json", {"schema": 1, "environment": {"framework": "Unity 6000.0.85f2 Mono player"}})
        for other in (unknown, unity):
            for first, second in ((coreclr, other), (other, coreclr)):
                with self.subTest(first=os.path.basename(first), second=os.path.basename(second)):
                    self.refused_by_both(first, second, re.escape(other) + " is not a CoreCLR or player run's tables")
        # A CoreCLR run and a player run are two series (#86 phase 3): never one experiment, in either position.
        series = H.series(self.tables())
        self.refused_by_both(coreclr, player, "the two runs measured net9.0 and {}: ".format(re.escape(series)))
        self.refused_by_both(player, coreclr, "the two runs measured {} and net9.0: ".format(re.escape(series)))

    def test_an_awaitable_family_splits_by_its_own_twin(self):
        # Phase 2b pairs NOPE on Awaitable with CFE on Task: the floors divide by the hand-written Awaitable twin, not
        # the UniTask one. Twins: Awaitable 400 ns, UniTask 100, Task 2,000; NOPE on Awaitable 600, CFE on Task 6,000:
        # floors 400 / 2,000 = 0.20x, combinators (600 / 400) / (6,000 / 2,000) = 0.50x. Divided by the UniTask twin
        # they would read 0.05x and 2.00x, and the conclusion would flip.
        t = self.tables()
        fam = {f["id"]: f for f in t["families"]}["A.completed"]
        rows = {r["id"]: r for r in fam["rows"]}
        unitask, task = rows["A.completed.unitask.hand"], rows["A.completed.task.hand"]
        awaitable = rows["A.completed.awaitable.hand"]
        nope, cfe = rows["A.completed.awaitable.nope.static"], rows["A.completed.task.cfe.static"]
        self.assertEqual(nope["hand"], awaitable["id"])
        for row, role, ns in ((awaitable, "nope", 400.0), (unitask, "nope", 100.0), (task, "cfe", 2000.0),
                              (nope, "nope", 600.0), (cfe, "cfe", 6000.0)):
            row["mixed"][role]["median_ns"] = ns
        c = [c for c in fam["comparisons"] if c["nope"] == nope["id"] and c["cfe"] == cfe["id"]][0]
        self.assertEqual(c["controls"], [awaitable["id"], task["id"]])
        c["mixed"]["ratio"] = 0.1
        x = [x for x in H.task_floor_splits(t, ("mixed",)) if x["comparison"] is c][0]
        self.assertEqual((x["floor_type"], x["u"], x["t"]), ("Awaitable", 400.0, 2000.0))
        self.assertAlmostEqual(x["floors"], 0.20)
        self.assertAlmostEqual(x["combinators"], 0.50)
        self.assertIn("- A.completed, NOPE on Awaitable, static lambdas: 0.10× (twins Awaitable 1.00×, Task 1.00×) = "
                      "floors 0.20× (400 ns Awaitable twin / 2000 ns Task twin) × combinators 0.50× (NOPE 1.50× its twin "
                      "/ CFE 3.00× its twin); added over its own twin: NOPE 200 ns, CFE 4000 ns.",
                      H.player_markdown(t).splitlines())


class Phase2bTests(unittest.TestCase):
    """#86 phase 2b, first part: the players' rows on Awaitable, players-frames, and a row both wide and split (n5)."""

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-2b-")
        self.addCleanup(shutil.rmtree, self.tmp, True)

    # ---- the rows on Awaitable

    def test_the_rows_on_awaitable_are_the_players_only(self):
        awaitable = [r for f in FULL["families"] for r in f["rows"] if r["backend"] == "awaitable"]
        self.assertEqual(sorted(r["id"] for r in awaitable), sorted(
            "{}.awaitable.{}".format(f, x) for f in ("A.completed", "A.suspended")
            for x in ("hand", "nope.capturing", "nope.static")))
        self.assertEqual({r.get("define") for r in awaitable}, {"H2H_AWAITABLE"})
        self.assertFalse(H.ROW_DEFINES["H2H_AWAITABLE"])
        self.assertNotIn("H2H_AWAITABLE", H.CORECLR_DEFINES)
        self.assertFalse([r for f in CFG["families"] for r in f["rows"] if r["backend"] == "awaitable"])
        # In a player NOPE on Awaitable is compared with CFE on Task, with the Awaitable and Task twins as controls.
        built = H.built_catalogue(FULL, {"H2H_AWAITABLE"})
        fam = {f["id"]: f for f in built["families"]}
        self.assertIn(("A.suspended.awaitable.nope.capturing", "A.suspended.task.cfe.capturing",
                       ["A.suspended.awaitable.hand", "A.suspended.task.hand"]),
                      [(c["nope"], c["cfe"], c["controls"]) for c in H.comparisons(fam["A.suspended"])])

    def test_players_setup_evaluates_the_variants_for_the_players(self):
        self.assertIn("H2HPlayer=true", H.PLAYER_PROPERTIES)
        calls = []

        def evaluate(project, properties=(), plugins=()):
            calls.append((os.path.basename(project), list(properties)))
            name = os.path.basename(project)[len("NOPE.Regression."):-len(".csproj")]
            return {"name": "NOPE.Regression." + name, "files": [], "defines": [], "metadata": [],
                    "packages": list(H.PLAYER_PACKAGES), "plugins": [FULL["cfe"]["package"]] if name == "H2HCfe" else []}

        harness = {"name": "NOPE.Regression.Harness", "files": [], "defines": [], "metadata": [], "packages": [],
                   "plugins": []}
        with mock.patch.object(H, "player_cfe_dll", return_value=CFE_DLL), \
                mock.patch.object(P, "evaluate", side_effect=lambda project, *a, **k:
                                  harness if project == P.HARNESS_PROJECT else evaluate(project, *a, **k)), \
                mock.patch.object(P, "generate") as generate, mock.patch.object(H, "sha256_file", return_value="0" * 64), \
                mock.patch("sys.stdout", new_callable=io.StringIO):
            H.players_setup(argparse.Namespace(project=os.path.join(self.tmp, "Unity"), unity_version="6000.0.85f2"))
        self.assertEqual(calls, [("NOPE.Regression.H2HNope.csproj", ["TargetFramework=netstandard2.1", "H2HPlayer=true"]),
                                 ("NOPE.Regression.H2HCfe.csproj", ["TargetFramework=netstandard2.1", "H2HPlayer=true"])])
        generate.assert_called_once()

    def test_the_variant_projects_add_the_awaitable_defines_for_the_players_only(self):
        with open(os.path.join(H.SUITE, "Variants", "HeadToHead.targets"), encoding="utf-8") as fh:
            targets = fh.read()
        self.assertIn("<PropertyGroup Condition=\"'$(H2HPlayer)' == 'true'\">\n"
                      "    <DefineConstants>$(DefineConstants);H2H_AWAITABLE</DefineConstants>", targets)
        with open(H.variant_project("H2HNope"), encoding="utf-8") as fh:
            nope = fh.read()
        self.assertIn("<PropertyGroup Condition=\"'$(H2HPlayer)' == 'true'\">\n"
                      "    <DefineConstants>$(DefineConstants);NOPE_AWAITABLE</DefineConstants>", nope)
        for path in (os.path.join(H.SUITE, "Scenarios", "Common", "AsyncAwaitable.cs"),
                     os.path.join(H.SUITE, "Scenarios", "Nope", "NopeAwaitable.cs")):
            with open(path, encoding="utf-8") as fh:
                code = [line for line in fh.read().splitlines() if not line.startswith("//")]
            self.assertEqual((code[0], code[-1]), ("#if H2H_AWAITABLE", "#endif"), path)

    def test_a_define_is_a_known_one_and_a_row_needs_its_twins(self):
        cfg = copy.deepcopy(FULL)
        fam = next(f for f in cfg["families"] if f["id"] == "A.completed")
        rows = {r["id"]: r for r in fam["rows"]}
        rows["A.completed.awaitable.nope.static"]["define"] = "H2H_SOMETHING"
        problems = H.catalogue_shape(cfg)
        self.assertTrue(any("a row's define is one of H2H_AWAITABLE, H2H_CFE_VALUETASK" in p for p in problems), problems)
        self.assertTrue(any(re.search(r"A.completed.awaitable.nope.static: its hand-written twin needs H2H_AWAITABLE", p)
                            for p in problems), problems)

    def test_a_player_run_has_the_rows_on_awaitable(self):
        run = PlayerRun(os.path.join(self.tmp, "run"))
        t = H.analyse_player(run.write(), run.cfg)
        self.assertEqual(t["problems"], [])
        self.assertNotIn("not_built", t["environment"])
        rows = {r["id"]: r for f in t["families"] for r in f["rows"]}
        self.assertEqual(rows["A.completed.awaitable.nope.static"]["hand"], "A.completed.awaitable.hand")
        self.assertEqual(rows["A.completed.awaitable.hand"]["variants"], ["nope", "cfe"])
        comps = [(c["nope"], c["cfe"]) for f in t["families"] for c in f["comparisons"]]
        self.assertIn(("A.completed.awaitable.nope.static", "A.completed.task.cfe.static"), comps)
        floors = [x for x in H.task_floor_splits(t, ("mixed",)) if x["nope"]["backend"] == "awaitable"]
        self.assertEqual({x["floor_type"] for x in floors}, {"Awaitable"})
        text = H.player_markdown(t)
        self.assertIn("| NOPE on Awaitable, static lambdas | nope |", text)
        self.assertNotIn("Not built by these players", text)

    def test_players_built_before_the_rows_on_awaitable_say_so(self):
        run = PlayerRun(os.path.join(self.tmp, "old"))
        for role in H.ROLES:
            run.env["builds"][role]["variant_defines"] = "NOPE_UNITASK"
        run.ids = {role: H.expected_ids(H.built_catalogue(run.cfg, {"NOPE_UNITASK"}), role) for role in H.ROLES}
        t = H.analyse_player(run.write(), run.cfg)
        self.assertEqual(t["problems"], [])
        awaitable = [r["id"] for f in FULL["families"] for r in f["rows"] if r.get("define") == "H2H_AWAITABLE"]
        self.assertEqual(t["environment"]["not_built"], awaitable)
        self.assertEqual(t["environment"]["left_out"],
                         [r["id"] for f in FULL["families"] for r in f["rows"] if r.get("define") == "H2H_CFE_VALUETASK"])
        self.assertIn("Not built by these players: " + ", ".join(awaitable) + " (they were built without "
                      "H2H_AWAITABLE, before players-setup set it: #86 phase 2b).", H.player_markdown(t).splitlines())
        # With NOPE on UniTask only, the floors' bullets read as before phase 2b.
        floors = [x for x in H.player_markdown(t).splitlines() if x.startswith("- A.completed, ")]
        self.assertTrue(floors)
        self.assertFalse([x for x in floors if "NOPE on" in x.split(":")[0]], floors)
        # A run of today's players that does not register them is refused, as any row of its catalogue missing.
        run = PlayerRun(os.path.join(self.tmp, "missing"))
        run.ids["nope"] = [i for i in run.ids["nope"] if ".awaitable.nope." not in i]
        problems = H.analyse_player(run.write(), run.cfg)["problems"]
        self.assertTrue(any("the nope variant registers" in p and "missing A.completed.awaitable.nope.capturing" in p
                            for p in problems), problems)

    def test_a_coreclr_run_never_expects_the_rows_on_awaitable(self):
        cfg = H.coreclr_catalogue(H.load_catalogue())
        for role in H.ROLES:
            self.assertFalse([i for i in H.expected_ids(cfg, role) if ".awaitable." in i])
        run_dir = Run(os.path.join(self.tmp, "c")).write()
        t = H.analyse(run_dir, cfg)
        self.assertEqual(t["problems"], [])
        self.assertNotIn("A.completed.awaitable.hand", {r["id"] for f in t["families"] for r in f["rows"]})
        # report and run take catalogue.json through coreclr_catalogue themselves (#209 review, M05 and M06): with all
        # of catalogue.json, report would refuse every CoreCLR run for the rows on Awaitable it lacks, and run would
        # hand them to the CoreCLR host's isolated mode.
        tables = os.path.join(self.tmp, "tables.json")
        with mock.patch("sys.stdout", new_callable=io.StringIO):
            self.assertEqual(H.main(["report", run_dir, "--tables", tables]), 0)
        self.assertEqual(read(tables)["problems"], [])
        self.assertEqual([r["id"] for f in read(tables)["families"] for r in f["rows"]],
                         [r["id"] for f in t["families"] for r in f["rows"]])
        commands = []

        def process(cmd, log, **kwargs):
            commands.append(cmd)
            return 0.0

        args = argparse.Namespace(framework="net9.0", out=os.path.join(self.tmp, "run"), passes=1, quick=False,
                                  no_build=True, skip_isolated=False)
        with mock.patch.object(H.R, "run_process", process), mock.patch("sys.stdout", new_callable=io.StringIO):
            self.assertEqual(H.run(args), 0)
        isolated = {}
        for c in commands:
            if c[2] == "isolated":
                isolated.setdefault(c[c.index("--case") + 1].split("=")[0], []).extend(
                    c[c.index("--scenarios") + 1].split(","))
        for role in H.ROLES:
            self.assertEqual(sorted(isolated[role]), sorted(H.expected_ids(cfg, role)))
            self.assertFalse([i for i in isolated[role] if ".awaitable." in i])

    # ---- n5: a row both wide and split by order

    def test_a_row_both_wide_and_split_by_order_says_both(self):
        both = H.row_stats([20.0, 20.0, 26.0, 26.0], 12.0, {"catalogue": 20.0, "reversed": 26.0})
        self.assertEqual((both["mark"], both["marks"]), ("wide", ["wide", "orders"]))
        self.assertEqual(H.fmt_stats(both), "23.0 (min 12.0, ±48%) **wide**, **orders**; catalogue order 20.0, "
                                            "reversed 26.0")
        wide = H.row_stats([20.0, 20.0, 20.0, 20.0], 12.0, {"catalogue": 20.0, "reversed": 20.0})
        self.assertEqual(wide["mark"], "wide")
        self.assertNotIn("marks", wide)
        self.assertEqual(H.fmt_stats(wide), "20.0 (min 12.0, ±40%) **wide**; catalogue order 20.0, reversed 20.0")
        orders = H.row_stats([20.0, 20.0, 26.0, 26.0], 19.5, {"catalogue": 20.0, "reversed": 26.0})
        self.assertEqual(orders["mark"], "orders")
        self.assertNotIn("marks", orders)
        plain = H.row_stats([20.0, 20.0], 19.6, {"catalogue": 20.0, "reversed": 20.0})
        self.assertIsNone(plain["mark"])
        self.assertEqual(H.fmt_stats(plain), "20.0 (min 19.6, ±2%)")

    # ---- players-frames

    # A row of the large run both wide and split by the scenario order (n5), as IL2CPP's NOPE on UniTask, capturing was
    # at 4,096 in run 48761637547.
    MARKED = "A.suspended.unitask.nope.capturing"

    def frames_runs(self, small=1024, large=4096, slower=1.5, passes=1):
        """Two synthetic runs of one IL2CPP build, with the managed record players-run writes (PlayerRun: the same for
        both, as one build): A.suspended's rows `slower` times as slow at `small` operations, and MARKED's nope row
        half as slow again in the large run's reversed-order processes (wide and split by order)."""
        a = PlayerRun(os.path.join(self.tmp, "run-{}".format(small)), passes=passes, frames=small)
        b = PlayerRun(os.path.join(self.tmp, "run-{}".format(large)), passes=passes, frames=large)
        a.env["github"] = dict(a.env["github"], run_id="300")
        b.env["github"] = dict(b.env["github"], run_id="300")
        a.write(), b.write()

        def scale(run, keep, by, median_only=False):
            for path in glob.glob(os.path.join(run.dir, "mixed-*.json")):
                data = read(path)
                for r in data["rows"]:
                    if keep(data, r):
                        r["median_ns"] *= by
                        if not median_only:
                            r["min_ns"] *= by
                with open(path, "w", encoding="utf-8") as fh:
                    json.dump(data, fh)

        scale(a, lambda data, r: r["id"].startswith("A.suspended."), slower)
        scale(b, lambda data, r: r["id"] == self.MARKED and data["role"] == "nope" and data["order"] == "reversed", 1.5,
              median_only=True)
        return a, b

    def test_players_frames_puts_one_build_s_two_runs_side_by_side(self):
        a, b = self.frames_runs()
        for order in ((a.dir, b.dir), (b.dir, a.dir)):
            t = H.frames_tables(H.frames_runs(a.cfg, list(order)))
            self.assertEqual(t["frame_slice_ops"], [1024, 4096])
        self.assertEqual(t["families"][0]["id"], "A.suspended")
        self.assertEqual(t["families"][0]["withheld"], H.HELD_FAMILIES[("IL2CPP", "A.suspended")])
        rows = {(r["id"], r["role"]): r for f in t["families"] for r in f["rows"]}
        twin = rows[("A.suspended.unitask.hand", "nope")]
        self.assertAlmostEqual(twin["small_over_large"], 1.5)
        self.assertEqual(twin["frames"]["1024"]["median_ns"], 15.0)
        self.assertIsNone(twin["frames"]["1024"]["over_hand"])
        nope = rows[("A.suspended.awaitable.nope.static", "nope")]
        self.assertAlmostEqual(nope["frames"]["4096"]["over_hand"], 2.0)
        self.assertAlmostEqual(rows[("A.completed.unitask.hand", "cfe")]["small_over_large"], 1.0)
        self.assertEqual(t["calibration"], {"1024": {"nope": 1.5, "cfe": 1.5}, "4096": {"nope": 1.5, "cfe": 1.5}})
        text = H.frames_markdown(t)
        lines = text.splitlines()
        self.assertEqual(lines[0], "## Unity 6000.0.85f2 IL2CPP (Release, OptimizeSpeed, stripping Minimal) player "
                                   "(il2cpp-release): 1,024 against 4,096 operations per frame")
        self.assertIn("One build, run at both sizes on one machine (AMD EPYC 7763), 1 pass of mixed mode each: the same "
                      "SHA-256 for every DLL of both players. [run 300](https://github.com/o/r/actions/runs/300).", text)
        self.assertIn("this table does not lift it", text)
        self.assertIn(H.HELD_FAMILIES[("IL2CPP", "A.suspended")], lines)
        self.assertIn("| hand-written async UniTask | nope | 15.0 ±3% | 10.0 ±3% | 1.50× | the floor | the floor | "
                      "0 B / 0 B |", lines)
        self.assertIn("| NOPE on Awaitable, static lambdas | nope | 30.0 ±3% | 20.0 ±3% | 1.50× | 2.00× | 2.00× | "
                      "~4 B/op / ~4 B/op |", lines)
        # A row both wide and split by order keeps both marks, as the players' tables print them (n5; #209 review).
        marked = rows[(self.MARKED, "nope")]["frames"]
        self.assertEqual((marked["1024"]["marks"], marked["4096"]["mark"], marked["4096"]["marks"]),
                         (None, "wide", ["wide", "orders"]))
        label = H.row_of(FULL)[self.MARKED]["label"]
        line = next(x for x in lines if x.startswith("| {} | nope | ".format(label)))
        cells = line.split(" | ")
        self.assertRegex(cells[2], r"^\S+ ±\d+%$")
        self.assertRegex(cells[3], r"^\S+ ±\d+% \*\*wide\*\*, \*\*orders\*\*$")
        self.assertLess(lines.index("### A.suspended: " + t["families"][0]["title"]),
                        lines.index("### P.enum.mixed: " + next(f["title"] for f in t["families"]
                                                               if f["id"] == "P.enum.mixed")))

    def test_players_frames_says_how_many_passes_each_run_had(self):
        # #209 delta review (X11): the workflow's runs have three passes ("3 passes of mixed mode each" in run
        # 48761637547), and the table says the runs' count, not one.
        a, b = self.frames_runs(passes=3)
        t = H.frames_tables(H.frames_runs(a.cfg, [a.dir, b.dir]))
        self.assertEqual(t["passes"], 3)
        self.assertIn("One build, run at both sizes on one machine (AMD EPYC 7763), 3 passes of mixed mode each: ",
                      H.frames_markdown(t))

    def test_a_row_with_one_mark_keeps_it_in_the_frames_table(self):
        # #209 delta review (X09): a row wide only has a mark and no list of marks, as IL2CPP's hand-written UniTask twin
        # of A.suspended at 1,024 in run 48761637547 ("1840 ±23% **wide**"). The frames table prints that mark too.
        a, b = self.frames_runs()
        t = H.frames_tables(H.frames_runs(a.cfg, [a.dir, b.dir]))
        twin = next(r for f in t["families"] for r in f["rows"]
                    if (r["id"], r["role"]) == ("A.suspended.unitask.hand", "nope"))
        self.assertEqual((twin["frames"]["1024"]["mark"], twin["frames"]["1024"]["marks"]), (None, None))
        twin["frames"]["1024"].update(mark="wide")
        self.assertIn("| hand-written async UniTask | nope | 15.0 ±3% **wide** | 10.0 ±3% | 1.50× | the floor | the floor | "
                      "0 B / 0 B |", H.frames_markdown(t).splitlines())

    def test_players_frames_writes_its_tables_and_markdown(self):
        a, b = self.frames_runs()
        tables, md, summary = (os.path.join(self.tmp, x) for x in ("out/frames.json", "frames.md", "summary.md"))
        # The job summary already holds players-report's tables (the workflow's step before): players-frames appends to
        # it (#209 review, M24 and M29). Its own markdown file is written anew.
        earlier = "## players-report's tables\n\n| a | b |\n"
        for path, text in ((summary, earlier), (md, "stale\n")):
            with open(path, "w", encoding="utf-8") as fh:
                fh.write(text)
        with mock.patch("sys.stdout", new_callable=io.StringIO) as out, \
                mock.patch.object(H, "load_catalogue", return_value=a.cfg):
            self.assertEqual(H.main(["players-frames", a.dir, b.dir, "--tables", tables, "--markdown", md,
                                     "--summary", summary]), 0)
        self.assertEqual(read(tables)["kind"], "frames")
        text = H.frames_markdown(read(tables))
        self.assertIn("1,024 against 4,096 operations per frame", text)
        self.assertEqual(out.getvalue(), text + "\n")
        self.assertEqual(read(md, as_json=False), text + "\n")
        self.assertEqual(read(summary, as_json=False), earlier + text + "\n")

    def test_players_frames_compares_one_build_at_two_sizes_only(self):
        a, b = self.frames_runs()
        cfg = a.cfg
        with self.assertRaisesRegex(H.GateError, "compares two runs of one build"):
            H.frames_runs(cfg, [a.dir])
        with self.assertRaisesRegex(H.GateError, "both runs ran 1024 operations per frame"):
            H.frames_runs(cfg, [a.dir, a.dir])
        self.assertEqual(len(H.frames_runs(cfg, [a.dir, b.dir])), 2)
        # One DLL of one player differs: another build.
        other = PlayerRun(os.path.join(self.tmp, "other"))
        dll = next(iter(other.env["managed"]["cfe"]))
        other.env["managed"]["cfe"][dll] = "2" * 64
        with self.assertRaisesRegex(H.GateError, "the runs are not of one build"):
            H.frames_runs(cfg, [a.dir, other.write()])
        other.env["managed"] = copy.deepcopy(b.env["managed"])
        other.env["builds"]["nope"]["build_seconds"] = "12"
        with self.assertRaisesRegex(H.GateError, "the runs are not of one build"):
            H.frames_runs(cfg, [a.dir, other.write()])
        mono = PlayerRun(os.path.join(self.tmp, "mono"))
        mono.env["config"] = "mono"
        with self.assertRaisesRegex(H.GateError, "the runs are of il2cpp-release and mono"):
            H.frames_runs(cfg, [a.dir, mono.write()])
        b.env["quick"] = True
        with self.assertRaisesRegex(H.GateError, "is not judged .*--quick settings"):
            H.frames_runs(cfg, [a.dir, b.write()])

    def test_players_frames_refuses_runs_without_the_managed_record(self):
        # #209 review: a record missing in both runs, or empty in both, compared as equal and players-frames said "the
        # same SHA-256 for every DLL" having compared none. read_player_run refuses such a record, in either run, and
        # so does players-report; the one players-run writes is read back (test_players_run_runs_the_documented_plan).
        a, b = self.frames_runs()
        cfg = a.cfg
        good = copy.deepcopy(a.env["managed"])
        dll = next(iter(good["nope"]))
        # A role beyond the two (#209 delta review, X02) is not the record players-run writes either.
        for name, managed in (("missing", None), ("empty", {}), ("one role", {"nope": good["nope"]}),
                              ("an extra role", dict(good, both=good["nope"])),
                              ("a role empty", dict(good, cfe={})), ("flat", good["nope"]),
                              ("not a SHA-256", dict(good, nope=dict(good["nope"], **{dll: "1" * 63}))),
                              ("not a DLL", dict(good, nope={dll[:-4]: good["nope"][dll]}))):
            for broken in ("both", "small", "large"):
                with self.subTest(name=name, broken=broken):
                    for run in (a, b):
                        run.env.pop("managed", None)
                        if broken in ("both", "small" if run is a else "large"):
                            if managed is not None:
                                run.env["managed"] = copy.deepcopy(managed)
                        else:
                            run.env["managed"] = copy.deepcopy(good)
                        run.write()
                    with self.assertRaisesRegex(H.GateError, "'managed' must be the SHA-256 of every DLL each player "
                                                             "holds, by role"):
                        H.frames_runs(cfg, [a.dir, b.dir])
                    if broken == "both":
                        with self.assertRaisesRegex(H.GateError, "'managed' must be"):
                            H.analyse_player(a.dir, cfg)
        # And the other way: the record players-run writes, the same in both runs, is compared and accepted.
        a, b = self.frames_runs()
        self.assertEqual([e["managed"] for e, _ in H.frames_runs(cfg, [a.dir, b.dir])], [good, good])

    def test_the_workflow_runs_1024_only_after_the_4096_run_was_judged(self):
        # #209 review, nit: players-frames refuses a 4,096 run that players-report did not judge, so the 1,024 run
        # (some ten minutes) waits for the report, not only for the players.
        with open(os.path.join(H.REPO, ".github", "workflows", "benchmark-head-to-head.yml"), encoding="utf-8") as fh:
            lines = fh.read().splitlines()
        run1024 = lines.index("        id: run1024")
        # The players' report step, the last of that name before the 1,024 run (the CoreCLR job has its own).
        report = max(k for k, x in enumerate(lines[:run1024]) if x == "      - name: Report and job summary")
        self.assertEqual(lines[report + 1], "        id: report")
        self.assertIn("players-report artifacts/head-to-head/run", " ".join(lines[report:run1024]))
        self.assertEqual(lines[run1024 + 1], "        if: ${{ !cancelled() && inputs.frames_compare && steps.run.outcome "
                                             "== 'success' && steps.report.outcome == 'success' }}")

    def test_the_workflow_builds_players_and_sizes_on_dispatch_only_with_xvfb(self):
        # #210 review (W1, W2): the player and size jobs build Unity players for an hour or more, so only a dispatch
        # that asks for them runs them; every player process runs under xvfb-run (a Linux player that runs frames needs
        # an X display, even with -nographics: README, "Players").
        with open(os.path.join(H.REPO, ".github", "workflows", "benchmark-head-to-head.yml"), encoding="utf-8") as fh:
            text = fh.read()
        lines = text.splitlines()

        def job_if(job):
            k = lines.index("  {}:".format(job))
            return next(x for x in lines[k + 1:] if x.startswith("    if: ")).strip()

        self.assertEqual(job_if("players"), "if: ${{ github.event_name == 'workflow_dispatch' && inputs.players }}")
        self.assertEqual(job_if("sizes"), "if: ${{ github.event_name == 'workflow_dispatch' && inputs.sizes }}")
        self.assertEqual(job_if("sizes-report"),
                         "if: ${{ !cancelled() && github.event_name == 'workflow_dispatch' && inputs.sizes }}")
        for tool in ("players-run", "sizes-measure"):
            calls = [x for x in re.split(r"\n\s*\n|\n      - ", text) if "headtohead.py " + tool in x]
            self.assertTrue(calls, tool)
            for call in calls:
                self.assertIn('--launcher "xvfb-run --auto-servernum"', call, tool)

    def test_players_frames_compares_runs_on_one_machine_with_the_same_settings(self):
        # #209 review, non-blocking: the runs of the workflow's frames_compare share a runner, passes and settings; a
        # manual run must too.
        for what, change in (("the machine's CPU", lambda run: run.env["machine"].update(cpu="AMD EPYC 9V74")),
                             ("passes", lambda run: run.env.update(passes=2)),
                             ("mixed-mode settings", None)):
            with self.subTest(what=what):
                a, b = self.frames_runs()
                if change:
                    change(b)
                    b.write()
                else:
                    for path in glob.glob(os.path.join(b.dir, "mixed-*.json")):
                        data = read(path)
                        data["warmup_ms"] = 500
                        with open(path, "w", encoding="utf-8") as fh:
                            json.dump(data, fh)
                with self.assertRaisesRegex(H.GateError, "the runs differ in " + re.escape(what)):
                    H.frames_runs(a.cfg, [a.dir, b.dir])


class PlayerPhase2bTests(unittest.TestCase):
    """#86 phase 2b, second part: the probes on the players' main thread and heap B/op with automatic collection off."""

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-2b-")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.run_ = PlayerRun(os.path.join(self.tmp, "run"))

    def tables(self):
        return H.analyse_player(self.run_.write(), self.run_.cfg)

    def test_a_run_from_before_them_reads_as_before_and_says_so(self):
        t = self.tables()
        self.assertEqual(t["problems"], [])
        self.assertNotIn("probes", t)
        self.assertNotIn("gc_off", t)
        self.assertFalse(any("gc_off" in r for f in t["families"] for r in f["rows"]))
        md = H.player_markdown(t)
        self.assertIn("This run predates the players' probes", md)
        self.assertNotIn("GC off", md)
        self.assertIn("| Row | Process | Heap growth | Mixed ns/op | × hand |", md)

    def test_heap_bytes_per_operation_with_the_collector_off_once_calibrated(self):
        self.run_.gc_off = {("nope", "P.enum.mixed.nope.capturing"): (486.4,)}
        t = self.tables()
        self.assertEqual(t["problems"], [])
        self.assertTrue(all(t["gc_off"][role]["calibrated"] for role in H.ROLES))
        rows = {r["id"]: r for f in t["families"] for r in f["rows"]}
        self.assertEqual(rows["P.enum.mixed.nope.capturing"]["gc_off"]["nope"]["b_op"], 486.4)
        md = H.player_markdown(t)
        self.assertIn("| Row | Process | Heap growth | Heap B/op, GC off | Mixed ns/op | × hand |", md)
        self.assertRegex(md, r"\| NOPE, capturing lambdas \| nope \| [^|]+ \| 486 B \|")
        self.assertRegex(md, r"\| hand-written \| cfe \| 0 B \| 0 B \|")
        self.assertIn("- nope: gc_off.none 0 B/op (known: 0); gc_off.longs3 48 B/op (known: 48)", md)
        self.assertNotIn("predates", md)

    def test_a_calibration_that_misses_withholds_the_process_column(self):
        self.run_.gc_off = {}
        self.run_.calibration["cfe"]["gc_off.refs3"] = 50  # 2 B/op off
        t = self.tables()
        self.assertTrue(t["gc_off"]["nope"]["calibrated"])
        self.assertFalse(t["gc_off"]["cfe"]["calibrated"])
        md = H.player_markdown(t)
        self.assertRegex(md, r"\| CFE, capturing lambdas \| cfe \| [^|]+ \| withheld \(calibration\) \|")
        self.assertRegex(md, r"\| NOPE, capturing lambdas \| nope \| [^|]+ \| 48 B \|")
        self.assertIn("- cfe: ", md)
        self.assertIn("**not calibrated: withheld**", md)
        self.run_.calibration["cfe"]["gc_off.refs3"] = 48.99  # within 1 B/op
        self.assertTrue(self.tables()["gc_off"]["cfe"]["calibrated"])

    def test_a_measurement_during_which_the_collector_ran_is_not_valid(self):
        self.run_.gc_off = {("nope", "P.enum.mixed.nope.static"): (0, 65536, 1),
                            ("nope", "P.enum.ok.nope.static"): (0, 65536, 0, False)}
        md = H.player_markdown(self.tables())
        self.assertRegex(md, r"\| NOPE, static lambdas \| nope \| [^|]+ \| not valid \(1 collection\(s\) ran\) \|")
        self.assertRegex(md, r"\| NOPE, static lambdas \| nope \| [^|]+ \| not measured \(the GC mode did not apply\) \|")
        # A calibration reading during which the collector ran is no reading: the process is not calibrated.
        self.assertIsNone(H.gc_off_bpo({"gc_off_mode": True, "gc_off_collections": 2, "gc_off_ops": 10,
                                        "gc_off_heap_growth_bytes": 480}))

    def test_a_verify_file_without_a_row_s_measurement_is_refused(self):
        self.run_.gc_off = {}
        self.run_.write()
        path = os.path.join(self.run_.dir, "verify-cfe.json")
        data = read(path)
        data["gc_off_rows"] = data["gc_off_rows"][1:]
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        with self.assertRaisesRegex(H.GateError, "verify-cfe.json: no GC-off measurement for P.enum.mixed.hand"):
            H.analyse_player(self.run_.dir, self.run_.cfg)

    def test_the_probes_on_the_players_main_thread(self):
        self.run_.probe = "done"
        t = self.tables()
        self.assertEqual(t["problems"], [])
        self.assertEqual(t["probes"]["context"], {r: "UnityEngine.UnitySynchronizationContext" for r in H.ROLES})
        md = H.player_markdown(t)
        self.assertIn("## Thread affinity on the player's main thread", md)
        self.assertIn("(its SynchronizationContext: `UnityEngine.UnitySynchronizationContext`)", md)
        self.assertIn("| nope.x | s | nope | 20 of 20 | nope |", md)
        self.assertIn("| hand.task.source | s | hand-written async Task | 0 of 20 | cfe |", md)
        self.assertNotIn("predates", md)

    def test_a_probe_that_failed_says_so_and_a_probe_of_another_player_is_a_problem(self):
        self.run_.probe = "failed"
        md = H.player_markdown(self.tables())
        self.assertIn("The probes failed: the player exited with 1 writing probe-nope.json:", md)
        self.run_.probe = "done"
        self.run_.write()
        path = os.path.join(self.run_.dir, "probe-cfe.json")
        data = read(path)
        data["runtime"]["development_build"] = True
        data["runtime"]["player_config"] = "mono"
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        problems = H.analyse_player(self.run_.dir, self.run_.cfg)["problems"]
        self.assertIn("probe-cfe.json: a development player; the measured configuration is a release player", problems)
        self.assertIn("probe-cfe.json: player_config is 'mono', but the il2cpp-release players' is 'il2cpp-release'",
                      problems)
        self.run_.probe = "lost"
        with self.assertRaisesRegex(H.GateError, "'probe' must be one of pending, done, failed, refused"):
            H.analyse_player(self.run_.write(), self.run_.cfg)

    def test_players_run_keeps_the_timings_when_the_probe_fails(self):
        build = PlayerBuildTests("test_the_post_build_check")
        build.tmp, build.cfg = self.tmp, player_cfg()
        unitask = P.unity_manifest(list(H.PLAYER_PACKAGES))["dependencies"]["com.cysharp.unitask"]
        project, builds = build.project(resolved=unitask), build.builds()

        def process(cmd, log, out_file, timeout=None):
            if "-headToHeadMode" in cmd:
                raise H.GateError("the player exited with 1 writing probe-nope.json")
            return 0.0

        out = os.path.join(self.tmp, "out")
        args = argparse.Namespace(config="mono", project=project, builds=builds, out=out, passes=1,
                                  frames=H.PLAYER_FRAMES, quick=False, launcher=None, chrome=None)
        with mock.patch.object(P, "player_process", process), mock.patch.object(H, "load_catalogue",
                                                                                return_value=build.cfg):
            with self.assertRaisesRegex(H.GateError, "the probe of the mono players failed: the player exited with 1"):
                quiet(H.players_run, args)
        env = read(os.path.join(out, "environment.json"))
        self.assertEqual((env["modes"], env["probe"]), ({"verify": "done", "mixed": "done"}, "failed"))

    def test_the_player_records_the_context_its_probes_start_under(self):
        # #210 review (Y1): what player_probes checks is what the thread had, not a constant.
        src = read(os.path.join(H.PLAYER_H2H_SRC, "HeadToHeadPlayer.cs"), False)
        self.assertIn('.Value("main_thread_context", context == null ? "none" : context.GetType().FullName)', src)
        self.assertIn('.Value("main_thread_id", mainThread)', src)
        probe = src[src.index("private static void Probe("):src.index("private static void Adapters(")]
        # Read where the probes start (OnLoad, on the player's main thread), before the first frame runs them: Drive
        # starts the coroutine that runs them (#224: the adapters mode shares it).
        drive = src[src.index("private static void Drive("):src.index("private static void Probe(")]
        self.assertIn("host.StartCoroutine(", drive)
        for capture in ("var context = SynchronizationContext.Current;",
                        "var mainThread = Environment.CurrentManagedThreadId;"):
            self.assertEqual(probe.count(capture), 1, capture)
            self.assertLess(probe.index(capture), probe.index('Drive("probe", '), capture)

    def test_players_setup_copies_this_suites_player_into_the_project(self):
        generated = {}
        with mock.patch.object(P, "evaluate", side_effect=lambda project, props=(), plugins=(): {
                "name": "NOPE.Regression." + os.path.basename(os.path.dirname(project)), "files": [("x.cs", "x.cs")],
                "defines": [], "metadata": [], "packages": ["UniTask"], "references": [],
                "plugins": [H.load_catalogue()["cfe"]["package"]] if "H2HCfe" in project else []}), \
                mock.patch.object(H, "player_cfe_dll", return_value=__file__), \
                mock.patch.object(P, "generate", side_effect=lambda *a, **k: generated.update(k)):
            quiet(H.players_setup, argparse.Namespace(project=self.tmp, unity_version="6000.0.85f2"))
        self.assertEqual(generated["extras"], [(H.PLAYER_H2H_SRC, H.PLAYER_H2H_FOLDER)])
        self.assertTrue(os.path.exists(os.path.join(H.PLAYER_H2H_SRC, "HeadToHeadPlayer.cs")))
        self.assertTrue(os.path.exists(os.path.join(H.PLAYER_H2H_SRC, "NOPE.HeadToHead.Player.asmdef")))

    def edit(self, name, change):
        """Writes the run, then changes one of its files: change(data) edits the parsed JSON in place."""
        self.run_.write()
        path = os.path.join(self.run_.dir, name)
        data = read(path)
        change(data)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        return self.run_.dir

    def problems(self, name, change):
        return H.analyse_player(self.edit(name, change), self.run_.cfg)["problems"]

    def test_the_probes_must_have_started_on_the_players_main_thread(self):
        # #210 review (Neon B1, Opus N3): the player writes "none" when its thread has no SynchronizationContext, and
        # Unity installs its own on the main thread only.
        self.run_.probe = "done"
        for context in ("none", None, "System.Threading.SynchronizationContext"):
            problems = self.problems("probe-nope.json", lambda d: d.update(main_thread_context=context))
            self.assertEqual(problems, ["probe-nope.json: the probes started under the SynchronizationContext {!r}, not "
                                        "UnityEngine.UnitySynchronizationContext: not on the player's main thread as a "
                                        "game's code runs there".format(context)], context)
        self.assertEqual(self.problems("probe-cfe.json", lambda d: d.pop("main_thread_id")),
                         ["probe-cfe.json: main_thread_id None: the probe did not say on which thread it ran"])
        self.assertEqual(len(self.problems("probe-cfe.json", lambda d: d.update(main_thread_id=0))), 1)
        # Another player's probe: its role, its variant, its Unity version.
        self.assertEqual(self.problems("probe-cfe.json", lambda d: d.update(role="nope")),
                         ["probe-cfe.json: ran H2HCfe as nope, but the run's cfe player is H2HCfe"])
        self.assertEqual(self.problems("probe-nope.json", lambda d: d.update(variant="H2HCfe")),
                         ["probe-nope.json: ran H2HCfe as nope, but the run's nope player is H2HNope"])
        self.assertEqual(self.problems("probe-nope.json", lambda d: d["runtime"].update(
            unity_version="6000.0.86f1", framework="Unity 6000.0.86f1 IL2CPP player")), [
            "probe-nope.json: unity_version is '6000.0.86f1', but the il2cpp-release players' is '6000.0.85f2'",
            "probe-nope.json: framework is 'Unity 6000.0.86f1 IL2CPP player', but the il2cpp-release players' is "
            "'Unity 6000.0.85f2 IL2CPP player'"])
        self.assertEqual(self.problems("probe-nope.json", lambda d: None), [])

    def test_a_run_whose_probes_did_not_finish_fails_players_report(self):
        # #210 review (Neon N3): players-run failed the job; players-report prints the timings, then fails too, and
        # players-frames refuses the run.
        for state in ("failed", "refused", "pending"):
            self.run_.probe = state
            run_dir = self.run_.write()
            md = os.path.join(self.tmp, "t.md")
            out = io.StringIO()
            with contextlib.redirect_stdout(out), mock.patch.object(H, "load_catalogue", return_value=self.run_.cfg):
                code = H.players_report(argparse.Namespace(run=run_dir, tables=None, markdown=md, summary=None))
            self.assertEqual(code, 1, state)
            self.assertIn("## NOPE's time over CFE's", read(md, False))
            self.assertIn("::error title=Head-to-head players::the probes of the il2cpp-release players {}: the player "
                          "exited with 1 writing probe-nope.json:".format(state), out.getvalue())
        other = PlayerRun(os.path.join(self.tmp, "other"), frames=1024)
        other.probe = "done"
        with self.assertRaisesRegex(H.GateError, "failed players-report: the probes of the il2cpp-release players "
                                                 "pending"):
            H.frames_runs(self.run_.cfg, [other.write(), self.run_.write()])
        self.run_.probe = "done"
        self.assertEqual(len(H.frames_runs(self.run_.cfg, [other.write(), self.run_.write()])), 2)

    def test_the_calibration_is_this_reports_not_the_players(self):
        # #210 review (Opus N2, Neon B1): the four allocations and their sizes are GC_OFF_CALIBRATION's; a file that
        # holds fewer, or states other sizes, is refused, whatever it read.
        self.run_.gc_off = {}

        def calibration(change):
            return lambda d: d.update(gc_off_calibration=change(d["gc_off_calibration"]))

        for change, held in ((lambda c: [], "empty"),
                             (lambda c: c[:1], '{"gc_off.none": 0}'),
                             (lambda c: c + c[:1], None),
                             # The same four in another order (#210 delta reviews: Neon R09, Opus R9).
                             (lambda c: c[::-1], None),
                             (lambda c: c[:3] + [dict(c[3], expected_bytes_per_op=144)], None),
                             (lambda c: [dict(x, expected_bytes_per_op=3 * x["expected_bytes_per_op"],
                                              gc_off_heap_growth_bytes=3 * x["gc_off_heap_growth_bytes"]) for x in c],
                              None)):
            with self.assertRaisesRegex(H.GateError, "verify-cfe.json: the GC-off calibration is {}, not the "
                                                     "allocations of known size this report checks: ".format(
                                                         re.escape(held) if held else ".*")):
                H.analyse_player(self.edit("verify-cfe.json", calibration(change)), self.run_.cfg)
        with self.assertRaisesRegex(H.GateError, "'gc_off_calibration' must be a list, not None"):
            H.analyse_player(self.edit("verify-cfe.json", lambda d: d.pop("gc_off_calibration")), self.run_.cfg)
        # Tripled readings against the report's sizes: not calibrated.
        t = H.analyse_player(self.edit("verify-cfe.json", calibration(lambda c: [
            dict(x, gc_off_heap_growth_bytes=3 * x["gc_off_heap_growth_bytes"]) for x in c])), self.run_.cfg)
        self.assertEqual((t["gc_off"]["nope"]["calibrated"], t["gc_off"]["cfe"]["calibrated"]), (True, False))
        # FrameSliced.cs's own sizes are the report's (Regression/Player/Runtime/FrameSliced.cs, GcOffCalibration).
        src = read(os.path.join(P.PLAYER_SRC, "Runtime", "FrameSliced.cs"), False)
        cal = src[src.index("internal static class GcOffCalibration"):]
        self.assertEqual(re.findall(r'new ScenarioCase\("(gc_off\.\w+)"', cal), list(H.GC_OFF_CALIBRATION))
        self.assertEqual({k: int(v) for k, v in re.findall(r'case "(gc_off\.\w+)": return (\d+);', cal)},
                         H.GC_OFF_CALIBRATION)

    def test_a_calibration_that_did_not_read_is_no_calibration(self):
        self.run_.gc_off = {}
        for field, value in (("gc_off_mode", False), ("gc_off_collections", 1), ("gc_off_ops", 0),
                             ("gc_off_heap_growth_bytes", -4096)):
            t = H.analyse_player(self.edit("verify-nope.json", lambda d: d["gc_off_calibration"][0].update(
                {field: value})), self.run_.cfg)
            self.assertFalse(t["gc_off"]["nope"]["calibrated"], field)
            self.assertTrue(t["gc_off"]["cfe"]["calibrated"], field)
            self.assertEqual(t["warnings"], ["the nope process's GC-off calibration missed (gc_off.none read not valid, "
                                             "known 0): its Heap B/op column is withheld"], field)
            # Withheld in the JSON as in the markdown: no row of the process keeps a number.
            rows = [r for f in t["families"] for r in f["rows"] if "nope" in r["gc_off"]]
            self.assertTrue(rows)
            self.assertEqual({r["gc_off"]["nope"]["b_op"] for r in rows}, {None}, field)
            self.assertTrue(any(r["gc_off"]["cfe"]["b_op"] for f in t["families"] for r in f["rows"]
                                if "cfe" in r["gc_off"]))
        md = H.player_markdown(t)
        self.assertIn("\n> the nope process's GC-off calibration missed (gc_off.none read not valid, known 0): its Heap "
                      "B/op column is withheld\n", md)
        out = io.StringIO()
        with contextlib.redirect_stdout(out), mock.patch.object(H, "load_catalogue", return_value=self.run_.cfg):
            self.assertEqual(H.players_report(argparse.Namespace(run=self.run_.dir, tables=None, markdown=None,
                                                                 summary=None)), 0)
        self.assertIn("::warning title=Head-to-head players::the nope process's GC-off calibration missed", out.getvalue())
        # A row whose heap shrank, with nothing collecting, read nothing.
        self.run_.gc_off = {("nope", "P.enum.mixed.nope.static"): (-0.5,)}
        md = H.player_markdown(self.tables())
        self.assertRegex(md, r"\| NOPE, static lambdas \| nope \| [^|]+ \| not valid \(the heap shrank\) \|")

    def test_one_process_with_the_measurement_and_one_without_is_refused(self):
        # #210 review (Neon B1): both verify files come from builds of one commit; the column is not dropped silently.
        self.run_.gc_off = {}

        def drop(d):
            d.pop("gc_off_rows")
            d.pop("gc_off_calibration")

        with self.assertRaisesRegex(H.GateError, "verify-nope.json has GC-off measurements and verify-cfe.json has "
                                                 "none: one player build measures both or neither"):
            H.analyse_player(self.edit("verify-cfe.json", drop), self.run_.cfg)
        with self.assertRaisesRegex(H.GateError, "verify-cfe.json: 'gc_off_rows' must be a list, not None"):
            H.analyse_player(self.edit("verify-cfe.json", lambda d: d.pop("gc_off_rows")), self.run_.cfg)

def elf_bytes(sections):
    """A 64-bit little-endian ELF file with these sections: [(name, type, flags, size)]."""
    st = H.struct
    names, offsets = b"\0", []
    for name, *_ in sections:
        offsets.append(len(names))
        names += name.encode() + b"\0"
    strtab = len(names)
    names += b".shstrtab\0"
    shoff = (64 + len(names) + 7) // 8 * 8
    shnum = len(sections) + 2
    head = b"\x7fELF" + bytes([2, 1, 1, 0]) + b"\0" * 8 + st.pack("<HHIQQQIHHHHHH", 3, 62, 1, 0, 0, shoff, 0, 64, 56,
                                                                 0, 64, shnum, shnum - 1)
    body = head + names + b"\0" * (shoff - 64 - len(names)) + b"\0" * 64
    for (name, kind, flags, size), off in zip(sections, offsets):
        body += st.pack("<IIQQQQIIQQ", off, kind, flags, 0, 0, size, 0, 0, 1, 0)
    return body + st.pack("<IIQQQQIIQQ", strtab, 3, 0, 0, 64, len(names), 0, 0, 1, 0)


def macho_bytes(sections, universal=False):
    """A 64-bit Mach-O file (arm64) with one segment of these sections: [(name, size, flags)]."""
    st = H.struct
    cmd = st.pack("<II16sQQQQiiII", 0x19, 72 + 80 * len(sections), b"__TEXT", 0, 0, 0, 0, 7, 5, len(sections), 0)
    for name, size, flags in sections:
        cmd += st.pack("<16s16sQQIIIIIIII", name.encode(), b"__TEXT", 0, size, 0, 0, 0, 0, flags, 0, 0, 0)
    thin = st.pack("<IiiIIIII", 0xFEEDFACF, 0x0100000C, 0, 6, 1, len(cmd), 0, 0) + cmd
    if not universal:
        return thin
    return st.pack(">II", 0xCAFEBABE, 2) + st.pack(">iiIII", 0x01000007, 3, 4096, len(thin), 12) + st.pack(
        ">iiIII", 0x0100000C, 0, 8192, len(thin), 14) + b"\0" * (4096 - 48) + b"\xff" * 4096 + thin


class SizeTests(unittest.TestCase):
    """#86 phase 2b, (a): the code size of each library at IL2CPP's Minimal and High stripping levels."""

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-sizes-")
        self.addCleanup(shutil.rmtree, self.tmp, True)

    def write(self, path, data):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb" if isinstance(data, bytes) else "w") as fh:
            if isinstance(data, (dict, list)):
                json.dump(data, fh)
            else:
                fh.write(data)
        return path

    def test_elf_sections_are_counted_as_size_m_counts_them(self):
        path = self.write(os.path.join(self.tmp, "GameAssembly.so"), elf_bytes([
            (".text", 1, 0x6, 1000), (".plt", 1, 0x6, 24), (".rodata", 1, 0x2, 300), (".data", 1, 0x3, 40),
            (".bss", 8, 0x3, 5000), (".comment", 1, 0x30, 77)]))
        b = H.binary_sizes(path)
        self.assertEqual((b["format"], b["sections"], b["code"], b["other_code"]), ("ELF64", 1000 + 24 + 300 + 40, 1000, 24))
        self.assertEqual(b["unnamed_code"], [])
        self.assertEqual(b["file_bytes"], os.path.getsize(path))
        self.assertEqual([s[0] for s in b["section_list"]], [".text", ".plt", ".rodata", ".data", ".bss"])
        self.assertEqual(b["section_list"][-1], [".bss", 5000, "zero"])
        b = H.binary_sizes(self.write(os.path.join(self.tmp, "b.so"), elf_bytes([
            (".text", 1, 0x6, 1000), (".text.hot", 1, 0x6, 70000), ("il2cpp", 1, 0x6, 5)])))
        self.assertEqual((b["code"], b["unnamed_code"]), (1005, [".text.hot (70,000 B)"]))

    def test_mach_o_sections_of_the_hosts_slice(self):
        sections = [("__text", 1000, 0x80000400), ("il2cpp", 500, 0x80000000), ("__stubs", 24, 0x80000408),
                    ("__const", 276, 0),
                    ("__bss", 5000, 0x1), ("__thread_bss", 64, 0x12)]
        for universal in (False, True):
            path = self.write(os.path.join(self.tmp, "u" if universal else "t"), macho_bytes(sections, universal))
            b = H.binary_sizes(path, arch="arm64")
            self.assertEqual((b["sections"], b["code"]), (1800, 1500), universal)
            self.assertEqual([s[0] for s in b["section_list"]][:2], ["__TEXT,__text", "__TEXT,il2cpp"])
            self.assertEqual(b["format"], "Mach-O 64 (arm64)")
        arm64_only = bytearray(macho_bytes(sections, True))
        arm64_only[8:12] = H.struct.pack(">i", 7)  # 32-bit x86 in the x86_64 slice's place
        with self.assertRaisesRegex(H.GateError, "the universal file has no x86_64 slice"):
            H.binary_sizes(self.write(os.path.join(self.tmp, "a"), bytes(arm64_only)), arch="x86_64")

    def test_the_size_tool_cross_checks_every_section(self):
        elf = {"format": "ELF64", "arch": None, "section_list": [[".text", 1000, "code"], [".rodata", 7, "data"]]}
        macho = {"format": "Mach-O 64 (arm64)", "arch": "arm64",
                 "section_list": [["__TEXT,__text", 1000, "code"], ["__TEXT,il2cpp", 5, "code"], ["__DATA,__bss", 9, "zero"]]}
        gnu = "x.so  :\nsection   size   addr\n.text     1000   0\n.rodata      7   4096\nTotal  1007\n"
        darwin = ("Segment __TEXT: 16384\n\tSection __text: 1000\n\tSection il2cpp: 5\n\ttotal 1005\n"
                  "Segment __DATA: 16384\n\tSection __bss: 9 (zerofill)\n\ttotal 9\ntotal 32768\n")
        calls = []

        def run(cmd, out):
            def fake(c, capture_output, text):
                calls.append(c)
                return subprocess.CompletedProcess(c, 0, out, "")
            return fake

        with mock.patch.object(H.shutil, "which", return_value="/usr/bin/size"):
            with mock.patch.object(H.sys, "platform", "linux"), mock.patch.object(H.subprocess, "run", run(None, gnu)):
                self.assertEqual(H.size_cross_check("x.so", elf), "size -A -d agrees on 2 sections")
                self.assertIsNone(H.size_cross_check("x.dylib", macho))  # GNU size reads no Mach-O
                bad = dict(elf, section_list=[[".text", 999, "code"], [".rodata", 7, "data"]])
                self.assertEqual(H.size_cross_check("x.so", bad), "size -A -d disagrees: .text (999 here, 1000 by size -A -d)")
            with mock.patch.object(H.sys, "platform", "darwin"), mock.patch.object(H.subprocess, "run", run(None, darwin)):
                self.assertEqual(H.size_cross_check("x.dylib", macho), "size -m -arch arm64 agrees on 3 sections")
                self.assertIsNone(H.size_cross_check("x.so", elf))
        self.assertEqual(calls[-1], ["size", "-m", "-arch", "arm64", "x.dylib"])
        with mock.patch.object(H.shutil, "which", return_value=None):
            self.assertIsNone(H.size_cross_check("x.so", elf))

    def build(self, root, config, level, sections=1000, managed=None, cpp=None, version="6000.0.85f2", folder=None,
              **more):
        """An IL2CPP build of a project of PROJECT_CONFIGS in root/<folder (default: the level)>; more: other facts."""
        variant = H.PROJECT_CONFIGS[config]["variant"]
        d = os.path.join(root, folder or level, "StandaloneLinux64", variant)
        facts = {"config": H.size_build_config(level), "variant": variant, "unity_version": version,
                 "scripting_backend": "IL2CPP", "configuration": "Release", "il2cpp_compiler_configuration": "Release",
                 "il2cpp_code_generation": "OptimizeSpeed", "managed_stripping": level.capitalize(),
                 "editor_code_optimization": "Release", "variant_defines": "NOPE_UNITASK",
                 "extra_defines": ";".join(H.PROJECT_CONFIGS[config]["defines"]), "target": "StandaloneLinux64",
                 "result": "Succeeded", "executable": "regression.x86_64"}
        facts.update(more)
        self.write(os.path.join(d, "build.txt"), "".join("{}={}\n".format(k, v) for k, v in facts.items()))
        self.write(os.path.join(d, "regression.x86_64"), "")
        self.write(os.path.join(d, "GameAssembly.so"), elf_bytes([(".text", 1, 0x6, sections), (".rodata", 1, 0x2, 7)]))
        self.write(os.path.join(d, "regression_Data", "il2cpp_data", "Metadata", "global-metadata.dat"), "m" * 11)
        backup = os.path.join(d, "regression_BackUpThisFolder_ButDontShipItWithYourGame")
        # Not shipped, so not measured: a symbol file of the same name (macOS: GameAssembly.dSYM/.../GameAssembly.dylib).
        self.write(os.path.join(backup, "GameAssembly.dSYM", "DWARF", "GameAssembly.so"), elf_bytes([(".text", 1, 6, 9)]))
        self.write(os.path.join(backup, "global-metadata.dat"), "decoy")
        lib = {"nope": ["NOPE.Runtime"], "both": ["NOPE.Runtime"], "full": ["NOPE.Runtime"], "cfe": [H.CFE_ASSEMBLY],
               "base": []}[config]
        for name in (managed if managed is not None else ["NOPE.Regression." + variant, "UniTask"] + lib):
            # #83: High strips NOPE.Runtime, Minimal keeps package assemblies whole.
            self.write(os.path.join(backup, "Managed", name + ".dll"), "x" * (3 if name == "NOPE.Runtime" and level ==
                                                                             "high" else 5))
        for name, size in (cpp or {"NOPE.Runtime.cpp": 9, "NOPE.Runtime__1.cpp": 1, "Generics__3.cpp": 4,
                                   "mscorlib_CodeGen.c": 2, "UnityEngine.CoreModule.cpp": 3, "Foo.cpp": 1}).items():
            self.write(os.path.join(backup, "il2cppOutput", name), "c" * size)
        return d

    def project(self, config, extra=None, lock=None, unity_version="6000.0.85f2"):
        """A size project after its builds: its ProjectVersion.txt, setup's manifest.json (and extra), the lock that
        resolved it (lock: edits of it, {package: entry or None}), and for cfe the pinned DLL as sizes-setup copies it."""
        project = os.path.join(self.tmp, "project-" + config)
        self.write(os.path.join(project, "ProjectSettings", "ProjectVersion.txt"),
                   "m_EditorVersion: {}\n".format(unity_version))
        manifest = H.size_manifest(config, project)
        if extra:
            manifest["dependencies"].update(extra)
        self.write(os.path.join(project, "Packages", "manifest.json"), manifest)
        resolved = {k: {"version": v, "depth": 0, "source": "registry", "dependencies": {}}
                    for k, v in manifest["dependencies"].items()}
        if "com.unity.toolchain.linux-x86_64" in resolved:
            resolved["com.unity.toolchain.linux-x86_64"]["dependencies"] = {"com.unity.sysroot": "2.0.10"}
            resolved["com.unity.sysroot"] = {"version": "2.0.10", "depth": 1, "source": "registry", "dependencies": {}}
        for k, v in (lock or {}).items():
            if v is None:
                resolved.pop(k)
            else:
                resolved[k] = v
        self.write(os.path.join(project, "Packages", "packages-lock.json"), {"dependencies": resolved})
        # players.py generate()'s linker file, which never names NOPE.Runtime (#83).
        self.write(os.path.join(project, "Assets", "link.xml"), P.link_xml([H.PROJECT_CONFIGS[config]["variant"]]))
        if H.PROJECT_CONFIGS[config]["cfe"]:
            package = FULL["cfe"]["package"]
            self.write(os.path.join(project, "Assets", "Regression", "Plugins", package, package + ".dll"), CFE_DLL)
        return project

    @staticmethod
    def player_runtime(config, name):
        """The runtime facts a size or stripped player of config writes into the file name: its build's."""
        level = name.rsplit("-", 1)[1][:-5]
        runtime = dict(PLAYER_RUNTIME, player_config=H.size_build_config(level), managed_stripping=level.capitalize(),
                       assemblies={a: OPTIMIZED for a in H.size_smoke_assemblies(config)})
        if "-mono-" in name:  # #83: a stripped Mono player
            runtime.update(name="Mono", framework="Unity 6000.0.85f2 Mono player", scripting_backend="Mono",
                           player_config=H.stripped_build_config(level), il2cpp_compiler_configuration=None,
                           il2cpp_code_generation=None)
        return runtime

    def smoke_file(self, config, cmd, rows):
        """The verify file a size player of config writes for cmd: its runtime facts are the build's."""
        name = os.path.basename(cmd[cmd.index("-regressionOut") + 1])
        frames = cmd[cmd.index(P.FRAMES_OPTION) + 1] if P.FRAMES_OPTION in cmd else None
        return {"schema": 1, "mode": "verify", "runtime": self.player_runtime(config, name), "role": config,
                "variant": H.PROJECT_CONFIGS[config]["variant"], "rows": rows,
                "frame_slice_ops": int(frames) if frames else None}

    def adapters_file(self, cmd):
        """The file a stripped player of full writes in the adapters mode (#224): every check as it should be."""
        name = os.path.basename(cmd[cmd.index("-headToHeadOut") + 1])
        role = cmd[cmd.index("-headToHeadRole") + 1]
        return {"schema": 1, "mode": "adapters", "runtime": self.player_runtime(role, name), "role": role,
                "variant": H.PROJECT_CONFIGS[role]["variant"], "source": "working tree", "frames": 12,
                "rows": [{"id": i, "value": v} for i, v in H.ADAPTER_CHECKS.items()],
                "allocation": [{"id": a[0], "value": "8192 64 70 0"} for a in H.ADAPTER_ALLOCATION]}

    def measure(self, config, builds, project, smoke=None, launcher=None, log="", cross_check=None, cfg=None,
                started=None, keep_log=False, stripped=False, adapters=None):
        """sizes-measure with fake players. smoke(rows) or smoke(rows, data) edits what a player writes; log: what its
        log holds (None: it writes none); cross_check: the size tool's verdict (default: it agrees on every section);
        cfg: the catalogue (default: player_cfg()); started: sizes-local's start of the run; stripped: stripped-measure
        instead (#83, #224: config full); adapters(data, name): edits what a player writes in the adapters mode."""
        cfg = cfg or player_cfg()
        want = H.size_expected_ids(cfg, config)
        fam = H.family_of(cfg)

        self.commands = []

        def process(cmd, run_log, out_file, timeout=None):
            self.commands.append(cmd)
            if "-headToHeadMode" in cmd:
                data = self.adapters_file(cmd)
                if adapters:
                    adapters(data, os.path.basename(out_file))
            else:
                rows = [{"id": i, "checksum": FAMILY_SUM.get(fam[i]["id"], 1), "checksum_stable": True} for i in want]
                data = self.smoke_file(config, cmd, rows)
                if smoke:
                    data["rows"] = smoke(rows) if smoke.__code__.co_argcount == 1 else smoke(rows, data)
            self.write(out_file, data)
            if log is not None:
                self.write(cmd[cmd.index("-logFile") + 1], log)
            with open(run_log, "a", encoding="utf-8") as fh:
                fh.write("a smoke run\n")
            return 1.0

        def size_tool(path, measured):
            return cross_check if cross_check is not None else "size -A -d agrees on {} sections".format(
                len(measured["section_list"]))

        out = os.path.join(self.tmp, ("stripped-" if stripped else "out-") + config)
        # The size tool's cross-check reads real binaries (test_the_size_tool_cross_checks_every_section).
        with mock.patch.object(P, "player_process", process), mock.patch.object(H, "size_cross_check", size_tool), \
                mock.patch.object(H, "load_catalogue", return_value=cfg):
            if stripped:
                code = quiet(H.stripped_measure, argparse.Namespace(project=project, builds=builds, out=out,
                                                                    launcher=launcher))
                return code, read(os.path.join(out, "stripped-{}.json".format(config)))
            code = quiet(H.sizes_measure, argparse.Namespace(config=config, project=project, builds=builds, out=out,
                                                             launcher=launcher, started=started, keep_log=keep_log))
        return code, read(os.path.join(out, "sizes-{}.json".format(config)))

    def test_sizes_measure_reads_both_levels_and_runs_every_row(self):
        builds = os.path.join(self.tmp, "builds")
        for level in H.SIZE_LEVELS:
            self.build(builds, "nope", level, sections=1000 if level == "minimal" else 400)
        code, r = self.measure("nope", builds, self.project("nope", {"com.unity.toolchain.linux-x86_64": "2.0.11"}))
        self.assertEqual((code, r["problems"]), (0, []))
        self.assertEqual(r["build_toolchain"], ["com.unity.toolchain.linux-x86_64"])
        m = r["levels"]["minimal"]
        self.assertEqual((m["binary"]["sections"], m["binary"]["code"]), (1007, 1000))
        self.assertEqual(r["levels"]["high"]["binary"]["sections"], 407)
        self.assertEqual(m["metadata_bytes"], 11)
        self.assertEqual(m["cpp_bytes"], {"NOPE.Runtime": 10, "UnityEngine": 3, "class libraries": 2,
                                          "generic code (all assemblies)": 4, "other": 1})
        self.assertEqual(m["managed_bytes"]["NOPE.Runtime"], 5)
        self.assertTrue(m["smoke"]["ok"])
        self.assertEqual(m["smoke"]["rows"], len(H.size_expected_ids(FULL, "nope")))
        # Frame-sliced, as every head-to-head player runs: 4 of the 8 tight-loop smoke runs of run 48770156266 hit #192's
        # crash at quit, and no frame-sliced player process has logged it.
        self.assertEqual(len(self.commands), 2)
        for cmd in self.commands:
            self.assertEqual(cmd[cmd.index(P.FRAMES_OPTION):cmd.index(P.FRAMES_OPTION) + 2],
                             [P.FRAMES_OPTION, str(H.PLAYER_FRAMES)])
        self.assertEqual(m["smoke"]["frame_slice_ops"], H.PLAYER_FRAMES)
        self.assertEqual(r["defines"], ["NOPE_UNITASK"])

    def test_sizes_measure_empties_run_log_unless_sizes_local_keeps_it(self):
        # #220 review, N1: sizes-local measures four configurations into one folder and keeps one run.log.
        builds = os.path.join(self.tmp, "builds")
        for level in H.SIZE_LEVELS:
            self.build(builds, "nope", level)
        log = os.path.join(self.tmp, "out-nope", "run.log")
        for keep, want in ((True, "base's smoke runs\n" + "a smoke run\n" * 2), (False, "a smoke run\n" * 2)):
            with self.subTest(keep_log=keep):
                self.write(log, "base's smoke runs\n")
                self.measure("nope", builds, self.project("nope"), keep_log=keep)
                self.assertEqual(read(log, False), want)

    def test_sizes_measure_refuses_what_would_not_describe_the_configuration(self):
        builds = os.path.join(self.tmp, "builds")
        for level in H.SIZE_LEVELS:
            self.build(builds, "base", level, managed=["NOPE.Regression.H2HHand", "UniTask", "NOPE.Runtime"])
        code, r = self.measure("base", builds, self.project("base", {"com.unity.ugui": "2.0.0"}),
                               smoke=lambda rows: rows[:-1] + [dict(rows[-1], checksum=-5)])
        self.assertEqual(code, 1)
        text = "\n".join(r["problems"])
        self.assertIn("Packages/manifest.json is not the one sizes-setup writes", text)
        self.assertIn("minimal: the player holds another library", text)
        self.assertIn("A.suspended: its rows return 2 checksums", text)
        self.assertEqual(H.size_expected_ids(FULL, "base"),
                         [r["id"] for f in H.built_catalogue(FULL, set())["families"] for r in f["rows"]
                          if r["library"] == "hand"])
        self.assertFalse([i for i in H.size_expected_ids(FULL, "both") if "awaitable" in i])
        self.assertFalse([i for i in H.size_expected_ids(FULL, "cfe") if "valuetask.cfe" in i])

    def test_sizes_measure_wants_one_build_per_level_with_the_configurations_defines(self):
        builds = os.path.join(self.tmp, "builds")
        self.build(builds, "both", "minimal")
        with self.assertRaisesRegex(H.GateError, "0 builds of H2HNope for il2cpp-size-high"):
            self.measure("both", builds, self.project("both"))
        d = self.build(builds, "nope", "high")  # nope's defines, in both's place
        code, r = self.measure("both", builds, self.project("both"))
        self.assertEqual(code, 1)
        self.assertIn("high: build.txt's extra_defines is 'NOPE_UNITASK', not 'NOPE_UNITASK;NOPE_AWAITABLE'",
                      r["problems"])

    def builds(self, config, **kw):
        builds = os.path.join(self.tmp, "builds-" + config)
        for level in H.SIZE_LEVELS:
            self.build(builds, config, level, **kw)
        return builds

    def test_sizes_measure_refuses_a_build_of_another_level_or_without_its_library(self):
        # #210 review (H8, M11; H10, M12): what the size of a level stands on.
        builds = self.builds("cfe")
        path = os.path.join(builds, "high", "StandaloneLinux64", "H2HCfe", "build.txt")
        with open(path, encoding="utf-8") as fh:
            text = fh.read()
        self.write(path, text.replace("managed_stripping=High", "managed_stripping=Minimal"))
        code, r = self.measure("cfe", builds, self.project("cfe"))
        self.assertEqual(code, 1)
        self.assertIn("high: build.txt's managed_stripping is 'Minimal', not 'High'", r["problems"])
        builds = self.builds("nope", managed=["NOPE.Regression.H2HNope", "UniTask"])
        code, r = self.measure("nope", builds, self.project("nope"))
        self.assertEqual(code, 1)
        self.assertIn("minimal: the player lacks its library: ['NOPE.Regression.H2HNope', 'UniTask']", r["problems"])
        self.assertIn("high: the player lacks its library: ['NOPE.Regression.H2HNope', 'UniTask']", r["problems"])

    def test_sizes_measure_requires_the_size_tools_agreement_on_every_section(self):
        # #210 review (H16, M17; Opus N4c; Neon B1): a disagreement, no size tool, or no section at all.
        builds = self.builds("base")
        for verdict, problem in (
                ("size -A -d disagrees: .text (1000 here, 999 by size -A -d)",
                 "minimal: size -A -d disagrees: .text (1000 here, 999 by size -A -d)"),
                ("size -A -d agrees on 1 sections", "minimal: size -A -d agrees on 1 sections"),
                ("size -A -d failed: no such file", "minimal: size -A -d failed: no such file")):
            code, r = self.measure("base", builds, self.project("base"), cross_check=verdict)
            self.assertEqual((code, r["problems"][0]), (1, problem), verdict)
        code, r = self.measure("base", builds, self.project("base"))
        self.assertEqual((code, r["problems"]), (0, []))
        out = os.path.join(self.tmp, "out-none")
        with mock.patch.object(P, "player_process", side_effect=H.GateError("no player")), \
                mock.patch.object(H, "size_cross_check", return_value=None), \
                mock.patch.object(H, "load_catalogue", return_value=player_cfg()):
            quiet(H.sizes_measure, argparse.Namespace(config="base", project=self.project("base"), builds=builds,
                                                      out=out, launcher=None))
        self.assertIn("minimal: no size tool on this host reads GameAssembly.so (ELF64), so its sections are not "
                      "cross-checked", read(os.path.join(out, "sizes-base.json"))["problems"])
        empty = self.builds("both")
        for level in H.SIZE_LEVELS:
            self.write(os.path.join(empty, level, "StandaloneLinux64", "H2HNope", "GameAssembly.so"),
                       elf_bytes([(".rodata", 1, 0x2, 7)]))
        code, r = self.measure("both", empty, self.project("both"))
        self.assertIn("minimal: GameAssembly.so has 1 loaded sections and 0 B of code: not a player's code", r["problems"])

    def test_sizes_measure_requires_the_resolved_packages_and_the_pinned_cfe(self):
        # #210 review (Neon B1): the lock after the builds, as players-run's post-build check reads it.
        builds = self.builds("cfe")
        toolchain = {"com.unity.toolchain.linux-x86_64": "2.0.11"}
        code, r = self.measure("cfe", builds, self.project("cfe", toolchain))
        self.assertEqual((code, r["problems"]), (0, []))
        self.assertEqual(r["unity_lock"], {"com.cysharp.unitask": "2.5.11", "com.unity.modules.jsonserialize": "1.0.0",
                                           "com.unity.modules.unitywebrequest": "1.0.0", "com.unity.sysroot": "2.0.10",
                                           "com.unity.toolchain.linux-x86_64": "2.0.11"})
        self.assertEqual(r["cfe"]["dll_sha256"], sha(CFE_DLL))
        project = self.project("cfe", toolchain)
        os.remove(os.path.join(project, "Packages", "packages-lock.json"))
        self.assertIn("Packages/packages-lock.json is missing: the builds did not resolve the project's packages, or "
                      "--project is not the project they built", self.measure("cfe", builds, project)[1]["problems"])
        r = self.measure("cfe", builds, self.project("cfe", toolchain, lock={"com.cysharp.unitask": {
            "version": "2.5.10", "dependencies": {"com.unity.mathematics": "1.3.2"}}}))[1]
        self.assertEqual(r["problems"], [
            "Packages/packages-lock.json resolves com.cysharp.unitask 2.5.10, but manifest.json asks for 2.5.11",
            "the project's packages bring in com.unity.mathematics: a size build would count them as a library's"])
        # Every package brought in is named, however far down the lock (#210 delta reviews: Neon R02, Opus R5).
        r = self.measure("cfe", builds, self.project("cfe", toolchain, lock={
            "com.cysharp.unitask": {"version": "2.5.11", "dependencies": {"com.unity.collections": "2.1.4"}},
            "com.unity.collections": {"version": "2.1.4", "depth": 1, "source": "registry",
                                      "dependencies": {"com.unity.mathematics": "1.3.2"}}}))[1]
        self.assertEqual(r["problems"], [
            "the project's packages bring in com.unity.collections, com.unity.mathematics: a size build would count "
            "them as a library's"])
        # A module the manifest lists is no package brought in (#83: every configuration holds SIZE_MODULES).
        r = self.measure("cfe", builds, self.project("cfe", toolchain, lock={"com.cysharp.unitask": {
            "version": "2.5.11", "dependencies": {"com.unity.modules.jsonserialize": "1.0.0"}}}))[1]
        self.assertEqual(r["problems"], [])
        # #83 (Neon's note on #210's delta): a lock entry that neither the manifest nor the toolchain reaches. The
        # toolchain's own dependencies (com.unity.sysroot above) are reached; so is one a hop further down.
        r = self.measure("cfe", builds, self.project("cfe", toolchain, lock={
            "com.unity.ai.navigation": {"version": "2.0.9", "depth": 0, "source": "registry", "dependencies": {
                "com.unity.modules.ai": "1.0.0"}},
            "com.unity.modules.ai": {"version": "1.0.0", "depth": 1, "source": "builtin", "dependencies": {}},
            "com.unity.sysroot": {"version": "2.0.10", "depth": 1, "source": "registry", "dependencies": {
                "com.unity.sysroot.linux-x86_64": "2.0.9"}},
            "com.unity.sysroot.linux-x86_64": {"version": "2.0.9", "depth": 2, "source": "registry",
                                               "dependencies": {}}}))[1]
        self.assertEqual(r["problems"], [
            "Packages/packages-lock.json holds com.unity.ai.navigation, com.unity.modules.ai, which neither "
            "manifest.json nor the build toolchain reaches: a size build would count them as a library's"])
        self.assertEqual(r["unity_lock"]["com.unity.ai.navigation"], "2.0.9")
        nope = self.builds("nope")
        r = self.measure("nope", nope, self.project("nope", lock={H.NOPE_PACKAGE: None}))[1]
        self.assertEqual(len(r["problems"]), 1)
        self.assertRegex(r["problems"][0], "^Packages/packages-lock.json resolves com.kwanjoong.nope None, but "
                                           "manifest.json asks for file:.*/Packages/Unity-NOPE$")
        project = self.project("cfe")
        self.write(os.path.join(project, "Assets", "Regression", "Plugins", "CSharpFunctionalExtensions",
                                "CSharpFunctionalExtensions.dll"), b"another build of CFE")
        r = self.measure("cfe", builds, project)[1]
        self.assertEqual(r["problems"], ["the project's CSharpFunctionalExtensions.dll has SHA-256 {}, but catalogue.json "
                                         "pins {} for CFE {}'s netstandard2.0 asset".format(
                                             sha(b"another build of CFE"), sha(CFE_DLL), FULL["cfe"]["version"])])
        # #210 delta reviews: no DLL at all (Neon R08), and the other asset catalogue.json pins, net8.0 (Opus R12).
        dll = os.path.join(project, "Assets", "Regression", "Plugins", "CSharpFunctionalExtensions",
                           "CSharpFunctionalExtensions.dll")
        os.remove(dll)
        self.assertEqual(self.measure("cfe", builds, project)[1]["problems"], [
            "the project's CSharpFunctionalExtensions.dll has SHA-256 None, but catalogue.json pins {} for CFE {}'s "
            "netstandard2.0 asset".format(sha(CFE_DLL), FULL["cfe"]["version"])])
        cfg = player_cfg()
        cfg["cfe"]["dll_sha256"]["net8.0"] = sha(b"the net8.0 asset")
        self.write(dll, b"the net8.0 asset")
        self.assertEqual(self.measure("cfe", builds, project, cfg=cfg)[1]["problems"], [
            "the project's CSharpFunctionalExtensions.dll has SHA-256 {}, but catalogue.json pins {} for CFE {}'s "
            "netstandard2.0 asset".format(sha(b"the net8.0 asset"), sha(CFE_DLL), FULL["cfe"]["version"])])

    def test_sizes_measure_takes_the_asset_and_the_editor_of_the_projects_unity_version(self):
        # #86 phase 3b: Unity 7's cfe project holds CFE's net8.0 asset, and its builds are that Editor's.
        builds = os.path.join(self.tmp, "builds")
        for level in H.SIZE_LEVELS:
            self.build(builds, "cfe", level, version="7000.0.0a23")
        project = self.project("cfe", unity_version="7000.0.0a23")
        cfg = player_cfg()
        cfg["cfe"]["dll_sha256"]["net8.0"] = sha(b"the net8.0 asset")

        def unity7(rows, data):
            data["runtime"]["unity_version"] = "7000.0.0a23"
            return rows

        self.assertEqual(self.measure("cfe", builds, project, smoke=unity7, cfg=cfg)[1]["problems"], [
            "the project's CSharpFunctionalExtensions.dll has SHA-256 {}, but catalogue.json pins {} for CFE {}'s "
            "net8.0 asset".format(sha(CFE_DLL), sha(b"the net8.0 asset"), FULL["cfe"]["version"])])
        self.write(os.path.join(project, "Assets", "Regression", "Plugins", "CSharpFunctionalExtensions",
                                "CSharpFunctionalExtensions.dll"), b"the net8.0 asset")
        code, r = self.measure("cfe", builds, project, smoke=unity7, cfg=cfg, started="2026-12-11T17:57:48Z")
        self.assertEqual((code, r["problems"]), (0, []))
        self.assertEqual(r["cfe"], {"version": FULL["cfe"]["version"], "asset": "net8.0",
                                    "dll_sha256": sha(b"the net8.0 asset")})
        self.assertEqual(r["what"], "base and CFE's rows, with CFE's net8.0 DLL as a plugin")
        self.assertEqual(r["started"], "2026-12-11T17:57:48Z")  # sizes-local's start: a workstation's run
        self.assertNotIn("started", self.measure("cfe", builds, project, smoke=unity7, cfg=cfg)[1])  # by hand
        # Builds of another Editor than the project's.
        nope = self.project("nope", unity_version="7000.0.0a23")
        self.assertEqual(self.measure("nope", self.builds("nope"), nope)[1]["problems"], [
            "{}: build.txt's unity_version is '6000.0.85f2', not '7000.0.0a23'".format(level)
            for level in H.SIZE_LEVELS])

    def test_unity_7s_size_projects_build_net8_with_unity_6s_rows(self):
        # #86 phase 3b: the variants evaluated for net8.0, without the row define that evaluation sets, and CFE's
        # net8.0 asset; the cfe project's plugin unconstrained on Unity 7 only.
        src = self.write(os.path.join(self.tmp, "src", "A.cs"), "class A {}\n")
        dll = self.write(os.path.join(self.tmp, "src", "CSharpFunctionalExtensions.dll"), b"the net8.0 asset")
        package = FULL["cfe"]["package"]
        units = {"Harness": {"name": "NOPE.Regression.Harness", "files": [(src, "A.cs")], "defines": [],
                             "metadata": [], "packages": [], "references": [], "plugins": []},
                 "H2HCfe": {"name": "NOPE.Regression.H2HCfe", "files": [(src, "Cfe/A.cs")],
                            "defines": ["NOPE_UNITASK", "H2H_CFE_VALUETASK"], "metadata": [], "packages": ["UniTask"],
                            "references": [], "plugins": [package]}}
        seen, assets = [], []

        def evaluate(project, props=(), plugins=()):
            seen.append(list(props))
            name = os.path.basename(os.path.dirname(project))
            return copy.deepcopy(units["Harness" if name not in units else name])

        def cfe_dll(cfg, asset=H.PLAYER_CFE_ASSET):
            assets.append(asset)
            return dll

        metas = {}
        with mock.patch.object(P, "evaluate", evaluate), mock.patch.object(H, "player_cfe_dll", cfe_dll):
            for version in ("7000.0.0a23", "6000.0.85f2"):
                project = os.path.join(self.tmp, "p-" + version)
                quiet(H.sizes_setup, argparse.Namespace(config="cfe", project=project, unity_version=version,
                                                        github_output=None))
                plugins = os.path.join(project, "Assets", "Regression", "Plugins", package)
                with open(os.path.join(plugins, package + ".dll.meta")) as fh:
                    metas[version] = fh.read()
                with open(os.path.join(project, "Assets", "Regression", "Variants", "H2HCfe", "csc.rsp")) as fh:
                    self.assertEqual(fh.read(), "-define:NOPE_UNITASK\n", version)
        self.assertEqual([p for p in seen if p], [["TargetFramework=net8.0"], ["TargetFramework=netstandard2.1"]])
        self.assertEqual(assets, ["net8.0", "netstandard2.0"])
        self.assertIn("  defineConstraints: []\n", metas["7000.0.0a23"])
        self.assertIn("  defineConstraints:\n  - NOPE_REGRESSION_VARIANT_H2HCFE\n", metas["6000.0.85f2"])
        self.assertEqual(H.size_what("cfe", "6000.0.85f2"),
                         "base and CFE's rows, with CFE's netstandard2.0 DLL as a plugin")
        self.assertEqual(H.size_framework("7000.0.0a23"), "net8.0")
        # A meta without a constraint is not one sizes-setup wrote: nothing is lifted silently.
        project = os.path.join(self.tmp, "p-7000.0.0a23")
        with self.assertRaisesRegex(H.GateError, "no define constraint to lift"):
            H.lift_plugin_constraint(project, package)

    def test_sizes_local_builds_measures_and_removes_each_configuration_then_reports(self):
        unity = os.path.join(self.tmp, "Unity.app", "Contents", "MacOS", "Unity")
        self.write(unity, "#!/bin/sh\n")
        os.chmod(unity, 0o755)
        calls = []

        def setup(args):
            calls.append(("setup", args.config, args.unity_version))
            self.assertFalse(os.path.exists(args.project), "a run starts from the project sizes-setup writes")
            self.write(os.path.join(args.project, "Library", "big"), "x")
            self.write(os.path.join(args.project, "global.json"), "{}")  # Unity 7 writes it

        def build(editor, project, out, config, level):
            calls.append(("build", config, level))
            self.write(os.path.join(out, "unity-build.log"), "log of {} {}".format(config, level))
            self.write(os.path.join(out, H.SIZE_CONFIGS[config]["variant"], "build.txt"), "level={}\n".format(level))

        def measure(args):
            calls.append(("measure", args.config, args.started, args.builds))
            self.assertTrue(os.path.isdir(os.path.join(args.project, "Library")))
            self.write(os.path.join(args.out, "sizes-{}.json".format(args.config)), {})
            return 0

        def report(args):
            calls.append(("report", [os.path.basename(f) for f in args.files], os.path.basename(args.tables)))
            return 0

        with mock.patch.object(H, "editor_version", return_value="7000.0.0a23"), \
                mock.patch.object(H, "LOCAL_ROOT", os.path.join(self.tmp, "Local")), \
                mock.patch.object(H, "utc_now", return_value="2026-12-11T17:57:48Z"), \
                mock.patch.object(H, "sizes_setup", setup), mock.patch.object(H, "size_build", build), \
                mock.patch.object(H, "sizes_measure", measure), mock.patch.object(H, "sizes_report", report):
            # A project left by an interrupted run is removed before setup.
            self.write(os.path.join(self.tmp, "Local", "7000.0.0a23", "Sizes", "base", "Library", "old"), "x")
            code = quiet(H.sizes_local, argparse.Namespace(unity=unity, unity_version=None,
                                                           out=os.path.join(self.tmp, "out")))
        self.assertEqual(code, 0)
        root = os.path.join(self.tmp, "Local", "7000.0.0a23", "Sizes")
        self.assertEqual(calls, [c for config in H.SIZE_CONFIGS for c in (
            ("setup", config, "7000.0.0a23"), ("build", config, "minimal"), ("build", config, "high"),
            ("measure", config, "2026-12-11T17:57:48Z", os.path.join(root, "Builds", config)))] + [
            ("report", ["sizes-{}.json".format(c) for c in H.SIZE_CONFIGS], "tables-sizes.json")])
        self.assertEqual(sorted(os.listdir(root)), ["Builds"])
        self.assertEqual(os.listdir(os.path.join(root, "Builds")), [])
        out = os.path.join(self.tmp, "out", "sizes-7000.0.0a23", "20261211T175748Z")
        self.assertEqual(sorted(os.listdir(os.path.join(out, "logs"))),
                         sorted("build-{}-{}.log".format(c, lv) for c in H.SIZE_CONFIGS for lv in H.SIZE_LEVELS))
        with open(os.path.join(out, "builds", "cfe-high.txt")) as fh:
            self.assertEqual(fh.read(), "level=high\n")
        # A failed build stops the run, and its project is removed all the same.
        with mock.patch.object(H, "editor_version", return_value="7000.0.0a23"), \
                mock.patch.object(H, "LOCAL_ROOT", os.path.join(self.tmp, "Local")), \
                mock.patch.object(H, "sizes_setup", setup), \
                mock.patch.object(H, "size_build", side_effect=H.GateError("the minimal build of base failed")):
            with self.assertRaisesRegex(H.GateError, "the minimal build of base failed"):
                quiet(H.sizes_local, argparse.Namespace(unity=unity, unity_version=None,
                                                        out=os.path.join(self.tmp, "out")))
        self.assertFalse(os.path.exists(os.path.join(root, "base")))
        linux_unity = os.path.join(self.tmp, "opt-unity")
        self.write(linux_unity, "#!/bin/sh\n")
        os.chmod(linux_unity, 0o755)
        with self.assertRaisesRegex(H.GateError, "is not inside a Unity.app bundle"):
            H.sizes_local(argparse.Namespace(unity=linux_unity, unity_version=None, out=self.tmp))
        with self.assertRaisesRegex(H.GateError, "Unity Editor not found:"):
            H.sizes_local(argparse.Namespace(unity="/opt/no-such-unity", unity_version=None, out=self.tmp))

    def test_a_size_build_is_the_ci_jobs_build_with_the_disk_floor(self):
        cmds = []

        def run(cmd):
            cmds.append(cmd)
            return subprocess.CompletedProcess(cmd, 0)

        out = os.path.join(self.tmp, "b", "minimal")
        with mock.patch.object(H.subprocess, "run", run), \
                mock.patch.object(H.shutil, "disk_usage", return_value=mock.Mock(free=30 * 1024 ** 3)):
            quiet(H.size_build, "/U", "proj", out, "both", "high")
        self.assertEqual(cmds, [["/U", "-batchmode", "-nographics", "-quit", "-projectPath", os.path.abspath("proj"),
                                 "-releaseCodeOptimization", "-logFile", os.path.join(out, "unity-build.log"),
                                 "-executeMethod", P.BUILD_METHOD, "-regressionConfig", "il2cpp-size-high",
                                 "-regressionVariants", "H2HNope", "-regressionDefines", "NOPE_UNITASK,NOPE_AWAITABLE",
                                 "-regressionOut", out]])
        cmds.clear()
        with mock.patch.object(H.subprocess, "run", run), \
                mock.patch.object(H.shutil, "disk_usage", return_value=mock.Mock(free=H.LOCAL_DISK_FLOOR)):
            quiet(H.size_build, "/U", "proj", out, "both", "high")  # at the floor: enough (#220 review, N5)
        self.assertEqual(len(cmds), 1)
        with mock.patch.object(H.subprocess, "run", lambda cmd: subprocess.CompletedProcess(cmd, 3)), \
                mock.patch.object(H.shutil, "disk_usage", return_value=mock.Mock(free=30 * 1024 ** 3)):
            with self.assertRaisesRegex(H.GateError, "the high build of both failed \\(exit 3\\)"):
                quiet(H.size_build, "/U", "proj", out, "both", "high")
        cmds.clear()
        with mock.patch.object(H.subprocess, "run", run), \
                mock.patch.object(H.shutil, "disk_usage", return_value=mock.Mock(free=24 * 1024 ** 3)):
            with self.assertRaisesRegex(H.GateError,
                                        "24.0 GB free, under 25 GB: the high build of both is not started"):
                H.size_build("/U", "proj", out, "both", "high")
        self.assertEqual(cmds, [])

    def test_the_smoke_run_is_the_levels_player_frame_sliced_stable_and_whole(self):
        # #210 review (H11, M13; H13, M14; M16; Neon N3; Opus B1): what the smoke run proves about the player.
        builds = self.builds("nope")
        project = self.project("nope")
        code, r = self.measure("nope", builds, project, launcher="xvfb-run --auto-servernum")
        self.assertEqual((code, r["problems"]), (0, []))
        self.assertEqual([cmd[:2] for cmd in self.commands], [["xvfb-run", "--auto-servernum"]] * 2)
        self.assertEqual(r["levels"]["high"]["smoke"]["checksums"]["A.completed"], FAMILY_SUM["A.completed"])

        def problems(smoke=None, log=""):
            return self.measure("nope", builds, project, smoke=smoke, log=log)[1]["levels"]["minimal"]["smoke"]["problems"]

        def tight(rows, data):
            data["frame_slice_ops"] = None
            return rows

        self.assertEqual(problems(tight), ["ran with frame_slice_ops None, not 4096"])
        self.assertEqual(problems(lambda rows: [dict(rows[0], checksum_stable=False)] + rows[1:]),
                         ["{}: the checksum changed between calls".format(H.size_expected_ids(FULL, "nope")[0])])

        def other(change):
            def edit(rows, data):
                change(data)
                return rows
            return problems(edit)

        self.assertEqual(other(lambda d: d.update(role="both")),
                         ["smoke-nope-minimal.json is verify mode of H2HNope as both, not verify of H2HNope as nope"])
        self.assertEqual(other(lambda d: d["runtime"].update(player_config="il2cpp-release",
                                                             managed_stripping="Minimal")),
                         ["the player's player_config is 'il2cpp-release', not 'il2cpp-size-minimal'"])
        self.assertEqual(other(lambda d: d["runtime"].update(development_build=True)),
                         ["the player's development_build is True, not False"])
        self.assertEqual(other(lambda d: d["runtime"].update(unity_version="6000.0.86f1")),
                         ["the player's unity_version is '6000.0.86f1', not '6000.0.85f2'"])
        self.assertEqual(other(lambda d: d["runtime"]["assemblies"].pop("NOPE.Runtime")), [
            "the player lists the assemblies ['NOPE.Regression.H2HNope', 'NOPE.Regression.Harness', "
            "'NOPE.Regression.Player', 'UniTask'], not ['NOPE.Regression.H2HNope', 'NOPE.Regression.Harness', "
            "'NOPE.Regression.Player', 'NOPE.Runtime', 'UniTask'] (P-13)"])
        self.assertEqual(other(lambda d: d["runtime"]["assemblies"].update({"NOPE.Runtime": "DisableOptimizations"})),
                         ["NOPE.Runtime is not known to be optimized ('DisableOptimizations'): P-13"])
        # #210 delta reviews (Neon R04, R05, R07; Opus R6, R13): each fact on its own.
        self.assertEqual(other(lambda d: d.update(mode="mixed")),
                         ["smoke-nope-minimal.json is mixed mode of H2HNope as nope, not verify of H2HNope as nope"])
        self.assertEqual(other(lambda d: d.update(variant="H2HHand")),
                         ["smoke-nope-minimal.json is verify mode of H2HHand as nope, not verify of H2HNope as nope"])
        self.assertEqual(other(lambda d: d["runtime"].update(scripting_backend="Mono")),
                         ["the player's scripting_backend is 'Mono', not 'IL2CPP'"])
        self.assertEqual(other(lambda d: d["runtime"].update(managed_stripping="High")),
                         ["the player's managed_stripping is 'High', not 'Minimal'"])
        self.assertEqual(other(lambda d: d["runtime"]["assemblies"].update({"NOPE.Runtime": "no DebuggableAttribute"})),
                         ["NOPE.Runtime is not known to be optimized ('no DebuggableAttribute'): P-13"])
        self.assertEqual(other(lambda d: d["runtime"]["assemblies"].update({"CSharpFunctionalExtensions": OPTIMIZED})), [
            "the player lists the assemblies ['CSharpFunctionalExtensions', 'NOPE.Regression.H2HNope', "
            "'NOPE.Regression.Harness', 'NOPE.Regression.Player', 'NOPE.Runtime', 'UniTask'], not "
            "['NOPE.Regression.H2HNope', 'NOPE.Regression.Harness', 'NOPE.Regression.Player', 'NOPE.Runtime', "
            "'UniTask'] (P-13)"])
        # #192: the crash at quit, which a player survives with exit code 0.
        for line in ("Received signal SIGSEGV (11) - code:1 errno:0 addr:0x20",
                     "Got a SIGSEGV while executing native code. This usually indicates"):
            self.assertEqual(problems(log="row 31 done\n" + line + "\n"),
                             ["the player crashed, though it reported (#192): " + line])
        self.assertEqual(problems(log=None), ["no player log (smoke-nope-minimal.log)"])
        self.assertEqual(H.size_smoke_assemblies("cfe"), ["CSharpFunctionalExtensions", "NOPE.Regression.H2HCfe",
                                                          "NOPE.Regression.Harness", "NOPE.Regression.Player", "UniTask"])
        self.assertEqual(H.size_smoke_assemblies("base"), ["NOPE.Regression.H2HHand", "NOPE.Regression.Harness",
                                                           "NOPE.Regression.Player", "UniTask"])

    def record(self, config, sections, commit="c" * 40):
        levels = {}
        for level, n in zip(H.SIZE_LEVELS, sections):
            levels[level] = {"build": {"unity_version": "6000.0.85f2", "target": "StandaloneLinux64",
                                       "il2cpp_compiler_configuration": "Release",
                                       "il2cpp_code_generation": "OptimizeSpeed"},
                             "binary": {"sections": n, "code": n // 2, "file_bytes": n + 100, "format": "ELF64",
                                        "arch": None, "section_list": [[".text", n // 2, "code"],
                                                                       [".rela.dyn", n // 10, "data"],
                                                                       [".rodata", n - n // 2 - n // 10, "data"]]},
                             "metadata_bytes": n // 10, "cpp_bytes": {"x": 1}, "managed_bytes": {"NOPE.Runtime": 3},
                             "smoke": {"ok": True, "rows": len(H.size_expected_ids(FULL, config)), "problems": [],
                                       "checksums": {"P.enum": 11, "A.completed": 12}}}
        packages = dict({"com.cysharp.unitask": "2.5.11", "com.unity.toolchain.linux-x86_64": "2.0.11"},
                        **({H.NOPE_PACKAGE: "file:../../Packages/Unity-NOPE"} if H.SIZE_CONFIGS[config]["nope"] else {}))
        cfe = ({"cfe": {"version": FULL["cfe"]["version"], "asset": H.PLAYER_CFE_ASSET,
                        "dll_sha256": FULL["cfe"]["dll_sha256"][H.PLAYER_CFE_ASSET]}}
               if H.SIZE_CONFIGS[config]["cfe"] else {})
        return {"schema": 1, "kind": H.SIZE_KIND, "config": config, "variant": H.SIZE_CONFIGS[config]["variant"],
                "what": H.size_what(config, "6000.0.85f2"),
                "defines": list(H.SIZE_CONFIGS[config]["defines"]), "commit": commit, "date": "2026-12-11",
                "unity_packages": packages, "build_toolchain": ["com.unity.toolchain.linux-x86_64"], "problems": [],
                "levels": levels, "changes": False, **cfe,
                "github": {"server_url": "https://github.com", "repository": "o/r", "run_id": "9", "run_attempt": "1"}}

    def files(self, records):
        return [self.write(os.path.join(self.tmp, "s", "sizes-{}.json".format(r["config"])), r) for r in records]

    def test_sizes_report_gives_what_each_library_adds(self):
        files = self.files([self.record("base", (1000, 500)), self.record("nope", (3000, 800)),
                            self.record("cfe", (5000, 750)), self.record("both", (3500, 800))])
        t = H.size_tables(H.read_sizes(files))
        self.assertEqual(t["problems"], [])
        d = {(x["config"], x["against"]): x for x in t["levels"]["minimal"]["deltas"]}
        self.assertEqual((d[("nope", "base")]["sections"], d[("cfe", "base")]["sections"]), (2000, 4000))
        self.assertEqual((d[("both", "base")]["sections"], d[("both", "nope")]["sections"]), (2500, 500))
        self.assertEqual(d[("nope", "base")]["code"], 1000)
        self.assertEqual(t["levels"]["high"]["deltas"][3]["sections"], 0)
        md = H.size_markdown(t)
        self.assertIn("## Managed Stripping Level Minimal", md)
        self.assertIn("| nope over base | +2,000 B | +200 B | +1,000 B | +2,000 B | +200 B |", md)
        self.assertIn("| both | nope with NOPE_AWAITABLE: both of NOPE's backends compiled, the same call sites | "
                      "NOPE_UNITASK, NOPE_AWAITABLE |", md)
        self.assertIn("[run 9](https://github.com/o/r/actions/runs/9)", md)
        out = os.path.join(self.tmp, "t.md")
        self.assertEqual(quiet(H.sizes_report, argparse.Namespace(files=files, tables=None, markdown=out,
                                                                  summary=None)), 0)

    def test_sizes_report_refuses_files_that_are_not_one_commits_four(self):
        records = [self.record(c, (1000, 1000)) for c in H.SIZE_CONFIGS]
        with self.assertRaisesRegex(H.GateError, "no size file of both"):
            H.read_sizes(self.files(records[:3]))
        with self.assertRaisesRegex(H.GateError, "sizes-nope.json: a second file of nope"):
            H.read_sizes(self.files(records) + [self.files(records)[1]])
        broken = copy.deepcopy(records[1])
        broken["levels"].pop("high")
        broken["problems"] = ["high: the build failed"]
        with self.assertRaisesRegex(H.GateError, r"sizes-nope.json: levels \['minimal'\], not \['minimal', 'high'\]"):
            H.read_sizes(self.files(records[:1] + [broken] + records[2:]))
        # Not one file holds its packages: refused, not a KeyError, nor four equal absences (#210 delta review, Neon).
        bare = copy.deepcopy(records)
        for r in bare:
            r.pop("unity_packages")
        with self.assertRaisesRegex(H.GateError, "sizes-base.json: no record of the Unity packages its project "
                                                 "resolved"):
            H.read_sizes(self.files(bare))

        def differ(change, what, first="base"):
            r = copy.deepcopy(records)
            change(r[3])
            with self.assertRaisesRegex(H.GateError, "the size files differ in {}: {} .*; both ".format(what, first)):
                H.read_sizes(self.files(r))

        # #210 review (Neon B1, Opus N6): files of another commit, Unity, target, binary or packages are not compared.
        differ(lambda r: r.update(commit="d" * 40), "commit")
        differ(lambda r: r["levels"]["high"]["build"].update(unity_version="6000.0.86f1"),
               "unity_version of the builds", "base minimal")
        differ(lambda r: r["levels"]["minimal"]["build"].update(target="StandaloneOSX"),
               "target of the builds", "base minimal")
        differ(lambda r: r["levels"]["high"]["binary"].update(format="Mach-O 64 (arm64)"),
               r"format of the builds' binary", "base minimal")
        differ(lambda r: r["levels"]["minimal"]["binary"].update(arch="x86_64"), r"arch of the builds' binary",
               "base minimal")
        differ(lambda r: r["levels"]["minimal"]["build"].update(il2cpp_code_generation="OptimizeSize"),
               "il2cpp_code_generation of the builds", "base minimal")
        differ(lambda r: r["levels"]["high"]["build"].update(il2cpp_compiler_configuration="Debug"),
               "il2cpp_compiler_configuration of the builds", "base minimal")
        # #222 review (Neon B2): every file's High builds of another Editor, target or binary than their Minimal ones.
        # Round 2: and the IL2CPP settings the size depends on.
        for part, key, value in (("build", "unity_version", "6000.9.99f1"), ("build", "target", "StandaloneOSX"),
                                 ("binary", "format", "Mach-O 64 (arm64)"), ("binary", "arch", "arm64"),
                                 ("build", "il2cpp_compiler_configuration", "Master"),
                                 ("build", "il2cpp_code_generation", "OptimizeSize")):
            with self.subTest(key=key):
                high = copy.deepcopy(records)
                for r in high:
                    r["levels"]["high"][part][key] = value
                with self.assertRaisesRegex(H.GateError, "the size files differ in {} of the builds.*: base minimal "
                                                         ".*; base high ".format(key)):
                    H.read_sizes(self.files(high))
        differ(lambda r: r["unity_packages"].update({"com.cysharp.unitask": "2.5.10"}), "Unity packages")
        differ(lambda r: r["unity_packages"].update({H.NOPE_PACKAGE: "file:elsewhere"}), "NOPE's package", "nope")
        differ(lambda r: r.update(build_toolchain=[]), "build toolchain")
        records[2]["levels"]["high"]["smoke"] = {"ok": False, "rows": 9, "problems": ["ran 9 rows, not the 10 it builds"]}
        records[2]["problems"] = ["high: smoke run: ran 9 rows, not the 10 it builds"]
        t = H.size_tables(H.read_sizes(self.files(records)))
        self.assertEqual(t["problems"], ["cfe: high: smoke run: ran 9 rows, not the 10 it builds"])
        self.assertIn("**failed**: ran 9 rows, not the 10 it builds", H.size_markdown(t))
        self.assertEqual(quiet(H.sizes_report, argparse.Namespace(files=self.files(records), tables=None, markdown=None,
                                                                  summary=None)), 1)

    def test_compare_and_publish_refuse_the_size_tables(self):
        # #210 delta review (Opus, nit): refused as a size run's tables, not under a player run's name only; #86 phase
        # 3: sizes-publish publishes them, with a rule of its own.
        records = [self.record(c, (1000, 1000)) for c in H.SIZE_CONFIGS]
        path = self.write(os.path.join(self.tmp, "tables-sizes.json"), H.size_tables(H.read_sizes(self.files(records))))
        why = "tables-sizes.json is a size run's tables \\(sizes-report\\): sizes-publish publishes them, not compare or publish"
        with self.assertRaisesRegex(H.GateError, why):
            H.compare(argparse.Namespace(a=path, b=path, out=None))
        with self.assertRaisesRegex(H.GateError, why):
            H.publish(argparse.Namespace(run1=path, run2=path, also=None), os.path.join(self.tmp, "data"),
                      os.path.join(self.tmp, "page.md"))
        self.assertFalse(os.path.exists(os.path.join(self.tmp, "data")))

    def test_sizes_report_compares_each_familys_checksum_across_the_configurations(self):
        # #210 review (Opus N4b): base's families have one row each, so only another configuration can disagree.
        records = [self.record(c, (1000, 1000)) for c in H.SIZE_CONFIGS]
        records[0]["levels"]["minimal"]["smoke"]["checksums"]["A.completed"] = 13
        records[2]["levels"]["high"]["smoke"]["checksums"] = {}
        t = H.size_tables(H.read_sizes(self.files(records)))
        self.assertEqual(t["problems"], ["cfe high: the smoke run recorded no family checksums",
                                         "A.completed: the smoke runs return 2 checksums: base minimal 13, base high 12, "
                                         "nope minimal 12, nope high 12, cfe minimal 12, both minimal 12, both high 12"])

    def test_sizes_report_does_not_depend_on_the_order_of_its_files(self):
        records = [self.record(c, (1000 + 10 * k, 900)) for k, c in enumerate(H.SIZE_CONFIGS)]
        records[1]["problems"] = ["minimal: x"]
        records[3]["problems"] = ["high: y"]
        files = self.files(records)
        tables = [H.size_tables(H.read_sizes(f)) for f in (files, files[::-1], files[1:] + files[:1])]
        self.assertEqual(json.dumps(tables[0]), json.dumps(tables[1]))
        self.assertEqual(json.dumps(tables[0]), json.dumps(tables[2]))
        self.assertEqual(list(tables[0]["environment"]["unity_packages"]), list(H.SIZE_CONFIGS))
        self.assertEqual(tables[0]["problems"], ["nope: minimal: x", "both: high: y"])

    def test_the_size_tables_say_what_elf_s_sections_hold_and_a_dirty_tree(self):
        # #210 review (Opus N1): on ELF, "sections" holds the dynamic linker's tables, which size -m never counted.
        records = [self.record(c, (1000 * (k + 1), 900)) for k, c in enumerate(H.SIZE_CONFIGS)]
        t = H.size_tables(H.read_sizes(self.files(records)))
        self.assertEqual({c: r["dynamic"] for c, r in t["levels"]["minimal"]["rows"].items()},
                         {"base": 100, "nope": 200, "cfe": 300, "both": 400})
        md = H.size_markdown(t)
        self.assertIn("| base | 1,000 B | 100 B | 500 B | 1,100 B | 100 B | 13 rows, every checksum its family's |", md)
        self.assertIn("On ELF they include the dynamic linker's tables (`.rela.dyn`, `.rela.plt`, `.dynsym`, `.dynstr`, "
                      "`.hash`, `.gnu.hash`, `.gnu.version`, `.gnu.version_r`, `.gnu.version_d`, `.dynamic`: the Dynamic "
                      "column)", md)
        self.assertEqual(H.dynamic_bytes([[".rela.dyn", 5, "data"], [".dynsym", 2, "data"], [".text", 9, "code"],
                                          [".dynamic", 3, "zero"]]), 7)
        self.assertNotIn("uncommitted", md)
        records[2]["changes"] = True
        self.assertIn("> Built from a working tree with uncommitted changes to NOPE's runtime or these suites: not the "
                      "sizes of commit cccccccccccc.", H.size_markdown(H.size_tables(H.read_sizes(self.files(records)))))

    def test_the_size_units_hold_each_library_as_a_game_does(self):
        runtime = os.path.join(H.NOPE_PACKAGE_DIR, "Runtime", "Core", "Result.cs")
        units = {
            "H2HNope": {"name": "NOPE.Regression.H2HNope", "files": [
                ("/s/Common/Catalogue.cs", "Common/Catalogue.cs"), ("/s/Nope/NopeRows.cs", "Nope/NopeRows.cs"),
                (runtime, "Runtime/Core/Result.cs")], "defines": ["NOPE_UNITASK"],
                "metadata": [("NopeVariantSource", "working tree")], "packages": ["UniTask"],
                "references": ["UniTask", "NOPE.Regression.Harness"], "plugins": []},
            "H2HCfe": {"name": "NOPE.Regression.H2HCfe", "files": [("/s/Cfe/CfeRows.cs", "Cfe/CfeRows.cs")],
                       "defines": ["NOPE_UNITASK"], "metadata": [], "packages": ["UniTask"], "references": [],
                       "plugins": [FULL["cfe"]["package"]]}}
        seen = []

        def evaluate(project, props=(), plugins=()):
            seen.append(list(props))
            return copy.deepcopy(units[os.path.basename(os.path.dirname(project))])

        with mock.patch.object(P, "evaluate", evaluate), mock.patch.object(H, "player_cfe_dll", return_value="c.dll"):
            nope, plugins = H.size_unit(FULL, "nope")
            self.assertEqual(([f[1] for f in nope["files"]], plugins), (["Common/Catalogue.cs", "Nope/NopeRows.cs"], {}))
            self.assertEqual(nope["references"][-1], "NOPE.Runtime")
            self.assertIn((P.MEASURED_ASSEMBLY_KEY, "NOPE.Runtime"), nope["metadata"])
            base, _ = H.size_unit(FULL, "base")
            self.assertEqual(base["name"], "NOPE.Regression.H2HHand")
            self.assertEqual([f[1] for f in base["files"]], ["Common/Catalogue.cs", "Hand/HandRows.cs"])
            cfe, plugins = H.size_unit(FULL, "cfe")
            self.assertEqual(plugins, {FULL["cfe"]["package"]: "c.dll"})
            self.assertTrue(all(p == ["TargetFramework=" + H.PLAYER_FRAMEWORK] for p in seen), seen)  # no H2HPlayer
            units["H2HNope"]["files"] = units["H2HNope"]["files"][:2]
            with self.assertRaisesRegex(H.GateError, "compiles no file of Packages/Unity-NOPE/Runtime"):
                H.size_unit(FULL, "both")
        manifest = H.size_manifest("both", os.path.join(H.SIZE_PROJECTS, "both"))
        self.assertEqual(manifest["dependencies"]["com.kwanjoong.nope"], "file:../../../../../../../Packages/Unity-NOPE")
        self.assertNotIn("com.kwanjoong.nope", H.size_manifest("cfe", self.tmp)["dependencies"])

    def test_the_linker_files_are_the_generated_one_which_never_names_nope(self):
        # #83: what keeps code in a size player is players.py's link.xml (the call sites, the harness, the player), and
        # nothing else: no other linker file in the project or in NOPE's package, and none that names NOPE.Runtime.
        builds = self.builds("nope")
        project = self.project("nope")
        self.assertEqual(H.link_xml_problems(project, "H2HNope"), [])
        self.assertNotIn("NOPE.Runtime", P.link_xml(["H2HNope"]))
        self.assertNotIn("UniTask", P.link_xml(["H2HNope"]))
        link = os.path.join(project, "Assets", "link.xml")
        self.write(link, P.link_xml(["H2HNope"]).replace("</linker>", '  <assembly fullname="NOPE.Runtime" '
                                                                      'preserve="all" />\n</linker>'))
        code, r = self.measure("nope", builds, project)
        self.assertEqual((code, r["problems"]), (1, [
            "Assets/link.xml is not the one players.py writes for H2HNope: a linker file that keeps more would hide what "
            "stripping does to NOPE"]))
        # Nor one that keeps UniTask whole, or any other assembly the generated file leaves to the linker.
        self.write(link, P.link_xml(["H2HNope"]).replace("</linker>", '  <assembly fullname="UniTask" '
                                                                      'preserve="all" />\n</linker>'))
        self.assertEqual(H.link_xml_problems(project, "H2HNope"), [
            "Assets/link.xml is not the one players.py writes for H2HNope: a linker file that keeps more would hide what "
            "stripping does to NOPE"])
        self.write(link, P.link_xml(["H2HNope"]))
        self.write(os.path.join(project, "Assets", "Plugins", "Link.XML"), "<linker />")
        self.write(os.path.join(project, "Packages", "com.example.embedded", "link.xml"), "<linker />")
        self.assertEqual(H.link_xml_problems(project, "H2HNope"), [
            "the linker files are {}, {}, {}, not Assets/link.xml alone".format(
                os.path.join("Assets", "Plugins", "Link.XML"), os.path.join("Assets", "link.xml"),
                os.path.join("Packages", "com.example.embedded", "link.xml"))])
        package = os.path.join(self.tmp, "Unity-NOPE")
        self.write(os.path.join(package, "Runtime", "link.xml"), "<linker />")
        os.remove(os.path.join(project, "Assets", "Plugins", "Link.XML"))
        shutil.rmtree(os.path.join(project, "Packages", "com.example.embedded"))
        with mock.patch.object(H, "NOPE_PACKAGE_DIR", package):
            problems = H.link_xml_problems(project, "H2HNope")
        self.assertEqual(len(problems), 1)
        self.assertRegex(problems[0], r"^the linker files are Assets.link\.xml, .*Unity-NOPE.Runtime.link\.xml, not ")
        os.remove(link)
        self.assertEqual(H.link_xml_problems(project, "H2HNope"), ["the linker files are none, not Assets/link.xml alone"])

    def test_a_size_projects_sources_root_nothing_but_the_players_entry_points(self):
        # #224 (Opus N2 of #222): a linker root in the test project's own sources (the harness, the rows, the players,
        # their build script) could keep NOPE code that no row calls, and High's check only sees a whole assembly kept.
        project = self.project("nope")
        assets = os.path.join(project, "Assets", "Regression")
        main = os.path.join(assets, "Player", "Runtime", "PlayerMain.cs")
        h2h = os.path.join(assets, H.PLAYER_H2H_FOLDER, "HeadToHeadPlayer.cs")
        self.write(main, "class PlayerMain {\n  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]\n"
                         "  static void OnLoad() {}\n}\n")
        self.write(h2h, "class HeadToHeadPlayer { [UnityEngine.RuntimeInitializeOnLoadMethodAttribute] static void OnLoad() {} }\n")
        # A comment or a string is not a root; csc.rsp files as players.py writes them are fine.
        self.write(os.path.join(assets, "Harness", "Notes.cs"), '// [Preserve] here would keep it\n'
                                                               'class Notes { string s = "DynamicDependency"; }\n')
        self.write(os.path.join(assets, "Harness", "NOPE.Regression.Harness.asmdef"), "{}")
        self.write(os.path.join(assets, "Harness", "csc.rsp"), "-langversion:9.0\n")
        variant = os.path.join(assets, "Variants", "H2HNope")
        self.write(os.path.join(variant, "NOPE.Regression.H2HNope.asmdef"), "{}")
        self.write(os.path.join(variant, "csc.rsp"), "-define:NOPE_UNITASK\n-langversion:9.0\n")
        self.assertEqual(H.size_source_problems(project), [])
        self.assertEqual(H.size_project_problems("nope", project, {}), [])

        self.write(os.path.join(variant, "Nope", "Keep.cs"),
                   'class Keep {\n  [DynamicDependency(DynamicallyAccessedMemberTypes.All, "NOPE.Runtime.Core.Result.Result`2",'
                   ' "NOPE.Runtime")]\n  static void K() {}\n}\n')
        self.write(os.path.join(assets, "Player", "Editor", "Links.cs"),
                   "class Links : IUnityLinkerProcessor { }\n")
        self.write(main, read(main, False) + "class Late { [RuntimeInitializeOnLoadMethod] static void L() {} }\n")
        self.write(os.path.join(assets, "Harness", "Interpolated.cs"),
                   'class I { string s = $"{nameof(PreserveAttribute)}"; }\n')
        self.write(os.path.join(assets, "Harness", "Broken.cs"), "class Broken {\n")
        self.write(os.path.join(assets, "Harness", "HiddenRoot.cs"), "[Pre\u200cserve] class HiddenRoot { }\n")
        self.write(os.path.join(variant, "csc.rsp"), "-define:NOPE_UNITASK\n-resource:link.xml\n")
        self.write(os.path.join(project, "Assets", "csc.rsp"), "-define:X\n")
        self.write(os.path.join(assets, "Harness", "mcs.rsp"), "-define:X\n")
        package = os.path.join(self.tmp, "Unity-NOPE")
        self.write(os.path.join(package, "Runtime", "Kept.cs"), "[Preserve] class Kept { }\n")
        self.write(os.path.join(package, "Samples~", "Sample.cs"), "[Preserve] class Sample { }\n")  # Unity skips it
        self.write(os.path.join(package, "Runtime", ".hidden", "Kept.cs"), "[Preserve] class Hidden { }\n")
        with mock.patch.object(H, "NOPE_PACKAGE_DIR", package):
            problems = H.size_source_problems(project)
            measured = H.size_project_problems("nope", project, {})
        self.assertEqual(measured[-len(problems):], problems)
        self.assertEqual([p.split(":")[0] for p in problems], [
            "Assets/Regression/Harness/Broken.cs", "Assets/Regression/Harness/HiddenRoot.cs",
            "Assets/Regression/Harness/mcs.rsp",
            "Assets/Regression/Variants/H2HNope/csc.rsp", "Assets/csc.rsp",
            # NOPE's package, outside the repository here: by its path (repo_path), which sorts first.
            os.path.join(package, "Runtime", "Kept.cs") + " line 1 names Preserve",
            "Assets/Regression/Harness/Interpolated.cs line 1 names Preserve",
            "Assets/Regression/Player/Editor/Links.cs line 1 names IUnityLinkerProcessor",
            "Assets/Regression/Player/Runtime/PlayerMain.cs line 2, 5 names RuntimeInitializeOnLoadMethod",
            "Assets/Regression/Variants/H2HNope/Nope/Keep.cs line 2 names DynamicDependency"])
        self.assertIn("a format character U+200C", problems[1])
        self.assertIn("(the entry point holds 1, this file 2)", problems[8])
        self.assertIn("('-resource:link.xml')", problems[3])
        self.assertIn("could add a reference or a linker descriptor", problems[4])

    def test_the_repositorys_test_sources_root_nothing_but_the_entry_points(self):
        # #224: the sources sizes-setup copies into a size project (Scenarios/, Harness/, Player/ of both suites) hold the
        # roots SIZE_LINKER_ROOTS allows and no other, so a new one fails here before a size build does.
        copies = {os.path.join(P.PLAYER_SRC, "Runtime", "PlayerMain.cs"): "Assets/Regression/Player/Runtime/PlayerMain.cs",
                  os.path.join(H.PLAYER_H2H_SRC, "HeadToHeadPlayer.cs"):
                      "Assets/Regression/{}/HeadToHeadPlayer.cs".format(H.PLAYER_H2H_FOLDER)}
        found = {}
        for top in (os.path.join(H.SUITE, "Scenarios"), H.PLAYER_H2H_SRC, os.path.dirname(P.HARNESS_PROJECT), P.PLAYER_SRC):
            # Any case of the extension, as size_source_problems and Unity take a script (A.CS is one; #249).
            for path in sorted(glob.glob(os.path.join(glob.escape(top), "**", "*"), recursive=True)):
                if not (os.path.isfile(path) and path.lower().endswith(".cs")):
                    continue
                with open(path, encoding="utf-8-sig") as fh:
                    for _, root in H.cs_source.linker_roots(fh.read()):
                        key = (copies.get(path, path), root)
                        found[key] = found.get(key, 0) + 1
        self.assertEqual(found, H.SIZE_LINKER_ROOTS)

    def test_the_entry_point_check_reads_a_source_of_any_case(self):
        # #249 (the review of #241): the check above globbed *.cs, which is case-sensitive, while size_source_problems
        # and Unity take Extra.CS as a script; so a root in one was caught only by a size build. Here a copy of
        # Scenarios/ with such a file must fail the check.
        tmp = tempfile.mkdtemp(prefix="h2h-cs-case-")
        self.addCleanup(shutil.rmtree, tmp, True)
        shutil.copytree(os.path.join(H.SUITE, "Scenarios"), os.path.join(tmp, "Scenarios"))
        with open(os.path.join(tmp, "Scenarios", "Extra.CS"), "w", encoding="utf-8") as fh:
            fh.write("[UnityEngine.Scripting.Preserve] class Extra {}\n")
        with mock.patch.object(H, "SUITE", tmp):
            with self.assertRaises(AssertionError) as caught:
                self.test_the_repositorys_test_sources_root_nothing_but_the_entry_points()
        self.assertIn("Extra.CS", str(caught.exception))
        os.remove(os.path.join(tmp, "Scenarios", "Extra.CS"))
        with mock.patch.object(H, "SUITE", tmp):  # the copy alone passes: only the planted file failed it
            self.test_the_repositorys_test_sources_root_nothing_but_the_entry_points()

    def test_the_high_players_must_have_stripped_nope_runtime(self):
        # #83: the evidence that the linker treated NOPE.Runtime as a game's. Minimal keeps a package assembly whole
        # (run 48793002576: 153,088 B), High strips what the call sites do not reach (14,336 B).
        builds = os.path.join(self.tmp, "builds")
        for level in H.SIZE_LEVELS:
            self.build(builds, "nope", level, managed=["NOPE.Regression.H2HNope", "UniTask", "NOPE.Runtime"])
        os.remove(os.path.join(builds, "high", "StandaloneLinux64", "H2HNope",
                               "regression_BackUpThisFolder_ButDontShipItWithYourGame", "Managed", "NOPE.Runtime.dll"))
        self.write(os.path.join(builds, "high", "StandaloneLinux64", "H2HNope",
                                "regression_BackUpThisFolder_ButDontShipItWithYourGame", "Managed", "NOPE.Runtime.dll"),
                   "x" * 5)
        code, r = self.measure("nope", builds, self.project("nope"))
        self.assertEqual((code, r["problems"]), (1, [
            "IL2CPP: NOPE.Runtime.dll is 5 B at High and 5 B at Minimal: the linker did not strip it, so something keeps "
            "it whole"]))
        self.assertEqual(H.stripped_build_problems("Mono", {"high": {"NOPE.Runtime": 7}, "disabled": {
            "NOPE.Runtime": 6}}, "high", "disabled"), [
            "Mono: NOPE.Runtime.dll is 7 B at High and 6 B at Disabled: the linker did not strip it, so something keeps "
            "it whole"])
        self.assertEqual(H.stripped_build_problems("Mono", {"high": {"NOPE.Runtime": 5}, "disabled": {
            "NOPE.Runtime": 6}}, "high", "disabled"), [])
        # #222 review: the Mono players' witnesses. NOPE.Runtime.dll smaller at High than at Disabled and at Minimal,
        # and UniTask.dll smaller at Minimal than at Disabled (the linker ran at Minimal).
        ok = {"disabled": {"NOPE.Runtime": 9, "UniTask": 6}, "minimal": {"NOPE.Runtime": 8, "UniTask": 5},
              "high": {"NOPE.Runtime": 4, "UniTask": 3}}
        self.assertEqual(H.mono_stripping_problems(ok), [])
        self.assertEqual(H.mono_stripping_problems(dict(ok, minimal={"NOPE.Runtime": 4, "UniTask": 6})), [
            "Mono: NOPE.Runtime.dll is 4 B at High and 4 B at Minimal: the linker did not strip it, so something keeps "
            "it whole",
            "Mono: UniTask.dll is 6 B at Minimal and 6 B at Disabled: the linker did not strip it, so something keeps "
            "it whole"])
        self.assertEqual(H.mono_stripping_problems(dict(ok, high={"NOPE.Runtime": 9, "UniTask": 3})), [
            "Mono: NOPE.Runtime.dll is 9 B at High and 9 B at Disabled: the linker did not strip it, so something keeps "
            "it whole",
            "Mono: NOPE.Runtime.dll is 9 B at High and 8 B at Minimal: the linker did not strip it, so something keeps "
            "it whole"])
        # A player without the library is a problem of its own (stripped-measure, sizes-measure), not this one.
        self.assertEqual(H.stripped_build_problems("Mono", {"high": {}, "disabled": {"NOPE.Runtime": 6}}, "high",
                                                   "disabled"), [])
        # Only NOPE's configurations: base and cfe hold no NOPE.Runtime.
        self.assertEqual(self.measure("cfe", self.builds("cfe"), self.project("cfe"))[1]["problems"], [])

    def mono_build(self, root, level, nope_bytes=None, unitask_bytes=None, **facts):
        d = os.path.join(root, level, "StandaloneLinux64", "H2HNope")
        build = {"config": H.stripped_build_config(level), "variant": "H2HNope", "unity_version": "6000.0.85f2",
                 "scripting_backend": "Mono", "configuration": "Release", "managed_stripping": level.capitalize(),
                 "editor_code_optimization": "Release", "variant_defines": "NOPE_UNITASK;NOPE_AWAITABLE",
                 "extra_defines": "NOPE_UNITASK;NOPE_AWAITABLE", "target": "StandaloneLinux64", "result": "Succeeded",
                 "executable": "regression.x86_64"}
        build.update(facts)
        self.write(os.path.join(d, "build.txt"), "".join("{}={}\n".format(k, v) for k, v in build.items()))
        self.write(os.path.join(d, "regression.x86_64"), "")
        for name in ("NOPE.Regression.H2HNope", "NOPE.Regression.Harness", "NOPE.Regression.Player", "UniTask",
                     "mscorlib", "NOPE.Runtime"):
            n = ({"disabled": 9, "minimal": 9, "high": 4}[level] if nope_bytes is None else nope_bytes) \
                if name == "NOPE.Runtime" else ({"disabled": 6, "minimal": 5, "high": 3}[level] if unitask_bytes is None
                                                else unitask_bytes) if name == "UniTask" else 5
            if n:
                self.write(os.path.join(d, "regression_Data", "Managed", name + ".dll"), "x" * n)
        return d

    def mono_builds(self, **kw):
        """full's stripped players (#83, #224): Mono at every level, and IL2CPP at High (kw["il2cpp"]: build()'s)."""
        builds = os.path.join(self.tmp, "mono")
        for level in H.STRIPPED_LEVELS:
            self.mono_build(builds, level, **kw.get(level, {}))
        self.build(builds, "full", "high", folder="il2cpp-high", **kw.get("il2cpp", {}))
        return builds

    def test_stripped_measure_runs_fulls_project_as_mono_players_at_every_level_and_il2cpp_at_high(self):
        # #83: Mono at Disabled, Minimal and High (where CFE 3.7.0 throws at its first Result extension call), NOPE as
        # its package; each player runs every row once, frame-sliced, as a size build's smoke run. #224: the project is
        # full (both's, with its rows on Awaitable), an IL2CPP player at High joins them, and each player also runs NOPE's
        # Unity adapters once.
        builds = self.mono_builds()
        project = self.project("full", {"com.unity.toolchain.linux-x86_64": "2.0.11"})
        code, r = self.measure("full", builds, project, stripped=True, launcher="xvfb-run --auto-servernum")
        self.assertEqual((code, r["problems"]), (0, []))
        self.assertEqual((r["kind"], r["config"], r["variant"], r["backend"], r["defines"], r["rows"]),
                         (H.STRIPPED_KIND, "full", "H2HNope", "Mono", ["NOPE_UNITASK", "NOPE_AWAITABLE"], ["H2H_AWAITABLE"]))
        self.assertEqual(sorted(r["levels"]), sorted(H.STRIPPED_LEVELS))
        self.assertEqual(list(r["il2cpp_levels"]), ["high"])
        self.assertEqual({lv: v["managed_bytes"] for lv, v in r["levels"].items()}, {
            "disabled": {"NOPE.Runtime": 9, "UniTask": 6}, "minimal": {"NOPE.Runtime": 9, "UniTask": 5},
            "high": {"NOPE.Runtime": 4, "UniTask": 3}})
        self.assertEqual(r["il2cpp_levels"]["high"]["managed_bytes"], {"NOPE.Runtime": 3, "UniTask": 5})
        self.assertEqual(r["build_toolchain"], ["com.unity.toolchain.linux-x86_64"])
        self.assertIn("com.unity.modules.unitywebrequest", r["unity_lock"])
        # full's rows are both's and its rows on Awaitable.
        rows = H.size_expected_ids(FULL, "full")
        awaitable = [i for i in rows if "awaitable" in i]
        self.assertTrue(awaitable)
        self.assertEqual([i for i in rows if i not in awaitable], H.size_expected_ids(FULL, "both"))
        players = [("mono-" + lv, r["levels"][lv], "mono-stripping-" + lv) for lv in H.STRIPPED_LEVELS]
        players.append(("high", r["il2cpp_levels"]["high"], "il2cpp-size-high"))
        for name, v, build_config in players:
            with self.subTest(player=name):
                self.assertTrue(v["smoke"]["ok"], v["smoke"])
                self.assertEqual(v["smoke"]["file"], "smoke-full-{}.json".format(name))
                self.assertEqual(v["smoke"]["rows"], len(rows))
                self.assertEqual(v["smoke"]["checksums"]["A.completed"], FAMILY_SUM["A.completed"])
                self.assertEqual(v["build"]["config"], build_config)
                self.assertEqual({k: v["adapters"][k] for k in ("ok", "file", "checks", "frames", "problems")},
                                 {"ok": True, "file": "adapters-full-{}.json".format(name),
                                  "checks": len(H.ADAPTER_CHECKS), "frames": 12, "problems": []})
        self.assertEqual(len(self.commands), 8)
        for cmd in self.commands:
            self.assertEqual(cmd[:2], ["xvfb-run", "--auto-servernum"])
        smoke = [c for c in self.commands if "-regressionMode" in c]
        self.assertEqual(len(smoke), 4)
        for cmd in smoke:
            self.assertEqual(cmd[cmd.index(P.FRAMES_OPTION) + 1], str(H.PLAYER_FRAMES))
            self.assertEqual(cmd[cmd.index("-regressionMode") + 1], "verify")
        adapters = [c for c in self.commands if "-headToHeadMode" in c]
        self.assertEqual(len(adapters), 4)
        for cmd in adapters:
            i = cmd.index("-headToHeadMode")
            self.assertEqual(cmd[i:i + 4], ["-headToHeadMode", "adapters", "-headToHeadRole", "full"])
            self.assertNotIn("-regressionMode", cmd)

    def test_the_adapters_check_is_the_variants_and_the_players(self):
        # #224: what ADAPTER_CHECKS holds is what Scenarios/Nope/NopeAdapters.cs writes, in its order, and only full's
        # variant compiles it; the player's adapters mode runs it.
        src = read(os.path.join(H.SUITE, "Scenarios", "Nope", "NopeAdapters.cs"), False)
        self.assertEqual(src.count("#if H2H_ADAPTERS"), 1)
        self.assertEqual(re.findall(r'lines\.Add\("([a-z.]+)\\t"', src), list(H.ADAPTER_CHECKS))
        self.assertIn('Json = "{\\"level\\":7,\\"weapon\\":\\"sword\\",\\"slots\\":[3,1,4]}"', src)
        self.assertEqual(len('{"level":7,"weapon":"sword","slots":[3,1,4]}'.encode("utf-8")), 44)
        self.assertEqual(H.ADAPTER_CHECKS["web.bytes.unitask"], "ok 44 bytes")
        targets = read(os.path.join(H.SUITE, "Variants", "HeadToHead.targets"), False)
        self.assertIn("<PropertyGroup Condition=\"'$(H2HAdapters)' == 'true'\">\n"
                      "    <DefineConstants>$(DefineConstants);H2H_ADAPTERS</DefineConstants>", targets)
        player = read(os.path.join(H.PLAYER_H2H_SRC, "HeadToHeadPlayer.cs"), False)
        self.assertIn('else if (mode == "adapters") Adapters(', player)
        self.assertIn('Method(variant.Assembly, "NOPE.HeadToHead.Adapters", "Run")', player)
        # #164: the allocation rows are ADAPTER_ALLOCATION's, in its order, and run after the checks.
        ids = re.search(r"string\[\] RowIds =\s*\{(.*?)\};", src, re.S).group(1)
        self.assertEqual(re.findall(r'"([a-z.]+)"', ids), [a[0] for a in H.ADAPTER_ALLOCATION])
        rows = re.search(r"enum Row\s*\{(.*?)\}", src, re.S).group(1)
        self.assertEqual([r.strip().replace("UniTask", "unitask.").replace("Awaitable", "awaitable.").replace(
            "Hand", "hand.").replace("ToResult", "toresult.").lower() for r in rows.split(",") if r.strip()],
            [a[0] for a in H.ADAPTER_ALLOCATION])
        self.assertIn('Method(variant.Assembly, "NOPE.HeadToHead.Adapters", "Allocation")', player)
        self.assertIn('Drive("adapters", Then(checks, measures)', player)
        self.assertIn('Lines(w, "allocation", role, allocation);', player)
        for a in H.ADAPTER_ALLOCATION:
            self.assertIn(a[1], ("frame", "request", "read"))
            self.assertTrue(a[2] is None or a[2].startswith("hand."), a)
            self.assertEqual(a[2] is None, a[0].startswith("hand.") or a[0] in ("frames", "toresult.succeeded"), a)
        # Only full's evaluation sets H2HAdapters, and with it H2HPlayer (the rows on Awaitable).
        props = {}
        with mock.patch.object(P, "evaluate", side_effect=lambda project, p=(), plugins=(): props.setdefault(
                len(props), list(p)) and {"name": "NOPE.Regression.H2HNope", "metadata": [], "references": [],
                                          "defines": ["NOPE_UNITASK", "H2H_AWAITABLE", "H2H_ADAPTERS"],
                                          "files": [(os.path.join(H.NOPE_PACKAGE_DIR, "Runtime", "A.cs"), "Runtime/A.cs"),
                                                    ("Common/B.cs", "Common/B.cs")]}):
            full, _ = H.size_unit(FULL, "full")
            both, _ = H.size_unit(FULL, "both")
        self.assertEqual(props[0][1:], ["H2HPlayer=true", "H2HAdapters=true"])
        self.assertEqual(props[1][1:], [])
        self.assertEqual(full["defines"], ["NOPE_UNITASK", "H2H_AWAITABLE", "H2H_ADAPTERS"])
        self.assertEqual(both["defines"], ["NOPE_UNITASK", "H2H_ADAPTERS"])  # a row define it was not given is dropped
        self.assertNotIn("full", H.SIZE_CONFIGS)
        self.assertNotIn("full", H.GATE_CONFIGS)

    def test_stripped_measure_refuses_what_is_not_a_stripped_player_of_full(self):
        project = self.project("full")
        # A build of another stripping level, backend or defines, in the place of one.
        builds = self.mono_builds(minimal={"managed_stripping": "Disabled"}, high={"scripting_backend": "IL2CPP"},
                                  disabled={"extra_defines": "NOPE_UNITASK"},
                                  il2cpp={"scripting_backend": "Mono", "il2cpp_code_generation": "OptimizeSize"})
        code, r = self.measure("full", builds, project, stripped=True)
        self.assertEqual(code, 1)
        for p in ("minimal: build.txt's managed_stripping is 'Disabled', not 'Minimal'",
                  "high: build.txt's scripting_backend is 'IL2CPP', not 'Mono'",
                  "disabled: build.txt's extra_defines is 'NOPE_UNITASK', not 'NOPE_UNITASK;NOPE_AWAITABLE'",
                  "IL2CPP high: build.txt's scripting_backend is 'Mono', not 'IL2CPP'",
                  "IL2CPP high: build.txt's il2cpp_code_generation is 'OptimizeSize', not 'OptimizeSpeed'"):
            self.assertIn(p, r["problems"])
        # Not stripped at High, and a player without its library.
        shutil.rmtree(os.path.join(self.tmp, "mono"))
        r = self.measure("full", self.mono_builds(high={"nope_bytes": 9}), project, stripped=True)[1]
        self.assertEqual(r["problems"], ["Mono: NOPE.Runtime.dll is 9 B at High and 9 B at Disabled: the linker did not "
                                         "strip it, so something keeps it whole",
                                         "Mono: NOPE.Runtime.dll is 9 B at High and 9 B at Minimal: the linker did not "
                                         "strip it, so something keeps it whole"])
        shutil.rmtree(os.path.join(self.tmp, "mono"))
        # Not stripped at Minimal: UniTask.dll as large as at Disabled (#222 review, Opus N8).
        r = self.measure("full", self.mono_builds(minimal={"unitask_bytes": 6}), project, stripped=True)[1]
        self.assertEqual(r["problems"], ["Mono: UniTask.dll is 6 B at Minimal and 6 B at Disabled: the linker did not "
                                         "strip it, so something keeps it whole"])
        shutil.rmtree(os.path.join(self.tmp, "mono"))
        # Not stripped at IL2CPP High (#224): NOPE.Runtime.dll as large as in the Mono player at Disabled.
        builds = self.mono_builds()
        self.write(os.path.join(builds, "il2cpp-high", "StandaloneLinux64", "H2HNope",
                                "regression_BackUpThisFolder_ButDontShipItWithYourGame", "Managed", "NOPE.Runtime.dll"),
                   "x" * 9)
        r = self.measure("full", builds, project, stripped=True)[1]
        self.assertEqual(r["problems"], ["IL2CPP High against Mono: NOPE.Runtime.dll is 9 B at High and 9 B at "
                                         "Disabled: the linker did not strip it, so something keeps it whole"])
        shutil.rmtree(os.path.join(self.tmp, "mono"))
        r = self.measure("full", self.mono_builds(minimal={"nope_bytes": 0}), project, stripped=True)[1]
        self.assertIn("minimal: the player lacks its library: ['NOPE.Regression.H2HNope', 'NOPE.Regression.Harness', "
                      "'NOPE.Regression.Player', 'UniTask', 'mscorlib']", r["problems"])
        # A smoke run that is not the level's player, or that crashed.
        shutil.rmtree(os.path.join(self.tmp, "mono"))
        builds = self.mono_builds()

        def il2cpp(rows, data):
            data["runtime"]["scripting_backend"] = "IL2CPP"
            return rows
        r = self.measure("full", builds, project, stripped=True, smoke=il2cpp)[1]
        self.assertIn("high: smoke run: the player's scripting_backend is 'IL2CPP', not 'Mono'", r["problems"])
        r = self.measure("full", builds, project, stripped=True, log="Received signal SIGSEGV")[1]
        self.assertIn("disabled: smoke run: the player crashed, though it reported (#192): Received signal SIGSEGV",
                      r["problems"])
        self.assertIn("IL2CPP high: NOPE's Unity adapters: the player crashed, though it reported (#192): Received "
                      "signal SIGSEGV", r["problems"])
        r = self.measure("full", builds, project, stripped=True, smoke=lambda rows: rows[:-1])[1]
        self.assertIn("minimal: smoke run: ran {} rows, not the {} it builds".format(
            len(H.size_expected_ids(FULL, "full")) - 1, len(H.size_expected_ids(FULL, "full"))), r["problems"])
        # #224: NOPE's Unity adapters, each as it should return, in the player loop, by the level's player.
        ids = list(H.ADAPTER_CHECKS)

        def adapters(data, name):
            if name == "adapters-full-high.json":
                data["rows"][5]["value"] = "ok 43 bytes"
                data["rows"][9]["value"] = "ok "
            elif name == "adapters-full-mono-minimal.json":
                data["rows"].pop()
                data["frames"] = 0
            elif name == "adapters-full-mono-high.json":
                data.update(mode="probe", role="nope")
                data["runtime"]["managed_stripping"] = "Minimal"
            elif name == "adapters-full-mono-disabled.json":
                raise P.Refused("a development player")
        r = self.measure("full", builds, project, stripped=True, adapters=adapters)[1]
        self.assertEqual(r["problems"], [
            "disabled: NOPE's Unity adapters: the player refused to report: a development player",
            "minimal: NOPE's Unity adapters: ran the checks {}, not {}".format(ids[:-1], ids),
            "minimal: NOPE's Unity adapters: ran in 0 frames: the requests did not wait for the player loop",
            "high: NOPE's Unity adapters: adapters-full-mono-high.json is probe mode of H2HNope as nope, not adapters of "
            "H2HNope as full",
            "high: NOPE's Unity adapters: the player's managed_stripping is 'Minimal', not 'High'",
            "IL2CPP high: NOPE's Unity adapters: web.bytes.unitask returned 'ok 43 bytes', not 'ok 44 bytes'",
            "IL2CPP high: NOPE's Unity adapters: web.refused.awaitable returned 'ok ', not 'ConnectionError'"])
        self.assertFalse(r["levels"]["minimal"]["adapters"]["ok"])
        self.assertTrue(r["levels"]["minimal"]["smoke"]["ok"])

        def exited(data, name):
            if name == "adapters-full-high.json":
                raise H.GateError("the player exited with 1 writing adapters-full-high.json:\nNOPE.HeadToHead.Player: "
                                  "NOPE.Regression.H2HNope has no NOPE.HeadToHead.Adapters")
        r = self.measure("full", builds, project, stripped=True, adapters=exited)[1]
        self.assertEqual(r["problems"], ["IL2CPP high: NOPE's Unity adapters: the player exited with 1 writing "
                                         "adapters-full-high.json:"])
        # #164: the allocation rows, each measured or failed in the player (advisory); a file without them all, in
        # order, or with a row that is neither is a problem of the player.
        alloc = [a[0] for a in H.ADAPTER_ALLOCATION]

        def allocation(data, name):
            if name == "adapters-full-high.json":
                data["allocation"][6]["value"] = "failed: InvalidOperationException: unitask.bytes: a request did not "
                data["allocation"][6]["value"] += "end as the row means"
            elif name == "adapters-full-mono-minimal.json":
                data.pop("allocation")
            elif name == "adapters-full-mono-high.json":
                data["allocation"][1]["value"] = "8192 0 70 0"
                data["allocation"][2]["value"] = "8192 64 70"
                data["allocation"][3]["value"] = None
            elif name == "adapters-full-mono-disabled.json":
                data["allocation"].reverse()
        r = self.measure("full", builds, project, stripped=True, adapters=allocation)[1]
        self.assertEqual(r["problems"], [
            "disabled: NOPE's Unity adapters: measured the allocation rows {}, not {}".format(alloc[::-1], alloc),
            "minimal: NOPE's Unity adapters: measured the allocation rows [], not {}".format(alloc),
            "high: NOPE's Unity adapters: the allocation row hand.text is '8192 0 70 0', not growth, count, frames and "
            "collections",
            "high: NOPE's Unity adapters: the allocation row hand.bytes is '8192 64 70', not growth, count, frames and "
            "collections",
            "high: NOPE's Unity adapters: the allocation row hand.sent is None, not growth, count, frames and "
            "collections"])
        il2cpp = r["il2cpp_levels"]["high"]["adapters"]
        self.assertTrue(il2cpp["ok"])
        self.assertEqual(il2cpp["allocation"]["unitask.bytes"], {
            "failed": "InvalidOperationException: unitask.bytes: a request did not end as the row means"})
        self.assertEqual(il2cpp["allocation"]["frames"], {"growth": 8192, "count": 64, "frames": 70, "collections": 0})
        self.assertEqual(list(il2cpp["allocation"]), alloc)
        # The project's checks are sizes-measure's: its manifest, its lock, its linker files.
        os.remove(os.path.join(project, "Assets", "link.xml"))
        r = self.measure("full", builds, project, stripped=True)[1]
        self.assertEqual(r["problems"], ["the linker files are none, not Assets/link.xml alone"])
        # One build per level.
        shutil.rmtree(os.path.join(builds, "il2cpp-high"))
        with self.assertRaisesRegex(H.GateError, "0 builds of H2HNope for il2cpp-size-high"):
            self.measure("full", builds, self.project("full"), stripped=True)
        shutil.rmtree(os.path.join(builds, "high"))
        with self.assertRaisesRegex(H.GateError, "0 builds of H2HNope for mono-stripping-high"):
            self.measure("full", builds, self.project("full"), stripped=True)

    def test_every_size_configuration_holds_the_modules_of_nopes_adapters(self):
        # #83 (#210, "For #83"): NOPE's module-gated code is compiled only where the modules resolve, so every
        # configuration lists them, base too; the list is the one NOPE.Runtime.asmdef's versionDefines name.
        asmdef = R.load(os.path.join(H.NOPE_PACKAGE_DIR, "Runtime", "NOPE.Runtime.asmdef"), "NOPE.Runtime.asmdef")
        self.assertEqual(sorted(v["name"] for v in asmdef["versionDefines"]), sorted(H.SIZE_MODULES))
        repo = R.load(P.REPO_MANIFEST, "Packages/manifest.json")["dependencies"]
        for config in H.SIZE_CONFIGS:
            deps = H.size_manifest(config, os.path.join(H.SIZE_PROJECTS, config))["dependencies"]
            self.assertEqual({m: deps.get(m) for m in H.SIZE_MODULES}, {m: repo[m] for m in H.SIZE_MODULES}, config)
            self.assertEqual(list(deps), sorted(deps), config)
            self.assertEqual(set(deps) - set(H.SIZE_MODULES) - {H.NOPE_PACKAGE}, {"com.cysharp.unitask"}, config)
        lean = os.path.join(self.tmp, "manifest.json")
        self.write(lean, {"dependencies": {k: v for k, v in repo.items() if k != "com.unity.modules.unitywebrequest"},
                          "scopedRegistries": R.load(P.REPO_MANIFEST, "Packages/manifest.json")["scopedRegistries"]})
        with mock.patch.object(P, "REPO_MANIFEST", lean), \
                self.assertRaisesRegex(H.GateError, "does not list com.unity.modules.unitywebrequest, which every size"):
            H.size_manifest("base", self.tmp)
        self.assertEqual(H.SIZE_CONFIGS["both"]["defines"], ("NOPE_UNITASK", "NOPE_AWAITABLE"))
        self.assertTrue(all(c["defines"] == ("NOPE_UNITASK",) for k, c in H.SIZE_CONFIGS.items() if k != "both"))

    # ---- #83: the code-size and stripped-player gate (sizes-gate)

    def stripped(self, commit="c" * 40, nope=(9, 9, 4), il2cpp=3):
        """stripped-measure's file (#83, #224): full's players, Mono at every level (NOPE.Runtime.dll: nope) and IL2CPP
        at High (il2cpp), each with its smoke run and its run of NOPE's Unity adapters."""
        r = self.record("both", (1000, 1000), commit)
        v = r["levels"]["minimal"]

        def player(backend, level, n):
            return {"build": dict(v["build"], scripting_backend=backend, managed_stripping=level.capitalize()),
                    "managed_bytes": {"NOPE.Runtime": n, "UniTask": 5},
                    "smoke": dict(copy.deepcopy(v["smoke"]), rows=len(H.size_expected_ids(FULL, "full"))),
                    "adapters": {"ok": True, "checks": len(H.ADAPTER_CHECKS), "frames": 12, "problems": [],
                                 "allocation": allocation(backend)}}

        def allocation(backend):
            rows = {a[0]: {"growth": 6400, "count": 64, "frames": 130, "collections": 0} for a in H.ADAPTER_ALLOCATION}
            rows["frames"] = {"growth": 0, "count": 4096, "frames": 4096, "collections": 0}
            rows["unitask.text"] = dict(rows["unitask.text"], growth=9632)
            if backend == "IL2CPP":
                rows["toresult.failed"] = {"failed": "InvalidOperationException: no"}
                rows["awaitable.send"] = dict(rows["awaitable.send"], collections=2)
            return rows
        return dict(r, kind=H.STRIPPED_KIND, config="full", what=H.FULL_CONFIG["what"], backend="Mono",
                    rows=["H2H_AWAITABLE"], levels={lv: player("Mono", lv, n) for lv, n in zip(H.STRIPPED_LEVELS, nope)},
                    il2cpp_levels={"high": player("IL2CPP", "high", il2cpp)})

    def gate_files(self, sizes=None, stripped=None):
        sizes = sizes or [self.record("base", (1000, 500)), self.record("nope", (3000, 800)),
                          self.record("both", (3500, 800))]
        return self.files(sizes) + [self.write(os.path.join(self.tmp, "s", "stripped-full.json"),
                                               stripped or self.stripped())]

    def budget(self, change=None, files=None):
        path = os.path.join(self.tmp, "budget.json")
        if os.path.exists(path):
            os.remove(path)
        quiet(H.gate_write, *H.gate_inputs(files or self.gate_files()), path)
        b = read(path)
        if change:
            change(b)
            self.write(path, b)
        return path

    def gate(self, files, budget):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = H.sizes_gate(argparse.Namespace(files=files, budget=budget, write=False, tables=None, markdown=None,
                                                   summary=None))
        return code, out.getvalue()

    def test_sizes_gate_records_what_nope_adds_and_fails_ten_percent_over_or_two_under(self):
        # #83, coordinator's D1 and D2: sections and code at Minimal and High, nope and both over base; a delta more
        # than 10% above its reference fails, and so does a reference more than 2% above its delta.
        path = self.budget()
        b = read(path)
        self.assertEqual((b["schema"], b["kind"], b["threshold_percent"], b["stale_percent"]),
                         (1, H.SIZE_BUDGET_KIND, 10, 2))
        self.assertEqual(b["deltas"], {"nope over base": {"minimal": {"sections": 2000, "code": 1000},
                                                          "high": {"sections": 300, "code": 150}},
                                       "both over base": {"minimal": {"sections": 2500, "code": 1250},
                                                          "high": {"sections": 300, "code": 150}}})
        self.assertEqual(b["measured"], {
            "run": "https://github.com/o/r/actions/runs/9", "commit": "c" * 40, "unity_version": "6000.0.85f2",
            "target": "StandaloneLinux64", "format": "ELF64",
            # #222 review round 2: the IL2CPP settings the size depends on.
            "il2cpp_compiler_configuration": "Release", "il2cpp_code_generation": "OptimizeSpeed",
            "unity_packages": {"com.cysharp.unitask": "2.5.11", "com.unity.toolchain.linux-x86_64": "2.0.11"},
            "defines": {"base": ["NOPE_UNITASK"], "nope": ["NOPE_UNITASK"], "both": ["NOPE_UNITASK", "NOPE_AWAITABLE"]},
            # #222 review (Opus B2): the rows each configuration runs, from this commit's catalogue.
            "rows": {c: sorted(H.size_expected_ids(FULL, c)) for c in H.GATE_CONFIGS}})
        self.assertEqual([len(b["measured"]["rows"][c]) for c in H.GATE_CONFIGS], [13, 31, 31])
        code, out = self.gate(self.gate_files(), path)
        self.assertEqual(code, 0, out)
        self.assertIn("Resolution: 1 byte.", out)
        self.assertIn("| nope over base (sections) | Minimal | 2,000 B | 2,000 B | +0.00% | 2,200 B | ok |", out)
        self.assertIn("| Mono | High | full | 37 | 4 B | exit 0, every checksum its family's | 10 checks, each as it "
                      "should |", out)
        self.assertIn("| IL2CPP | High | full | 37 | 3 B | exit 0, every checksum its family's | 10 checks, each as it "
                      "should |", out)
        self.assertIn("| IL2CPP | Minimal | base | 13 | 3 B | exit 0, every checksum its family's | not run |", out)
        self.assertEqual(len(H.size_expected_ids(FULL, "full")), 37)  # nope's 31 and 6 on Awaitable
        self.assertNotIn("made of in this run", out)

        def run(nope_minimal_sections):
            nope = self.record("nope", (1000 + nope_minimal_sections, 800))
            nope["levels"]["minimal"]["binary"]["code"] = 1500  # code stays at its reference
            return self.gate(self.gate_files([self.record("base", (1000, 500)), nope, self.record("both", (3500, 800))]),
                             path)

        self.assertEqual(run(2200)[0], 0)  # 10% over is still within the limit: the gate fails above it
        code, out = run(2201)
        self.assertEqual(code, 1)
        self.assertIn("::error title=Code size and stripped players::nope over base at Minimal, sections: 2,201 B is "
                      "10.05% above the reference 2,000 B (the limit is +10%, 2,200 B). If the growth is intended, "
                      "record it in the pull request: python3 dotnet/benchmarks/HeadToHead/tools/headtohead.py "
                      "sizes-gate --write", out)
        self.assertIn("which the Ratchet check passes only with the label ratchet-loosening", out)
        self.assertIn("| **over the limit** |", out)
        self.assertIn("### What nope over base at Minimal is made of in this run", out)
        self.assertIn("Sections: `.text` +1,100 B, `.rodata` +881 B, `.rela.dyn` +220 B.", out)
        self.assertIn("Generated C++: no assembly differs.", out)
        self.assertEqual(run(1961)[0], 0)  # 2,000 is 1.99% above 1,961
        exact = self.budget(lambda b: b["deltas"]["nope over base"]["minimal"].update(sections=2040))
        self.assertEqual(self.gate(self.gate_files(), exact)[0], 0)  # 2,040 is 2% above 2,000: not more
        self.assertEqual(self.gate(self.gate_files(), self.budget(lambda b: b["deltas"]["nope over base"]["minimal"]
                                                                  .update(sections=2041)))[0], 1)
        path = self.budget()
        code, out = run(1960)
        self.assertEqual(code, 1)
        self.assertIn("nope over base at Minimal, sections: 1,960 B is 2.00% under the reference 2,000 B (the "
                      "reference may be 2% above it): record the smaller number with", out)
        self.assertIn("(a lower reference needs no label)", out)
        # both over base is gated as well (D2), at High too, and in code.
        files = self.gate_files([self.record("base", (1000, 500)), self.record("nope", (3000, 800)),
                                 self.record("both", (3500, 900))])
        code, out = self.gate(files, path)
        self.assertEqual(code, 1)
        self.assertIn("both over base at High, sections: 400 B is 33.33% above", out)
        self.assertIn("both over base at High, code: 200 B is 33.33% above", out)
        self.assertNotIn("nope over base at High, sections:", out.split("| Added |")[0])

    def test_sizes_gate_reads_its_budget_strictly(self):
        files = self.gate_files()
        with self.assertRaisesRegex(H.GateError, "budget.json does not exist: record the references from a clean "
                                                 "run's files with python3 .*sizes-gate --write"):
            H.sizes_gate(argparse.Namespace(files=files, budget=os.path.join(self.tmp, "budget.json"), write=False,
                                            tables=None, markdown=None, summary=None))

        def refused(change, message):
            path = self.budget(change)
            with self.assertRaisesRegex(H.GateError, message):
                H.read_budget(path)

        refused(lambda b: b.update(kind="budget"), "not a budget of sizes-gate")
        refused(lambda b: b.update(threshold_percent=10.5), "threshold_percent is not a whole number from 0 to 100")
        refused(lambda b: b.update(stale_percent=-1), "stale_percent is not a whole number from 0 to 100")
        # #222 review (Neon M23): above 100 too.
        refused(lambda b: b.update(threshold_percent=101), "threshold_percent is not a whole number from 0 to 100")
        refused(lambda b: b.update(stale_percent=101), "stale_percent is not a whole number from 0 to 100")
        refused(lambda b: b["measured"].pop("rows"), "`measured` does not name .*defines and rows")
        # #222 review round 2: the IL2CPP settings, as text.
        refused(lambda b: b["measured"].pop("il2cpp_code_generation"), "`measured` does not name .*IL2CPP settings")
        refused(lambda b: b["measured"].update(il2cpp_compiler_configuration=None), "`measured` does not name")
        refused(lambda b: b["measured"].update(il2cpp_compiler_configuration=1), "`measured` does not name")
        refused(lambda b: b["measured"]["rows"].update(nope="A.completed"), "`measured` does not name")
        refused(lambda b: b["measured"]["defines"].update(nope=[1]), "`measured` does not name")
        refused(lambda b: b.update(stale_percent=True), "stale_percent is not a whole number")
        refused(lambda b: b["measured"].update(commit="c" * 12), "`measured` does not name the run, its commit")
        refused(lambda b: b["measured"].pop("defines"), "`measured` does not name")
        refused(lambda b: b["deltas"].pop("both over base"), "`deltas` holds .*, not a reference for each of nope over "
                                                             "base, both over base at minimal and high, in sections and code")
        refused(lambda b: b["deltas"]["nope over base"]["high"].pop("code"), "`deltas` holds")
        refused(lambda b: b["deltas"]["nope over base"]["high"].update(file=1), "`deltas` holds")
        refused(lambda b: b["deltas"].update({"cfe over base": {}}), "`deltas` holds")
        refused(lambda b: b["deltas"]["both over base"]["minimal"].update(code=0),
                r"the reference of both over base at minimal \(code\) is not a whole number above 0: 0")
        refused(lambda b: b["deltas"]["both over base"]["minimal"].update(code=1.0), "is not a whole number above 0")
        path = self.budget()
        with open(path, "a") as fh:
            fh.write("{")
        with self.assertRaisesRegex(H.GateError, "not valid JSON"):
            H.read_budget(path)

    def test_sizes_gate_compares_only_runs_of_the_budgets_platform(self):
        files = self.gate_files()
        for key, value in (("unity_version", "6000.0.86f1"), ("target", "StandaloneOSX"), ("format", "Mach-O"),
                           # #222 review round 2: a budget of other IL2CPP settings measured other code.
                           ("il2cpp_compiler_configuration", "Master"), ("il2cpp_code_generation", "OptimizeSize"),
                           ("unity_packages", {"com.cysharp.unitask": "2.5.10"}),
                           ("defines", {"base": ["NOPE_UNITASK"], "nope": ["NOPE_UNITASK"], "both": ["NOPE_UNITASK"]}),
                           # #222 review (Opus B2): a budget of other rows measured something else.
                           ("rows", dict(H.gate_rows(), nope=H.gate_rows()["nope"][1:]))):
            code, out = self.gate(files, self.budget(lambda b: b["measured"].update({key: value})))
            self.assertEqual(code, 1, key)
            self.assertIn("::error title=Code size and stripped players::the budget was measured with {} {}, this run "
                          "with ".format(key, json.dumps(value, sort_keys=True)), out)
            self.assertIn("re-measure them with python3 dotnet/benchmarks/HeadToHead/tools/headtohead.py sizes-gate "
                          "--write", out)

    def test_sizes_gate_wants_every_player_to_run_every_row_alike_and_the_adapters(self):
        # #83, acceptance 1: Mono at Disabled, Minimal and High, IL2CPP at Minimal and High; every smoke run whole, and
        # each family's checksum the same in every player and in base's hand-written twin. #224: full's players (its
        # Mono ones, and IL2CPP at High) also ran NOPE's Unity adapters, each as it should.
        path = self.budget()
        failed = self.stripped()
        failed["levels"]["high"]["smoke"] = {"ok": False, "rows": 3, "problems": ["the player exited with 134"]}
        failed["problems"] = ["high: smoke run: the player exited with 134"]
        code, out = self.gate(self.gate_files(stripped=failed), path)
        self.assertEqual(code, 1)
        self.assertIn("::error title=Code size and stripped players::full (stripped players): high: smoke run: the "
                      "player exited with 134", out)
        self.assertIn("::error title=Code size and stripped players::full Mono high: the smoke run failed", out)
        self.assertIn("| Mono | High | full | 3 | 4 B | **failed**: the player exited with 134 | 10 checks, each as it "
                      "should |", out)
        # #164: what the adapters allocate in each player that ran them, against the same request by hand (advisory).
        self.assertIn("# What NOPE's Unity adapters allocate (advisory)", out)
        self.assertIn("| Row | What | Mono Disabled | Mono Minimal | Mono High | IL2CPP High |\n|---|---|---|---|---|---|",
                      out)
        self.assertIn("| frames | a frame of the player loop, no request | 0.0 B/frame | 0.0 B/frame | 0.0 B/frame | "
                      "0.0 B/frame |", out)
        self.assertIn("| hand.text | by hand: UnityWebRequest.Get, SendWebRequest, downloadHandler.text, Dispose | "
                      "100.0 B/request | 100.0 B/request | 100.0 B/request | 100.0 B/request |", out)
        self.assertIn("| unitask.text | NopeWebRequest.GetTextUniTask | 150.5 B/request (+50.5 B over hand.text) | ", out)
        self.assertIn("| awaitable.send | NopeWebRequest.SendAwaitable, the request the caller's | 100.0 B/request "
                      "(+0.0 B over hand.sent) | 100.0 B/request (+0.0 B over hand.sent) | 100.0 B/request (+0.0 B over "
                      "hand.sent) | 100.0 B/request (2 collections: not reliable) (+0.0 B over hand.sent) |", out)
        self.assertIn("| toresult.failed | ToResult() of a refused request | 100.0 B/read (+0.0 B over hand.error) | "
                      "100.0 B/read (+0.0 B over hand.error) | 100.0 B/read (+0.0 B over hand.error) | failed: "
                      "InvalidOperationException: no |", out)
        self.assertNotIn("::error title=Code size and stripped players::full IL2CPP high: NOPE's Unity adapters", out)
        other = self.stripped()
        other["levels"]["minimal"]["smoke"]["checksums"]["P.enum"] = 13
        other["il2cpp_levels"]["high"]["smoke"]["checksums"]["A.completed"] = 14
        code, out = self.gate(self.gate_files(stripped=other), path)
        self.assertEqual(code, 1)
        self.assertIn("P.enum: the smoke runs return 2 checksums: base minimal 11, base high 11, nope minimal 11, nope "
                      "high 11, both minimal 11, both high 11, full (Mono) disabled 11, full (Mono) minimal 13", out)
        self.assertIn("A.completed: the smoke runs return 2 checksums: base minimal 12, base high 12, nope minimal 12, "
                      "nope high 12, both minimal 12, both high 12, full (Mono) disabled 12, full (Mono) minimal 12, "
                      "full (Mono) high 12, full (IL2CPP) high 14", out)
        # A smoke run that passed with fewer rows than this commit's catalogue builds (#222 review: the rows the
        # budget records are the catalogue's); full's are its own (#224).
        fewer = self.stripped()
        fewer["levels"]["minimal"]["smoke"] = dict(fewer["levels"]["minimal"]["smoke"], rows=31)
        code, out = self.gate(self.gate_files(stripped=fewer), path)
        self.assertEqual(code, 1)
        self.assertIn("::error title=Code size and stripped players::full Mono minimal: the smoke run ran 31 rows, but "
                      "this commit's catalogue builds 37", out)
        # The adapters: a player whose check failed, or one without its run.
        broken = self.stripped()
        broken["il2cpp_levels"]["high"]["adapters"] = {"ok": False, "checks": 10, "problems": [
            "web.text.awaitable returned 'InvalidJson', not 'ok level 7, weapon sword, slots 3,1,4'"]}
        broken["problems"] = ["IL2CPP high: NOPE's Unity adapters: web.text.awaitable returned 'InvalidJson', not 'ok "
                              "level 7, weapon sword, slots 3,1,4'"]
        broken["levels"]["disabled"].pop("adapters")
        code, out = self.gate(self.gate_files(stripped=broken), path)
        self.assertEqual(code, 1)
        self.assertIn("::error title=Code size and stripped players::full IL2CPP high: NOPE's Unity adapters failed",
                      out)
        self.assertIn("::error title=Code size and stripped players::full Mono disabled: NOPE's Unity adapters failed",
                      out)
        self.assertIn("| IL2CPP | High | full | 37 | 3 B | exit 0, every checksum its family's | **failed**: "
                      "web.text.awaitable returned 'InvalidJson', not 'ok level 7, weapon sword, slots 3,1,4' |", out)
        self.assertIn("| Mono | Disabled | full | 37 | 9 B | exit 0, every checksum its family's | **failed**: the "
                      "adapters did not run |", out)
        sizes = [self.record("base", (1000, 500)), self.record("nope", (3000, 800)), self.record("both", (3500, 800))]
        sizes[1]["problems"] = ["IL2CPP: NOPE.Runtime.dll is 3 B at High and 3 B at Minimal: the linker did not strip it"]
        code, out = self.gate(self.gate_files(sizes), path)
        self.assertEqual(code, 1)
        self.assertIn("nope: IL2CPP: NOPE.Runtime.dll is 3 B at High", out)

    def test_sizes_gate_reads_one_runs_files_of_base_nope_both_and_the_stripped_players(self):
        files = self.gate_files()
        with self.assertRaisesRegex(H.GateError, "0 files of stripped-measure, not one: none"):
            H.gate_inputs(files[:3])
        with self.assertRaisesRegex(H.GateError, "2 files of stripped-measure, not one"):
            H.gate_inputs(files + files[3:])
        with self.assertRaisesRegex(H.GateError, "no size file of both"):
            H.gate_inputs(files[:2] + files[3:])
        cfe = self.files([self.record("cfe", (1000, 500))])
        with self.assertRaisesRegex(H.GateError, "sizes-cfe.json: not a size file of sizes-measure of base, nope, both"):
            H.gate_inputs(files + cfe)
        with self.assertRaisesRegex(H.GateError, "stripped-full.json: commit d{40}, but the size files are of c{40}"):
            H.gate_inputs(self.gate_files(stripped=self.stripped(commit="d" * 40)))
        other = self.stripped()
        other["levels"]["disabled"]["build"]["unity_version"] = "6000.0.86f1"
        with self.assertRaisesRegex(H.GateError, "the disabled player was built by Unity 6000.0.86f1, the size builds "
                                                 "by Unity 6000.0.85f2"):
            H.gate_inputs(self.gate_files(stripped=other))
        # #222 review (Neon B2): the High player alone, of another Editor or target.
        for key, value, message in (("unity_version", "6000.9.99f1", "by Unity 6000.9.99f1, the size builds by Unity "
                                                                     "6000.0.85f2"),
                                    ("target", "StandaloneOSX", "for StandaloneOSX, the size builds for "
                                                                "StandaloneLinux64")):
            other = self.stripped()
            other["levels"]["high"]["build"][key] = value
            with self.assertRaisesRegex(H.GateError, "the high player was built " + message):
                H.gate_inputs(self.gate_files(stripped=other))
            # #224: and the IL2CPP player at High.
            other = self.stripped()
            other["il2cpp_levels"]["high"]["build"][key] = value
            with self.assertRaisesRegex(H.GateError, "the IL2CPP high player was built " + message):
                H.gate_inputs(self.gate_files(stripped=other))
        other = self.stripped()
        other["unity_packages"] = dict(other["unity_packages"], **{"com.cysharp.unitask": "2.5.10"})
        with self.assertRaisesRegex(H.GateError, "its project resolved .*, but both's size project"):
            H.gate_inputs(self.gate_files(stripped=other))
        other = self.stripped()
        other["levels"].pop("minimal")
        with self.assertRaisesRegex(H.GateError, r"levels \['disabled', 'high'\], not \['disabled', 'minimal', 'high'\]"):
            H.gate_inputs(self.gate_files(stripped=other))
        other = self.stripped()
        other.pop("il2cpp_levels")
        with self.assertRaisesRegex(H.GateError, r"IL2CPP levels \[\], not \['high'\]"):
            H.gate_inputs(self.gate_files(stripped=other))
        # stripped-measure's file of another configuration (before #224, nope's).
        with self.assertRaisesRegex(H.GateError, "stripped-full.json: not a file of stripped-measure of full"):
            H.gate_inputs(self.gate_files(stripped=dict(self.stripped(), config="nope")))
        # The order of the files does not matter.
        files = self.gate_files()
        self.assertEqual(H.gate_deltas(H.gate_inputs(files[::-1])[0]), H.gate_deltas(H.gate_inputs(files)[0]))

    def test_sizes_gate_writes_its_markdown_into_a_new_folder_and_reads_a_build_without_generated_cpp(self):
        # #222 review (Neon N2, N6): a build that kept no il2cppOutput (cpp_bytes None) is no TypeError, and
        # --markdown alone creates its folder.
        path = self.budget()
        sizes = [self.record("base", (1000, 500)), self.record("nope", (3000, 800)), self.record("both", (3500, 800))]
        sizes[1]["levels"]["minimal"]["cpp_bytes"] = None
        markdown = os.path.join(self.tmp, "new", "folder", "gate.md")
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = H.sizes_gate(argparse.Namespace(files=self.gate_files(sizes), budget=path, write=False, tables=None,
                                                   markdown=markdown, summary=None))
        self.assertEqual(code, 0, out.getvalue())
        self.assertIn("## Code size and stripped players", read(markdown, as_json=False))
        breakdown = H.gate_breakdown(H.gate_inputs(self.gate_files(sizes))[0], "nope", "base", "minimal")
        self.assertEqual(breakdown["cpp"], [["x", -1]])

    def test_sizes_gate_with_no_file_downloaded_names_what_it_lacks(self):
        # #222 review (Neon N6): the verdict passes what it downloaded, which may be nothing.
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = H.main(["sizes-gate", "--budget", self.budget()])
        self.assertEqual(code, 1)
        self.assertIn("::error title=Head-to-head::0 files of stripped-measure, not one: none", out.getvalue())

    def test_sizes_gate_write_records_a_clean_run_of_ci_and_keeps_the_percentages(self):
        path = self.budget(lambda b: b.update(threshold_percent=5, stale_percent=1))
        sizes = [self.record("base", (1000, 500)), self.record("nope", (3100, 790)), self.record("both", (3500, 800))]
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            H.gate_write(*H.gate_inputs(self.gate_files(sizes)), path)
        b = read(path)
        self.assertEqual((b["threshold_percent"], b["stale_percent"]), (5, 1))
        self.assertEqual(b["deltas"]["nope over base"]["minimal"]["sections"], 2100)
        self.assertIn("nope over base at Minimal, sections: 2,100 B (was 2,000 B, +5.00%: a raise needs the label "
                      "ratchet-loosening)", out.getvalue())
        self.assertIn("nope over base at High, sections: 290 B (was 300 B, -3.33%)\n", out.getvalue())

        def refused(sizes=None, stripped=None, message=""):
            with self.assertRaisesRegex(H.GateError, message):
                quiet(H.gate_write, *H.gate_inputs(self.gate_files(sizes, stripped)), path)

        dirty = [self.record("base", (1000, 500)), self.record("nope", (3000, 800)), self.record("both", (3500, 800))]
        dirty[2]["problems"] = ["minimal: smoke run: ran 9 rows, not the 10 it builds"]
        refused(dirty, message="a budget is recorded from a clean run only:\n- both: minimal: smoke run")
        local = [dict(self.record(c, (1000 * (i + 1), 500)), github={}) for i, c in enumerate(H.GATE_CONFIGS)]
        refused(local, self.stripped(), r"the size files do not name the run of CI that wrote them \(base, nope, both\)")
        # #222 review (Neon N6): every file's run, not base's alone. read_sizes refuses size files of different GitHub
        # runs first (#220 review, B3), naming the one without a run.
        for i, c in enumerate(H.GATE_CONFIGS[1:], 1):
            one_local = [self.record("base", (1000, 500)), self.record("nope", (3000, 800)),
                         self.record("both", (3500, 800))]
            one_local[i]["github"] = {}
            refused(one_local, message=r"the size files differ in GitHub run: .*\b{} null".format(c))
        refused(stripped=dict(self.stripped(), github={}), message=r"do not name the run .*\(full \(stripped players\)\)")
        other = self.stripped()
        other["github"] = dict(other["github"], run_id="10")
        refused(stripped=other, message="the size files come from different runs: base .*runs/9; .*full "
                                        "\\(stripped players\\) .*runs/10")
        changed = self.stripped()
        changed["changes"] = True
        refused(stripped=changed, message="built from a working tree with uncommitted changes")
        self.assertEqual(read(path)["deltas"]["nope over base"]["minimal"]["sections"], 2100)
        # #224, #193: the files of one run's attempts, as a re-run of the failed jobs leaves them (the verdict reads
        # them so): one run, and the budget names the newest attempt.
        rerun = [self.record("base", (1000, 500)), self.record("nope", (3000, 800)), self.record("both", (3500, 800))]
        rerun[1]["github"] = dict(rerun[1]["github"], run_attempt="3")
        rerun_stripped = self.stripped()
        rerun_stripped["github"] = dict(rerun_stripped["github"], run_attempt="2")
        quiet(H.gate_write, *H.gate_inputs(self.gate_files(rerun, rerun_stripped)), path)
        self.assertEqual(read(path)["measured"]["run"], "https://github.com/o/r/actions/runs/9/attempts/3")
        quiet(H.gate_write, *H.gate_inputs(self.gate_files()), path)
        self.assertEqual(read(path)["measured"]["run"], "https://github.com/o/r/actions/runs/9")
        other = self.stripped()
        other["github"] = dict(other["github"], run_id="10", run_attempt="2")
        refused(stripped=other, message="the size files come from different runs: base .*runs/9; .*full "
                                        "\\(stripped players\\) .*runs/10/attempts/2")

    # ---- #224: develop's push runs (Opus N5 of #222)

    def test_a_failing_push_run_on_develop_keeps_one_tracking_issue(self):
        # Strict up-to-date checks are off on develop: two pull requests that each pass can together put it over the
        # budget. The push run's failure opens one issue (or comments on the open one) with what the gate named.
        path = self.budget(lambda b: b["deltas"]["nope over base"]["minimal"].update(sections=1500))
        tables = os.path.join(self.tmp, "verdict", "gate.json")
        with contextlib.redirect_stdout(io.StringIO()):
            code = H.sizes_gate(argparse.Namespace(files=self.gate_files(), budget=path, write=False, tables=tables,
                                                   markdown=None, summary=None))
        self.assertEqual(code, 1)
        body = H.gate_tracking_body("failed", tables, "https://x/runs/5", "d" * 40)
        self.assertTrue(body.startswith("The code-size gate failed on `develop` at dddddddddddd ([run](https://x/runs/5))."))
        self.assertIn("\n- nope over base at Minimal, sections: 2,000 B is 33.33% above the reference 1,500 B", body)
        self.assertIn("Strict up-to-date checks are off on `develop`", body)
        self.assertIn("Close this issue once a push run has passed again.", body)
        for missing in (os.path.join(self.tmp, "none.json"), None, self.write(os.path.join(self.tmp, "x.json"), "[]")):
            self.assertIn("The gate wrote no table that names a failure",
                          H.gate_tracking_body("failed", missing, "u", "d" * 40))
        self.assertEqual(H.gate_tracking_body("passed", tables, "https://x/runs/6", "e" * 40),
                         "The code-size gate passed again on `develop` at eeeeeeeeeeee ([run](https://x/runs/6)). Close "
                         "this issue when the cause of the failure above is understood.\n")

        bot = {"login": P.TRACKING_AUTHOR}
        nightly = {"number": 3, "title": P.TRACKING_TITLE, "user": bot, "body": P.TRACKING_MARK}
        ours = {"number": 8, "title": "renamed", "user": bot, "body": H.GATE_TRACKING_MARK + "\ntext"}
        calls = []

        def gh(issues):
            def fake(*args, stdin=None):
                calls.append((args, stdin))
                return json.dumps(issues) if args[0] == "api" else "https://github.com/o/r/issues/9\n"
            return fake

        def post(issues, *extra, status="failed"):
            calls.clear()
            with mock.patch.object(P, "gh", side_effect=gh(issues)):
                self.assertEqual(quiet(H.main, ["gate-tracking-issue", "--status", status, "--tables", tables,
                                                "--run-url", "u", "--sha", "d" * 40, "--repo", "o/r"] + list(extra)), 0)
            return [(a[:2], a, s) for a, s in calls]

        # The nightly's issue is another one: the gate opens its own, with the mark first and the two labels.
        (_, _, _), (head, create, text) = post([nightly])
        self.assertEqual(head, ("issue", "create"))
        self.assertEqual(create[create.index("--title") + 1], H.GATE_TRACKING_TITLE)
        self.assertEqual([create[i + 1] for i, a in enumerate(create) if a == "--label"], ["performance", "area:ci"])
        self.assertTrue(text.startswith(H.GATE_TRACKING_MARK + "\n" + "The code-size gate failed"))
        (_, _, _), (head, comment, text) = post([nightly, ours])
        self.assertEqual((head, comment[2]), (("issue", "comment"), "8"))
        (_, _, _), (head, comment, text) = post([ours], status="passed")
        self.assertEqual((head, comment[2]), (("issue", "comment"), "8"))
        self.assertIn("passed again", text)
        self.assertEqual([c[0] for c in post([nightly], status="passed")], [("api", "--paginate")])  # nothing to say
        self.assertEqual([c[0] for c in post([], "--dry-run")], [("api", "--paginate")])  # a dispatch writes nothing

    def test_a_failed_pull_request_names_develops_last_push_run_that_built(self):
        # The push runs of develop, newest first: 30 judged nothing (no input changed), 20 built and failed, 10 passed.
        def run(n, conclusion):
            return {"id": n, "head_sha": str(n) * 20, "conclusion": conclusion,
                    "html_url": "https://github.com/o/r/actions/runs/{}".format(n)}

        def jobs(built, conclusion="success"):
            return {"jobs": [{"name": "Code size: what changed", "conclusion": "success"},
                             {"name": "Code size, IL2CPP players (nope)", "conclusion": conclusion if built else "skipped"},
                             {"name": "Code size and stripped players", "conclusion": "success"}]}

        issue = {"number": 8, "title": H.GATE_TRACKING_TITLE, "user": {"login": P.TRACKING_AUTHOR}, "body": ""}
        state = {"runs": [run(30, "success"), run(20, "failure"), run(10, "success")], "issues": [issue],
                 "built": {30: False, 20: True, 10: True}}
        asked = []

        def fake(*args, stdin=None):
            asked.append(args[-1])
            url = args[-1]
            if "/workflows/code-size.yml/runs?branch=develop&event=push&status=completed" in url:
                return json.dumps({"workflow_runs": state["runs"]})
            m = re.search(r"/runs/(\d+)/jobs", url)
            if m:
                return json.dumps(jobs(state["built"][int(m.group(1))]))
            return json.dumps(state["issues"])

        with mock.patch.object(P, "gh", side_effect=fake):
            text = H.gate_develop_text("o/r")
            self.assertEqual(text, "develop's last push run that built the players, https://github.com/o/r/actions/runs/20 "
                                   "at 202020202020, ended with failure: develop itself may be over the gate, so a delta "
                                   "here may hold growth that is not this pull request's. Compare this run's tables with "
                                   "its. The tracking issue #8 is open.")
            self.assertNotIn("runs/10/jobs", " ".join(asked))  # the newest that built is enough
            state["runs"][1]["conclusion"], state["issues"] = "success", []
            self.assertEqual(H.gate_develop_text("o/r"), "develop's last push run that built the players, "
                             "https://github.com/o/r/actions/runs/20 at 202020202020, passed: compare this run's tables "
                             "with its.")
            state["built"] = {30: False, 20: False, 10: False}
            self.assertEqual(H.gate_develop_text("o/r"), "No push run of code-size.yml on develop among the last 3 built "
                                                         "the players: develop's own sizes are not known here.")
            summary = os.path.join(self.tmp, "summary.md")
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                self.assertEqual(H.main(["gate-develop", "--repo", "o/r", "--summary", summary]), 0)
            self.assertTrue(out.getvalue().startswith("::error title=Code size and stripped players::No push run"))
            self.assertTrue(read(summary, False).startswith("### Develop\n\nNo push run"))
        # What it cannot read is a warning: the verdict fails on its own, never for the pointer.
        for answer in ("", "{}", json.dumps({"workflow_runs": [{"id": "1"}]})):
            out = io.StringIO()
            with mock.patch.object(P, "gh", return_value=answer), contextlib.redirect_stdout(out):
                self.assertEqual(H.main(["gate-develop", "--repo", "o/r"]), 0)
            self.assertTrue(out.getvalue().startswith("::warning title=Code size and stripped players::develop's push "
                                                      "runs cannot be read"), out.getvalue())

    def test_the_gate_builds_when_a_file_its_builds_read_changed(self):
        # #83 (.github/workflows/code-size.yml, job changes): the inputs of the gate's builds, and what is not one.
        for path in ("Packages/Unity-NOPE/Runtime/Core/Result.cs", "Packages/manifest.json", "Packages/packages-lock.json",
                     "docs/testing/code-size-budget.json", "dotnet/benchmarks/HeadToHead/tools/headtohead.py",
                     "dotnet/benchmarks/HeadToHead/Scenarios/Common/X.cs", "dotnet/benchmarks/HeadToHead/catalogue.json",
                     "dotnet/benchmarks/Regression/Player/Editor/RegressionPlayerBuild.cs",
                     "dotnet/benchmarks/Regression/Variants/Variant.targets", "dotnet/benchmarks/Regression/tools/players.py",
                     "dotnet/Directory.Build.props", "dotnet/global.json", "dotnet/build/NOPE.Runtime.targets",
                     ".github/workflows/code-size.yml", "Packages/Unity-NOPE/Runtime/R\u00e9sultat.cs",
                     # MSBuild's imports from the folders above the projects sizes-setup evaluates (#222 review)
                     "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props",
                     "dotnet/Directory.Build.targets", "dotnet/Directory.Packages.props",
                     "dotnet/benchmarks/Directory.Build.targets", "dotnet/benchmarks/HeadToHead/Directory.Packages.props",
                     "dotnet/benchmarks/HeadToHead/Directory.Build.props",
                     "dotnet/benchmarks/Regression/Directory.Build.targets",
                     # and its auto response file (#222 review round 2)
                     "Directory.Build.rsp", "dotnet/Directory.Build.rsp", "dotnet/benchmarks/Directory.Build.rsp",
                     "dotnet/benchmarks/HeadToHead/Directory.Build.rsp", "dotnet/benchmarks/Regression/Directory.Build.rsp"):
            self.assertTrue(H.gate_input(path), path)
        for path in ("Packages/Unity-NOPE/README.md", "README.md", "dotnet/benchmarks/HeadToHead/README.md",
                     "dotnet/benchmarks/HeadToHead/Host/Program.cs", "dotnet/benchmarks/HeadToHead/Tests/T.cs",
                     "dotnet/benchmarks/Regression/tools/test_players.py", "dotnet/benchmarks/Regression/baseline.json",
                     "docs/testing/baseline.json", ".github/workflows/dotnet-ci.yml", "dotnet/src/X.cs",
                     "dotnet/NOPE.sln", "PackagesX/y", "dotnet/global.json.bak", "dotnet/src/Directory.Build.props",
                     "dotnet/benchmarks/HeadToHead/Host/Directory.Build.targets", "docs/Directory.Build.props",
                     "docs/Directory.Build.rsp", "dotnet/src/Directory.Build.rsp"):
            self.assertFalse(H.gate_input(path), path)
        for p in H.GATE_INPUTS:
            self.assertTrue(os.path.exists(os.path.join(H.REPO, p)), p)

    def test_every_script_code_size_yml_runs_is_a_gate_input(self):
        # #249 (the review of #235): the verdict runs .github/scripts/attempt_artifacts.py, which GATE_INPUTS did not
        # list, so a PR that changed only that script skipped the builds and never ran the step that downloads them.
        # Every repository script the workflow runs, and every script of .github/scripts that one imports, is an input.
        with open(os.path.join(H.REPO, ".github", "workflows", "code-size.yml"), encoding="utf-8") as fh:
            text = fh.read()
        scripts = sorted(set(re.findall(r"(?:\.\./)?(\.github/scripts/[A-Za-z0-9_-]+\.py)", text)))
        self.assertIn(".github/scripts/attempt_artifacts.py", scripts)
        self.assertIn(".github/scripts/code_size_retry.py", scripts)
        seen = set()
        while scripts:
            script = scripts.pop()
            if script in seen:
                continue
            seen.add(script)
            self.assertTrue(H.gate_input(script), script)
            with open(os.path.join(H.REPO, script), encoding="utf-8") as fh:
                for name in re.findall(r"^(?:import|from) ([A-Za-z0-9_]+)", fh.read(), re.MULTILINE):
                    if os.path.exists(os.path.join(H.REPO, ".github", "scripts", name + ".py")):
                        scripts.append(".github/scripts/{}.py".format(name))
        self.assertFalse(H.gate_input(".github/scripts/test_attempt_artifacts.py"))
        self.assertFalse(H.gate_input(".github/scripts/test_code_size_retry.py"))

    def test_every_folder_above_a_project_sizes_setup_evaluates_has_its_msbuild_imports_as_inputs(self):
        # #222 review: MSBuild imports Directory.Build.props, Directory.Build.targets and Directory.Packages.props from
        # each folder above a project, and `dotnet msbuild` reads Directory.Build.rsp from them as its own switches
        # (round 2), so a new one at the repository's root or in dotnet/ changes what is compiled. The names are this
        # test's own, so dropping one from GATE_MSBUILD_IMPORTS fails it.
        names = ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "Directory.Build.rsp")
        self.assertEqual(sorted(H.GATE_MSBUILD_IMPORTS), sorted(names))
        projects = [P.HARNESS_PROJECT, H.variant_project(H.load_catalogue()["variants"]["nope"])]
        seen = set()
        for project in projects:
            self.assertTrue(os.path.exists(project), project)
            folder = os.path.dirname(os.path.relpath(project, H.REPO)).replace(os.sep, "/")
            while True:
                for name in names:
                    path = (folder + "/" if folder else "") + name
                    seen.add(path)
                    self.assertTrue(H.gate_input(path), path)
                if not folder:
                    break
                folder = os.path.dirname(folder)
        self.assertTrue(set(H.GATE_MSBUILD_INPUTS) <= seen, set(H.GATE_MSBUILD_INPUTS) - seen)

    def test_the_repositorys_budget_is_read_by_the_gate_and_measured_where_the_workflow_builds(self):
        # #83: docs/testing/code-size-budget.json was written by sizes-gate --write from a run of CI, with the Editor of
        # .github/workflows/code-size.yml and the defines and modules of the size configurations.
        b = H.read_budget()
        with open(os.path.join(H.REPO, ".github", "workflows", "code-size.yml"), encoding="utf-8") as fh:
            unity = re.findall(r"^  UNITY_VERSION: (\S+)$", fh.read(), re.MULTILINE)
        self.assertEqual([b["measured"]["unity_version"]], unity)
        self.assertEqual((b["measured"]["target"], b["measured"]["format"]), ("StandaloneLinux64", "ELF64"))
        self.assertEqual(b["measured"]["defines"], {c: list(H.SIZE_CONFIGS[c]["defines"]) for c in H.GATE_CONFIGS})
        # The rows each configuration ran: a budget measured on fewer would be passed by a narrowed build.
        self.assertEqual(b["measured"]["rows"], H.gate_rows())
        # The IL2CPP settings: those RegressionPlayerBuild.cs gives the size configurations (#222 review round 2).
        with open(os.path.join(H.REPO, "dotnet", "benchmarks", "Regression", "Player", "Editor",
                               "RegressionPlayerBuild.cs"), encoding="utf-8") as fh:
            builds = re.findall(r'Name = "il2cpp-size-\w+".*?Compiler = Il2CppCompilerConfiguration\.(\w+), '
                                r'CodeGeneration = Il2CppCodeGeneration\.(\w+)', fh.read())
        self.assertEqual(sorted(set(builds)), [(b["measured"]["il2cpp_compiler_configuration"],
                                                b["measured"]["il2cpp_code_generation"])])
        self.assertEqual(len(builds), len(H.SIZE_LEVELS))
        self.assertTrue(set(H.SIZE_MODULES) <= set(b["measured"]["unity_packages"]), b["measured"]["unity_packages"])
        self.assertRegex(b["measured"]["run"], r"^https://github\.com/kwan3854/Unity-NOPE/actions/runs/\d+(/attempts/\d+)?$")
        self.assertEqual(b["about"], H.GATE_ABOUT)
        self.assertLessEqual(b["threshold_percent"], H.GATE_THRESHOLD_PERCENT)
        self.assertLessEqual(b["stale_percent"], H.GATE_STALE_PERCENT)

    def test_gate_changes_compares_a_pull_requests_own_changes_or_a_pushs(self):
        repo = os.path.join(self.tmp, "repo")
        os.makedirs(repo)

        def git(*args):
            return subprocess.run(["git", "-C", repo, "-c", "user.name=t", "-c", "user.email=t@example.invalid"]
                                  + list(args), check=True, capture_output=True, text=True).stdout.strip()

        git("init", "-q")
        self.write(os.path.join(repo, "Packages", "manifest.json"), {"dependencies": {}})
        self.write(os.path.join(repo, "README.md"), "a")
        git("add", ".")
        git("commit", "-qm", "base")
        git("checkout", "-qb", "pr")
        self.write(os.path.join(repo, "README.md"), "b")
        self.write(os.path.join(repo, "Packages", "Unity-NOPE", "README.md"), "c")
        git("commit", "-qam", "docs only")
        git("add", ".")
        git("commit", "-qm", "package docs")
        head = git("rev-parse", "HEAD")
        git("checkout", "-q", "-")
        self.write(os.path.join(repo, "Packages", "manifest.json"), {"dependencies": {"x": "1"}})
        git("commit", "-qam", "develop moved")
        develop = git("rev-parse", "HEAD")

        def run(base, head_=head, merge_base=False, event=""):
            out = os.path.join(self.tmp, "out")
            if os.path.exists(out):
                os.remove(out)
            text = io.StringIO()
            with mock.patch.object(H, "REPO", repo), contextlib.redirect_stdout(text):
                H.gate_changes(argparse.Namespace(base=base, head=head_, merge_base=merge_base, github_output=out,
                                                  event=event))
            return read(out, as_json=False), text.getvalue()

        # A pull request: its own changes, not what develop did since it branched.
        self.assertEqual(run(develop, merge_base=True), ("run=false\n", "no input of the gate changed: nothing to build\n"))
        self.assertEqual(run(develop, merge_base=True, event="pull_request")[0], "run=false\n")
        with self.assertRaisesRegex(H.GateError, "--merge-base is missing"):
            run(develop, event="pull_request")
        self.assertEqual(run(develop, event="push")[0], "run=true\n")
        self.assertEqual(run(develop)[0], "run=true\n")  # a push: the trees of the two commits
        self.assertEqual(run(develop, develop + "~1"), ("run=true\n", "1 of the gate's inputs changed: "
                                                                     "Packages/manifest.json\n"))
        for base in ("", "0" * 40):
            self.assertEqual(run(base), ("run=true\n", "no commit to compare with: the gate builds\n"))
        out, why = run("f" * 40)
        self.assertEqual(out, "run=true\n")
        self.assertTrue(why.startswith("git cannot compare ffffffffffff with "), why)
        # #222 review: a file whose name git would quote and escape (non-ASCII, a quote, a backslash) is still an input.
        for name in ("R\u00e9sultat.cs", 'Say"Hi".cs', "Back\\slash.cs"):
            with self.subTest(name=name):
                git("checkout", "-q", "pr")
                git("checkout", "-qb", "pr-" + str(abs(hash(name))))
                self.write(os.path.join(repo, "Packages", "Unity-NOPE", "Runtime", name), "class X {}")
                git("add", ".")
                git("commit", "-qm", "a runtime file")
                self.assertEqual(run(develop, git("rev-parse", "HEAD"), merge_base=True, event="pull_request"),
                                 ("run=true\n", "1 of the gate's inputs changed: Packages/Unity-NOPE/Runtime/{}\n".format(
                                     name)))

    def test_the_gate_workflow_builds_what_the_gate_reads(self):
        # #83: the configurations, levels and Editor of .github/workflows/code-size.yml are the tool's.
        def workflow(name):
            with open(os.path.join(H.REPO, ".github", "workflows", name), encoding="utf-8") as fh:
                return fh.read()

        text = workflow("code-size.yml")
        self.assertEqual(re.findall(r"^        config: \[(.*)\]$", text, re.MULTILINE), [", ".join(H.GATE_CONFIGS)])
        # The size builds' levels in the job sizes, and the stripped players' (#224: also IL2CPP at High) in
        # mono-players, each with one il2cpp/UnityLinker segfault retry (#328: two unity-builder steps per build).
        counts = collections.Counter([H.size_build_config(lv) for lv in H.SIZE_LEVELS + H.STRIPPED_IL2CPP_LEVELS]
                                     + [H.stripped_build_config(lv) for lv in H.STRIPPED_LEVELS])
        self.assertEqual(counts["il2cpp-size-high"], 2)
        for config, n in counts.items():
            self.assertEqual(text.count("-regressionConfig {}\n".format(config)), 2 * n, config)
        job = text[text.index("\n  mono-players:\n"):text.index("\n  verdict:\n")]
        self.assertEqual(re.findall(r"sizes-setup --config (\S+)", job), [H.STRIPPED_CONFIG])
        self.assertEqual(job.count("-regressionConfig il2cpp-size-high\n"), 2)
        self.assertEqual(re.findall(r"^  UNITY_VERSION: (\S+)$", text, re.MULTILINE),
                         re.findall(r"^  UNITY_VERSION: (\S+)$", workflow("benchmark-head-to-head.yml"), re.MULTILINE))
        self.assertIn(".github/workflows/code-size.yml", H.GATE_INPUTS)
        for tool in ("sizes-measure", "stripped-measure"):
            calls = [x for x in re.split(r"\n\s*\n|\n      - ", text) if "headtohead.py " + tool in x]
            self.assertEqual(len(calls), 1, tool)
            self.assertIn('--launcher "xvfb-run --auto-servernum"', calls[0], tool)
        self.assertIn('headtohead.py sizes-gate "${files[@]}"', text)


    # ---- #86 phase 3: sizes-publish

    def size_run(self, run_id, high=(500, 800, 750, 800), tweak=None, edit=None):
        """The tables of one size run (sizes-report --tables), dispatched as run run_id; high: the High sections of base,
        nope, cfe and both (Minimal: 1000, 3000, 5000, 3500); tweak edits the records, edit the tables."""
        records = [self.record(c, (m, h)) for c, m, h in zip(H.SIZE_CONFIGS, (1000, 3000, 5000, 3500), high)]
        for r in records:
            r["event"] = "workflow_dispatch"
            r["github"] = dict(r["github"], run_id=str(run_id))
        if tweak:
            tweak(records)
        t = H.size_tables(H.read_sizes(self.files(records)))
        if edit:
            edit(t)
        return self.write(os.path.join(self.tmp, "sizes-{}-{}.json".format(run_id, id(t))), t)

    def coreclr_data(self, data):
        os.makedirs(data, exist_ok=True)
        runs = []
        for run_id in ("1", "2"):
            run = Run(os.path.join(self.tmp, "c" + run_id))
            run.env["github"]["run_id"] = run_id
            run.env["commit"] = "c" * 40
            runs.append(H.analyse(run.write(), CFG))
        for name, t in (("run1", runs[0]), ("run2", runs[1]), ("runs", H.runs_record(runs[0], runs[1], []))):
            with open(os.path.join(data, "coreclr-net9.0-{}.json".format(name)), "w") as fh:
                H.dump(t, fh)

    def sizes_publish(self, run1, run2, also=()):
        data, page = os.path.join(self.tmp, "data"), os.path.join(self.tmp, "page.md")
        quiet(H.sizes_publish, argparse.Namespace(run1=run1, run2=run2, also=list(also)), data, page)
        return data, page

    def test_sizes_publish_puts_two_runs_that_built_the_same_bytes_on_the_page(self):
        data = os.path.join(self.tmp, "data")
        self.coreclr_data(data)
        bad = self.size_run(23, tweak=lambda rs: rs[0]["problems"].append("the smoke run of base crashed"))
        data, page = self.sizes_publish(self.size_run(20), self.size_run(21), [self.size_run(22), bad])
        self.assertEqual(sorted(n for n in os.listdir(data) if n.startswith("sizes-")),
                         ["sizes-run1.json", "sizes-run2.json", "sizes-runs.json"])
        text = read(page, False)
        for want in ("code size: IL2CPP players at Managed Stripping Level Minimal and High of Unity 6000.0.85f2, "
                     "Linux (ELF64) (section \"Code size\")",
                     "- Code size runs (Unity 6000.0.85f2, Linux (ELF64)): every size run dispatched on the commit, in "
                     "dispatch order; the first two without problems are run 1 and run 2, and every run without "
                     "problems built the same bytes: "
                     "[run 20](https://github.com/o/r/actions/runs/20), run 1, published on 2026-12-11, "
                     "[run 21](https://github.com/o/r/actions/runs/21), run 2, [run 22](https://github.com/o/r/actions/runs/22), "
                     "not used, [run 23](https://github.com/o/r/actions/runs/23), not used (not publishable: base: the "
                     "smoke run of base crashed).",
                     # #215 review (Neon N5): the size builds are desktop builds, and the header names their CFE
                     # and UniTask.
                     "- Desktop only (CoreCLR, and IL2CPP code size builds for Linux): nothing here is a claim about "
                     "Android, iOS or WebGL (#214).",
                     "; in the code size builds its netstandard2.0 asset (SHA-256 `{}`).".format(
                         FULL["cfe"]["dll_sha256"][H.PLAYER_CFE_ASSET]),
                     "; in the code size builds 2.5.11, the version their projects resolved.",
                     "## Code size on Unity 6000.0.85f2, Linux (ELF64): what each library adds to an IL2CPP player",
                     "On ELF they include the dynamic linker's tables",
                     "Built again by [run 21](https://github.com/o/r/actions/runs/21) to the same bytes, as was every "
                     "size run without problems dispatched on the commit (the header lists them).",
                     # High: CFE adds 250 B of sections over base, NOPE 300 B: CFE as good or better; Minimal: NOPE less.
                     "- Code size (IL2CPP, Unity 6000.0.85f2, Linux (ELF64), Managed Stripping Level High; section \"Code "
                     "size\"): over the same player without a library, CFE adds 250 B of sections (125 B of code), NOPE "
                     "300 B (150 B of code).",
                     "The sizes: `head-to-head/sizes-run1.json`, `sizes-run2.json` and the list of size runs, "
                     "`sizes-runs.json`."):
            self.assertIn(want, text)
        self.assertNotIn("Managed Stripping Level Minimal; section", text)
        self.assertIn("Pending (#221): the timed players on a macOS arm64 workstation", text)
        self.assertNotIn("is a later phase of #86", text)
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), data, page), 0)
        # The committed files are checked as publish checked them: a run 2 edited by hand is refused.
        run2 = read(os.path.join(data, "sizes-run2.json"))
        run2["levels"]["high"]["rows"]["cfe"]["code"] += 1
        self.write(os.path.join(data, "sizes-run2.json"), run2)
        with self.assertRaisesRegex(H.GateError, "did not build the same bytes, so no size of the commit is published: "
                                                 "high cfe rows code: 375 / 376"):
            quiet(H.page, argparse.Namespace(check=True), data, page)
        os.remove(os.path.join(data, "sizes-run2.json"))
        with self.assertRaisesRegex(H.GateError, "the size series sizes needs run 1, run 2 and their list of runs"):
            quiet(H.page, argparse.Namespace(check=True), data, page)

    def test_sizes_publish_refuses_what_is_not_two_runs_of_the_same_bytes(self):
        def env(key, value):
            return lambda rs: [r.__setitem__(key, value) for r in rs]
        cases = (
            ((20, None), (21, lambda rs: rs[2]["levels"]["minimal"]["binary"].__setitem__("sections", 5001)), (),
             "the two size runs did not build the same bytes, so no size of the commit is published: minimal cfe "
             "rows sections: 5000 / 5001; minimal cfe over base sections: 4000 / 4001$"),
            ((20, None), (21, lambda rs: rs[1]["problems"].append("broken")), (), "a size run with problems"),
            ((20, None), (21, env("changes", True)), (), "uncommitted changes"),
            ((20, None), (21, env("event", "pull_request")), (),
             "dispatched on a branch, and a workstation's size runs \\(headtohead.py sizes-local\\): not other local "
             "builds"),
            # sizes-measure and sizes-report by hand: no start, so not a workstation's run either.
            ((20, None), (21, env("event", "local")), (), "a workstation size run without the time it started"),
            ((20, None), (20, None), (), "another run than the first, not another attempt"),
            ((21, None), (20, None), (), "run 1 must be the earlier run"),
            ((20, None), (21, env("commit", "d" * 40)), (), "built different commits"),
            ((20, None), (21, None), ((22, lambda rs: rs[3]["levels"]["high"].__setitem__("metadata_bytes", 81)),),
             "size run 22 did not build the same bytes as runs 20 and 21: the builds of the commit are not reproducible"),
            ((20, None), (21, None), ((19, None),),
             "must be the first two size runs without problems dispatched on the commit \\(19, 20\\), not runs 20 and 21"),
            ((20, None), (21, lambda rs: [lv["build"].__setitem__("unity_version", "6000.0.86f1")
                                          for r in rs for lv in r["levels"].values()]), (),
             'the two size runs differ in their unity_version: "6000.0.85f2" and "6000.0.86f1"'),
            ((20, None), (21, None), ((22, env("commit", "d" * 40)),),
             "size run 22 \\(workflow_dispatch, commit dddddddddddd\\) is not a run dispatched on the published commit "
             "cccccccccccc"),
            ((20, None), (21, None), ((22, env("event", "pull_request")),),
             "size run 22 \\(pull_request, commit cccccccccccc\\) is not a run dispatched on the published commit"),
        )

        def environment(key, value):
            return lambda t: t["environment"].__setitem__(key, value)

        def cfe_dll(rs):
            rs[2]["cfe"]["dll_sha256"] = "0" * 64

        def level_part(part, change):
            return lambda t: change(t["levels"]["minimal"][part])
        # #215 review: (Neon N6: M30, M36-M42) every key run 1 and run 2 must share, and every part of their numbers;
        # (B5) the CFE catalogue.json pins; (B3) what a run in --also must share with run 1.
        cases += (
            ((20, None), (21, None, environment("github", {"run_id": None})), (),
             "runs of the CI workflow \\(benchmark-head-to-head.yml with sizes\\) dispatched on a branch"),
            ((20, None), (21, None, environment("target", "StandaloneOSX")), (),
             'differ in their target: "StandaloneLinux64" and "StandaloneOSX"'),
            ((20, None), (21, None, environment("format", "Mach-O 64 \\(x86_64\\)")), (), "differ in their format"),
            ((20, None), (21, lambda rs: [r["unity_packages"].__setitem__("com.cysharp.unitask", "2.5.10") for r in rs]),
             (), "differ in their unity_packages"),
            ((20, None), (21, env("build_toolchain", [])), (), "differ in their build_toolchain: "),
            ((20, None), (21, None, lambda t: t["environment"]["configs"]["cfe"].__setitem__("defines", [])), (),
             "differ in their configs"),
            ((20, cfe_dll), (21, None), (), "differ in their cfe"),
            ((20, cfe_dll), (21, cfe_dll), (), 'the size runs built CFE {{"asset": "netstandard2.0", "dll_sha256": '
                                               '"{}", "version": "{}"}}, but catalogue.json pins {{"asset": '
                                               '"netstandard2.0", "dll_sha256": "{}"'.format(
                                                   "0" * 64, FULL["cfe"]["version"],
                                                   FULL["cfe"]["dll_sha256"][H.PLAYER_CFE_ASSET])),
            ((20, None), (21, None, level_part("cpp", lambda p: p["nope"].__setitem__("x", 2))), (),
             "did not build the same bytes, so no size of the commit is published: minimal nope cpp x: 1 / 2$"),
            ((20, None), (21, None, level_part("managed", lambda p: p["both"].__setitem__("NOPE.Runtime", 4))), (),
             "minimal both managed NOPE.Runtime: 3 / 4$"),
            ((20, None), (21, None, level_part("cpp", lambda p: p.__setitem__("nope", {}))), (),
             "minimal nope cpp x: 1 / None$"),
            ((20, None), (21, None), ((22, None, environment("target", "StandaloneOSX")),),
             '--also: size run 22 differs from run 1 in its target: "StandaloneLinux64" and "StandaloneOSX"'),
            ((20, None), (21, None), ((22, None, environment("format", "Mach-O 64 \\(x86_64\\)")),),
             "--also: size run 22 differs from run 1 in its format"),
            ((20, None), (21, None), ((22, env("build_toolchain", [])),),
             "--also: size run 22 differs from run 1 in its build_toolchain"),
            ((20, None), (21, None), ((22, cfe_dll),), "--also: size run 22 differs from run 1 in its cfe"),
            # A run with problems or built from a dirty tree is listed whatever it built, but not of another series.
            ((20, None), (21, None), ((22, lambda rs: (env("changes", True)(rs), env("build_toolchain", [])(rs)),
                                       environment("unity_version", "7000.0.0b1")),),
             "--also: size run 22 differs from run 1 in its unity_version"),
        )
        for k, (first, second, also, why) in enumerate(cases):
            with self.subTest(case=k):
                run1, run2 = self.size_run(*first[:1], tweak=first[1]), self.size_run(*second[:1], tweak=second[1],
                                                                                         edit=(second + (None,))[2])
                others = [self.size_run(o[0], tweak=o[1], edit=(o + (None,))[2]) for o in also]
                with self.assertRaisesRegex(H.GateError, why):
                    self.sizes_publish(run1, run2, others)
                self.assertFalse(os.path.exists(os.path.join(self.tmp, "data")))
        coreclr = self.write(os.path.join(self.tmp, "coreclr.json"), H.analyse(Run(os.path.join(self.tmp, "c")).write(), CFG))
        with self.assertRaisesRegex(H.GateError, "coreclr.json is not a size run's tables"):
            self.sizes_publish(coreclr, self.size_run(21))

    def test_also_lists_a_size_run_of_a_dirty_tree_or_with_problems_whatever_it_built(self):
        # #215 review (Neon B3): such a run is not a build of the commit; it is listed with its problem, takes no place
        # in the order of the clean runs and need not agree with them.
        data = os.path.join(self.tmp, "data")
        self.coreclr_data(data)
        dirty = self.size_run(19, tweak=lambda rs: [r.update(changes=True, build_toolchain=[]) for r in rs])
        broken = self.size_run(22, tweak=lambda rs: (rs[0]["problems"].append("crashed"),
                                                     rs[2]["cfe"].__setitem__("dll_sha256", "0" * 64)))
        data, page = self.sizes_publish(self.size_run(20), self.size_run(21), [dirty, broken])
        runs = read(os.path.join(data, "sizes-runs.json"))["runs"]
        self.assertEqual([(r["run_id"], r["role"], r["problems"], r["digest"] is None) for r in runs], [
            ("19", H.UNUSED, ["built from a working tree with uncommitted changes"], True), ("20", H.RUN1, [], False),
            ("21", H.RUN2, [], False), ("22", H.UNUSED, ["base: crashed"], True)])
        self.assertIn("[run 19](https://github.com/o/r/actions/runs/19), not used (not publishable: built from a "
                      "working tree with uncommitted changes), [run 20]", read(page, False))
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), data, page), 0)

    def test_the_page_checks_every_number_of_the_committed_sizes(self):
        # #215 review (Neon B4): the differences, the C++ and the IL are numbers of the page too; and the list of runs
        # (N6: M43, M44, M51) must name each run once, one run 1 and one run 2.
        data = os.path.join(self.tmp, "data")
        self.coreclr_data(data)
        data, page = self.sizes_publish(self.size_run(20), self.size_run(21))
        run2 = os.path.join(data, "sizes-run2.json")
        clean = read(run2)

        def check(edit, why):
            t = json.loads(json.dumps(clean))
            edit(t)
            self.write(run2, t)
            with self.assertRaisesRegex(H.GateError, why):
                quiet(H.page, argparse.Namespace(check=True), data, page)
        check(lambda t: t["levels"]["high"]["deltas"][0].__setitem__("code", 1),
              "did not build the same bytes, so no size of the commit is published: high nope over base code: 150 / 1$")
        check(lambda t: t["levels"]["high"]["cpp"].__setitem__("nope", None), 'high nope cpp: {"x": 1} / null$')
        check(lambda t: t["levels"]["high"]["rows"].__setitem__("other", {}),
              "published: their numbers differ \\(digests [0-9a-f]{12} and [0-9a-f]{12}\\)$")
        self.write(run2, clean)
        a, b = read(os.path.join(data, "sizes-run1.json")), read(run2)
        record = read(os.path.join(data, "sizes-runs.json"))

        def selection(edit, why, b=b):
            r = json.loads(json.dumps(record))
            edit(r)
            with self.assertRaisesRegex(H.GateError, why):
                H.check_sizes_selection(a, b, r)
        twice = "the list of size runs names a run twice, a run without an id, or is not the list of series sizes"
        selection(lambda r: r.__setitem__("series", "player-6000.0.85f2-il2cpp-release-standalonelinux64"), twice)
        selection(lambda r: r["runs"].append(dict(r["runs"][1], role=H.UNUSED)), twice)
        selection(lambda r: r["runs"].append(dict(r["runs"][1], role=H.UNUSED, run_id=None)), twice)
        selection(lambda r: r["runs"][1].__setitem__("role", H.UNUSED), "must name one run 1 and one run 2")
        selection(lambda r: r["runs"].append(dict(r["runs"][1], role=H.RUN2, run_id="22")),
                  "must name one run 1 and one run 2")
        selection(lambda r: r["runs"][1].__setitem__("run_id", "22"), "names runs 20 and 22, the tables 20 and 21")
        tampered = json.loads(json.dumps(b))
        tampered["levels"]["minimal"]["managed"]["nope"]["NOPE.Runtime"] = 4
        # The list says what run 2's tables say (#220 round-2 review, Neon B2) ...
        selection(lambda r: None, "the list of size runs of sizes says of run 21 other than its tables: digest ",
                  b=tampered)
        # ... and run 2 built run 1's bytes.
        selection(lambda r: next(x for x in r["runs"] if x["role"] == H.RUN2).__setitem__(
            "digest", H.size_digest(tampered)), "run 2 of the sizes did not build the same bytes as run 1 \\(digests ",
            b=tampered)
        many = json.loads(json.dumps(b))
        for r in many["levels"]["minimal"]["rows"].values():
            r["sections"] += 1
            r["code"] += 1
        self.assertEqual(H.size_differences(a, many)[4:], ["minimal cfe rows code: 2500 / 2501", "and 3 more"])
        empty, none = json.loads(json.dumps(b)), json.loads(json.dumps(b))
        empty["levels"]["high"]["managed"]["cfe"], none["levels"]["high"]["managed"]["cfe"] = {}, None
        self.assertEqual(H.size_differences(empty, none), ["high cfe managed: {} / null"])

    def test_the_code_size_results_where_cfe_adds_no_more_than_nope(self):
        # #215 review (Neon N6: M27, M28): CFE is named when it adds no more sections or no more code than NOPE, ties
        # included; (N4) without such a result the page has no empty paragraph.
        t = read(self.size_run(20))

        def deltas(level, sections, code):
            d = {x["config"]: x for x in t["levels"][level]["deltas"] if x["against"] == "base"}
            d["nope"].update(sections=100, code=50)
            d["cfe"].update(sections=sections, code=code)
        deltas("minimal", 200, 50)  # more sections, the same code
        deltas("high", 100, 60)  # the same sections, more code
        self.assertEqual([line.split("Level ")[1].split(";")[0] for line in H.size_cfe_lines(t)], ["Minimal", "High"])
        deltas("minimal", 200, 40)  # more sections, less code
        deltas("high", 101, 51)
        self.assertEqual([line.split("Level ")[1].split(";")[0] for line in H.size_cfe_lines(t)], ["Minimal"])
        data = os.path.join(self.tmp, "data")
        self.coreclr_data(data)
        data, page = self.sizes_publish(self.size_run(20, high=(500, 800, 900, 800)),
                                        self.size_run(21, high=(500, 800, 900, 800)))
        text = read(page, False)
        self.assertNotIn("- Code size (IL2CPP", text)
        self.assertNotIn("\n\n\n", text)


    # #86 phase 3b: a workstation's size runs (sizes-local), a series of their own per Unity version and platform.
    WS_SERIES = "sizes-7000.0.0a23-standaloneosx-workstation"

    def ws_size_run(self, started, tweak=None, high=(500, 800, 750, 800)):
        """The tables of one workstation size run: Unity 7's macOS players (Mach-O), started at started."""
        records = [self.record(c, (m, h)) for c, m, h in zip(H.SIZE_CONFIGS, (1000, 3000, 5000, 3500), high)]
        for r in records:
            r.update(event="local", started=started, github={}, machine={"cpu": "Apple M4 Max", "host": "local"},
                     what=H.size_what(r["config"], "7000.0.0a23"))
            if "cfe" in r:
                # Unity 7's size builds hold CFE's net8.0 asset, as its players load it (sizes-measure).
                asset = H.player_cfe_asset("7000.0.0a23")
                r["cfe"] = dict(r["cfe"], asset=asset, dll_sha256=FULL["cfe"]["dll_sha256"][asset])
            r["unity_packages"].pop("com.unity.toolchain.linux-x86_64")
            r["build_toolchain"] = []
            for lv in r["levels"].values():
                lv["build"] = {"unity_version": "7000.0.0a23", "target": "StandaloneOSX"}
                n = lv["binary"]["sections"]
                lv["binary"].update(format="Mach-O 64 (arm64)", arch="arm64", section_list=[
                    ["__TEXT,__text", n // 2, "code"], ["__DATA_CONST,__const", n - n // 2, "data"]])
        if tweak:
            tweak(records)
        return self.write(os.path.join(self.tmp, "sizes-ws-{}.json".format(started.replace(":", ""))),
                          H.size_tables(H.read_sizes(self.files(records))))

    def test_a_workstations_size_runs_are_a_series_of_their_own(self):
        data = os.path.join(self.tmp, "data")
        self.coreclr_data(data)
        self.sizes_publish(self.size_run(20), self.size_run(21))
        bad = self.ws_size_run("2026-12-11T19:00:00Z", tweak=lambda rs: rs[2]["problems"].append("cfe: no smoke run"))
        later = self.ws_size_run("2026-12-11T20:00:00Z")
        data, page = self.sizes_publish(self.ws_size_run("2026-12-11T17:57:00Z"),
                                        self.ws_size_run("2026-12-11T18:20:00Z"), [later, bad])
        self.assertEqual(sorted(n for n in os.listdir(data) if n.startswith("sizes-")),
                         [self.WS_SERIES + "-run1.json", self.WS_SERIES + "-run2.json", self.WS_SERIES + "-runs.json",
                          "sizes-run1.json", "sizes-run2.json", "sizes-runs.json"])
        record = read(os.path.join(data, self.WS_SERIES + "-runs.json"))
        self.assertEqual(record["series"], self.WS_SERIES)
        self.assertEqual([(r["run_id"], r["role"], r["started"]) for r in record["runs"]], [
            ("20261211T175700Z", H.RUN1, "2026-12-11T17:57:00Z"), ("20261211T182000Z", H.RUN2, "2026-12-11T18:20:00Z"),
            ("20261211T190000Z", H.UNUSED, "2026-12-11T19:00:00Z"),
            ("20261211T200000Z", H.UNUSED, "2026-12-11T20:00:00Z")])
        text = read(page, False)
        for want in ("code size: IL2CPP players at Managed Stripping Level Minimal and High of Unity 6000.0.85f2, "
                     "Linux (ELF64) and of Unity 7000.0.0a23 (alpha), macOS (Mach-O 64 (arm64)), workstation (section "
                     "\"Code size\")",
                     "- Code size runs (Unity 7000.0.0a23 (alpha), macOS (Mach-O 64 (arm64)), workstation): every size "
                     "run its operator reported making of the commit (`headtohead.py sizes-local`), in the order they "
                     "started, each building every configuration from an empty Library; the first two without "
                     "problems are run 1 and run 2, and every run without problems built the same bytes (a size is not "
                     "a timing, so the machine's load is no part of this rule): workstation run 20261211T175700Z "
                     "(started 2026-12-11 17:57:00 UTC), run 1, published on 2026-12-11, workstation run "
                     "20261211T182000Z (started 2026-12-11 18:20:00 UTC), run 2, workstation run 20261211T190000Z "
                     "(started 2026-12-11 19:00:00 UTC), not used (not publishable: cfe: cfe: no smoke run), "
                     "workstation run 20261211T200000Z (started 2026-12-11 20:00:00 UTC), not used.",
                     "- Desktop only (CoreCLR, and IL2CPP code size builds for Linux, macOS): ",
                     "## Code size on Unity 6000.0.85f2, Linux (ELF64): what each library adds",
                     "## Code size on Unity 7000.0.0a23 (alpha), macOS (Mach-O 64 (arm64)), workstation: what each "
                     "library adds to an IL2CPP player",
                     "workstation run 20261211T175700Z; Unity 7000.0.0a23 (alpha), IL2CPP Release (OptimizeSpeed), "
                     "StandaloneOSX; GameAssembly read as Mach-O 64 (arm64). Built again by workstation run "
                     "20261211T182000Z to the same bytes, as was every size run without problems its operator reported "
                     "making of the commit (the header lists them).",
                     "| cfe | base and CFE's rows, with CFE's net8.0 DLL as a plugin | NOPE_UNITASK |",
                     "A Mach-O file keeps the dynamic linker's tables in `__LINKEDIT`, outside its sections, so they "
                     "count in File only, and the Dynamic column (ELF's tables) is 0 here",
                     "- Code size (IL2CPP, Unity 7000.0.0a23 (alpha), macOS (Mach-O 64 (arm64)), workstation, Managed "
                     "Stripping Level High; section \"Code size\"): over the same player without a library, CFE adds "
                     "250 B of sections",
                     "The sizes: `head-to-head/sizes-run1.json`, `sizes-run2.json` and the list of size runs, "
                     "`sizes-runs.json`; `head-to-head/sizes-7000.0.0a23-standaloneosx-workstation-run1.json`, ",
                     # Each series' CFE and UniTask (the merge of 3a into 3b-3), and the workstation's machine (#220
                     # review, N3).
                     "; in the code size builds of Unity 6000.0.85f2, Linux (ELF64) its netstandard2.0 asset (SHA-256 "
                     "`{}`); in the code size builds of Unity 7000.0.0a23 (alpha), macOS (Mach-O 64 (arm64)), "
                     "workstation its net8.0 asset (SHA-256 `{}`).".format(FULL["cfe"]["dll_sha256"]["netstandard2.0"],
                                                                           FULL["cfe"]["dll_sha256"]["net8.0"]),
                     "; in the code size builds of Unity 6000.0.85f2, Linux (ELF64) 2.5.11, the version their projects "
                     "resolved; in the code size builds of Unity 7000.0.0a23 (alpha), macOS (Mach-O 64 (arm64)), "
                     "workstation 2.5.11, the version their projects resolved.",
                     "; code size (Unity 7000.0.0a23 (alpha), macOS (Mach-O 64 (arm64)), workstation): Apple M4 Max.",
                     # #220 review (N2): Unity 7's sizes without its timed players; what #221 has yet to publish is
                     # its timed players and Unity 6's on the workstation, not its sizes (#225 review, N4).
                     "Pending (#221): the timed players on the workstation, Unity 7 (7000.0.0a23, an alpha; CoreCLR and "
                     "IL2CPP) and Unity 6 (6000.0.85f2; Mono and IL2CPP).\n- Machines: "):
            self.assertIn(want, text)
        # CI's series comes first, the workstation's after it.
        self.assertLess(text.index("## Code size on Unity 6000"), text.index("## Code size on Unity 7000"))
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), data, page), 0)
        # The page checks every series' files as sizes-publish checked them.
        path = os.path.join(data, self.WS_SERIES + "-run2.json")
        run2 = read(path)
        run2["levels"]["minimal"]["rows"]["nope"]["file"] += 1
        self.write(path, run2)
        with self.assertRaisesRegex(H.GateError, "did not build the same bytes, so no size of the commit is published: "
                                                 "minimal nope rows file"):
            quiet(H.page, argparse.Namespace(check=True), data, page)
        run2["levels"]["minimal"]["rows"]["nope"]["file"] -= 1
        self.write(path, run2)
        # A file holds a run of the series its name gives.
        os.replace(os.path.join(data, "sizes-run1.json"), os.path.join(self.tmp, "ci-run1.json"))
        shutil.copyfile(os.path.join(data, self.WS_SERIES + "-run1.json"), os.path.join(data, "sizes-run1.json"))
        with self.assertRaisesRegex(H.GateError, "sizes-run1.json: not a run of sizes$"):
            quiet(H.page, argparse.Namespace(check=True), data, page)

    def test_a_workstations_size_runs_are_refused_by_their_own_rules(self):
        def edit(key, value):
            return lambda rs: [r.__setitem__(key, value) for r in rs]
        ws = self.ws_size_run
        cases = (
            (lambda: (ws("2026-12-11T17:57:00Z"), ws("2026-12-11T17:57:00Z"), []), "another run than the first"),
            (lambda: (ws("2026-12-11T18:20:00Z"), ws("2026-12-11T17:57:00Z"), []),
             "run 1 must be the earlier run, started before run 2 \\(run 20261211T182000Z came after run "
             "20261211T175700Z\\)"),
            (lambda: (ws("2026-12-11T17:57:00Z"), self.size_run(21), []),
             "the two size runs built sizes-7000.0.0a23-standaloneosx-workstation and sizes: run 1 and run 2 are runs "
             "of one series"),
            (lambda: (ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z", tweak=edit("changes", True)), []),
             "uncommitted changes"),
            (lambda: (ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z"), [self.size_run(22)]),
             "sizes-22-\\d+\\.json is a size run of sizes, not of sizes-7000.0.0a23-standaloneosx-workstation: --also lists "
             "the other runs of run 1's series"),
            (lambda: (ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z"), [ws("2026-12-11T17:00:00Z")]),
             "must be the first two size runs without problems the workstation made of the commit "
             "\\(20261211T170000Z, 20261211T175700Z\\), not runs 20261211T175700Z and 20261211T182000Z"),
            (lambda: (ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z"),
                      [ws("2026-12-11T19:00:00Z", high=(500, 800, 751, 800))]),
             "size run 20261211T190000Z did not build the same bytes as runs 20261211T175700Z and 20261211T182000Z"),
            (lambda: (ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z"),
                      [ws("2026-12-11T19:00:00Z", tweak=edit("commit", "d" * 40))]),
             "size run 20261211T190000Z \\(local, commit dddddddddddd\\) is not a run the workstation made of the "
             "published commit cccccccccccc"),
        )
        for k, (make, why) in enumerate(cases):
            with self.subTest(case=k):
                run1, run2, also = make()
                with self.assertRaisesRegex(H.GateError, why):
                    self.sizes_publish(run1, run2, also)
                self.assertFalse(os.path.exists(os.path.join(self.tmp, "data")))
        # The list is checked as the page reads it: a CI run in a workstation's list.
        a, b = (read(p) for p in (ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z")))
        record = H.sizes_runs_record(a, b, [])
        record["runs"].append(dict(record["runs"][0], run_id="9", role=H.UNUSED, event="workflow_dispatch"))
        with self.assertRaisesRegex(H.GateError, "size run 9 \\(workflow_dispatch, commit cccccccccccc\\) is not a run "
                                                 "the workstation made of the published commit"):
            H.check_sizes_selection(a, b, record)
        record["series"] = "sizes"
        with self.assertRaisesRegex(H.GateError, "is not the list of series "
                                                 "sizes-7000.0.0a23-standaloneosx-workstation"):
            H.check_sizes_selection(a, b, record)

    def test_a_workstations_size_tables_are_refused_where_they_do_not_hold(self):
        # #220 review, B1: tables whose problems are [] all the same (edited, or written before these checks).
        def env(**kw):
            return lambda t: t["environment"].update(kw)

        def tampered(path, fn):
            t = read(path)
            fn(t)
            self.tampered = getattr(self, "tampered", 0) + 1
            return self.write(os.path.join(self.tmp, "tampered-{}.json".format(self.tampered)), t)
        ws = self.ws_size_run
        both = (lambda fn: (tampered(ws("2026-12-11T17:57:00Z"), fn), tampered(ws("2026-12-11T18:20:00Z"), fn)))
        cases = (
            (lambda: (ws("2026-12-11T17:57:00Z"), tampered(ws("2026-12-11T18:20:00Z"),
                                                           env(machine={"cpu": "Apple M1", "host": "local"}))),
             "the two workstation size runs ran on different CPUs (Apple M4 Max and Apple M1)"),
            (lambda: (tampered(ws("2026-12-11T17:57:00Z"), env(machine={"host": "local"})), ws("2026-12-11T18:20:00Z")),
             "a workstation size run without its machine's CPU model is not published"),
            (lambda: (tampered(ws("2026-12-11T17:57:00Z"), env(started="999")), ws("2026-12-11T18:20:00Z")),
             "a workstation size run without the time it started is not published"),
            (lambda: (tampered(ws("2026-12-11T17:57:00Z"), env(started="2026-12-11T17:57:00+09:00")),
                      ws("2026-12-11T18:20:00Z")), "a workstation size run without the time it started is not published"),
            (lambda: (tampered(ws("2026-12-11T17:57:00Z"), lambda t: t["environment"].pop("changes")),
                      ws("2026-12-11T18:20:00Z")),
             "a size run built from a working tree with uncommitted changes (or that does not say) is not published"),
            (lambda: both(env(unity_version=None)), "a size run whose builds name no Unity version (None)"),
            (lambda: both(env(unity_version="7000.0.0-a23")),
             "a size run whose builds name no Unity version ('7000.0.0-a23')"),
            (lambda: both(env(target=None)), "a size run whose builds name no build target"),
            (lambda: both(env(format=None)), "a size run whose builds name no binary format"),  # round 2, N1
            (lambda: both(env(target="Standalone_OSX")),
             "the size series sizes-7000.0.0a23-standalone_osx-workstation has no name the page's files can carry"),
            # The merge of 3a's CFE pin: Unity 7's size builds hold the net8.0 asset, Unity 6's netstandard2.0.
            (lambda: both(lambda t: t["environment"]["cfe"].update(
                asset="netstandard2.0", dll_sha256=FULL["cfe"]["dll_sha256"]["netstandard2.0"])),
             '"asset": "netstandard2.0"'),
            (lambda: (self.size_run(20, edit=lambda t: t["environment"]["cfe"].update(
                asset="net8.0", dll_sha256=FULL["cfe"]["dll_sha256"]["net8.0"])), self.size_run(21, edit=lambda t:
                t["environment"]["cfe"].update(asset="net8.0", dll_sha256=FULL["cfe"]["dll_sha256"]["net8.0"]))),
             'but catalogue.json pins {"asset": "netstandard2.0"'))
        self.coreclr_data(os.path.join(self.tmp, "data"))
        before = sorted(os.listdir(os.path.join(self.tmp, "data")))
        for k, (make, why) in enumerate(cases):
            with self.subTest(case=k, why=why):
                run1, run2 = make()
                with self.assertRaisesRegex(H.GateError, re.escape(why)):
                    self.sizes_publish(run1, run2)
                self.assertEqual(sorted(os.listdir(os.path.join(self.tmp, "data"))), before)
        # What gets through the checks but not onto the page writes nothing either (#220 review, B1).
        with mock.patch.object(H, "page_text", side_effect=H.GateError("the page cannot be made")):
            with self.assertRaisesRegex(H.GateError, "the page cannot be made"):
                self.sizes_publish(ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z"))
        self.assertEqual(sorted(os.listdir(os.path.join(self.tmp, "data"))), before)

    def test_a_workstations_list_of_size_runs_is_its_machines_runs_with_their_start(self):
        # #220 round-2 review (Neon B1): --also takes no run of another machine, or without the time it started, even
        # one with problems; nothing is written.
        ws = self.ws_size_run

        def on(cpu, changes=False):
            return lambda rs: [r.update(machine=dict({"host": "local"}, **({"cpu": cpu} if cpu else {})),
                                        changes=changes) for r in rs]
        data = os.path.join(self.tmp, "data")
        self.coreclr_data(data)
        before = sorted(os.listdir(data))
        run1, run2 = ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z")
        for also, why in (
                (ws("2026-12-11T19:00:00Z", tweak=on("Apple M1")),
                 '--also: workstation size run 20261211T190000Z ran on "Apple M1", run 1 on "Apple M4 Max": a '
                 "workstation's series is one machine's"),
                # Earlier than run 1: refused, not taken as the first run without problems.
                (ws("2026-12-11T17:00:00Z", tweak=on("Apple M1")), '20261211T170000Z ran on "Apple M1"'),
                (ws("2026-12-11T19:10:00Z", tweak=on(None)), "20261211T191000Z ran on null, run 1 on"),
                (ws("2026-12-11T19:30:00Z", tweak=on("Apple M1", changes=True)), '20261211T193000Z ran on "Apple M1"'),
                (ws("2026-12-11T21:00:00+09:00"),
                 "--also: workstation size run 20261211T210000+0900 has no time it started as sizes-local records it "
                 "('2026-12-11T21:00:00+09:00')")):
            with self.subTest(why=why):
                with self.assertRaisesRegex(H.GateError, re.escape(why)):
                    self.sizes_publish(run1, run2, [also])
                self.assertEqual(sorted(os.listdir(data)), before)
        # The committed list is held to it as well, and (B2) says of runs 1 and 2 what their tables say.
        data, page = self.sizes_publish(run1, run2, [ws("2026-12-11T19:00:00Z")])
        path = os.path.join(data, self.WS_SERIES + "-runs.json")
        clean = read(path)
        self.assertEqual({r["cpu"] for r in clean["runs"]}, {"Apple M4 Max"})
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), data, page), 0)
        for k, edit, why in (
                (2, {"started": "2026-12-11T21:00:00+09:00"},
                 'workstation size run 20261211T190000Z (started "2026-12-11T21:00:00+09:00", on "Apple M4 Max") is '
                 "not a run of run 1's machine (Apple M4 Max) with the time it started"),
                (2, {"cpu": "Apple M1"}, 'workstation size run 20261211T190000Z (started "2026-12-11T19:00:00Z", on '
                                         '"Apple M1")'),
                (2, {"started": None}, "workstation size run 20261211T190000Z (started null"),
                (0, {"started": "2020-01-01T00:00:00Z", "date": "2020-01-01"},
                 "the list of size runs of {} says of run 20261211T175700Z other than its tables: date \"2020-01-01\" "
                 "(tables: \"2026-12-11\"), started \"2020-01-01T00:00:00Z\" (tables: \"2026-12-11T17:57:00Z\")".format(
                     self.WS_SERIES)),
                (1, {"cpu": "Apple M1"}, 'says of run 20261211T182000Z other than its tables: cpu "Apple M1" (tables: '
                                         '"Apple M4 Max")'),
                (1, {"note": "added by hand"}, 'says of run 20261211T182000Z other than its tables: note "added by '
                                               'hand" (tables: null)'),
                (0, {"digest": "0" * 64}, "says of run 20261211T175700Z other than its tables: digest \"" + "0" * 64)):
            with self.subTest(k=k, edit=edit):
                record = copy.deepcopy(clean)
                record["runs"][k].update(edit)
                self.write(path, record)
                with self.assertRaisesRegex(H.GateError, re.escape(why)):
                    quiet(H.page, argparse.Namespace(check=True), data, page)
        # The list prints a start only when it is one.
        self.assertEqual(H.size_run_list((read(os.path.join(data, self.WS_SERIES + "-run1.json")), None, dict(
            clean, runs=[dict(clean["runs"][0], started="999")]))).split(", ")[0],
            "workstation run 20261211T175700Z (started at a time not recorded)")

    def test_a_size_run_of_a_dirty_tree_is_one_with_a_problem(self):
        # #220 review, B2: a workstation's dirty run fails sizes-local and is listed as not publishable, whatever it
        # built; a run whose files do not say is treated as one that had changes.
        def changes(value, config=None):
            return lambda rs: [r.__setitem__("changes", value) for r in rs if config in (None, r["config"])]
        dirty = read(self.ws_size_run("2026-12-11T17:00:00Z", tweak=changes(True, "nope")))
        self.assertEqual((dirty["environment"]["changes"], dirty["problems"]),
                         (True, ["the tree had uncommitted changes (or did not say): a workstation run measures a "
                                 "commit"]))
        silent = read(self.ws_size_run("2026-12-11T17:00:00Z", tweak=lambda rs: rs[2].pop("changes")))
        self.assertEqual((silent["environment"]["changes"], len(silent["problems"])), (None, 1))
        ci = read(self.size_run(20, tweak=lambda rs: rs[0].pop("changes")))
        self.assertEqual((ci["environment"]["changes"], ci["problems"]), (None, []))  # CI's sizes job: listed, below
        self.assertEqual(H.size_run_record(ci, H.UNUSED)["problems"],
                         ["built from a working tree that does not say whether it had uncommitted changes"])
        ws = self.ws_size_run
        self.coreclr_data(os.path.join(self.tmp, "data"))
        data, page = self.sizes_publish(
            ws("2026-12-11T17:57:00Z"), ws("2026-12-11T18:20:00Z"),
            [ws("2026-12-11T17:00:00Z", tweak=changes(True)),
             ws("2026-12-11T19:30:00Z", tweak=changes(True), high=(500, 800, 751, 800))])
        record = read(os.path.join(data, self.WS_SERIES + "-runs.json"))
        self.assertEqual([(r["run_id"], r["role"], bool(r["problems"]), r["digest"] is None) for r in record["runs"]],
                         [("20261211T170000Z", H.UNUSED, True, True), ("20261211T175700Z", H.RUN1, False, False),
                          ("20261211T182000Z", H.RUN2, False, False), ("20261211T193000Z", H.UNUSED, True, True)])
        self.assertIn("workstation run 20261211T193000Z (started 2026-12-11 19:30:00 UTC), not used (not publishable: "
                      "the tree had uncommitted changes", read(page, False))

    def test_also_lists_a_size_run_that_does_not_say_whether_its_tree_was_clean(self):
        # #220 review, B2: such a run is not compared with run 1's build, as a dirty one is not.
        a, b = read(self.size_run(20)), read(self.size_run(21))
        silent = read(self.size_run(22, edit=lambda t: (t["environment"].pop("changes"), t["environment"][
            "unity_packages"]["base"].update({"com.cysharp.unitask": "2.5.10"}))))
        record = H.sizes_runs_record(a, b, [silent])
        self.assertEqual([(r["run_id"], r["problems"]) for r in record["runs"]][-1],
                         ("22", ["built from a working tree that does not say whether it had uncommitted changes"]))

    def test_sizes_publish_orders_the_series_as_page_check_does(self):
        # #220 review, B1 (sizes-publish makes the page in memory): CI's series first, whichever was published first.
        data = os.path.join(self.tmp, "data")
        self.coreclr_data(data)
        self.sizes_publish(self.ws_size_run("2026-12-11T17:57:00Z"), self.ws_size_run("2026-12-11T18:20:00Z"))
        data, page = self.sizes_publish(self.size_run(20), self.size_run(21))
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), data, page), 0)

    def test_a_size_project_without_its_plugins_meta_is_refused(self):
        # The merge of 3b into 3b-3: lift_plugin_constraint finds the .meta as players-build does (plugin_meta).
        with self.assertRaisesRegex(H.GateError, "CSharpFunctionalExtensions.dll.meta is missing"):
            H.lift_plugin_constraint(os.path.join(self.tmp, "no-project"), "CSharpFunctionalExtensions")

    def test_a_size_run_is_one_runs_files(self):
        # #220 review, B3: not a CI job's file with a local one, nor two CI runs' files.
        def set_(config, **kw):
            return lambda rs: [r.update(kw) for r in rs if r["config"] == config]
        with self.assertRaisesRegex(H.GateError, "the size files differ in event: base \"workflow_dispatch\"; nope "
                                                 "\"local\""):
            self.size_run(20, tweak=set_("nope", event="local", github={}))
        with self.assertRaisesRegex(H.GateError, "the size files differ in GitHub run: base \"20\"; nope \"20\"; "
                                                 "cfe \"21\""):
            self.size_run(20, tweak=lambda rs: rs[2]["github"].update(run_id="21"))
        # A re-run of one job is another attempt of the same run.
        self.size_run(20, tweak=lambda rs: rs[2]["github"].update(run_attempt="2"))

    def test_the_committed_size_series_are_whole(self):
        # #220 review, N5 (M220-20, M220-21): a series is named by any of its files, and each run file holds its own.
        data = os.path.join(self.tmp, "data")
        self.coreclr_data(data)
        self.sizes_publish(self.ws_size_run("2026-12-11T17:57:00Z"), self.ws_size_run("2026-12-11T18:20:00Z"))
        name = self.WS_SERIES
        for gone in ("run1", "run2", "runs"):
            with self.subTest(gone=gone):
                path = os.path.join(data, "{}-{}.json".format(name, gone))
                kept = read(path, False)
                os.remove(path)
                with self.assertRaisesRegex(H.GateError, "the size series {} needs run 1, run 2 and their list".format(
                        name)):
                    H.data_sizes(data)
                with open(path, "w", encoding="utf-8") as fh:
                    fh.write(kept)
        run2 = os.path.join(data, name + "-run2.json")
        kept = read(run2, False)
        with open(run2, "w", encoding="utf-8") as fh:
            json.dump(read(self.size_run(21)), fh)
        with self.assertRaisesRegex(H.GateError, "{}-run2.json: not a run of {}".format(name, name)):
            H.data_sizes(data)

    def test_sizes_local_keeps_one_log_and_the_editors_version(self):
        # #220 review: one run.log for the four configurations (N1), and a --unity-version the bundle contradicts is
        # refused (N4).
        unity = os.path.join(self.tmp, "Unity.app", "Contents", "MacOS", "Unity")
        os.makedirs(os.path.dirname(unity), exist_ok=True)
        with open(unity, "w", encoding="utf-8") as fh:
            fh.write("#!/bin/sh\n")
        os.chmod(unity, 0o755)
        with mock.patch.object(H, "editor_version", return_value="7000.0.0a23"):
            with self.assertRaisesRegex(H.GateError, "is Unity 7000.0.0a23, not --unity-version 6000.0.85f2"):
                H.sizes_local(argparse.Namespace(unity=unity, unity_version="6000.0.85f2", out=self.tmp))
        kept = []

        def measure(args):
            kept.append(args.keep_log)
            with open(os.path.join(args.out, "run.log"), "a", encoding="utf-8") as fh:
                fh.write(args.config + "\n")
            self.write(os.path.join(args.out, "sizes-{}.json".format(args.config)), {})
        with mock.patch.object(H, "editor_version", return_value="7000.0.0a23"), \
                mock.patch.object(H, "LOCAL_ROOT", os.path.join(self.tmp, "Local")), \
                mock.patch.object(H, "utc_now", return_value="2026-12-11T17:57:48Z"), \
                mock.patch.object(H, "sizes_setup", lambda args: None), \
                mock.patch.object(H, "size_build", lambda *a: None), mock.patch.object(H, "sizes_measure", measure), \
                mock.patch.object(H, "sizes_report", lambda args: 0):
            out = os.path.join(self.tmp, "out", "sizes-7000.0.0a23", "20261211T175748Z")
            self.write(os.path.join(out, "run.log"), "an earlier run's log\n")
            quiet(H.sizes_local, argparse.Namespace(unity=unity, unity_version="7000.0.0a23",
                                                    out=os.path.join(self.tmp, "out")))
        self.assertEqual(kept, [True] * 4)
        self.assertEqual(read(os.path.join(out, "run.log"), False), "".join(c + "\n" for c in H.SIZE_CONFIGS))

    def test_the_size_series_of_a_run(self):
        self.assertEqual(H.size_series(read(self.size_run(20))), "sizes")
        t = read(self.ws_size_run("2026-12-11T17:57:00Z"))
        self.assertEqual((H.size_series(t), H.run_id(t), H.workstation(t), H.run_link(t)),
                         (self.WS_SERIES, "20261211T175700Z", True, "workstation run 20261211T175700Z"))
        self.assertEqual(t["environment"]["machine"], {"cpu": "Apple M4 Max", "host": "local"})
        # A run is one run: the four configurations of one start and one machine.
        with self.assertRaisesRegex(H.GateError, "the size files differ in the start of the run"):
            self.ws_size_run("2026-12-11T17:57:00Z",
                             tweak=lambda rs: rs[3].__setitem__("started", "2026-12-11T18:00:00Z"))
        with self.assertRaisesRegex(H.GateError, "the size files differ in the machine's CPU"):
            self.ws_size_run("2026-12-11T17:57:00Z", tweak=lambda rs: rs[1].__setitem__("machine", {"cpu": "Apple M1"}))


class PlayerPublishTests(unittest.TestCase):
    """#86 phase 3: a player series on the page, published by the rules of the CoreCLR runs."""

    SERIES = "player-6000.0.85f2-il2cpp-release-standalonelinux64"

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-3a-")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.data, self.page = os.path.join(self.tmp, "data"), os.path.join(self.tmp, "head-to-head.md")

    def player(self, run_id, cpu="AMD EPYC 7763", tweak=None, edit=None):
        """The tables of one player run (players-report --tables), dispatched as run run_id, with its probes and its
        GC-off measurement; tweak changes the run before it is read, edit the tables after."""
        self.made = getattr(self, "made", 0) + 1  # every call its own files: cases may reuse a run id
        run = PlayerRun(os.path.join(self.tmp, "p{}-{}".format(run_id, self.made)))
        run.env["github"]["run_id"] = run_id
        run.env["machine"]["cpu"] = cpu
        run.gc_off = {}
        run.probe = "done"
        if tweak:
            tweak(run)
        t = H.analyse_player(run.write(), run.cfg)
        if "probes" in t and t["probes"]["state"] == "done":
            t["probes"]["rows"] += [{"id": "nope.unitask.source", "source": "s", "code": "NOPE", "off_main": 20,
                                     "trials": 20, "role": "nope"},
                                    {"id": "cfe.task.source.context", "source": "s", "code": "CFE", "off_main": 0,
                                     "trials": 20, "role": "cfe"}]
        if edit:
            edit(t)
        path = os.path.join(self.tmp, "player-{}-{}.json".format(run_id, self.made))
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(t, fh)
        return path

    def coreclr(self):
        os.makedirs(self.data, exist_ok=True)
        runs = []
        for run_id in ("1", "2"):
            run = Run(os.path.join(self.tmp, "c" + run_id))
            run.env["github"]["run_id"] = run_id
            runs.append(H.analyse(run.write(), CFG))
        for name, t in (("run1", runs[0]), ("run2", runs[1]), ("runs", H.runs_record(runs[0], runs[1], []))):
            with open(os.path.join(self.data, "coreclr-net9.0-{}.json".format(name)), "w") as fh:
                H.dump(t, fh)

    def publish(self, run1, run2, also=()):
        return quiet(H.publish, argparse.Namespace(run1=run1, run2=run2, also=list(also)), self.data, self.page)

    def test_a_player_series_is_published_next_to_coreclr_by_the_same_rules(self):
        self.coreclr()
        self.publish(self.player("11"), self.player("13"), [self.player("12", cpu="Intel Xeon 6975P-C")])
        self.assertEqual(sorted(n for n in os.listdir(self.data) if n.startswith("player-")),
                         [self.SERIES + "-run1.json", self.SERIES + "-run2.json", self.SERIES + "-runs.json"])
        self.assertEqual(read(os.path.join(self.data, self.SERIES + "-runs.json"))["series"], self.SERIES)
        text = read(self.page, False)
        section = text.split("## Unity 6000.0.85f2 IL2CPP (Release, OptimizeSpeed, stripping Minimal) player "
                             "(il2cpp-release), Linux x64\n")[1].split("\n## ")[0]
        for want in (H.PLAYER_TWO_RUNS, "; reproduced)", "### Thread affinity on the player's main thread",
                     "### Async: the task types' floors"):
            self.assertIn(want, section)
        self.assertNotIn(H.PHASE_2B, section)
        self.assertNotIn(H.PLAYER_ONE_RUN, text)
        for want in ("; Unity players: Unity 6000.0.85f2 IL2CPP (Release, OptimizeSpeed, stripping Minimal) player, "
                     "Linux x64. ",
                     "in the Unity players its netstandard2.0 asset (SHA-256 `{}`)".format(sha(CFE_DLL)),
                     "; in the Unity players 2.5.11, the version their project resolved.",
                     "Not published here: each player build run at 1,024 operations per frame as well",
                     # The workstation's timed players and Unity 7's sizes come after 1.7.0 (#221).
                     "players on any system but Linux x64. Pending (#221): the timed players on a macOS arm64 "
                     "workstation, Unity 7 (7000.0.0a23, an alpha; CoreCLR and IL2CPP) and Unity 6 (6000.0.85f2; Mono "
                     "and IL2CPP), and Unity 7's code sizes.",
                     "Unity 6000.0.85f2 IL2CPP, Linux x64: [run 11](https://github.com/o/r/actions/runs/11) (AMD EPYC "
                     "7763), run 1, published on 2026-12-11, [run 12](https://github.com/o/r/actions/runs/12) (Intel "
                     "Xeon 6975P-C), not used, [run 13](https://github.com/o/r/actions/runs/13) (AMD EPYC 7763), the "
                     "reproduction",
                     "- Desktop only (CoreCLR, and Unity players on Linux x64): nothing here is a claim about Android, "
                     "iOS or WebGL (#214).",
                     "- **Unity players** (#86 phase 3) run every row of one library in one player process",
                     "- Not listed: A.suspended on Unity 6000.0.85f2 IL2CPP, Linux x64. Withheld on IL2CPP whatever",
                     # #215 review (Neon N5): the player's own probe table, in its section.
                     "- Thread affinity (Unity 6000.0.85f2 IL2CPP, Linux x64, on the player's main thread, run 1; in "
                     "its section, \"Thread affinity on the player's main thread\"): with `DefaultConfigureAwait = "
                     "true`, CFE on Task resumed on the main thread in 20 of 20 trials",
                     "each player's section ends with its run 1's.",
                     "Each player series has its own (`head-to-head/<series>-run1.json`, `run2`"):
            self.assertIn(want, text)
        # Every comparison allocates the same with collection off (48 B/op each): listed, without an isolated time.
        lines = [l for l in text.split("## Where CFE is as good or better")[1].split("## Async")[0].splitlines()
                 if l.startswith("| Unity 6000.0.85f2 IL2CPP, Linux x64 | ")]
        self.assertTrue(lines)
        self.assertTrue(all(l.endswith(" | – | heap B/op, GC off: the same: 48 B each |") for l in lines), lines)
        self.assertFalse([l for l in lines if "| A.suspended |" in l])
        csv_rows = read(os.path.join(self.data, H.SAMPLES_CSV), False).splitlines()
        self.assertTrue(any(l.startswith(self.SERIES + ",1,11,mixed,nope,") for l in csv_rows))
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), self.data, self.page), 0)
        # The committed player runs are checked as publish checked them: the list of runs of another series,
        runs_path = os.path.join(self.data, self.SERIES + "-runs.json")
        committed = read(runs_path, False)
        with open(runs_path, "w") as fh:
            json.dump(dict(json.loads(committed), series="player-6000.0.85f2-mono-standalonelinux64"), fh)
        with self.assertRaisesRegex(H.GateError, "the list of runs of {} names a run twice, a run without an id, or is "
                                                 "the list of another series".format(self.SERIES)):
            quiet(H.page, argparse.Namespace(check=True), self.data, self.page)
        with open(runs_path, "w") as fh:
            fh.write(committed)
        # a run 2 of another CPU,
        run2 = read(os.path.join(self.data, self.SERIES + "-run2.json"))
        run2["environment"]["machine"]["cpu"] = "AMD EPYC 9V74"
        with open(os.path.join(self.data, self.SERIES + "-run2.json"), "w") as fh:
            json.dump(run2, fh)
        with self.assertRaisesRegex(H.GateError, "different CPUs"):
            quiet(H.page, argparse.Namespace(check=True), self.data, self.page)
        # and a run 1 of another series.
        mono = read(os.path.join(self.data, self.SERIES + "-run1.json"))
        mono["config"] = "mono"
        with open(os.path.join(self.data, self.SERIES + "-run1.json"), "w") as fh:
            json.dump(mono, fh)
        with self.assertRaisesRegex(H.GateError, "-run1.json: not a run of " + self.SERIES):
            quiet(H.page, argparse.Namespace(check=True), self.data, self.page)

    def test_a_player_run_with_problems_is_listed_as_not_used_and_compare_names_its_problems(self):
        # PR #215's review: a player run with problems keeps players-run's environment, which has no runtime or target;
        # its series comes from its builds' facts, so publish lists it and compare names its problems.
        quick = self.player("12", tweak=lambda run: run.env.update(quick=True))
        t = read(quick)
        self.assertTrue(t["problems"])
        self.assertFalse({"runtime", "target"} & set(t["environment"]))
        self.assertEqual(H.series(t), self.SERIES)
        good1, good2 = self.player("11"), self.player("13")
        self.coreclr()
        self.publish(good1, good2, [quick])
        runs = read(os.path.join(self.data, self.SERIES + "-runs.json"))["runs"]
        self.assertEqual([(r["run_id"], r["role"], bool(r["problems"])) for r in runs],
                         [("11", H.RUN1, False), ("12", H.UNUSED, True), ("13", H.RUN2, False)])
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), self.data, self.page), 0)
        for first, second in ((quick, good2), (good1, quick)):
            with self.subTest(first=os.path.basename(first)):
                with self.assertRaisesRegex(H.GateError, "with problems"):
                    H.compare(argparse.Namespace(a=first, b=second, out=None))

    def test_publish_refuses_a_player_run_that_is_not_one_experiment_with_run_1(self):
        def stripping(t):
            t["environment"]["runtime"]["managed_stripping"] = "High"

        def asset(t):
            t["environment"]["cfe"]["dll_sha256"] = "e" * 64

        def mono(t):
            t["config"] = "mono"

        def local(run):
            run.env["event"] = "local"

        def unprobed(run):
            run.probe = None

        def probe_failed(run):
            run.probe = "failed"

        def no_gc_off(run):
            run.gc_off = None

        def packages(t):
            t["environment"]["unity_packages"] = dict(t["environment"]["unity_packages"], **{"com.cysharp.unitask": "2.5.10"})

        def left_out(t):
            t["environment"]["left_out"] = ["A.valuetask"]

        def debug(t):
            t["config"] = "il2cpp-debug"

        def runtime(key, value):
            return lambda t: t["environment"]["runtime"].__setitem__(key, value)

        def cfe_asset(t):
            t["environment"]["cfe"]["asset"] = "net8.0"

        def not_built(t):
            t["environment"]["not_built"] = ["A.valuetask"]

        def gc_off_none(t):
            t["gc_off"] = None

        def gc_off_one_role(t):
            t["gc_off"].pop(H.ROLES[-1])
        cases = (
            # #215 review (Neon N6: M07, M08, M12, M15): every key of PLAYER_SAME, and (N2) a GC-off reading of None.
            (self.player("12", edit=runtime("arch", "ARM64")), (), "differ in their Unity runtime"),
            (self.player("12", edit=runtime("il2cpp_code_generation", "OptimizeSize")), (),
             "differ in their Unity runtime"),
            (self.player("12", edit=cfe_asset), (), "differ in their CFE"),
            (self.player("12", edit=not_built), (), "differ in their rows left out"),
            (self.player("12", edit=gc_off_none), (), "without its heap B/op with automatic collection off"),
            (self.player("12", edit=gc_off_one_role), (), "without its heap B/op with automatic collection off"),
            # #215 review (Neon B2): players-frames' 1,024 run is not published, whatever run 1 is.
            (self.player("12", tweak=lambda run: (setattr(run, "frame_ops", 1024),
                                                  run.env.__setitem__("frame_slice_ops", 1024))), (),
             "a player run at 1024 operations per frame is not published: the page publishes the runs at 4096"),
            (self.player("12", edit=stripping), (), "differ in their Unity runtime"),
            (self.player("12", edit=asset), (), "differ in their CFE"),
            (self.player("12", edit=packages), (), "differ in their Unity packages"),
            (self.player("12", edit=left_out), (), "differ in their rows left out"),
            (self.player("12", edit=debug), (), "player-12-\\d+.json is not a CoreCLR or player run's tables"),
            (self.player("12", cpu="AMD EPYC 9V74"), (), "different CPUs"),
            # A workstation's run is a series of its own (#86 phase 3b), never CI's run 2.
            (self.player("12", tweak=local), (), "the two runs measured {} and {}-workstation".format(self.SERIES,
                                                                                                     self.SERIES)),
            (self.player("12", tweak=unprobed), (), "whose thread-affinity probes did not run is not published"),
            (self.player("12", tweak=probe_failed), (), "whose thread-affinity probes ended failed is not published"),
            (self.player("12", tweak=no_gc_off), (), "without its heap B/op with automatic collection off"),
            (self.player("12", edit=mono), (), "the two runs measured {} and player-6000.0.85f2-mono-standalonelinux64"
             .format(self.SERIES)),
            (self.player("12"), (self.player("13", edit=mono),),
             "--also: a run of player-6000.0.85f2-mono-standalonelinux64 is not a run of " + self.SERIES),
            # the first CPU model to reach two runs, in dispatch order: 9 and 11, not 11 and 12
            (self.player("12"), (self.player("9"),), "the rule picks runs 9 and 11"),
        )
        run1 = self.player("11")
        for k, (run2, also, why) in enumerate(cases):
            with self.subTest(case=k):
                with self.assertRaisesRegex(H.GateError, why):
                    self.publish(run1, run2, also)
                self.assertFalse(os.path.exists(self.data))
        # compare and publish refuse two series before they read the runs (timed_pair); the reproduction itself refuses
        # them too, as two runs differing only in their build target would otherwise pass for one experiment.
        def macos(t):
            t["environment"]["target"] = "StandaloneOSX"
        with self.assertRaisesRegex(H.GateError, "the two runs measured {} and player-6000.0.85f2-il2cpp-release-"
                                                 "standaloneosx$".format(self.SERIES)):
            H.reproduction(read(run1), read(self.player("12", edit=macos)))

    def test_an_unpublishable_run_in_also_is_listed_with_its_reason_out_of_the_tie_breaker(self):
        # #215 review (Neon B1): a run players-report failed (its probes did not finish) or without its GC-off reading
        # still writes its tables with no problems. In --also it is listed with the reason: the tie-breaker skips it,
        # so the commit stays publishable, and the page quotes none of its comparisons.
        failed = self.player("11", tweak=lambda run: setattr(run, "probe", "failed"))
        self.assertEqual(read(failed)["problems"], [])
        self.coreclr()
        self.publish(self.player("12"), self.player("13"), [failed])
        runs = read(os.path.join(self.data, self.SERIES + "-runs.json"))["runs"]
        self.assertEqual([(r["run_id"], r["role"], r["problems"]) for r in runs], [
            ("11", H.UNUSED, ["a player run whose thread-affinity probes ended failed is not published (#86 phase 2b)"]),
            ("12", H.RUN1, []), ("13", H.RUN2, [])])
        self.assertNotIn("comparisons", runs[0])
        self.assertIn("[run 11](https://github.com/o/r/actions/runs/11) (AMD EPYC 7763), not used (not publishable: a "
                      "player run whose thread-affinity probes ended failed is not published (#86 phase 2b))",
                      read(self.page, False))
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), self.data, self.page), 0)
        # On another CPU model, its comparisons are not quoted "in the runs not used".
        shutil.rmtree(self.data)
        self.coreclr()
        unprobed = self.player("10", cpu="Intel Xeon 6975P-C", tweak=lambda run: setattr(run, "probe", None))
        no_gc = self.player("9", cpu="Intel Xeon 6975P-C", tweak=lambda run: setattr(run, "gc_off", None))
        self.publish(self.player("12"), self.player("13"), [unprobed, no_gc])
        runs = read(os.path.join(self.data, self.SERIES + "-runs.json"))["runs"]
        self.assertEqual([(r["run_id"], r["problems"][0][:40]) for r in runs[:2]], [
            ("9", "a player run without its heap B/op with "), ("10", "a player run whose thread-affinity probe")])
        self.assertFalse(any("comparisons" in r for r in runs))
        self.assertNotIn("Intel Xeon 6975P-C 0.", read(self.page, False))

    def test_also_takes_a_series_runs_at_4096_and_lists_another_experiment_with_its_reason(self):
        # #215 review (Neon B3): players-frames' 1,024 run of a dispatch is not a run of the series' list; a run of
        # another experiment (here another architecture) is listed with the reason, out of the tie-breaker, which
        # would otherwise pick runs 10 and 12.
        frames = self.player("14", tweak=lambda run: (setattr(run, "frame_ops", 1024),
                                                      run.env.__setitem__("frame_slice_ops", 1024)))
        self.coreclr()
        with self.assertRaisesRegex(H.GateError, "--also: run 14 at 1024 operations per frame is players-frames' "
                                                 "second run of a build: give the run's tables at 4096"):
            self.publish(self.player("12"), self.player("13"), [frames])
        # A run with problems is listed whatever its frame size: it is not used.
        crashed = self.player("14", tweak=lambda run: (setattr(run, "frame_ops", 1024),
                                                       run.env.__setitem__("frame_slice_ops", 1024)),
                              edit=lambda t: t.__setitem__("problems", ["the player crashed"]))
        self.publish(self.player("12"), self.player("13"), [crashed])
        self.assertEqual([(r["run_id"], r["problems"]) for r in read(os.path.join(
            self.data, self.SERIES + "-runs.json"))["runs"]], [("12", []), ("13", []), ("14", ["the player crashed"])])
        shutil.rmtree(self.data)
        self.coreclr()

        def arm64(t):
            t["environment"]["runtime"]["arch"] = "ARM64"
        self.publish(self.player("12"), self.player("13"), [self.player("10", edit=arm64)])
        runs = read(os.path.join(self.data, self.SERIES + "-runs.json"))["runs"]
        self.assertEqual(runs[0]["problems"], ["another experiment than run 1: it differs in its Unity runtime"])
        self.assertNotIn("comparisons", runs[0])
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), self.data, self.page), 0)
        # A scalar difference is named with both values; and two runs of other frame sizes cannot be compared.
        self.assertEqual(H.run_record(read(self.player("15", edit=lambda t: t["environment"].__setitem__("passes", 5))),
                                      H.UNUSED, read(self.player("12")))["problems"],
                         ["another experiment than run 1: it differs in its number of passes (1 and 5)"])
        with self.assertRaisesRegex(H.GateError, "differ in their operations per frame \\(4096 and 1024\\)"):
            H.reproduction(read(self.player("12")), read(frames))

    def test_a_series_is_named_by_its_files_and_by_its_builds(self):
        # #215 review (Neon N1, M50): a player series without one of its runs is refused, not dropped; (N3, M52) a run
        # with problems takes its series from the nope build's facts, and a run naming no Unity version has none.
        self.coreclr()
        self.publish(self.player("11"), self.player("12"))
        for gone in ("-run2.json", "-run1.json"):
            os.remove(os.path.join(self.data, self.SERIES + gone))
            with self.assertRaisesRegex(H.GateError, "{} needs both runs".format(self.SERIES)):
                quiet(H.page, argparse.Namespace(check=True), self.data, self.page)
        quick = read(self.player("13", tweak=lambda run: run.env.update(quick=True)))
        quick["environment"]["builds"].pop("cfe")
        self.assertEqual(H.series(quick), self.SERIES)
        quick["environment"]["runtime"] = None
        self.assertEqual(H.series(quick), self.SERIES)
        quick["environment"]["builds"]["nope"].pop("unity_version")
        with self.assertRaisesRegex(H.GateError, "names no Unity version or build target"):
            H.series(quick)

    def test_a_ratio_run_2_does_not_reproduce_says_so_in_the_players_tables(self):
        a, b = read(self.player("11")), read(self.player("12"))
        published = [(f, c) for f in a["families"] for c in f["comparisons"] if c["mixed"]["status"] == H.PUBLISHED]
        self.assertTrue(published)
        f, c = published[0]
        other = [x for g in b["families"] for x in g["comparisons"] if (x["nope"], x["cfe"]) == (c["nope"], c["cfe"])][0]
        other["mixed"]["ratio"] = c["mixed"]["ratio"] * 1.2
        rep = H.reproduction(a, b)
        self.assertEqual(rep["mixed|{}|{}".format(c["nope"], c["cfe"])]["status"], H.MOVED)
        md = H.player_markdown(a, "##", rep, None)
        self.assertIn("not reproduced (moved more than 10%): {} / {}".format(
            H.fmt_x(c["mixed"]["ratio"]), H.fmt_x(c["mixed"]["ratio"] * 1.2)), md)

    def test_a_players_bytes_cell_uses_the_gc_off_reading_only_when_both_are_calibrated(self):
        def row(verdict, b_op):
            return {"alloc": {role: {"verdict": verdict} for role in H.ROLES},
                    "gc_off": {role: {"b_op": b_op} for role in H.ROLES}}
        calibrated = {"gc_off": {role: {"calibrated": True} for role in H.ROLES}}
        self.assertEqual(H.player_alloc_cell(calibrated, row("allocates", 48.2), row("allocates", 56.0)),
                         ("heap B/op, GC off: NOPE less: NOPE 48 B, CFE 56 B", False))
        self.assertEqual(H.player_alloc_cell(calibrated, row("allocates", 486.4), row("allocates", 486.0)),
                         ("heap B/op, GC off: the same: 486 B each", True))
        missed = {"gc_off": {"nope": {"calibrated": True}, "cfe": {"calibrated": False}}}
        self.assertEqual(H.player_alloc_cell(missed, row("allocates", 48.0), row("0 B", None)),
                         ("heap growth: **CFE less**: CFE 0 B, NOPE allocates", True))
        self.assertEqual(H.player_alloc_cell(missed, row("allocates", 48.0), row("allocates", 56.0)),
                         ("heap growth: both allocate (no B/op: GC-off reading withheld)", False))
        self.assertEqual(H.player_alloc_cell({}, row("0 B", None), row("0 B", None)), ("heap growth: 0 B each", True))


class LocalPlayerTests(unittest.TestCase):
    """#86 phase 3b: the players on a workstation, Unity 7 (7000.0.0a23) among them."""

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-3b-")
        self.addCleanup(shutil.rmtree, self.tmp, True)

    def test_unity_7_players_load_cfes_net8_asset_and_build_its_valuetask_rows(self):
        self.assertEqual([H.player_cfe_asset(v) for v in ("6000.0.85f2", "7000.0.0a23")], ["netstandard2.0", "net8.0"])
        self.assertEqual(H.player_properties("6000.0.85f2"), ["TargetFramework=netstandard2.1", "H2HPlayer=true"])
        self.assertEqual(H.player_properties("7000.0.0a23"), ["TargetFramework=net8.0", "H2HPlayer=true"])
        for bad in (None, "", "7000", "Unity 7"):
            with self.assertRaisesRegex(H.GateError, "is not a Unity version"):
                H.unity_major(bad)
        # catalogue.json pins both assets, and the cfe variant defines H2H_CFE_VALUETASK when evaluated for net8.0.
        self.assertEqual(sorted(FULL["cfe"]["dll_sha256"]), ["net8.0", "netstandard2.0"])
        with open(H.variant_project("H2HCfe"), encoding="utf-8") as fh:
            self.assertIn("<PropertyGroup Condition=\"'$(TargetFramework)' == 'net8.0'\">\n"
                          "    <DefineConstants>$(DefineConstants);H2H_CFE_VALUETASK</DefineConstants>", fh.read())
        calls, assets = [], []

        def evaluate(project, properties=(), plugins=()):
            if project == P.HARNESS_PROJECT:
                return {"name": "NOPE.Regression.Harness", "files": [], "defines": [], "metadata": [], "packages": [],
                        "plugins": []}
            calls.append(list(properties))
            name = os.path.basename(project)[len("NOPE.Regression."):-len(".csproj")]
            return {"name": "NOPE.Regression." + name, "files": [], "defines": [], "metadata": [],
                    "packages": list(H.PLAYER_PACKAGES), "plugins": [FULL["cfe"]["package"]] if name == "H2HCfe" else []}

        with mock.patch.object(H, "player_cfe_dll", side_effect=lambda cfg, asset: assets.append(asset) or "c.dll"), \
                mock.patch.object(P, "evaluate", side_effect=evaluate), mock.patch.object(P, "generate") as generate, \
                mock.patch.object(H, "sha256_file", return_value="0" * 64), \
                mock.patch("sys.stdout", new_callable=io.StringIO) as out:
            H.players_setup(argparse.Namespace(project=os.path.join(self.tmp, "Unity7"), unity_version="7000.0.0a23"))
        self.assertEqual((assets, calls), (["net8.0"], [["TargetFramework=net8.0", "H2HPlayer=true"]] * 2))
        self.assertEqual(generate.call_args[0][1], "7000.0.0a23")
        self.assertIn("the net8.0 asset from the NuGet cache", out.getvalue())

    def project(self, version):
        project = os.path.join(self.tmp, "Unity-" + version)
        os.makedirs(os.path.join(project, "ProjectSettings"))
        with open(os.path.join(project, "ProjectSettings", "ProjectVersion.txt"), "w", encoding="utf-8") as fh:
            fh.write("m_EditorVersion: {}\nm_EditorVersionWithRevision: {} (x)\n".format(version, version))
        package = FULL["cfe"]["package"]
        folder = os.path.join(project, "Assets", "Regression", "Plugins", package)
        os.makedirs(folder)
        with open(os.path.join(folder, package + ".dll.meta"), "w", encoding="utf-8") as fh:
            fh.write(P.plugin_meta(package, [P.VARIANT_DEFINE_PREFIX + "H2HCFE"]))
        return project, os.path.join(folder, package + ".dll.meta")

    def editor(self, version):
        """A Unity.app whose Info.plist names version, as the Hub installs it."""
        app = os.path.join(self.tmp, "Editor-" + version, "Unity.app")
        os.makedirs(os.path.join(app, "Contents", "MacOS"), exist_ok=True)
        with open(os.path.join(app, "Contents", "Info.plist"), "wb") as fh:
            H.plistlib.dump({"CFBundleVersion": version}, fh)
        return os.path.join(app, "Contents", "MacOS", "Unity")

    def build(self, version, config, fail=None, built=None, unity=None, edit_meta=None, before=None):
        """players-build with players.py build replaced: [(variants, the plugin's meta during that session)]. Each
        player's build.txt names built (default: version; a dict: per player); unity: the Editor (default: a bundle of
        version); before(the configuration's build folder) runs first."""
        project, meta = self.project(version)
        if edit_meta:
            with open(meta, encoding="utf-8") as fh:
                text = edit_meta(fh.read())
            with open(meta, "w", encoding="utf-8") as fh:
                fh.write(text)
        builds, sessions = os.path.join(self.tmp, "Builds"), []

        def build(args):
            with open(meta, encoding="utf-8") as fh:
                sessions.append((args.variants, fh.read()))
            os.makedirs(os.path.join(args.builds, args.config), exist_ok=True)
            with open(os.path.join(args.builds, args.config, "unity-build.log"), "w") as fh:
                fh.write(args.variants)
            for v in args.variants.split(","):
                os.makedirs(os.path.join(args.builds, args.config, v), exist_ok=True)
                with open(os.path.join(args.builds, args.config, v, "build.txt"), "w") as fh:
                    fh.write("unity_version={}\nresult=Succeeded\n".format(
                        (built.get(v) if isinstance(built, dict) else built) or version))
            return 1 if args.variants == fail else 0

        if before:
            before(os.path.join(builds, config))
        with mock.patch.object(P, "build", side_effect=build), mock.patch("sys.stdout", new_callable=io.StringIO):
            try:
                H.players_build(argparse.Namespace(unity=unity or self.editor(version), config=config, project=project,
                                                   builds=builds))
            finally:
                with open(meta, encoding="utf-8") as fh:
                    want = P.plugin_meta(FULL["cfe"]["package"], [P.VARIANT_DEFINE_PREFIX + "H2HCFE"])
                    self.assertEqual(fh.read(), edit_meta(want) if edit_meta else want)
        return sessions, os.path.join(builds, config)

    def test_players_build_builds_unity_7s_players_in_a_session_each_and_unity_6s_in_one(self):
        constrained = "  defineConstraints:\n  - NOPE_REGRESSION_VARIANT_H2HCFE\n"
        sessions, out = self.build("6000.0.85f2", "il2cpp-release")
        self.assertEqual([v for v, _ in sessions], ["H2HNope,H2HCfe"])
        self.assertIn(constrained, sessions[0][1])
        self.assertEqual([n for n in os.listdir(out) if n.endswith(".log")], ["unity-build-H2HNope-H2HCfe.log"])
        shutil.rmtree(self.tmp)
        os.makedirs(self.tmp)
        sessions, out = self.build("7000.0.0a23", "unity7-coreclr")
        # Unity 7 checks a plugin's define constraint against the defines the Editor started with: the cfe player's
        # session lifts it (and builds that player alone), the nope player's keeps it, which keeps CFE out.
        self.assertEqual([v for v, _ in sessions], ["H2HNope", "H2HCfe"])
        self.assertIn(constrained, sessions[0][1])
        self.assertNotIn("NOPE_REGRESSION_VARIANT_H2HCFE", sessions[1][1])
        self.assertIn("  defineConstraints: []\n  isPreloaded: 0\n", sessions[1][1])
        self.assertEqual(sorted(n for n in os.listdir(out) if n.endswith(".log")),
                         ["unity-build-H2HCfe.log", "unity-build-H2HNope.log"])
        # #218 delta review (Neon N3): an earlier build's players and local's stamp go first, as local removes them: a
        # second session that fails leaves no cfe player of another build next to this nope player.

        def earlier(folder):
            for v in ("H2HNope", "H2HCfe"):
                os.makedirs(os.path.join(folder, v), exist_ok=True)
                with open(os.path.join(folder, v, "earlier-player"), "w") as fh:
                    fh.write("an earlier build")
            with open(os.path.join(folder, H.LOCAL_STAMP), "w") as fh:
                fh.write("{}")
        for version, config, fail in (("7000.0.0a23", "unity7-coreclr", "H2HCfe"), ("6000.0.85f2", "mono", None)):
            with self.subTest(version=version):
                shutil.rmtree(self.tmp)
                os.makedirs(self.tmp)
                with contextlib.suppress(H.GateError) if fail else contextlib.nullcontext():
                    _, out = self.build(version, config, fail=fail, before=earlier)
                out = os.path.join(self.tmp, "Builds", config)
                self.assertEqual(glob.glob(os.path.join(out, "*", "earlier-player")), [])
                self.assertFalse(os.path.exists(os.path.join(out, H.LOCAL_STAMP)))

    def test_players_build_refuses_another_editor_or_a_configuration_the_version_does_not_have(self):
        with self.assertRaisesRegex(H.GateError, "the build of unity7-coreclr \\(H2HCfe\\) failed: see .*"
                                                 "unity-build-H2HCfe.log"):
            self.build("7000.0.0a23", "unity7-coreclr", fail="H2HCfe")  # the meta is restored all the same (build())
        for version, config, why in (
                ("6000.0.85f2", "unity7-coreclr", "unity7-coreclr is a Unity 7 configuration; the project is Unity "
                                                  "6000.0.85f2's"),
                ("7000.0.0a23", "mono", "Unity 7 has no Mono backend")):
            with self.subTest(config=config):
                shutil.rmtree(self.tmp)
                os.makedirs(self.tmp)
                with self.assertRaisesRegex(H.GateError, why):
                    self.build(version, config)
        project, _ = self.project("7000.0.0a24")
        with self.assertRaisesRegex(H.GateError, "is Unity 7000.0.0a23, but the project is 7000.0.0a24's"):
            H.players_build(argparse.Namespace(unity=self.editor("7000.0.0a23"), config="il2cpp-release",
                                               project=project, builds=os.path.join(self.tmp, "b")))
        self.assertIsNone(H.editor_version("/opt/unity/Editor/Unity"))  # a Linux Editor: no bundle to read
        # #218 review (Neon B2, M28): a link is read where it points; a bundle without Info.plist names no version.
        link = os.path.join(self.tmp, "unity-link")
        os.symlink(self.editor("7000.0.0a23"), link)
        self.assertEqual(H.editor_version(link), "7000.0.0a23")
        with self.assertRaisesRegex(H.GateError, "is Unity 7000.0.0a23, but the project is 7000.0.0a24's"):
            H.players_build(argparse.Namespace(unity=link, config="il2cpp-release", project=project,
                                               builds=os.path.join(self.tmp, "b")))
        exe = self.editor("7000.0.0a23")
        os.remove(os.path.join(os.path.dirname(os.path.dirname(exe)), "Info.plist"))
        self.assertIsNone(H.editor_version(exe))
        version_txt = os.path.join(project, "ProjectSettings", "ProjectVersion.txt")
        for text, why in (("m_EditorVersion: 2022\n", "'2022' is not a Unity version"),
                          ("m_EditorVersionWithRevision: 7000.0.0a23 (x)\n", "ProjectVersion.txt names no m_EditorVersion")):
            with self.subTest(text=text):
                with open(version_txt, "w", encoding="utf-8") as fh:
                    fh.write(text)
                with self.assertRaisesRegex(H.GateError, re.escape(why)):
                    H.project_unity_version(project)
        os.remove(version_txt)
        with self.assertRaisesRegex(H.GateError, "ProjectVersion.txt is missing: generate the project first"):
            H.project_unity_version(project)

    def test_players_build_checks_each_players_editor_and_the_plugins_constraint_first(self):
        # #218 review (Neon B2): an Editor without a bundle (Linux, a wrapper) is checked by what each build.txt names.
        wrapper = os.path.join(self.tmp, "unity-wrapper")
        with self.assertRaisesRegex(H.GateError, "unity-wrapper built the H2HNope player with Unity 6000.0.86f1, but "
                                                 "the project is 6000.0.85f2's"):
            self.build("6000.0.85f2", "mono", built="6000.0.86f1", unity=wrapper)
        shutil.rmtree(self.tmp)
        os.makedirs(self.tmp)
        sessions, _ = self.build("6000.0.85f2", "mono", unity=wrapper)
        self.assertEqual([v for v, _ in sessions], ["H2HNope,H2HCfe"])
        # #218 delta review (Neon N2: D08): the second player's too.
        for version, config in (("6000.0.85f2", "mono"), ("7000.0.0a23", "unity7-coreclr")):
            with self.subTest(version=version):
                shutil.rmtree(self.tmp)
                os.makedirs(self.tmp)
                with self.assertRaisesRegex(H.GateError, "unity-wrapper built the H2HCfe player with Unity "
                                                         "6000.0.86f1, but the project is {}'s".format(version)):
                    self.build(version, config, built={"H2HCfe": "6000.0.86f1"}, unity=wrapper)
        # (N3, M11) a plugin left without its constraint is refused before the first session, and by
        # plugin_unconstrained itself; a missing meta is named.
        shutil.rmtree(self.tmp)
        os.makedirs(self.tmp)

        def lifted(text):
            return re.sub(r"^  defineConstraints:\n(?:  - .*\n)+", "  defineConstraints: []\n", text, flags=re.M)
        with self.assertRaisesRegex(H.GateError, "CFE's plugin in .* has no define constraint: run players-setup again"):
            self.build("7000.0.0a23", "unity7-coreclr", edit_meta=lifted)
        project = os.path.join(self.tmp, "Unity-7000.0.0a23")
        with self.assertRaisesRegex(H.GateError, "no define constraint to lift"):
            with H.plugin_unconstrained(project, FULL["cfe"]["package"]):
                pass
        os.remove(H.plugin_meta(project, FULL["cfe"]["package"]))
        with self.assertRaisesRegex(H.GateError, "dll.meta is missing: run players-setup first"):
            H.plugin_meta(project, FULL["cfe"]["package"])

    def test_the_load_sampler_records_the_load_from_start_to_end(self):
        # #218 review (Neon N5): readings for as many samples as the sampler takes, however slow the test runner.
        loads = itertools.chain([1.0, 2.5, 3.25], itertools.repeat(9.0))
        with mock.patch.object(H.os, "getloadavg", side_effect=lambda: (next(loads), 0.0, 0.0)):
            sampler = H.LoadSampler(interval=0.02)
            with sampler:
                deadline = H.time.monotonic() + 30
                while len(sampler.record()["samples"]) < 3 and H.time.monotonic() < deadline:
                    H.time.sleep(0.01)
        samples = sampler.record()["samples"]
        self.assertEqual([x[1] for x in samples[:3]], [1.0, 2.5, 3.25])
        self.assertGreaterEqual(len(samples), 4)  # and one more at the end
        self.assertEqual([x[0] for x in samples], sorted(x[0] for x in samples))
        self.assertEqual(sampler.record()["interval_s"], 0.02)
        # #218 review (Neon N1): a system without a load average (Windows) records none, and a timed local run refuses
        # to start there.
        # #218 delta review (Neon B1): a CoreCLR run records the 1-, 5- and 15-minute averages; a workstation's sampler
        # and local's gate read the first.
        with mock.patch.object(H.os, "getloadavg", return_value=(0.804, 0.29, 0.1)):
            self.assertEqual(H.load_average(), [0.8, 0.29, 0.1])
            self.assertEqual(H.load_average_1m(), 0.8)
        for failure in (AttributeError, OSError):
            with mock.patch.object(H.os, "getloadavg", side_effect=failure):
                self.assertIsNone(H.load_average())
        with mock.patch.object(H.os, "getloadavg", side_effect=AttributeError):
            self.assertIsNone(H.load_average_1m())
            with H.LoadSampler(interval=60) as sampler:
                pass
            self.assertEqual([x[1] for x in sampler.record()["samples"]], [None, None])

    def local(self, *, busy=0.5, changes=False, commit="c" * 40, editor="7000.0.0a23", build_error=None,
              run_error=None, run_env=False, report_code=0, report_error=None, **kw):
        """local with setup, build, run and report replaced: the steps it took, in order (also self.steps when it
        raises; its result in self.code). busy None: the system has no load average."""
        steps = self.steps = []
        default_unity = os.path.join(self.tmp, "Unity.app", "Contents", "MacOS", "Unity")
        if "unity" not in kw and not os.path.exists(default_unity):
            os.makedirs(os.path.dirname(default_unity), exist_ok=True)
            with open(default_unity, "w", encoding="utf-8") as fh:
                fh.write("#!/bin/sh\n")
            os.chmod(default_unity, 0o755)
        args = argparse.Namespace(unity=default_unity,
                                  unity_version=None, config="unity7-coreclr", passes=3, out=os.path.join(self.tmp, "out"),
                                  rebuild=False, quick=False, clean=False)
        for k, v in kw.items():
            setattr(args, k, v)

        def build(a):
            steps.append(("build", a.config))
            os.makedirs(os.path.join(a.builds, a.config), exist_ok=True)
            if build_error:
                raise H.GateError(build_error)
            return 0

        def run(a):
            steps.append(("run", a.builds, a.out, a.passes, a.quick))
            if run_env:
                os.makedirs(a.out, exist_ok=True)
                with open(os.path.join(a.out, "environment.json"), "w") as fh:
                    fh.write("{}")
            if run_error:
                raise H.GateError(run_error)

        def report(a):
            steps.append(("report", a.tables))
            if report_error:
                raise H.GateError(report_error)
            return report_code

        load = {"return_value": (busy, 0.0, 0.0)} if busy is not None else {"side_effect": OSError}
        with mock.patch.object(H, "LOCAL_ROOT", os.path.join(self.tmp, "Local")), \
                mock.patch.object(H, "editor_version", return_value=editor), \
                mock.patch.object(H, "tree_changes", return_value=changes), \
                mock.patch.object(H.R, "git", return_value=commit), \
                mock.patch.object(H.os, "getloadavg", **load), \
                mock.patch.object(H, "players_setup", side_effect=lambda a: steps.append(("setup", a.unity_version))), \
                mock.patch.object(H, "players_build", side_effect=build), \
                mock.patch.object(H, "players_run", side_effect=run), \
                mock.patch.object(H, "players_report", side_effect=report), \
                mock.patch("sys.stdout", new_callable=io.StringIO), mock.patch("sys.stderr", new_callable=io.StringIO):
            self.code = H.local(args)
        return steps

    def test_local_builds_once_per_commit_and_runs_on_a_quiet_machine(self):
        root = os.path.join(self.tmp, "Local", "7000.0.0a23")
        steps = self.local()
        self.assertEqual(steps[:2], [("setup", "7000.0.0a23"), ("build", "unity7-coreclr")])
        run, report = steps[2], steps[3]
        self.assertEqual(run[1], os.path.join(root, "Builds", "unity7-coreclr"))
        self.assertRegex(run[2], re.escape(os.path.join(self.tmp, "out", "7000.0.0a23-unity7-coreclr")) +
                         r"/\d{8}T\d{6}Z/run$")
        self.assertEqual(report[1], os.path.join(os.path.dirname(run[2]), "tables-player-unity7-coreclr.json"))
        stamp = read(os.path.join(root, "Builds", "unity7-coreclr", H.LOCAL_STAMP))
        self.assertEqual({k: stamp[k] for k in ("commit", "unity_version", "config", "changes")},
                         {"commit": "c" * 40, "unity_version": "7000.0.0a23", "config": "unity7-coreclr",
                          "changes": False})
        # The second run measures the same build; --rebuild, or a tree with changes, builds again.
        self.assertEqual([x[0] for x in self.local()], ["run", "report"])
        self.assertEqual([x[0] for x in self.local(rebuild=True)], ["setup", "build", "run", "report"])
        self.assertEqual([x[0] for x in self.local(changes=True)], ["setup", "build", "run", "report"])
        self.assertEqual(read(os.path.join(root, "Builds", "unity7-coreclr", H.LOCAL_STAMP))["changes"], True)
        self.assertEqual([x[0] for x in self.local()], ["setup", "build", "run", "report"])  # not a build of the commit
        # A build of another commit is not reused either, and the stamp then names the new commit.
        self.assertEqual([x[0] for x in self.local()], ["run", "report"])
        self.assertEqual([x[0] for x in self.local(commit="d" * 40)], ["setup", "build", "run", "report"])
        self.assertEqual(read(os.path.join(root, "Builds", "unity7-coreclr", H.LOCAL_STAMP))["commit"], "d" * 40)
        self.assertEqual([x[0] for x in self.local(commit="d" * 40)], ["run", "report"])
        # A timed run starts only on a quiet machine; a quick one, for trying the pipeline, starts anyway.
        with self.assertRaisesRegex(H.GateError, "load average is 4.50, above 4.0: a timed run starts only on a quiet "
                                                 "machine"):
            self.local(busy=4.5)
        self.assertEqual([x[0] for x in self.local(busy=4.5, quick=True)], ["run", "report"])
        self.local(clean=True)
        self.assertFalse(os.path.exists(os.path.join(self.tmp, "Local")))
        with self.assertRaisesRegex(H.GateError, "local takes --unity and --config"):
            self.local(config=None)

    def test_local_checks_its_arguments_and_the_load_at_the_limit(self):
        # #218 review (Neon N6: M17-M23): the limit is "at or below 4.0"; --unity is required; an Editor without a
        # bundle takes --unity-version, one with a bundle must agree with it (B2); a configuration the version does not
        # have is refused before players-setup writes anything (N3); --quick reaches players-run; the report's exit
        # code is local's.
        self.assertEqual([x[0] for x in self.local(busy=4.0)], ["setup", "build", "run", "report"])
        with self.assertRaisesRegex(H.GateError, "load average is 4.01, above 4.0"):
            self.local(busy=4.01)
        with self.assertRaisesRegex(H.GateError, "this system gives no load average"):
            self.local(busy=None)
        self.assertEqual(self.local(busy=None, quick=True)[0][4], True)
        with self.assertRaisesRegex(H.GateError, "local takes --unity and --config"):
            self.local(unity=None)
        with self.assertRaisesRegex(H.GateError, "is not inside a Unity.app bundle, so its version is not known"):
            self.local(editor=None)
        self.assertEqual(self.local(editor=None, unity_version="7000.0.0a23")[-2][0], "run")
        with self.assertRaisesRegex(H.GateError, "is Unity 7000.0.0a23, not --unity-version 6000.0.85f2"):
            self.local(unity_version="6000.0.85f2")
        with self.assertRaisesRegex(H.GateError, "Unity 7 has no Mono backend"):
            self.local(config="mono")
        self.assertEqual(self.steps, [])
        # #218 delta review (Neon N2: D15): a caller other than the command line is held to its choices as well.
        with self.assertRaisesRegex(H.GateError, "^--config is one of mono, il2cpp-release, unity7-coreclr$"):
            self.local(config="il2cpp-master")
        self.assertEqual(self.steps, [])
        with self.assertRaisesRegex(H.GateError, "'7000.0.0/../x' is not a Unity version"):
            self.local(editor="7000.0.0/../x")
        self.local(report_code=1)
        self.assertEqual(self.code, 1)
        self.local()
        self.assertEqual(self.code, 0)

    def test_local_builds_again_unless_a_clean_build_of_the_commit_vouches_for_the_players(self):
        root = os.path.join(self.tmp, "Local", "7000.0.0a23", "Builds", "unity7-coreclr")
        stamp = os.path.join(root, H.LOCAL_STAMP)
        self.local()
        # (M21, N5) a stamp of another configuration, or one that is not a record, vouches for nothing.
        for text in (json.dumps(dict(read(stamp), config="il2cpp-release")), "[1]"):
            with open(stamp, "w") as fh:
                fh.write(text)
            self.assertEqual([x[0] for x in self.local()], ["setup", "build", "run", "report"])
        # (B1) a build that fails halfway takes the stamp and the old players with it: the next run builds again.
        with open(os.path.join(root, "stale-player"), "w") as fh:
            fh.write("x")
        with self.assertRaisesRegex(H.GateError, "the build of unity7-coreclr \\(H2HCfe\\) failed"):
            self.local(changes=True, build_error="the build of unity7-coreclr (H2HCfe) failed")
        self.assertFalse(os.path.exists(stamp))
        self.assertFalse(os.path.exists(os.path.join(root, "stale-player")))
        self.assertEqual([x[0] for x in self.local()], ["setup", "build", "run", "report"])

    def test_local_raises_the_runs_own_error_and_reports_what_got_far_enough(self):
        # #218 review (Neon B4): a run refused before it wrote its environment gets no report; one that failed later
        # (its probes) gets its tables; either way the run's error is the one raised, even when the report fails too.
        with self.assertRaisesRegex(H.GateError, "^the nope player holds CSharpFunctionalExtensions$"):
            self.local(run_error="the nope player holds CSharpFunctionalExtensions")
        self.assertEqual([x[0] for x in self.steps if x[0] in ("run", "report")], ["run"])
        with self.assertRaisesRegex(H.GateError, "^the probe of the unity7-coreclr players failed: x$"):
            self.local(run_env=True, run_error="the probe of the unity7-coreclr players failed: x")
        self.assertEqual([x[0] for x in self.steps if x[0] in ("run", "report")], ["run", "report"])
        with self.assertRaisesRegex(H.GateError, "^the verify player crashed$"):
            self.local(run_env=True, run_error="the verify player crashed", report_error="mode verify did not finish")

    def test_the_players_are_rebuilt_when_anything_they_are_built_from_changed(self):
        # #218 review (Neon B3, M16): the harness, players.py, the manifest and the props are inputs too.
        calls = []
        with mock.patch.object(H.R, "git", side_effect=lambda *a: calls.append(a) or ""):
            self.assertFalse(H.tree_changes())
        with mock.patch.object(H.R, "git", return_value=" M dotnet/benchmarks/Regression/Harness/MixedRunner.cs\n"):
            self.assertTrue(H.tree_changes())
        paths = calls[0][2:]
        self.assertEqual(calls[0][:2], ("status", "--porcelain"))
        for want in ("Packages/Unity-NOPE/Runtime", "dotnet/benchmarks/HeadToHead", "dotnet/benchmarks/Regression/Player",
                     "dotnet/benchmarks/Regression/Harness", "dotnet/benchmarks/Regression/tools/players.py",
                     "Packages/manifest.json", "dotnet/Directory.Build.props", "dotnet/Directory.Packages.props"):
            self.assertIn(want, [x.replace(os.sep, "/") for x in paths])

    def test_the_phase_2b_note_names_what_these_players_do_not_measure(self):
        # #218 review (Neon N2): CI's players keep the note as it was; a workstation's Unity 7 players on macOS arm64,
        # which load CFE's net8.0 asset, are not told they do not run on arm64 or have no ValueTask rows.
        linux = {"environment": {"target": "StandaloneLinux64", "runtime": {"arch": "X64"},
                                 "cfe": {"asset": H.PLAYER_CFE_ASSET}}}
        self.assertEqual(H.phase_2b_note(linux), H.PHASE_2B)
        run = PlayerRun(os.path.join(self.tmp, "run"))
        run.gc_off, run.probe = {}, "done"
        tables = H.analyse_player(run.write(), run.cfg)
        with mock.patch.object(H, "phase_2b_note", return_value="THE RUN'S OWN NOTE"):
            self.assertIn("\nTHE RUN'S OWN NOTE\n", H.player_markdown(tables) + "\n")
        mac = {"environment": {"target": "StandaloneOSX", "runtime": {"arch": "ARM64"}, "cfe": {"asset": "net8.0"}}}
        self.assertTrue(H.phase_2b_note(mac).endswith(" Nor do the players measure yet: IL2CPP's Master configuration "
                                                      "or code generation for size."))
        mac["environment"]["cfe"]["asset"] = H.PLAYER_CFE_ASSET
        self.assertTrue(H.phase_2b_note(mac).endswith("yet: IL2CPP's Master configuration or code generation for size "
                                                      "or CFE's ValueTask rows (its netstandard2.0 asset has none)."))

    def test_the_players_tables_carry_when_the_run_started_and_ended_and_the_load(self):
        run = PlayerRun(os.path.join(self.tmp, "run"))
        run.gc_off, run.probe = {}, "done"
        t = H.analyse_player(run.write(), run.cfg)
        self.assertEqual(t["problems"], [])
        self.assertFalse({"started", "finished", "load"} & set(t["environment"]))  # a run from before #86 phase 3b
        load = {"interval_s": 10, "samples": [[0, 1.5], [10, 2.25], [20, 3.0]]}
        run.env.update(started="2026-12-12T01:00:00Z", finished="2026-12-12T01:14:00Z", load=load)
        t = H.analyse_player(run.write(), run.cfg)
        self.assertEqual({k: t["environment"][k] for k in ("started", "finished", "load")},
                         {"started": "2026-12-12T01:00:00Z", "finished": "2026-12-12T01:14:00Z", "load": load})
        # #218 review (Neon N5): their shapes are checked when present.
        for key, bad, why in (("started", "yesterday", "'started' must be a UTC time"),
                              ("finished", 3, "'finished' must be a UTC time"),
                              ("load", {"interval_s": 10, "samples": 3}, "'load' must be"),
                              ("load", {"interval_s": 10, "samples": [[0, "high"]]}, "'load' must be"),
                              # #218 delta review (Neon N1): numbers, not text or true, none below 0 (the reader
                              # refuses NaN before).
                              ("load", {"samples": [[0, 1.5]]}, "'load' must be"),
                              ("load", {"interval_s": "10", "samples": [[0, 1.5]]}, "'load' must be"),
                              ("load", {"interval_s": True, "samples": [[0, 1.5]]}, "'load' must be"),
                              ("load", {"interval_s": 0, "samples": [[0, 1.5]]}, "'load' must be"),
                              ("load", {"interval_s": 10, "samples": [[True, 1.5]]}, "'load' must be"),
                              ("load", {"interval_s": 10, "samples": [[-10, 1.5]]}, "'load' must be"),
                              ("load", {"interval_s": 10, "samples": [[0, True]]}, "'load' must be"),
                              ("load", {"interval_s": 10, "samples": [[0, -0.5]]}, "'load' must be")):
            with self.subTest(key=key, bad=bad):
                run.env[key] = bad
                with self.assertRaisesRegex(H.GateError, why):
                    H.analyse_player(run.write(), run.cfg)
                run.env.update(started="2026-12-12T01:00:00Z", finished="2026-12-12T01:14:00Z", load=load)
        # A system without a load average records None, which the record keeps.
        run.env["load"] = {"interval_s": 10, "samples": [[0, None], [840, None]]}
        self.assertEqual(H.analyse_player(run.write(), run.cfg)["environment"]["load"], run.env["load"])
        run.env["load"] = load
        for bad in (7000, "7000.0.0a23/../x", "7000"):
            with self.assertRaisesRegex(H.GateError, "is not a Unity version"):
                H.unity_major(bad)

class WorkstationPublishTests(unittest.TestCase):
    """#86 phase 3b: a workstation's player runs (headtohead.py local) published as a series of their own."""

    SERIES = PlayerPublishTests.SERIES + "-workstation"

    def setUp(self):
        self.pub = PlayerPublishTests("test_a_player_series_is_published_next_to_coreclr_by_the_same_rules")
        self.pub.setUp()
        self.addCleanup(self.pub.doCleanups)

    NO_RECORD = ("no record of when the run started and ended and of the machine's load average meanwhile "
                 "(players-run records them from #86 phase 3b): a workstation run is published only with it")
    CHANGES = "the tree had uncommitted changes (or did not say): a workstation run measures a commit"

    def run_at(self, start, minutes=14, peak=2.0, changes=False, other_build=False, cpu="AMD EPYC 7763", env=None,
               edit=None):
        """The tables of a workstation run that started at start (UTC, "HH:MM" on 2026-12-12) and lasted minutes; env
        changes players-run's record after that, edit the tables."""
        h, m = map(int, start.split(":"))
        end = h * 60 + m + minutes

        def tweak(run):
            run.env.update(event="local", github={}, changes=changes, started="2026-12-12T{:02d}:{:02d}:00Z".format(h, m),
                           finished="2026-12-12T{:02d}:{:02d}:00Z".format(end // 60, end % 60),
                           load={"interval_s": 10, "samples": [[0, 1.5], [400, peak], [minutes * 60, 1.0]]})
            run.env["machine"].update(host="local", ci=False)
            if other_build:
                dll = next(iter(run.env["managed"]["cfe"]))
                run.env["managed"]["cfe"][dll] = "2" * 64
            run.env.update(env or {})
        return self.pub.player(start.replace(":", ""), cpu=cpu, tweak=tweak, edit=edit)

    def tamper(self, path, fn):
        """A copy of the tables at path changed by fn, as if edited after analyse_player wrote them."""
        t = read(path)
        fn(t)
        self.tampered = getattr(self, "tampered", 0) + 1
        out = os.path.join(self.pub.tmp, "tampered-{}.json".format(self.tampered))
        with open(out, "w", encoding="utf-8") as fh:
            json.dump(t, fh)
        return out

    def check_page(self):
        return quiet(H.page, argparse.Namespace(check=True), self.pub.data, self.pub.page)

    def publish(self, run1, run2, also=()):
        return self.pub.publish(run1, run2, also)

    def test_a_workstation_series_is_published_by_its_own_rules(self):
        disturbed, first, soon, again, later = (self.run_at("00:30", peak=5.0), self.run_at("01:00"),
                                                self.run_at("01:30"), self.run_at("02:20"), self.run_at("03:40"))
        self.assertEqual(H.series(read(first)), self.SERIES)
        self.assertEqual(read(disturbed)["problems"], ["the machine's 1-minute load average reached 5.00 while the "
                                                       "run lasted, above 4.0: a disturbed workstation run is not "
                                                       "published"])
        self.pub.coreclr()
        self.publish(first, again, [disturbed, soon, later])
        record = read(os.path.join(self.pub.data, self.SERIES + "-runs.json"))
        self.assertEqual(record["series"], self.SERIES)
        self.assertEqual([(r["run_id"], r["role"], r["event"], bool(r["problems"])) for r in record["runs"]],
                         [("20261212T003000Z", H.UNUSED, "local", True), ("20261212T010000Z", H.RUN1, "local", False),
                          ("20261212T013000Z", H.UNUSED, "local", False), ("20261212T022000Z", H.RUN2, "local", False),
                          ("20261212T034000Z", H.UNUSED, "local", False)])
        self.assertEqual({k: record["runs"][1][k] for k in ("started", "finished", "load_peak")},
                         {"started": "2026-12-12T01:00:00Z", "finished": "2026-12-12T01:14:00Z", "load_peak": 2.0})
        self.assertEqual(len({r["build_sha256"] for r in record["runs"]}), 1)
        text = read(self.pub.page, False)
        for want in ("## Unity 6000.0.85f2 IL2CPP (Release, OptimizeSpeed, stripping Minimal) player (il2cpp-release), "
                     "Linux x64, workstation\n",
                     "Unity 6000.0.85f2 IL2CPP, Linux x64, workstation: workstation run 20261212T003000Z (2026-12-12 "
                     "00:30:00 to 00:44:00 UTC, load average at most 5.00) (AMD EPYC 7763), not used (not publishable: "
                     "the machine's 1-minute load average reached 5.00",
                     "workstation run 20261212T010000Z (2026-12-12 01:00:00 to 01:14:00 UTC, load average at most "
                     "2.00) (AMD EPYC 7763), run 1, published on 2026-12-11",
                     "workstation run 20261212T022000Z (2026-12-12 02:20:00 to 02:34:00 UTC, load average at most "
                     "2.00) (AMD EPYC 7763), the reproduction",
                     H.WORKSTATION_RUNS.format(limit=4.0, gap=60),
                     "A workstation's series ran on one machine by hand, and its two runs measured one build an hour "
                     "or more apart",
                     "workstation run 20261212T010000Z; AMD EPYC 7763",
                     "A workstation series lists the runs its operator reported, in the order they started, and picks "
                     "its two runs by its own rule",
                     # #225 review (Neon N4): what #221 publishes and the page does not have yet is pending.
                     "Pending (#221): the timed players on the workstation, Unity 7 (7000.0.0a23, an alpha; CoreCLR and "
                     "IL2CPP) and Unity 6 (6000.0.85f2; Mono), and Unity 7's code sizes."):
            self.assertIn(want, text)
        self.assertNotIn("Unity 7's CoreCLR player cannot turn automatic collection off", text)
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), self.pub.data, self.pub.page), 0)

    def test_a_unity_7_coreclr_series_is_labelled_an_alpha_without_its_gc_off_column(self):
        def unity7(t):
            t["config"] = "unity7-coreclr"
            t["environment"]["runtime"].update(unity_version="7000.0.0a23", scripting_backend="CoreCLR",
                                               il2cpp_compiler_configuration=None, il2cpp_code_generation=None,
                                               managed_stripping="Disabled")
            t["environment"]["cfe"]["asset"] = "net8.0"
            # As Unity 7's CoreCLR player writes its GC-off rows: the mode never applied, so no calibration read true
            # (#219 review, N2).
            for role, gc in t["gc_off"].items():
                gc["calibrated"] = False
                gc["mode_applied"] = False
                for c in gc["calibration"]:
                    c["b_op"] = None
            for f in t["families"]:
                for r in f["rows"]:
                    for m in (r.get("gc_off") or {}).values():
                        m.update(mode=False, b_op=None)
        first, again = self.run_at("01:00"), self.run_at("02:20")
        for path in (first, again):
            t = read(path)
            unity7(t)
            with open(path, "w", encoding="utf-8") as fh:
                json.dump(t, fh)
        self.pub.coreclr()
        self.publish(first, again)
        series = "player-7000.0.0a23-unity7-coreclr-standalonelinux64-workstation"
        self.assertTrue(os.path.exists(os.path.join(self.pub.data, series + "-runs.json")))
        text = read(self.pub.page, False)
        for want in ("## Unity 7000.0.0a23 (alpha) CoreCLR player (unity7-coreclr), Linux x64, workstation\n",
                     "; Unity players: Unity 7000.0.0a23 (alpha) CoreCLR player, Linux x64, workstation. ",
                     "Unity 7's CoreCLR player cannot turn automatic collection off (setting `GarbageCollector.GCMode` "
                     "throws), so its \"Heap B/op, GC off\" column is withheld.",
                     "in the Unity players its net8.0 asset",
                     "- nope: **not measured** (setting `GarbageCollector.GCMode` failed in every measurement).",
                     "| not measured (the GC mode did not apply) |"):
            self.assertIn(want, text)
        # The job summary names the alpha as the page does (N4).
        self.assertTrue(H.player_markdown(read(first)).startswith(
            "## Unity 7000.0.0a23 (alpha) CoreCLR player (unity7-coreclr)\n"))
        # No player loads the netstandard2.0 asset, and Unity 7's CoreCLR player is measured: the scope says what
        # #221 has yet to publish, and no more.
        self.assertIn("Pending (#221): the timed players on the workstation, Unity 7 (7000.0.0a23, an alpha; IL2CPP) "
                      "and Unity 6 (6000.0.85f2; Mono and IL2CPP), and Unity 7's code sizes.", text)
        self.assertNotIn("is a later phase of #86", text)
        self.assertNotIn("CFE's ValueTask rows in the players", text)
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), self.pub.data, self.pub.page), 0)

    def test_a_workstation_pair_is_one_build_an_hour_apart_and_the_rule_picks_it(self):
        first, soon, again, later = self.run_at("01:00"), self.run_at("01:30"), self.run_at("02:20"), self.run_at("03:40")
        rebuilt = self.run_at("02:30", other_build=True)
        for run1, run2, also, why in (
                (first, soon, [again], "workstation run 20261212T013000Z started 16 min after run 20261212T010000Z "
                                       "ended: a workstation's reproduction starts at least 60 min after run 1 ended"),
                (first, rebuilt, [], "workstation runs 20261212T010000Z and 20261212T023000Z measured two builds"),
                (again, first, [], "run 1 must be the earlier run, started before run 2"),
                (first, first, [], "another run than the publication"),
                # The rule picks the pair, not the operator: the first run without problems and its first reproduction.
                (again, later, [first, soon], "of the runs the workstation made of the commit, the rule picks runs "
                                              "20261212T010000Z and 20261212T022000Z \\(the first run without problems, "
                                              "and the first later one of its build that started an hour or more after "
                                              "it ended\\), not runs 20261212T022000Z and 20261212T034000Z"),
                (first, again, [self.pub.player("12")], "--also: a run of {} is not a run of {}".format(
                    PlayerPublishTests.SERIES, self.SERIES)),
                (first, self.run_at("02:20", cpu="Apple M4 Max"), [], "different CPUs")):
            with self.subTest(why=why):
                with self.assertRaisesRegex(H.GateError, why):
                    self.publish(run1, run2, also)
                self.assertFalse(os.path.exists(self.pub.data))
        # A run listed with another event, or of another commit, is not one the workstation made of the commit.
        record = H.runs_record(read(first), read(again), [read(soon)])
        record["runs"][1]["event"] = "workflow_dispatch"
        with self.assertRaisesRegex(H.GateError, "run 20261212T013000Z \\(workflow_dispatch, commit aaaaaaaaaaaa\\) is "
                                                 "not a run the workstation made of the published commit"):
            H.check_selection(read(first), read(again), record)
        record = H.runs_record(read(first), read(again), [read(soon)])
        record["runs"][1]["commit"] = "b" * 40
        with self.assertRaisesRegex(H.GateError, "run 20261212T013000Z \\(local, commit bbbbbbbbbbbb\\) is not a run the "
                                                 "workstation made of the published commit"):
            H.check_selection(read(first), read(again), record)
        # A committed list whose run 1 does not say when it ended pairs nothing (page --check reads the lists).
        r1, r2 = H.run_record(read(first), H.RUN1), H.run_record(read(again), H.RUN2)
        self.assertIsNone(H.workstation_pair_problem(r1, r2))
        self.assertEqual(H.workstation_pair_problem(dict(r1, finished=None), r2),
                         "workstation runs 20261212T010000Z and 20261212T022000Z do not both say when they ran (run 1's "
                         "end, run 2's start)")
        self.assertIsNone(H.pick_pair([dict(r1, finished=None), r2], True))
        # The rule's run 2 is of run 1's CPU model: a run of another, however it fits otherwise, is passed over.
        other_cpu = H.run_record(read(self.run_at("02:20", cpu="Apple M4 Max")), H.UNUSED)
        r3 = H.run_record(read(later), H.UNUSED)
        self.assertEqual([r["run_id"] for r in H.pick_pair([r1, other_cpu, r3], True)],
                         ["20261212T010000Z", "20261212T034000Z"])
        # Tables that lost their start, but not as analyse_player wrote them (it lists that as a problem): refused all
        # the same, before anything reads the missing time.
        broken = read(first)
        del broken["environment"]["started"]
        with self.assertRaisesRegex(H.GateError, "a workstation run without the time it started is not published"):
            H.check_publishable(broken, read(again), CFG)

    def test_a_workstation_run_measures_a_clean_tree_on_a_quiet_machine_and_says_when(self):
        self.assertEqual(read(self.run_at("01:00", changes=True))["problems"],
                         ["the tree had uncommitted changes (or did not say): a workstation run measures a commit"])
        self.assertEqual(read(self.run_at("01:00", peak=4.0))["problems"], [])  # at the limit: quiet enough

        def no_load(run):
            run.env.update(event="local", github={}, changes=False)
        t = read(self.pub.player("1", tweak=no_load))
        self.assertEqual(t["problems"], ["no record of when the run started and ended and of the machine's load "
                                         "average meanwhile (players-run records them from #86 phase 3b): a "
                                         "workstation run is published only with it"])
        self.assertIsNone(H.run_id(t))
        # A CI run is judged by CI's rules: none of these apply to it.
        self.assertEqual(read(self.pub.player("1", tweak=lambda run: run.env.update(changes=True)))["problems"], [])

    def test_publish_and_page_check_apply_a_workstation_runs_rules_to_its_tables_again(self):
        # #219 review, B1: tables whose problems are [] all the same (edited, or written before analyse_player listed
        # these) are refused by publish, and by page --check once committed.
        first, again = self.run_at("01:00"), self.run_at("02:20")

        def env(**kw):
            return lambda t: t["environment"].update(kw)

        def drop(key):
            return lambda t: t["environment"].pop(key)
        cases = ((env(changes=True), self.CHANGES), (drop("changes"), self.CHANGES),
                 (env(load={"interval_s": 10, "samples": [[0, 25.0], [840, 1.0]]}),
                  "the machine's 1-minute load average reached 25.00 while the run lasted, above 4.0"),
                 (drop("load"), self.NO_RECORD), (env(finished=None), self.NO_RECORD),
                 (env(started="0000"), self.NO_RECORD),
                 (env(finished="2026-12-12T00:59:00Z"), "the run ended (2026-12-12T00:59:00Z) before it started "
                                                         "(2026-12-12T"))
        self.pub.coreclr()
        for fn, why in cases:
            with self.subTest(why=why):
                with self.assertRaisesRegex(H.GateError, re.escape(why)):
                    self.publish(self.tamper(first, fn), again)
                with self.assertRaisesRegex(H.GateError, re.escape(why)):
                    self.publish(first, self.tamper(again, fn))
        self.publish(first, again)
        run1 = os.path.join(self.pub.data, self.SERIES + "-run1.json")
        clean = read(run1)
        for fn, why in cases:
            with self.subTest(why="page --check: " + why):
                t = copy.deepcopy(clean)
                fn(t)
                with open(run1, "w", encoding="utf-8") as fh:
                    json.dump(t, fh)
                with self.assertRaisesRegex(H.GateError, re.escape(why)):
                    self.check_page()
        with open(run1, "w", encoding="utf-8") as fh:
            json.dump(clean, fh)
        self.assertEqual(self.check_page(), 0)

    def test_a_workstation_runs_times_are_read_as_times(self):
        # #219 review, B2: a run that ended before it started cannot open the hour before run 2 early.
        back = self.run_at("02:00", env={"finished": "2026-12-12T01:00:00Z"})
        self.assertEqual(read(back)["problems"], ["the run ended (2026-12-12T01:00:00Z) before it started "
                                                  "(2026-12-12T02:00:00Z): a workstation run is published only with "
                                                  "the times it ran"])
        soon = self.run_at("02:01")
        self.pub.coreclr()
        with self.assertRaisesRegex(H.GateError, "a run with problems is not published: the run ended"):
            self.publish(back, soon)
        # A date that does not exist is no record of the time, not a crash.
        self.assertIsNone(H.utc_stamp("2026-99-99T99:99:99Z"))
        self.assertIsNone(H.utc_stamp("2026-12-12 01:00:00"))
        self.assertIsNone(H.utc_stamp("2026-1-2T1:0:0Z"))  # which strptime reads, but players-run never writes
        self.assertEqual(H.utc_stamp("2026-12-12T01:00:00Z") - H.utc_stamp("2026-12-11T23:00:00Z"), 7200)
        self.assertEqual(read(self.run_at("01:00", env={"finished": "2026-99-99T99:99:99Z"}))["problems"],
                         [self.NO_RECORD])
        r1, r2 = (H.run_record(read(self.run_at(t)), role) for t, role in (("01:00", H.RUN1), ("02:20", H.RUN2)))
        for a, b in ((r1, dict(r2, started="2026-99-99T99:99:99Z")), (dict(r1, finished="2026-13-01T00:00:00Z"), r2)):
            self.assertEqual(H.workstation_pair_problem(a, b), "workstation runs 20261212T010000Z and 20261212T022000Z "
                                                               "do not both say when they ran (run 1's end, run 2's "
                                                               "start)")

    def test_a_workstation_run_whose_probes_failed_is_listed_with_the_reason(self):
        # #219 review, B3: players-report fails such a run but writes its tables, with no problems.
        def failed(t):
            t["probes"] = {"state": "failed", "error": "the probe scene timed out", "rows": []}
        early, first, again, late = (self.run_at("00:30", edit=failed), self.run_at("01:00"), self.run_at("02:20"),
                                     self.run_at("03:40", edit=failed))
        self.assertEqual(read(early)["problems"], [])
        self.pub.coreclr()
        with self.assertRaisesRegex(H.GateError, "a player run whose thread-affinity probes ended failed is not "
                                                 "published"):
            self.publish(early, again, [first])
        self.publish(first, again, [early, late])
        record = read(os.path.join(self.pub.data, self.SERIES + "-runs.json"))
        why = "a player run whose thread-affinity probes ended failed is not published (#86 phase 2b)"
        self.assertEqual([(r["run_id"], r["role"], r["problems"], "comparisons" in r) for r in record["runs"]],
                         [("20261212T003000Z", H.UNUSED, [why], False), ("20261212T010000Z", H.RUN1, [], False),
                          ("20261212T022000Z", H.RUN2, [], False), ("20261212T034000Z", H.UNUSED, [why], False)])
        text = read(self.pub.page, False)
        self.assertIn("load average at most 2.00) (AMD EPYC 7763), not used (not publishable: " + why + ")", text)
        self.assertEqual(self.check_page(), 0)

    def test_a_workstation_run_that_did_not_end_is_listed_without_its_times(self):
        # #219 review, B4: players-run saves the start and the load before the end; a run that died has no end. Its
        # list entry says nothing of when it ran, and a load that is not a list of pairs reads as none.
        died = self.run_at("00:30", env={"finished": None})
        self.assertEqual(read(died)["problems"], [self.NO_RECORD])
        broken = self.tamper(self.run_at("03:40", env={"finished": None}),
                             lambda t: t["environment"].update(load={"interval_s": 10, "samples": [[0], "x"]}))
        first, again = self.run_at("01:00"), self.run_at("02:20")
        self.pub.coreclr()
        self.publish(first, again, [died, broken])
        record = read(os.path.join(self.pub.data, self.SERIES + "-runs.json"))
        self.assertEqual([(r["run_id"], r["finished"], r["load_peak"]) for r in record["runs"]],
                         [("20261212T003000Z", None, 2.0), ("20261212T010000Z", "2026-12-12T01:14:00Z", 2.0),
                          ("20261212T022000Z", "2026-12-12T02:34:00Z", 2.0), ("20261212T034000Z", None, None)])
        text = read(self.pub.page, False)
        for rid in ("20261212T003000Z", "20261212T034000Z"):
            self.assertIn("workstation run {} (AMD EPYC 7763), not used (not publishable: no record of when".format(
                rid), text)
        # A run over midnight (UTC) names both dates.
        r = dict(record["runs"][1], started="2026-12-12T23:55:00Z", finished="2026-12-13T00:09:00Z")
        self.assertIn("workstation run 20261212T010000Z (2026-12-12 23:55:00 to 2026-12-13 00:09:00 UTC, load average "
                      "at most 2.00)", H.run_list(None, {"runs": [r]}))

    def test_publish_writes_nothing_until_the_page_is_made(self):
        # #219 review, B4: publish wrote the runs and their list, then failed making the page.
        first, again = self.run_at("01:00"), self.run_at("02:20")
        self.pub.coreclr()
        before = {n: read(os.path.join(self.pub.data, n), False) for n in os.listdir(self.pub.data)}
        with mock.patch.object(H, "page_text", side_effect=H.GateError("the page cannot be made")):
            with self.assertRaisesRegex(H.GateError, "the page cannot be made"):
                self.publish(first, again)
        self.assertEqual({n: read(os.path.join(self.pub.data, n), False) for n in os.listdir(self.pub.data)}, before)
        self.assertFalse(os.path.exists(self.pub.page))
        self.publish(first, again)
        self.assertEqual(sorted(os.listdir(self.pub.data)),
                         sorted(list(before) + [self.SERIES + "-run1.json", self.SERIES + "-run2.json",
                                                self.SERIES + "-runs.json", H.SAMPLES_CSV]))

    def test_publish_makes_the_page_page_check_makes_whatever_the_order(self):
        # #219 review, B4: publish makes the page from the runs in memory, in the order page --check reads them back:
        # here a series that sorts before one already published.
        self.pub.coreclr()
        self.publish(self.run_at("01:00"), self.run_at("02:20"))
        self.publish(self.pub.player("11"), self.pub.player("13"))
        self.assertEqual(self.check_page(), 0)

    def test_page_check_compares_the_list_of_runs_with_the_two_runs_tables(self):
        # #219 review, N1: the header quotes the list, so the list says of runs 1 and 2 what their tables say.
        first, again, later = self.run_at("01:00"), self.run_at("02:20"), self.run_at("03:40")
        self.pub.coreclr()
        self.publish(first, again, [later])
        path = os.path.join(self.pub.data, self.SERIES + "-runs.json")
        clean = read(path)
        for k, key, value, why in (
                (0, "load_peak", 99.99, "says of run 20261212T010000Z other than its tables: load_peak 99.99 (tables: "
                                        "2.0)"),
                (1, "cpu", "Apple M4 Max", "says of run 20261212T022000Z other than its tables: cpu \"Apple M4 Max\" "
                                           "(tables: \"AMD EPYC 7763\")"),
                (0, "date", "2026-01-01", "date \"2026-01-01\" (tables: \"2026-12-11\")"),
                # A key the tables do not give at all (#219 round-2 review, R219-11).
                (1, "note", "added by hand", "says of run 20261212T022000Z other than its tables: note \"added by "
                                             "hand\" (tables: null)")):
            with self.subTest(key=key):
                record = copy.deepcopy(clean)
                record["runs"][k][key] = value
                with open(path, "w", encoding="utf-8") as fh:
                    json.dump(record, fh)
                with self.assertRaisesRegex(H.GateError, re.escape(why)):
                    self.check_page()
        # A CoreCLR list as well.
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(clean, fh)
        coreclr = os.path.join(self.pub.data, "coreclr-net9.0-runs.json")
        record = read(coreclr)
        record["runs"][0]["attempt"] = 7
        with open(coreclr, "w", encoding="utf-8") as fh:
            json.dump(record, fh)
        with self.assertRaisesRegex(H.GateError, "the list of runs of net9.0 says of run 1 other than its tables: "
                                                 "attempt 7 \\(tables: "):
            self.check_page()

    def test_the_workstation_rules_at_their_limits(self):
        # #219 review, N2.
        r1 = H.run_record(read(self.run_at("01:00")), H.RUN1)  # ends 01:14
        r2 = H.run_record(read(self.run_at("02:14")), H.RUN2)
        self.assertIsNone(H.workstation_pair_problem(r1, r2))  # 60:00 after run 1 ended
        for started, minutes in (("2026-12-12T02:13:59Z", 59), ("2026-12-12T01:44:00Z", 30),
                                 ("2026-12-12T02:05:00Z", 51)):  # the last: 65 min after run 1 started
            self.assertEqual(H.workstation_pair_problem(r1, dict(r2, started=started)),
                             "workstation run 20261212T021400Z started {} min after run 20261212T010000Z ended: a "
                             "workstation's reproduction starts at least 60 min after run 1 ended".format(minutes))
        # Two builds nobody digested are not one build.
        self.assertIn("measured two builds", H.workstation_pair_problem(dict(r1, build_sha256=None),
                                                                        dict(r2, build_sha256=None)))
        no_start = {k: v for k, v in r2.items() if k != "started"}
        for a, b in ((r1, no_start), (dict(r1, finished=None), r2)):
            self.assertIn("do not both say when they ran", H.workstation_pair_problem(a, b))
        good = read(self.run_at("01:00"))["environment"]
        self.assertEqual(H.workstation_problems(good), [])
        for change, want in (
                ({"changes": None}, [self.CHANGES]),
                ({"load": {"interval_s": 10, "samples": [[0, 4.0]]}}, []),
                ({"load": {"interval_s": 10, "samples": [[0, 1.0], [10, 4.01]]}},
                 ["the machine's 1-minute load average reached 4.01 while the run lasted, above 4.0: a disturbed "
                  "workstation run is not published"]),
                ({"load": {"interval_s": 10, "samples": []}}, [self.NO_RECORD]),
                ({"load": {"interval_s": 10, "samples": [[0, True]]}}, [self.NO_RECORD]),  # N3
                ({"load": {"interval_s": 10, "samples": [[0, float("nan")]]}}, [self.NO_RECORD]),
                ({"load": {"interval_s": 10, "samples": [[0, None]]}}, [self.NO_RECORD]),
                ({"load": {"interval_s": 10, "samples": [[0]]}}, [self.NO_RECORD]),
                ({"load": {"interval_s": 10, "samples": [[0, 1.0, 9.0]]}}, [self.NO_RECORD]),
                ({"finished": None}, [self.NO_RECORD]), ({"started": None}, [self.NO_RECORD]),
                # A run that ended the second it started did not end before it started (#219 round-2 review, R219-06).
                ({"finished": good["started"]}, [])):
            with self.subTest(change=change):
                self.assertEqual(H.workstation_problems(dict(good, **change)), want)
        self.assertEqual(H.workstation_problems({k: v for k, v in good.items() if k != "changes"}), [self.CHANGES])

    def test_a_series_name_does_not_stand_in_for_its_target_or_kind_of_run(self):
        # #219 review, N5: a CI run whose target ends in "-workstation" names the series of a workstation's runs.
        ci = read(self.pub.player("11", edit=lambda t: t["environment"].update(target="StandaloneLinux64-workstation")))
        ws = read(self.run_at("01:00"))
        self.assertEqual(H.series(ci), H.series(ws))
        with self.assertRaisesRegex(H.GateError, "the two runs differ in their build target "
                                                 "\\(StandaloneLinux64-workstation and StandaloneLinux64\\)"):
            H.same_experiment(ci, ws)
        # The name joins the two, so the target is the first difference; the list of an --also run names both.
        self.assertEqual(H.experiment_differences(ci, ws)[-2:],
                         [("build target", "StandaloneLinux64-workstation", "StandaloneLinux64"),
                          ("kind of run", "CI", "workstation")])

    def test_the_page_says_what_221_has_not_published_yet(self):
        def players(*runs):
            return {i: ({"runtime": "player", "config": config,
                         "environment": {"event": event, "runtime": {"unity_version": version}}}, None)
                    for i, (version, config, event) in enumerate(runs)}
        everything = ("Pending (#221): the timed players on a macOS arm64 workstation, Unity 7 (7000.0.0a23, an alpha; "
                      "CoreCLR and IL2CPP) and Unity 6 (6000.0.85f2; Mono and IL2CPP), and Unity 7's code sizes.")
        self.assertEqual(H.workstation_pending(), everything)
        # CI's players are not the workstation's.
        self.assertEqual(H.workstation_pending(players(("6000.0.85f2", "mono", "workflow_dispatch"),
                                                       ("6000.0.85f2", "il2cpp-release", "workflow_dispatch"))),
                         everything)
        # One IL2CPP configuration is Unity 7's, the other Unity 6's.
        self.assertEqual(H.workstation_pending(players(("7000.0.0a23", "il2cpp-release", "local"),
                                                       ("6000.0.85f2", "mono", "local"))),
                         "Pending (#221): the timed players on the workstation, Unity 7 (7000.0.0a23, an alpha; CoreCLR) "
                         "and Unity 6 (6000.0.85f2; IL2CPP), and Unity 7's code sizes.")
        self.assertEqual(H.workstation_pending(players(("7000.0.0a23", "il2cpp-release", "local"),
                                                       ("7000.0.0a23", "unity7-coreclr", "local"))),
                         "Pending (#221): the timed players on the workstation, Unity 6 (6000.0.85f2; Mono and IL2CPP), "
                         "and Unity 7's code sizes.")
        every = players(("7000.0.0a23", "il2cpp-release", "local"), ("7000.0.0a23", "unity7-coreclr", "local"),
                        ("6000.0.85f2", "il2cpp-release", "local"), ("6000.0.85f2", "mono", "local"))
        self.assertEqual(H.workstation_pending(every), "Pending (#221): Unity 7's code sizes.")

        # Size series (#86 phase 3b-3): (run 1, run 2, the list of runs), CI's first.
        def sizes(*runs):
            return [({"kind": H.SIZE_TABLES_KIND, "environment": {"event": event, "unity_version": version}}, None, None)
                    for version, event in runs]
        ci = ("6000.0.85f2", "workflow_dispatch")
        self.assertEqual(H.workstation_pending(None, sizes(ci)), everything)
        # Unity 6's sizes on the workstation are not Unity 7's, but they are the workstation's.
        self.assertEqual(H.workstation_pending({}, sizes(ci, ("6000.0.85f2", "local"))),
                         "Pending (#221): the timed players on the workstation, Unity 7 (7000.0.0a23, an alpha; CoreCLR "
                         "and IL2CPP) and Unity 6 (6000.0.85f2; Mono and IL2CPP), and Unity 7's code sizes.")
        self.assertEqual(H.workstation_pending({}, sizes(ci, ("7000.0.0a23", "local"))),
                         "Pending (#221): the timed players on the workstation, Unity 7 (7000.0.0a23, an alpha; CoreCLR "
                         "and IL2CPP) and Unity 6 (6000.0.85f2; Mono and IL2CPP).")
        # Nothing is pending once the page has all of it: the scope says nothing of #221.
        self.assertIsNone(H.workstation_pending(every, sizes(ci, ("7000.0.0a23", "local"))))

    def test_the_page_names_unity_7_an_alpha(self):
        self.assertEqual([H.unity_label(v) for v in ("7000.0.0a23", "6000.0.85f2", "6000.3.0b4")],
                         ["Unity 7000.0.0a23 (alpha)", "Unity 6000.0.85f2", "Unity 6000.3.0b4 (beta)"])


class ReproduceTests(unittest.TestCase):
    """#86: the whole table on a developer machine in one command, each series compared with the page's run 1."""

    PLAYER_SERIES = {"mono": "player-6000.0.85f2-mono-standalonelinux64",
                     "il2cpp-release": "player-6000.0.85f2-il2cpp-release-standalonelinux64"}

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-reproduce-")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.unity = os.path.join(self.tmp, "U", "6000.0.85f2", "Unity.app", "Contents", "MacOS", "Unity")
        os.makedirs(os.path.dirname(self.unity), exist_ok=True)
        with open(self.unity, "w", encoding="utf-8") as fh:
            fh.write("#!/bin/sh\n")
        os.chmod(self.unity, 0o755)

    @staticmethod
    def page_run(name):
        return read(os.path.join(H.DATA, "{}-run1.json".format(name)))

    @staticmethod
    def write(path, data):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(data, fh)

    @staticmethod
    def drop_isolated(tables):
        t = copy.deepcopy(tables)
        t["warnings"] = ["isolated mode failed (timeout): the tables have mixed mode only"]
        t["environment"]["isolated_order"] = None
        for f in t["families"]:
            for r in f["rows"]:
                r["isolated"] = None
                if r.get("vs_hand"):
                    r["vs_hand"]["isolated"] = None
            for c in f["comparisons"]:
                c["isolated"] = None
        return t

    def reproduce(self, frameworks=tuple(H.FRAMEWORKS), unity="DEFAULT", unity_version=None, editor="6000.0.85f2",
                  passes=3, quick=False, report_code=None, argv=None, platform="darwin", display=":99", has_size=True,
                  coreclr_tweak=None, player_tweak=None, sizes_data=None, dirty_git=False):
        self.steps, report_code = [], report_code or {}
        if unity == "DEFAULT":
            unity = self.unity

        def run(a):
            self.steps.append(("run", a.framework, a.out, a.passes, a.quick))
            os.makedirs(a.out)
            return 0

        def report(a):
            framework = os.path.basename(os.path.dirname(a.run))[len("coreclr-"):]
            self.steps.append(("report", framework, a.tables))
            data = self.page_run("coreclr-" + framework)
            if coreclr_tweak:
                data = coreclr_tweak(framework, data)
            self.write(a.tables, data)
            with open(a.markdown, "w", encoding="utf-8") as fh:
                fh.write("tables\n")
            return report_code.get(framework, 0)

        def local(a):
            self.steps.append(("local", a.config, a.out, a.unity, a.passes))
            data = self.page_run(self.PLAYER_SERIES[a.config])
            if player_tweak:
                data = player_tweak(a.config, data)
            self.write(os.path.join(a.out, "6000.0.85f2-" + a.config, "20261213T000000Z",
                                    "tables-player-{}.json".format(a.config)), data)
            return report_code.get(a.config, 0)

        def sizes_local(a):
            self.steps.append(("sizes", a.out, a.unity))
            data = {} if sizes_data is None else sizes_data
            self.write(os.path.join(a.out, "sizes-6000.0.85f2", "20261213T000000Z", "tables-sizes.json"), data)
            return report_code.get("sizes", 0)

        def which(name):
            if name == "size":
                return "/usr/bin/size" if has_size else None
            return "/usr/local/bin/" + name

        env_patch = {"DISPLAY": display} if display is not None else {}
        with mock.patch.object(H.sys, "platform", platform), \
                mock.patch.dict(H.os.environ, env_patch, clear=display is None), \
                mock.patch.object(H.shutil, "which", side_effect=which), \
                mock.patch.object(H, "check_dotnet", return_value=None), \
                mock.patch.object(H, "editor_version", return_value=editor), \
                mock.patch.object(H.R, "git", side_effect=lambda *a: "c" * 40 if a[0] == "rev-parse" else (
                    " M Packages/Unity-NOPE/Runtime/Core/Result/Result.cs" if dirty_git else "")), \
                mock.patch.object(H, "run", side_effect=run), mock.patch.object(H, "report", side_effect=report), \
                mock.patch.object(H, "local", side_effect=local), \
                mock.patch.object(H, "sizes_local", side_effect=sizes_local), \
                mock.patch.object(H.R, "run_process", side_effect=lambda cmd, log: self.steps.append(
                    ("restore", cmd[1:], log)) or 1.0), \
                mock.patch("sys.stdout", new_callable=io.StringIO), mock.patch("sys.stderr", new_callable=io.StringIO):
            if argv is not None:
                return H.main(argv)
            return H.reproduce(argparse.Namespace(frameworks=list(frameworks), unity=unity, unity_version=unity_version,
                                                  passes=passes, out=self.tmp, quick=quick))

    def index(self):
        [path] = glob.glob(os.path.join(glob.escape(self.tmp), "reproduce", "*", H.REPRODUCE_INDEX))
        return read(path, as_json=False)

    def test_reproduce_runs_every_framework_then_each_player_of_the_editor_and_its_sizes(self):
        self.assertEqual(self.reproduce(), 0)
        self.assertEqual([s[:2] for s in self.steps],
                         [("run", "net8.0"), ("report", "net8.0"), ("run", "net9.0"), ("report", "net9.0"),
                          ("restore", self.steps[4][1]), ("local", "mono"), ("local", "il2cpp-release"),
                          ("sizes", self.steps[-1][1])])
        [root] = glob.glob(os.path.join(glob.escape(self.tmp), "reproduce", "*"))
        self.assertRegex(os.path.basename(root), r"^\d{8}T\d{6}Z$")
        self.assertEqual(self.steps[0][2:], (os.path.join(root, "coreclr-net8.0", "run"), 3, False))
        self.assertEqual(self.steps[1][2], os.path.join(root, "coreclr-net8.0", "tables-net8.0.json"))
        self.assertEqual(self.steps[4][1:], (["restore", H.variant_project("H2HCfe"), "--locked-mode", "--nologo", "-v",
                                              "q"], os.path.join(root, "restore.log")))
        self.assertEqual([s[2] for s in self.steps[5:7]] + [self.steps[7][1]], [root] * 3)
        self.assertEqual({s[3] for s in self.steps[5:7]} | {self.steps[7][2]}, {self.unity})
        text = self.index()
        self.assertIn("Commit cccccccccccc. Status: complete.", text)
        self.assertNotIn("Skipped (not requested):", text)
        for name, path in (("net8.0", "coreclr-net8.0/tables-net8.0.md"), ("net9.0", "coreclr-net9.0/tables-net9.0.md"),
                           (self.PLAYER_SERIES["mono"], "6000.0.85f2-mono/20261213T000000Z/tables-player-mono.md"),
                           (self.PLAYER_SERIES["il2cpp-release"],
                            "6000.0.85f2-il2cpp-release/20261213T000000Z/tables-player-il2cpp-release.md")):
            # The page's own run 1 as this machine's: every ratio it publishes reproduces.
            self.assertRegex(text, r"\n- {}: {}; ([1-9]\d*) of run 1's \1 published ratios reproduce \(published "
                                   r"again, on the same side of 1, within 10%\)".format(re.escape(name),
                                                                                        re.escape(path)))
        # Unity 6 players leave out CFE ValueTask rows: reproduce.md lists them explicitly.
        self.assertIn("not in the players: A.completed.valuetask.cfe.capturing", text)
        self.assertIn("\n- code size: sizes-6000.0.85f2/20261213T000000Z/tables-sizes.md; not compared: the page "
                      "publishes two size runs that built the same bytes (sizes-publish)\n", text)

    def test_a_report_with_problems_does_not_stop_the_rest_but_fails_the_command(self):
        self.assertEqual(self.reproduce(report_code={"net8.0": 1}), 1)
        self.assertEqual([s[0] for s in self.steps],
                         ["run", "report", "run", "report", "restore", "local", "local", "sizes"])
        shutil.rmtree(os.path.join(self.tmp, "reproduce"))
        self.assertEqual(self.reproduce(report_code={"il2cpp-release": 1}), 1)

    def test_reproduce_validates_all_prerequisites_up_front_before_running(self):
        # Intentional subsets print Status: partial, list skipped parts, and exit 0 when requested steps pass.
        self.assertEqual(self.reproduce(frameworks=["net9.0"], unity=None), 0)
        self.assertEqual([s[:2] for s in self.steps], [("run", "net9.0"), ("report", "net9.0")])
        text = self.index()
        self.assertIn("Status: partial (skipped: CoreCLR net8.0; Unity players and code size (--unity not given)).", text)
        self.assertIn("Skipped (not requested): CoreCLR net8.0; Unity players and code size (--unity not given).", text)
        self.assertNotIn("code size:", text)
        shutil.rmtree(os.path.join(self.tmp, "reproduce"))
        self.assertEqual(self.reproduce(frameworks=[]), 0)
        self.assertEqual([s[0] for s in self.steps], ["restore", "local", "local", "sizes"])
        self.assertIn("Status: partial (skipped: CoreCLR net8.0, net9.0).", self.index())
        shutil.rmtree(os.path.join(self.tmp, "reproduce"))
        # Linux with DISPLAY set works cleanly.
        self.assertEqual(self.reproduce(frameworks=[], platform="linux", display=":99"), 0)
        shutil.rmtree(os.path.join(self.tmp, "reproduce"))

        missing = os.path.join(self.tmp, "no-such-Unity")
        app_dir = os.path.join(self.tmp, "U", "6000.0.85f2", "Unity.app")
        plain_dir = os.path.join(self.tmp, "plain-dir")
        os.makedirs(plain_dir)
        for kwargs, error in (
            ({"passes": 0}, "--passes must be at least 1"),
            ({"frameworks": [], "passes": 0}, "--passes must be at least 1"),
            ({"frameworks": [], "unity": None}, "reproduce has nothing to run"),
            ({"frameworks": ["net9.0", "net9.0"], "unity": None}, "more than once: net9.0, net9.0"),
            ({"unity": None, "unity_version": "6000.0.85f2"}, "give --unity too"),
            ({"unity": missing}, "Unity Editor not found:"),
            ({"unity": missing, "unity_version": "6000.0.85f2"}, "Unity Editor not found:"),
            ({"unity": app_dir}, r"Unity Editor path is a directory, not an executable:.*Contents/MacOS/Unity"),
            ({"unity": plain_dir}, "Unity Editor path is a directory, not an executable:"),
            ({"editor": "7000.0.0a23", "unity_version": "6000.0.85f2"},
             "is Unity 7000.0.0a23, not --unity-version 6000.0.85f2"),
            ({"editor": None}, "is not inside a Unity.app bundle"),
            ({"editor": None, "unity_version": "notaversion"}, "'notaversion' is not a Unity version"),
            ({"editor": "2022.3.62f2"}, "Unity 2022.3.62f2 is older than Unity 6"),
            ({"editor": None, "unity_version": "2022.3.62f2"}, "Unity 2022.3.62f2 is older than Unity 6"),
            ({"platform": "win32"}, "reproduce --unity is not supported on Windows"),
            ({"platform": "linux", "display": None}, "reproduce --unity on Linux needs an X display"),
            ({"has_size": False}, "needs the 'size' tool on PATH"),
        ):
            with self.subTest(kwargs=kwargs):
                with self.assertRaisesRegex(H.GateError, error):
                    self.reproduce(**kwargs)
                self.assertEqual(self.steps, [])
                self.assertFalse(os.path.exists(os.path.join(self.tmp, "reproduce")))

        if os.name != "nt":
            non_exec = os.path.join(self.tmp, "not-exec")
            with open(non_exec, "w", encoding="utf-8") as fh:
                fh.write("x\n")
            os.chmod(non_exec, 0o644)
            with self.assertRaisesRegex(H.GateError, "Unity Editor is not an executable file:"):
                self.reproduce(unity=non_exec, editor=None, unity_version="6000.0.85f2")
            self.assertEqual(self.steps, [])
            self.assertFalse(os.path.exists(os.path.join(self.tmp, "reproduce")))

        # local() also rejects --passes < 1 before setup/build, and size_build turns OSError into GateError.
        with self.assertRaisesRegex(H.GateError, "--passes must be at least 1"):
            H.local(argparse.Namespace(unity=self.unity, unity_version="6000.0.85f2", config="mono", passes=0,
                                       out=self.tmp, rebuild=False, quick=False, clean=False))
        with mock.patch.object(H.shutil, "disk_usage", return_value=mock.Mock(free=H.LOCAL_DISK_FLOOR * 2)), \
                mock.patch.object(H.subprocess, "run", side_effect=FileNotFoundError("no such file")), \
                mock.patch("sys.stdout", new_callable=io.StringIO):
            with self.assertRaisesRegex(H.GateError, "cannot start Unity Editor"):
                H.size_build(missing, self.tmp, os.path.join(self.tmp, "out"), "base", "minimal")

        self.assertEqual(H.local_player_configs("6000.0.85f2"), ["mono", "il2cpp-release"])
        self.assertEqual(H.local_player_configs("7000.0.0a23"), ["il2cpp-release", "unity7-coreclr"])

    def test_check_dotnet_validates_cli_sdk_and_requested_runtimes(self):
        with mock.patch.object(H.shutil, "which", return_value=None):
            with self.assertRaisesRegex(H.GateError, "dotnet is not on PATH"):
                H.check_dotnet(["net9.0"])

        def proc(code=0, stdout="", stderr=""):
            return mock.Mock(returncode=code, stdout=stdout, stderr=stderr)

        with mock.patch.object(H.shutil, "which", return_value="/usr/local/bin/dotnet"):
            with mock.patch.object(H.subprocess, "run", return_value=proc(1, stderr="The command could not be loaded\n")):
                with self.assertRaisesRegex(H.GateError, "dotnet SDK required by dotnet/global.json is not available"):
                    H.check_dotnet(["net9.0"])
            # Empty frameworks checks SDK only and skips --list-runtimes.
            with mock.patch.object(H.subprocess, "run", return_value=proc(0, stdout="9.0.202\n")) as run_mock:
                H.check_dotnet([])
                self.assertEqual(run_mock.call_count, 1)
            # Only net9.0 runtime installed: net8.0 fails cleanly regardless of order.
            only9 = "Microsoft.AspNetCore.App 9.0.3 [/x]\nMicrosoft.NETCore.App 9.0.3 [/x]\n"
            with mock.patch.object(H.subprocess, "run", side_effect=[proc(0, "9.0.202\n"), proc(0, only9)]):
                with self.assertRaisesRegex(H.GateError, r"missing \.NET runtime\(s\) for net8\.0: found Microsoft\.NETCore\.App \(net9\.0\)"):
                    H.check_dotnet(["net9.0", "net8.0"])
            # Both runtimes installed: passes.
            both = "Microsoft.NETCore.App 8.0.34 [/x]\nMicrosoft.NETCore.App 9.0.23 [/x]\n"
            with mock.patch.object(H.subprocess, "run", side_effect=[proc(0, "9.0.202\n"), proc(0, both)]):
                H.check_dotnet(["net8.0", "net9.0"])
            # --list-runtimes subprocess error becomes GateError, never a traceback.
            with mock.patch.object(H.subprocess, "run", side_effect=[proc(0, "9.0.202\n"), OSError("boom")]):
                with self.assertRaisesRegex(H.GateError, "dotnet --list-runtimes failed: boom"):
                    H.check_dotnet(["net9.0"])

    def test_the_command_line(self):
        self.assertEqual(self.reproduce(argv=["reproduce", "--frameworks", "--out", self.tmp]), 1)
        self.assertEqual(self.steps, [])
        self.assertEqual(self.reproduce(argv=["reproduce", "--frameworks", "net8.0", "--out", self.tmp]), 0)
        self.assertEqual([s[:2] for s in self.steps], [("run", "net8.0"), ("report", "net8.0")])
        with mock.patch("sys.stderr", new_callable=io.StringIO), self.assertRaises(SystemExit):
            H.main(["reproduce", "--frameworks", "net7.0"])

    def test_a_run_is_compared_with_the_page_only_when_it_repeats_the_pages_experiment(self):
        page = self.page_run("coreclr-net9.0")
        n = len([v for v in H.reproduction(page, page).values() if v["status"] == H.REPRODUCED])
        self.assertGreater(n, 0)
        self.assertEqual(H.against_page(copy.deepcopy(page)),
                         "{0} of run 1's {0} published ratios reproduce (published again, on the same side of 1, "
                         "within 10%)".format(n))
        other_cpu = copy.deepcopy(page)
        other_cpu["environment"]["machine"]["cpu"] = "Apple M4"
        self.assertTrue(H.against_page(other_cpu).endswith(
            "; the page's run ran on {}, this one on Apple M4".format(page["environment"]["machine"]["cpu"])))
        # Moved ratio shows the non-reproduced breakdown.
        moved = copy.deepcopy(page)
        for f in moved["families"]:
            for r in f["rows"]:
                if r.get("vs_hand") and r["vs_hand"].get("mixed") and r["vs_hand"]["mixed"]["status"] == H.PUBLISHED:
                    r["vs_hand"]["mixed"]["ratio"] *= 1.5
                    break
            break
        self.assertIn("; not reproduced: 1 moved more than 10%", H.against_page(moved))
        # Dirty working tree on the page's commit is never compared as repeating the commit.
        dirty = copy.deepcopy(page)
        dirty["environment"]["changes"] = True
        self.assertEqual(H.against_page(dirty),
                         "not compared: the working tree had uncommitted changes (does not repeat the page's commit)")
        # Unmeasured / skipped rows (failed isolated mode): never claims full reproduction, lists skipped rows.
        no_iso = self.drop_isolated(page)
        out = H.against_page(no_iso)
        self.assertRegex(out, r"^partial: \d+ of \d+ measured ratios reproduce \(of run 1's {} published ratios, "
                              r"on the same side of 1, within 10%\); \d+ not measured \(isolated skipped: "
                              r".*P\.enum\.mixed\.nope\.capturing".format(n))
        other_commit = copy.deepcopy(page)
        other_commit["environment"]["head"] = "d" * 40
        self.assertRegex(H.against_page(other_commit), r"^not compared: the two runs measured different commits "
                                                       r"\([0-9a-f]{12} and dddddddddddd\)")
        other_patch = copy.deepcopy(page)
        other_patch["environment"]["runtime"]["description"] = ".NET 9.0.99"
        self.assertRegex(H.against_page(other_patch), r"^not compared: the two runs differ in their runtime \(\.NET "
                                                      r"9\.0\.\d+ and \.NET 9\.0\.99\)")
        # Refused run surfaces problems even when its series is not on the page (workstation player).
        problems = copy.deepcopy(page)
        problems["problems"] = ["the run used --quick settings"]
        self.assertEqual(H.against_page(problems),
                         "refused (1 problem): the run used --quick settings; not compared")
        ws_problems = copy.deepcopy(self.page_run(self.PLAYER_SERIES["mono"]))
        ws_problems["environment"]["event"] = H.WORKSTATION_EVENT
        ws_problems["problems"] = ["the tree had uncommitted changes", "load average reached 5.20"]
        self.assertEqual(H.against_page(ws_problems),
                         "refused (2 problems): the tree had uncommitted changes; load average reached 5.20; not compared")
        self.assertEqual(H.against_page(page, data_dir=self.tmp), "not compared: the page has no run of net9.0")

    def test_reproduce_exits_nonzero_on_unmeasured_rows_and_surfaces_dirty_and_refused_runs(self):
        # Failed isolated mode on the page's commit: partial status, lists skipped rows, exits 1.
        self.assertEqual(self.reproduce(
            frameworks=["net9.0"], unity=None,
            coreclr_tweak=lambda fw, d: self.drop_isolated(d)), 1)
        text = self.index()
        self.assertIn("Status: partial (skipped: CoreCLR net8.0; Unity players and code size (--unity not given); "
                      "unmeasured rows in net9.0).", text)
        self.assertIn("partial: 28 of 28 measured ratios reproduce (of run 1's 78 published ratios", text)
        self.assertIn("50 not measured (isolated skipped:", text)
        shutil.rmtree(os.path.join(self.tmp, "reproduce"))

        # Failed isolated mode on ANOTHER commit still flags partial + exits 1.
        def other_commit_no_iso(fw, d):
            t = self.drop_isolated(d)
            t["environment"]["head"] = "d" * 40
            return t

        self.assertEqual(self.reproduce(frameworks=["net9.0"], unity=None, coreclr_tweak=other_commit_no_iso), 1)
        text = self.index()
        self.assertIn("unmeasured rows in net9.0", text)
        self.assertIn("isolated mode skipped/failed (mixed mode only)", text)
        shutil.rmtree(os.path.join(self.tmp, "reproduce"))

        # Dirty CoreCLR tree + refused workstation player + refused sizes: all surfaced in reproduce.md, exit 1.
        def dirty_coreclr(fw, d):
            d["environment"]["changes"] = True
            return d

        def refused_ws_player(cfg, d):
            d["environment"]["event"] = H.WORKSTATION_EVENT
            if cfg == "mono":
                d["problems"] = ["the machine's 1-minute load average reached 6.10"]
            return d

        refused_sizes = {"problems": ["the tree had uncommitted changes"], "environment": {"changes": True}}
        self.assertEqual(self.reproduce(
            frameworks=["net9.0"], coreclr_tweak=dirty_coreclr, player_tweak=refused_ws_player,
            sizes_data=refused_sizes, report_code={"mono": 1, "sizes": 1}, dirty_git=True), 1)
        text = self.index()
        self.assertIn("Commit cccccccccccc, with uncommitted changes.", text)
        self.assertIn("not compared: the working tree had uncommitted changes (does not repeat the page's commit)", text)
        self.assertIn("refused (1 problem): the machine's 1-minute load average reached 6.10; not compared", text)
        self.assertIn("- code size: sizes-6000.0.85f2/20261213T000000Z/tables-sizes.md; "
                      "refused (1 problem): the tree had uncommitted changes; not compared", text)

    def test_skipped_rows_note_names_each_kind_of_missing_row_as_the_players_report_does(self):
        # left_out holds CFE's ValueTask rows, which no player builds ("Not in the players"); not_built holds the rows
        # these players were built without ("Not built by these players"). Each list keeps its own label.
        tables = {"runtime": "player", "environment": {"left_out": ["A.valuetask"], "not_built": ["B.awaitable"]}}
        self.assertEqual(H.skipped_rows_note(tables),
                         "not in the players: A.valuetask; not built by these players: B.awaitable")
        tables["environment"] = {"left_out": ["A.valuetask"]}
        self.assertEqual(H.skipped_rows_note(tables), "not in the players: A.valuetask")
        tables["environment"] = {"not_built": ["B.awaitable"]}
        self.assertEqual(H.skipped_rows_note(tables), "not built by these players: B.awaitable")


def leb(n):
    """n as unsigned LEB128."""
    out = bytearray()
    while True:
        byte, n = n & 0x7F, n >> 7
        out.append(byte | (0x80 if n else 0))
        if not n:
            return bytes(out)


def wasm_module(code=300, data=40, custom="name"):
    """A WebAssembly module of a type, a code, a data and a custom section, whose payloads hold code, data bytes."""
    name = leb(len(custom)) + custom.encode()
    sections = [(1, b"\x60" * 5), (10, b"\x0b" * code), (11, b"\x00" * data), (0, name + b"x" * 7)]
    return b"\0asm\x01\0\0\0" + b"".join(bytes([i]) + leb(len(p)) + p for i, p in sections)


def web_sizes(code=300):
    """players-run's web_sizes of two builds whose modules are wasm_module(code)'s."""
    sections = [["type", 5, 2], ["code", code, 1 + len(leb(code))], ["data", 40, 2], ["custom: name", 12, 2]]
    return {role: {"files": {"web.wasm": 8 + sum(a + b for _, a, b in sections), "web.framework.js": 1000,
                             "web.loader.js": 100, "web.data": 5000},
                   "sections": [list(x) for x in sections], "code": code, "data": 40} for role in H.ROLES}


def web_run(run, chrome="pinned", isolated=True, loop=2, launches=None, version="159.0.8154.59"):
    """Makes a PlayerRun the run of WebGL players (#214): its build target, the browser players-run records, and the
    probes it skips."""
    for role in H.ROLES:
        run.env["builds"][role]["target"] = H.WEB_TARGET
    run.probe, run.probe_error = "skipped", H.WEB_NO_PROBES
    run.env["web_sizes"] = web_sizes()
    n = len(H.ROLES) + len(list(H.mixed_plan(run.passes))) if launches is None else launches
    run.env["browser"] = {
        "browser": "Chrome/" + version, "puppeteer": "26.1.0", "chrome": chrome, "flags": ["--no-sandbox"],
        "headless": True, "cross_origin_isolated": isolated, "hardware_concurrency": 4,
        "user_agent": "Mozilla/5.0 (X11; Linux x86_64) HeadlessChrome/" + version,
        "webgl_renderer": "ANGLE (Google, Vulkan 1.3.0 (SwiftShader Device (Subzero)), SwiftShader driver)",
        "launches": [{"name": "l{}".format(k), "main_loop": H.WEB_TIMINGS[loop], "main_loop_value": 1,
                      "timer_resolution_us": 5, "seconds": 3.0} for k in range(n)]}
    return run


class WebPlayerTests(unittest.TestCase):
    """#214: the WebGL players' run, its tables and its series on the page."""

    def test_the_player_uncaps_the_browser_loop_from_its_first_frame(self):
        """Unity starts the page's main loop at the display's rate after OnLoad, which starts the frame-sliced work: a
        call made there is undone, as on the first CI run (49074070974: requestAnimationFrame, 7 minutes a launch)."""
        runtime = os.path.join(P.PLAYER_SRC, "Runtime")
        with open(os.path.join(runtime, "FrameSliced.cs"), encoding="utf-8") as fh:
            src = fh.read()
        start = src[src.index("internal static void Start("):src.index("private sealed class Host")]
        self.assertNotIn("UncappedFrames", start)
        drive = src[src.index("internal IEnumerator Drive("):]
        self.assertLess(drive.index("yield return null;"), drive.index("WebGLHost.UncappedFrames();"))
        self.assertLess(drive.index("WebGLHost.UncappedFrames();"), drive.index("work.MoveNext()"))
        # The page keeps the timing of the save, the end of the measured work, not the one at the exit.
        with open(os.path.join(runtime, "WebGLHost.jslib"), encoding="utf-8") as fh:
            jslib = fh.read()
        save = jslib[jslib.index("NopeWebSave: function"):jslib.index("NopeWebUncappedFrames__deps")]
        self.assertIn("timingMode: loop.timingMode", save)
        with open(H.WEB_PAGE_FILE, encoding="utf-8") as fh:
            page = fh.read()
        self.assertIn("save(path, text, mainLoop) {", page)
        self.assertIn("if (host.mainLoop === null) host.mainLoop = mainLoop || null;", page)

    SERIES = "player-6000.0.85f2-il2cpp-release-webgl"
    HEADING = ("## Unity 6000.0.85f2 IL2CPP (Release, OptimizeSpeed, stripping Minimal) player (il2cpp-release), WebGL "
               "in headless Chrome for Testing 159.0.8154.59\n")

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="h2h-web-")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.made = 0

    def analyse(self, **web):
        self.made += 1
        run = PlayerRun(os.path.join(self.tmp, "run{}".format(self.made)))
        run.gc_off = {}
        return H.analyse_player(web_run(run, **web).write(), run.cfg)

    def test_a_webgl_run_keeps_its_browser_and_skips_the_probes_only_there(self):
        t = self.analyse()
        self.assertEqual(t["problems"], [])
        self.assertEqual(H.series(t), self.SERIES)
        b = t["environment"]["browser"]
        self.assertEqual((b["name"], b["version"], b["headless"], b["main_loop"], b["timer_resolution_us"]),
                         ("Chrome for Testing", "159.0.8154.59", True, "setImmediate", 5))
        self.assertEqual(t["probes"]["state"], "skipped")
        self.assertEqual(H.player_unpublishable(t), [])
        self.assertIsNone(H.probe_unfinished(t))
        text = H.player_markdown(t)
        self.assertIn("Not measured: " + H.WEB_NO_PROBES + ".", text)
        self.assertIn("AMD EPYC 7763, 4 cores, Linux, GitHub-hosted ubuntu24; the page saw 4 logical processors and "
                      "software (SwiftShader) WebGL, clock resolution 5 µs; one headless Chrome for Testing "
                      "159.0.8154.59 per launch, the frames uncapped (setImmediate)", text)
        self.assertIn("These WebGL players do not probe: " + H.WEB_NO_PROBES, text)
        # A desktop run that skipped its probes is not published, and its report says why.
        run = PlayerRun(os.path.join(self.tmp, "desktop"))
        run.gc_off, run.probe, run.probe_error = {}, "skipped", H.WEB_NO_PROBES
        t = H.analyse_player(run.write(), run.cfg)
        self.assertIn("the probes were skipped, but only a WebGL player, which has no threads, skips them (#214)",
                      t["problems"])

    def test_a_webgl_run_in_another_browser_or_with_capped_frames_is_not_judged(self):
        for web, want in (({"chrome": "given"}, "not the Chrome for Testing that tools/web pins"),
                          ({"isolated": False}, "was not cross-origin isolated"),
                          ({"loop": 1}, "launches ran their frames by requestAnimationFrame, not uncapped"),
                          ({"launches": 3}, "the browser record lists 3 launches, but verify and 1 pass(es) of mixed "
                                            "mode are 10")):
            with self.subTest(web=web):
                self.assertTrue(any(want in p for p in self.analyse(**web)["problems"]), want)
        run = web_run(PlayerRun(os.path.join(self.tmp, "none")))
        run.gc_off = {}
        run.env["browser"] = None
        self.assertIn("a WebGL run without the record of the browser that ran it (players-run writes it, #214)",
                      H.analyse_player(run.write(), run.cfg)["problems"])

    def test_the_server_isolates_the_page_and_serves_the_launch_page(self):
        import urllib.request
        root = os.path.join(self.tmp, "builds")
        os.makedirs(os.path.join(root, "H2HNope", "web", "Build"))
        with open(os.path.join(root, "H2HNope", "web", "Build", "web.wasm"), "wb") as fh:
            fh.write(b"\0asm")
        with H.WebServer(root) as server:
            url = server.url("H2HNope/web", ["-regressionRole", "nope"])
            self.assertIn("player=H2HNope%2Fweb", url)
            self.assertIn("args=%5B%22-regressionRole%22%2C+%22nope%22%5D", url)
            with urllib.request.urlopen(url) as r:
                self.assertEqual(r.headers["Cross-Origin-Opener-Policy"], "same-origin")
                self.assertEqual(r.headers["Cross-Origin-Embedder-Policy"], "require-corp")
                self.assertEqual(r.headers["Cache-Control"], "no-store")
                with open(H.WEB_PAGE_FILE, "rb") as fh:
                    self.assertEqual(r.read(), fh.read())
            with urllib.request.urlopen(url.split(H.WEB_PAGE)[0] + "H2HNope/web/Build/web.wasm") as r:
                self.assertEqual((r.headers["Content-Type"], r.read()), ("application/wasm", b"\0asm"))

    def test_a_launch_keeps_the_players_file_and_refuses_what_a_desktop_launch_refuses(self):
        logs = os.path.join(self.tmp, "logs")
        os.makedirs(logs)
        server = mock.Mock()
        server.url.return_value = "http://127.0.0.1:1/nope-run.html"
        options = ["-regressionRole", "nope", "-regressionOut", "verify-nope.json"]

        def page(**got):
            def run(cmd, **kwargs):
                result = dict({"browser": "Chrome/159.0.8154.59", "chrome": "pinned", "crossOriginIsolated": True,
                               "mainLoop": {"timingMode": 2, "timingValue": 1}, "timerResolutionUs": 5, "code": 0,
                               "files": {"verify-nope.json": '{"reasons": ["P-13: not optimized"]}'},
                               "console": ["[log] hi"], "timedOut": False}, **got)
                with open(cmd[cmd.index("--out") + 1], "w") as fh:
                    json.dump(result, fh)
                return subprocess.CompletedProcess(cmd, 0)
            return run

        def launch(players=None, **got):
            players = players or H.WebPlayers(server, logs)
            out_file = os.path.join(self.tmp, "verify-nope.json")
            if os.path.exists(out_file):
                os.remove(out_file)
            with mock.patch.object(subprocess, "run", page(**got)):
                quiet(players.launch, "H2HNope/web", "verify-nope.json", options, os.path.join(self.tmp, "run.log"),
                      out_file)
            return players, out_file

        players, out_file = launch()
        self.assertTrue(os.path.exists(out_file))
        self.assertEqual(players.browser()["launches"][0]["main_loop"], "setImmediate")
        self.assertEqual(read(os.path.join(logs, "verify-nope.log"), False), "[log] hi\n")
        with self.assertRaisesRegex(P.Refused, "P-13: not optimized"):
            launch(code=P.EXIT_REFUSED)
        with self.assertRaisesRegex(H.GateError, "the player exited with 1 writing verify-nope.json: boom"):
            launch(code=1, errors=["boom"])
        with self.assertRaisesRegex(H.GateError, "did not finish within"):
            launch(timedOut=True, code=None)
        with self.assertRaisesRegex(H.GateError, r"saved \['other.json'\], not only verify-nope.json"):
            launch(files={"other.json": "{}"})
        with self.assertRaisesRegex(H.GateError, "the browser differs from the run's first launch"):
            launch(players, browser="Chrome/160.0.0.0")

    def test_players_run_runs_a_webgl_build_in_the_browser_without_probes(self):
        builds = os.path.join(self.tmp, "builds")
        for role in H.ROLES:
            d = os.path.join(builds, CFG["variants"][role])
            os.makedirs(os.path.join(d, "web", "Build"))
            for name in H.WEB_FILES:
                with open(os.path.join(d, "web", "Build", name), "wb") as fh:
                    fh.write(wasm_module() if name == "web.wasm" else b"x" * 10)
            with open(os.path.join(d, "build.txt"), "w") as fh:
                fh.write("result=Succeeded\nconfig=il2cpp-release\nvariant={}\ntarget=WebGL\nunity_version=6000.0.85f2\n"
                         "executable=web\n".format(CFG["variants"][role]))
        launched = []

        class Players:
            def __init__(self, server, logs, chrome=None):
                self.chrome = chrome

            def launch(self, player, name, options, log, out_file):
                launched.append((player, name, options))
                return 1.0

            def browser(self):
                return {"browser": "Chrome/159.0.8154.59", "launches": []}

        out = os.path.join(self.tmp, "run")
        args = argparse.Namespace(config="il2cpp-release", project=os.path.join(self.tmp, "Unity"), builds=builds,
                                  out=out, passes=1, frames=H.PLAYER_FRAMES, quick=False, launcher=None, chrome=None)
        manifest = {"cfe": {}, "unity_packages": {}, "build_toolchain": [], "managed": {}}
        with mock.patch.object(H, "load_catalogue", return_value=player_cfg()), \
                mock.patch.object(P, "check_variant", side_effect=lambda d, role, variant: [variant]), \
                mock.patch.object(H, "player_manifest", return_value=manifest), \
                mock.patch.object(H, "WebPlayers", Players), \
                mock.patch.object(P, "player_process", side_effect=AssertionError("no desktop process")):
            self.assertEqual(quiet(H.players_run, args), 0)
        self.assertEqual([n for _, n, _ in launched][:2], ["verify-nope.json", "verify-cfe.json"])
        self.assertEqual(len(launched), 2 + len(list(H.mixed_plan(1))))
        self.assertEqual(launched[0][0], CFG["variants"]["nope"] + "/web")
        self.assertEqual(launched[0][2][:4], ["-regressionRole", "nope", "-regressionOut", "verify-nope.json"])
        env = read(os.path.join(out, "environment.json"))
        self.assertEqual((env["probe"], env["probe_error"]), ("skipped", H.WEB_NO_PROBES))
        self.assertEqual(env["browser"]["browser"], "Chrome/159.0.8154.59")
        self.assertEqual(env["web_sizes"]["nope"], web_sizes()["nope"] | {"files": dict(
            {n: 10 for n in H.WEB_FILES}, **{"web.wasm": len(wasm_module())})})
        for bad, want in (({"launcher": "xvfb-run"}, "--launcher prefixes a desktop player's command"),):
            with self.subTest(bad=bad):
                with mock.patch.object(H, "load_catalogue", return_value=player_cfg()), \
                        mock.patch.object(P, "check_variant", side_effect=lambda d, role, variant: [variant]):
                    with self.assertRaisesRegex(H.GateError, want):
                        quiet(H.players_run, argparse.Namespace(**dict(vars(args), **bad)))

    def publish_web(self, extra_edit=None):
        pub = PlayerPublishTests("test_a_player_series_is_published_next_to_coreclr_by_the_same_rules")
        pub.tmp, pub.data, pub.page = self.tmp, os.path.join(self.tmp, "data"), os.path.join(self.tmp, "page.md")
        pub.coreclr()
        web = lambda run: web_run(run)
        return pub, pub.player("11", tweak=web), pub.player("13", tweak=web, edit=extra_edit)

    def test_a_webgl_series_follows_every_desktop_series_on_the_page(self):
        """The READMEs link the desktop sections' anchors (#async-the-task-types-floors-2 is the Mono player's): a WebGL
        section after them leaves them where they were."""
        names = ["player-6000.0.85f2-mono-standalonelinux64", self.SERIES,
                 "player-6000.0.85f2-il2cpp-release-standalonelinux64",
                 "player-7000.0.0a23-unity7-coreclr-standalonelinux64-workstation"]
        self.assertEqual(H.player_order(names), [
            "player-6000.0.85f2-il2cpp-release-standalonelinux64", "player-6000.0.85f2-mono-standalonelinux64",
            "player-7000.0.0a23-unity7-coreclr-standalonelinux64-workstation", self.SERIES])

    def test_a_webgl_player_that_cannot_turn_the_collector_off_says_so(self):
        """As the first CI run's players (49074070974): setting GarbageCollector.GCMode threw in every measurement. The
        column is withheld, as Unity 7's CoreCLR player's, the summary and the page say why, and the README's
        allocation chart draws no group for the series."""
        def no_gc(run):
            web_run(run)
            run.gc_mode = False
        t = self.analyse()
        self.assertFalse(H.gc_off_never_applied(t))
        run = PlayerRun(os.path.join(self.tmp, "no-gc"))
        run.gc_off = {}
        no_gc(run)
        t = H.analyse_player(run.write(), run.cfg)
        self.assertEqual(t["problems"], [])
        self.assertTrue(H.gc_off_never_applied(t))
        self.assertEqual(t["warnings"], [
            "the {} process could not turn automatic collection off (setting GarbageCollector.GCMode failed in every "
            "measurement): its Heap B/op column is not measured".format(role) for role in H.ROLES])
        md = H.player_markdown(t)
        self.assertIn("| not measured (the GC mode did not apply) |", md)
        self.assertIn("- nope: **not measured** (setting `GarbageCollector.GCMode` failed in every measurement).", md)
        self.assertNotIn("withheld (calibration)", md)
        self.assertNotIn("not calibrated: withheld", md)
        pub = PlayerPublishTests("test_a_player_series_is_published_next_to_coreclr_by_the_same_rules")
        pub.tmp, pub.data, pub.page = self.tmp, os.path.join(self.tmp, "data"), os.path.join(self.tmp, "page.md")
        pub.coreclr()
        pub.publish(pub.player("11", tweak=no_gc), pub.player("13", tweak=no_gc))
        self.assertIn(H.WEB_GC_RULE.strip(), read(pub.page, False))

    def test_a_webgl_series_has_its_own_section_and_says_what_it_measured(self):
        pub, run1, run2 = self.publish_web()
        pub.publish(run1, run2)
        self.assertTrue(os.path.exists(os.path.join(pub.data, self.SERIES + "-run1.json")))
        text = read(pub.page, False)
        section = text.split(self.HEADING)[1].split("\n## ")[0]
        self.assertIn(H.PLAYER_TWO_RUNS, section)
        self.assertIn("Not measured: " + H.WEB_NO_PROBES + ".", section)
        for want in ("Unity players: Unity 6000.0.85f2 IL2CPP (Release, OptimizeSpeed, stripping Minimal) player, WebGL "
                     "in headless Chrome for Testing 159.0.8154.59",
                     "Unity 6000.0.85f2 IL2CPP, WebGL in headless Chrome for Testing 159.0.8154.59: AMD EPYC 7763, 4 "
                     "cores, Linux, GitHub-hosted ubuntu24; the page saw 4 logical processors and software "
                     "(SwiftShader) WebGL, clock resolution 5 µs",
                     "- Desktop (CoreCLR) and WebGL: the Unity 6000.0.85f2 IL2CPP player's WebAssembly in headless "
                     "Chrome for Testing 159.0.8154.59 on a CI runner's AMD EPYC 7763 (Linux x64), software WebGL, one "
                     "thread. Nothing here is a claim about Android, iOS, another browser or a browser on another "
                     "machine (#214).",
                     H.WEB_RULE.strip()):
            self.assertIn(want, text)
        self.assertNotIn("nothing here is a claim about Android, iOS or WebGL", text)
        # Its players turned the collector off: no word of a WebGL player that cannot.
        self.assertNotIn(H.WEB_GC_RULE.strip(), text)
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), pub.data, pub.page), 0)

    def test_a_modules_sections_are_read_exact_to_the_byte(self):
        path = os.path.join(self.tmp, "web.wasm")
        for code in (5, 300, 70000):
            with open(path, "wb") as fh:
                fh.write(wasm_module(code))
            self.assertEqual(H.wasm_sections(path), web_sizes(code)["nope"]["sections"])
        good = wasm_module()
        for bad, want in ((b"\0asx" + good[4:], "not a WebAssembly module"),
                          (good[:4] + b"\x02\0\0\0" + good[8:], "binary version 2, not 1"),
                          (good[:-1], "runs past the end of the file"),
                          (good + b"\x0a", "runs past the end of the module"),
                          (good + b"\x0e\x00", "unknown section id 14")):
            with self.subTest(want=want):
                with open(path, "wb") as fh:
                    fh.write(bad)
                with self.assertRaisesRegex(H.GateError, want):
                    H.wasm_sections(path)

    def test_the_page_shows_the_players_sections_and_whether_run_2_built_the_same_bytes(self):
        pub, run1, run2 = self.publish_web()
        pub.publish(run1, run2)
        section = read(pub.page, False).split(self.HEADING)[1].split("\n## ")[0]
        self.assertIn("### WebAssembly sections of the two players", section)
        self.assertIn("| code | 300 B | 300 B | +0 B |", section)
        self.assertIn("| `web.wasm` (file) | 374 B | 374 B | +0 B |", section)
        self.assertIn("Run 2's builds hold the same bytes in every section and file.", section)

        # Each run builds its own players: sizes that differ are shown, not refused (the timings are each run's).
        def other(t):
            t["environment"]["web_sizes"]["cfe"]["sections"][1][1] = 301
            t["environment"]["web_sizes"]["cfe"]["files"]["web.wasm"] = 375
        shutil.rmtree(pub.data)
        os.remove(pub.page)
        pub, run1, run2 = self.publish_web(other)
        pub.publish(run1, run2)
        self.assertIn("Run 2's builds differ from these: cfe player's code: 301 B in run 2; cfe player's `web.wasm`: "
                      "375 B in run 2.", read(pub.page, False))

    def test_two_webgl_runs_in_two_chrome_versions_are_not_a_reproduction(self):
        pub = PlayerPublishTests("test_a_player_series_is_published_next_to_coreclr_by_the_same_rules")
        pub.tmp, pub.data, pub.page = self.tmp, os.path.join(self.tmp, "data"), os.path.join(self.tmp, "page.md")
        pub.coreclr()
        run1 = pub.player("11", tweak=lambda run: web_run(run))
        run2 = pub.player("13", tweak=lambda run: web_run(run, version="160.0.8200.1"))
        with self.assertRaisesRegex(H.GateError, "the two runs differ in their browser"):
            pub.publish(run1, run2)

    def test_the_header_names_each_measured_commits_package_version_from_its_package_json(self):
        """#316 review: when two series measure different commits, the header names each commit's package version from
        that commit's Packages/Unity-NOPE/package.json (falling back to the run's nope_version when git lacks it),
        never attributing a 1.7.0 commit to CoreCLR's 1.6.0."""
        repo = os.path.join(self.tmp, "repo")
        pkg = os.path.join(repo, "Packages", "Unity-NOPE", "package.json")
        os.makedirs(os.path.dirname(pkg))

        def git(*args):
            r = subprocess.run(["git", "-C", repo] + list(args), capture_output=True, text=True, check=True)
            return r.stdout.strip()

        git("init", "-q")
        git("config", "user.email", "test@example.com")
        git("config", "user.name", "Test")
        with open(pkg, "w", encoding="utf-8") as fh:
            json.dump({"name": "com.kwanjoong.nope", "version": "1.6.0"}, fh)
        git("add", "Packages/Unity-NOPE/package.json")
        git("commit", "-q", "-m", "1.6.0")
        c1 = git("rev-parse", "HEAD")
        with open(pkg, "w", encoding="utf-8") as fh:
            json.dump({"name": "com.kwanjoong.nope", "version": "1.7.0"}, fh)
        git("add", "Packages/Unity-NOPE/package.json")
        git("commit", "-q", "-m", "1.7.0")
        c2 = git("rev-parse", "HEAD")

        self.assertEqual(H.commit_package_version(c1, repo=repo), "1.6.0")
        self.assertEqual(H.commit_package_version(c2, repo=repo), "1.7.0")
        self.assertIsNone(H.commit_package_version("0" * 40, repo=repo))

        pub = PlayerPublishTests("test_a_player_series_is_published_next_to_coreclr_by_the_same_rules")
        pub.tmp, pub.data, pub.page = self.tmp, os.path.join(self.tmp, "data"), os.path.join(self.tmp, "page.md")
        pub.coreclr()
        # Rewrite CoreCLR committed tables to c1 (1.6.0) and publish WebGL at c2 (1.7.0, with a stale recorded
        # nope_version to verify header() reads package.json at c2 rather than trusting CoreCLR's version or a stale field).
        for part in ("run1", "run2"):
            p = os.path.join(pub.data, "coreclr-net9.0-{}.json".format(part))
            d = read(p)
            d["environment"]["commit"] = c1
            d["environment"]["nope_version"] = "1.6.0"
            with open(p, "w", encoding="utf-8") as fh:
                H.dump(d, fh)
        rp = os.path.join(pub.data, "coreclr-net9.0-runs.json")
        rec = read(rp)
        for entry in rec["runs"]:
            entry["commit"] = c1
        with open(rp, "w", encoding="utf-8") as fh:
            H.dump(rec, fh)

        def web_c2(run):
            web_run(run)
            run.env["commit"] = c2
            run.env["nope_version"] = "0.0.0"

        orig = H.commit_package_version
        with mock.patch.object(H, "commit_package_version", side_effect=lambda c: orig(c, repo=repo)):
            pub.publish(pub.player("11", tweak=web_c2), pub.player("13", tweak=web_c2))
            self.assertEqual(quiet(H.page, argparse.Namespace(check=True), pub.data, pub.page), 0)
        text = read(pub.page, False)
        want = ("- NOPE: the sources (working tree) of commit {} (package version 1.6.0: net9.0) and commit {} "
                "(package version 1.7.0: Unity 6000.0.85f2 IL2CPP, WebGL in headless Chrome for Testing 159.0.8154.59), "
                "which also holds the suite.".format(c1[:12], c2[:12]))
        self.assertIn(want, text)

        # Shallow clone fallback (git lacks the commits): each commit still carries its own recorded nope_version.
        for part in ("run1", "run2"):
            p = os.path.join(pub.data, self.SERIES + "-{}.json".format(part))
            d = read(p)
            d["environment"]["nope_version"] = "1.7.0"
            with open(p, "w", encoding="utf-8") as fh:
                H.dump(d, fh)
        with mock.patch.object(H, "commit_package_version", return_value=None):
            quiet(H.page, argparse.Namespace(check=False), pub.data, pub.page)
            self.assertEqual(quiet(H.page, argparse.Namespace(check=True), pub.data, pub.page), 0)
        self.assertIn(want, read(pub.page, False))

    def test_chrome_download_is_pinned_and_sha256_verified(self):
        """#316 review: benchmark-web.yml runs with Unity secrets, so Chrome for Testing must not be downloaded
        unverified by npm postinstall; npm ci runs with --ignore-scripts and install-chrome.mjs verifies the archive
        against tools/web/chrome.json before unpacking."""
        wf = read(os.path.join(H.REPO, ".github", "workflows", "benchmark-web.yml"), False)
        self.assertIn("PUPPETEER_SKIP_DOWNLOAD=true npm ci --ignore-scripts --no-audit --no-fund", wf)
        self.assertIn("node install-chrome.mjs --fresh", wf)
        pin = read(os.path.join(H.WEB_DIR, "chrome.json"))
        self.assertEqual(pin["version"], "159.0.8154.59")
        self.assertRegex(pin["sha256"]["linux"], r"^[0-9a-f]{64}$")
        installer = read(os.path.join(H.WEB_DIR, "install-chrome.mjs"), False)
        self.assertIn("PUPPETEER_REVISIONS.chrome", installer)
        self.assertIn("expectedHash:", installer)
        self.assertIn("process.exit(1)", installer)


class SourceTests(unittest.TestCase):
    def test_no_name_of_the_tool_is_defined_twice(self):
        # #218 delta review (Neon B1): a second def load_average() replaced CoreCLR's, which records three averages.
        with open(H.__file__, encoding="utf-8") as fh:
            tree = ast.parse(fh.read())
        names = [n.name for n in tree.body if isinstance(n, (ast.FunctionDef, ast.ClassDef))]
        self.assertEqual(sorted({n for n in names if names.count(n) > 1}), [])


if __name__ == "__main__":
    unittest.main(verbosity=1)
