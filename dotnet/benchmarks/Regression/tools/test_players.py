#!/usr/bin/env python3
"""Tests of players.py: the generated Unity project, the players' report, the noise floor, the nightly's issue and the
release check (#97, phase 2).

Run: python3 -B dotnet/benchmarks/Regression/tools/test_players.py
Standard library only; nothing here starts dotnet, Unity or gh (gh is mocked; git runs on this repository and on
throwaway repositories).
"""
import datetime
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
import players as P  # noqa: E402
import regression as R  # noqa: E402
import test_regression as T  # noqa: E402

OPTIMIZED = "IgnoreSymbolStoreSequencePoints"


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
    """A run directory as players.py run writes it."""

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
        env = {"schema": 1, "kind": "player", "config": self.config, "aa": self.aa, "passes": self.passes,
               "quick": False, "event": "local", "modes": {"verify": "done", "mixed": "done"},
               "machine": {"cpu": "Test CPU", "cores": 4, "os": "Linux", "host": "local", "ci": False},
               "launcher": None, "candidate_commit": "c" * 40, "candidate_describe": "c test", "candidate_head": None,
               "candidate_changes": False, "release": "v1.6.0", "release_commit": T.COMMIT,
               "builds": {role: dict(build, variant=v, regression_assemblies=[v]) for role, v in variants.items()},
               "refused": None, "durations_s": {}, "github": {}}
        env.update(self.env)
        self.dump("environment.json", env)
        for role, data in self.verify.items():
            self.dump("verify-{}.json".format(role), data)
        for (o, v, r, p) in self.cells():
            rows = []
            for row in self.verify[r]["rows"] + [{"id": "calibration", "kind": "sync", "checksum": 7}]:
                if row["kind"] == "exceptional":
                    continue
                ns = self.times.get((o, v, r, p), {}).get(row["id"], 10.0)
                rows.append({"id": row["id"], "name": row["id"], "kind": row["kind"], "ops": T.OPS.get(row["id"], 1000),
                             "zero_allocation": True, "checksum": row["checksum"], "median_ns": ns, "min_ns": ns,
                             "p90_ns": ns, "calls_per_round": 100})
            self.dump(R.mixed_name(p, o, v, r),
                      {"schema": 1, "mode": "mixed", "runtime": dict(self.runtime, assemblies=assemblies(variants[r])),
                       "role": r,
                       "variant": self.verify[r]["variant"], "source": self.verify[r]["source"], "order": o,
                       "variant_order": v, "pass": p, "rows": rows})
        return self.dir


def read(path):
    with open(path, encoding="utf-8") as fh:
        return fh.read()


def reference(test):
    """The CoreCLR checksum reference: a run of regression.py run with verify mode only."""
    run = T.Run(test, passes=0)
    return P.read_reference(run.write())


def floor_entry(low, high, p90, runs=3):
    return {"runs": [{}] * runs, "mixed_range": [low, high], "mixed_p90_deviation": p90, "mixed": "test",
            "measured": "test"}


def floor(**entries):
    """A noise floor with an entry for every configuration CI measures (noisy unless given), its gates recorded."""
    f = {c: floor_entry(0.9, 1.12, 0.06) for c, v in P.CONFIGS.items() if v["ci"]}
    f.update(entries)
    for c in f:
        f[c]["time_gate"] = list(P.time_gate(c, f))
    return f


FLOOR_NOISY = floor()
FLOOR_QUIET = floor(**{"il2cpp-release": floor_entry(0.98, 1.02, 0.015)})


