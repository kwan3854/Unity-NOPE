#!/usr/bin/env python3
"""Unit tests for check_ratchet.py (a loosened gate fails without the ratchet-loosening label).
Run: python3 .github/scripts/test_check_ratchet.py"""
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
import check_ratchet as cr  # noqa: E402


def entry(file, region="NOPE_UNITASK", mutants=10, killed=8, lines=20, covered=18, branches=10, bcovered=6):
    return {"file": file, "region": region, "mutants": mutants, "killed": killed, "lines": lines, "linesCovered": covered,
            "branches": branches, "branchesCovered": bcovered, "members": 3, "unreferenced": 1}


BASE = {"about": "test", "entries": [entry("Result/Map.cs"), entry("Result/Map.cs", "NOPE_AWAITABLE", 6, 1),
                                     entry("Maybe/Select.cs", "NOPE_UNITASK", branches=52, bcovered=[37, 38])]}
FLOORS = {"maxAboveFloor": 10,
          "projects": {"P": {"frameworks": ["net8.0", "net9.0"], "minPassed": 10},
                       "Q": {"frameworks": ["net9.0"], "minPassed": {"net9.0": 5}}},
          "unity": {"ci-mono": {"editmode": 0, "playmode": 9}, "ci-il2cpp": {"standalone": 9}}}
SMOKE = {"_doc": "x", "unitask": ["S.One", "S.Two"], "awaitable": ["S.Three"]}
EDITORCONFIG = ("root = true\n[*.cs]\nindent_size = 4\n[Assets/Tests/Suite/**.cs]\n"
                "dotnet_diagnostic.RS0030.severity = error\n[Assets/Tests/Suite/UnitySmoke/**.cs]\n"
                "dotnet_diagnostic.RS0030.severity = none\n")
# The regression benchmark suite's baseline.json (#97), with an entry of every kind the ratchet judges.
REGRESSION = {
    "release": "v1.6.0",
    "commit": "5" * 40,
    "catalogue": {"S1.100": {"kind": "sync", "ops": 1000, "zero_allocation": True},
                  "S4": {"kind": "sync", "ops": 1000, "zero_allocation": False},
                  "S5": {"kind": "sync", "ops": 1000, "zero_allocation": False},
                  "A4": {"kind": "async", "ops": 1000, "zero_allocation": False, "defines": ["NOPE_UNITASK"]}},
    "allocation_ceilings": [{"scenario": "S5", "against": "v1.6.0", "bytes_per_op": 0, "issue": 200}],
    "allocation_increases": [{"scenario": "A4", "against": "v1.6.0", "bytes_per_op": 120, "reason": "x", "issue": 97,
                              "framework": "net8.0"}],
    "declared": [{"kind": "worst-case", "scenario": "S4", "against": "v1.6.0", "issue": 82, "bound": 0.08,
                  "player_bound": 0.05, "work": "w", "targets": ["S1.100", "A4"],
                  "players": {"mono": {"ratio": 1.01, "table": "t"}}},
                 {"kind": "cross-runtime-trade", "scenario": "A4", "against": "v1.6.0", "issue": 83, "statement": "s",
                  "players": {"mono": {"ratio": 0.8, "table": "t"}, "il2cpp-release": {"ratio": 0.9, "table": "t"}}}],
}
REGRESSION_PATH = "dotnet/benchmarks/Regression/baseline.json"
FILES = {
    "docs/testing/baseline.json": json.dumps(BASE),
    "docs/testing/not-yet-referenced.unitask.txt": "// header\nA::B()  #64 File.cs\n",
    "docs/testing/not-yet-referenced.awaitable.txt": "// header\n",
    "dotnet/tests/flavor-parity-exceptions.txt": "// header\nN.T.A_UniTask_B  #63 why\n",
    "docs/testing/measurement-exclusions.txt": "// header\n",
    "dotnet/tests/unity-smoke-tests.json": json.dumps(SMOKE),
    "dotnet/tests/test-floors.json": json.dumps(FLOORS),
    "dotnet/build/BannedSymbols.txt": "T:System.Diagnostics.Stopwatch;no clocks\nT:System.Random;use Rng\n",
    ".editorconfig": EDITORCONFIG,
    REGRESSION_PATH: json.dumps(REGRESSION),
}


