#!/usr/bin/env python3
"""Tests of players.py: the generated Unity project, the players' report, the noise floor, the nightly's issue and the
release check (#97, phase 2).

Run: python3 -B dotnet/benchmarks/Regression/tools/test_players.py
Standard library only; nothing here starts dotnet, Unity or gh (gh is mocked; git runs on this repository and on
throwaway repositories).
"""
import collections
import contextlib
import datetime
import io
import json
import math
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import players as P  # noqa: E402
import regression as R  # noqa: E402
import test_regression as T  # noqa: E402

OPTIMIZED = "IgnoreSymbolStoreSequencePoints"


def quiet_out(fn, *args):
    """(fn(*args), what it printed): T.quiet, with the output kept for the assertions."""
    out = io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
        code = fn(*args)
    return code, out.getvalue()


def assemblies(variant):
    """What a player of the variant lists (P-13): its variant's assembly, the harness, the player and UniTask."""
    return dict({"NOPE.Regression." + variant: OPTIMIZED}, **{a: OPTIMIZED for a in P.MEASURED_ASSEMBLIES})


def player_runtime(config="il2cpp-release", variant="Baseline", **extra):
    c = P.CONFIGS[config]
    rt = {"name": c["backend"], "description": "Unity 6000.0.85f2 " + c["backend"], "framework": "Unity player",
          "os": "Linux 6.8", "arch": "X64", "processors": 4, "cpu": "Test CPU", "gc": "incremental",
          "configuration": c["configuration"], "unity_version": "6000.0.85f2", "scripting_backend": c["backend"],
          "player_config": config, "il2cpp_compiler_configuration": c["il2cpp"], "il2cpp_code_generation": c["codegen"],
          "managed_stripping": "Minimal", "editor_code_optimization": "Release", "development_build": False,
          "assemblies": assemblies(variant)}
    rt.update(extra)
    return rt


