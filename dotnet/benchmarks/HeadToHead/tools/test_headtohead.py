#!/usr/bin/env python3
"""Tests of headtohead.py (#86): the documented plan, the manifest, the checksums, the publication rules and their
refusals, the reproduction, the page.

Run: python3 -B dotnet/benchmarks/HeadToHead/tools/test_headtohead.py
Standard library only; nothing here starts dotnet. The runs are synthetic, built from the committed catalogue.json.
"""
import argparse
import contextlib
import copy
import io
import json
import os
import re
import shutil
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import headtohead as H  # noqa: E402

R = H.R
CFG = H.load_catalogue()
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
    r = H.row_of(CFG)[row_id]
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
    def publishable(self, run_id, scale=1.0, tweak=None):
        run = Run(os.path.join(self.tmp, "p" + run_id))
        run.env["github"]["run_id"] = run_id
        run.set_time("cfe", "P.enum.mixed.cfe.static", [30.0 * scale] * 4)
        # CFE faster than NOPE in one comparison, so that "as good or better" has a line
        run.set_time("cfe", "M.mixed.cfe.capturing", [15.0] * 4)
        if tweak:
            tweak(run)
        return H.analyse(run.write(), CFG)

    def page_of(self, a, b):
        data, page = os.path.join(self.tmp, "data"), os.path.join(self.tmp, "head-to-head.md")
        self.write_tables(data, a, b)
        quiet(H.page, argparse.Namespace(check=False), data, page)
        return read(page, False)

    def cfe_section(self, text):
        return text.split("## Where CFE is as good or better")[1].split("## Async")[0]

    def cfe_line(self, text, family, rows):
        lines = [l for l in self.cfe_section(text).splitlines() if "| {} | {} |".format(family, rows) in l]
        self.assertEqual(len(lines), 1, "no line of {} / {} in the section".format(family, rows))
        return lines[0]

    def write_tables(self, data, a, b):
        os.makedirs(data, exist_ok=True)
        for k, t in ((1, a), (2, b)):
            with open(os.path.join(data, "coreclr-{}-run{}.json".format(t["framework"], k)), "w") as fh:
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
        self.assertEqual(quiet(H.page, argparse.Namespace(check=True), data, page), 0)
        with open(page, "a", encoding="utf-8") as fh:
            fh.write("edited by hand\n")
        with self.assertRaisesRegex(H.GateError, "differ from what the committed tables give"):
            quiet(H.page, argparse.Namespace(check=True), data, page)
        csv_text = read(os.path.join(data, H.SAMPLES_CSV), False)
        self.assertTrue(csv_text.startswith("framework,run,github_run,mode,process,row,sample,time_ns\n"))

    def test_a_withheld_comparison_that_leans_to_cfe_is_listed_with_its_reason_and_raw_ratio(self):
        def tweak(run):
            # P.enum.ok static: CFE's row is wide (median 15, minimum 11) and 1.33 times as fast: marked, raw 1.33x
            run.set_time("cfe", "P.enum.ok.cfe.static", [15.0] * 4, [11.0] * 4)
            # P.string.mixed capturing: CFE faster (raw 1.33x), but the twins disagree (10 against 12)
            run.set_time("cfe", "P.string.mixed.hand", [12.0] * 4)
            run.set_time("cfe", "P.string.mixed.cfe.capturing", [15.0] * 4)
            # P.enum.fail: CFE allocates more, NOPE faster: no cell leans to CFE, so the comparison is not listed
            for r in run.verify["cfe"]["rows"]:
                if r["id"] == "P.enum.fail.cfe.static":
                    r["alloc_b_op"], r["alloc_bytes"], r["alloc_bytes_again"] = 16, 64 * 1024 * 16, 64 * 1024 * 16
        text = self.page_of(self.publishable("1", tweak=tweak), self.publishable("2", tweak=tweak))
        line = self.cfe_line(text, "P.enum.ok", "CFE, static lambdas against NOPE, static lambdas")
        # "withheld" and "NOPE faster" read differently: the isolated cell is a published, reproduced NOPE lead
        self.assertIn("| withheld (marked), raw 1.33× | NOPE faster (0.67×) | the same: 8 each |", line)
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
        self.assertIn("| withheld (not reproduced: 0.67× / 0.56×), raw 0.67× |", line)

    def test_the_async_summary_says_where_the_lead_comes_from(self):
        def floor(run):
            # UniTask's floor 4 ns, Task's 10: NOPE 20 ns is 5 times its floor, CFE 60 ns 6 times its own
            for role in H.ROLES:
                for fam in ("A.completed", "A.suspended"):
                    run.set_time(role, fam + ".unitask.hand", [4.0] * 4)
                    run.isolated[role][fam + ".unitask.hand"] = [4.0] * 3
        text = self.page_of(self.publishable("1", tweak=floor), self.publishable("2", tweak=floor))
        self.assertIn("| net9.0 | A.completed | mixed | capturing | 0.33× (twins Task 1.00×, UniTask 1.00×; reproduced) "
                      "| 0.40× | 0.83× | 5.00× | 6.00× |", text)
        self.assertIn("Of the 8 published, reproduced comparisons in which NOPE on UniTask is faster than CFE on Task, "
                      "the lead comes mostly from UniTask's lower floor in 8 and mostly from NOPE's combinators in 0", text)
        self.assertIn("In 0 of the 8 rows of the table, published or not, the combinators' factor is 1 or more", text)
        text = self.page_of(self.publishable("1"), self.publishable("2"))
        self.assertIn("mostly from UniTask's lower floor in 0 and mostly from NOPE's combinators in 8:", text)

    def test_page_check_refuses_committed_tables_of_two_cpu_models(self):
        data, page = os.path.join(self.tmp, "data"), os.path.join(self.tmp, "head-to-head.md")
        a, b = self.publishable("1"), self.publishable("2")
        self.write_tables(data, a, b)
        quiet(H.page, argparse.Namespace(check=False), data, page)
        b["environment"]["machine"]["cpu"] = "AMD EPYC 9V74 80-Core Processor"
        self.write_tables(data, a, b)  # committed by hand, past publish
        with self.assertRaisesRegex(H.GateError, "different CPUs"):
            quiet(H.page, argparse.Namespace(check=True), data, page)

    def test_two_numbers_of_passes_are_not_a_reproduction(self):
        a, b = self.publishable("1"), self.publishable("2")
        b["environment"]["passes"] = 2
        with self.assertRaisesRegex(H.GateError, "number of passes"):
            H.check_publishable(a, b, CFG)

    def test_a_local_run_is_not_published(self):
        a, b = self.publishable("1"), self.publishable("2")
        a["environment"]["event"] = "local"
        with self.assertRaisesRegex(H.GateError, "not local runs"):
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


if __name__ == "__main__":
    unittest.main(verbosity=1)