def git(root, *args):
    subprocess.run(["git", "-C", root, "-c", "user.name=t", "-c", "user.email=t@example.invalid"] + list(args),
                   check=True, capture_output=True)


class Repo(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = self.tmp.name
        git(self.root, "init", "-q")
        for path, content in FILES.items():
            self.write(path, content)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "base")

    def tearDown(self):
        self.tmp.cleanup()

    def write(self, path, content):
        full = Path(self.root, path)
        full.parent.mkdir(parents=True, exist_ok=True)
        full.write_text(content if isinstance(content, str) else json.dumps(content), encoding="utf-8")

    def remove(self, path):
        os.remove(os.path.join(self.root, path))

    def flags(self):
        return cr.loosened(self.root, cr.resolve(self.root, "HEAD"))

    def run_main(self, *args, lookup=None):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = cr.main(["--root", self.root] + list(args), **({"lookup": lookup} if lookup else {}))
        return code, out.getvalue()


class LooseningTests(Repo):
    def assertFlags(self, expected):
        self.assertEqual(self.flags(), expected)

    def test_nothing_changed(self):
        self.assertFlags([])

    def test_tightening_is_not_flagged(self):
        raised = copy.deepcopy(BASE)
        raised["entries"][0]["killed"] = 9
        raised["entries"][2]["branchesCovered"] = 38
        raised["entries"].append(entry("Result/New.cs"))
        self.write("docs/testing/baseline.json", raised)
        self.write("docs/testing/not-yet-referenced.unitask.txt", "// header\n")
        self.write("dotnet/tests/flavor-parity-exceptions.txt", "// header, reworded\n")
        self.write("dotnet/tests/unity-smoke-tests.json", dict(SMOKE, unitask=["S.One", "S.Two", "S.Four"]))
        floors = copy.deepcopy(FLOORS)
        floors["maxAboveFloor"] = 5
        floors["projects"]["P"]["minPassed"] = 12
        floors["unity"]["ci-mono"]["playmode"] = 10
        floors["unity"]["ci-new"] = {"playmode": 3}
        self.write("dotnet/tests/test-floors.json", floors)
        self.write("dotnet/build/BannedSymbols.txt", FILES["dotnet/build/BannedSymbols.txt"] + "T:System.Threading.Timer;x\n")
        self.write(".editorconfig", EDITORCONFIG.replace("indent_size = 4", "indent_size = 2"))
        tighter = copy.deepcopy(REGRESSION)
        tighter["catalogue"]["S4"]["zero_allocation"] = True                      # a zero-allocation mark set
        tighter["catalogue"]["S6"] = {"kind": "sync", "ops": 1000, "zero_allocation": True}  # a scenario added
        tighter["allocation_ceilings"].append({"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 90, "issue": 201})
        tighter["allocation_increases"][0]["bytes_per_op"] = 110                  # an increase lowered
        tighter["declared"][0].update(bound=0.05, player_bound=0.04, targets=["S1.100", "A4", "S5"])
        tighter["declared"][1]["players"]["mono"]["ratio"] = 0.7
        tighter["declared"].pop()                                                 # a trade removed
        self.write(REGRESSION_PATH, tighter)
        self.assertFlags([])

    def test_a_lowered_baseline(self):
        lowered = copy.deepcopy(BASE)
        lowered["entries"][0]["killed"] = 5                      # a lower count
        lowered["entries"][0]["lines"] = 24                      # a larger denominator, same count
        lowered["entries"][2]["branchesCovered"] = [36, 38]      # a range that reaches lower (Neon: [16, 17] -> [15, 16])
        self.write("docs/testing/baseline.json", lowered)
        self.assertFlags([
            "baseline.json: the branch coverage of Maybe/Select.cs (NOPE_UNITASK) was lowered from 37-38 of 52 (71.2%) "
            "to 36-38 of 52 (69.2%)",
            "baseline.json: the mutation score of Result/Map.cs (NOPE_UNITASK) was lowered from 8 of 10 (80.0%) to 5 of 10 (50.0%)",
            "baseline.json: the line coverage of Result/Map.cs (NOPE_UNITASK) was lowered from 18 of 20 (90.0%) to 18 of 24 (75.0%)",
        ])

    def test_a_removed_entry_an_emptied_metric_and_a_deleted_baseline(self):
        changed = copy.deepcopy(BASE)
        changed["entries"].pop(1)
        changed["entries"][0]["branches"] = 0
        changed["entries"][0]["branchesCovered"] = 0
        self.write("docs/testing/baseline.json", changed)
        self.assertFlags([
            "baseline.json: the entry Result/Map.cs (NOPE_AWAITABLE) was removed",
            "baseline.json: the branch coverage of Result/Map.cs (NOPE_UNITASK) has nothing to measure any more: "
            "6 of 10 (60.0%) before, 0 of 0 now",
        ])
        self.remove("docs/testing/baseline.json")
        self.assertFlags(["docs/testing/baseline.json was deleted"])

    def test_lines_added_to_a_list(self):
        self.write("docs/testing/not-yet-referenced.unitask.txt", "// header\nA::B()  #64 File.cs\nA::C()  #64 File.cs\n")
        self.write("docs/testing/not-yet-referenced.awaitable.txt", "// header\nA::D() without an issue\n")
        self.write("dotnet/tests/flavor-parity-exceptions.txt", "// header\nN.T.A_UniTask_B  #63 reworded\nN.T.C  #63 x\n")
        self.write("docs/testing/measurement-exclusions.txt", "// header\nPackages/Unity-NOPE/Runtime/X.cs  #70 x\n")
        self.assertFlags([
            "not-yet-referenced.unitask.txt: A::C() was added",
            "not-yet-referenced.awaitable.txt: A::D() without an issue was added",
            "flavor-parity-exceptions.txt: N.T.C was added",
            "measurement-exclusions.txt: Packages/Unity-NOPE/Runtime/X.cs was added",
        ])

    def test_a_list_that_is_new(self):
        self.remove("dotnet/tests/flavor-parity-exceptions.txt")
        git(self.root, "commit", "-q", "-am", "no list")
        self.write("dotnet/tests/flavor-parity-exceptions.txt", "N.T.A  #63 why\nN.T.B  #63 why\n")
        self.assertFlags(["dotnet/tests/flavor-parity-exceptions.txt is new, with 2 line(s)"])

    def test_a_removed_smoke_test_or_smoke_set(self):
        self.write("dotnet/tests/unity-smoke-tests.json", {"unitask": ["S.One"]})
        self.assertFlags(["unity-smoke-tests.json: the awaitable smoke set was removed",
                          "unity-smoke-tests.json: the unitask smoke test S.Two was removed"])
        self.remove("dotnet/tests/unity-smoke-tests.json")
        self.assertFlags(["dotnet/tests/unity-smoke-tests.json was deleted"])

    def test_lowered_or_removed_floors(self):
        floors = copy.deepcopy(FLOORS)
        floors["projects"]["P"]["minPassed"] = {"net8.0": 10, "net9.0": 8}      # lowered for one framework
        floors["projects"]["Q"]["frameworks"] = []                               # framework gone
        floors["projects"]["Q"]["minPassed"] = {}
        floors["unity"]["ci-mono"]["playmode"] = 7
        del floors["unity"]["ci-mono"]["editmode"]
        del floors["unity"]["ci-il2cpp"]
        self.write("dotnet/tests/test-floors.json", floors)
        self.assertFlags([
            "test-floors.json: the floor of P (net9.0) was lowered from 10 to 8",
            "test-floors.json: the floor of Q (net9.0) was removed",
            "test-floors.json: the Unity job ci-il2cpp was removed",
            "test-floors.json: the floor of ci-mono editmode was removed",
            "test-floors.json: the floor of ci-mono playmode was lowered from 9 to 7",
        ])

    def test_a_removed_project_and_max_above_floor(self):
        floors = copy.deepcopy(FLOORS)
        del floors["projects"]["Q"]
        floors["maxAboveFloor"] = 50
        self.write("dotnet/tests/test-floors.json", floors)
        self.assertFlags(["test-floors.json: maxAboveFloor was raised from 10 to 50",
                          "test-floors.json: the project Q was removed"])
        del floors["maxAboveFloor"]
        self.write("dotnet/tests/test-floors.json", floors)
        self.assertEqual(self.flags()[0], "test-floors.json: maxAboveFloor was removed")
        self.remove("dotnet/tests/test-floors.json")
        self.assertFlags(["dotnet/tests/test-floors.json was deleted"])

    def test_banned_symbols_and_the_analyzer_scope(self):
        self.write("dotnet/build/BannedSymbols.txt", "T:System.Random;use Rng\n")
        self.write(".editorconfig", EDITORCONFIG.replace("RS0030.severity = error", "RS0030.severity = warning"))
        flags = self.flags()
        self.assertEqual(flags[0], "BannedSymbols.txt: T:System.Diagnostics.Stopwatch is no longer banned")
        self.assertTrue(flags[1].startswith(".editorconfig: the switches of the banned-API analyzer (RS0030) changed"), flags)
        self.assertEqual(len(flags), 2)

    # Fable and Neon, PR #133 (delta reviews on c98c8d3): a nested .editorconfig turned RS0030 off and the Ratchet
    # passed; so would a .globalconfig or an MSBuild switch.
    def test_any_analyzer_config_and_the_msbuild_switches(self):
        self.write("Assets/Tests/Suite/Maybe/.editorconfig", "[*.cs]\ndotnet_diagnostic.RS0030.severity = none\n")
        self.write("Assets/Tests/.editorconfig", "root = true\n")
        self.write("dotnet/.globalconfig", "is_global = true\ndotnet_analyzer_diagnostic.severity = none\n")
        self.write("Assets/Tests/Suite/.editorconfig", "[*.cs]\nindent_size = 2\n")  # no switch: not flagged
        self.assertFlags([
            "Assets/Tests/.editorconfig: the switches of the banned-API analyzer (RS0030) changed: none before, "
            "['root = true'] now",
            "Assets/Tests/Suite/Maybe/.editorconfig: the switches of the banned-API analyzer (RS0030) changed: none "
            "before, ['dotnet_diagnostic.RS0030.severity = none'] now",
            "dotnet/.globalconfig: the switches of the banned-API analyzer (RS0030) changed: none before, "
            "['dotnet_analyzer_diagnostic.severity = none', 'is_global = true'] now"])

    def test_msbuild_lines_count_by_direction(self):
        props = ('<Project>\n  <!-- RS0030 is an error in the suite -->\n  <PropertyGroup>\n'
                 '    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>\n  </PropertyGroup>\n  <ItemGroup>\n'
                 '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" />\n  </ItemGroup>\n</Project>\n')
        self.write("dotnet/build/A.props", props)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "analyzer")
        self.assertFlags([])  # adding the analyzer tightens
        self.write("dotnet/build/A.props", props.replace("<!-- RS0030 is an error in the suite -->",
                                                         "<!-- RS0030: a comment\n  over two lines -->"))
        self.assertFlags([])  # an XML comment is no switch
        self.write("dotnet/build/A.props", props.replace(
            '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" />\n',
            "").replace("<PropertyGroup>\n", "<PropertyGroup>\n    <NoWarn>$(NoWarn);RS0030</NoWarn>\n"))
        self.assertFlags([
            'dotnet/build/A.props: `<PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" />` was removed '
            "(the banned-API analyzer, its list or warnings as errors)",
            "dotnet/build/A.props: `<NoWarn>$(NoWarn);RS0030</NoWarn>` was added (it can switch the banned-API analyzer off)"])
        self.write("dotnet/build/A.props", props.replace(">true<", ">false<"))
        self.assertEqual(len(self.flags()), 2)

    def test_a_floor_that_is_not_a_number(self):
        floors = copy.deepcopy(FLOORS)
        floors["projects"]["P"]["minPassed"] = "10"
        floors["unity"]["ci-mono"]["playmode"] = True
        self.write("dotnet/tests/test-floors.json", floors)
        self.assertFlags(["test-floors.json: the floor of P (net8.0) is not a number any more: '10'",
                          "test-floors.json: the floor of P (net9.0) is not a number any more: '10'",
                          "test-floors.json: the floor of ci-mono playmode is not a number any more: True"])


class RegressionBaselineTests(Repo):
    """dotnet/benchmarks/Regression/baseline.json (#97): each way to loosen the benchmark gates, and what is not one."""

    def flags_after(self, change):
        cfg = copy.deepcopy(REGRESSION)
        change(cfg)
        self.write(REGRESSION_PATH, cfg)
        return self.flags()

    def test_an_added_or_raised_allocation_record(self):
        def add(cfg):
            cfg["allocation_increases"].append({"scenario": "S4", "against": "v1.6.0", "bytes_per_op": 184,
                                                "reason": "y", "issue": 98})
        self.assertEqual(self.flags_after(add), [
            "Regression/baseline.json: an allocation increase of S4 (net8.0, 184 B/op) was added",
            "Regression/baseline.json: an allocation increase of S4 (net9.0, 184 B/op) was added"])

        def raise_(cfg):
            cfg["allocation_increases"][0]["bytes_per_op"] = 150
        self.assertEqual(self.flags_after(raise_), [
            "Regression/baseline.json: the allocation increase of A4 (net8.0) was raised from 120 to 150 B/op"])

        def widen(cfg):
            del cfg["allocation_increases"][0]["framework"]
        self.assertEqual(self.flags_after(widen), [
            "Regression/baseline.json: an allocation increase of A4 (net9.0, 120 B/op) was added"])

    def test_a_raised_or_removed_allocation_ceiling(self):
        def raise_(cfg):
            cfg["allocation_ceilings"][0]["bytes_per_op"] = 97.6
        self.assertEqual(self.flags_after(raise_), [
            "Regression/baseline.json: the allocation ceiling of S5 (net8.0) was raised from 0 to 97.6 B/op",
            "Regression/baseline.json: the allocation ceiling of S5 (net9.0) was raised from 0 to 97.6 B/op"])

        def remove(cfg):
            cfg["allocation_ceilings"] = []
        self.assertEqual(self.flags_after(remove), [
            "Regression/baseline.json: the allocation ceiling of S5 (net8.0, 0 B/op) was removed",
            "Regression/baseline.json: the allocation ceiling of S5 (net9.0, 0 B/op) was removed"])

        def narrow(cfg):
            cfg["allocation_ceilings"][0]["framework"] = "net9.0"
        self.assertEqual(self.flags_after(narrow), [
            "Regression/baseline.json: the allocation ceiling of S5 (net8.0, 0 B/op) was removed"])

    def test_an_added_or_widened_declaration(self):
        def add(cfg):
            cfg["declared"].append(dict(cfg["declared"][0], scenario="S5"))
        self.assertEqual(self.flags_after(add), ["Regression/baseline.json: a worst-case declaration for S5 was added"])

        def kind(cfg):
            cfg["declared"][1]["kind"] = "worst-case"
            cfg["declared"][1].update(bound=0.1, work="w", targets=["S4"])
        self.assertIn("Regression/baseline.json: a worst-case declaration for A4 was added", self.flags_after(kind))

        def widen(cfg):
            cfg["declared"][0]["bound"] = 0.15
            del cfg["declared"][0]["player_bound"]
            cfg["declared"][0]["targets"] = ["S1.100"]
            cfg["declared"][0]["players"]["mono"]["ratio"] = 1.04
            del cfg["declared"][1]["players"]["il2cpp-release"]
            cfg["declared"][1]["players"]["mono"]["ratio"] = 0.95
        self.assertEqual(self.flags_after(widen), [
            "Regression/baseline.json: players.il2cpp-release of the cross-runtime-trade A4 was removed",
            "Regression/baseline.json: players.mono.ratio of the cross-runtime-trade A4 was raised from 0.8 to 0.95",
            "Regression/baseline.json: the bound of the worst case S4 was raised from 0.08 to 0.15",
            "Regression/baseline.json: the player_bound of the worst case S4 was raised from 0.05 to 0.1",
            "Regression/baseline.json: the target A4 of the worst case S4 was removed",
            "Regression/baseline.json: players.mono.ratio of the worst-case S4 was raised from 1.01 to 1.04"])

        def repeat(cfg):
            cfg["declared"].append(copy.deepcopy(cfg["declared"][0]))
        self.assertEqual(self.flags_after(repeat), [
            "Regression/baseline.json: there are two worst-case declarations for S4"])

    def test_a_release_moved_down(self):
        def down(cfg):
            cfg["release"] = "v1.5.0"
        self.assertEqual(self.flags_after(down), ["Regression/baseline.json: release was moved down from v1.6.0 to v1.5.0"])

    def test_a_release_moved_up_lets_the_entries_of_the_last_release_go(self):
        def up(cfg):
            cfg.update(release="v1.7.0", commit="7" * 40, allocation_ceilings=[], allocation_increases=[], declared=[])
        self.assertEqual(self.flags_after(up), [])

        def up_and_raise(cfg):
            cfg.update(release="v1.7.0", commit="7" * 40)
            cfg["allocation_ceilings"][0].update(against="v1.7.0", bytes_per_op=10)
        self.assertEqual(len(self.flags_after(up_and_raise)), 2)

    def test_a_removed_scenario_or_a_cleared_mark(self):
        def remove(cfg):
            del cfg["catalogue"]["A4"]
        self.assertEqual(self.flags_after(remove), ["Regression/baseline.json: the scenario A4 was removed from the catalogue"])

        def clear(cfg):
            cfg["catalogue"]["S1.100"]["zero_allocation"] = False
            cfg["catalogue"]["S4"]["kind"] = "exceptional"
            cfg["catalogue"]["S5"]["ops"] = 2000
        self.assertEqual(self.flags_after(clear), [
            "Regression/baseline.json: the zero-allocation mark of S1.100 was cleared",
            "Regression/baseline.json: the kind of S4 changed from sync to exceptional",
            "Regression/baseline.json: the ops of S5 were raised from 1000 to 2000 (every B/op figure divides by them)"])

        def empty(cfg):
            cfg["catalogue"] = {}
        self.assertEqual(len(self.flags_after(empty)), 4)

    def test_a_deleted_or_new_file(self):
        self.remove(REGRESSION_PATH)
        self.assertEqual(self.flags(), ["dotnet/benchmarks/Regression/baseline.json was deleted"])
        git(self.root, "commit", "-q", "-am", "no benchmark baseline")
        self.write(REGRESSION_PATH, REGRESSION)  # new, and it arrives with a record and declarations
        self.assertEqual(self.flags(), [
            "Regression/baseline.json: an allocation increase of A4 (net8.0, 120 B/op) was added",
            "Regression/baseline.json: a cross-runtime-trade declaration for A4 was added",
            "Regression/baseline.json: a worst-case declaration for S4 was added"])
        empty = dict(REGRESSION, allocation_increases=[], declared=[])
        self.write(REGRESSION_PATH, empty)
        self.assertEqual(self.flags(), [])  # this PR's own file: a catalogue, no record

    def test_a_loosening_fails_without_the_label(self):
        def add(cfg):
            cfg["allocation_increases"][0]["bytes_per_op"] = 121
        self.flags_after(add)
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 1, out)
        self.assertIn("::error title=Ratchet (loosened)::Regression/baseline.json: the allocation increase of A4", out)
        code, out = self.run_main("--base-ref", "HEAD", "--allow-loosening", "label ratchet-loosening")
        self.assertEqual(code, 0, out)

    def test_a_file_it_cannot_read_fails_closed(self):
        for content in ("{ not json", [], dict(REGRESSION, release="latest"), dict(REGRESSION, catalogue=["S4"]),
                        dict(REGRESSION, allocation_increases={"A4": 1}),
                        dict(REGRESSION, allocation_increases=[{"scenario": "A4", "bytes_per_op": "120"}]),
                        dict(REGRESSION, declared=[{"kind": "worst-case"}])):
            with self.subTest(content=content):
                self.write(REGRESSION_PATH, content)
                code, out = self.run_main("--base-ref", "HEAD")
                self.assertEqual(code, 2, out)
        text = json.dumps(REGRESSION).replace('"bytes_per_op": 120', '"bytes_per_op": NaN')
        self.write(REGRESSION_PATH, text)
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 2, out)
        self.assertIn("finite bytes_per_op", out)