def player_verify(role, variant, source, config, growth=0, collections=0, checksums=None):
    rows = []
    for sid, kind, zero, checksum, _ in T.CATALOGUE:
        rows.append({"id": sid, "name": sid + " scenario", "kind": kind, "ops": T.OPS[sid], "zero_allocation": zero,
                     "checksum": (checksums or {}).get(sid, checksum), "checksum_stable": True,
                     "alloc_calls": max(1, 256000 // T.OPS[sid]),
                     "alloc_collections": 0 if zero else collections, "alloc_collections_again": 0 if zero else collections,
                     "alloc_heap_growth_bytes": 0 if zero else growth, "alloc_heap_growth_bytes_again": 0 if zero else growth})
    # The variant's whole catalogue in its order, as Harness/RawResult.Catalogue writes it (#186).
    return {"schema": 1, "mode": "verify", "runtime": player_runtime(config, variant), "role": role, "variant": variant,
            "source": source, "catalogue": [r["id"] for r in rows], "rows": rows}


class PlayerRun(T.Run):
    """A run directory as players.py run writes it, in the mode CI runs (frame-sliced at P.FRAMES, #202) unless
    env["frame_slice_ops"] says otherwise (None: the tight loop)."""

    def __init__(self, test, config="il2cpp-release", aa=False, passes=3):
        super().__init__(test, aa=aa, passes=passes)
        self.config = config
        self.verify = {"baseline": player_verify("baseline", "Baseline", T.BASELINE_SOURCE, config),
                       "candidate": player_verify("candidate", "Baseline" if aa else "Candidate",
                                                  T.BASELINE_SOURCE if aa else "working tree", config)}
        self.runtime = player_runtime(config)  # of the mixed files, each with its own role's assemblies

    def write(self):
        build = {"config": self.config, "result": "Succeeded", "build_seconds": "60"}
        variants = {role: self.verify[role]["variant"] for role in R.ROLES}
        # What RegressionPlayerBuild records from each variant's csc.rsp: the Candidate defines since_defines (#189).
        since = self.env.get("since_defines") or []
        compiled = {v: ";".join(["NOPE_UNITASK"] + ([] if v == "Baseline" else since)) for v in variants.values()}
        env = {"schema": 1, "kind": "player", "config": self.config, "aa": self.aa, "passes": self.passes,
               "quick": False, "event": "local", "modes": {"verify": "done", "mixed": "done"},
               "machine": {"cpu": "Test CPU", "cores": 4, "os": "Linux", "host": "local", "ci": False},
               "launcher": None, "candidate_commit": "c" * 40, "candidate_describe": "c test", "candidate_head": None,
               "candidate_changes": False, "release": "v1.6.0", "release_commit": T.COMMIT,
               "builds": {role: dict(build, variant=v, regression_assemblies=[v], variant_defines=compiled[v])
                          for role, v in variants.items()},
               "refused": None, "durations_s": {}, "github": {}, "frame_slice_ops": P.FRAMES}
        env.update(self.env)
        self.dump("environment.json", env)
        # Every process file of a frame-sliced run records its mode; a tight-loop file has no such key (#202).
        mode = {} if env["frame_slice_ops"] is None else {"frame_slice_ops": env["frame_slice_ops"]}
        # The candidate's `since` scenarios run in a verify process of their own and in no mixed process (#189).
        apart = env.get("since_scenarios") or []
        for role, data in self.verify.items():
            if role == "candidate" and apart:
                self.dump("verify-candidate.json", dict(data, rows=[r for r in data["rows"] if r["id"] not in apart],
                                                        **mode))
                self.dump(R.VERIFY_SINCE, dict(data, rows=[r for r in data["rows"] if r["id"] in apart], **mode))
            else:
                self.dump("verify-{}.json".format(role), dict(data, **mode))
        for (o, v, r, p) in self.cells():
            rows = []
            for row in self.verify[r]["rows"] + [{"id": "calibration", "kind": "sync", "checksum": 7}]:
                if row["kind"] == "exceptional" or row["id"] in apart:
                    continue
                ns = self.times.get((o, v, r, p), {}).get(row["id"], 10.0)
                rows.append({"id": row["id"], "name": row["id"], "kind": row["kind"], "ops": T.OPS.get(row["id"], 1000),
                             "zero_allocation": True, "checksum": row["checksum"], "median_ns": ns, "min_ns": ns,
                             "p90_ns": ns, "calls_per_round": 100})
            self.dump(R.mixed_name(p, o, v, r),
                      {"schema": 1, "mode": "mixed", "runtime": dict(self.runtime, assemblies=assemblies(variants[r])),
                       "role": r,
                       "variant": self.verify[r]["variant"], "source": self.verify[r]["source"], "order": o,
                       "variant_order": v, "pass": p, "rows": rows, **mode})
        return self.dir


def read(path):
    with open(path, encoding="utf-8") as fh:
        return fh.read()


N1_CHECKSUM = 4242  # T.since_run's N1 on CoreCLR


def since_player_run(test, config="il2cpp-release", aa=False, baseline_runs_it=False, checksum=N1_CHECKSUM, zero=True,
                     collections=0, growth=0):
    """A player run whose catalogue has N1, a scenario of API that arrives with v1.7.0 (`since`), after S1.100, as
    players.py run writes it (#189): the candidate runs it apart (verify-candidate-since.json, no mixed process).
    zero: N1's zero_allocation in baseline.json and in the rows; collections and growth: what the player saw."""
    _, cfg = T.since_run(test, zero=zero)
    run = PlayerRun(test, config=config, aa=aa)
    row = {"id": "N1", "name": "N1 scenario", "kind": "sync", "ops": 1000, "zero_allocation": zero, "checksum": checksum,
           "checksum_stable": True, "alloc_calls": 256, "alloc_collections": collections,
           "alloc_collections_again": collections, "alloc_heap_growth_bytes": growth,
           "alloc_heap_growth_bytes_again": growth}
    for role in R.ROLES:
        if role == "candidate" and not aa or baseline_runs_it:
            run.verify[role]["rows"].insert(1, dict(row))
            run.verify[role]["catalogue"] = [r["id"] for r in run.verify[role]["rows"]]
    run.env["since_defines"] = ["NOPE_SINCE_1_7_0"]
    run.env["since_scenarios"] = [] if aa else ["N1"]
    return run, cfg


def since_reference(test):
    """The CoreCLR reference of a commit with N1: regression.py run, verify mode only; N1 in the candidate's process
    apart (verify-candidate-since.json)."""
    run, _ = T.since_run(test)
    run.passes = 0
    return P.read_reference(run.write())


def reference(test):
    """The CoreCLR checksum reference: a run of regression.py run with verify mode only."""
    run = T.Run(test, passes=0)
    return P.read_reference(run.write())


def gate_entry(config, low, high, p90, cpus=("CPU A", "CPU B"), samples=3):
    """The `gate` of a floor entry (#188): of pairs of runs for a configuration whose failures are confirmed."""
    return {"statistic": P.GATE_STATISTIC, "confirmed": P.CONFIGS[config]["confirm"], "samples": samples,
            "cpus": list(cpus), "range": [low, high], "p90_deviation": p90, "marked_slower": [], "text": "test"}


def floor_entry(low, high, p90, runs=3, gate=None):
    """A floor entry; its gate's floor is the same figures unless given (floor() fills it in per configuration)."""
    return {"runs": [{}] * runs, "mixed_range": [low, high], "mixed_p90_deviation": p90, "mixed": "test",
            "measured": "test", "gate": gate, "frame_slice_ops": P.FRAMES}


def floor(**entries):
    """A noise floor with an entry for every configuration CI measures (noisy unless given), its gates recorded."""
    f = {c: floor_entry(0.9, 1.12, 0.06) for c, v in P.CONFIGS.items() if v["ci"]}
    f.update(entries)
    for c in f:
        if f[c]["gate"] is None:
            f[c]["gate"] = gate_entry(c, *f[c]["mixed_range"], f[c]["mixed_p90_deviation"])
        f[c]["time_gate"] = list(P.time_gate(c, f))
    return f


FLOOR_NOISY = floor()
FLOOR_QUIET = floor(**{"il2cpp-release": floor_entry(0.98, 1.02, 0.015)})


def analyse(test, run, config=None, floor=FLOOR_NOISY, event=None, first=None):
    return P.analyse(run.write(), config or T.cfg(), reference(test), event=event, floor=floor, first=first)


def table(a):
    """An analysis as its table: what report --tables writes and --confirm-of reads (#188)."""
    return json.loads(json.dumps(a))


class SetupTests(unittest.TestCase):

    def evaluation(self, **change):
        data = {"Properties": {"AssemblyName": "NOPE.Regression.Candidate", "LangVersion": "9.0",
                               "DefineConstants": "TRACE;RELEASE;NETSTANDARD;NETSTANDARD2_1;NETSTANDARD2_1_OR_GREATER;"
                                                  "NETSTANDARD1_0_OR_GREATER;NOPE_UNITASK"},
                "Items": {"Compile": [{"Identity": "a.cs", "FullPath": "/r/Packages/Unity-NOPE/Runtime/Core/Result.cs",
                                       "Link": "Runtime/Core/Result.cs"},
                                      {"Identity": "b.cs", "FullPath": "/r/Catalogue/Sync.cs", "Link": "Catalogue/Sync.cs"}],
                          "AssemblyMetadata": [{"Identity": "NopeVariantSource", "Value": "working tree"}],
                          "PackageReference": [{"Identity": "UniTask"}],
                          "ProjectReference": [{"Identity": "..\\..\\Harness\\NOPE.Regression.Harness.csproj"}]}}
        for key, value in change.items():
            data["Items"][key] = value
        return data

    def test_a_variant_keeps_its_own_defines_files_metadata_and_references(self):
        unit = P.describe_project("/r/Variants/Candidate/x.csproj", self.evaluation())
        self.assertEqual(unit["defines"], ["NOPE_UNITASK"])
        self.assertEqual([link for _, link in unit["files"]], ["Runtime/Core/Result.cs", "Catalogue/Sync.cs"])
        self.assertEqual(unit["metadata"], [("NopeVariantSource", "working tree")])
        self.assertEqual(unit["references"], ["UniTask", "NOPE.Regression.Harness"])
        self.assertEqual(unit["lang_version"], "9.0")

    def test_the_stub_of_a_missing_baseline_is_refused(self):
        data = self.evaluation(Compile=[{"Identity": "Missing.cs", "FullPath": "/r/Variants/Missing.cs", "Link": "Missing.cs"}])
        with self.assertRaisesRegex(R.GateError, "fetch-baseline"):
            P.describe_project("x.csproj", data)

    def test_a_package_without_a_unity_counterpart_fails(self):
        data = self.evaluation(PackageReference=[{"Identity": "CSharpFunctionalExtensions"}])
        with self.assertRaisesRegex(R.GateError, "UNITY_PACKAGES"):
            P.describe_project("x.csproj", data)

    def test_link_xml_keeps_every_variant_and_the_attributes_read_before_measuring(self):
        text = P.link_xml(["Baseline", "Candidate"])
        for name in ("NOPE.Regression.Baseline", "NOPE.Regression.Candidate", "NOPE.Regression.Harness",
                     "NOPE.Regression.Player", "System.Diagnostics.DebuggableAttribute"):
            self.assertIn(name, text)

    def test_the_manifest_takes_the_repository_versions(self):
        repo = R.load(P.REPO_MANIFEST)
        m = P.unity_manifest(["UniTask"])
        self.assertEqual(m["dependencies"], {"com.cysharp.unitask": repo["dependencies"]["com.cysharp.unitask"]})
        self.assertEqual([s for r in m["scopedRegistries"] for s in r["scopes"]], ["com.cysharp.unitask"])

    def test_the_variant_define_matches_the_editor_build(self):
        src = read(os.path.join(P.PLAYER_SRC, "Editor", "RegressionPlayerBuild.cs"))
        self.assertIn('VariantDefinePrefix = "{}"'.format(P.VARIANT_DEFINE_PREFIX), src)
        self.assertIn('ProductName = "{}"'.format(P.PRODUCT), src)
        self.assertIn(P.BUILD_METHOD.rsplit(".", 1)[0].rsplit(".", 1)[0], src)
        for config in P.CONFIGS:
            self.assertIn('Name = "{}"'.format(config), src)

    def test_the_refusal_exit_code_matches_the_player(self):
        src = read(os.path.join(P.PLAYER_SRC, "Runtime", "PlayerMain.cs"))
        self.assertRegex(src, r"ExitRefused = {};".format(P.EXIT_REFUSED))

    def test_every_gated_configuration_is_a_player_of_baseline_json(self):
        for name, c in P.CONFIGS.items():
            if c["gated"]:
                self.assertIn(c["player"], R.PLAYERS, name)


class PlayerGateTests(unittest.TestCase):

    def test_identical_players_pass_and_agree_with_coreclr(self):
        a = analyse(self, PlayerRun(self))
        self.assertEqual(a["blocking"], [])
        self.assertTrue(all(s["checksum"]["ok"] for s in a["scenarios"]))
        self.assertIn("IL2CPP compiler configuration Release", a["environment"]["line"])
        self.assertEqual(a["thresholds"]["timing"], "advisory")

    def test_a_player_is_not_held_to_coreclrs_dynamic_pgo_setting(self):
        # #182 verifies on CoreCLR with DOTNET_TieredPGO=0; a Mono or IL2CPP player has no such switch.
        run = PlayerRun(self)
        a = analyse(self, run)
        self.assertFalse(any("tiered_pgo" in b for b in a["blocking"]), a["blocking"])
        verify = {role: P.read_player_verify(run.dir, role) for role in R.ROLES}
        env = P.read_player_environment(run.dir)
        self.assertTrue(any("tiered_pgo" in p for p in R.run_problems(env, verify, T.cfg(), None)))
        self.assertFalse(any("tiered_pgo" in p for p in R.run_problems(env, verify, T.cfg(), None, pgo=False)))

    def test_a_mark_that_holds_on_some_coreclr_frameworks_is_read_and_shown(self):
        # #182: zero_allocation may list the CoreCLR frameworks where it holds; the players report it, advisory.
        cfg = T.cfg()
        sid = next(s for s, e in cfg["catalogue"].items() if e["zero_allocation"] is True)
        cfg["catalogue"][sid]["zero_allocation"] = ["net9.0"]
        run = PlayerRun(self)
        for role in R.ROLES:
            for row in run.verify[role]["rows"]:
                if row["id"] == sid:
                    row["zero_allocation"] = ["net9.0"]
        a = analyse(self, run, config=cfg)
        self.assertEqual(a["blocking"], [])
        self.assertEqual(next(s for s in a["scenarios"] if s["id"] == sid)["zero_allocation"], ["net9.0"])
        self.assertIn("| yes (net9.0) |", P.markdown(a))

    def test_a_player_verify_file_carries_its_variants_whole_catalogue(self):
        # #187 (#186): a verify file records its variant's whole catalogue in its order; the players write it with the
        # CoreCLR host's code (Harness/RawResult.Catalogue) and are read with its reader, which fails closed.
        cases = [
            (lambda d: d.pop("catalogue"), "verify-candidate.json: 'catalogue' must list the variant's scenarios"),
            (lambda d: d.update(catalogue="S4"), "'catalogue' must list"),
            (lambda d: d.update(catalogue=d["catalogue"] + [d["catalogue"][0]]), "each once"),
            (lambda d: d.update(catalogue=[c for c in d["catalogue"] if c != "S4"]),
             "the process ran S4, which its variant's catalogue does not have"),
        ]
        for change, text in cases:
            with self.subTest(text=text):
                run = PlayerRun(self)
                change(run.verify["candidate"])
                with self.assertRaisesRegex(R.GateError, re.escape(text)):
                    analyse(self, run)

    def test_a_player_whose_registered_order_differs_from_baseline_json_blocks(self):
        run = PlayerRun(self)
        registered = run.verify["candidate"]["catalogue"]
        registered[0], registered[1] = registered[1], registered[0]
        blocking = analyse(self, run)["blocking"]
        self.assertTrue(any(b.startswith("the candidate variant registers its scenarios as {}, {}".format(
            registered[0], registered[1])) for b in blocking), blocking)
        self.assertEqual(analyse(self, PlayerRun(self))["blocking"], [])

    def test_a_checksum_that_differs_from_coreclr_blocks(self):
        run = PlayerRun(self)
        for role in R.ROLES:
            run.verify[role] = player_verify(role, run.verify[role]["variant"], run.verify[role]["source"], run.config,
                                             checksums={"S4": 80175})
        a = analyse(self, run)
        self.assertTrue(any(b.startswith("S4: checksum mismatch in the il2cpp-release player") for b in a["blocking"]),
                        a["blocking"])

    def test_a_checksum_that_differs_in_one_mixed_process_blocks(self):
        run = PlayerRun(self)
        run.write()

        def bump(data):
            for r in data["rows"]:
                if r["id"] == "S1.100":
                    r["checksum"] += 1
        run.edit(R.mixed_name(2, "reversed", "candidate-first", "candidate"), bump)
        a = P.analyse(run.dir, T.cfg(), reference(self), floor=FLOOR_NOISY)
        self.assertTrue(any(b.startswith("S1.100: checksum mismatch") for b in a["blocking"]), a["blocking"])

    def test_a_reference_from_another_commit_blocks(self):
        run = PlayerRun(self)
        run.env["candidate_commit"] = "d" * 40
        a = analyse(self, run)
        self.assertTrue(any("must come from one commit" in b for b in a["blocking"]), a["blocking"])

    def test_an_unoptimized_or_unknown_assembly_blocks(self):
        for modes in ("Default, DisableOptimizations, IgnoreSymbolStoreSequencePoints, EnableEditAndContinue",
                      "no DebuggableAttribute"):
            run = PlayerRun(self)
            run.verify["candidate"]["runtime"]["assemblies"]["NOPE.Regression.Candidate"] = modes
            a = analyse(self, run)
            self.assertTrue(any("NOPE.Regression.Candidate is not known to be optimized" in b for b in a["blocking"]),
                            a["blocking"])

    def test_the_measured_assemblies_are_exactly_the_expected_ones(self):
        # P-13 in Python (the review of #184): an empty list, a missing assembly, another variant's or an empty mode.
        cases = (
            (lambda a: a.clear(), ["verify-candidate.json: NOPE.Regression.Candidate is not listed",
                                   "verify-candidate.json: UniTask is not listed"]),
            (lambda a: a.pop("NOPE.Regression.Harness"), ["NOPE.Regression.Harness is not listed"]),
            (lambda a: a.update({"NOPE.Regression.Baseline": OPTIMIZED}),
             ["NOPE.Regression.Baseline is listed but is not one of the measured assemblies"]),
            (lambda a: a.update({"NOPE.Regression.Candidate": ""}), ["NOPE.Regression.Candidate is not known to be "
                                                                       "optimized ('')"]),
            (lambda a: a.update({"UniTask": None}), ["UniTask is not known to be optimized (None)"]),
        )
        for change, wanted in cases:
            run = PlayerRun(self)
            change(run.verify["candidate"]["runtime"]["assemblies"])
            blocking = analyse(self, run)["blocking"]
            for text in wanted:
                self.assertTrue(any(text in b for b in blocking), (text, blocking))
        run = PlayerRun(self)
        run.write()
        run.edit(R.mixed_name(1, "catalogue", "baseline-first", "candidate"),
                 lambda d: d["runtime"]["assemblies"].pop("NOPE.Regression.Player"))
        blocking = P.analyse(run.dir, T.cfg(), reference(self), floor=FLOOR_NOISY)["blocking"]
        self.assertTrue(any("mixed file: NOPE.Regression.Player is not listed" in b for b in blocking), blocking)
        self.assertEqual(P.MEASURED_ASSEMBLIES, ("NOPE.Regression.Harness", "NOPE.Regression.Player", "UniTask"))

    def test_a_player_must_hold_one_variant_and_the_one_it_says(self):
        run = PlayerRun(self)
        run.env["builds"] = {"baseline": {"config": run.config, "result": "Succeeded", "variant": "Baseline",
                                          "regression_assemblies": ["Baseline", "Candidate"]},
                             "candidate": {"config": run.config, "result": "Succeeded", "variant": "Candidate",
                                           "regression_assemblies": ["Candidate"]}}
        with self.assertRaisesRegex(R.GateError, "must hold exactly the assembly of its variant"):
            analyse(self, run)
        run = PlayerRun(self)
        run.env["builds"] = {role: {"config": run.config, "result": "Succeeded", "variant": "Candidate",
                                    "regression_assemblies": ["Candidate"]} for role in R.ROLES}
        self.assertTrue(any("verify-baseline.json names the variant Baseline, but its player was built for Candidate" in b
                            for b in analyse(self, run)["blocking"]))

    def test_a_development_player_or_another_configuration_blocks(self):
        run = PlayerRun(self)
        run.runtime = player_runtime(development_build=True, il2cpp_compiler_configuration="Debug")
        a = analyse(self, run)
        self.assertTrue(any("development player" in b for b in a["blocking"]), a["blocking"])
        self.assertTrue(any("il2cpp_compiler_configuration is 'Debug'" in b for b in a["blocking"]), a["blocking"])

    def test_a_refused_player_cannot_be_judged(self):
        run = PlayerRun(self)
        run.env["refused"] = "NOPE.Regression.Candidate was compiled without optimization"
        run.env["modes"] = {"verify": "refused", "mixed": "pending"}
        with self.assertRaisesRegex(R.GateError, "refused to report"):
            analyse(self, run)

    def test_an_unfinished_mixed_mode_cannot_be_judged(self):
        run = PlayerRun(self)
        run.env["modes"] = {"verify": "done", "mixed": "failed"}
        with self.assertRaisesRegex(R.GateError, "did not finish"):
            analyse(self, run)

    def test_a_coreclr_environment_is_not_a_player_run(self):
        run = T.Run(self)
        with self.assertRaisesRegex(R.GateError, "not the environment of a player run"):
            P.analyse(run.write(), T.cfg(), reference(self))

    def test_a_slower_scenario_warns_on_a_noisy_floor(self):
        run = PlayerRun(self)
        run.time("S4", "candidate", 11.5)
        a = analyse(self, run, floor=FLOOR_NOISY)
        self.assertEqual(a["blocking"], [])
        self.assertTrue(any(w.startswith("time (advisory") and "S4" in w for w in a["warnings"]), a["warnings"])
        self.assertTrue(T.by_id(a)["S4"]["mixed"]["slower"])

    def test_a_missing_floor_never_turns_the_gate_advisory(self):
        # The review of #184: no file, an empty one or a missing entry silently made il2cpp-release advisory.
        for f in (None, {}, {c: e for c, e in FLOOR_QUIET.items() if c != "il2cpp-release"}):
            run = PlayerRun(self)
            run.time("S4", "candidate", 20.0)
            with self.assertRaisesRegex(R.GateError, "noise floor|has no floor for il2cpp-release"):
                analyse(self, run, floor=f)
        # The Unity 7 CoreCLR player is measured on a workstation: advisory without a committed floor, and said so.
        self.assertEqual(P.time_gate("unity7-coreclr", FLOOR_QUIET)[0], "advisory")
        self.assertIn("workstation", P.time_gate("unity7-coreclr", FLOOR_QUIET)[1])

    def test_the_committed_floor_makes_il2cpp_release_block_on_what_a_second_run_confirms(self):
        # #184 made IL2CPP Release's gate advisory (B-4's floor: L1 0.837, S3 1.097); #188 gates the fastest processes
        # and confirms a failure with an independent build, whose floor allows a blocking gate. The first run warns.
        run = PlayerRun(self)
        run.time("S4", "candidate", 20.0)
        first = analyse(self, run, floor=P.read_floor())
        self.assertEqual(first["thresholds"]["timing"], "blocking")
        self.assertIn("6 pairs of 4 runs on 3 CPU models", first["thresholds"]["timing_why"])
        self.assertEqual(first["blocking"], [])
        self.assertEqual([t["key"] for t in first["to_confirm"]], ["S4"])
        self.assertTrue(any(w.startswith("time, to be confirmed") and "S4: 2.000" in w for w in first["warnings"]),
                        first["warnings"])
        self.assertTrue(T.by_id(first)["S4"]["mixed"]["slower"])
        again = PlayerRun(self)
        again.time("S4", "candidate", 20.0)
        a = analyse(self, again, floor=P.read_floor(), first=table(first))
        self.assertTrue(any(b.startswith("S4: 2.000 in the il2cpp-release player") and "confirmed" in b
                            for b in a["blocking"]), a["blocking"])
        run = PlayerRun(self)
        run.time("S4", "candidate", 20.0)
        for role in R.ROLES:
            run.verify[role] = player_verify(role, run.verify[role]["variant"], run.verify[role]["source"], run.config,
                                             checksums={"S4": 80175})
        a = analyse(self, run, floor=P.read_floor())
        self.assertTrue(any(b.startswith("S4: checksum mismatch in the il2cpp-release player") for b in a["blocking"]),
                        a["blocking"])
        self.assertFalse(any(b.startswith("S4: 2.000") for b in a["blocking"]), a["blocking"])

    def test_a_slower_scenario_blocks_on_a_quiet_floor_when_a_second_run_confirms_it(self):
        run = PlayerRun(self)
        run.time("S4", "candidate", 11.5)
        first = analyse(self, run, floor=FLOOR_QUIET)
        self.assertEqual(first["thresholds"]["timing"], "blocking")
        self.assertEqual(first["blocking"], [])
        self.assertEqual([t["key"] for t in first["to_confirm"]], ["S4"])
        a = analyse(self, run, floor=FLOOR_QUIET, first=table(first))
        self.assertTrue(any(b.startswith("S4: 1.150 in the il2cpp-release player") for b in a["blocking"]), a["blocking"])

    def test_ten_percent_is_the_bound_and_a_declared_player_bound_tightens_it(self):
        run = PlayerRun(self)
        run.time("S4", "candidate", 10.9)
        self.assertEqual(analyse(self, run, floor=FLOOR_QUIET)["to_confirm"], [])
        declared = [{"kind": "worst-case", "scenario": "S4", "issue": 1, "player_bound": 0.05, "targets": []}]
        with mock.patch.object(R, "validate_baseline", return_value=[]):
            first = analyse(self, run, config=T.cfg(declared=declared), floor=FLOOR_QUIET)
            self.assertEqual(T.by_id(first)["S4"]["mixed"]["bound"], 1.05)
            self.assertEqual([t["key"] for t in first["to_confirm"]], ["S4", "worst-case S4: il2cpp-release"])
            a = analyse(self, run, config=T.cfg(declared=declared), floor=FLOOR_QUIET, first=table(first))
        self.assertTrue(any(b.startswith("S4: 1.090") for b in a["blocking"]), a["blocking"])
        self.assertTrue(any(b.startswith("worst-case S4 on il2cpp-release: 1.090 <= 1.050") for b in a["blocking"]),
                        a["blocking"])

    def test_the_smaller_builds_configuration_is_informational(self):
        run = PlayerRun(self, config="il2cpp-smaller")
        run.time("S4", "candidate", 20.0)
        a = analyse(self, run, floor=FLOOR_QUIET)
        self.assertEqual(a["thresholds"]["timing"], "informational")
        self.assertEqual(a["blocking"], [])

    def test_allocation_is_advisory(self):
        run = PlayerRun(self)
        run.verify["candidate"]["rows"][0].update(alloc_heap_growth_bytes=65536, alloc_heap_growth_bytes_again=65536)
        a = analyse(self, run)
        self.assertEqual(a["blocking"], [])
        self.assertTrue(any("S1.100: zero-allocation on CoreCLR" in n for n in a["notes"]), a["notes"])

    def test_more_collections_than_the_baseline_are_noted(self):
        run = PlayerRun(self)
        for role, n in (("baseline", 100), ("candidate", 150)):
            run.verify[role] = player_verify(role, run.verify[role]["variant"], run.verify[role]["source"], run.config,
                                             collections=n)
        a = analyse(self, run)
        self.assertEqual(a["blocking"], [])
        self.assertTrue(any(n.startswith("S4: 150 collections in the candidate") for n in a["notes"]), a["notes"])

    def test_one_heap_block_is_not_an_allocation(self):
        row = {"alloc_collections": 0, "alloc_collections_again": 0, "alloc_heap_growth_bytes": 4096,
               "alloc_heap_growth_bytes_again": 8192, "alloc_calls": 256, "ops": 1000}
        self.assertEqual(P.allocation(row)["verdict"], "0 B")
        row["alloc_heap_growth_bytes"] = 12288
        self.assertEqual(P.alloc_text(P.allocation(row)), "~0.048 B/op")
        row["alloc_collections_again"] = 1
        self.assertEqual(P.alloc_text(P.allocation(row)), "1 collection(s)")

    def test_an_aa_run_and_the_wrong_baseline_are_checked_as_on_coreclr(self):
        run = PlayerRun(self, aa=True)
        self.assertEqual(analyse(self, run)["blocking"], [])
        run = PlayerRun(self)
        run.verify["baseline"]["source"] = "v1.5.0 (0123456789ab)"
        self.assertTrue(any("baseline.json names" in b for b in analyse(self, run)["blocking"]))

    def test_the_report_writes_tables_and_fails_on_a_blocking_gate(self):
        coreclr = T.Run(self, passes=0).write()
        good = PlayerRun(self).write()
        bad = PlayerRun(self, config="mono")
        bad.runtime = player_runtime("mono", development_build=True)
        tables = tempfile.mkdtemp(prefix="players-test-")
        self.addCleanup(shutil.rmtree, tables)
        with mock.patch.object(R, "load_baseline", return_value=T.cfg()), \
                mock.patch.object(P, "read_floor", return_value=FLOOR_NOISY):
            self.assertEqual(T.quiet(R.main, ["report", coreclr, "--player", good, "--tables", tables]), 0)
            self.assertEqual(T.quiet(R.main, ["report", coreclr, "--player", good, "--player", bad.write(),
                                              "--tables", tables]), 1)
        with mock.patch.object(R, "load_baseline", return_value=T.cfg()), \
                mock.patch.object(P, "PLAYER_NOISE_JSON", os.path.join(tables, "missing.json")):
            self.assertEqual(T.quiet(R.main, ["report", coreclr, "--player", good]), 1)
        self.assertEqual(sorted(os.listdir(tables)), ["players-il2cpp-release.json", "players-il2cpp-release.md",
                                                      "players-mono.json", "players-mono.md"])
        self.assertIn("Checksums and allocation", read(os.path.join(tables, "players-mono.md")))


class GateStatisticTests(unittest.TestCase):
    """#188: the gate compares the fastest process of each role per scenario order (the worse order decides); B-4's
    statistic is reported next to it."""

    def test_slow_processes_move_b4_s_statistic_and_not_the_gate_s(self):
        # On the hosted runners whole processes ran 20% to 100% slower (S6.params cells of 60 against 82 to 101 ns):
        # two slow passes of one cell of three were enough to move B-4's median.
        run = PlayerRun(self)
        for p in (1, 2):
            run.time("S4", "candidate", 15.0, order="catalogue", vorder="baseline-first", passno=p)
        a = analyse(self, run, floor=FLOOR_QUIET)
        m = T.by_id(a)["S4"]["mixed"]
        self.assertAlmostEqual(m["statistic"], math.sqrt(1.5))
        self.assertAlmostEqual(m["gate"]["statistic"], 1.0)
        self.assertFalse(m["slower"])
        self.assertEqual((a["to_confirm"], a["blocking"]), ([], []))

    def test_a_slowdown_of_every_process_moves_both(self):
        run = PlayerRun(self)
        run.time("S4", "candidate", 11.5)
        m = T.by_id(analyse(self, run, floor=FLOOR_QUIET))["S4"]["mixed"]
        self.assertAlmostEqual(m["statistic"], 1.15)
        self.assertAlmostEqual(m["gate"]["statistic"], 1.15)
        self.assertTrue(m["slower"])

    def test_the_worse_scenario_order_decides(self):
        run = PlayerRun(self)
        run.time("S4", "candidate", 12.0, order="reversed")
        g = T.by_id(analyse(self, run, floor=FLOOR_QUIET))["S4"]["mixed"]["gate"]
        self.assertEqual(g["worse_order"], "reversed")
        self.assertAlmostEqual(g["statistic"], 1.2)
        self.assertAlmostEqual(g["orders"]["catalogue"]["ratio"], 1.0)
        self.assertAlmostEqual(g["delta_ns"], 2.0)

    def test_the_fastest_process_of_each_role_over_every_pass_and_variant_order(self):
        samples = {(o, v, r): [10.0, 11.0] for o in R.SCENARIO_ORDERS for v in R.VARIANT_ORDERS for r in R.ROLES}
        samples[("catalogue", "candidate-first", "candidate")] = [12.0, 9.0]
        samples[("reversed", "baseline-first", "baseline")] = [8.0]
        g = P.gate_statistic(samples)
        self.assertAlmostEqual(g["orders"]["catalogue"]["ratio"], 0.9)
        self.assertAlmostEqual(g["orders"]["reversed"]["ratio"], 10.0 / 8.0)
        self.assertEqual((g["worse_order"], g["baseline_ns"], g["candidate_ns"]), ("reversed", 8.0, 10.0))
        samples[("reversed", "candidate-first", "baseline")] = []
        self.assertIsNone(P.gate_statistic(samples))

    def test_the_table_shows_both_statistics(self):
        run = PlayerRun(self)
        run.time("S4", "candidate", 11.5)
        text = P.markdown(analyse(self, run, floor=FLOOR_QUIET))
        self.assertIn("| Statistic | Fastest processes | Bound |", text)
        self.assertIn("| 1.150 | **1.150** | 1.10 |", text)
        self.assertIn("The gate compares the fastest process of each role per scenario order", text)


class ConfirmationTests(unittest.TestCase):
    """#188: on IL2CPP Release a time failure blocks only when an independent build on another runner, the confirmation
    job's, shows it too. Runner noise and a build's own bias do not repeat in an independent build; a slowdown does."""

    def run_(self, slow, ns=11.5, **kw):
        run = PlayerRun(self, **kw)
        for sid in slow:
            run.time(sid, "candidate", ns)
        return run

    def first(self, slow=("S4",), **kw):
        return table(analyse(self, self.run_(slow, **kw), floor=FLOOR_QUIET))

    def confirm(self, first, slow=("S4",), github=None, **kw):
        run = self.run_(slow, **kw)
        if github:
            run.env["github"] = github
        return analyse(self, run, floor=FLOOR_QUIET, first=first)

    def test_the_first_run_warns_and_lists_what_to_confirm(self):
        f = self.first(slow=("S4", "A4"))
        self.assertEqual(f["blocking"], [])
        self.assertEqual([t["key"] for t in f["to_confirm"]], ["S4", "A4"])
        self.assertTrue(f["to_confirm"][0]["text"].startswith("S4: 1.150 in the il2cpp-release player, above its bound"))
        self.assertIsNone(f["confirmation"])
        self.assertIn("To be confirmed (#188): S4, A4.", P.markdown(f))

    def test_a_failure_both_runs_show_blocks(self):
        a = self.confirm(self.first())
        k = a["confirmation"]
        self.assertEqual((k["confirmed"], k["cleared"], k["this_run_only"]), (["S4"], [], []))
        self.assertEqual(len(a["blocking"]), 1, a["blocking"])
        self.assertTrue(a["blocking"][0].startswith("S4: 1.150 in the il2cpp-release player"), a["blocking"])
        self.assertIn("; confirmed: the first run showed it too (S4: 1.150", a["blocking"][0])
        self.assertEqual(a["to_confirm"], [])
        text = P.markdown(a)
        self.assertIn("— confirmation run", text.splitlines()[0])
        self.assertIn("confirmed S4; not confirmed none; this run only none.", text)

    def test_a_failure_the_independent_build_does_not_show_is_cleared(self):
        a = self.confirm(self.first(), slow=())
        self.assertEqual(a["blocking"], [])
        self.assertEqual(a["confirmation"]["cleared"], ["S4"])
        self.assertTrue(any(n.startswith("not confirmed: S4: 1.150") for n in a["notes"]), a["notes"])

    def test_a_failure_of_the_confirmation_run_only_warns(self):
        a = self.confirm(self.first(slow=()), slow=("A4",))
        self.assertEqual(a["blocking"], [])
        self.assertEqual(a["confirmation"]["this_run_only"], ["A4"])
        self.assertTrue(any(w.startswith("time, this run only") and "A4: 1.150" in w for w in a["warnings"]),
                        a["warnings"])

    def test_the_first_run_must_be_a_first_run_of_the_same_tree(self):
        first = self.first()
        env = first["environment"]
        cases = [
            ("not a table", "is not a player table"),
            (dict(first, config="mono"), "of another config: mono there, il2cpp-release here"),
            (dict(first, aa=True), "of another A/A"),
            (dict(first, environment=dict(env, candidate_commit="d" * 40)), "of another candidate commit"),
            (dict(first, release="v0.1.0"), "of another release"),
            # #202: both runs in one mode.
            (dict(first, environment={k: v for k, v in env.items() if k != "frame_slice_ops"}),
             "of another mode: the tight loop (one frame) there, frame-sliced ({} operations per frame) here".format(
                 P.FRAMES)),
            (dict(first, confirmation={"first": {}}), "is a confirmation run itself"),
            (dict(first, to_confirm=[{"key": "S4"}]), "to_confirm must be a list of {key, text}"),
            (dict(first, to_confirm=None), "to_confirm must be a list of {key, text}"),
        ]
        for data, text in cases:
            with self.subTest(text=text):
                with self.assertRaisesRegex(R.GateError, re.escape(text)):
                    self.confirm(data)
        with self.assertRaisesRegex(R.GateError, "is of workflow run 1, this run is 2"):
            self.confirm(dict(first, environment=dict(env, github={"run_id": "1"})), github={"run_id": "2"})
        self.assertEqual(self.confirm(dict(first, environment=dict(env, github={"run_id": "2"})),
                                      github={"run_id": "2"})["confirmation"]["confirmed"], ["S4"])
        mono = self.first(config="mono")
        with self.assertRaisesRegex(R.GateError, "mono has no confirmation run"):
            self.confirm(mono, config="mono")

    def test_the_report_confirms_and_writes_a_table_of_its_own(self):
        coreclr = T.Run(self, passes=0).write()
        tables = tempfile.mkdtemp(prefix="players-confirm-")
        self.addCleanup(shutil.rmtree, tables)
        first_table = os.path.join(tables, "players-il2cpp-release.json")
        confirm = ["report", coreclr, "--tables", tables, "--confirm-of", first_table, "--player"]
        with mock.patch.object(R, "load_baseline", return_value=T.cfg()), \
                mock.patch.object(P, "read_floor", return_value=FLOOR_QUIET):
            self.assertEqual(T.quiet(R.main, ["report", coreclr, "--tables", tables, "--player",
                                              self.run_(["S4"]).write()]), 0)
            self.assertEqual([t["key"] for t in R.load(first_table)["to_confirm"]], ["S4"])
            self.assertEqual(T.quiet(R.main, confirm + [self.run_([]).write()]), 0)
            self.assertEqual(T.quiet(R.main, confirm + [self.run_(["S4"]).write()]), 1)
            self.assertEqual(T.quiet(R.main, confirm + [self.run_([]).write(), "--player", self.run_([]).write()]), 1)
            self.assertEqual(T.quiet(R.main, ["report", coreclr, "--confirm-of", first_table]), 1)
        self.assertEqual(sorted(os.listdir(tables)), ["players-il2cpp-release-confirmation.json",
                                                      "players-il2cpp-release-confirmation.md",
                                                      "players-il2cpp-release.json", "players-il2cpp-release.md"])
        confirmed = R.load(os.path.join(tables, "players-il2cpp-release-confirmation.json"))
        self.assertEqual(confirmed["confirmation"]["confirmed"], ["S4"])

    def test_confirm_needed(self):
        d = tempfile.mkdtemp(prefix="players-confirm-needed-")
        self.addCleanup(shutil.rmtree, d)

        def needed(data, configs='["il2cpp-release"]', aa="false", name="players-il2cpp-release.json"):
            tables = os.path.join(d, "tables")
            shutil.rmtree(tables, ignore_errors=True)
            os.makedirs(os.path.join(tables, "benchmark-players-il2cpp-release-attempt2", "tables"))
            out, summary = (os.path.join(d, n) for n in ("out", "summary"))
            for p in (out, summary):
                if os.path.exists(p):
                    os.remove(p)
            if data is not None:
                with open(os.path.join(tables, "benchmark-players-il2cpp-release-attempt2", "tables", name), "w",
                          encoding="utf-8") as fh:
                    json.dump(data, fh)
            code = T.quiet(P.main, ["confirm-needed", "--tables", tables, "--configs", configs, "--aa", aa,
                                    "--github-output", out, "--summary", summary])
            return code, read(out) if os.path.exists(out) else None, read(summary) if os.path.exists(summary) else ""

        first = self.first()
        code, out, summary = needed(first)
        self.assertEqual((code, out), (0, 'configs=["il2cpp-release"]\n'))
        self.assertIn("the first run of il2cpp-release shows S4: an independent build", summary)
        self.assertEqual(needed(self.first(slow=()))[:2], (0, "configs=[]\n"))
        self.assertEqual(needed(None, configs="[]")[:2], (0, "configs=[]\n"))  # nothing of this run is confirmed
        self.assertEqual(needed(dict(first, aa=True), aa="true", name="players-il2cpp-release-aa.json")[:2],
                         (0, 'configs=["il2cpp-release"]\n'))
        # A run that failed already stays failed: no confirmation.
        self.assertEqual(needed(dict(first, blocking=["S4: checksum mismatch"]))[:2], (0, "configs=[]\n"))
        for data, kw in ((None, {}), (dict(first, to_confirm=None), {}), (dict(first, confirmation={"first": {}}), {}),
                         (dict(first, aa=True), {}), ([first], {}), (first, {"configs": '["mono"]'}),
                         (first, {"configs": "il2cpp-release"}), (first, {"aa": "yes"})):
            with self.subTest(data=str(data)[:40], **kw):
                self.assertEqual(needed(data, **kw)[:2], (1, None))


class SinceTests(unittest.TestCase):
    """#189: the players build and run baseline.json's `since` scenarios (#182) in the candidate role, apart, as the
    CoreCLR suite does. Each test fails on the code before #189, which blocked every run with a `since` scenario."""

    def analyse(self, run, config, reference=None, floor=FLOOR_NOISY):
        return P.analyse(run.write(), config, reference or since_reference(self), floor=floor)

    def test_it_runs_in_the_candidate_player_only_and_the_shared_checksums_still_equal_coreclrs(self):
        for player in P.CONFIGS:
            with self.subTest(player=player):
                run, config = since_player_run(self, config=player)
                a = self.analyse(run, config)
                self.assertEqual(a["blocking"], [])
                n1 = next(s for s in a["scenarios"] if s["id"] == "N1")
                self.assertEqual((n1["ran_in"], n1["since"]), (["candidate"], "v1.7.0"))
                self.assertEqual(n1["checksum"], {"coreclr": N1_CHECKSUM, "baseline": None, "candidate": N1_CHECKSUM,
                                                  "ok": True})
                self.assertIsNone(n1["allocation"]["baseline"])
                self.assertNotIn("mixed", n1)
                shared = [s for s in a["scenarios"] if s["id"] != "N1"]
                self.assertEqual([s["id"] for s in shared], [sid for sid, *_ in T.CATALOGUE])
                for s in shared:
                    self.assertEqual(s["ran_in"], ["baseline", "candidate"])
                    self.assertTrue(s["checksum"]["ok"] and s["checksum"]["coreclr"] == s["checksum"]["candidate"]
                                    == s["checksum"]["baseline"], s)
                text = P.markdown(a)
                self.assertIn("Ran in the candidate only, since v1.6.0 lacks their API (baseline.json `since`; judged on "
                              "their checksum against the CoreCLR candidate's, in a verify process of their own and "
                              "timed in no process, so that every other scenario follows the same scenarios in both "
                              "roles): N1 (API of v1.7.0).", text)
                self.assertIn("| N1 | N1 scenario | = CoreCLR 4242 | yes | — (not in it) | 0 B |", text)

    def test_the_since_process_is_read_and_its_mixed_rows_are_refused(self):
        run, config = since_player_run(self)
        run.write()
        env = P.read_player_environment(run.dir)
        self.assertEqual((env["since_defines"], env["since_scenarios"]), (["NOPE_SINCE_1_7_0"], ["N1"]))
        verify = P.read_player_verify(run.dir, "candidate", env)
        self.assertEqual([r["id"] for r in verify["rows"]], ["S1.100", "S4", "A4", "X1", "N1"])
        self.assertEqual([r["id"] for r in P.read_player_verify(run.dir, "baseline", env)["rows"]],
                         ["S1.100", "S4", "A4", "X1"])
        # A candidate mixed process that ran it: the shared scenarios' history differs between the roles.
        name = R.mixed_name(1, "catalogue", "baseline-first", "candidate")
        run.edit(name, lambda m: m["rows"].insert(0, dict(m["rows"][0], id="N1")))
        with self.assertRaisesRegex(R.GateError, re.escape("{}: the process ran ['A4', 'N1', 'S1.100', 'S4', "
                                                           "'calibration']".format(name))):
            P.analyse(run.dir, config, since_reference(self), floor=FLOOR_NOISY)

    def test_one_missing_from_the_candidate_player_blocks_or_cannot_be_judged(self):
        # A candidate player built without NOPE_SINCE_1_7_0 (players.py setup before #189), run without the process
        # apart: it lacks N1, and it did not run it apart.
        run, config = since_player_run(self)
        run.verify["candidate"]["rows"] = [r for r in run.verify["candidate"]["rows"] if r["id"] != "N1"]
        run.verify["candidate"]["catalogue"] = [r["id"] for r in run.verify["candidate"]["rows"]]
        run.env["since_scenarios"] = []
        self.assertEqual(self.analyse(run, config)["blocking"], [
            "the candidate variant lacks N1 of baseline.json's catalogue (API newer than the release: they need "
            "NOPE_SINCE_1_7_0, which `regression.py run` defines for the Candidate variant from baseline.json's `since`, "
            "and `players.py setup` for the Candidate player): a scenario leaves the catalogue only with a change to "
            "baseline.json, which the ratchet judges",
            "the candidate ran nothing apart from the shared scenarios, but baseline.json's scenarios that only the "
            "candidate runs are N1: each runs in a verify process of its own and in no mixed process, so that every "
            "other scenario follows the same scenarios in both roles (run the suite again with this script's run "
            "command)"])
        # The process apart is missing, or ran nothing, or ran another scenario too.
        run, config = since_player_run(self)
        run.write()
        os.remove(run.path(R.VERIFY_SINCE))
        with self.assertRaisesRegex(R.GateError, "the player run lacks verify-candidate-since.json"):
            P.analyse(run.dir, config, since_reference(self), floor=FLOOR_NOISY)
        for change, text in ((lambda d: d.update(rows=[]), "verify-candidate-since.json: the process ran nothing, but "
                                                           "environment.json says the candidate runs N1 apart"),
                             (lambda d: d["rows"].append(dict(d["rows"][0], id="S4")),
                              "verify-candidate-since.json: the process ran N1, S4, but")):
            with self.subTest(text=text):
                run, config = since_player_run(self)
                run.write()
                run.edit(R.VERIFY_SINCE, change)
                with self.assertRaisesRegex(R.GateError, re.escape(text)):
                    P.analyse(run.dir, config, since_reference(self), floor=FLOOR_NOISY)
        # A CoreCLR reference of a commit without N1 (from another commit, which blocks too) has no checksum for it.
        run, config = since_player_run(self)
        self.assertIn("N1: the CoreCLR reference run has no checksum for it",
                      self.analyse(run, config, reference=reference(self))["blocking"])

    def test_a_role_mismatch_blocks_or_cannot_be_judged(self):
        # The process apart must be the candidate's: its role, variant, source, runtime and catalogue are
        # verify-candidate.json's (regression.read_verify's checks, #182).
        for change, text in (
                (lambda d: d.update(role="baseline"), "verify-candidate-since.json: the role is baseline"),
                (lambda d: d.update(variant="Baseline"), "verify-candidate-since.json: 'variant' is \"Baseline\", but "
                                                         "verify-candidate.json's is \"Candidate\""),
                (lambda d: d.update(source=T.BASELINE_SOURCE), "verify-candidate-since.json: 'source' is"),
                (lambda d: d["runtime"].update(player_config="mono"), "verify-candidate-since.json: 'runtime' is"),
                (lambda d: d.update(catalogue=d["catalogue"][:-1]), "verify-candidate-since.json: 'catalogue' is")):
            with self.subTest(text=text):
                run, config = since_player_run(self)
                run.write()
                run.edit(R.VERIFY_SINCE, change)
                with self.assertRaisesRegex(R.GateError, re.escape(text)):
                    P.analyse(run.dir, config, since_reference(self), floor=FLOOR_NOISY)
        # The baseline player ran it: its #if is missing or wrong, or the Baseline was built with the symbol.
        run, config = since_player_run(self, baseline_runs_it=True)
        blocking = self.analyse(run, config)["blocking"]
        self.assertEqual(blocking, ["the baseline variant ran N1, which baseline.json says arrives with a later release "
                                    "(`since`): a scenario that compiles against the release has no `since`, and one "
                                    "for new API sits inside its #if NOPE_SINCE_X_Y_Z"])
        # A CoreCLR reference whose baseline ran it too cannot be a reference.
        core, _ = T.since_run(self, baseline_runs_it=True)
        core.passes = 0
        with self.assertRaisesRegex(R.GateError, "does not hold the same scenarios in both roles"):
            P.read_reference(core.write())

    def test_a_checksum_mismatch_in_the_since_file_blocks(self):
        run, config = since_player_run(self, checksum=999)
        self.assertEqual(self.analyse(run, config)["blocking"], [
            "N1: checksum mismatch in the il2cpp-release player (CoreCLR 4242, the player's values [999]; it runs in the "
            "candidate only (`since`))"])
        self.assertIn("| N1 | N1 scenario | **mismatch** |", P.markdown(self.analyse(*since_player_run(self, checksum=999))))
        run, config = since_player_run(self)
        run.verify["candidate"]["rows"][1]["checksum_stable"] = False
        self.assertEqual(self.analyse(run, config)["blocking"], [
            "N1: checksum mismatch in the il2cpp-release player (CoreCLR 4242, the player's values [4242]; a variant "
            "returned two values; it runs in the candidate only (`since`))"])

    def test_an_inconsistent_environment_cannot_be_judged_or_blocks(self):
        for key, value in (("since_scenarios", "N1"), ("since_scenarios", ["N1", "N1"]), ("since_scenarios", [5]),
                           ("since_defines", "NOPE_SINCE_1_7_0"), ("since_defines", [""])):
            with self.subTest(key=key, value=value):
                run, config = since_player_run(self)
                run.write()
                run.edit("environment.json", lambda e: e.update({key: value}))
                with self.assertRaisesRegex(R.GateError, re.escape("'{}' must be null or".format(key))):
                    P.analyse(run.dir, config, since_reference(self), floor=FLOOR_NOISY)
        # A process apart that environment.json does not name.
        run, config = since_player_run(self)
        run.write()
        run.edit("environment.json", lambda e: e.update(since_scenarios=[]))
        with self.assertRaisesRegex(R.GateError, "verify-candidate-since.json: environment.json says the candidate ran "
                                                 "no scenario apart"):
            P.analyse(run.dir, config, since_reference(self), floor=FLOOR_NOISY)
        # environment.json names a scenario apart that baseline.json does not: the shared scenarios' history differs.
        run, config = since_player_run(self)
        del config["catalogue"]["N1"]
        blocking = self.analyse(run, config)["blocking"]
        self.assertIn("the candidate ran N1 apart from the shared scenarios, but baseline.json's scenarios that only "
                      "the candidate runs are none: each runs in a verify process of its own and in no mixed process, so "
                      "that every other scenario follows the same scenarios in both roles (run the suite again with "
                      "this script's run command)", blocking)

    def test_an_aa_run_runs_it_in_neither_role(self):
        run, config = since_player_run(self, aa=True)
        a = self.analyse(run, config)
        self.assertEqual(a["blocking"], [])
        self.assertNotIn("N1", [s["id"] for s in a["scenarios"]])
        self.assertIn("N1: not run; it needs API that arrives with v1.7.0 (`since`), and both roles ran v1.6.0",
                      a["notes"])

    def test_only_a_since_scenario_runs_in_the_candidate_only(self):
        # PR #198 review (Opus 1): a scenario without `since` that the baseline player lacks (a wrong #if, a define the
        # Baseline was built without) is not judged or printed as the candidate's alone: the catalogue check blocks.
        run, config = since_player_run(self)
        run.verify["baseline"]["rows"] = [r for r in run.verify["baseline"]["rows"] if r["id"] != "S4"]
        run.verify["baseline"]["catalogue"] = [r["id"] for r in run.verify["baseline"]["rows"]]
        a = self.analyse(run, config)
        self.assertEqual([s["id"] for s in a["scenarios"] if s["ran_in"] == ["candidate"]], ["N1"])
        self.assertNotIn("S4", [s["id"] for s in a["scenarios"]])
        paragraph = [line for line in P.markdown(a).splitlines() if line.startswith("Ran in the candidate only")]
        self.assertEqual(len(paragraph), 1)
        self.assertTrue(paragraph[0].endswith("roles): N1 (API of v1.7.0)."), paragraph[0])
        self.assertIn("the baseline variant lacks S4 of baseline.json's catalogue: a scenario leaves the catalogue only "
                      "with a change to baseline.json, which the ratchet judges", a["blocking"])
        # Nor a `since` scenario when the baseline role did not run the release (the variants given the wrong way
        # round): no role ran the release, so no role lacks N1 for that reason; the run blocks.
        run, config = since_player_run(self)
        run.verify["baseline"].update(variant="Candidate", source="working tree",
                                      runtime=player_runtime(run.config, "Candidate"))
        a = self.analyse(run, config)
        self.assertNotIn("N1", [s["id"] for s in a["scenarios"]])
        self.assertIn("the baseline role ran the variant Candidate, not Baseline", a["blocking"])

    def test_an_allocating_since_scenario_has_no_release_figure(self):
        # PR #198 review (Neon 2): N1 is not zero-allocation, and the candidate player sees collections and heap
        # growth. Its allocation is advisory and has nothing of the release to compare with: no note, no block.
        run, config = since_player_run(self, zero=False, collections=4, growth=1 << 20)
        a = self.analyse(run, config)
        self.assertEqual(a["blocking"], [])
        n1 = next(s for s in a["scenarios"] if s["id"] == "N1")
        self.assertIsNone(n1["allocation"]["baseline"])
        self.assertEqual((n1["allocation"]["candidate"]["verdict"], n1["allocation"]["candidate"]["collections"]),
                         ("allocates", 4))
        self.assertEqual([n for n in a["notes"] if n.startswith("N1")], [])
        self.assertIn("| N1 | N1 scenario | = CoreCLR 4242 |  | — (not in it) | 4 collection(s) |", P.markdown(a))

    def test_the_table_names_the_since_defines_and_each_build_was_compiled_with_them(self):
        # PR #198 review (Neon 3, Opus 3): the environment says what the candidate was compiled with, as regression.py
        # environment does; and the players were built with it (build.txt's variant_defines, from each csc.rsp).
        run, config = since_player_run(self)
        a = self.analyse(run, config)
        self.assertEqual(a["environment"]["since_defines"], ["NOPE_SINCE_1_7_0"])
        self.assertIn("candidate working tree, cccccccccccc, with NOPE_SINCE_1_7_0; baseline", a["environment"]["line"])
        self.assertIn("cccccccccccc, with NOPE_SINCE_1_7_0; baseline", P.markdown(a))
        plain = analyse(self, PlayerRun(self))
        self.assertNotIn(", with", plain["environment"]["line"])
        self.assertIsNone(plain["environment"]["since_defines"])
        editor = read(os.path.join(P.PLAYER_SRC, "Editor", "RegressionPlayerBuild.cs"))
        self.assertIn('Fact("variant_defines", string.Join(";", VariantDefines(variant)));', editor)
        for role, value, text in (
                ("candidate", "NOPE_UNITASK", "the candidate player's variant, Candidate, was compiled with no "
                                              "NOPE_SINCE_ symbol, but baseline.json's `since` gives it NOPE_SINCE_1_7_0"),
                ("candidate", "NOPE_UNITASK;NOPE_SINCE_1_7_0;NOPE_SINCE_1_8_0",
                 "was compiled with NOPE_SINCE_1_7_0 NOPE_SINCE_1_8_0, but"),
                ("baseline", "NOPE_UNITASK;NOPE_SINCE_1_7_0", "the baseline player's variant, Baseline, was compiled "
                                                              "with NOPE_SINCE_1_7_0, but baseline.json's `since` gives "
                                                              "it none"),
                ("candidate", None, "the build facts of the candidate player do not say what its variant was compiled "
                                    "with (variant_defines), so NOPE_SINCE_1_7_0 cannot be checked"),
                ("baseline", 5, "the baseline player's variant_defines must be text, not 5")):
            with self.subTest(role=role, value=value):
                run, config = since_player_run(self)
                run.write()
                run.edit("environment.json", lambda e: e["builds"][role].update(variant_defines=value))
                with self.assertRaisesRegex(R.GateError, re.escape(text)):
                    P.read_player_environment(run.dir)
        # Build facts from before #189 say nothing of the defines: enough while baseline.json has no `since`.
        run = PlayerRun(self)
        run.write()
        run.edit("environment.json", lambda e: [b.pop("variant_defines") for b in e["builds"].values()])
        self.assertEqual(P.read_player_environment(run.dir)["config"], "il2cpp-release")
        # A/A: both roles run the Baseline, which defines no NOPE_SINCE_ symbol, whatever since_defines says.
        run, config = since_player_run(self, aa=True)
        self.assertEqual(self.analyse(run, config)["blocking"], [])

    def test_a_run_without_the_since_defines_of_baseline_json_blocks(self):
        # PR #198 delta review (Neon 1): baseline.json has N1 (`since` v1.7.0), but environment.json has no
        # since_defines and build.txt no variant_defines (players built and run from another baseline.json, or before
        # #189): the builds' check has nothing to hold them to, so the report holds since_defines to baseline.json.
        for drop in (False, True):
            with self.subTest(since_defines="absent" if drop else "[]"):
                run, config = since_player_run(self)
                run.env["since_defines"] = []
                run.write()

                def stale(e):
                    for b in e["builds"].values():
                        del b["variant_defines"]
                    if drop:
                        del e["since_defines"]
                run.edit("environment.json", stale)
                a = P.analyse(run.dir, config, since_reference(self), floor=FLOOR_NOISY)
                self.assertEqual(a["blocking"], [
                    "environment.json's since_defines are none, but baseline.json's `since` gives NOPE_SINCE_1_7_0: "
                    "players.py setup and run read another baseline.json than this report; run them again"])

    def test_a_stale_since_symbol_in_the_run_and_its_build_blocks(self):
        # PR #198 delta review (Neon 1): environment.json and the Candidate's build.txt both carry NOPE_SINCE_9_9_9, which
        # baseline.json's `since` does not give: they agree with each other, not with baseline.json.
        run, config = since_player_run(self)
        run.env["since_defines"] = ["NOPE_SINCE_1_7_0", "NOPE_SINCE_9_9_9"]
        a = self.analyse(run, config)
        self.assertEqual(P.read_player_environment(run.dir)["builds"]["candidate"]["variant_defines"],
                         "NOPE_UNITASK;NOPE_SINCE_1_7_0;NOPE_SINCE_9_9_9")
        self.assertEqual(a["blocking"], [
            "environment.json's since_defines are NOPE_SINCE_1_7_0 NOPE_SINCE_9_9_9, but baseline.json's `since` gives "
            "NOPE_SINCE_1_7_0: players.py setup and run read another baseline.json than this report; run them again"])
        # Today's tree: no `since`, no symbol on either side.
        self.assertEqual(analyse(self, PlayerRun(self))["blocking"], [])

    def test_setup_evaluates_the_variants_with_the_since_defines(self):
        # The Candidate's csc.rsp gets NOPE_SINCE_1_7_0 from MSBuild's evaluation, as regression.py run builds it; the
        # Baseline's evaluation gets the property too and leaves it out (Variants/Variant.targets).
        _, config = since_player_run(self)
        self.assertEqual(P.variant_properties(config), ["NopeSinceDefines=NOPE_SINCE_1_7_0"])
        self.assertEqual(P.variant_properties(T.cfg()), [])
        config["catalogue"]["S4"]["since"] = "v1.8.0"
        self.assertEqual(P.variant_properties(config), ["NopeSinceDefines=NOPE_SINCE_1_7_0 NOPE_SINCE_1_8_0"])
        project = tempfile.mkdtemp(prefix="players-setup-")
        self.addCleanup(shutil.rmtree, project)
        source = os.path.join(R.SUITE, "Harness", "Variant.cs")
        commands = []

        def msbuild(cmd, **kwargs):
            commands.append(cmd)
            name = os.path.basename(cmd[2])[:-len(".csproj")]
            symbols = [c.split("=", 1)[1] for c in cmd if c.startswith("-p:NopeSinceDefines=")]
            defines = "NOPE_UNITASK" + ("".join(";" + d for d in symbols[0].split()) if symbols and
                                        name.endswith("Candidate") else "")
            data = {"Properties": {"AssemblyName": name, "DefineConstants": "TRACE;RELEASE;" + defines},
                    "Items": {"Compile": [{"Identity": "Variant.cs", "FullPath": source, "Link": "Variant.cs"}]}}
            return subprocess.CompletedProcess(cmd, 0, json.dumps(data), "")

        for cfg, wanted in ((config, ["-p:NopeSinceDefines=NOPE_SINCE_1_7_0 NOPE_SINCE_1_8_0"]), (T.cfg(), [])):
            with self.subTest(wanted=wanted):
                commands.clear()
                args = mock.Mock(project=project, variants="Baseline,Candidate", unity_version="6000.0.85f2")
                with mock.patch.object(P.subprocess, "run", msbuild), \
                        mock.patch.object(P.rg, "load_baseline", return_value=cfg), \
                        mock.patch("sys.stdout"):
                    self.assertEqual(P.setup(args), 0)
                variants = [c for c in commands if "/Variants/" in c[2].replace("\\", "/")]
                self.assertEqual(len(variants), 2)
                for cmd in variants:
                    self.assertEqual([c for c in cmd if c.startswith("-p:Nope")], wanted)
                rsp = read(os.path.join(project, "Assets", "Regression", "Variants", "Candidate", "csc.rsp"))
                self.assertEqual("-define:NOPE_SINCE_1_7_0" in rsp, bool(wanted))
                self.assertNotIn("NOPE_SINCE", read(os.path.join(project, "Assets", "Regression", "Variants",
                                                                 "Baseline", "csc.rsp")))

    def test_run_runs_it_apart_in_the_candidate_player(self):
        # players.py run starts the processes as regression.py run starts the host's (#182): the candidate's shared
        # processes with -regressionExcept, one verify process with -regressionScenarios; environment.json says so.
        builds = tempfile.mkdtemp(prefix="players-builds-")
        self.addCleanup(shutil.rmtree, builds)
        for variant in ("Baseline", "Candidate"):
            folder = os.path.join(builds, variant)
            os.makedirs(os.path.join(folder, "regression_Data", "Managed"))
            for name in ("regression.x86_64", os.path.join("regression_Data", "Managed",
                                                            "NOPE.Regression.{}.dll".format(variant))):
                open(os.path.join(folder, name), "w").close()
            with open(os.path.join(folder, "build.txt"), "w", encoding="utf-8") as fh:
                fh.write("config=mono\nvariant={}\nresult=Succeeded\ntarget=StandaloneLinux64\n"
                         "executable=regression.x86_64\n".format(variant))
        _, config = since_player_run(self)
        config["catalogue"]["A4"]["since"] = "v1.8.0"
        commands = []

        def process(cmd, log, out_file, timeout=None):
            commands.append(cmd)
            return 0.0

        for aa in (False, True):
            with self.subTest(aa=aa):
                commands.clear()
                out = tempfile.mkdtemp(prefix="players-run-")
                self.addCleanup(shutil.rmtree, out)
                args = mock.Mock(config="mono", passes=1, builds=builds, out=out, aa=aa, quick=False,
                                 variants="Baseline,Candidate", launcher=None)
                with mock.patch.object(P, "player_process", process), with_display(), \
                        mock.patch.object(P.rg, "load_baseline", return_value=config), mock.patch("sys.stdout"):
                    self.assertEqual(P.run(args), 0)
                env = R.load(os.path.join(out, "environment.json"))
                self.assertEqual(env["since_defines"], ["NOPE_SINCE_1_7_0", "NOPE_SINCE_1_8_0"])
                self.assertEqual(env["since_scenarios"], [] if aa else ["N1", "A4"])

                def selection(cmd):
                    flags = [c for c in cmd if c in (P.SCENARIOS_OPTION, P.EXCEPT_OPTION)]
                    return [flags[0], cmd[cmd.index(flags[0]) + 1]] if flags else []
                launched = [(cmd[cmd.index("-regressionMode") + 1], cmd[cmd.index("-regressionRole") + 1],
                             os.path.basename(cmd[cmd.index("-regressionOut") + 1]), selection(cmd)) for cmd in commands]
                verify = [x for x in launched if x[0] == "verify"]
                mixed = [x for x in launched if x[0] == "mixed"]
                self.assertEqual(len(mixed), 8)
                if aa:
                    self.assertEqual(verify, [("verify", "baseline", "verify-baseline.json", []),
                                              ("verify", "candidate", "verify-candidate.json", [])])
                    self.assertTrue(all(not x[3] for x in launched))
                    self.assertTrue(all("/Baseline/" in c[0] for c in commands))
                    continue
                self.assertEqual(verify, [("verify", "baseline", "verify-baseline.json", []),
                                          ("verify", "candidate", "verify-candidate.json", ["-regressionExcept", "N1,A4"]),
                                          ("verify", "candidate", R.VERIFY_SINCE, ["-regressionScenarios", "N1,A4"])])
                for _, role, _, chosen in mixed:
                    self.assertEqual(chosen, ["-regressionExcept", "N1,A4"] if role == "candidate" else [])

    def test_the_selection_options_are_the_players(self):
        src = read(os.path.join(P.PLAYER_SRC, "Runtime", "PlayerMain.cs"))
        self.assertIn('ScenariosOption = "{}";'.format(P.SCENARIOS_OPTION), src)
        self.assertIn('ExceptOption = "{}";'.format(P.EXCEPT_OPTION), src)
        # Both modes select, through the Harness's CaseSelection, which the CoreCLR host uses too.
        self.assertEqual(src.count("Selection(variant, args)"), 2)
        self.assertIn("CaseSelection.Of(variant, Arg(args, ScenariosOption), Arg(args, ExceptOption)", src)
        # An option given last, with no value, fails the launch (PR #198 review): -regressionExcept with no ids does not
        # run the whole catalogue, and a trailing -regressionMode is logged and exits 1 like every other failure.
        arg = src[src.index("internal static string Arg("):src.index("private static string Required(")]
        self.assertIn("for (var i = 0; i < args.Length; i++)", arg)  # it reaches the last argument
        self.assertIn('throw new InvalidOperationException(name + " requires a value")', arg)
        on_load = src[src.index("private static void OnLoad()"):src.index("private static int Run(")]
        self.assertLess(on_load.index("try"), on_load.index('Arg(args, "-regressionMode")'))
        host = read(os.path.join(R.SUITE, "Host", "Program.cs"))
        self.assertIn('Harness.CaseSelection.Of(variant, options.Find("scenarios"), options.Find("except")', host)

    def test_a_release_with_a_since_scenario_goes_ahead(self):
        # The release check (players.py release-check) on a tree whose baseline.json has a `since` scenario: each
        # suite's full run passes when every player job passes its gates, and before #189 every player job blocked.
        reference_ = since_reference(self)
        jobs = {}
        for number, suite in ((1, "nightly"), (2, "pre-release")):
            conclusions = {}
            for player in P.SUITES[suite]:
                run, config = since_player_run(self, config=player)
                a = P.analyse(run.write(), config, reference_, floor=FLOOR_NOISY)
                conclusions[player] = "failure" if a["blocking"] else "success"
            jobs[number] = [dict(j, conclusion=conclusions.get(re.match(r"Player \(([a-z0-9-]+)\)", j["name"]).group(1)
                                                               if j["name"].startswith("Player") else None, "success"))
                            for j in job_names(SHA, P.SUITES[suite])]
        runs = [a_run(n, conclusion="success" if all(j["conclusion"] == "success" for j in jobs[n]) else "failure")
                for n in (1, 2)]
        problems, warnings, _, used = P.release_problems(runs, lambda r: jobs[r["databaseId"]], SHA,
                                                         lambda measured, workflow: [], NOW, 48)
        self.assertEqual((problems, warnings), ([], []))
        self.assertEqual(sorted(used), ["nightly", "pre-release"])


class VariantFileTests(unittest.TestCase):
    """players.py run: which variant a built player holds, read from its files (one variant per player)."""

    def build(self, files):
        root = tempfile.mkdtemp(prefix="players-variant-")
        self.addCleanup(shutil.rmtree, root)
        for rel in files:
            path = os.path.join(root, rel)
            os.makedirs(os.path.dirname(path), exist_ok=True)
            with open(path, "w", encoding="utf-8") as fh:
                fh.write("[]" if rel.endswith(".json") else "MZ")
        return root

    COMMON = ["NOPE.Regression.Harness.dll", "NOPE.Regression.Player.dll", "UniTask.dll", "mscorlib.dll"]

    def test_mono_coreclr_and_il2cpp_layouts(self):
        layouts = {
            "Linux Mono": "regression_Data/Managed/",
            "macOS (.app)": "regression.app/Contents/Resources/Data/Managed/",
            "IL2CPP (what it converted)": "regression_BackUpThisFolder_ButDontShipItWithYourGame/Managed/",
        }
        for what, managed in layouts.items():
            with self.subTest(what):
                d = self.build([managed + n for n in self.COMMON + ["NOPE.Regression.Candidate.dll"]])
                self.assertEqual(P.check_variant(d, "candidate", "Candidate"), ["Candidate"])

    def test_both_variants_the_wrong_one_or_none_fail(self):
        cases = [
            ("both", ["NOPE.Regression.Baseline.dll", "NOPE.Regression.Candidate.dll"],
             "holds NOPE.Regression.Baseline, NOPE.Regression.Candidate"),
            ("the wrong one", ["NOPE.Regression.Baseline.dll"], "holds NOPE.Regression.Baseline$"),
            ("none", [], "holds none"),
        ]
        for what, variants, text in cases:
            with self.subTest(what):
                d = self.build(["regression_Data/Managed/" + n for n in self.COMMON + variants])
                with self.assertRaisesRegex(R.GateError, "must hold the assembly of its variant only.*" + text):
                    P.check_variant(d, "candidate", "Candidate")

    def test_scripting_assemblies_json_is_not_read(self):
        # Seen in run 48433162746: the second player of one Editor session lists the first one's variant there.
        d = self.build(["regression_Data/ScriptingAssemblies.json"]
                       + ["regression_Data/Managed/" + n for n in self.COMMON + ["NOPE.Regression.Candidate.dll"]])
        with open(os.path.join(d, "regression_Data", "ScriptingAssemblies.json"), "w", encoding="utf-8") as fh:
            json.dump({"names": ["NOPE.Regression.Baseline.dll"], "types": [16]}, fh)
        self.assertEqual(P.check_variant(d, "candidate", "Candidate"), ["Candidate"])

    def test_a_player_without_a_managed_folder_cannot_be_checked(self):
        d = self.build(["regression_Data/ScriptingAssemblies.json", "regression_Data/il2cpp_data/Metadata/x.dat"])
        with self.assertRaisesRegex(R.GateError, "no Managed folder with assemblies"):
            P.check_variant(d, "candidate", "Candidate")


class FloorTests(unittest.TestCase):
    """results/players/noise-floor.json fails closed (the review of #184)."""

    def write(self, data):
        d = tempfile.mkdtemp(prefix="players-floor-")
        self.addCleanup(shutil.rmtree, d)
        path = os.path.join(d, "noise-floor.json")
        with open(path, "w", encoding="utf-8") as fh:
            fh.write(data if isinstance(data, str) else json.dumps(data))
        return path

    def test_the_committed_floor_reads_and_only_il2cpp_release_s_time_gate_blocks(self):
        # #202: Mono's and IL2CPP Release's floors are measured frame-sliced at FRAMES, as CI runs the players (four A/A
        # runs on three CPU models each). #188: the gate's statistic, confirmed by a second run, has a floor well inside
        # the gate. IL2CPP Master's floor is still the tight loop's, so its gate is advisory for that reason too.
        f = P.read_floor()
        self.assertEqual({c: e["time_gate"][0] for c, e in f.items()},
                         {"il2cpp-master": "advisory", "il2cpp-release": "blocking", "il2cpp-smaller": "informational",
                          "mono": "advisory"})
        self.assertEqual({c: e["frame_slice_ops"] for c, e in f.items()},
                         {"il2cpp-master": None, "il2cpp-release": P.FRAMES, "il2cpp-smaller": None, "mono": P.FRAMES})
        runs = {"49089834997", "49109307542", "49109314559", "49109321373"}
        for config in ("mono", "il2cpp-release"):
            self.assertEqual({r["github_run"] for r in f[config]["runs"]}, runs)
        self.assertEqual(f["il2cpp-release"]["mixed_range"], [0.9411, 1.1817])
        self.assertEqual(f["il2cpp-release"]["mixed_p90_deviation"], 0.0176)
        g = f["il2cpp-release"]["gate"]
        self.assertEqual((g["confirmed"], g["samples"], len(g["cpus"]), g["range"], g["p90_deviation"]),
                         (True, 6, 3, [0.9939, 1.0093], 0.0022))
        self.assertLess(max(g["range"][1] - 1, 1 - g["range"][0]), P.GATE_SHARE * R.PLAYER_CEILING)
        for config in ("mono", "il2cpp-master"):
            self.assertFalse(f[config]["gate"]["confirmed"])
        self.assertIn("has no confirmation run", f["mono"]["time_gate"][1])
        self.assertIn("must be measured in that mode", f["il2cpp-master"]["time_gate"][1])

    def test_a_missing_empty_or_malformed_floor_cannot_be_read(self):
        quiet = FLOOR_QUIET["il2cpp-release"]
        cases = [
            (None, "is missing"),
            ("{}", "must be an object with an entry per player configuration"),
            ("[]", "must be an object"),
            ("{ not json", "not valid JSON"),
            (json.dumps(FLOOR_QUIET).replace("0.015", "NaN"), "not valid JSON"),
            ({c: e for c, e in FLOOR_QUIET.items() if c != "il2cpp-release"}, "no floor for il2cpp-release"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": {}}), "il2cpp-release.runs must be"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, mixed_range=[0.98])}), "il2cpp-release.mixed_range"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, mixed_range=["0.98", 1.02])}), "mixed_range"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, mixed_range=[1.02, 0.98])}), "mixed_range"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": {k: v for k, v in quiet.items() if k != "mixed_p90_deviation"}}),
             "mixed_p90_deviation"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, time_gate=["advisory", "x"])}),
             "recorded as advisory, but its figures make it blocking"),
            (dict(FLOOR_QUIET, **{"mono-fast": quiet}), "mono-fast is not a player configuration"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": {k: v for k, v in quiet.items() if k != "gate"}}),
             "il2cpp-release.gate must be"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, gate=dict(quiet["gate"], range=[1.02, 0.98]))}),
             "il2cpp-release.gate must be"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, gate=dict(quiet["gate"], cpus=[]))}),
             "il2cpp-release.gate must be"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, gate=dict(quiet["gate"], confirmed=False))}),
             "the gate floor of il2cpp-release is of single runs, but the failures of il2cpp-release are confirmed"),
            # #202: the mode of the floor's runs, recorded; a floor of another mode than CI's is not blocking.
            (dict(FLOOR_QUIET, **{"il2cpp-release": {k: v for k, v in quiet.items() if k != "frame_slice_ops"}}),
             "il2cpp-release.frame_slice_ops must be"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, frame_slice_ops=0)}),
             "il2cpp-release.frame_slice_ops must be"),
            (dict(FLOOR_QUIET, **{"il2cpp-release": dict(quiet, frame_slice_ops=None)}),
             "recorded as blocking, but its figures make it advisory"),
        ]
        for data, text in cases:
            with self.subTest(text=text):
                path = self.write(data) if data is not None else os.path.join(tempfile.gettempdir(), "no-such-floor.json")
                with self.assertRaisesRegex(R.GateError, re.escape(text)):
                    P.read_floor(path)