def analyse(test, run, config=None, floor=FLOOR_NOISY, event=None):
    return P.analyse(run.write(), config or T.cfg(), reference(test), event=event, floor=floor)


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

    def test_a_since_scenario_cannot_be_judged_in_the_players_yet(self):
        # A scenario of API newer than the release (#182) is built into no player yet: the report refuses, closed.
        cfg = T.cfg()
        sid = next(iter(cfg["catalogue"]))
        cfg["catalogue"][sid]["since"] = "v9.0.0"
        blocking = analyse(self, PlayerRun(self), config=cfg)["blocking"]
        self.assertTrue(any("the players do not build or run `since` scenarios yet" in b and sid in b
                            for b in blocking), blocking)
        self.assertFalse(any("the baseline variant lacks" in b for b in blocking), blocking)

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

    def test_the_committed_floor_only_warns_on_a_slower_il2cpp_release_and_still_blocks_a_checksum(self):
        # The maintainer's decision on #184: the floor's two EPYC 7763 runs (L1 0.837, S3 1.097) make IL2CPP Release's
        # time gate advisory by the floor's rule; a sturdier statistic is #188. The checksums still block.
        run = PlayerRun(self)
        run.time("S4", "candidate", 20.0)
        a = analyse(self, run, floor=P.read_floor())
        self.assertEqual(a["thresholds"]["timing"], "advisory")
        self.assertIn("16.3%", a["thresholds"]["timing_why"])
        self.assertEqual(a["blocking"], [])
        self.assertTrue(any(w.startswith("time (advisory") and "S4" in w for w in a["warnings"]), a["warnings"])
        self.assertTrue(T.by_id(a)["S4"]["mixed"]["slower"])
        run = PlayerRun(self)
        run.time("S4", "candidate", 20.0)
        for role in R.ROLES:
            run.verify[role] = player_verify(role, run.verify[role]["variant"], run.verify[role]["source"], run.config,
                                             checksums={"S4": 80175})
        a = analyse(self, run, floor=P.read_floor())
        self.assertTrue(any(b.startswith("S4: checksum mismatch in the il2cpp-release player") for b in a["blocking"]),
                        a["blocking"])
        self.assertFalse(any(b.startswith("S4: 2.000") for b in a["blocking"]), a["blocking"])

    def test_a_slower_scenario_blocks_on_a_quiet_floor(self):
        run = PlayerRun(self)
        run.time("S4", "candidate", 11.5)
        a = analyse(self, run, floor=FLOOR_QUIET)
        self.assertEqual(a["thresholds"]["timing"], "blocking")
        self.assertTrue(any(b.startswith("S4: 1.150 in the il2cpp-release player") for b in a["blocking"]), a["blocking"])

    def test_ten_percent_is_the_bound_and_a_declared_player_bound_tightens_it(self):
        run = PlayerRun(self)
        run.time("S4", "candidate", 10.9)
        self.assertEqual(analyse(self, run, floor=FLOOR_QUIET)["blocking"], [])
        declared = [{"kind": "worst-case", "scenario": "S4", "issue": 1, "player_bound": 0.05, "targets": []}]
        with mock.patch.object(R, "validate_baseline", return_value=[]):
            a = analyse(self, run, config=T.cfg(declared=declared), floor=FLOOR_QUIET)
        self.assertEqual(T.by_id(a)["S4"]["mixed"]["bound"], 1.05)
        self.assertTrue(any(b.startswith("S4: 1.090") for b in a["blocking"]), a["blocking"])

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

    def test_the_committed_floor_reads_and_no_player_time_gate_blocks(self):
        # IL2CPP Release went advisory with runs 48434852762 and 48440449303 (#184; #188 for a sturdier statistic).
        f = P.read_floor()
        self.assertEqual({c: e["time_gate"][0] for c, e in f.items()},
                         {"il2cpp-master": "advisory", "il2cpp-release": "advisory", "il2cpp-smaller": "informational",
                          "mono": "advisory"})
        self.assertEqual(f["il2cpp-release"]["mixed_range"], [0.8371, 1.0965])
        self.assertTrue({"48434852762", "48440449303"} <= {r["github_run"] for r in f["il2cpp-release"]["runs"]})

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
        ]
        for data, text in cases:
            with self.subTest(text=text):
                path = self.write(data) if data is not None else os.path.join(tempfile.gettempdir(), "no-such-floor.json")
                with self.assertRaisesRegex(R.GateError, re.escape(text)):
                    P.read_floor(path)


class NoiseTests(unittest.TestCase):

    def sample(self, config, stats, aa=True, run="1"):
        return {"config": config, "aa": aa, "same_code": "A/A: the baseline in both roles", "github_run": run,
                "github_attempt": "1", "candidate_commit": "c" * 40, "baseline_commit": "b" * 40,
                "runner": "GitHub-hosted ubuntu24", "cpu": "x", "unity": "6000.0.85f2",
                "checksums": {"ok": 20, "scenarios": 20}, "blocking": [],
                "statistics": {"S{}".format(i): v for i, v in enumerate(stats)}}

    def table(self, aa, base="b" * 40, cand="c" * 40):
        return {"config": "mono", "aa": aa, "blocking": [],
                "environment": {"candidate_commit": cand, "baseline_commit": base,
                                "machine": {"host": "GitHub-hosted ubuntu24", "cpu": "x"},
                                "runtime": {"unity_version": "6000.0.85f2"}, "github": {"run_id": "7", "run_attempt": "1"}},
                "scenarios": [{"id": "S4", "checksum": {"ok": True}, "mixed": {"statistic": 1.01}}]}

    def test_the_floor_and_its_gate(self):
        quiet = [self.sample("mono", [1.0, 1.01, 0.99, 1.02, 0.985] * 4, run=str(k)) for k in range(3)]
        floor = P.noise_floor(quiet)
        self.assertEqual(floor["mono"]["mixed_range"], [0.985, 1.02])
        self.assertEqual(floor["mono"]["time_gate"][0], "blocking")
        noisy = quiet[:2] + [self.sample("mono", [1.0, 1.15])]
        floor = P.noise_floor(noisy)
        self.assertEqual(floor["mono"]["time_gate"][0], "advisory")
        self.assertEqual(floor["mono"]["marked_slower"], ["S1"])
        self.assertEqual(P.noise_floor(quiet[:2])["mono"]["time_gate"][0], "advisory")  # fewer than three runs

    def test_three_times_the_p90_must_fit_under_the_gate(self):
        floor = P.noise_floor([self.sample("mono", [1.04, 0.96, 1.05, 0.95, 1.0], run=str(k)) for k in range(3)])
        gate, why = floor["mono"]["time_gate"]
        self.assertEqual(gate, "advisory")
        self.assertIn("three times", why)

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
        self.assertEqual(len(samples), 17)
        self.assertEqual(P.noise_floor(samples), R.load(P.PLAYER_NOISE_JSON))

    def test_every_sample_ran_the_same_code_and_agreed_with_coreclr(self):
        # The samples are a record of past runs: this reads nothing that a change to baseline.json (a new scenario, a
        # release move) can invalidate (#182), so a pull request that does not touch the players cannot fail here.
        samples = P.read_samples()
        scenarios = sorted(samples[0]["statistics"])
        self.assertTrue(scenarios)
        for s in samples:
            self.assertEqual(s["checksums"], {"ok": 20, "scenarios": 20}, s["github_run"])
            # the same scenarios in every run: all but the exceptional ones, which have no mixed mode
            self.assertEqual(sorted(s["statistics"]), scenarios, s["github_run"])
            self.assertTrue(s["aa"] or "have the same Packages/Unity-NOPE/Runtime" in s["same_code"], s)