class FailClosedTests(Repo):
    def test_a_base_that_does_not_resolve(self):
        for ref in ("", "no-such-branch", "HEAD^1", "0000000000000000000000000000000000000000"):
            with self.subTest(ref=ref):
                code, out = self.run_main("--base-ref", ref)
                self.assertEqual(code, 2, out)
                self.assertIn("::error title=Ratchet::cannot compare the gate files with the base", out)

    def test_a_gate_file_that_is_not_json(self):
        self.write("dotnet/tests/test-floors.json", "{ not json")
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 2, out)
        self.assertIn("test-floors.json is not valid JSON", out)

    def test_a_gate_file_with_the_wrong_shape(self):
        for path, content in (("dotnet/tests/test-floors.json", dict(FLOORS, unity={"ci-mono": ["playmode", 9]})),
                              ("dotnet/tests/test-floors.json", ["not", "an", "object"]),
                              ("dotnet/tests/unity-smoke-tests.json", ["S.One"])):
            with self.subTest(path=path, content=content):
                self.write(path, content)
                code, out = self.run_main("--base-ref", "HEAD")
                self.assertEqual(code, 2, out)
                self.assertIn("does not have the shape", out)
                self.write(path, FILES[path])

    def test_a_baseline_entry_without_a_metric(self):
        broken = copy.deepcopy(BASE)
        del broken["entries"][0]["branches"]
        self.write("docs/testing/baseline.json", broken)
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 2, out)