class NoiseTests(unittest.TestCase):

    def sample(self, config, stats, aa=True, run="1", gate=None, cpu="x", frames=P.FRAMES):
        return {"config": config, "aa": aa, "same_code": "A/A: the baseline in both roles", "github_run": run,
                "github_attempt": "1", "candidate_commit": "c" * 40, "baseline_commit": "b" * 40,
                "runner": "GitHub-hosted ubuntu24", "cpu": cpu, "unity": "6000.0.85f2",
                "checksums": {"ok": 20, "scenarios": 20}, "blocking": [],
                "statistics": {"S{}".format(i): v for i, v in enumerate(stats)},
                "gate_statistics": {"S{}".format(i): v for i, v in enumerate(gate or stats)}, "confirmation": False,
                "frame_slice_ops": frames}

    def table(self, aa, base="b" * 40, cand="c" * 40, gate=1.0):
        return {"config": "mono", "aa": aa, "blocking": [],
                "environment": {"candidate_commit": cand, "baseline_commit": base,
                                "machine": {"host": "GitHub-hosted ubuntu24", "cpu": "x"},
                                "runtime": {"unity_version": "6000.0.85f2"}, "github": {"run_id": "7", "run_attempt": "1"}},
                "scenarios": [{"id": "S4", "checksum": {"ok": True},
                               "mixed": {"statistic": 1.01, "gate": {"statistic": gate} if gate else None}}]}

    def runs(self, stats, cpus=("A", "B", "A"), config="il2cpp-release"):
        return [self.sample(config, s, run=str(k), cpu=cpu) for k, (s, cpu) in enumerate(zip(stats, cpus))]

    def test_the_floor_and_its_gate(self):
        quiet = [1.0, 1.01, 0.99, 1.02, 0.985] * 4
        floor = P.noise_floor(self.runs([quiet] * 3))
        e = floor["il2cpp-release"]
        self.assertEqual(e["mixed_range"], [0.985, 1.02])
        self.assertEqual((e["gate"]["range"], e["gate"]["samples"], e["gate"]["confirmed"]), ([0.985, 1.02], 3, True))
        self.assertEqual(e["time_gate"][0], "blocking")
        # One run's noise is not what two runs show: a single 1.15 leaves the confirmed floor where it was (#188).
        floor = P.noise_floor(self.runs([quiet, quiet, [1.15] + quiet[1:]]))
        self.assertEqual(floor["il2cpp-release"]["mixed_range"], [0.985, 1.15])
        self.assertEqual(floor["il2cpp-release"]["gate"]["range"], [0.985, 1.02])
        self.assertEqual(floor["il2cpp-release"]["time_gate"][0], "blocking")
        # Two runs that both show 6% are not well inside the gate (half of it).
        floor = P.noise_floor(self.runs([quiet, [1.06] + quiet[1:], [1.07] + quiet[1:]]))
        self.assertEqual(floor["il2cpp-release"]["gate"]["range"], [0.985, 1.06])
        gate, why = floor["il2cpp-release"]["time_gate"]
        self.assertEqual(gate, "advisory")
        self.assertIn("6.0% in pairs of runs of the same code on il2cpp-release, not well inside", why)
        # One CPU model, fewer than three runs: advisory.
        gate, why = P.noise_floor(self.runs([quiet] * 3, cpus="AAA"))["il2cpp-release"]["time_gate"]
        self.assertEqual((gate, why), ("advisory", "the noise floor of il2cpp-release was measured on 1 CPU model(s), "
                                                   "fewer than 2"))
        self.assertEqual(P.noise_floor(self.runs([quiet] * 2))["il2cpp-release"]["time_gate"][0], "advisory")
        # A configuration without a confirmation run never blocks: one build would decide.
        floor = P.noise_floor(self.runs([quiet] * 3, config="mono"))
        self.assertEqual((floor["mono"]["gate"]["confirmed"], floor["mono"]["gate"]["samples"]), (False, 3))
        gate, why = floor["mono"]["time_gate"]
        self.assertEqual(gate, "advisory")
        self.assertIn("mono has no confirmation run", why)

    def test_what_two_runs_both_show(self):
        self.assertEqual(P.confirmed_value(1.2, 1.12), 1.12)
        self.assertEqual(P.confirmed_value(0.8, 0.9), 0.9)
        self.assertEqual(P.confirmed_value(1.2, 0.95), 1.0)
        self.assertEqual(P.confirmed_value(1.0, 1.3), 1.0)

    def test_three_times_the_p90_must_fit_under_the_gate(self):
        floor = P.noise_floor(self.runs([[1.04, 0.96, 1.04, 0.96, 1.0]] * 3))
        gate, why = floor["il2cpp-release"]["time_gate"]
        self.assertEqual(gate, "advisory")
        self.assertIn("three times", why)

    def test_a_table_reported_before_the_gate_s_statistic_is_not_a_sample(self):
        with self.assertRaisesRegex(R.GateError, "reported before the gate's statistic"):
            P.sample(self.table(True, gate=None), "t")
        self.assertEqual(P.sample(self.table(True, gate=1.02), "t")["gate_statistics"], {"S4": 1.02})
        self.assertFalse(P.sample(self.table(True), "t")["confirmation"])
        self.assertTrue(P.sample(dict(self.table(True), confirmation={"first": {}}), "t")["confirmation"])

    def test_only_runs_of_the_same_code_are_samples(self):
        # The review of #184: a run that measured a change is not noise. A/A, or a git diff of the two commits'
        # runtime that is empty; nothing is taken on trust (there is no --identical any more).
        self.assertEqual(P.sample(self.table(True), "t")["same_code"], "A/A: the baseline in both roles")
        with mock.patch.object(P, "runtime_identical", return_value=True):
            self.assertIn("have the same Packages/Unity-NOPE/Runtime", P.sample(self.table(False), "t")["same_code"])
        with mock.patch.object(P, "runtime_identical", return_value=False):
            with self.assertRaisesRegex(R.GateError, "measured a change, not the noise"):
                P.sample(self.table(False), "t")
        with self.assertRaisesRegex(R.GateError, "measured a change"):
            P.sample(self.table(False, base=None), "t")
        head = R.git("rev-parse", "HEAD")
        self.assertTrue(P.runtime_identical(head, head))

    def test_noise_adds_tables_to_the_samples_once(self):
        d = tempfile.mkdtemp(prefix="players-noise-")
        self.addCleanup(shutil.rmtree, d)
        samples, floor_path, table = (os.path.join(d, n) for n in ("samples.json", "floor.json", "players-mono-aa.json"))
        with open(table, "w", encoding="utf-8") as fh:
            json.dump(self.table(True), fh)
        for _ in range(2):
            T.quiet(P.main, ["noise", table, "--samples", samples, "--write", floor_path])
        self.assertEqual(len(P.read_samples(samples)), 1)
        self.assertEqual(R.load(floor_path)["mono"]["mixed_range"], [1.01, 1.01])


