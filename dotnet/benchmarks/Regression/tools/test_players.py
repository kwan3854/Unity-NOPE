#!/usr/bin/env python3
"""Tests of players.py: the generated Unity project, the players' report, the noise floor, the nightly's issue and the
release check (#97, phase 2).

Run: python3 -B dotnet/benchmarks/Regression/tools/test_players.py
Standard library only; nothing here starts dotnet, Unity or gh.
"""
import datetime
import glob
import json
import os
import re
import shutil
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import players as P  # noqa: E402
import regression as R  # noqa: E402
import test_regression as T  # noqa: E402

OPTIMIZED = "IgnoreSymbolStoreSequencePoints"
ASSEMBLIES = {"NOPE.Regression.Baseline": OPTIMIZED, "NOPE.Regression.Harness": OPTIMIZED,
              "NOPE.Regression.Player": OPTIMIZED, "UniTask": OPTIMIZED}


def player_runtime(config="il2cpp-release", **extra):
    c = P.CONFIGS[config]
    rt = {"name": c["backend"], "description": "Unity 6000.0.85f2 " + c["backend"], "framework": "Unity player",
          "os": "Linux 6.8", "arch": "X64", "processors": 4, "cpu": "Test CPU", "gc": "incremental",
          "configuration": c["configuration"], "unity_version": "6000.0.85f2", "scripting_backend": c["backend"],
          "player_config": config, "il2cpp_compiler_configuration": c["il2cpp"], "il2cpp_code_generation": c["codegen"],
          "managed_stripping": "Minimal", "editor_code_optimization": "Release", "development_build": False,
          "assemblies": dict(ASSEMBLIES)}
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
    return {"schema": 1, "mode": "verify", "runtime": player_runtime(config), "role": role, "variant": variant,
            "source": source, "rows": rows}