# ---------------------------------------------------------------------------------------------------- release check

NOW = datetime.datetime(2026, 12, 10, 12, 0, tzinfo=datetime.timezone.utc)
SHA = "a" * 40
MAIN = "f" * 40


def job_names(sha, configs, mode="full", conclusion="success"):
    """The jobs of a run of benchmark-players.yml, named as the workflow names them."""
    return ([{"name": "Plan", "conclusion": "success"},
             {"name": "CoreCLR checksums (net9.0), {} run of {} at {}".format(mode, ",".join(configs), sha),
              "conclusion": "success"}]
            + [{"name": "Player ({}), {} run at {}".format(c, mode, sha), "conclusion": conclusion} for c in configs])


def a_run(number, event="workflow_dispatch", conclusion="success", head=SHA, hours=3, branch="develop"):
    created = (NOW - datetime.timedelta(hours=hours, minutes=number)).strftime("%Y-%m-%dT%H:%M:%SZ")
    return {"databaseId": number, "url": "https://x/runs/{}".format(number), "event": event, "status": "completed",
            "conclusion": conclusion, "createdAt": created, "headSha": head, "headBranch": branch}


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
        with mock.patch.object(P, "gh", return_value=json.dumps({"total_count": 30, "jobs": []})):
            with self.assertRaisesRegex(R.GateError, "0 of 30 listed"):
                P.list_jobs("o/r", run)
        with mock.patch.object(P, "gh", return_value=json.dumps({"total_count": 1, "jobs": [{"conclusion": "x"}]})):
            with self.assertRaisesRegex(R.GateError, "'name' is missing"):
                P.list_jobs("o/r", run)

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
            json.dump({"config": "mono", "blocking": ["S4: checksum mismatch in the mono player"]}, fh)
        body = P.tracking_body("failed", tables, "https://x/runs/2", "b" * 40)
        self.assertIn("- S4: checksum mismatch in the mono player", body)
        self.assertIn("release waits", body)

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
                         {"configs": '["mono", "il2cpp-release"]', "configs_text": "mono,il2cpp-release", "mode": "full"})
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
        for job in ("coreclr", "players"):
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

    def test_only_the_scheduled_nightly_can_write_to_the_issue(self):
        writer, dry = self.jobs["tracking-issue"], self.jobs["tracking-issue-dry-run"]
        self.assertIn("if: ${{ always() && github.event_name == 'schedule' }}", writer)
        self.assertIn("issues: write", writer)
        self.assertNotIn("--dry-run", writer)
        self.assertIn("if: ${{ always() && github.event_name != 'schedule' }}", dry)
        self.assertIn("issues: read", dry)
        self.assertIn("--dry-run", dry)
        self.assertEqual(len(re.findall(r"^ +issues: write$", self.text, re.M)), 1)
        for job in (writer, dry):  # whatever failed before, the plan or the CoreCLR job included
            self.assertNotIn("needs.plan.result == 'success' }}", job.split("steps:")[0])
            self.assertIn("continue-on-error: true", job)

    def test_permissions_are_read_only_but_for_the_tracking_job(self):
        top = self.text.split("\npermissions:\n", 1)[1].split("\n\n", 1)[0]
        self.assertEqual(top.strip(), "contents: read")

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


if __name__ == "__main__":
    unittest.main()