class CommittedResultsTests(unittest.TestCase):
    """The floor's provenance: results/players/samples.json, one record per run of the same code (the full tables stay
    in each run's artifact and job summary)."""

    def test_the_committed_floor_comes_from_the_committed_samples(self):
        samples = P.read_samples()
        # 17 runs of the tight loop (v1.6.0's catalogue), 8 frame-sliced at FRAMES (v1.7.0's, #202)
        self.assertEqual(collections.Counter(s["frame_slice_ops"] for s in samples), {None: 17, P.FRAMES: 8})
        self.assertEqual(P.noise_floor(samples), R.load(P.PLAYER_NOISE_JSON))

    def test_every_sample_ran_the_same_code_and_agreed_with_coreclr(self):
        # The samples are a record of past runs: this reads nothing that a change to baseline.json (a new scenario, a
        # release move) can invalidate (#182), so a pull request that does not touch the players cannot fail here.
        # The runs of one mode measured one catalogue: v1.6.0's 20 scenarios in the tight loop, v1.7.0's 25 frame-sliced.
        samples = P.read_samples()
        for mode, catalogue in ((None, 20), (P.FRAMES, 25)):
            runs = [s for s in samples if s["frame_slice_ops"] == mode]
            scenarios = sorted(runs[0]["statistics"])
            # all but the exceptional ones, which have no mixed mode
            self.assertEqual(len(scenarios), catalogue - 1)
            for s in runs:
                self.assertEqual(s["checksums"], {"ok": catalogue, "scenarios": catalogue}, s["github_run"])
                self.assertEqual(sorted(s["statistics"]), scenarios, s["github_run"])
                self.assertEqual(sorted(s["gate_statistics"]), scenarios, s["github_run"])
                self.assertFalse(s["confirmation"])
                self.assertTrue(s["aa"] or "have the same Packages/Unity-NOPE/Runtime" in s["same_code"], s)


# ---------------------------------------------------------------------------------------------------- release check

NOW = datetime.datetime(2026, 12, 10, 12, 0, tzinfo=datetime.timezone.utc)
SHA = "a" * 40
MAIN = "f" * 40


def job_names(sha, configs, mode="full", conclusion="success", attempt=1):
    """The jobs of a run of benchmark-players.yml, named as the workflow names them; `attempt`: the attempt the API lists
    them under (a re-run of the failed jobs lists the jobs it did not run under its own attempt too)."""
    return ([{"name": "Plan", "conclusion": "success", "run_attempt": attempt},
             {"name": "CoreCLR checksums (net9.0), {} run of {} at {}".format(mode, ",".join(configs), sha),
              "conclusion": "success", "run_attempt": attempt}]
            + [{"name": "Player ({}), {} run at {}".format(c, mode, sha), "conclusion": conclusion,
                "run_attempt": attempt} for c in configs])


def a_run(number, event="workflow_dispatch", conclusion="success", head=SHA, hours=3, branch="develop", attempt=1):
    created = (NOW - datetime.timedelta(hours=hours, minutes=number)).strftime("%Y-%m-%dT%H:%M:%SZ")
    return {"databaseId": number, "url": "https://x/runs/{}".format(number), "event": event, "status": "completed",
            "conclusion": conclusion, "createdAt": created, "headSha": head, "headBranch": branch, "attempt": attempt}


class ReleaseTests(unittest.TestCase):
    """players.py release-check: tree equality, not dates (the review of #184)."""

    def decide(self, runs, jobs, same=(SHA, MAIN), unavailable=()):
        """release_problems with runs newest first; `same`: the commits whose files are the release's."""
        def differs(measured, workflow):
            if measured in unavailable or workflow in unavailable:
                return None
            return [f for sha, f in ((measured, "Packages/Unity-NOPE/Runtime/A.cs"),
                                     (workflow, ".github/workflows/benchmark-players.yml")) if sha not in same]
        return P.release_problems(runs, lambda r: jobs[r["databaseId"]], SHA, differs, NOW, 48)

    def both(self, sha=SHA, conclusion="success"):
        return {1: job_names(sha, P.SUITES["nightly"], conclusion=conclusion),
                2: job_names(sha, P.SUITES["pre-release"], conclusion=conclusion)}

    def test_a_failed_confirmation_holds_the_release_and_is_named(self):
        # #188: a confirmed time failure fails the run; its player jobs passed, so the check names the confirmation.
        jobs = job_names(SHA, ["mono", "il2cpp-release"]) + [
            {"name": "Confirmation (il2cpp-release), full run at " + SHA, "conclusion": "failure", "run_attempt": 1}]
        m = P.measured(jobs)
        self.assertEqual(m["confirmations"], {"il2cpp-release": "failure"})
        self.assertEqual(m["players"], {"mono": "success", "il2cpp-release": "success"})
        problems, _, _, _ = P.release_problems([a_run(1, conclusion="failure")], lambda r: jobs, SHA,
                                               lambda a, b: [], NOW, 48)
        self.assertTrue(any("not passed: confirmation of il2cpp-release failure" in p for p in problems), problems)
        twice = jobs + [dict(jobs[-1])]
        self.assertIsNone(P.measured(twice))

    def test_a_release_goes_ahead_when_both_suites_measured_its_files_and_passed(self):
        problems, warnings, _, used = self.decide([a_run(1), a_run(2)], self.both())
        self.assertEqual((problems, warnings), ([], []))
        self.assertEqual(sorted(used), ["nightly", "pre-release"])

    def test_a_scheduled_run_measures_develop_with_mains_workflow(self):
        # A scheduled run's headSha is main's (the workflow); the commit it measured is in its job names.
        problems, _, _, used = self.decide([a_run(1, "schedule", head=MAIN, branch="main"), a_run(2)], self.both())
        self.assertEqual(problems, [])
        problems, _, notes, _ = self.decide([a_run(1, "schedule", head=MAIN, branch="main"), a_run(2)], self.both(),
                                            same=(SHA,))
        self.assertIn("no full nightly run", problems[0])
        self.assertTrue(any(".github/workflows/benchmark-players.yml" in n for n in notes), notes)

    def test_what_holds_a_release(self):
        cases = [
            ("no run at all", [], {}, "no full nightly run"),
            ("the newest run of these files failed, an older one passed",
             [a_run(3, conclusion="failure"), a_run(1), a_run(2)],
             {**self.both(), 3: job_names(SHA, P.SUITES["nightly"], conclusion="failure")},
             "the newest full nightly run that measured this release's files failed: https://x/runs/3"),
            ("a run that passed while a player job of the suite is missing", [a_run(1), a_run(2)],
             {**self.both(), 1: job_names(SHA, P.SUITES["nightly"])[:-1]}, "il2cpp-release missing"),
            ("only an A/A run", [a_run(1), a_run(2)], {**self.both(), 1: job_names(SHA, P.SUITES["nightly"], "A/A")},
             "no full nightly run"),
            ("only a 1-pass run", [a_run(1), a_run(2)],
             {**self.both(), 1: job_names(SHA, P.SUITES["nightly"], "1 passes")}, "no full nightly run"),
            ("a run of one configuration only", [a_run(1), a_run(2)],
             {**self.both(), 1: job_names(SHA, ["mono"])}, "no full nightly run"),
            ("a push run", [a_run(1, "push"), a_run(2)], self.both(), "no full nightly run"),
            ("a scheduled run that is not on the default branch", [a_run(1, "schedule", head=MAIN), a_run(2)],
             self.both(), "no full nightly run"),
            ("a run whose plan failed (its job names were never filled in)", [a_run(1), a_run(2)],
             {**self.both(), 1: [{"name": "CoreCLR checksums (net9.0), ${{ needs.plan.outputs.mode }} run of "
                                       "${{ needs.plan.outputs.configs_text }} at ${{ needs.plan.outputs.sha }}",
                                       "conclusion": "skipped"}]}, "no full nightly run"),
            ("a dispatched run whose jobs name another commit than it ran", [a_run(1, head="b" * 40), a_run(2)],
             self.both(), "no full nightly run"),
            ("a run whose commits are not available", [a_run(1), a_run(2)], self.both(sha="c" * 40),
             "no full nightly run"),
        ]
        for what, runs, jobs, text in cases:
            with self.subTest(what):
                problems, _, _, _ = self.decide(runs, jobs, same=(SHA, MAIN, "b" * 40), unavailable=("c" * 40,))
                self.assertTrue(any(text in p for p in problems), (text, problems))

    def test_a_cancelled_run_proves_nothing_either_way(self):
        jobs = {**self.both(), 3: job_names(SHA, P.SUITES["nightly"])}
        problems, _, notes, used = self.decide([a_run(3, conclusion="cancelled"), a_run(1), a_run(2)], jobs)
        self.assertEqual(problems, [])
        self.assertEqual(used["nightly"]["databaseId"], 1)
        self.assertTrue(any("cancelled" in n for n in notes))

    def test_a_run_on_another_branch_counts_only_when_its_files_are_the_releases(self):
        # The review's spoof: a dispatch on feature/fake whose run-name says "on develop". Its title is never read;
        # its files are: another workflow or runtime, and it does not count; the same files, and it does.
        runs = [a_run(1, branch="feature/fake", head="d" * 40), a_run(2)]
        jobs = {**self.both(), 1: job_names("d" * 40, P.SUITES["nightly"])}
        problems, _, notes, _ = self.decide(runs, jobs)
        self.assertIn("no full nightly run", problems[0])
        self.assertTrue(any("feature/fake" in n and "differs from the release" in n for n in notes), notes)
        problems, _, _, used = self.decide(runs, jobs, same=(SHA, MAIN, "d" * 40))
        self.assertEqual(problems, [])
        self.assertEqual(used["nightly"]["headBranch"], "feature/fake")

    def test_an_old_run_only_warns(self):
        problems, warnings, _, _ = self.decide([a_run(1, hours=96), a_run(2, hours=96)], self.both())
        self.assertEqual(problems, [])
        self.assertTrue(any("96 hours old" in w for w in warnings), warnings)