class CommandLineTests(Repo):
    def lower(self):
        floors = copy.deepcopy(FLOORS)
        floors["projects"]["P"]["minPassed"] = 9
        self.write("dotnet/tests/test-floors.json", floors)

    def test_nothing_loosened_passes(self):
        summary = Path(self.root, "summary.md")
        code, out = self.run_main("--base-ref", "HEAD", "--summary", str(summary))
        self.assertEqual(code, 0, out)
        self.assertIn("No gate is loosened.", summary.read_text(encoding="utf-8"))

    def test_a_loosening_fails_without_the_label(self):
        self.lower()
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 1, out)
        self.assertIn("::error title=Ratchet (loosened)::test-floors.json: the floor of P (net8.0) was lowered from 10 to 9", out)
        self.assertIn("the label ratchet-loosening", out)

    def test_the_label_allows_it_and_lists_it(self):
        self.lower()
        summary = Path(self.root, "summary.md")
        code, out = self.run_main("--base-ref", "HEAD", "--allow-loosening", "label ratchet-loosening",
                                  "--summary", str(summary))
        self.assertEqual(code, 0, out)
        self.assertIn("::warning title=Ratchet (allowed)::test-floors.json: the floor of P (net8.0)", out)
        self.assertIn("allowed: label ratchet-loosening", summary.read_text(encoding="utf-8"))

    def test_a_push_needs_a_merged_pull_request_with_the_label(self):
        self.lower()
        sha = "a" * 40
        for found, code_ in (((142, True), 0), ((142, False), 1), (None, 1)):
            with self.subTest(found=found):
                code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", sha,
                                          lookup=lambda repo, s, found=found: found)
                self.assertEqual(code, code_, out)
        code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", sha,
                                  lookup=lambda repo, s: (_ for _ in ()).throw(RuntimeError("HTTP 502")))
        self.assertEqual(code, 1, out)
        self.assertIn("HTTP 502", out)

    def test_a_push_says_how_to_allow_it(self):
        self.lower()
        code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", "a" * 40,
                                  lookup=lambda repo, s: (142, False))
        self.assertEqual(code, 1, out)
        self.assertIn("A label added to a merged pull request does not run this check again: add it, then re-run", out)
        self.assertNotIn("adding it runs this check again", out)

    def test_a_push_without_a_loosening_does_not_ask_github(self):
        code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", "a" * 40,
                                  lookup=lambda repo, s: self.fail("asked GitHub"))
        self.assertEqual(code, 0, out)

    def test_the_repository_files_can_be_read(self):
        # The working tree may differ from HEAD locally; the files must be readable either way.
        root = str(Path(__file__).resolve().parents[2])
        self.assertIsInstance(cr.loosened(root, cr.resolve(root, "HEAD")), list)