class PlayerRun(T.Run):
    """A run directory as players.py run writes it."""

    def __init__(self, test, config="il2cpp-release", aa=False, passes=3):
        super().__init__(test, aa=aa, passes=passes)
        self.config = config
        self.verify = {"baseline": player_verify("baseline", "Baseline", T.BASELINE_SOURCE, config),
                       "candidate": player_verify("candidate", "Baseline" if aa else "Candidate",
                                                  T.BASELINE_SOURCE if aa else "working tree", config)}
        self.runtime = player_runtime(config)

    def write(self):
        build = {"config": self.config, "result": "Succeeded", "build_seconds": "60"}
        env = {"schema": 1, "kind": "player", "config": self.config, "aa": self.aa, "passes": self.passes,
               "quick": False, "event": "local", "modes": {"verify": "done", "mixed": "done"},
               "machine": {"cpu": "Test CPU", "cores": 4, "os": "Linux", "host": "local", "ci": False},
               "launcher": None, "candidate_commit": "c" * 40, "candidate_describe": "c test", "candidate_head": None,
               "candidate_changes": False, "release": "v1.6.0", "release_commit": T.COMMIT,
               "builds": {"baseline": dict(build, variant="Baseline"), "candidate": dict(build, variant="Candidate")},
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
                      {"schema": 1, "mode": "mixed", "runtime": self.runtime, "role": r,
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


FLOOR_QUIET = {"il2cpp-release": {"runs": [{}, {}, {}], "mixed_range": [0.98, 1.02], "mixed_p90_deviation": 0.015,
                                  "mixed": "quiet", "measured": "test"}}
FLOOR_NOISY = {"il2cpp-release": {"runs": [{}, {}, {}], "mixed_range": [0.9, 1.12], "mixed_p90_deviation": 0.06,
                                  "mixed": "noisy", "measured": "test"}}


def analyse(test, run, config=None, floor=None, event=None):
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
        a = P.analyse(run.dir, T.cfg(), reference(self))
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

    def test_a_slower_scenario_warns_while_the_floor_is_unmeasured_or_noisy(self):
        for floor in (None, FLOOR_NOISY):
            run = PlayerRun(self)
            run.time("S4", "candidate", 11.5)
            a = analyse(self, run, floor=floor)
            self.assertEqual(a["blocking"], [])
            self.assertTrue(any(w.startswith("time (advisory") and "S4" in w for w in a["warnings"]), a["warnings"])
            self.assertTrue(T.by_id(a)["S4"]["mixed"]["slower"])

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
        a = analyse(self, run, floor={"il2cpp-smaller": FLOOR_QUIET["il2cpp-release"]})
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
                mock.patch.object(P, "read_floor", return_value=None):
            self.assertEqual(T.quiet(R.main, ["report", coreclr, "--player", good, "--tables", tables]), 0)
            self.assertEqual(T.quiet(R.main, ["report", coreclr, "--player", good, "--player", bad.write(),
                                              "--tables", tables]), 1)
        self.assertEqual(sorted(os.listdir(tables)), ["players-il2cpp-release.json", "players-il2cpp-release.md",
                                                      "players-mono.json", "players-mono.md"])
        self.assertIn("Checksums and allocation", read(os.path.join(tables, "players-mono.md")))


class NoiseTests(unittest.TestCase):

    def table(self, config, stats):
        return {"config": config, "aa": True,
                "environment": {"candidate_commit": "c" * 40, "machine": {"host": "GitHub-hosted ubuntu24", "cpu": "x"},
                                "runtime": {"unity_version": "6000.0.85f2"}, "github": {"run_id": "1"}},
                "scenarios": [{"id": "S{}".format(i), "mixed": {"statistic": v}} for i, v in enumerate(stats)]}

    def test_the_floor_and_its_gate(self):
        quiet = [self.table("mono", [1.0, 1.01, 0.99, 1.02, 0.985] * 4) for _ in range(3)]
        floor = P.noise_floor(quiet)
        self.assertEqual(floor["mono"]["mixed_range"], [0.985, 1.02])
        self.assertEqual(floor["mono"]["time_gate"][0], "blocking")
        noisy = quiet[:2] + [self.table("mono", [1.0, 1.15])]
        floor = P.noise_floor(noisy)
        self.assertEqual(floor["mono"]["time_gate"][0], "advisory")
        self.assertEqual(floor["mono"]["marked_slower"], ["S1"])
        self.assertEqual(P.noise_floor(quiet[:2])["mono"]["time_gate"][0], "advisory")  # fewer than three runs

    def test_three_times_the_p90_must_fit_under_the_gate(self):
        floor = P.noise_floor([self.table("mono", [1.04, 0.96, 1.05, 0.95, 1.0]) for _ in range(3)])
        gate, why = floor["mono"]["time_gate"]
        self.assertEqual(gate, "advisory")
        self.assertIn("three times", why)


class CommittedResultsTests(unittest.TestCase):
    TABLES = sorted(glob.glob(os.path.join(R.SUITE, "results", "players", "*", "players-*.json")))

    def test_the_committed_floor_comes_from_the_committed_tables(self):
        self.assertEqual(len(self.TABLES), 15)
        self.assertEqual(P.noise_floor([R.load(p) for p in self.TABLES]), R.load(P.PLAYER_NOISE_JSON))

    def test_every_committed_player_agrees_with_coreclr_on_every_scenario(self):
        for path in self.TABLES:
            t = R.load(path)
            self.assertEqual(len(t["scenarios"]), 20, path)
            self.assertEqual([s["id"] for s in t["scenarios"] if not s["checksum"]["ok"]], [], path)


class ReleaseTests(unittest.TestCase):
    NOW = datetime.datetime(2026, 12, 10, 12, 0, tzinfo=datetime.timezone.utc)

    def run_(self, conclusion="success", hours=3):
        created = (self.NOW - datetime.timedelta(hours=hours)).strftime("%Y-%m-%dT%H:%M:%SZ")
        return {"conclusion": conclusion, "createdAt": created, "headSha": "a" * 40, "url": "https://x/runs/1"}

    def test_a_release_goes_ahead_when_everything_passed(self):
        change = self.NOW - datetime.timedelta(hours=5)
        self.assertEqual(P.release_problems(self.run_(), self.run_(), None, change, self.NOW, 48), [])

    def test_what_holds_a_release(self):
        old = self.NOW - datetime.timedelta(days=9)
        cases = [
            ((self.run_("failure"), self.run_(), None, old), "nightly run (https://x/runs/1) ended failure"),
            ((self.run_(hours=72), self.run_(), None, old), "72 hours old"),
            ((None, self.run_(), None, old), "no nightly run"),
            ((self.run_(), None, None, old), "no pre-release run"),
            ((self.run_(), self.run_("cancelled"), None, old), "pre-release run (https://x/runs/1) ended cancelled"),
            ((self.run_(), self.run_(hours=30), None, self.NOW - datetime.timedelta(hours=10)), "latest pre-release run"),
            ((self.run_(hours=12), self.run_(), None, self.NOW - datetime.timedelta(hours=10)), "latest nightly run"),
            ((self.run_(), self.run_(), 321, old), "#321"),
        ]
        for (nightly, pre, issue, change), text in cases:
            problems = P.release_problems(nightly, pre, issue, change, self.NOW, 48)
            self.assertTrue(any(text in p for p in problems), (text, problems))

    def test_only_full_runs_of_the_suite_count(self):
        runs = [{"displayTitle": P.run_title("nightly", "develop") .replace(")", ", A/A)"), "event": "workflow_dispatch",
                 "createdAt": "2026-12-10T05:00:00Z", "conclusion": "success"},
                {"displayTitle": P.run_title("nightly", "develop"), "event": "schedule",
                 "createdAt": "2026-12-10T01:00:00Z", "conclusion": "failure"},
                {"displayTitle": P.run_title("nightly", "feature"), "event": "workflow_dispatch",
                 "createdAt": "2026-12-10T06:00:00Z", "conclusion": "success"}]
        with mock.patch.object(P, "gh", return_value=json.dumps(runs)):
            self.assertEqual(P.latest_run("o/r", P.run_title("nightly", "develop"))["conclusion"], "failure")

    def test_tables_and_documentation_are_not_a_change_to_what_is_measured(self):
        files = R.git("ls-files", "--", *P.measured_paths()).splitlines()
        suite = os.path.relpath(R.SUITE, R.REPO).replace(os.sep, "/")
        self.assertIn(suite + "/tools/players.py", files)
        self.assertIn(suite + "/Catalogue/Scenarios.cs", files)
        self.assertIn(suite + "/baseline.json", files)
        self.assertNotIn(suite + "/README.md", files)
        self.assertFalse([f for f in files if f.startswith(suite + "/results/")])

    def test_the_tracking_issue_lists_the_failed_gates(self):
        tables = tempfile.mkdtemp(prefix="players-test-")
        self.addCleanup(shutil.rmtree, tables)
        with open(os.path.join(tables, "players-mono.json"), "w", encoding="utf-8") as fh:
            json.dump({"config": "mono", "blocking": ["S4: checksum mismatch in the mono player"]}, fh)
        body = P.tracking_body("failed", tables, "https://x/runs/2", "b" * 40)
        self.assertIn("- S4: checksum mismatch in the mono player", body)
        self.assertIn("release waits", body)
        self.assertIn("no table names a failed gate".lower(), P.tracking_body("failed", None, "u", "b" * 40).lower())

    def test_a_dry_run_writes_nothing(self):
        calls = []

        def fake(*args, stdin=None):
            calls.append(args)
            return "[]"
        with mock.patch.object(P, "gh", side_effect=fake):
            T.quiet(P.main, ["tracking-issue", "--status", "failed", "--run-url", "u", "--repo", "o/r", "--sha", "b" * 40,
                             "--dry-run"])
        self.assertEqual([c[:2] for c in calls], [("issue", "list")])
        calls.clear()
        with mock.patch.object(P, "gh", side_effect=fake):
            T.quiet(P.main, ["tracking-issue", "--status", "failed", "--run-url", "u", "--repo", "o/r", "--sha", "b" * 40])
        self.assertEqual([c[:2] for c in calls], [("issue", "list"), ("issue", "create")])

    def test_the_issue_is_found_by_its_exact_title(self):
        listed = json.dumps([{"number": 9, "title": P.TRACKING_TITLE + " (old)"}, {"number": 12, "title": P.TRACKING_TITLE}])
        with mock.patch.object(P, "gh", return_value=listed):
            self.assertEqual(P.open_tracking_issue("o/r"), 12)
        with mock.patch.object(P, "gh", return_value="[]"):
            self.assertIsNone(P.open_tracking_issue("o/r"))


class WorkflowTests(unittest.TestCase):
    WORKFLOW = os.path.join(R.REPO, ".github", "workflows", P.WORKFLOW)

    @classmethod
    def setUpClass(cls):
        with open(cls.WORKFLOW, encoding="utf-8") as fh:
            cls.text = fh.read()

    def test_no_pull_request_trigger(self):
        on = self.text.split("\non:\n", 1)[1].split("\npermissions:", 1)[0]
        self.assertNotIn("pull_request", on)
        self.assertIn("schedule:", on)
        self.assertIn("workflow_dispatch:", on)

    def test_every_job_measures_the_commit_the_plan_resolved(self):
        refs = re.findall(r"ref: (.+)", self.text)
        self.assertEqual(refs[0], "${{ env.MEASURED_REF }}")  # the plan job resolves it
        self.assertTrue(all(r == "${{ needs.plan.outputs.sha }}" for r in refs[1:]), refs)

    def test_only_the_nightly_writes_to_the_issue(self):
        step = self.text.split("- name: Open or update the issue", 1)[1]
        self.assertIn('if [ "$GITHUB_EVENT_NAME" != schedule ]; then dry=(--dry-run); fi', step)

    def test_permissions_are_read_only_but_for_the_tracking_job(self):
        top = self.text.split("\npermissions:\n", 1)[1].split("\n\n", 1)[0]
        self.assertEqual(top.strip(), "contents: read")
        self.assertEqual(self.text.count("issues: write"), 1)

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

    def test_the_run_name_is_the_one_the_release_check_looks_for(self):
        # A nightly is named after the suite and the branch it measures, nothing more (players.run_title).
        block = self.text.split("\nrun-name: >-\n", 1)[1].split("\n\non:", 1)[0]
        name = " ".join(line.strip() for line in block.splitlines())
        self.assertTrue(name.startswith("Benchmark players (${{ github.event_name == 'schedule' && 'nightly' || inputs.suite }}"), name)
        self.assertTrue(name.endswith(") on ${{ github.event_name == 'schedule' && 'develop' || github.ref_name }}"), name)
        self.assertEqual(P.run_title("nightly", "develop"), "Benchmark players (nightly) on develop")


if __name__ == "__main__":
    unittest.main()