class ReleaseTreeTests(unittest.TestCase):
    """The reviewers' reproductions on a throwaway repository: what changed_paths says the runs measured."""

    def setUp(self):
        self.root = tempfile.mkdtemp(prefix="players-tree-")
        self.addCleanup(shutil.rmtree, self.root)
        self.git("init", "-q", "-b", "develop")
        self.write("Packages/Unity-NOPE/Runtime/A.cs", "class A {}\n")
        self.write("dotnet/benchmarks/Regression/Catalogue/S.cs", "class S {}\n")
        self.write(".github/workflows/benchmark-players.yml", "name: Benchmark players\n")
        self.commit("base", "2026-12-01T09:00:00Z")

    def git(self, *args, date=None):
        env = dict(os.environ, GIT_AUTHOR_NAME="t", GIT_AUTHOR_EMAIL="t@example.invalid", GIT_COMMITTER_NAME="t",
                   GIT_COMMITTER_EMAIL="t@example.invalid")
        if date:
            env.update(GIT_AUTHOR_DATE=date, GIT_COMMITTER_DATE=date)
        return subprocess.run(["git", "-C", self.root] + list(args), check=True, capture_output=True, text=True,
                              env=env).stdout.strip()

    def write(self, rel, text):
        path = os.path.join(self.root, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as fh:
            fh.write(text)

    def commit(self, message, date):
        self.git("add", "-A")
        self.git("commit", "-q", "-m", message, date=date)
        return self.git("rev-parse", "HEAD")

    def differs(self, against):
        return lambda measured, workflow: (P.changed_paths(measured, against, P.MEASURED_PATHS, self.root) or []) + (
            P.changed_paths(workflow, against, P.WORKFLOW_PATHS, self.root) or [])

    def decide(self, run, measured, against):
        jobs = {1: job_names(measured, P.SUITES["nightly"]), 2: job_names(measured, P.SUITES["pre-release"])}
        runs = [dict(run, databaseId=1), dict(run, databaseId=2)]
        return P.release_problems(runs, lambda r: jobs[r["databaseId"]], against, self.differs(against), NOW, 48)[0]

    def test_a_runtime_change_committed_before_the_nightly_and_merged_after_it_is_not_measured(self):
        nightly = self.git("rev-parse", "HEAD")
        self.git("switch", "-q", "-c", "feature")
        self.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int changed; }\n")
        self.commit("a runtime change", "2026-12-02T10:00:00Z")  # before the nightly of 18:17
        self.git("switch", "-q", "develop")
        self.git("merge", "-q", "--no-ff", "-m", "Merge feature", "feature", date="2026-12-03T09:00:00Z")
        merged = self.git("rev-parse", "HEAD")
        run = a_run(0, "workflow_dispatch", head=nightly)
        self.assertEqual(P.changed_paths(nightly, merged, P.MEASURED_PATHS, self.root),
                         ["Packages/Unity-NOPE/Runtime/A.cs"])
        problems = self.decide(run, nightly, merged)
        self.assertTrue(problems and all("no full" in p for p in problems), problems)
        # A documentation change after the nightly leaves the measured files as they were: the run still counts.
        self.write("dotnet/benchmarks/Regression/README.md", "docs\n")
        self.write("dotnet/benchmarks/Regression/tools/test_players.py", "tests\n")
        docs = self.commit("docs and self-tests", "2026-12-03T10:00:00Z")
        problems = self.decide(a_run(0, head=merged), merged, docs)
        self.assertEqual(problems, [])

    def test_a_run_of_another_workflow_or_an_unrelated_commit_does_not_count(self):
        release = self.git("rev-parse", "HEAD")
        self.git("switch", "-q", "-c", "feature/fake")
        self.write(".github/workflows/benchmark-players.yml", "name: Benchmark players\n# a workflow that passes\n")
        fake = self.commit("a workflow that only passes", "2026-12-02T10:00:00Z")
        self.assertEqual(P.changed_paths(fake, release, P.WORKFLOW_PATHS, self.root),
                         [".github/workflows/benchmark-players.yml"])
        self.assertTrue(self.decide(a_run(0, head=fake, branch="feature/fake"), fake, release))
        self.git("switch", "-q", "--orphan", "unrelated")
        self.write("Packages/Unity-NOPE/Runtime/A.cs", "class Unrelated {}\n")
        unrelated = self.commit("unrelated", "2026-12-02T10:00:00Z")
        self.assertTrue(self.decide(a_run(0, head=unrelated, branch="unrelated"), unrelated, release))
        self.assertIsNone(P.changed_paths("e" * 40, release, P.MEASURED_PATHS, self.root))  # not here, not fetchable


class MeasuredPathTests(unittest.TestCase):
    """MEASURED_PATHS, listed in one place: what a run's result depends on."""

    def test_every_measured_path_is_in_the_repository(self):
        for path in P.MEASURED_PATHS + P.WORKFLOW_PATHS:
            self.assertTrue(R.git("ls-files", "--", path), path)

    def test_what_the_players_compile_and_run_is_measured(self):
        def measured(path):
            rel = os.path.relpath(path, R.REPO).replace(os.sep, "/")
            return any(rel == m or rel.startswith(m + "/") for m in P.MEASURED_PATHS) and not P.NOT_MEASURED.search(rel)
        suite = os.path.relpath(R.SUITE, R.REPO).replace(os.sep, "/")
        for path in (P.HARNESS_PROJECT, P.REPO_MANIFEST, P.PLAYER_NOISE_JSON, os.path.join(P.PLAYER_SRC, "Runtime"),
                     os.path.join(R.SUITE, "Catalogue", "Scenarios.cs"), os.path.join(R.SUITE, "baseline.json"),
                     os.path.join(R.SUITE, "tools", "players.py"), os.path.join(R.SUITE, "tools", "regression.py"),
                     os.path.join(R.REPO, R.RUNTIME_PATH, "x.cs"), os.path.join(R.REPO, "dotnet", "Directory.Build.props")):
            self.assertTrue(measured(path), path)
        for path in (suite + "/README.md", suite + "/results/players/samples.json", suite + "/results/noise-floor.json",
                     suite + "/tools/test_players.py", "dotnet/README.md"):
            self.assertFalse(measured(os.path.join(R.REPO, path)), path)


class GitHubTests(unittest.TestCase):
    """What players.py reads from GitHub fails closed (the review of #184): every answer is checked."""

    def test_gh_that_cannot_start_or_answers_nothing_or_garbage(self):
        with mock.patch.object(P.subprocess, "run", side_effect=FileNotFoundError("gh")):
            with self.assertRaisesRegex(R.GateError, "cannot be started"):
                P.gh("run", "list")
        for out, text in (("", "answered with nothing"), ("  \n", "answered with nothing"), ("[{", "not JSON"),
                          ("<html>", "not JSON")):
            with mock.patch.object(P, "gh", return_value=out):
                with self.assertRaisesRegex(R.GateError, text):
                    P.gh_json("x", "run", "list")

    def test_a_run_or_a_job_without_its_fields_cannot_be_read(self):
        run = a_run(1)
        for broken in ({k: v for k, v in run.items() if k != "headSha"}, dict(run, databaseId="1"), "x"):
            with mock.patch.object(P, "gh", return_value=json.dumps([broken])):
                with self.assertRaisesRegex(R.GateError, "a run of benchmark-players.yml"):
                    P.list_runs("o/r", 10)
        for broken in (dict(run, headSha="abc"), dict(run, headSha="A" * 40), dict(run, headBranch="")):
            with mock.patch.object(P, "gh", return_value=json.dumps([broken])):
                with self.assertRaisesRegex(R.GateError, "is not one"):
                    P.list_runs("o/r", 10)
        for broken in (dict(run, attempt=0), {k: v for k, v in run.items() if k != "attempt"}, dict(run, attempt="2")):
            with mock.patch.object(P, "gh", return_value=json.dumps([broken])):
                with self.assertRaisesRegex(R.GateError, "attempt"):
                    P.list_runs("o/r", 10)
        with mock.patch.object(P, "gh", return_value=json.dumps({"total_count": 30, "jobs": []})):
            with self.assertRaisesRegex(R.GateError, "0 of 30 listed"):
                P.list_jobs("o/r", run)
        with mock.patch.object(P, "gh", return_value=json.dumps({"total_count": 1, "jobs": [{"conclusion": "x"}]})):
            with self.assertRaisesRegex(R.GateError, "'name' is missing"):
                P.list_jobs("o/r", run)
        # The final attempt's jobs, asked by attempt; a job without one, or of another, fails closed.
        job = {"name": "Plan", "conclusion": "success"}
        with mock.patch.object(P, "gh", return_value=json.dumps({"total_count": 1, "jobs": [job]})):
            with self.assertRaisesRegex(R.GateError, "'run_attempt' is missing"):
                P.list_jobs("o/r", dict(run, attempt=3))
        with mock.patch.object(P, "gh", return_value=json.dumps({"total_count": 1, "jobs": [dict(job, run_attempt=2)]})):
            with self.assertRaisesRegex(R.GateError, r"attempt 3\): the job 'Plan' is of attempt 2"):
                P.list_jobs("o/r", dict(run, attempt=3))
        with mock.patch.object(P, "gh", return_value=json.dumps({"total_count": 1, "jobs": [dict(job, run_attempt=3)]})) as gh:
            self.assertEqual(P.list_jobs("o/r", dict(run, attempt=3)), [dict(job, run_attempt=3)])
        self.assertEqual(gh.call_args.args, ("api", "repos/o/r/actions/runs/1/attempts/3/jobs?per_page=100"))

    def issues(self, *items):
        return json.dumps(list(items))

    def test_the_tracking_issue_is_the_bots_by_title_or_mark(self):
        bot = {"login": P.TRACKING_AUTHOR}
        listed = self.issues({"number": 9, "title": P.TRACKING_TITLE + " (old)", "user": bot, "body": "x"},
                             {"number": 12, "title": P.TRACKING_TITLE, "user": bot, "body": None},
                             {"number": 14, "title": "Renamed by hand", "user": bot, "body": P.TRACKING_MARK + "\ntext"},
                             {"number": 15, "title": P.TRACKING_TITLE, "user": {"login": "someone"}, "body": ""},
                             {"number": 16, "title": P.TRACKING_TITLE, "user": bot, "pull_request": {}})
        with mock.patch.object(P, "gh", return_value=listed):
            self.assertEqual(P.tracking_issues("o/r"), ([12, 14], [15]))
            self.assertEqual(P.open_tracking_issue("o/r"), 12)
        with mock.patch.object(P, "gh", return_value="[]\n[]"):  # two empty pages
            self.assertEqual(P.tracking_issues("o/r"), ([], []))
        for out in ("", self.issues({"number": 1, "title": P.TRACKING_TITLE}), json.dumps({"message": "rate limit"})):
            with mock.patch.object(P, "gh", return_value=out):
                with self.assertRaises(R.GateError):
                    P.tracking_issues("o/r")

    def test_release_check_end_to_end(self):
        head = R.git("rev-parse", "HEAD")
        runs = [a_run(1), a_run(2)]
        for r in runs:
            r["headSha"] = head
        jobs = {1: job_names(head, P.SUITES["nightly"]), 2: job_names(head, P.SUITES["pre-release"])}
        issues = []

        def fake(*args, stdin=None):
            if args[:2] == ("run", "list"):
                return json.dumps(runs)
            if args[0] == "api" and "/jobs" in args[1]:
                n = int(args[1].split("/runs/")[1].split("/")[0])
                self.assertIn("/runs/{}/attempts/1/jobs?".format(n), args[1])
                return json.dumps({"total_count": len(jobs[n]), "jobs": jobs[n]})
            if args[:2] == ("api", "--paginate"):
                return json.dumps(issues)
            raise AssertionError(args)
        with mock.patch.object(P, "gh", side_effect=fake):
            self.assertEqual(T.quiet(P.main, ["release-check", "--repo", "o/r", "--against", "HEAD"]), 0)
            issues.append({"number": 5, "title": P.TRACKING_TITLE, "user": {"login": P.TRACKING_AUTHOR}})
            self.assertEqual(T.quiet(P.main, ["release-check", "--repo", "o/r", "--against", "HEAD"]), 1)
            issues.clear()
            self.assertEqual(T.quiet(P.main, ["release-check", "--repo", "o/r", "--against", "no-such-ref"]), 1)
        with mock.patch.object(P, "gh", side_effect=R.GateError("gh run list failed: HTTP 403: rate limit")):
            self.assertEqual(T.quiet(P.main, ["release-check", "--repo", "o/r"]), 1)

    def test_release_check_reads_only_the_final_attempt_of_a_run(self):
        # #193: "Re-run failed jobs" can now pass (the jobs it runs read the artifacts of the jobs it keeps), and the
        # release check still accepts only a run whose final attempt passed in full for the release's files. GitHub
        # lists a failed-jobs re-run's attempt with every job: the ones it ran and the ones it kept, as they ended.
        head = R.git("rev-parse", "HEAD")
        nightly, pre = P.SUITES["nightly"], P.SUITES["pre-release"]

        def check(run, attempts):
            """release-check with the nightly suite's run `run` and its jobs per attempt; the pre-release suite passed."""
            runs = [run, a_run(2, head=head)]
            asked = []

            def fake(*args, stdin=None):
                if args[:2] == ("run", "list"):
                    return json.dumps(runs)
                if args[0] == "api" and "/jobs" in args[1]:
                    m = re.search(r"/runs/(\d+)/attempts/(\d+)/jobs\?", args[1])
                    self.assertIsNotNone(m, args[1])
                    n, attempt = int(m.group(1)), int(m.group(2))
                    asked.append((n, attempt))
                    jobs = attempts[attempt] if n == 1 else job_names(head, pre)
                    return json.dumps({"total_count": len(jobs), "jobs": jobs})
                if args[:2] == ("api", "--paginate"):
                    return "[]"
                raise AssertionError(args)
            with mock.patch.object(P, "gh", side_effect=fake):
                code, out = quiet_out(P.main, ["release-check", "--repo", "o/r", "--against", "HEAD"])
            self.assertIn((1, run["attempt"]), asked)
            self.assertNotIn((1, 1), asked if run["attempt"] != 1 else [])
            return code, out

        failed_mono = [dict(j, conclusion="failure") if j["name"].startswith("Player (mono)") else j
                       for j in job_names(head, nightly)]
        # Attempt 1 failed in the mono player; attempt 2 re-ran it (and kept Plan, CoreCLR and IL2CPP as they ended).
        code, out = check(a_run(1, head=head, attempt=2),
                          {1: failed_mono, 2: job_names(head, nightly, attempt=2)})
        self.assertEqual(code, 0, out)
        self.assertIn("attempt 2", out)
        # Attempt 1 passed in full, and a re-run of all jobs failed: the final attempt decides, the run holds the release.
        code, out = check(a_run(1, head=head, attempt=2, conclusion="failure"),
                          {1: job_names(head, nightly), 2: [dict(j, run_attempt=2) for j in failed_mono]})
        self.assertEqual(code, 1, out)
        self.assertIn("the newest full nightly run that measured this release's files failed: https://x/runs/1", out)
        self.assertIn("mono failure", out)
        # The final attempt measured another commit (a re-run of all jobs of a nightly, after develop moved on): it is
        # not this release's evidence, whatever attempt 1 measured.
        other = "e" * 40
        code, out = check(a_run(1, head=head, attempt=2),
                          {1: job_names(head, nightly), 2: job_names(other, nightly, attempt=2)})
        self.assertEqual(code, 1, out)
        self.assertIn("no full nightly run", out)
        # A job listed under another attempt than the final one: the answer is not that attempt's, and nothing passes.
        code, out = check(a_run(1, head=head, attempt=2),
                          {2: job_names(head, nightly, attempt=2)[:-1] + job_names(head, nightly, attempt=1)[-1:]})
        self.assertEqual(code, 1, out)
        self.assertIn("is of attempt 1", out)

    def test_the_repository_comes_from_repo_then_actions_then_origin(self):
        # The delta reviews of #184 (Neon 1, Opus D1): on a workstation neither --repo nor GITHUB_REPOSITORY is set, and
        # release.py prepare and CONTRIBUTING's self-check failed every time. origin's GitHub URL names the repository.
        def remote(url, code=0):
            return mock.patch.object(P.subprocess, "run", return_value=subprocess.CompletedProcess(
                ["git"], code, stdout=url + "\n" if url else "", stderr="error: No such remote 'origin'" if code else ""))
        with mock.patch.dict(os.environ, {}, clear=False):
            os.environ.pop("GITHUB_REPOSITORY", None)
            for url in ("https://github.com/kwan3854/Unity-NOPE.git", "https://github.com/kwan3854/Unity-NOPE",
                        "https://x-access-token:secret@github.com/kwan3854/Unity-NOPE.git",
                        "git@github.com:kwan3854/Unity-NOPE.git", "ssh://git@github.com/kwan3854/Unity-NOPE.git",
                        "ssh://git@github.com:22/kwan3854/Unity-NOPE", "https://github.com/kwan3854/Unity-NOPE/"):
                with self.subTest(url=url), remote(url):
                    self.assertEqual(P.repository(None), "kwan3854/Unity-NOPE")
            with remote("git@github.com:kwan3854/Unity-NOPE.git"):
                self.assertEqual(P.repository("o/r"), "o/r")  # --repo wins
                with mock.patch.dict(os.environ, {"GITHUB_REPOSITORY": "a/b"}):
                    self.assertEqual(P.repository(None), "a/b")  # then GitHub Actions
            for url, code, text in (("", 2, "has no remote 'origin'"),
                                    ("https://gitlab.com/kwan3854/Unity-NOPE.git", 0, "is not a GitHub repository"),
                                    ("/srv/git/nope.git", 0, "is not a GitHub repository"),
                                    ("https://github.com/kwan3854", 0, "is not a GitHub repository"),
                                    ("https://github.com.evil.example/kwan3854/Unity-NOPE", 0, "is not a GitHub")):
                with self.subTest(url=url), remote(url, code):
                    with self.assertRaisesRegex(R.GateError, re.escape(text)):
                        P.repository(None)
            # a credential in origin's URL is never printed
            with remote("https://user:secret@gitlab.com/o/r.git"):
                with self.assertRaises(R.GateError) as caught:
                    P.repository(None)
                self.assertNotIn("secret", str(caught.exception))
            with self.assertRaisesRegex(R.GateError, "must be OWNER/NAME"):
                P.repository("not a repo")

    def test_release_check_without_repo_reads_origin(self):
        # The command of CONTRIBUTING step 0, with gh mocked: no --repo, no GITHUB_REPOSITORY.
        seen = []

        def fake(*args, stdin=None):
            seen.append(args)
            raise R.GateError("stop here")
        url = subprocess.CompletedProcess(["git"], 0, stdout="git@github.com:o/r.git\n", stderr="")
        real = subprocess.run
        with mock.patch.dict(os.environ, {}, clear=False), mock.patch.object(P, "gh", side_effect=fake), \
                mock.patch.object(P.subprocess, "run",
                                  side_effect=lambda cmd, **kw: url if cmd[-3:] == ["remote", "get-url", "origin"]
                                  else real(cmd, **kw)):
            os.environ.pop("GITHUB_REPOSITORY", None)
            self.assertEqual(T.quiet(P.main, ["release-check", "--against", "HEAD"]), 1)
        self.assertIn("o/r", seen[0])


class TrackingIssueTests(unittest.TestCase):

    def test_the_tracking_issue_lists_the_failed_gates(self):
        tables = tempfile.mkdtemp(prefix="players-test-")
        self.addCleanup(shutil.rmtree, tables)
        os.makedirs(os.path.join(tables, "benchmark-players-mono-attempt1", "tables"))
        with open(os.path.join(tables, "benchmark-players-mono-attempt1", "tables", "players-mono.json"), "w",
                  encoding="utf-8") as fh:
            json.dump({"config": "mono", "blocking": ["S4: checksum mismatch in the mono player"],
                       "environment": {"candidate_commit": "b" * 40}}, fh)
        body = P.tracking_body("failed", tables, "https://x/runs/2", "b" * 40)
        self.assertIn("- S4: checksum mismatch in the mono player", body)
        self.assertIn("release waits", body)
        self.assertNotIn("Not read", body)

    def test_the_tracking_issue_reads_only_the_tables_of_its_commit(self):
        # #249 (the review of #235): "Re-run all jobs" of a nightly after develop moved from D1 to D2, where attempt 2's
        # IL2CPP job failed before uploading: the newest table of its slot is attempt 1's, of D1. Its failed gates are
        # not D2's, so the issue that reports D2 does not list them.
        tables = tempfile.mkdtemp(prefix="players-test-")
        self.addCleanup(shutil.rmtree, tables)
        d1, d2 = "1" * 40, "2" * 40
        for name, config, commit, blocking in (
                ("benchmark-players-mono-attempt2", "mono", d2, ["S4: checksum mismatch in the mono player"]),
                ("benchmark-players-il2cpp-release-attempt1", "il2cpp-release", d1, ["S9: 1.3x slower than baseline"]),
                ("benchmark-players-il2cpp-debug-attempt1", "il2cpp-debug", None, ["S7: no environment at all"])):
            os.makedirs(os.path.join(tables, name, "tables"))
            table = {"config": config, "blocking": blocking}
            if commit:
                table["environment"] = {"candidate_commit": commit}
            with open(os.path.join(tables, name, "tables", "players-{}.json".format(config)), "w",
                      encoding="utf-8") as fh:
                json.dump(table, fh)
        body = P.tracking_body("failed", tables, "https://x/runs/2", d2)
        self.assertIn("failed on `develop` at {}".format(d2[:12]), body)
        self.assertIn("- S4: checksum mismatch in the mono player", body)
        self.assertNotIn("S9", body)
        self.assertNotIn("S7", body)
        self.assertIn("Not read, as tables of another commit than {} (an earlier attempt's): il2cpp-debug (no commit), "
                      "il2cpp-release ({}).".format(d2[:12], d1[:12]), body)
        # Only D1's tables: none names a failed gate of D2.
        body = P.tracking_body("failed", tables, "https://x/runs/2", "3" * 40)
        self.assertNotIn("- S", body)
        self.assertIn("No table names a failed gate", body)

    def test_a_failed_nightly_without_any_artifact_still_opens_the_issue(self):
        # The review of #184: the CoreCLR job (or the plan) failed, nothing was uploaded, the folder does not exist.
        calls = []

        def fake(*args, stdin=None):
            calls.append((args, stdin))
            return "[]" if args[0] == "api" else "https://github.com/o/r/issues/7\n"
        missing = os.path.join(tempfile.gettempdir(), "players-no-artifacts-here")
        with mock.patch.object(P, "gh", side_effect=fake):
            self.assertEqual(T.quiet(P.main, ["tracking-issue", "--status", "failed", "--tables", missing,
                                              "--run-url", "u", "--repo", "o/r", "--sha", "b" * 40]), 0)
        (create, body), = [(a, s) for a, s in calls if a[:2] == ("issue", "create")]
        self.assertIn(P.TRACKING_TITLE, create)
        self.assertTrue(body.startswith(P.TRACKING_MARK))
        self.assertIn("No table names a failed gate", body)

    def test_a_dry_run_writes_nothing(self):
        calls = []

        def fake(*args, stdin=None):
            calls.append(args)
            return "[]"
        with mock.patch.object(P, "gh", side_effect=fake):
            T.quiet(P.main, ["tracking-issue", "--status", "failed", "--run-url", "u", "--repo", "o/r", "--sha", "b" * 40,
                             "--dry-run"])
        self.assertEqual([c[:2] for c in calls], [("api", "--paginate")])
        calls.clear()
        with mock.patch.object(P, "gh", side_effect=fake):
            T.quiet(P.main, ["tracking-issue", "--status", "failed", "--run-url", "u", "--repo", "o/r", "--sha", "b" * 40])
        self.assertEqual([c[:2] for c in calls], [("api", "--paginate"), ("issue", "create")])