HEAD_SHA = "h" * 40


def pull(number, head=HEAD_SHA, base="develop", state="open", labels=()):
    return {"number": number, "state": state, "head": {"sha": head}, "base": {"ref": base},
            "labels": [{"name": name} for name in labels]}


class ListPrsTests(unittest.TestCase):
    def test_the_open_prs_into_develop_on_the_head_with_their_labels_now(self):
        pages = (json.dumps([pull(42, labels=["documentation"]), pull(43, base="main"), pull(44, state="closed")])
                 + "\n" + json.dumps([pull(45, head="o" * 40), pull(46, labels=["ratchet-loosening"])])
                 + "\n" + json.dumps(pull(42, labels=["ratchet-loosening", "documentation"])))
        self.assertEqual(cr.open_prs(pages, HEAD_SHA), [
            {"number": 42, "labels": ["documentation", "ratchet-loosening"]},
            {"number": 46, "labels": ["ratchet-loosening"]}])
        self.assertEqual(cr.open_prs("[]", HEAD_SHA), [])

    def test_the_command_writes_the_outputs(self):
        with tempfile.TemporaryDirectory() as tmp:
            pulls, output = Path(tmp, "pulls.json"), Path(tmp, "out")
            pulls.write_text(json.dumps([pull(42, labels=["ratchet-loosening"])]), encoding="utf-8")
            with contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(cr.main(["--list-prs", HEAD_SHA, "--pulls", str(pulls), "--github-output", str(output)]), 0)
            self.assertEqual(output.read_text(encoding="utf-8"),
                             'prs=[{"number":42,"labels":["ratchet-loosening"]}]\ncount=1\n')
            for broken in ("[{\"no\": 1}]", "not json"):
                pulls.write_text(broken, encoding="utf-8")
                with contextlib.redirect_stdout(io.StringIO()) as out:
                    self.assertEqual(cr.main(["--list-prs", HEAD_SHA, "--pulls", str(pulls)]), 2)
                self.assertIn("cannot list the open pull requests", out.getvalue())