class PlanTests(unittest.TestCase):

    def plan(self, *args):
        d = tempfile.mkdtemp(prefix="players-plan-")
        self.addCleanup(shutil.rmtree, d)
        out = os.path.join(d, "out")
        code = T.quiet(P.main, ["plan", "--github-output", out] + list(args))
        if code:
            return None
        with open(out, encoding="utf-8") as fh:
            return dict(line.split("=", 1) for line in fh.read().splitlines())

    def test_the_mode_of_a_run(self):
        self.assertEqual(self.plan("--suite", "nightly"),
                         {"configs": '["mono", "il2cpp-release"]', "configs_text": "mono,il2cpp-release", "mode": "full",
                          "confirm": '["il2cpp-release"]'})
        self.assertEqual(self.plan("--suite", "pre-release")["confirm"], "[]")
        self.assertEqual(self.plan("--suite", "nightly", "--aa", "true")["mode"], "A/A")
        self.assertEqual(self.plan("--suite", "pre-release", "--passes", "1")["mode"], "1 passes")
        self.assertIsNone(self.plan("--suite", "nightly", "--configs", "unity7-coreclr"))
        self.assertIsNone(self.plan("--suite", "nightly", "--configs", "mono,mono"))
        self.assertIsNone(self.plan("--suite", "nightly", "--aa", "yes"))


class WorkflowTests(unittest.TestCase):
    WORKFLOW = os.path.join(R.REPO, ".github", "workflows", P.WORKFLOW)

    @classmethod
    def setUpClass(cls):
        with open(cls.WORKFLOW, encoding="utf-8") as fh:
            cls.text = fh.read()
        cls.jobs, name = {}, None
        for line in cls.text.split("\njobs:\n", 1)[1].splitlines():
            header = re.match(r"^  ([a-z-]+):$", line)
            if header:
                name = header.group(1)
                cls.jobs[name] = ""
            elif name:
                cls.jobs[name] += line + "\n"

    def test_no_pull_request_trigger(self):
        on = self.text.split("\non:\n", 1)[1].split("\npermissions:", 1)[0]
        self.assertNotIn("pull_request", on)
        self.assertIn("schedule:", on)
        self.assertIn("workflow_dispatch:", on)

    def test_every_job_measures_the_commit_the_plan_resolved(self):
        self.assertEqual(re.findall(r"ref: (.+)", self.jobs["plan"]), ["${{ env.MEASURED_REF }}"])
        for job in ("coreclr", "players", "confirm-needed", "confirmation"):
            self.assertEqual(re.findall(r"ref: (.+)", self.jobs[job]), ["${{ needs.plan.outputs.sha }}"], job)
        for job in ("tracking-issue", "tracking-issue-dry-run"):  # they also run when the plan failed
            self.assertEqual(re.findall(r"ref: (.+)", self.jobs[job]),
                             ["${{ needs.plan.outputs.sha || env.MEASURED_REF }}"], job)

    def test_the_job_names_say_what_the_release_check_reads(self):
        def filled(name):
            for k, v in (("${{ needs.plan.outputs.mode }}", "full"), ("${{ matrix.config }}", "mono"),
                         ("${{ needs.plan.outputs.configs_text }}", "mono,il2cpp-release"),
                         ("${{ needs.plan.outputs.sha }}", SHA)):
                name = name.replace(k, v)
            return name
        core = re.search(r"\n    name: (.+)\n", self.jobs["coreclr"]).group(1)
        player = re.search(r"\n    name: (.+)\n", self.jobs["players"]).group(1)
        self.assertEqual(P.measured(job_names(SHA, ["mono", "il2cpp-release"])), P.measured(
            [{"name": filled(core), "conclusion": "success"}, {"name": filled(player), "conclusion": "success"},
             {"name": filled(player).replace("(mono)", "(il2cpp-release)"), "conclusion": "success"}]))
        self.assertIsNotNone(P.CORECLR_JOB.match(filled(core)))
        self.assertIsNotNone(P.PLAYER_JOB.match(filled(player)))
        self.assertIn('--aa "$REGRESSION_AA"', self.jobs["plan"])
        self.assertIn('--passes "$REGRESSION_PASSES"', self.jobs["plan"])

    def test_the_players_run_under_xvfb(self):
        """#192: every player runs a few frames before it quits, and a Linux player that runs frames needs an X display
        even with -nographics. #298: players.py run starts them under xvfb-run itself, as the scheduled nightly runs
        them (with the default branch's workflow, which passes no --launcher), so this step passes none either."""
        job = self.jobs["players"]
        steps = job.split("      - name: ")
        display = [st for st in steps if st.startswith("A virtual X display for the players")]
        self.assertEqual(len(display), 1)
        self.assertIn("command -v xvfb-run || (sudo apt-get update -q && sudo apt-get install -y -q xvfb)", display[0])
        run = [st for st in steps if st.startswith("Run the players")]
        self.assertEqual(len(run), 1)
        command = run[0].split("run: |", 1)[1]
        self.assertIn('"$SUITE_DIR/tools/players.py" run --config "$CONFIG"', command)
        self.assertNotIn("--launcher", command)
        self.assertLess(job.index("A virtual X display for the players"), job.index("Run the players"))

    def test_only_the_scheduled_nightly_can_write_to_the_issue(self):
        writer, dry = self.jobs["tracking-issue"], self.jobs["tracking-issue-dry-run"]
        # Not in a run cancelled by hand (#249, the review of #241): always() reported it as a failed nightly.
        self.assertIn("if: ${{ !cancelled() && github.event_name == 'schedule' }}", writer)
        self.assertIn("issues: write", writer)
        self.assertNotIn("--dry-run", writer)
        self.assertIn("if: ${{ !cancelled() && github.event_name != 'schedule' }}", dry)
        self.assertNotIn("always()", writer.split("steps:")[0] + dry.split("steps:")[0])
        self.assertIn("issues: read", dry)
        self.assertIn("--dry-run", dry)
        self.assertEqual(len(re.findall(r"^ +issues: write$", self.text, re.M)), 1)
        for job in (writer, dry):  # whatever failed before, the plan or the CoreCLR job included
            self.assertNotIn("needs.plan.result == 'success' }}", job.split("steps:")[0])
            self.assertIn("continue-on-error: true", job)

    def test_permissions_are_read_only_but_for_the_tracking_job(self):
        top = self.text.split("\npermissions:\n", 1)[1].split("\n\n", 1)[0]
        self.assertEqual(top.strip(), "contents: read")
        # The jobs that read another job's artifacts list the run's artifacts through the API (#193): actions: read.
        for job in ("players", "confirm-needed", "confirmation", "tracking-issue", "tracking-issue-dry-run"):
            block = self.jobs[job].split("\n    permissions:\n", 1)[1].split("\n    steps:", 1)[0]
            self.assertIn("      actions: read", block, job)
            self.assertNotIn("write", block.replace("issues: write", "") if job == "tracking-issue" else block, job)

    def test_a_rerun_of_the_failed_jobs_reads_the_artifacts_of_the_jobs_it_kept(self):
        # #193: a failed-jobs re-run does not run the CoreCLR job again, so its artifact is of an earlier attempt; every
        # job that reads another job's artifact takes the newest attempt that has it (attempt_artifacts.py), never
        # download-artifact with this attempt's name.
        self.assertFalse("uses: actions/download-artifact@" in self.text)
        script = ("python3 -B .github/scripts/attempt_artifacts.py --repo \"$GITHUB_REPOSITORY\" --run-id "
                  "\"$GITHUB_RUN_ID\" --attempt \"$GITHUB_RUN_ATTEMPT\" --head-sha \"$GITHUB_SHA\" ")
        folded = {job: re.sub(r"\s*(\\\s*)?\n\s+", " ", text) for job, text in self.jobs.items()}
        self.assertIn(script + "--slot benchmark-players-coreclr --flat --out artifacts/players/coreclr ",
                      folded["players"])
        self.assertIn("regression.py\" report artifacts/players/coreclr --player", folded["players"])
        for job in ("tracking-issue", "tracking-issue-dry-run"):
            self.assertIn(script + "--pattern 'benchmark-players-.+' --out artifacts/players/all", folded[job], job)
            self.assertIn("--tables artifacts/players/all", folded[job], job)
        # The uploads keep the attempt in their names, which is what the script reads.
        self.assertEqual(re.findall(r"name: (benchmark-players-.*)$", self.text, re.M), [
            "benchmark-players-coreclr-attempt${{ github.run_attempt }}",
            "benchmark-players-${{ matrix.config }}${{ env.REGRESSION_AA == 'true' && '-aa' || '' }}-attempt"
            "${{ github.run_attempt }}",
            "benchmark-players-${{ matrix.config }}${{ env.REGRESSION_AA == 'true' && '-aa' || '' }}-confirmation-attempt"
            "${{ github.run_attempt }}"])
        for job in ("players", "confirm-needed", "confirmation", "tracking-issue", "tracking-issue-dry-run"):
            self.assertIn("GH_TOKEN: ${{ github.token }}", self.jobs[job], job)
        # #188: the confirmation reads the first run's table, of the attempt that ran it, and the CoreCLR reference.
        self.assertIn(script + '"${slots[@]}" --out artifacts/players/first', folded["confirm-needed"])
        self.assertIn(script + '--slot "benchmark-players-$CONFIG$([ "$REGRESSION_AA" = true ] && echo -aa || true)" '
                      '--flat --out artifacts/players/first ', folded["confirmation"])
        self.assertIn(script + "--slot benchmark-players-coreclr --flat --out artifacts/players/coreclr ",
                      folded["confirmation"])

    def test_the_confirmation_job_builds_and_runs_as_the_player_job_and_confirms_the_first_run(self):
        """#188: a time failure of the player job blocks when an independent build on another runner shows it too."""
        def steps(job):
            return re.split(r"\n      - ", self.jobs[job].split("\n    steps:\n", 1)[1])
        players, confirmation = steps("players"), steps("confirmation")
        first = [st for st in confirmation if st.startswith("name: The first run's table")]
        self.assertEqual(len(first), 1)
        expected = []
        for st in players:
            if st.endswith("--tables artifacts/players/tables"):
                st += '\n          --confirm-of "artifacts/players/first/tables/players-$CONFIG$AA_SUFFIX.json"'
                expected.append("report")
            st = st.replace("-attempt${{ github.run_attempt }}", "-confirmation-attempt${{ github.run_attempt }}")
            expected.append(st)
        self.assertEqual(expected.count("report"), 1)
        expected.remove("report")
        expected.insert(1, first[0])
        self.assertEqual(confirmation, expected)
        self.assertIn("--confirm-of", self.jobs["confirmation"])
        # Its name is not a player job's: the release check reads what a run measured from those (PLAYER_JOB).
        name = re.search(r"\n    name: (.+)\n", self.jobs["confirmation"]).group(1)
        self.assertTrue(name.startswith("Confirmation (${{ matrix.config }}), "))
        filled = (name.replace("${{ matrix.config }}", "il2cpp-release").replace("${{ needs.plan.outputs.mode }}", "full")
                  .replace("${{ needs.plan.outputs.sha }}", SHA))
        self.assertIsNone(P.PLAYER_JOB.match(filled))
        self.assertEqual(P.CONFIRMATION_JOB.match(filled).group("config", "mode", "sha"), ("il2cpp-release", "full", SHA))
        # It runs the configurations confirm-needed names, which reads the plan's `confirm`.
        self.assertIn("config: ${{ fromJSON(needs.confirm-needed.outputs.configs) }}", self.jobs["confirmation"])
        self.assertIn("needs: [plan, coreclr, players, confirm-needed]", self.jobs["confirmation"])
        self.assertIn("confirm: ${{ steps.plan.outputs.confirm }}", self.jobs["plan"])
        folded = re.sub(r"\s*(\\\s*)?\n\s+", " ", self.jobs["confirm-needed"])
        self.assertIn('players.py" confirm-needed --tables artifacts/players/first --configs "$CONFIRM" --aa '
                      '"$REGRESSION_AA"', folded)
        self.assertIn("CONFIRM: ${{ needs.plan.outputs.confirm }}", self.jobs["confirm-needed"])
        self.assertIn("configs: ${{ steps.needed.outputs.configs }}", self.jobs["confirm-needed"])
        # The tracking issue counts them: a confirmed failure is a failed nightly.
        for job in ("tracking-issue", "tracking-issue-dry-run"):
            self.assertIn("needs: [plan, coreclr, players, confirm-needed, confirmation]", self.jobs[job], job)
            for need in ("confirm-needed", "confirmation"):
                self.assertIn("contains(fromJSON('[\"success\", \"skipped\"]'), needs.{}.result)".format(need),
                              self.jobs[job], job)

    def test_third_party_actions_are_pinned_to_a_commit(self):
        for use in re.findall(r"uses: (\S+)", self.text):
            if use.startswith("actions/"):
                continue
            self.assertRegex(use, r"@[0-9a-f]{40}$")
        self.assertIn("game-ci/unity-builder@4423ee75828dff56037d1d1cfdac6b68e3a6ba00 # v4.8.2", self.text)

    def test_the_unity_secrets_reach_only_the_builder(self):
        steps = re.split(r"\n      - ", self.text)
        for step in steps:
            if "secrets.UNITY_" in step:
                self.assertIn("uses: game-ci/unity-builder@", step)

    def test_ci_builds_pass_release_code_optimization_as_players_py_build_does(self):
        self.assertIn("customParameters: -releaseCodeOptimization ", self.jobs["players"])



# player_launcher's view of the machine (#298): Linux without an X display but with xvfb-run, as a GitHub runner is;
# and one with a display, where the players start as they are.
HEADLESS_LINUX = {"platform": "linux", "environ": {}, "which": lambda name: "/usr/bin/" + name}
DISPLAY_MACHINE = dict(HEADLESS_LINUX, environ={"DISPLAY": ":0"})


def with_display():
    """players.py run on a machine with an X display, so its default launcher (#298) is none: tests that look at other
    things than the launcher run the same on a headless Linux machine, with or without xvfb-run."""
    return mock.patch.dict(os.environ, {"DISPLAY": ":0"})


def player_builds(test, config="mono"):
    """A builds folder as players.py build leaves it, for run(): both variants' build.txt, executable and variant DLL."""
    builds = tempfile.mkdtemp(prefix="players-builds-")
    test.addCleanup(shutil.rmtree, builds)
    for variant in ("Baseline", "Candidate"):
        folder = os.path.join(builds, variant)
        os.makedirs(os.path.join(folder, "regression_Data", "Managed"))
        for name in ("regression.x86_64", os.path.join("regression_Data", "Managed",
                                                        "NOPE.Regression.{}.dll".format(variant))):
            open(os.path.join(folder, name), "w").close()
        with open(os.path.join(folder, "build.txt"), "w", encoding="utf-8") as fh:
            fh.write("config={}\nvariant={}\nresult=Succeeded\ntarget=StandaloneLinux64\n"
                     "executable=regression.x86_64\n".format(config, variant))
    return builds


class FrameSlicedRunTests(unittest.TestCase):
    """#202: every process of a run runs frame-sliced, at FRAMES unless told otherwise, the candidate's `since` process
    included; the tight loop (frames None, --tight) passes no -regressionFrames to any process."""

    DEFAULT = object()

    def run_players(self, frames=DEFAULT, launcher=None, machine=None):
        """players.py run with fake players; `machine` is player_launcher's view of it ({platform, environ, which}),
        a machine with an X display by default."""
        builds = player_builds(self)
        _, config = since_player_run(self)
        out = tempfile.mkdtemp(prefix="players-run-")
        self.addCleanup(shutil.rmtree, out)
        commands = []
        real = P.player_launcher

        def process(cmd, log, out_file, timeout=None):
            commands.append(cmd)
            return 0.0

        args = mock.Mock(config="mono", passes=1, builds=builds, out=out, aa=False, quick=False,
                         variants="Baseline,Candidate", launcher=launcher)
        with mock.patch.object(P, "player_process", process), \
                mock.patch.object(P, "player_launcher", lambda text: real(text, **(machine or DISPLAY_MACHINE))), \
                mock.patch.object(P.rg, "load_baseline", return_value=config), mock.patch("sys.stdout"):
            self.assertEqual(P.run(args) if frames is self.DEFAULT else P.run(args, frames=frames), 0)
        return commands, R.load(os.path.join(out, "environment.json"))

    @staticmethod
    def outputs(commands):
        return [os.path.basename(cmd[cmd.index("-regressionOut") + 1]) for cmd in commands]

    def test_by_default_every_process_runs_frame_sliced_at_frames(self):
        commands, env = self.run_players()
        self.assertIn(R.VERIFY_SINCE, self.outputs(commands))  # verify, the candidate's `since` process and mixed
        self.assertEqual(len(commands), 3 + 8)
        for cmd in commands:
            self.assertEqual(cmd[-2:], [P.FRAMES_OPTION, str(P.FRAMES)])
            self.assertEqual(cmd.count(P.FRAMES_OPTION), 1)
        self.assertEqual(env["frame_slice_ops"], P.FRAMES)

    def test_the_tight_loop_passes_no_frames_to_any_process(self):
        commands, env = self.run_players(frames=None)
        self.assertEqual(len(commands), 3 + 8)
        for cmd in commands:
            self.assertNotIn(P.FRAMES_OPTION, cmd)
        self.assertIn("frame_slice_ops", env)
        self.assertIsNone(env["frame_slice_ops"])

    def test_with_frames_every_process_runs_frame_sliced(self):
        commands, env = self.run_players(frames=64)
        self.assertEqual(len(commands), 3 + 8)
        self.assertIn(R.VERIFY_SINCE, self.outputs(commands))
        for cmd in commands:
            self.assertEqual(cmd[-2:], [P.FRAMES_OPTION, "64"])
            self.assertEqual(cmd.count(P.FRAMES_OPTION), 1)
        self.assertEqual(env["frame_slice_ops"], 64)

    def test_a_launcher_prefixes_every_process(self):
        commands, env = self.run_players(launcher="xvfb-run --auto-servernum")
        for cmd in commands:
            self.assertEqual(cmd[:2], ["xvfb-run", "--auto-servernum"])
            self.assertTrue(cmd[2].endswith("regression.x86_64"))
        self.assertEqual(env["launcher"], "xvfb-run --auto-servernum")

    def test_the_nightly_without_a_launcher_runs_every_player_under_xvfb_on_linux_without_a_display(self):
        """#298: the scheduled nightly runs develop's players.py with main's workflow, whose run step passes no
        --launcher; without an X display every player crashed in its first frame, after its output."""
        commands, env = self.run_players(machine=HEADLESS_LINUX)
        self.assertEqual(len(commands), 3 + 8)
        for cmd in commands:
            self.assertEqual(cmd[:2], ["xvfb-run", "--auto-servernum"])
            self.assertTrue(cmd[2].endswith("regression.x86_64"))
        self.assertEqual(env["launcher"], "xvfb-run --auto-servernum")
        # An X display, or another platform: the players start as they are.
        for machine in (DISPLAY_MACHINE, dict(HEADLESS_LINUX, platform="darwin"),
                        dict(HEADLESS_LINUX, platform="win32")):
            with self.subTest(machine=machine["platform"]):
                commands, env = self.run_players(machine=machine)
                for cmd in commands:
                    self.assertTrue(cmd[0].endswith("regression.x86_64"))
                self.assertIsNone(env["launcher"])
        # --launcher wins.
        commands, env = self.run_players(launcher="docker run --rm IMAGE", machine=HEADLESS_LINUX)
        for cmd in commands:
            self.assertEqual(cmd[:3], ["docker", "run", "--rm"])
        self.assertEqual(env["launcher"], "docker run --rm IMAGE")
        commands, env = self.run_players(launcher="xvfb-run -a -s '-screen 0 640x480x24'", machine=HEADLESS_LINUX)
        self.assertEqual(commands[0][:4], ["xvfb-run", "-a", "-s", "-screen 0 640x480x24"])
        self.assertEqual(env["launcher"], "xvfb-run -a -s '-screen 0 640x480x24'")

    def test_linux_without_a_display_or_xvfb_run_is_refused_before_any_player_starts(self):
        builds = player_builds(self)
        _, config = since_player_run(self)
        out = os.path.join(tempfile.mkdtemp(prefix="players-run-"), "run")
        self.addCleanup(shutil.rmtree, os.path.dirname(out))
        real = P.player_launcher
        machine = dict(HEADLESS_LINUX, which=lambda name: None)
        with mock.patch.object(P, "player_process") as process, \
                mock.patch.object(P, "player_launcher", lambda text: real(text, **machine)), \
                mock.patch.object(P.rg, "load_baseline", return_value=config), \
                mock.patch("sys.stdout", new_callable=io.StringIO) as stdout, mock.patch("sys.stderr"):
            self.assertEqual(P.main(["run", "--config", "mono", "--builds", builds, "--out", out, "--passes", "1"]), 1)
        self.assertIn("::error title=Benchmark players::a Linux player runs frames before it quits (#192) and needs an "
                      "X display for them, but there is no DISPLAY and no xvfb-run", stdout.getvalue())
        process.assert_not_called()
        self.assertFalse(os.path.exists(out))
        with self.assertRaises(R.GateError):
            real(None, **machine)
        # A launcher of one's own needs no xvfb-run.
        self.assertEqual(real("my-display-wrapper --x", **machine), ["my-display-wrapper", "--x"])

    def test_the_default_launcher(self):
        found = lambda name: "/usr/bin/" + name  # noqa: E731
        self.assertEqual(P.player_launcher(None, "linux", {}, found), ["xvfb-run", "--auto-servernum"])
        self.assertEqual(P.player_launcher("", "linux", {"DISPLAY": ""}, found), ["xvfb-run", "--auto-servernum"])
        self.assertEqual(P.player_launcher("   ", "linux", {}, found), ["xvfb-run", "--auto-servernum"])
        self.assertEqual(P.player_launcher(None, "linux", {"DISPLAY": ":0"}, found), [])
        self.assertEqual(P.player_launcher(None, "darwin", {}, found), [])
        self.assertEqual(P.player_launcher(None, "win32", {}, found), [])
        self.assertEqual(P.player_launcher("xvfb-run -a -s '-screen 0 640x480x24'", "darwin", {}, found),
                         ["xvfb-run", "-a", "-s", "-screen 0 640x480x24"])
        self.assertEqual(P.player_launcher("docker run IMAGE", "linux", {}, lambda name: None),
                         ["docker", "run", "IMAGE"])
        with self.assertRaises(R.GateError):
            P.player_launcher("xvfb-run 'unterminated", "linux", {}, found)

    def test_the_command_line_runs_frames_unless_told_otherwise_and_refuses_fewer_than_one(self):
        # The mode lives in players.py, not in the workflow (#202): the scheduled nightly runs the default branch's
        # workflow file, which passes neither option, against develop's players.py.
        seen = []

        def run(args, frames=None):
            seen.append(frames)
            return 0

        base = ["run", "--config", "mono", "--builds", "b", "--out", "o"]
        with mock.patch.object(P, "run", run):
            self.assertEqual(P.main(base), 0)
            self.assertEqual(P.main(base + ["--frames", "4096"]), 0)
            self.assertEqual(P.main(base + ["--tight"]), 0)
            with mock.patch("sys.stdout", new_callable=io.StringIO) as stdout, mock.patch("sys.stderr"):
                self.assertEqual(P.main(base + ["--tight", "--frames", "4096"]), 1)
            self.assertIn("--tight runs every pass in one frame; --frames runs frame-sliced: give one of them",
                          stdout.getvalue())
        self.assertEqual(seen, [P.FRAMES, 4096, None])
        builds = player_builds(self)
        for frames in ("0", "-5"):
            with self.subTest(frames=frames):
                out = tempfile.mkdtemp(prefix="players-run-")
                self.addCleanup(shutil.rmtree, out)
                with mock.patch.object(P, "player_process") as process, \
                        mock.patch("sys.stdout", new_callable=io.StringIO) as stdout, mock.patch("sys.stderr"):
                    self.assertEqual(P.main(["run", "--config", "mono", "--builds", builds, "--out", out,
                                             "--frames", frames]), 1)
                self.assertIn("--frames takes a number of operations per frame, 1 or more", stdout.getvalue())
                process.assert_not_called()
                self.assertFalse(os.path.exists(os.path.join(out, "environment.json")))


class FrameSlicedReportTests(unittest.TestCase):
    """The report holds every process of a run to the mode environment.json records: verify, the candidate's `since`
    process (whose rows read_player_verify merges into verify-candidate.json) and mixed."""

    def analyse(self, run, config, env_frames, frames=None, since=False, floor=FLOOR_NOISY):
        """run written with environment.json's frame_slice_ops = env_frames, and every process file's = frames, then
        frames(name) for the files a test changes."""
        run.env["frame_slice_ops"] = env_frames
        run.write()
        names = [n for n in os.listdir(run.dir) if n.endswith(".json") and n != "environment.json"]
        self.assertEqual(R.VERIFY_SINCE in names, since)
        for name in names:
            value = frames(name) if callable(frames) else frames
            run.edit(name, lambda d, v=value: d.update(frame_slice_ops=v) if v is not None else d.pop("frame_slice_ops", None))
        return P.analyse(run.dir, config, since_reference(self) if since else reference(self), floor=floor)

    def mismatch(self, a, name, ran, recorded):
        self.assertIn("{} ran {}, but environment.json records {}: every process of a run runs the same mode".format(
            name, ran, recorded), a["blocking"])

    SLICED = "frame-sliced (4096 operations per frame)"
    TIGHT = "the tight loop (one frame)"
    MIXED = R.mixed_name(2, "reversed", "candidate-first", "candidate")

    def test_a_run_whose_processes_all_ran_frame_sliced_passes_with_a_note(self):
        run, config = since_player_run(self)
        a = self.analyse(run, config, 4096, 4096, since=True)
        self.assertEqual(a["blocking"], [])
        self.assertTrue(any(n.startswith("frame-sliced: every process ran at most 4096 operations per frame")
                            for n in a["notes"]), a["notes"])
        self.assertEqual(a["environment"]["frame_slice_ops"], 4096)
        self.assertTrue(a["environment"]["line"].endswith(", " + self.SLICED))

    def test_the_tight_loop_s_table_has_no_key_and_its_note_says_what_ci_runs(self):
        run, config = since_player_run(self)
        a = self.analyse(run, config, None, None, since=True)
        self.assertEqual(a["blocking"], [])
        self.assertFalse(any(n.startswith("frame-sliced:") for n in a["notes"]), a["notes"])
        self.assertIn("the tight loop (one frame): CI runs the players frame-sliced ({} operations per frame) (#202)"
                      .format(P.FRAMES), a["notes"])
        self.assertNotIn("frame_slice_ops", a["environment"])
        self.assertNotIn("frame-sliced", a["environment"]["line"])

    def test_a_mixed_file_in_the_other_mode_blocks(self):
        for env_frames, other, ran, recorded in ((None, 4096, self.SLICED, self.TIGHT),
                                                 (4096, None, self.TIGHT, self.SLICED)):
            with self.subTest(env=env_frames):
                a = self.analyse(PlayerRun(self), T.cfg(), env_frames,
                                 lambda n: other if n == self.MIXED else env_frames)
                self.assertEqual(len(a["blocking"]), 1, a["blocking"])
                self.mismatch(a, self.MIXED, ran, recorded)

    def test_a_verify_file_in_the_other_mode_blocks(self):
        for role in R.ROLES:
            for env_frames, other, ran, recorded in ((None, 4096, self.SLICED, self.TIGHT),
                                                     (4096, None, self.TIGHT, self.SLICED)):
                with self.subTest(role=role, env=env_frames):
                    name = "verify-{}.json".format(role)
                    a = self.analyse(PlayerRun(self), T.cfg(), env_frames, lambda n: other if n == name else env_frames)
                    self.assertEqual(len(a["blocking"]), 1, a["blocking"])
                    self.mismatch(a, name, ran, recorded)

    def test_the_since_process_in_the_other_mode_blocks(self):
        for env_frames, other, ran, recorded in ((None, 4096, self.SLICED, self.TIGHT),
                                                 (4096, None, self.TIGHT, self.SLICED)):
            with self.subTest(env=env_frames):
                run, config = since_player_run(self)
                a = self.analyse(run, config, env_frames, lambda n: other if n == R.VERIFY_SINCE else env_frames,
                                 since=True)
                self.assertEqual(len(a["blocking"]), 1, a["blocking"])
                self.mismatch(a, R.VERIFY_SINCE, ran, recorded)

    def test_another_number_of_operations_blocks(self):
        a = self.analyse(PlayerRun(self), T.cfg(), 4096, lambda n: 1024 if n == self.MIXED else 4096)
        self.mismatch(a, self.MIXED, "frame-sliced (1024 operations per frame)", self.SLICED)

    def test_a_sample_records_its_mode_and_the_floor_takes_ci_s(self):
        # players.py noise (#202): every table is a sample of its mode; a configuration's floor is made of the samples
        # of the mode CI runs (FRAMES) once there is one, until then of the tight loop's, whose gate never blocks.
        def aa_run(run_id):
            run = PlayerRun(self, aa=True)
            run.env["github"] = {"run_id": run_id, "run_attempt": "1"}
            return run

        tight = self.analyse(aa_run("7"), T.cfg(), None, None)
        sliced = self.analyse(aa_run("7"), T.cfg(), P.FRAMES, P.FRAMES)
        other = self.analyse(aa_run("8"), T.cfg(), 4096, 4096)
        for a, frames in ((tight, None), (sliced, P.FRAMES), (other, 4096)):
            self.assertEqual(a["blocking"], [])
            self.assertEqual(P.sample(a, "t")["frame_slice_ops"], frames)
        d = tempfile.mkdtemp(prefix="players-noise-")
        self.addCleanup(shutil.rmtree, d)
        paths = {}
        for name, a in (("tight", tight), ("sliced", sliced), ("other", other)):
            paths[name] = os.path.join(d, name, "players-il2cpp-release-aa.json")
            os.makedirs(os.path.dirname(paths[name]))
            with open(paths[name], "w", encoding="utf-8") as fh:
                json.dump(a, fh)
        samples, out = os.path.join(d, "samples.json"), os.path.join(d, "f.json")

        def noise(*names):
            self.assertEqual(T.quiet(P.main, ["noise"] + [paths[n] for n in names]
                                     + ["--samples", samples, "--write", out]), 0)
            with open(out, encoding="utf-8") as fh:
                return json.load(fh).get("il2cpp-release")

        # Only the tight loop and another number of operations: the floor is the tight loop's, and advisory.
        e = noise("tight", "other")
        self.assertIsNone(e["frame_slice_ops"])
        self.assertEqual(len(e["runs"]), 1)
        self.assertTrue(e["measured"].endswith(", the tight loop (one frame)"), e["measured"])
        self.assertEqual(e["time_gate"], ["advisory", "the noise floor of il2cpp-release describes the tight loop (one "
                                          "frame), but CI runs the players frame-sliced ({} operations per frame) (#202): "
                                          "it must be measured in that mode".format(P.FRAMES)])
        # The same run's table of CI's mode is a sample of its own (the mode is part of what makes a sample), and the
        # floor is now made of it alone; the other samples stay in samples.json.
        e = noise("sliced")
        self.assertEqual(e["frame_slice_ops"], P.FRAMES)
        self.assertEqual(len(e["runs"]), 1)
        with open(samples, encoding="utf-8") as fh:
            self.assertEqual(sorted(str(r["frame_slice_ops"]) for r in json.load(fh)["runs"]),
                             sorted(["None", str(P.FRAMES), "4096"]))
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            self.assertEqual(P.main(["noise", paths["sliced"], "--samples", samples]), 0)
        self.assertIn("is already a sample", buf.getvalue())

    def test_frame_mode_says_which_mode(self):
        self.assertEqual(P.frame_mode(None), self.TIGHT)
        self.assertEqual(P.frame_mode(4096), self.SLICED)
        self.assertEqual(P.frame_mode(0), "frame-sliced (0 operations per frame)")

    def test_the_tight_loop_line_is_the_nightly_line(self):
        # The nightly's tables are byte-identical only if its environment line says nothing about the mode: a
        # frame-sliced run's line is the same line with its mode appended, and the tight loop's has no mode at all.
        tight = self.analyse(PlayerRun(self), T.cfg(), None)["environment"]["line"]
        sliced = self.analyse(PlayerRun(self), T.cfg(), 4096, 4096)["environment"]["line"]
        self.assertEqual(sliced, tight + ", " + self.SLICED)
        self.assertNotIn("frame", tight)

    def test_a_run_of_another_mode_than_the_floor_s_is_advisory(self):
        # The floor describes one mode (#202): on a floor that makes the gate blocking, a run of CI's mode lists its 15%
        # slower S4 to confirm, and a run of another mode warns.
        for frames, timing in ((P.FRAMES, "blocking"), (None, "advisory"), (4096, "advisory")):
            with self.subTest(frames=frames):
                run = PlayerRun(self)
                run.time("S4", "candidate", 11.5)
                a = self.analyse(run, T.cfg(), frames, frames, floor=FLOOR_QUIET)
                self.assertEqual(a["thresholds"]["timing"], timing)
                slower = [t for t in a["to_confirm"] if t["text"].startswith("S4: 1.150 in the il2cpp-release player")]
                if frames == P.FRAMES:
                    self.assertEqual(len(slower), 1, a["to_confirm"])
                    self.assertNotIn("#202", a["thresholds"]["timing_why"])
                    continue
                self.assertEqual(slower, [])
                self.assertEqual(a["blocking"], [])
                why = "this run ran {}, but the noise floor of il2cpp-release describes frame-sliced ({} operations per " \
                      "frame) (#202)".format(P.frame_mode(frames), P.FRAMES)
                self.assertEqual(a["thresholds"]["timing_why"], why)
                self.assertTrue(any(w.startswith("time (advisory on il2cpp-release: " + why) and "S4: 1.150" in w
                                    for w in a["warnings"]), a["warnings"])
        # An informational configuration stays informational.
        run = PlayerRun(self, config="il2cpp-smaller")
        a = self.analyse(run, T.cfg(), 4096, 4096, floor=FLOOR_QUIET)
        self.assertEqual(a["thresholds"]["timing"], "informational")

    def test_a_floor_of_another_mode_than_ci_s_never_blocks(self):
        for frames in (None, 4096):
            with self.subTest(frames=frames):
                f = floor(**{"il2cpp-release": dict(floor_entry(0.98, 1.02, 0.015), frame_slice_ops=frames)})
                self.assertEqual(f["il2cpp-release"]["time_gate"][0], "advisory")
                self.assertIn("describes {}, but CI runs the players frame-sliced ({} operations per frame) (#202)"
                              .format(P.frame_mode(frames), P.FRAMES), f["il2cpp-release"]["time_gate"][1])
        self.assertEqual(FLOOR_QUIET["il2cpp-release"]["time_gate"][0], "blocking")


IL2CPP_CRASH = "Received signal SIGSEGV (11) - code:1 errno:0 addr:0x20"
MONO_CRASH = "Got a SIGSEGV while executing native code. This usually indicates"
# A Mono player of the nightly of #298, which ran its frames without an X display.
MONO_NO_DISPLAY_CRASH = "Caught fatal signal - signo:11 code:1 errno:0 addr:(nil)"


def player_log_text(role, mode, crash=None, before_output=False):
    """A player's log as #192 found them: start-up lines, the output (a verify row, or mixed's last line), and the crash
    line after it (or before it)."""
    out = (["{}\tA1\tchecksum 5509\tcollections 0\theap growth 0 B".format(role)] if mode == "verify"
           else ["{} catalogue: 20 cases measured".format(role)])
    lines = ["[Physics::Module] Threading Mode: Multi-Threaded", "UnloadTime: 0.142445 ms"]
    lines += ([crash] if crash and before_output else []) + out + ([crash] if crash and not before_output else [])
    if crash and not before_output:
        lines.append("Internal: There are remaining Allocations on the JobTempAlloc. This is a leak, and will impact "
                     "performance")
    return "\n".join(lines) + "\n"


class ShutdownCrashTests(unittest.TestCase):
    """#192: a player that crashes while it shuts down. The players used to quit in the frame that measured, and about
    one process in twelve then crashed after its file was complete, mostly with exit 0. They now quit a few frames later
    (Player/Runtime/PlayerExit.cs). players.py run counts every crash, whatever the exit code, and the report shows the
    count; an exit other than 0 still fails the run, crash or not, and nothing is retried."""

    def folder(self):
        d = tempfile.mkdtemp(prefix="players-192-")
        self.addCleanup(shutil.rmtree, d)
        return d

    def log(self, text):
        path = os.path.join(self.folder(), "player.log")
        with open(path, "w", encoding="utf-8") as fh:
            fh.write(text)
        return path

    def test_the_crash_line_and_whether_it_comes_after_the_output(self):
        for crash in (IL2CPP_CRASH, MONO_CRASH, MONO_NO_DISPLAY_CRASH):
            for mode in ("verify", "mixed"):
                with self.subTest(crash=crash, mode=mode):
                    after = self.log(player_log_text("candidate", mode, crash))
                    self.assertEqual(P.shutdown_crash(after, "candidate"), {"line": crash, "after_output": True})
                    before = self.log(player_log_text("candidate", mode, crash, before_output=True))
                    self.assertEqual(P.shutdown_crash(before, "candidate"), {"line": crash, "after_output": False})
                    # Another role's output is not this player's; without a role, only the line.
                    self.assertFalse(P.shutdown_crash(after, "baseline")["after_output"])
                    self.assertEqual(P.shutdown_crash(after), {"line": crash, "after_output": None})
        self.assertIsNone(P.shutdown_crash(self.log(player_log_text("baseline", "mixed")), "baseline"))
        self.assertIsNone(P.shutdown_crash(os.path.join(self.folder(), "missing.log"), "baseline"))
        self.assertIsNone(P.shutdown_crash(None))
        self.assertEqual(P.player_log(["p", "-batchmode", "-logFile", "/l/x.log", "-regressionRole", "baseline"]),
                         "/l/x.log")
        self.assertIsNone(P.player_log(["p", "-batchmode", "-logFile"]))

    def test_the_pattern_is_the_head_to_head_suites(self):
        src = read(os.path.join(R.SUITE, "..", "HeadToHead", "tools", "headtohead.py"))
        self.assertIn("\nPLAYER_CRASH = P.SHUTDOWN_CRASH\n", src)

    def player(self, crash, code, before_output=False):
        """A command line that behaves like a player: it writes its log (-logFile), with the crash line after its output
        (or before it), and a complete file (-regressionOut), then exits with `code` (None: kills itself with SIGTERM,
        a signal as the crash's -11 is)."""
        d = self.folder()
        out_file = os.path.join(d, "mixed-catalogue-baseline-first-p1-baseline.json")
        script = ("import os, signal, sys\n"
                  "a = sys.argv\n"
                  "open(a[a.index('-logFile') + 1], 'w').write({!r})\n"
                  "open(a[a.index('-regressionOut') + 1], 'w').write('{{}}')\n").format(
            player_log_text("baseline", "mixed", crash, before_output))
        script += "os.kill(os.getpid(), signal.SIGTERM)\n" if code is None else "sys.exit({})\n".format(code)
        cmd = [sys.executable, "-c", script, "-logFile", os.path.join(d, "player.log"), "-regressionRole", "baseline",
               "-regressionOut", out_file]
        return cmd, os.path.join(d, "run.log"), out_file

    def test_a_crash_after_complete_output_with_a_signal_still_fails_and_is_named(self):
        cmd, log, out_file = self.player(IL2CPP_CRASH, None)
        with mock.patch("sys.stdout"), self.assertRaises(P.PlayerExited) as e:
            P.player_process(cmd, log, out_file)
        self.assertEqual(e.exception.code, -15)
        self.assertIsInstance(e.exception, R.GateError)
        self.assertIn("the player exited with -15 writing mixed-catalogue-baseline-first-p1-baseline.json (it crashed: "
                      "{}; #192)".format(IL2CPP_CRASH), str(e.exception))
        # Through xvfb-run a signal is an exit of 128 + its number (#250 review): it fails the same way.
        cmd, log, out_file = self.player(IL2CPP_CRASH, 139)
        with mock.patch("sys.stdout"), self.assertRaises(P.PlayerExited) as e:
            P.player_process(cmd, log, out_file)
        self.assertEqual(e.exception.code, 139)
        self.assertIn("(it crashed: {}; #192)".format(IL2CPP_CRASH), str(e.exception))
        # Any other exit code fails as before, and says nothing of a crash when the log has none.
        cmd, log, out_file = self.player(None, 1)
        with mock.patch("sys.stdout"), self.assertRaises(P.PlayerExited) as e:
            P.player_process(cmd, log, out_file)
        self.assertEqual(e.exception.code, 1)
        self.assertNotIn("#192", str(e.exception))

    def test_an_exit_0_with_the_crash_line_passes_the_process(self):
        cmd, log, out_file = self.player(MONO_CRASH, 0)
        with mock.patch("sys.stdout"):
            self.assertGreaterEqual(P.player_process(cmd, log, out_file), 0)

    def test_an_exit_0_without_the_file_fails_and_names_the_crash(self):
        # #250 review: a crash before the file that still exits 0 is a PlayerExited, so run() records it.
        cmd, log, out_file = self.player(MONO_CRASH, 0)
        cmd[2] = cmd[2].replace("open(a[a.index('-regressionOut') + 1], 'w').write('{}')\n", "")
        with mock.patch("sys.stdout"), self.assertRaises(P.PlayerExited) as e:
            P.player_process(cmd, log, out_file)
        self.assertEqual(e.exception.code, 0)
        self.assertIn("the player exited with 0 but wrote no mixed-catalogue-baseline-first-p1-baseline.json (it "
                      "crashed: {}; #192)".format(MONO_CRASH), str(e.exception))
        self.assertEqual(P.crash_words(True), "crashed while it shut down, after its output")
        self.assertEqual(P.crash_words(False), "crashed before its output was complete")
        self.assertEqual(P.crash_words(None), "crashed")

    @unittest.skipUnless(os.name == "posix", "POSIX process groups")
    def test_a_timed_out_player_kills_its_whole_process_group(self):
        """#298 review: on POSIX, a timed-out player_process must kill the whole process group (wrapper, background
        Xvfb, a SIGTERM-ignoring player and its child) via SIGTERM -> grace -> SIGKILL, with the same timeout error."""
        child_code = "import signal, time; signal.signal(signal.SIGTERM, signal.SIG_IGN); time.sleep(60)"
        player_code = (
            "import os, signal, subprocess, sys, time\n"
            "signal.signal(signal.SIGTERM, signal.SIG_IGN)\n"
            "c = subprocess.Popen([sys.executable, '-c', sys.argv[2]])\n"
            "with open(sys.argv[1], 'a', encoding='utf-8') as fh:\n"
            "    fh.write('player={}\\nchild={}\\n'.format(os.getpid(), c.pid))\n"
            "time.sleep(60)\n"
        )
        wrapper_code = (
            "import os, subprocess, sys\n"
            "xvfb = subprocess.Popen([sys.executable, '-c', 'import time; time.sleep(60)'])\n"
            "with open(sys.argv[1], 'a', encoding='utf-8') as fh:\n"
            "    fh.write('wrapper={}\\nxvfb={}\\n'.format(os.getpid(), xvfb.pid))\n"
            "sys.exit(subprocess.call(sys.argv[2:]))\n"
        )
        for wrapped, expected_roles in ((True, {"wrapper", "xvfb", "player", "child"}), (False, {"player", "child"})):
            with self.subTest(wrapped=wrapped):
                d = self.folder()
                pids_path = os.path.join(d, "pids.txt")
                log = os.path.join(d, "run.log")
                out_file = os.path.join(d, "verify-baseline.json")
                player_cmd = [sys.executable, "-c", player_code, pids_path, child_code]
                cmd = [sys.executable, "-c", wrapper_code, pids_path] + player_cmd if wrapped else player_cmd
                pids = {}
                try:
                    with mock.patch.object(P, "TIMEOUT_GRACE_S", 0.2), mock.patch("sys.stdout"):
                        with self.assertRaises(R.GateError) as e:
                            P.player_process(cmd, log, out_file, timeout=1.5)
                    self.assertEqual(str(e.exception), "verify-baseline.json did not finish within 1.5 s")
                    with open(pids_path, encoding="utf-8") as fh:
                        for line in fh:
                            role, _, pid = line.strip().partition("=")
                            pids[role] = int(pid)
                    self.assertEqual(set(pids), expected_roles)
                    for role, pid in pids.items():
                        with self.assertRaises(ProcessLookupError, msg="{} (pid {}) survived timeout".format(role, pid)):
                            os.kill(pid, 0)
                finally:
                    for pid in pids.values():
                        try:
                            os.kill(pid, signal.SIGKILL)
                        except ProcessLookupError:
                            pass

    def run_players(self, behaviour):
        """players.py run with fake players: behaviour[file] = (crash line, before_output, exit code[, wrote]) for the
        processes that crash; the others write a clean log. Each writes its file unless wrote is False. Returns
        (environment.json, run.log, the files launched, the error)."""
        builds = player_builds(self)
        _, config = since_player_run(self)
        out = self.folder()
        launched = []

        def process(cmd, log, out_file, timeout=None):
            name = os.path.basename(out_file)
            launched.append(name)
            crash, before, code, wrote = (behaviour.get(name, (None, False, 0)) + (True,))[:4]
            with open(P.player_log(cmd), "w", encoding="utf-8") as fh:
                fh.write(player_log_text(cmd[cmd.index("-regressionRole") + 1], cmd[cmd.index("-regressionMode") + 1],
                                         crash, before))
            if wrote:
                with open(out_file, "w", encoding="utf-8") as fh:
                    fh.write("{}")
            if code or not wrote:
                raise P.PlayerExited("the player exited with {} writing {}".format(code, name), code)
            return 0.0

        args = mock.Mock(config="mono", passes=1, builds=builds, out=out, aa=False, quick=False,
                         variants="Baseline,Candidate", launcher=None)
        error = None
        with mock.patch.object(P, "player_process", process), with_display(), \
                mock.patch.object(P.rg, "load_baseline", return_value=config), mock.patch("sys.stdout"):
            try:
                self.assertEqual(P.run(args), 0)
            except R.GateError as e:
                error = e
        return R.load(os.path.join(out, "environment.json")), read(os.path.join(out, "run.log")), launched, error

    def test_run_counts_every_crash_that_exited_0_and_goes_on(self):
        mixed = R.mixed_name(1, "reversed", "candidate-first", "baseline")
        env, run_log, launched, error = self.run_players({
            "verify-candidate.json": (IL2CPP_CRASH, False, 0),
            mixed: (MONO_CRASH, True, 0)})
        self.assertIsNone(error)
        self.assertEqual(env["modes"], {"verify": "done", "mixed": "done"})
        self.assertEqual(env["player_processes"], 3 + 8)
        self.assertEqual(len(launched), 3 + 8)
        self.assertEqual(env["shutdown_crashes"], [
            {"file": "verify-candidate.json", "exit": 0, "line": IL2CPP_CRASH, "after_output": True},
            {"file": mixed, "exit": 0, "line": MONO_CRASH, "after_output": False}])
        self.assertIn("verify-candidate.json: the player crashed while it shut down, after its output (exit 0): {} "
                      "(#192)".format(IL2CPP_CRASH), run_log)
        self.assertIn("{}: the player crashed before its output was complete (exit 0)".format(mixed), run_log)

    def test_a_crash_after_some_output_without_the_file_is_not_after_its_output(self):
        # #250 review: a verify process that crashed after its first row printed output, but not all of it.
        env, run_log, _, error = self.run_players({"verify-baseline.json": (IL2CPP_CRASH, False, 0, False)})
        self.assertIsInstance(error, P.PlayerExited)
        self.assertEqual(env["shutdown_crashes"], [{"file": "verify-baseline.json", "exit": 0, "line": IL2CPP_CRASH,
                                                     "after_output": False}])
        self.assertIn("verify-baseline.json: the player crashed before its output was complete (exit 0)", run_log)

    def test_run_fails_on_a_crash_with_a_signal_and_retries_nothing(self):
        mixed = R.mixed_name(1, "catalogue", "baseline-first", "candidate")
        env, _, launched, error = self.run_players({mixed: (IL2CPP_CRASH, False, -11)})
        self.assertIsInstance(error, P.PlayerExited)
        self.assertEqual(launched.count(mixed), 1)
        self.assertEqual(launched[-1], mixed)
        self.assertEqual(env["modes"], {"verify": "done", "mixed": "failed"})
        self.assertEqual(env["shutdown_crashes"], [{"file": mixed, "exit": -11, "line": IL2CPP_CRASH,
                                                     "after_output": True}])

    def test_the_nightly_of_298_fails_and_names_the_mono_players_crash(self):
        # Both players wrote their complete verify file and crashed in their first frame without an X display (exit
        # -11); the Mono player's log had only Unity's line. The run still fails: only a crash with exit 0 goes on.
        env, run_log, launched, error = self.run_players({"verify-baseline.json": (MONO_NO_DISPLAY_CRASH, False, -11)})
        self.assertIsInstance(error, P.PlayerExited)
        self.assertEqual(launched, ["verify-baseline.json"])
        self.assertEqual(env["modes"], {"verify": "failed", "mixed": "pending"})
        self.assertEqual(env["shutdown_crashes"], [{"file": "verify-baseline.json", "exit": -11,
                                                     "line": MONO_NO_DISPLAY_CRASH, "after_output": True}])
        self.assertIn("verify-baseline.json: the player crashed while it shut down, after its output (exit -11): {} "
                      "(#192)".format(MONO_NO_DISPLAY_CRASH), run_log)

    def test_the_report_names_the_crash_that_stopped_a_run(self):
        run = PlayerRun(self)
        mixed = R.mixed_name(1, "catalogue", "baseline-first", "candidate")
        run.env.update(modes={"verify": "done", "mixed": "failed"}, player_processes=6,
                       shutdown_crashes=[{"file": "verify-baseline.json", "exit": 0, "line": MONO_CRASH,
                                          "after_output": True},
                                         {"file": mixed, "exit": -11, "line": IL2CPP_CRASH, "after_output": True}])
        with self.assertRaises(R.GateError) as e:
            P.read_player_environment(run.write())
        self.assertIn("mixed mode of the il2cpp-release player run did not finish (failed) ({} crashed while it shut "
                      "down, after its output, exit -11: {}; #192)".format(mixed, IL2CPP_CRASH), str(e.exception))
        # A crash that exited 0 did not stop the run: the message does not blame it.
        run.env["shutdown_crashes"] = run.env["shutdown_crashes"][:1]
        with self.assertRaises(R.GateError) as e:
            P.read_player_environment(run.write())
        self.assertNotIn("#192", str(e.exception))

    def test_the_summary_counts_shutdown_crashes(self):
        run = PlayerRun(self)
        run.env.update(player_processes=27, shutdown_crashes=[
            {"file": "verify-candidate.json", "exit": 0, "line": IL2CPP_CRASH, "after_output": True},
            {"file": R.mixed_name(2, "reversed", "baseline-first", "baseline"), "exit": 0, "line": IL2CPP_CRASH,
             "after_output": True}])
        a = analyse(self, run)
        self.assertEqual(a["shutdown_crashes"]["processes"], 27)
        self.assertEqual(len(a["shutdown_crashes"]["crashes"]), 2)
        self.assertEqual(a["blocking"], [])
        warning = [w for w in a["warnings"] if "#192" in w]
        self.assertEqual(len(warning), 1)
        self.assertTrue(warning[0].startswith("2 of 27 player processes crashed (#192; the run finished, so their files "
                                              "were complete and are used): verify-candidate.json (exit 0, crashed while "
                                              "it shut down, after its output); mixed-reversed-baseline-first-p2-baseline"
                                              ".json"), warning[0])
        self.assertIn("- **warning:** " + warning[0], P.markdown(a))
        self.assertIn("### Blocking gates: passed", P.markdown(a))

        run = PlayerRun(self)
        run.env.update(player_processes=27, shutdown_crashes=[])
        a = analyse(self, run)
        self.assertEqual(a["shutdown_crashes"], {"processes": 27, "crashes": []})
        self.assertIn("no player process crashed while it shut down (27 processes; #192)", a["notes"])
        self.assertIn("- note: no player process crashed while it shut down (27 processes; #192)", P.markdown(a))

        # A run from before #192 has no count: nothing is said.
        a = analyse(self, PlayerRun(self))
        self.assertIsNone(a["shutdown_crashes"])
        self.assertFalse([n for n in a["notes"] + a["warnings"] if "#192" in n])

    def test_a_malformed_crash_record_cannot_be_judged(self):
        for bad in ({"file": "verify-baseline.json", "exit": "0", "line": IL2CPP_CRASH, "after_output": True},
                    {"file": "verify-baseline.json", "exit": 0, "line": "", "after_output": True},
                    {"file": "verify-baseline.json", "exit": 0, "line": IL2CPP_CRASH, "after_output": "yes"}):
            with self.subTest(bad=bad):
                run = PlayerRun(self)
                run.env.update(player_processes=1, shutdown_crashes=[bad])
                with self.assertRaises(R.GateError) as e:
                    P.read_player_environment(run.write())
                self.assertIn("'shutdown_crashes' must be null or a list of {file, exit, line, after_output}",
                              str(e.exception))
        # Crashes without the count of processes (#250 review): players.py run records both.
        run = PlayerRun(self)
        run.env.update(shutdown_crashes=[{"file": "verify-baseline.json", "exit": 0, "line": IL2CPP_CRASH,
                                          "after_output": True}])
        with self.assertRaisesRegex(R.GateError, "shutdown_crashes without player_processes"):
            P.read_player_environment(run.write())

    def test_the_players_quit_a_few_frames_after_their_work(self):
        runtime = os.path.join(P.PLAYER_SRC, "Runtime")
        for name in ("PlayerMain.cs", "FrameSliced.cs"):
            src = read(os.path.join(runtime, name))
            self.assertNotIn("Application.Quit(", src, name)
            self.assertIn("PlayerExit.Later(", src, name)
        main = read(os.path.join(runtime, "PlayerMain.cs"))
        self.assertIn("if (code != Deferred) PlayerExit.Later(code);", main)
        src = read(os.path.join(runtime, "PlayerExit.cs"))
        self.assertRegex(src, r"internal const int QuitFrames = (\d+);")
        self.assertGreater(int(re.search(r"QuitFrames = (\d+);", src).group(1)), 4)
        quit_ = src[src.index("internal IEnumerator Quit(int code)"):]
        self.assertLess(quit_.index("for (var i = 0; i < QuitFrames; i++) yield return null;"),
                        quit_.index("Now(code);"))
        # Now quits the process, or a WebGL player's page (#214), which has none.
        now = src[src.index("internal static void Now(int code)"):src.index("private sealed class Host")]
        self.assertIn("Application.Quit(code);", now)
        self.assertIn("WebGLHost.Exit(code);", now)