class JudgeHeadTests(Repo):
    """A pull_request run: the head is merged afresh into origin's develop, and the labels of --prs decide."""

    def setUp(self):
        super().setUp()
        self.origin = tempfile.TemporaryDirectory()
        git(self.origin.name, "init", "-q", "--bare")
        git(self.root, "remote", "add", "origin", self.origin.name)
        git(self.root, "push", "-q", "origin", "HEAD:refs/heads/develop")
        git(self.root, "checkout", "-q", "-b", "feature")

    def tearDown(self):
        self.origin.cleanup()
        super().tearDown()

    def commit(self, message):
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", message)
        return subprocess.run(["git", "-C", self.root, "rev-parse", "HEAD"], capture_output=True, text=True).stdout.strip()

    def judge(self, head, *prs):
        return self.run_main("--judge-head", head, "--prs", json.dumps([{"number": n, "labels": list(l)} for n, l in prs]))

    def lowered_head(self):
        floors = copy.deepcopy(FLOORS)
        floors["projects"]["P"]["minPassed"] = 9
        self.write("dotnet/tests/test-floors.json", floors)
        return self.commit("lower")

    def test_the_labels_of_every_pr_on_the_head_decide(self):
        head = self.lowered_head()
        for prs, expected in (([(42, ())], 1), ([(42, ("ratchet-loosening",))], 0),
                              ([(42, ("ratchet-loosening",)), (46, ("documentation",))], 1)):
            with self.subTest(prs=prs):
                git(self.root, "checkout", "-q", "feature")
                code, out = self.judge(head, *prs)
                self.assertEqual(code, expected, out)
                self.assertIn("test-floors.json: the floor of P (net8.0) was lowered from 10 to 9", out)
                if expected:
                    self.assertIn("the pull request #{} does not carry the label ratchet-loosening".format(prs[-1][0]), out)

    def test_it_judges_a_fresh_merge_into_the_tip_of_develop(self):
        head = self.lowered_head()
        # develop moves on: it lowers the same floor (allowed on its own PR); merged, the PR changes nothing more.
        git(self.root, "checkout", "-q", "-b", "tip", "HEAD~1")
        floors = copy.deepcopy(FLOORS)
        floors["projects"]["P"]["minPassed"] = 9
        self.write("dotnet/tests/test-floors.json", floors)
        self.commit("develop lowers it")
        git(self.root, "push", "-q", "origin", "HEAD:refs/heads/develop")
        code, out = self.judge(head, (42, ()))
        self.assertEqual(code, 0, out)
        self.assertIn("nothing loosened", out)

    def test_a_head_that_does_not_merge_or_a_wrong_prs_fails_closed(self):
        head = self.lowered_head()
        git(self.root, "checkout", "-q", "-b", "tip", "HEAD~1")
        floors = copy.deepcopy(FLOORS)
        floors["projects"]["P"]["minPassed"] = 12
        self.write("dotnet/tests/test-floors.json", floors)
        self.commit("develop raises it")
        git(self.root, "push", "-q", "origin", "HEAD:refs/heads/develop")
        code, out = self.judge(head, (42, ("ratchet-loosening",)))
        self.assertEqual(code, 2, out)
        self.assertIn("does not merge cleanly into develop", out)
        for prs in ("", "[]", "{\"number\": 42}", "[{\"number\": \"42\", \"labels\": []}]"):
            with self.subTest(prs=prs):
                code, out = self.run_main("--judge-head", head, "--prs", prs)
                self.assertEqual(code, 2, out)


if __name__ == "__main__":
    unittest.main()