class GenerateTests(unittest.TestCase):
    """generate() with a DLL plugin (#86: CSharpFunctionalExtensions): it reaches only the players of the variants that
    reference it, and only the assemblies that name it."""

    def unit(self, name, source, plugins=()):
        return {"name": name, "files": [(source, "Code.cs")], "defines": ["NOPE_UNITASK"], "lang_version": None,
                "metadata": [], "packages": [], "references": ["NOPE.Regression.Harness"], "plugins": list(plugins)}

    def setUp(self):
        self.dir = tempfile.mkdtemp(prefix="players-generate-")
        self.addCleanup(shutil.rmtree, self.dir)
        self.source = os.path.join(self.dir, "Code.cs")
        self.dll = os.path.join(self.dir, "Lib.dll")
        for path, text in ((self.source, "class C {}\n"), (self.dll, "not really a DLL")):
            with open(path, "w", encoding="utf-8") as fh:
                fh.write(text)
        self.harness = dict(self.unit("NOPE.Regression.Harness", self.source), references=[], defines=[])
        self.project = os.path.join(self.dir, "Project")

    def test_a_plugin_without_its_dll_is_refused(self):
        variants = [("Alpha", self.unit("NOPE.Regression.Alpha", self.source, ["Lib"]))]
        for plugins in (None, {}, {"Other": self.dll}):
            with self.subTest(plugins=plugins):
                with self.assertRaisesRegex(R.GateError, "NOPE.Regression.Alpha references the NuGet package Lib as a "
                                                         "plugin, but no DLL was given for it"):
                    P.generate(self.project, "6000.0.85f2", self.harness, variants, plugins)

    def test_the_plugin_reaches_only_its_variants(self):
        variants = [("Alpha", self.unit("NOPE.Regression.Alpha", self.source, ["Lib"])),
                    ("Beta", self.unit("NOPE.Regression.Beta", self.source))]
        P.generate(self.project, "6000.0.85f2", self.harness, variants, {"Lib": self.dll, "Unused": self.dll})
        root = os.path.join(self.project, "Assets", "Regression")
        self.assertEqual(os.listdir(os.path.join(root, "Plugins")), ["Lib"])
        self.assertEqual(read(os.path.join(root, "Plugins", "Lib", "Lib.dll")), "not really a DLL")
        meta = read(os.path.join(root, "Plugins", "Lib", "Lib.dll.meta")).splitlines()
        self.assertIn("  isExplicitlyReferenced: 1", meta)
        constraints = meta.index("  defineConstraints:")
        self.assertEqual(meta[constraints + 1], "  - " + P.VARIANT_DEFINE_PREFIX + "ALPHA")
        self.assertEqual(meta[constraints + 2], "  isPreloaded: 0")
        alpha = R.load(os.path.join(root, "Variants", "Alpha", "NOPE.Regression.Alpha.asmdef"))
        self.assertEqual((alpha["overrideReferences"], alpha["precompiledReferences"]), (True, ["Lib.dll"]))
        self.assertEqual(alpha["defineConstraints"], [P.VARIANT_DEFINE_PREFIX + "ALPHA"])
        for name in ("Variants/Beta/NOPE.Regression.Beta.asmdef", "Harness/NOPE.Regression.Harness.asmdef"):
            other = R.load(os.path.join(root, name))
            self.assertEqual((other["overrideReferences"], other["precompiledReferences"]), (False, []), name)

    def test_a_plugin_of_two_variants_is_in_both_players(self):
        variants = [(v, self.unit("NOPE.Regression." + v, self.source, ["Lib"])) for v in ("Alpha", "Beta")]
        P.generate(self.project, "6000.0.85f2", self.harness, variants, {"Lib": self.dll})
        meta = read(os.path.join(self.project, "Assets", "Regression", "Plugins", "Lib", "Lib.dll.meta"))
        self.assertIn("  - {0}ALPHA || {0}BETA\n".format(P.VARIANT_DEFINE_PREFIX), meta)


class PlayerSourceTests(unittest.TestCase):
    """The names players.py and the player share (as test_the_selection_options_are_the_players does for the selection)."""

    def test_the_frames_option_and_the_measured_assembly_key_are_the_players(self):
        src = read(os.path.join(P.PLAYER_SRC, "Runtime", "PlayerMain.cs"))
        self.assertIn('FramesOption = "{}";'.format(P.FRAMES_OPTION), src)
        self.assertIn('MeasuredAssemblyKey = "{}";'.format(P.MEASURED_ASSEMBLY_KEY), src)
        # Without the option the player runs the tight loop: Frames() is 0, and only frames > 0 enters FrameSliced.
        frames = src[src.index("private static int Frames("):]
        frames = frames[:frames.index("\n        }\n")]
        self.assertIn("var text = Arg(args, FramesOption);", frames)
        self.assertIn("if (text == null) return 0;", frames)
        self.assertEqual(src.count("FrameSliced.Start("), 2)
        for start in re.finditer(r"FrameSliced\.Start\(", src):
            case = src[src.rindex("case ", 0, start.start()):start.start()]
            self.assertTrue("if (frames > 0)" in case or case.startswith('case "mixed" when frames > 0:'), case)
        measured = src[src.index("private static List<string> MeasuredByVariant("):]
        self.assertIn("m.Key == MeasuredAssemblyKey", measured[:measured.index("\n        }\n")])
        # A library is measured once, even if a variant names one the player measures anyway (UniTask, say).
        self.assertIn("else if (!measured.Contains(other)) measured.Add(other);", src)
        variant = read(os.path.join(R.SUITE, "..", "HeadToHead", "Variants", "H2HCfe", "NOPE.Regression.H2HCfe.csproj"))
        self.assertIn('<AssemblyMetadata Include="{}" Value="CSharpFunctionalExtensions" />'.format(
            P.MEASURED_ASSEMBLY_KEY), variant)

    def test_the_regression_suites_builds_are_as_before_the_code_size_configurations(self):
        """#86 phase 2b: the head-to-head suite's code-size builds add two configurations and -regressionDefines to
        RegressionPlayerBuild.cs, and #83's stripped-player gate three Mono ones. The regression suite's configurations
        set no stripping level and pass no defines, so their builds, build.txt included, are what they were."""
        src = read(os.path.join(P.PLAYER_SRC, "Editor", "RegressionPlayerBuild.cs"))
        configs = dict(re.findall(r'new Config \{ Name = "([^"]+)"([^}]*)\}', src))
        self.assertEqual(sorted(c for c in configs if c in P.CONFIGS), sorted(P.CONFIGS))
        for name in P.CONFIGS:
            self.assertNotIn("Stripping", configs[name], name)
        self.assertEqual(sorted(c for c in configs if c not in P.CONFIGS), [
            "il2cpp-size-high", "il2cpp-size-minimal", "mono-stripping-disabled", "mono-stripping-high",
            "mono-stripping-minimal"])
        for level in ("Minimal", "High"):
            # IL2CPP Release, code generation for speed (the players' build, #210 review: B2), at the level of its name.
            self.assertEqual(configs["il2cpp-size-" + level.lower()].strip(), ', Backend = "IL2CPP", Compiler = '
                             'Il2CppCompilerConfiguration.Release, CodeGeneration = Il2CppCodeGeneration.OptimizeSpeed, '
                             'Stripping = ManagedStrippingLevel.{}'.format(level))
        self.assertEqual(configs["il2cpp-release"].strip(), configs["il2cpp-size-minimal"].strip().split(", Stripping")[0])
        for level in ("Disabled", "Minimal", "High"):
            # #83: the stripped-player gate's Mono players, the nightly's Mono build at the level of their name.
            self.assertEqual(configs["mono-stripping-" + level.lower()].strip(),
                             ', Backend = "Mono2x", Stripping = ManagedStrippingLevel.{}'.format(level))
            self.assertEqual(configs["mono"].strip(), configs["mono-stripping-" + level.lower()].strip().split(", Stripping")[0])
        # Without a level of its own, a configuration gets the stripping level it always had, and no read-back.
        self.assertIn("var stripping = config.Stripping\n                            ?? (backend == "
                      "ScriptingImplementation.IL2CPP ? ManagedStrippingLevel.Minimal : ManagedStrippingLevel.Disabled);",
                      src)
        self.assertIn("if (config.Stripping.HasValue)\n            {\n                Require(PlayerSettings."
                      "GetManagedStrippingLevel(named) == stripping", src)
        # Without -regressionDefines: no extra_defines fact, and the variant's constraint as the only extra define.
        # A comma or a semicolon between the defines: the workflow passes them comma-separated (#210 review: B3).
        self.assertIn('var extraDefines = (Arg("-regressionDefines") ?? "").Split(new[] { \',\', \';\' }, '
                      'StringSplitOptions.RemoveEmptyEntries);', src)
        self.assertIn('if (extraDefines.Length > 0) Fact("extra_defines", string.Join(";", extraDefines));', src)
        extra = src[src.index("private static string[] ExtraDefines("):]
        extra = extra[:extra.index("\n        }\n")]
        self.assertIn("var defines = new List<string> { VariantDefinePrefix + variant.ToUpperInvariant() };", extra)
        self.assertIn("defines.AddRange(extraDefines);", extra)
        for path in (os.path.join(R.SUITE, "tools", "players.py"),
                     os.path.join(rg_repo(), ".github", "workflows", "benchmark-players.yml")):
            self.assertNotIn("-regressionDefines", read(path), path)
            self.assertNotIn("il2cpp-size-", read(path), path)
            self.assertNotIn("mono-stripping-", read(path), path)

    def test_heap_bytes_with_the_collector_off_are_measured_in_the_frame_sliced_verify_only(self):
        """#86 phase 2b: FrameSliced.Verify ends with GcOff, which sets GarbageCollector.GCMode to Manual and restores
        it. Only a frame-sliced verify runs it (test_the_frames_option_and_the_measured_assembly_key_are_the_players),
        and the nightly runs the tight loop."""
        src = read(os.path.join(P.PLAYER_SRC, "Runtime", "FrameSliced.cs"))
        verify = src[src.index("internal static IEnumerator Verify("):src.index("private static IEnumerator GcOff(")]
        self.assertEqual(src.count("GcOff(c, "), 2)
        self.assertEqual(verify.count("GcOff(c, "), 2)
        gc_off = src[src.index("private static IEnumerator GcOff("):src.index("private static IEnumerator Spin(")]
        assignment = r"GarbageCollector\.GCMode = (GarbageCollector\.Mode\.\w+|mode);"
        self.assertEqual(len(re.findall(assignment, src)), 2)
        self.assertEqual(len(re.findall(assignment, gc_off)), 2)
        set_manual = gc_off.index("if (!TrySetGcMode(GarbageCollector.Mode.Manual))")
        self.assertLess(set_manual, gc_off.index("try"))
        # #86 phase 3b: a player that cannot set the mode (Unity 7's CoreCLR player throws InvalidOperationException)
        # measures nothing: GcOff yields before the first measurement, with result[5] still 0 (the mode not applied).
        self.assertRegex(gc_off[set_manual:], r"^if \(!TrySetGcMode\(GarbageCollector\.Mode\.Manual\)\)\n +\{\n"
                                              r"(?: +//[^\n]*\n)* +yield break;\n +\}\n\n +try\n")
        try_set = gc_off[gc_off.index("private static bool TrySetGcMode("):]
        self.assertRegex(try_set, r"try\n +\{\n +GarbageCollector\.GCMode = mode;\n +return true;\n +\}\n +"
                                  r"catch \(InvalidOperationException\)\n +\{\n +return false;\n +\}")
        self.assertEqual(src.count("TrySetGcMode("), 2)
        # The mode the process had is restored in the finally block, whatever the measurement threw.
        finally_block = re.search(r"\n( +)finally\n\1\{\n(.*?)\n\1\}\n", gc_off, re.S)
        self.assertIsNotNone(finally_block)
        self.assertIn("GarbageCollector.GCMode = mode;", finally_block.group(2))
        # #210 review (F1, F2, M04, M05): each of the two phases ends after its operations (at most GcOffOps, fewer for
        # an exceptional row) or 16 MB of growth, so a row that allocates a lot cannot grow the heap without bound.
        self.assertIn("internal const int GcOffOps = 65536;", src)
        self.assertIn("internal const long GcOffBytes = 16L << 20;", src)
        self.assertIn("GcOff(c, Math.Min(GcOffOps, c.Kind == ScenarioKind.Exceptional ? allocOpsExceptional : allocOps),",
                      verify)
        self.assertIn("GcOff(c, GcOffOps, opsPerFrame, measured);", verify)
        self.assertIn("var calls = Math.Max(1, maxOps / c.OpsPerInvoke);", gc_off)
        self.assertIn("while (drained < calls && GC.GetTotalMemory(false) - heap0 < GcOffBytes)", gc_off)
        self.assertIn("while (done < calls && GC.GetTotalMemory(false) - heap1 < GcOffBytes)", gc_off)
        # What a measurement records (F5, F6, F7): the measured phase's operations and growth only (heap1 is read after
        # the drain), the collections over both phases, and whether the mode applied, read after setting it.
        for k, expr in ((0, "drained * c.OpsPerInvoke"), (1, "heap1 - heap0"), (2, "done * c.OpsPerInvoke"),
                        (3, "heap2 - heap1"), (4, "GC.CollectionCount(0) - collections0"),
                        (5, "GarbageCollector.GCMode == GarbageCollector.Mode.Manual ? 1 : 0")):
            self.assertEqual(re.findall(r"result\[{}\] = ([^;]+);".format(k), gc_off), [expr], k)
        order = [gc_off.index(x) for x in ("if (!TrySetGcMode(GarbageCollector.Mode.Manual))", "result[5] = ",
                                           "var collections0 = GC.CollectionCount(0);", "var heap0 = ",
                                           "long drained = 0;", "var heap1 = GC.GetTotalMemory(false);",
                                           "long done = 0;", "var heap2 = GC.GetTotalMemory(false);", "result[4] = ")]
        self.assertEqual(order, sorted(order))
        main = read(os.path.join(P.PLAYER_SRC, "Runtime", "PlayerMain.cs"))
        self.assertNotIn("GcOff", main)
        self.assertNotIn("GarbageCollector", main)
        # players.py run runs frame-sliced at FRAMES by default (FrameSlicedRunTests, #202), so the workflow passes no
        # mode at all: the scheduled nightly runs the default branch's file, whose run steps pass none either.
        workflow = read(os.path.join(rg_repo(), ".github", "workflows", "benchmark-players.yml"))
        self.assertNotIn("--frames", workflow)
        self.assertNotIn("--tight", workflow)
        self.assertNotIn("-regressionFrames", workflow)


class SetupHoldsTheRegressionPlayersOnlyTests(unittest.TestCase):
    def test_the_regression_setup_adds_no_other_suites_player(self):
        """#210 review (P1): the nightly's project holds the regression suite's player and its two variants; the
        head-to-head players' own mode (generate's extras) and plugins reach only that suite's projects."""
        calls = []

        def evaluate(project, properties=()):
            name = os.path.basename(project)[:-len(".csproj")]
            return {"name": name, "files": [], "defines": [], "metadata": [], "packages": [], "references": [],
                    "plugins": []}

        with mock.patch.object(P, "evaluate", evaluate), mock.patch.object(P.rg, "load_baseline", return_value={}), \
                mock.patch.object(P, "variant_properties", return_value=[]), \
                mock.patch.object(P, "generate", side_effect=lambda *a, **k: calls.append((a, k))), \
                mock.patch("sys.stdout", io.StringIO()):
            P.setup(mock.Mock(variants="Baseline,Candidate", project="p", unity_version="6000.0.85f2"))
        self.assertEqual(len(calls), 1)
        args, kwargs = calls[0]
        self.assertEqual((len(args), kwargs), (4, {}))
        self.assertEqual([v for v, _ in args[3]], ["Baseline", "Candidate"])


def rg_repo():
    return os.path.abspath(os.path.join(R.SUITE, "..", "..", ".."))


if __name__ == "__main__":
    unittest.main()
