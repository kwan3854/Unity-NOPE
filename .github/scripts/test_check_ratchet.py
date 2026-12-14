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
HOP = "Assets/Tests/Suite/A.cs  N.T.Allocates  pragma  `var other = new Thread(body);`  #179 a thread that allocates\n"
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
# The players' noise floor (#97 phase 2): one blocking, one advisory, one informational configuration.
PLAYER_FLOOR = {
    "il2cpp-release": {"runs": [{}, {}, {}], "mixed_range": [0.99, 1.04], "mixed_p90_deviation": 0.016,
                       "time_gate": ["blocking", "why"],
                       # #188: the floor of the statistic the gate compares, of pairs of runs confirmed by a second run.
                       "gate": {"statistic": "fastest", "confirmed": True, "samples": 3, "cpus": ["A", "B"],
                                "range": [0.99, 1.02], "p90_deviation": 0.006, "marked_slower": [], "text": "t"}},
    "mono": {"runs": [{}, {}, {}], "mixed_range": [0.97, 1.12], "mixed_p90_deviation": 0.03,
             "time_gate": ["advisory", "why"]},
    "il2cpp-smaller": {"runs": [{}], "mixed_range": [0.99, 1.15], "mixed_p90_deviation": 0.02,
                       "time_gate": ["informational", "why"]},
}
PLAYER_FLOOR_PATH = "dotnet/benchmarks/Regression/results/players/noise-floor.json"
# The code-size budget (#83): headtohead.py sizes-gate --write's shape.
CODE_SIZE = {
    "schema": 1, "kind": "code-size budget", "about": "x", "threshold_percent": 10, "stale_percent": 2,
    "measured": {"run": "https://github.com/o/r/actions/runs/9", "commit": "c" * 40, "unity_version": "6000.0.85f2",
                 "target": "StandaloneLinux64", "format": "ELF64",
                 "il2cpp_compiler_configuration": "Release", "il2cpp_code_generation": "OptimizeSpeed",
                 "unity_packages": {"com.cysharp.unitask": "2.5.11", "com.unity.modules.jsonserialize": "1.0.0",
                                    "com.unity.toolchain.linux-x86_64": "2.0.11"},
                 "defines": {"base": ["NOPE_UNITASK"], "nope": ["NOPE_UNITASK"],
                             "both": ["NOPE_UNITASK", "NOPE_AWAITABLE"]},
                 "rows": {"base": ["A.completed.task.hand"], "nope": ["A.completed.task.hand", "A.completed.nope"],
                          "both": ["A.completed.task.hand", "A.completed.nope"]}},
    "deltas": {"nope over base": {"minimal": {"sections": 3268008, "code": 1529728},
                                  "high": {"sections": 542088, "code": 279776}},
               "both over base": {"minimal": {"sections": 4765196, "code": 2024384},
                                  "high": {"sections": 542088, "code": 279776}}},
}
CODE_SIZE_PATH = "docs/testing/code-size-budget.json"
FILES = {
    "docs/testing/baseline.json": json.dumps(BASE),
    "docs/testing/not-yet-referenced.unitask.txt": "// header\nA::B()  #64 File.cs\n",
    "docs/testing/not-yet-referenced.awaitable.txt": "// header\n",
    "dotnet/tests/flavor-parity-exceptions.txt": "// header\nN.T.A_UniTask_B  #63 why\n",
    "docs/testing/measurement-exclusions.txt": "// header\n",
    "docs/testing/thread-hops.txt": "// header\n" + HOP,
    "dotnet/tests/unity-smoke-tests.json": json.dumps(SMOKE),
    "dotnet/tests/test-floors.json": json.dumps(FLOORS),
    "dotnet/build/BannedSymbols.txt": "T:System.Diagnostics.Stopwatch;no clocks\nT:System.Random;use Rng\n",
    "dotnet/Directory.Build.props": (
        "<Project>\n  <PropertyGroup>\n    <EnableNETAnalyzers>true</EnableNETAnalyzers>\n"
        "    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>\n  </PropertyGroup>\n</Project>\n"
    ),
    "dotnet/build/NOPE.BannedApis.targets": (
        "<Project>\n  <ItemGroup>\n"
        '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" PrivateAssets="all" />\n'
        '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" Link="BannedSymbols.txt" />\n'
        "  </ItemGroup>\n</Project>\n"
    ),
    "dotnet/build/NOPE.Suite.targets": '<Project>\n  <Import Project="NOPE.BannedApis.targets" />\n</Project>\n',
    "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj": (
        '<Project Sdk="Microsoft.NET.Sdk">\n  <Import Project="../../build/NOPE.Suite.targets" />\n</Project>\n'
    ),
    ".editorconfig": EDITORCONFIG,
    REGRESSION_PATH: json.dumps(REGRESSION),
    PLAYER_FLOOR_PATH: json.dumps(PLAYER_FLOOR),
    CODE_SIZE_PATH: json.dumps(CODE_SIZE),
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

    def run_main(self, *args, lookup=None, approval=None):
        out = io.StringIO()
        kwargs = {}
        if lookup:
            kwargs["lookup"] = lookup
        if approval:
            kwargs["approval"] = approval
        with contextlib.redirect_stdout(out):
            code = cr.main(["--root", self.root] + list(args), **kwargs)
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

    def test_a_line_added_to_the_thread_hops_of_gate_7(self):
        # #179: the statements that may hop threads, a data file so that this check sees an added one.
        self.write("docs/testing/thread-hops.txt", "// header, reworded\n" + HOP.replace("allocates", "allocates, reworded"))
        self.assertFlags([])
        self.write("docs/testing/thread-hops.txt", "// header\n")
        self.assertFlags([])
        added = HOP.replace("Allocates", "Races")
        moved = HOP.replace("  pragma  ", "  unity-only  ")
        widened = HOP.replace("new Thread(body);", "new Thread(() => Run());")
        self.write("docs/testing/thread-hops.txt", "// header\n" + HOP + added + moved + widened)
        key = lambda line: cr.ISSUE_SUFFIX.sub("", line.strip())  # noqa: E731
        self.assertFlags(sorted("thread-hops.txt: {} was added".format(key(line)) for line in (added, moved, widened)))
        self.remove("docs/testing/thread-hops.txt")
        git(self.root, "commit", "-q", "-am", "no list")
        self.write("docs/testing/thread-hops.txt", "// header\n" + HOP + added)
        self.assertFlags(["docs/testing/thread-hops.txt is new, with 2 line(s)"])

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

    def test_unity_skipped_pin_tightening_and_loosening(self):
        # Adding unitySkipped or lowering a pinned skip count (#162/#164) is a tightening; raising the debug
        # job's playmode skip count is allowed only when the optimized twin's playmode floor rises by at least
        # skip_rise + debug_rise (without lowering the debug floor); every other raise, corruption, or removal
        # is a loosening (#163).
        base = copy.deepcopy(FLOORS)
        base["unity"]["ci-mono-6000.0.85f2"] = {"editmode": 23, "playmode": 1100}
        base["unity"]["ci-mono-debug-6000.0.85f2"] = {"editmode": 23, "playmode": 1002}
        base["unitySkipped"] = {"ci-mono-debug-6000.0.85f2": {"editmode": 0, "playmode": 100}}
        self.write("dotnet/tests/test-floors.json", base)
        self.assertFlags([])  # adding unitySkipped where base had none tightens
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "pinned skips")

        # Lowering the pin (fewer skips, e.g. #162 / #164) is fine without a label.
        tighter = copy.deepcopy(base)
        tighter["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["playmode"] = 2
        self.write("dotnet/tests/test-floors.json", tighter)
        self.assertFlags([])

        # Raise covered by the optimized twin: pure allocation tests (+5 twin, +0 debug, +5 skipped).
        covered_pure = copy.deepcopy(base)
        covered_pure["unity"]["ci-mono-6000.0.85f2"]["playmode"] = 1105
        covered_pure["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["playmode"] = 105
        self.write("dotnet/tests/test-floors.json", covered_pure)
        self.assertFlags([])

        # Raise covered by the optimized twin alongside regular tests (#242/#268 shape: +20 twin, +15 debug, +5 skipped).
        covered_mixed = copy.deepcopy(base)
        covered_mixed["unity"]["ci-mono-6000.0.85f2"]["playmode"] = 1120
        covered_mixed["unity"]["ci-mono-debug-6000.0.85f2"]["playmode"] = 1017
        covered_mixed["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["playmode"] = 105
        self.write("dotnet/tests/test-floors.json", covered_mixed)
        self.assertFlags([])

        # Raise beyond the twin: twin rises less than skip_rise + debug_rise (+4 twin vs +5 skipped).
        beyond_twin = copy.deepcopy(base)
        beyond_twin["unity"]["ci-mono-6000.0.85f2"]["playmode"] = 1104
        beyond_twin["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["playmode"] = 105
        self.write("dotnet/tests/test-floors.json", beyond_twin)
        self.assertFlags([
            "test-floors.json: the pinned skip count of ci-mono-debug-6000.0.85f2 playmode was raised from 100 to 105",
        ])

        # Raise beyond the twin when regular tests already consume the twin rise (+5 twin, +5 debug, +3 skipped).
        consumed_by_debug = copy.deepcopy(base)
        consumed_by_debug["unity"]["ci-mono-6000.0.85f2"]["playmode"] = 1105
        consumed_by_debug["unity"]["ci-mono-debug-6000.0.85f2"]["playmode"] = 1007
        consumed_by_debug["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["playmode"] = 103
        self.write("dotnet/tests/test-floors.json", consumed_by_debug)
        self.assertFlags([
            "test-floors.json: the pinned skip count of ci-mono-debug-6000.0.85f2 playmode was raised from 100 to 103",
        ])

        # Raise on editmode (no twin exception) or without raising the twin, plus removing a platform pin.
        looser = copy.deepcopy(base)
        looser["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["playmode"] = 105
        del looser["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["editmode"]
        self.write("dotnet/tests/test-floors.json", looser)
        self.assertFlags([
            "test-floors.json: the pinned skip count of ci-mono-debug-6000.0.85f2 editmode was removed",
            "test-floors.json: the pinned skip count of ci-mono-debug-6000.0.85f2 playmode was raised from 100 to 105",
        ])

        editmode_raise = copy.deepcopy(base)
        editmode_raise["unity"]["ci-mono-6000.0.85f2"]["editmode"] = 25
        editmode_raise["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["editmode"] = 2
        self.write("dotnet/tests/test-floors.json", editmode_raise)
        self.assertFlags([
            "test-floors.json: the pinned skip count of ci-mono-debug-6000.0.85f2 editmode was raised from 0 to 2",
        ])

        # Removing the entire unitySkipped section flags the removal.
        removed = copy.deepcopy(base)
        del removed["unitySkipped"]
        self.write("dotnet/tests/test-floors.json", removed)
        self.assertFlags(["test-floors.json: the pinned skip count of Unity job ci-mono-debug-6000.0.85f2 was removed"])

        # Corrupting the value flags it.
        corrupt = copy.deepcopy(base)
        corrupt["unitySkipped"]["ci-mono-debug-6000.0.85f2"]["playmode"] = True
        self.write("dotnet/tests/test-floors.json", corrupt)
        self.assertFlags([
            "test-floors.json: the pinned skip count of ci-mono-debug-6000.0.85f2 playmode is not a number any more: True",
        ])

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
        self.write("dotnet/tests/NOPE.Tests/NOPE.Tests.csproj",
                   '<Project Sdk="Microsoft.NET.Sdk">\n  <Import Project="../../build/NOPE.Suite.targets" />\n'
                   '  <Import Project="../../build/A.props" />\n</Project>\n')
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "analyzer")
        self.assertFlags([])  # committed baseline is clean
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

    # #161 / #255 B1: build-file watch is derived from analyzed projects (no false positives on unrelated projects;
    # fails closed if BannedSymbols.txt exists and no .csproj imports the analyzer).
    def test_build_file_watch_is_scoped_to_analyzed_projects_and_fails_closed_when_empty(self):
        self.write("dotnet/tools/Measure/Measure.csproj", '<Project Sdk="Microsoft.NET.Sdk">\n</Project>\n')
        self.write("dotnet/tools/FlavorTwins/FlavorTwins.csproj", '<Project Sdk="Microsoft.NET.Sdk">\n</Project>\n')
        self.write("dotnet/benchmarks/HeadToHead/Variants/HeadToHead.targets", "<Project>\n</Project>\n")
        self.write("Assets/Tests/AnalyzerProbe/Raised/Raised.ruleset",
                   '<RuleSet Name="R" ToolsVersion="17.0"><Rules AnalyzerId="x"><Rule Id="NOPE001" Action="Warning" /></Rules></RuleSet>\n')
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "unrelated projects")
        self.assertFlags([])

        # Edits to projects/targets/rulesets that do not reach BannedApiAnalyzers produce zero flags.
        self.write("dotnet/tools/Measure/Measure.csproj",
                   '<Project Sdk="Microsoft.NET.Sdk">\n'
                   '  <PropertyGroup Condition="\'$(TargetFramework)\' == \'net9.0\'">\n'
                   '    <NoWarn>$(NoWarn);CA1062</NoWarn>\n  </PropertyGroup>\n</Project>\n')
        self.write("dotnet/tools/FlavorTwins/FlavorTwins.csproj",
                   '<Project Sdk="Microsoft.NET.Sdk">\n  <ItemGroup>\n'
                   '    <ProjectReference Include="../../src/NOPE.Analyzers/NOPE.Analyzers.csproj" OutputItemType="Analyzer" />\n'
                   '  </ItemGroup>\n</Project>\n')
        self.write("dotnet/benchmarks/HeadToHead/Variants/HeadToHead.targets",
                   '<Project>\n  <PropertyGroup Condition="\'$(H2HAdapters)\' == \'true\'" />\n</Project>\n')
        self.write("Assets/Tests/AnalyzerProbe/Raised/Raised.ruleset",
                   '<RuleSet Name="R" ToolsVersion="17.0"><Rules AnalyzerId="x"><Rule Id="NOPE001" Action="Warning" />'
                   '<Rule Id="NOPE003" Action="Warning" /></Rules></RuleSet>\n')
        self.assertFlags([])

        # Fail closed (CannotRead) when BannedSymbols.txt exists in base but no .csproj imports the analyzer.
        self.remove("dotnet/tests/NOPE.Tests/NOPE.Tests.csproj")
        git(self.root, "add", "-A")
        git(self.root, "commit", "-q", "-m", "empty analyzed set")
        with self.assertRaises(cr.CannotRead):
            self.flags()

    # #161 / #255 B2 & B3: <Import, <Compile Include= outside suite scope, RunAnalyzersDuringBuild /
    # EnableNETAnalyzers / TreatWarningsAsErrors=false, shadowing Directory.Build.props, and CDATA bypass.
    def test_b2_b3_import_compile_outside_scope_and_cdata_vectors(self):
        suite_targets = FILES["dotnet/build/NOPE.Suite.targets"]
        csproj = FILES["dotnet/tests/NOPE.Tests/NOPE.Tests.csproj"]
        dir_props = FILES["dotnet/Directory.Build.props"]

        # Reviewer B2 case 1: importing a non-standard .xml file with RunAnalyzers=false.
        self.write("dotnet/build/NOPE.Suite.Local.xml", "<Project><PropertyGroup><RunAnalyzers>false</RunAnalyzers></PropertyGroup></Project>\n")
        self.write("dotnet/build/NOPE.Suite.targets",
                   suite_targets.replace("</Project>", '  <Import Project="NOPE.Suite.Local.xml" />\n</Project>'))
        flags = self.flags()
        self.assertTrue(any("<Import" in f and "NOPE.Suite.targets" in f for f in flags), flags)
        self.assertTrue(any("RunAnalyzers" in f and "NOPE.Suite.Local.xml" in f for f in flags), flags)

        # Reviewer B2 case 2: <Compile Include= outside suite suppression scope (single-line and multi-line).
        for snippet in (
            '  <ItemGroup><Compile Include="$(MSBuildThisFileDirectory)SuiteSuppressions.cs" /></ItemGroup>\n',
            '  <ItemGroup><Compile\n    Include="$(MSBuildThisFileDirectory)SuiteSuppressions.cs" /></ItemGroup>\n',
            '  <ItemGroup><Compile Include="$(UnknownDir)SuiteSuppressions.cs" /></ItemGroup>\n',
            '  <ItemGroup><Compile Include="$(NopeTestsDir)Suite/../../Outside.cs" /></ItemGroup>\n',
            '  <ItemGroup><Compile Include="$(MSBuildProjectDirectory)/../../Assets/Tests/TestKit/KitSuppressions.cs" /></ItemGroup>\n',
        ):
            with self.subTest(compile_snippet=snippet.strip()):
                git(self.root, "checkout", "-q", "--", ".")
                git(self.root, "clean", "-fdq")
                self.write("dotnet/build/NOPE.Suite.targets", suite_targets.replace("</Project>", snippet + "</Project>"))
                flags = self.flags()
                self.assertTrue(any("outside the suite scope" in f for f in flags), flags)

        # Legitimate <Compile Include= inside suite scope (Assets/Tests/Regression/ or dotnet/tests/) passes.
        git(self.root, "checkout", "-q", "--", ".")
        git(self.root, "clean", "-fdq")
        self.write("dotnet/tests/NOPE.Tests/NOPE.Tests.csproj",
                   csproj.replace("</Project>",
                                  '  <ItemGroup><Compile Include="$(NopeTestsDir)Regression/NewCase.cs" /></ItemGroup>\n'
                                  '  <ItemGroup><Compile Include="Shims/Extra.cs" /></ItemGroup>\n</Project>'))
        self.assertFlags([])

        # Analyzer switches (RunAnalyzersDuringBuild, EnableNETAnalyzers, TreatWarningsAsErrors=false) and shadowing Directory.Build.props.
        for name, rel, content, needle in (
            ("RunAnalyzersDuringBuild", "dotnet/Directory.Build.props",
             dir_props.replace("</PropertyGroup>", "    <RunAnalyzersDuringBuild>false</RunAnalyzersDuringBuild>\n  </PropertyGroup>"),
             "RunAnalyzersDuringBuild"),
            ("EnableNETAnalyzers=false", "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj",
             csproj.replace("</Project>", "  <PropertyGroup><EnableNETAnalyzers>false</EnableNETAnalyzers></PropertyGroup>\n</Project>"),
             "EnableNETAnalyzers"),
            ("TreatWarningsAsErrors=false", "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj",
             csproj.replace("</Project>", "  <PropertyGroup><TreatWarningsAsErrors>false</TreatWarningsAsErrors></PropertyGroup>\n</Project>"),
             "TreatWarningsAsErrors"),
            ("empty shadowing Directory.Build.props", "dotnet/tests/Directory.Build.props",
             "<Project />\n",
             "shadow parent analyzer settings"),
        ):
            with self.subTest(case=name):
                git(self.root, "checkout", "-q", "--", ".")
                git(self.root, "clean", "-fdq")
                self.write(rel, content)
                flags = self.flags()
                self.assertTrue(any(needle in f for f in flags), (name, flags))

        # Reviewer B3 case: CDATA holding <!-- and --> cannot hide NoWarn / RunAnalyzers, and added <![CDATA[ is flagged.
        git(self.root, "checkout", "-q", "--", ".")
        git(self.root, "clean", "-fdq")
        self.write("dotnet/Directory.Build.props", dir_props.replace(
            "</Project>",
            "  <PropertyGroup>\n"
            "    <NopeNoteA><![CDATA[<!--]]></NopeNoteA>\n"
            "    <NoWarn>$(NoWarn);RS0030</NoWarn>\n"
            "    <RunAnalyzers>false</RunAnalyzers>\n"
            "    <NopeNoteB><![CDATA[-->]]></NopeNoteB>\n"
            "  </PropertyGroup>\n</Project>\n"))
        flags = self.flags()
        self.assertTrue(any("NoWarn" in f and "RS0030" in f for f in flags), flags)
        self.assertTrue(any("RunAnalyzers" in f for f in flags), flags)
        self.assertTrue(any("<![CDATA[" in f for f in flags), flags)

        # Even a benign added <![CDATA[ in a watched build file is flagged; a pre-existing <![CDATA[ in base is not.
        git(self.root, "checkout", "-q", "--", ".")
        git(self.root, "clean", "-fdq")
        self.write("dotnet/Directory.Build.props",
                   dir_props.replace("</Project>", "  <PropertyGroup><Note><![CDATA[benign]]></Note></PropertyGroup>\n</Project>\n"))
        flags = self.flags()
        self.assertTrue(any("<![CDATA[" in f for f in flags), flags)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "existing cdata")
        self.assertFlags([])

        # Unclosed CDATA or XML comment in a watched build file fails closed.
        for bad in (
            dir_props.replace("</Project>", "<Note><![CDATA[unclosed</Note></Project>\n"),
            dir_props.replace("</Project>", "<!-- unclosed comment\n</Project>\n"),
        ):
            with self.subTest(bad=bad[-40:]):
                self.write("dotnet/Directory.Build.props", bad)
                with self.assertRaises(cr.CannotRead):
                    self.flags()

    # #161 / #255 delta B1: <!DOCTYPE and <!ENTITY in watched build files are flagged (exit 1, not CannotRead)
    # and cannot open a fake XML comment to hide RunAnalyzers=false.
    def test_doctype_and_entity_in_watched_build_file_are_flagged_not_cannot_read(self):
        suite_targets = FILES["dotnet/build/NOPE.Suite.targets"]
        # Reviewer's exact case: entity expanding to "<!--" followed by RunAnalyzers=false and "-->".
        self.write(
            "dotnet/build/NOPE.Suite.targets",
            '<!DOCTYPE Project [ <!ENTITY nope "<!--"> ]>\n'
            "<Project>\n"
            "  <PropertyGroup>\n"
            "    <RunAnalyzers>false</RunAnalyzers>\n"
            "    <NopeEnd>--></NopeEnd>\n"
            "  </PropertyGroup>\n"
            + suite_targets.split("\n", 1)[1],
        )
        flags = self.flags()
        self.assertTrue(any("<!DOCTYPE or <!ENTITY" in f for f in flags), flags)
        self.assertTrue(any("RunAnalyzers" in f for f in flags), flags)
        # Reported as a loosening (exit 1) that can be approved if ever legitimate, not CannotRead (exit 2).
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 1, out)
        self.assertIn("<!DOCTYPE or <!ENTITY", out)
        code, out = self.run_main("--base-ref", "HEAD", "--allow-loosening", "label ratchet-loosening")
        self.assertEqual(code, 0, out)

        # Benign DOCTYPE or standalone ENTITY is also flagged as a loosening (exit 1), not CannotRead.
        for snippet in ("<!DOCTYPE Project>\n", '<!ENTITY extra "1">\n'):
            with self.subTest(snippet=snippet.strip()):
                git(self.root, "checkout", "-q", "--", ".")
                self.write("dotnet/build/NOPE.Suite.targets", snippet + suite_targets)
                flags = self.flags()
                self.assertTrue(any("<!DOCTYPE or <!ENTITY" in f for f in flags), flags)
                code, out = self.run_main("--base-ref", "HEAD")
                self.assertEqual(code, 1, out)

        # Unclosed DOCTYPE still fails closed (CannotRead).
        git(self.root, "checkout", "-q", "--", ".")
        self.write("dotnet/build/NOPE.Suite.targets", "<!DOCTYPE Project [\n" + suite_targets)
        with self.assertRaises(cr.CannotRead):
            self.flags()

    # #161 / #255 delta B2 + non-blocking CreateItem: import-redirecting MSBuild properties and ItemName="Compile".
    def test_import_redirect_properties_and_create_item_compile_are_flagged(self):
        dir_props = FILES["dotnet/Directory.Build.props"]
        suite_targets = FILES["dotnet/build/NOPE.Suite.targets"]

        # Reviewer's exact case: CustomAfterMicrosoftCommonTargets in Directory.Build.props pulling in an
        # unwatched .xml file that sets RunAnalyzers=false. Both the redirect property and the target file are flagged.
        self.write("dotnet/build/local.xml",
                   "<Project><PropertyGroup><RunAnalyzers>false</RunAnalyzers></PropertyGroup></Project>\n")
        self.write("dotnet/Directory.Build.props", dir_props.replace(
            "</PropertyGroup>",
            "    <CustomAfterMicrosoftCommonTargets>$(MSBuildThisFileDirectory)build/local.xml"
            "</CustomAfterMicrosoftCommonTargets>\n  </PropertyGroup>"))
        flags = self.flags()
        self.assertTrue(any("CustomAfterMicrosoftCommonTargets" in f and "Directory.Build.props" in f for f in flags), flags)
        self.assertTrue(any("RunAnalyzers" in f and "local.xml" in f for f in flags), flags)

        # Every import-redirecting property family in IMPORT_REDIRECT_PROPERTIES is flagged when added.
        props_to_test = (
            ("CustomBeforeMicrosoftCommonTargets", "a.targets"),
            ("CustomAfterMicrosoftCommonTargets", "a.targets"),
            ("CustomBeforeMicrosoftCSharpTargets", "a.targets"),
            ("CustomAfterMicrosoftCSharpTargets", "a.targets"),
            ("CustomBeforeMicrosoftCommonProps", "a.props"),
            ("CustomAfterMicrosoftCommonProps", "a.props"),
            ("ImportDirectoryBuildProps", "false"),
            ("ImportDirectoryBuildTargets", "false"),
            ("DirectoryBuildPropsPath", "other.props"),
            ("DirectoryBuildTargetsPath", "other.targets"),
            ("ImportProjectExtensionProps", "false"),
            ("ImportProjectExtensionTargets", "false"),
            ("MSBuildProjectExtensionsPath", "other/"),
            ("BaseIntermediateOutputPath", "other/"),
            ("ImportByWildcardBeforeMicrosoftCommonTargets", "false"),
            ("ImportUserLocationsByWildcardBeforeMicrosoftCommonProps", "false"),
            ("UsingMicrosoftNETSdk", "false"),
            ("AlternateCommonProps", "other.props"),
        )
        for prop, val in props_to_test:
            with self.subTest(prop=prop):
                git(self.root, "checkout", "-q", "--", ".")
                git(self.root, "clean", "-fdq")
                self.write("dotnet/Directory.Build.props", dir_props.replace(
                    "</PropertyGroup>",
                    "    <{p}>{v}</{p}>\n  </PropertyGroup>".format(p=prop, v=val)))
                flags = self.flags()
                self.assertTrue(any(prop in f and "import-redirecting" in f for f in flags), (prop, flags))

        # Changing the value of a multi-line import-redirecting property (without touching the tag line) is also flagged.
        git(self.root, "checkout", "-q", "--", ".")
        git(self.root, "clean", "-fdq")
        base_ml = dir_props.replace(
            "</PropertyGroup>",
            "    <CustomAfterMicrosoftCommonTargets>\n      build/a.xml\n    </CustomAfterMicrosoftCommonTargets>\n"
            "  </PropertyGroup>")
        self.write("dotnet/Directory.Build.props", base_ml)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "multiline redirect baseline")
        self.assertFlags([])
        self.write("dotnet/Directory.Build.props", base_ml.replace("build/a.xml", "build/b.xml"))
        flags = self.flags()
        self.assertTrue(any("customaftermicrosoftcommontargets" in f and "build/b.xml" in f for f in flags), flags)

        # Reviewer non-blocking: CreateItem adding to Compile via ItemName="Compile".
        git(self.root, "checkout", "-q", "--", ".")
        git(self.root, "clean", "-fdq")
        self.write("dotnet/build/NOPE.Suite.targets", suite_targets.replace(
            "</Project>",
            '  <Target Name="AddExtra" BeforeTargets="CoreCompile">\n'
            '    <CreateItem Include="$(MSBuildThisFileDirectory)Extra.cs">\n'
            '      <Output TaskParameter="Include" ItemName="Compile" />\n'
            '    </CreateItem>\n'
            '  </Target>\n</Project>'))
        flags = self.flags()
        self.assertTrue(any('ItemName="Compile"' in f for f in flags), flags)

    # #161 / #255 delta 2 B1: wrapping analyzer lines in Target/ProjectExtensions/Choose/When/Otherwise/UsingTask
    # or changing a keyword element's XML ancestor chain must be flagged.
    def test_structural_wrappers_and_ancestor_chain_changes_are_flagged(self):
        banned_targets = FILES["dotnet/build/NOPE.BannedApis.targets"]
        self.assertFlags([])

        # Reviewer's exact seeded cases: wrapping ItemGroup (or only AdditionalFiles) in <Target Name="NopeLater">
        # or <ProjectExtensions> without changing any keyword line.
        wrapped_target = (
            '<Project>\n  <Target Name="NopeLater">\n  <ItemGroup>\n'
            '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" PrivateAssets="all" />\n'
            '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" Link="BannedSymbols.txt" />\n'
            '  </ItemGroup>\n  </Target>\n</Project>\n'
        )
        self.write("dotnet/build/NOPE.BannedApis.targets", wrapped_target)
        flags = self.flags()
        self.assertTrue(any("structural MSBuild wrapper" in f and "<Target" in f for f in flags), flags)
        self.assertTrue(any("XML ancestor chain changed" in f and "BannedApiAnalyzers" in f for f in flags), flags)
        self.assertTrue(any("XML ancestor chain changed" in f and "BannedSymbols.txt" in f for f in flags), flags)

        # Smaller variant: move only AdditionalFiles into <Target Name="NopeLater"><ItemGroup>...</ItemGroup></Target>.
        git(self.root, "checkout", "-q", "--", ".")
        only_additional = (
            '<Project>\n  <ItemGroup>\n'
            '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" PrivateAssets="all" />\n'
            '  </ItemGroup>\n  <Target Name="NopeLater">\n  <ItemGroup>\n'
            '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" Link="BannedSymbols.txt" />\n'
            '  </ItemGroup>\n  </Target>\n</Project>\n'
        )
        self.write("dotnet/build/NOPE.BannedApis.targets", only_additional)
        flags = self.flags()
        self.assertTrue(any("structural MSBuild wrapper" in f and "<Target" in f for f in flags), flags)
        self.assertTrue(any("XML ancestor chain changed" in f and "BannedSymbols.txt" in f for f in flags), flags)

        # Every structural wrapper element: ProjectExtensions, Choose/When/Otherwise, UsingTask, and an unknown wrapper.
        cases = (
            ("ProjectExtensions",
             banned_targets.replace("<ItemGroup>", "<ProjectExtensions>\n  <ItemGroup>").replace("</ItemGroup>", "</ItemGroup>\n  </ProjectExtensions>"),
             "ProjectExtensions", True),
            ("Choose/When",
             banned_targets.replace("<ItemGroup>", "<Choose><When Condition=\"'1'=='0'\">\n  <ItemGroup>").replace("</ItemGroup>", "</ItemGroup>\n  </When></Choose>"),
             "Choose", True),
            ("Choose/Otherwise",
             banned_targets.replace("<ItemGroup>", "<Choose><Otherwise>\n  <ItemGroup>").replace("</ItemGroup>", "</ItemGroup>\n  </Otherwise></Choose>"),
             "Otherwise", True),
            ("UsingTask",
             banned_targets.replace("</Project>", '  <UsingTask TaskName="Skip" AssemblyFile="a.dll" />\n</Project>'),
             "UsingTask", False),
            ("unknown wrapper (ancestor chain catches it even without a wrapper keyword)",
             banned_targets.replace("<ItemGroup>", "<CustomSkip>\n  <ItemGroup>").replace("</ItemGroup>", "</ItemGroup>\n  </CustomSkip>"),
             "project/customskip/itemgroup/additionalfiles", True),
        )
        for name, content, needle, expect_chain in cases:
            with self.subTest(wrapper=name):
                git(self.root, "checkout", "-q", "--", ".")
                self.write("dotnet/build/NOPE.BannedApis.targets", content)
                flags = self.flags()
                self.assertTrue(any(needle in f for f in flags), (name, flags))
                if expect_chain:
                    self.assertTrue(any("XML ancestor chain changed" in f for f in flags), (name, flags))

        # Multi-line attribute edit on an existing <Target> (without touching the <Target line itself) is also flagged.
        git(self.root, "checkout", "-q", "--", ".")
        base_target = banned_targets.replace(
            "</Project>",
            '  <Target\n    Name="Hook"\n    BeforeTargets="Build">\n  </Target>\n</Project>')
        self.write("dotnet/build/NOPE.BannedApis.targets", base_target)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "existing target")
        self.assertFlags([])
        self.write("dotnet/build/NOPE.BannedApis.targets", base_target.replace('BeforeTargets="Build"', 'BeforeTargets="Never"'))
        flags = self.flags()
        self.assertTrue(any("structural MSBuild wrapper" in f and "<target" in f for f in flags), flags)

    # #161 / #255 delta 3 B1: escaped markup (&lt;/PropertyGroup&gt;) must NOT be unescaped before structural XML
    # parsing; legitimate &amp; in conditions or benign text must not flag.
    def test_escaped_markup_cannot_hide_property_wrap_and_legitimate_amp_passes(self):
        banned_targets = FILES["dotnet/build/NOPE.BannedApis.targets"]

        # Reviewer's exact seeded case: wrapping AdditionalFiles inside <PropertyGroup><NopeHold> with escaped
        # closing/opening tags (&lt;/NopeHold&gt;&lt;/PropertyGroup&gt;&lt;ItemGroup&gt;) so decoded text looked
        # like project/itemgroup/additionalfiles while MSBuild saw it inside NopeHold.
        escaped_wrap = (
            "<Project>\n  <ItemGroup>\n"
            '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" PrivateAssets="all" />\n'
            "  </ItemGroup>\n"
            "  <PropertyGroup><NopeHold>&lt;/NopeHold&gt;&lt;/PropertyGroup&gt;&lt;ItemGroup&gt;\n"
            '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" Link="BannedSymbols.txt" />\n'
            "  &lt;/ItemGroup&gt;&lt;PropertyGroup&gt;&lt;NopeHold&gt;</NopeHold></PropertyGroup>\n"
            "  <ItemGroup>\n  </ItemGroup>\n</Project>\n"
        )
        self.write("dotnet/build/NOPE.BannedApis.targets", escaped_wrap)
        flags = self.flags()
        self.assertTrue(
            any("XML ancestor chain changed" in f and "project/propertygroup/nopehold/additionalfiles" in f
                for f in flags),
            flags,
        )

        # Wrapping the entire ItemGroup with escaped markup also flags both PackageReference and AdditionalFiles.
        git(self.root, "checkout", "-q", "--", ".")
        escaped_group_wrap = (
            "<Project>\n"
            "  <PropertyGroup><NopeHold>&lt;/NopeHold&gt;&lt;/PropertyGroup&gt;\n"
            "  <ItemGroup>\n"
            '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" PrivateAssets="all" />\n'
            '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" Link="BannedSymbols.txt" />\n'
            "  </ItemGroup>\n"
            "  &lt;PropertyGroup&gt;&lt;NopeHold&gt;</NopeHold></PropertyGroup>\n"
            "</Project>\n"
        )
        self.write("dotnet/build/NOPE.BannedApis.targets", escaped_group_wrap)
        flags = self.flags()
        self.assertTrue(any("BannedApiAnalyzers" in f and "XML ancestor chain changed" in f for f in flags), flags)
        self.assertTrue(any("BannedSymbols.txt" in f and "XML ancestor chain changed" in f for f in flags), flags)

        # Entity-encoded keyword in text node (&#82;S0030) is still caught via text-node unescaping.
        git(self.root, "checkout", "-q", "--", ".")
        self.write("dotnet/build/NOPE.BannedApis.targets",
                   banned_targets.replace("</Project>", "  <PropertyGroup><NoWarn>&#82;S0030</NoWarn></PropertyGroup>\n</Project>"))
        flags = self.flags()
        self.assertTrue(any("RS0030" in f for f in flags), flags)

        # Legitimate &amp; in a condition (pre-existing in a watched file or added in an unwatched project) and
        # legitimate &amp; in benign text inside a watched file must NOT flag.
        git(self.root, "checkout", "-q", "--", ".")
        with_cond = banned_targets.replace(
            "</Project>",
            '  <PropertyGroup Condition="\'$(A)\' == \'1\' &amp;&amp; \'$(B)\' == \'2\'">\n'
            "    <Description>Alpha &amp; Beta</Description>\n"
            "  </PropertyGroup>\n</Project>",
        )
        self.write("dotnet/build/NOPE.BannedApis.targets", with_cond)
        self.write("dotnet/tools/Measure/Measure.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n")
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "baseline with amp condition")
        self.assertFlags([])
        # Benign edit with &amp; in watched file + adding &amp;&amp; Condition in unwatched project: 0 flags.
        self.write("dotnet/build/NOPE.BannedApis.targets",
                   with_cond.replace("Alpha &amp; Beta", "Gamma &amp; Delta"))
        self.write("dotnet/tools/Measure/Measure.csproj",
                   '<Project Sdk="Microsoft.NET.Sdk">\n'
                   '  <PropertyGroup Condition="\'$(A)\' == \'1\' &amp;&amp; \'$(B)\' == \'2\'" />\n'
                   "</Project>\n")
        self.assertFlags([])

    # #161: RS0030 build-file vectors from #133 reviews (Fable finding 2, Neon finding 2). One seeded case per vector.
    def test_rs0030_build_file_vectors_are_each_flagged(self):
        banned_targets = (
            '<Project>\n  <ItemGroup>\n'
            '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" />\n'
            '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" />\n'
            '  </ItemGroup>\n</Project>\n'
        )
        suite_targets = '<Project>\n  <Import Project="NOPE.BannedApis.targets" />\n</Project>\n'
        csproj = '<Project Sdk="Microsoft.NET.Sdk">\n  <Import Project="../../build/NOPE.Suite.targets" />\n</Project>\n'
        self.write("dotnet/build/NOPE.BannedApis.targets", banned_targets)
        self.write("dotnet/build/NOPE.Suite.targets", suite_targets)
        self.write("dotnet/tests/NOPE.Tests/NOPE.Tests.csproj", csproj)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "rs0030 baseline")
        self.assertFlags([])

        vectors = (
            ("Directory.Build.props NoWarn with variable indirection",
             "dotnet/Directory.Build.props",
             "<Project><PropertyGroup><NoWarn>$(NoWarn);$(NopeRule)30</NoWarn></PropertyGroup></Project>\n",
             "NoWarn"),
            ("Directory.Build.targets WarningsNotAsErrors",
             "dotnet/Directory.Build.targets",
             "<Project><PropertyGroup><WarningsNotAsErrors>RS0030</WarningsNotAsErrors></PropertyGroup></Project>\n",
             "WarningsNotAsErrors"),
            ("Directory.Build.props WarningLevel=0",
             "dotnet/Directory.Build.props",
             "<Project><PropertyGroup><WarningLevel>0</WarningLevel></PropertyGroup></Project>\n",
             "WarningLevel"),
            ("CodeAnalysisRuleSet property in csproj",
             "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj",
             csproj.replace("</Project>", "  <PropertyGroup><CodeAnalysisRuleSet>off.ruleset</CodeAnalysisRuleSet></PropertyGroup>\n</Project>"),
             "CodeAnalysisRuleSet"),
            ("new .ruleset file",
             "dotnet/tests/NOPE.Tests/off.ruleset",
             '<RuleSet Name="Off"><Rules AnalyzerId="x"><Rule Id="RS0030" Action="None" /></Rules></RuleSet>\n',
             ".ruleset"),
            ("CompilerResponseFile property in csproj",
             "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj",
             csproj.replace("</Project>", "  <PropertyGroup><CompilerResponseFile>csc.rsp</CompilerResponseFile></PropertyGroup>\n</Project>"),
             "CompilerResponseFile"),
            ("new csc.rsp file",
             "dotnet/tests/NOPE.Tests/csc.rsp",
             "-nowarn:RS0030\n",
             ".rsp"),
            ("new Directory.Build.rsp file",
             "dotnet/Directory.Build.rsp",
             "-p:RunAnalyzers=false\n",
             ".rsp"),
            ("AdditionalFiles Remove in Directory.Build.targets",
             "dotnet/Directory.Build.targets",
             '<Project><ItemGroup><AdditionalFiles Remove="@(AdditionalFiles)" /></ItemGroup></Project>\n',
             "AdditionalFiles"),
            ("Analyzer Remove in Directory.Build.targets",
             "dotnet/Directory.Build.targets",
             '<Project><Target Name="D" BeforeTargets="CoreCompile"><ItemGroup><Analyzer Remove="@(Analyzer)" /></ItemGroup></Target></Project>\n',
             "Analyzer"),
            ("ItemGroup Condition=false in NOPE.BannedApis.targets",
             "dotnet/build/NOPE.BannedApis.targets",
             banned_targets.replace("<ItemGroup>", '<ItemGroup Condition="false">'),
             'Condition="false"'),
            ("multi-line ItemGroup Condition=false in NOPE.BannedApis.targets",
             "dotnet/build/NOPE.BannedApis.targets",
             banned_targets.replace("<ItemGroup>", '<ItemGroup\n    Condition="false">'),
             'Condition="false"'),
            ("ImportGroup Condition=false in NOPE.Suite.targets",
             "dotnet/build/NOPE.Suite.targets",
             '<Project>\n  <ImportGroup Condition="false">\n    <Import Project="NOPE.BannedApis.targets" />\n  </ImportGroup>\n</Project>\n',
             'Condition="false"'),
            ("removing NOPE.Suite.targets import from NOPE.Tests.csproj",
             "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj",
             '<Project Sdk="Microsoft.NET.Sdk">\n</Project>\n',
             "NOPE.Suite.targets"),
            ("XML character entity escape for RS0030 and WarningLevel",
             "dotnet/Directory.Build.props",
             "<Project><PropertyGroup><NoWarn>$(NoWarn);&#82;S0030</NoWarn><&#87;arningLevel>0</&#87;arningLevel></PropertyGroup></Project>\n",
             "RS0030"),
        )
        for name, rel, content, needle in vectors:
            with self.subTest(vector=name):
                git(self.root, "checkout", "-q", "--", ".")
                git(self.root, "clean", "-fdq")
                self.write(rel, content)
                flags = self.flags()
                self.assertTrue(flags, "{} produced no Ratchet flag".format(name))
                self.assertTrue(any(needle in f for f in flags), (name, flags))

        # Deleting a .ruleset or .rsp file is a tightening, never a loosening.
        git(self.root, "checkout", "-q", "--", ".")
        git(self.root, "clean", "-fdq")
        self.write("dotnet/Directory.Build.rsp", "-p:RunAnalyzers=false\n")
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "add rsp")
        self.remove("dotnet/Directory.Build.rsp")
        self.assertFlags([])

    # #150/#161: BuildRegions.UnityRegionAllowedFiles and its guards are watched by Ratchet.
    def test_unity_region_allowed_files_ratchet(self):
        build_regions = (
            "namespace NOPE.Tools.ApiCoverage\n{\n    internal static class BuildRegions\n    {\n"
            '        public static readonly IReadOnlyList<string> UnityRegionAllowedFiles = new[]\n'
            '        {\n            "Maybe/Maybe.Alive.cs",\n            "Maybe/MaybeAliveExtensions.cs",\n        };\n'
            '        private static readonly Regex PublicModifier = new Regex(@"\\bpublic\\b", RegexOptions.Compiled);\n'
            "        public static void OfLines(string name) { if (!IsUnityRegionAllowed(name) || PublicModifier.IsMatch(name)) { } }\n"
            "        internal static bool IsUnityRegionAllowed(string name) { return string.Equals(name, UnityRegionAllowedFiles[0]); }\n"
            "    }\n}\n"
        )
        self.write(cr.BUILD_REGIONS, build_regions)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "build regions")
        self.assertFlags([])

        # Adding a file to UnityRegionAllowedFiles is a loosening.
        self.write(cr.BUILD_REGIONS, build_regions.replace(
            '"Maybe/MaybeAliveExtensions.cs",',
            '"Maybe/MaybeAliveExtensions.cs",\n            "Result/Map.cs",'))
        self.assertFlags([
            "BuildRegions.cs: Result/Map.cs was added to UnityRegionAllowedFiles "
            "(code inside #if UNITY_5_3_OR_NEWER is not compiled by .NET gates 2 to 4)"])

        # Removing an entry tightens (no loosening).
        self.write(cr.BUILD_REGIONS, build_regions.replace('            "Maybe/MaybeAliveExtensions.cs",\n', ""))
        self.assertFlags([])

        # Removing or weakening IsUnityRegionAllowed or PublicModifier fails closed (CannotRead).
        for broken in (
            build_regions.replace("if (!IsUnityRegionAllowed(name) || ", "if ("),
            build_regions.replace("|| PublicModifier.IsMatch(name)", ""),
            build_regions.replace(r'@"\bpublic\b"', r'@"\bpublic_never\b"'),
            build_regions.replace("return string.Equals(name, UnityRegionAllowedFiles[0]);", "return true;"),
            build_regions.replace("string.Equals(name, UnityRegionAllowedFiles[0])", 'name.EndsWith("/" + UnityRegionAllowedFiles[0])'),
            build_regions.replace("UnityRegionAllowedFiles", "RenamedList"),
        ):
            with self.subTest(broken=broken[:80]):
                self.write(cr.BUILD_REGIONS, broken)
                with self.assertRaises(cr.CannotRead):
                    self.flags()

        # Deleting BuildRegions.cs is a loosening.
        self.remove(cr.BUILD_REGIONS)
        self.assertFlags([cr.BUILD_REGIONS + " was deleted"])

    def test_a_floor_that_is_not_a_number(self):
        floors = copy.deepcopy(FLOORS)
        floors["projects"]["P"]["minPassed"] = "10"
        floors["unity"]["ci-mono"]["playmode"] = True
        self.write("dotnet/tests/test-floors.json", floors)
        self.assertFlags(["test-floors.json: the floor of P (net8.0) is not a number any more: '10'",
                          "test-floors.json: the floor of P (net9.0) is not a number any more: '10'",
                          "test-floors.json: the floor of ci-mono playmode is not a number any more: True"])


class BaselineMoveTests(Repo):
    """#206: an entry whose code moved to another file, declared with movedFrom on the new entry."""
    MAP = "Packages/Unity-NOPE/Runtime/Core/Result/Map.cs"
    MAPPED = "Packages/Unity-NOPE/Runtime/Core/Result/Mapped.cs"
    SELECT = "Packages/Unity-NOPE/Runtime/Core/Maybe/Select.cs"

    def setUp(self):
        super().setUp()
        self.write(self.MAP, "// Map\n")
        self.write(self.SELECT, "// Select\n")
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "sources")

    def moved(self, *changes):
        """BASE with Result/Map.cs's two entries moved to Result/Mapped.cs, which it writes; each change edits the new
        entries."""
        self.write(self.MAPPED, "// Map, moved\n")
        head = copy.deepcopy(BASE)
        unitask, awaitable = head["entries"][0], head["entries"][1]
        for e in (unitask, awaitable):
            e.update(file="Result/Mapped.cs", movedFrom="Result/Map.cs")
        for change in changes:
            change(unitask, awaitable)
        return head

    def assertFlags(self, expected):
        self.assertEqual(self.flags(), expected)

    def test_a_declared_move_with_the_same_numbers_or_higher_ones_is_not_a_loosening(self):
        self.remove(self.MAP)
        self.write("docs/testing/baseline.json", self.moved())
        self.assertFlags([])

        def higher(unitask, awaitable):
            unitask.update(mutants=12, killed=10, lines=[22, 23], linesCovered=[21, 22], members=4, unreferenced=0)
        self.write("docs/testing/baseline.json", self.moved(higher))
        self.assertFlags([])

    def test_a_move_of_an_analyzer_file_is_read_under_dotnet_src(self):
        analyzer = "dotnet/src/NOPE.Analyzers/A.cs"
        base = copy.deepcopy(BASE)
        base["entries"].append(entry("NOPE.Analyzers/A.cs", "none"))
        self.write("docs/testing/baseline.json", base)
        self.write(analyzer, "// A\n")
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "analyzer")
        self.remove(analyzer)
        self.write("dotnet/src/NOPE.Analyzers/B.cs", "// A, moved\n")
        head = copy.deepcopy(base)
        head["entries"][-1].update(file="NOPE.Analyzers/B.cs", movedFrom="NOPE.Analyzers/A.cs")
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([])

    def test_a_move_without_moved_from_is_a_removed_entry(self):
        self.remove(self.MAP)
        head = self.moved()
        for e in head["entries"][:2]:
            del e["movedFrom"]
        self.write("docs/testing/baseline.json", head)
        self.assertFlags(["baseline.json: the entry Result/Map.cs (NOPE_AWAITABLE) was removed",
                          "baseline.json: the entry Result/Map.cs (NOPE_UNITASK) was removed"])

    def test_the_old_file_still_there_or_never_in_the_base(self):
        head = self.moved()
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([
            "baseline.json: Result/Mapped.cs (NOPE_AWAITABLE) claims to be the moved entry Result/Map.cs (NOPE_AWAITABLE), "
            "but Packages/Unity-NOPE/Runtime/Core/Result/Map.cs is still there at the head",
            "baseline.json: Result/Mapped.cs (NOPE_UNITASK) claims to be the moved entry Result/Map.cs (NOPE_UNITASK), "
            "but Packages/Unity-NOPE/Runtime/Core/Result/Map.cs is still there at the head",
            "baseline.json: the entry Result/Map.cs (NOPE_AWAITABLE) was removed",
            "baseline.json: the entry Result/Map.cs (NOPE_UNITASK) was removed",
        ])
        # Result/Gone.cs has an entry in the base but no file there: its path cannot be checked, so it cannot move.
        base = copy.deepcopy(BASE)
        base["entries"].append(entry("Result/Gone.cs"))
        self.write("docs/testing/baseline.json", base)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "an entry without its file")
        self.write("Packages/Unity-NOPE/Runtime/Core/Result/Here.cs", "// Here\n")
        head = copy.deepcopy(base)
        head["entries"][-1].update(file="Result/Here.cs", movedFrom="Result/Gone.cs")
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([
            "baseline.json: Result/Here.cs (NOPE_UNITASK) claims to be the moved entry Result/Gone.cs (NOPE_UNITASK), "
            "but Packages/Unity-NOPE/Runtime/Core/Result/Gone.cs is not a file of the base",
            "baseline.json: the entry Result/Gone.cs (NOPE_UNITASK) was removed",
        ])

    def test_a_move_to_another_region_or_a_file_without_that_entry(self):
        self.remove(self.MAP)
        self.remove(self.SELECT)

        def other_region(unitask, awaitable):
            unitask["region"] = "none"
        head = self.moved(other_region)
        self.write("Packages/Unity-NOPE/Runtime/Core/Maybe/Selected.cs", "// Selected\n")
        head["entries"][2].update(file="Maybe/Selected.cs", region="NOPE_UNITASK", movedFrom="Maybe/Nothing.cs")
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([
            "baseline.json: Maybe/Selected.cs (NOPE_UNITASK) claims to be the moved entry Maybe/Nothing.cs (NOPE_UNITASK), "
            "but the base has no NOPE_UNITASK entry of Maybe/Nothing.cs; "
            "Packages/Unity-NOPE/Runtime/Core/Maybe/Nothing.cs is not a file of the base",
            "baseline.json: Result/Mapped.cs (none) claims to be the moved entry Result/Map.cs (none), but the base has no "
            "none entry of Result/Map.cs (it has NOPE_AWAITABLE, NOPE_UNITASK; a move keeps its region)",
            "baseline.json: the entry Maybe/Select.cs (NOPE_UNITASK) was removed",
            "baseline.json: the entry Result/Map.cs (NOPE_UNITASK) was removed",
        ])

    def test_one_old_entry_claimed_twice_or_still_at_the_head(self):
        self.remove(self.MAP)
        head = self.moved()
        self.write("Packages/Unity-NOPE/Runtime/Core/Result/Mapped2.cs", "// Map, moved twice\n")
        head["entries"].append(dict(head["entries"][0], file="Result/Mapped2.cs"))
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([
            "baseline.json: Result/Mapped.cs (NOPE_UNITASK), Result/Mapped2.cs (NOPE_UNITASK) claims to be the moved entry "
            "Result/Map.cs (NOPE_UNITASK), but 2 entries claim it (Result/Mapped.cs (NOPE_UNITASK), Result/Mapped2.cs "
            "(NOPE_UNITASK)); one old entry moves to one new entry",
            "baseline.json: the entry Result/Map.cs (NOPE_UNITASK) was removed",
        ])
        head = self.moved()
        head["entries"].append(entry("Result/Map.cs"))
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([
            "baseline.json: Result/Mapped.cs (NOPE_UNITASK) claims to be the moved entry Result/Map.cs (NOPE_UNITASK), "
            "but the head still has that entry",
        ])

    def test_every_number_is_compared_on_its_own(self):
        self.remove(self.MAP)
        for field, value, said in (("killed", 7, "its killed is 7 below the old entry's 8"),
                                   ("mutants", 9, "its mutants is 9 below the old entry's 10"),
                                   ("lines", 19, "its lines is 19 below the old entry's 20"),
                                   ("linesCovered", [17, 18], "its linesCovered is [17, 18] below the old entry's 18"),
                                   ("branches", 9, "its branches is 9 below the old entry's 10"),
                                   ("branchesCovered", 5, "its branchesCovered is 5 below the old entry's 6"),
                                   ("members", 2, "its members is 2 below the old entry's 3"),
                                   ("unreferenced", 2, "its unreferenced is 2 above the old entry's 1")):
            with self.subTest(field=field):
                self.write("docs/testing/baseline.json", self.moved(lambda u, a: u.update({field: value})))
                flags = self.flags()
                self.assertEqual(len(flags), 2, flags)
                self.assertIn(said, flags[0])
                self.assertTrue(flags[0].startswith("baseline.json: Result/Mapped.cs (NOPE_UNITASK) claims to be the moved "
                                                    "entry Result/Map.cs (NOPE_UNITASK), but "), flags[0])
                self.assertEqual(flags[1], "baseline.json: the entry Result/Map.cs (NOPE_UNITASK) was removed")

    def test_more_code_with_the_same_counts_is_a_lower_ratio(self):
        self.remove(self.MAP)
        self.write("docs/testing/baseline.json", self.moved(lambda u, a: u.update(lines=40)))
        self.assertFlags([
            "baseline.json: Result/Mapped.cs (NOPE_UNITASK) claims to be the moved entry Result/Map.cs (NOPE_UNITASK), but "
            "its line coverage is lower: 18 of 40 (45.0%) against 18 of 20 (90.0%)",
            "baseline.json: the entry Result/Map.cs (NOPE_UNITASK) was removed",
        ])

    def test_moved_from_on_an_entry_the_base_has_is_not_read(self):
        # The PR after a move keeps the field: it changes nothing, and it cannot move another entry.
        self.remove(self.MAP)
        head = copy.deepcopy(BASE)
        head["entries"][2]["movedFrom"] = "Result/Map.cs"
        head["entries"] = head["entries"][2:]
        self.write("docs/testing/baseline.json", head)
        self.assertFlags(["baseline.json: the entry Result/Map.cs (NOPE_AWAITABLE) was removed",
                          "baseline.json: the entry Result/Map.cs (NOPE_UNITASK) was removed"])

    def test_a_number_missing_or_not_whole_or_a_bad_moved_from_cannot_be_read(self):
        self.remove(self.MAP)
        for change, message in ((lambda u, a: u.pop("members"), "baseline.json: Result/Mapped.cs (NOPE_UNITASK) has no members"),
                                (lambda u, a: u.update(killed="8"), "killed is not a whole number of at least 0 or a [lowest, highest] range"),
                                (lambda u, a: u.update(lines=[21, 20]), "lines is not a whole number of at least 0 or a [lowest, highest] range"),
                                (lambda u, a: u.update(movedFrom=["Result/Map.cs"]), "the movedFrom of Result/Mapped.cs (NOPE_UNITASK) is not a file name"),
                                (lambda u, a: u.update(movedFrom=""), "the movedFrom of Result/Mapped.cs (NOPE_UNITASK) is not a file name")):
            with self.subTest(message=message):
                self.write("docs/testing/baseline.json", self.moved(change))
                with self.assertRaises(cr.CannotRead) as caught:
                    self.flags()
                self.assertIn(message, str(caught.exception))
        base = copy.deepcopy(BASE)
        del base["entries"][0]["unreferenced"]
        self.write("docs/testing/baseline.json", base)
        git(self.root, "add", "docs/testing/baseline.json")
        git(self.root, "commit", "-q", "-m", "a base entry without unreferenced")
        self.write("docs/testing/baseline.json", self.moved())
        with self.assertRaises(cr.CannotRead) as caught:
            self.flags()
        self.assertIn("the base's docs/testing/baseline.json: Result/Map.cs (NOPE_UNITASK) has no unreferenced", str(caught.exception))

    def commit_base(self, base, *files):
        """Makes base the committed baseline.json, with the given source files."""
        for path in files:
            self.write(path, "// " + path + "\n")
        self.write("docs/testing/baseline.json", base)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "base for the test")

    def test_a_move_stays_on_its_side_of_the_analyzers_and_the_runtime(self):
        # check_baseline.BUILDS puts region none in the UniTask build and in the Analyzers: same region, other build.
        base = copy.deepcopy(BASE)
        base["entries"] += [entry("NOPE.Analyzers/A.cs", "none"), entry("Result/Core.cs", "none")]
        self.commit_base(base, "dotnet/src/NOPE.Analyzers/A.cs", "Packages/Unity-NOPE/Runtime/Core/Result/Core.cs")
        self.remove("dotnet/src/NOPE.Analyzers/A.cs")
        self.remove("Packages/Unity-NOPE/Runtime/Core/Result/Core.cs")
        self.write("Packages/Unity-NOPE/Runtime/Core/Result/FakeMoved.cs", "// from the analyzers\n")
        self.write("dotnet/src/NOPE.Analyzers/C.cs", "// from the runtime\n")
        head = copy.deepcopy(base)
        head["entries"][-2].update(file="Result/FakeMoved.cs", movedFrom="NOPE.Analyzers/A.cs")
        head["entries"][-1].update(file="NOPE.Analyzers/C.cs", movedFrom="Result/Core.cs")
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([
            "baseline.json: Result/FakeMoved.cs (none) claims to be the moved entry NOPE.Analyzers/A.cs (none), but "
            "Result/FakeMoved.cs (none) is a runtime file and NOPE.Analyzers/A.cs is an analyzer file: a move stays "
            "on its side",
            "baseline.json: NOPE.Analyzers/C.cs (none) claims to be the moved entry Result/Core.cs (none), but "
            "NOPE.Analyzers/C.cs (none) is an analyzer file and Result/Core.cs is a runtime file: a move stays on its side",
            "baseline.json: the entry NOPE.Analyzers/A.cs (none) was removed",
            "baseline.json: the entry Result/Core.cs (none) was removed",
        ])

    def test_a_move_between_the_analyzers_and_their_code_fixes_changes_sides(self):
        # #305: both are below dotnet/src/ with region none, and each is a build of its own (check_baseline.BUILDS).
        base = copy.deepcopy(BASE)
        base["entries"] += [entry("NOPE.Analyzers/A.cs", "none")]
        self.commit_base(base, "dotnet/src/NOPE.Analyzers/A.cs")
        self.remove("dotnet/src/NOPE.Analyzers/A.cs")
        self.write("dotnet/src/NOPE.Analyzers.CodeFixes/A.cs", "// from the analyzers\n")
        head = copy.deepcopy(base)
        head["entries"][-1].update(file="NOPE.Analyzers.CodeFixes/A.cs", movedFrom="NOPE.Analyzers/A.cs")
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([
            "baseline.json: NOPE.Analyzers.CodeFixes/A.cs (none) claims to be the moved entry NOPE.Analyzers/A.cs (none), "
            "but NOPE.Analyzers.CodeFixes/A.cs (none) is a code fix file and NOPE.Analyzers/A.cs is an analyzer file: a "
            "move stays on its side",
            "baseline.json: the entry NOPE.Analyzers/A.cs (none) was removed",
        ])

    def test_a_code_fix_entry_moves_to_a_code_fix_file_below_dotnet_src(self):
        base = copy.deepcopy(BASE)
        base["entries"] += [entry("NOPE.Analyzers.CodeFixes/A.cs", "none")]
        self.commit_base(base, "dotnet/src/NOPE.Analyzers.CodeFixes/A.cs")
        self.remove("dotnet/src/NOPE.Analyzers.CodeFixes/A.cs")
        self.write("dotnet/src/NOPE.Analyzers.CodeFixes/B.cs", "// the same code\n")
        head = copy.deepcopy(base)
        head["entries"][-1].update(file="NOPE.Analyzers.CodeFixes/B.cs", movedFrom="NOPE.Analyzers.CodeFixes/A.cs")
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([])

    def test_the_new_file_not_there_at_the_head(self):
        self.remove(self.MAP)
        head = self.moved()
        self.remove(self.MAPPED)
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([
            "baseline.json: Result/Mapped.cs (NOPE_AWAITABLE) claims to be the moved entry Result/Map.cs (NOPE_AWAITABLE), "
            "but Packages/Unity-NOPE/Runtime/Core/Result/Mapped.cs, the file of Result/Mapped.cs (NOPE_AWAITABLE), is not "
            "there at the head",
            "baseline.json: Result/Mapped.cs (NOPE_UNITASK) claims to be the moved entry Result/Map.cs (NOPE_UNITASK), "
            "but Packages/Unity-NOPE/Runtime/Core/Result/Mapped.cs, the file of Result/Mapped.cs (NOPE_UNITASK), is not "
            "there at the head",
            "baseline.json: the entry Result/Map.cs (NOPE_AWAITABLE) was removed",
            "baseline.json: the entry Result/Map.cs (NOPE_UNITASK) was removed",
        ])

    def test_a_symbolic_link_left_at_the_old_path_is_still_there(self):
        self.remove(self.MAP)
        os.symlink("nowhere", os.path.join(self.root, self.MAP))  # broken: os.path.exists says no, lexists yes
        self.write("docs/testing/baseline.json", self.moved())
        flags = self.flags()
        self.assertEqual(len(flags), 4, flags)
        self.assertTrue(flags[0].endswith("but Packages/Unity-NOPE/Runtime/Core/Result/Map.cs is still there at the head"),
                        flags[0])

    def test_a_range_of_one_or_three_a_negative_number_or_a_boolean_cannot_be_read(self):
        # The numbers of every entry are checked, not only those of a move, on both sides, and the check exits 2.
        self.remove(self.MAP)
        for field, value in (("killed", [8]), ("lines", [20, 21, 22]), ("unreferenced", -1), ("branches", [-1, 10]),
                             ("members", True)):
            said = "{} is not a whole number of at least 0 or a [lowest, highest] range: {!r}".format(field, value)
            with self.subTest(field=field, value=value):
                self.write("docs/testing/baseline.json", self.moved(lambda u, a: u.update({field: value})))
                with self.assertRaises(cr.CannotRead) as caught:
                    self.flags()
                self.assertIn("Result/Mapped.cs (NOPE_UNITASK): " + said, str(caught.exception))
                unmoved = copy.deepcopy(BASE)
                unmoved["entries"][2][field] = value
                self.write("docs/testing/baseline.json", unmoved)
                with self.assertRaises(cr.CannotRead) as caught:
                    self.flags()
                self.assertIn("Maybe/Select.cs (NOPE_UNITASK): " + said, str(caught.exception))
                code, out = self.run_main("--base-ref", "HEAD")
                self.assertEqual(code, 2, out)
        bad = copy.deepcopy(BASE)
        bad["entries"][2]["killed"] = [8]
        self.commit_base(bad)
        self.write("docs/testing/baseline.json", BASE)
        with self.assertRaises(cr.CannotRead) as caught:
            self.flags()
        self.assertIn("the base's docs/testing/baseline.json: Maybe/Select.cs (NOPE_UNITASK): killed is not", str(caught.exception))

    def test_a_move_into_a_file_that_has_entries_of_other_regions(self):
        # As in #206: NopeWebRequest.cs had its none entry, and took the NOPE_UNITASK and NOPE_AWAITABLE entries.
        base = copy.deepcopy(BASE)
        base["entries"].append(entry("Result/Result.cs", "none"))
        self.commit_base(base, "Packages/Unity-NOPE/Runtime/Core/Result/Result.cs")
        self.remove(self.MAP)
        head = copy.deepcopy(base)
        for e in head["entries"][:2]:
            e.update(file="Result/Result.cs", movedFrom="Result/Map.cs")
        self.write("docs/testing/baseline.json", head)
        self.assertFlags([])

    def test_a_rename_and_back_in_two_pull_requests(self):
        # The first PR moves Map.cs to Mapped.cs; the second moves it back, and is judged against the first.
        self.remove(self.MAP)
        there = self.moved()
        self.write("docs/testing/baseline.json", there)
        self.assertFlags([])
        git(self.root, "add", "-A")
        git(self.root, "commit", "-q", "-m", "the first PR")
        self.remove(self.MAPPED)
        self.write(self.MAP, "// Map, back\n")
        back = copy.deepcopy(there)
        for e in back["entries"][:2]:
            e.update(file="Result/Map.cs", movedFrom="Result/Mapped.cs")
        self.write("docs/testing/baseline.json", back)
        self.assertFlags([])
        back["entries"][0]["killed"] = 7
        self.write("docs/testing/baseline.json", back)
        self.assertFlags([
            "baseline.json: Result/Map.cs (NOPE_UNITASK) claims to be the moved entry Result/Mapped.cs (NOPE_UNITASK), "
            "but its killed is 7 below the old entry's 8; its mutation score is lower: 7 of 10 (70.0%) against 8 of 10 "
            "(80.0%)",
            "baseline.json: the entry Result/Mapped.cs (NOPE_UNITASK) was removed",
        ])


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

    def test_an_entry_re_pointed_without_a_move(self):
        # #183 review, N4: a stale increase or declaration that a pull request merged after a release move is fixed by
        # re-pointing its `against`; like the move, that approves it again, so it needs the label.
        def repoint(cfg):
            cfg["allocation_increases"][0]["against"] = "v1.7.0"
            for e in cfg["declared"]:
                e["against"] = "v1.7.0"
        self.assertEqual(self.flags_after(repoint), [
            "Regression/baseline.json: the allocation increase of A4 (net8.0) was re-pointed from \"v1.6.0\" to "
            "\"v1.7.0\": an entry approved against one release is approved again for another",
            "Regression/baseline.json: the cross-runtime-trade declaration for A4 was re-pointed from \"v1.6.0\" to "
            "\"v1.7.0\": an entry approved against one release is approved again for another",
            "Regression/baseline.json: the worst-case declaration for S4 was re-pointed from \"v1.6.0\" to \"v1.7.0\": "
            "an entry approved against one release is approved again for another"])

        def unchanged(cfg):  # the same entries, rewritten: nothing to approve
            cfg["allocation_increases"][0] = dict(reversed(list(cfg["allocation_increases"][0].items())))
            cfg["declared"].reverse()
        self.assertEqual(self.flags_after(unchanged), [])

        def ceiling(cfg):  # a ceiling bounds; re-pointing it loosens nothing
            cfg["allocation_ceilings"][0]["against"] = "v1.7.0"
        self.assertEqual(self.flags_after(ceiling), [])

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
            cfg.update(release="v1.5.0", allocation_increases=[], declared=[])
        self.assertEqual(self.flags_after(down), ["Regression/baseline.json: release was moved down from v1.6.0 to v1.5.0"])

    def test_a_release_moved_up_lets_the_entries_of_the_last_release_go(self):
        def up(cfg):
            cfg.update(release="v1.7.0", commit="7" * 40, allocation_ceilings=[], allocation_increases=[], declared=[])
        self.assertEqual(self.flags_after(up), [])

        def up_and_raise(cfg):
            cfg.update(release="v1.7.0", commit="7" * 40, allocation_increases=[], declared=[])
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
            "Regression/baseline.json: the ops of S5 changed from 1000 to 2000 (AllocAssert's window and every B/op "
            "figure depend on them)"])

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
        self.assertIn("NaN is not a number", out)

    def cannot_read(self, content, message):
        self.write(REGRESSION_PATH, content)
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 2, out)
        self.assertIn(message, out)

    # Review of 2a4e557 (Neon 1, Opus R2 and R3): four gaps.

    def test_any_change_of_ops_loosens(self):
        # A lower ops shrinks AllocAssert's window (64 calls of ops pipelines) and changes the scenario.
        def lower(cfg):
            cfg["catalogue"]["S4"]["ops"] = 1
        self.assertEqual(self.flags_after(lower), [
            "Regression/baseline.json: the ops of S4 changed from 1000 to 1 (AllocAssert's window and every B/op "
            "figure depend on them)"])
        for bad in (0, -5, 1.5, True, "1000", None):
            with self.subTest(ops=bad):
                cfg = copy.deepcopy(REGRESSION)
                cfg["catalogue"]["S4"]["ops"] = bad
                self.cannot_read(cfg, "the ops of S4 are not a whole number above 0: {!r}".format(bad))
        cfg = copy.deepcopy(REGRESSION)
        del cfg["catalogue"]["S4"]["ops"]
        self.cannot_read(cfg, "the ops of S4 are not a whole number above 0: None")
        cfg = copy.deepcopy(REGRESSION)
        cfg["catalogue"]["N1"] = {"kind": "sync", "ops": 0, "zero_allocation": True}  # a new scenario too
        self.cannot_read(cfg, "the ops of N1 are not a whole number above 0: 0")

    def test_a_bad_ops_in_the_base_cannot_be_read(self):
        cfg = copy.deepcopy(REGRESSION)
        cfg["catalogue"]["S4"]["ops"] = 1.5
        self.write(REGRESSION_PATH, cfg)
        git(self.root, "commit", "-q", "-am", "a base with a fractional ops")
        self.cannot_read(REGRESSION, "the base's dotnet/benchmarks/Regression/baseline.json: the ops of S4")

    def test_a_reordered_catalogue_loosens(self):
        # B-4 runs the scenarios in catalogue order and reversed: another order is another warm-up for each.
        def swap(cfg):
            cat = cfg["catalogue"]
            cfg["catalogue"] = {k: cat[k] for k in ("S1.100", "S5", "S4", "A4")}
        self.assertEqual(self.flags_after(swap), [
            "Regression/baseline.json: the order of the catalogue changed: S5 now comes where S4 was (mixed mode runs "
            "the scenarios in catalogue order, B-4)"])

        def append_and_insert(cfg):
            cat = cfg["catalogue"]
            new = {"kind": "sync", "ops": 1000, "zero_allocation": True}
            cfg["catalogue"] = {"S1.100": cat["S1.100"], "N1": new, "S4": cat["S4"], "S5": cat["S5"], "A4": cat["A4"],
                                "N2": new}
        self.assertEqual(self.flags_after(append_and_insert), [])

        def remove_one(cfg):  # the others keep their order: only the removal is flagged
            del cfg["catalogue"]["S4"]
        self.assertEqual(self.flags_after(remove_one), [
            "Regression/baseline.json: the scenario S4 was removed from the catalogue"])

    def test_the_pin_of_the_release(self):
        def zeros(cfg):
            cfg["commit"] = "0" * 40
        self.assertEqual(self.flags_after(zeros), [
            "Regression/baseline.json: the pin of v1.6.0 changed from {} to {}: the baseline is another commit".format(
                "5" * 40, "0" * 40)])
        cfg = copy.deepcopy(REGRESSION)
        del cfg["commit"]
        self.cannot_read(cfg, "'commit' is not the 40 lowercase hex digits of the release's commit: None")
        for bad in ("bad", "5" * 39, "A" * 40, "5" * 41, 5):
            with self.subTest(commit=bad):
                self.cannot_read(dict(REGRESSION, commit=bad), "'commit' is not the 40 lowercase hex digits")
        # A release move with a commit that is not one: cannot be read, even with the lists emptied.
        self.cannot_read(dict(REGRESSION, release="v1.7.0", commit="not-a-sha", allocation_ceilings=[],
                              allocation_increases=[], declared=[]), "'commit' is not the 40 lowercase hex digits")
        self.assertEqual(self.flags_after(lambda cfg: cfg.update(release="v1.7.0", commit="7" * 40,
                                                                 allocation_increases=[], declared=[])), [])

    def test_a_new_file_must_be_pinned(self):
        self.remove(REGRESSION_PATH)
        git(self.root, "commit", "-q", "-am", "no benchmark baseline")
        empty = dict(REGRESSION, allocation_increases=[], declared=[])
        for content, message in ((dict(empty, release="latest"), "'release' is not a release tag such as v1.6.0"),
                                 (dict(empty, release="v2.0.0-preview.1"), "'release' is not a release tag"),
                                 ({k: v for k, v in empty.items() if k != "commit"}, "'commit' is not the 40"),
                                 (dict(empty, commit="bad"), "'commit' is not the 40")):
            with self.subTest(content=content.get("release"), commit=content.get("commit")):
                self.cannot_read(content, message)
        self.write(REGRESSION_PATH, empty)
        self.assertEqual(self.flags(), [])

    def test_a_repeated_key_or_a_constant_cannot_be_read(self):
        # A plain parse keeps the last copy: a loose first copy would pass behind a tight last one.
        text = json.dumps(REGRESSION)
        looser = text.replace('"allocation_increases": ', '"allocation_increases": [{"scenario": "S4", "against": '
                              '"v1.6.0", "bytes_per_op": 999, "reason": "w", "issue": 1}], "allocation_increases": ', 1)
        self.assertEqual(json.loads(looser)["allocation_increases"], REGRESSION["allocation_increases"])
        self.cannot_read(looser, "the key 'allocation_increases' appears twice in one object")
        tighter_last = text.replace('"catalogue": {', '"catalogue": {"S1.100": {"kind": "sync", "ops": 1000, '
                                    '"zero_allocation": false}, ', 1)
        self.assertIs(json.loads(tighter_last)["catalogue"]["S1.100"]["zero_allocation"], True)
        self.cannot_read(tighter_last, "the key 'S1.100' appears twice in one object")
        for constant in ("Infinity", "-Infinity", "NaN"):
            with self.subTest(constant=constant):
                self.cannot_read(text.replace('"bytes_per_op": 0', '"bytes_per_op": ' + constant, 1),
                                 "{} is not a number".format(constant))

    def test_entries_kept_across_a_release_move_are_approved_again(self):
        # Opus R1: S6.params was brought to 0 B/op during 1.7.0; a record of 60 B/op kept across the move with
        # `against` re-pointed would let any later PR allocate the 60 B/op again without the label.
        base = copy.deepcopy(REGRESSION)
        base["catalogue"]["S6.params"] = {"kind": "sync", "ops": 1000, "zero_allocation": False}
        base["allocation_increases"] = [{"scenario": "S6.params", "against": "v1.6.0", "bytes_per_op": 60,
                                         "reason": "r", "issue": 90, "framework": "net9.0"}]
        self.write(REGRESSION_PATH, base)
        git(self.root, "commit", "-q", "-am", "a record for S6.params")

        moved = copy.deepcopy(base)
        moved.update(release="v1.7.0", commit="7" * 40, declared=[])
        for entry in moved["allocation_increases"] + moved["allocation_ceilings"]:
            entry["against"] = "v1.7.0"
        self.write(REGRESSION_PATH, moved)
        self.assertEqual(self.flags(), [
            "Regression/baseline.json: an allocation increase of S6.params (net9.0, 60 B/op) was added (the release "
            "moved to v1.7.0: an entry kept across the move is approved again)"])

        moved["declared"] = copy.deepcopy(base["declared"][:1])
        moved["declared"][0]["against"] = "v1.7.0"
        moved["allocation_increases"] = []
        self.write(REGRESSION_PATH, moved)
        self.assertEqual(self.flags(), [
            "Regression/baseline.json: a worst-case declaration for S4 was added (the release moved to v1.7.0: an "
            "entry kept across the move is approved again)"])

        moved["declared"] = []  # the kept ceiling needs no label; neither does dropping it
        self.write(REGRESSION_PATH, moved)
        self.assertEqual(self.flags(), [])
        moved["allocation_ceilings"] = []
        self.write(REGRESSION_PATH, moved)
        self.assertEqual(self.flags(), [])


class PlayerFloorTests(Repo):
    """results/players/noise-floor.json (#97 phase 2): what turns a player's time gate down, and what does not."""

    def flags_after(self, change):
        floor = copy.deepcopy(PLAYER_FLOOR)
        change(floor)
        self.write(PLAYER_FLOOR_PATH, floor)
        return self.flags()

    def test_a_gate_moved_down_is_a_loosening(self):
        def advisory(f):
            f["il2cpp-release"]["time_gate"] = ["advisory", "a noisier floor"]
            f["il2cpp-release"]["mixed_range"] = [0.95, 1.12]
        self.assertEqual(self.flags_after(advisory), [
            "players/noise-floor.json: the time gate of il2cpp-release went from blocking to advisory",
            "players/noise-floor.json: the floor of il2cpp-release widened: 0.95 to 1.12, was 0.99 to 1.04"])

        def informational(f):
            f["mono"]["time_gate"] = ["informational", "x"]
        self.assertEqual(self.flags_after(informational),
                         ["players/noise-floor.json: the time gate of mono went from advisory to informational"])

    def test_a_wider_floor_or_a_removed_entry_is_a_loosening(self):
        def wider(f):
            f["il2cpp-release"]["mixed_range"] = [0.99, 1.05]
            f["il2cpp-release"]["mixed_p90_deviation"] = 0.02
        self.assertEqual(self.flags_after(wider), [
            "players/noise-floor.json: the floor of il2cpp-release widened: 0.99 to 1.05, was 0.99 to 1.04",
            "players/noise-floor.json: the 90% deviation of il2cpp-release rose to 0.02 from 0.016"])
        self.assertEqual(self.flags_after(lambda f: f.pop("il2cpp-release")), [
            "players/noise-floor.json: the floor of il2cpp-release was removed (its time gate was blocking)"])
        self.remove(PLAYER_FLOOR_PATH)
        self.assertEqual(self.flags(), [PLAYER_FLOOR_PATH + " was deleted"])

    def test_a_tighter_floor_or_a_new_entry_is_not(self):
        def tighter(f):
            f["mono"]["mixed_range"] = [0.98, 1.08]
            f["mono"]["mixed_p90_deviation"] = 0.02
            f["mono"]["time_gate"] = ["blocking", "quieter"]
            f["il2cpp-master"] = {"runs": [{}], "mixed_range": [0.9, 1.3], "mixed_p90_deviation": 0.1,
                                  "time_gate": ["advisory", "new"]}
        self.assertEqual(self.flags_after(tighter), [])

    def test_a_new_file_is_compared_with_an_empty_one(self):
        self.remove(PLAYER_FLOOR_PATH)
        git(self.root, "commit", "-qam", "no floor")
        self.write(PLAYER_FLOOR_PATH, PLAYER_FLOOR)
        self.assertEqual(self.flags(), [])

    def test_the_gate_floor_loosened(self):
        # #188: the floor of the statistic the gate compares is under the Ratchet like B-4's.
        def gate(**change):
            def apply(f):
                f["il2cpp-release"]["gate"].update(change)
            return apply
        name = "players/noise-floor.json: the gate floor of il2cpp-release"
        self.assertEqual(self.flags_after(gate(range=[0.98, 1.02])), [name + " widened: 0.98 to 1.02, was 0.99 to 1.02"])
        self.assertEqual(self.flags_after(gate(range=[0.99, 1.03], p90_deviation=0.01)), [
            name + " widened: 0.99 to 1.03, was 0.99 to 1.02", name + ": its 90% deviation rose to 0.01 from 0.006"])
        self.assertEqual(self.flags_after(gate(confirmed=False)), [name + " is no longer of runs confirmed by a second run"])
        self.assertEqual(self.flags_after(gate(statistic="slowest")),
                         [name + " is of another statistic: 'slowest', was 'fastest'"])
        self.assertEqual(self.flags_after(gate(range=None, p90_deviation=None)), [name + " lost its figures"])
        self.assertEqual(self.flags_after(lambda f: f["il2cpp-release"].pop("gate")), [name + " was removed"])
        # Tighter, or a gate floor where the base had none (as #188 added them), is not a loosening.
        self.assertEqual(self.flags_after(gate(range=[0.995, 1.01], p90_deviation=0.004)), [])

        def new(f):
            f["mono"]["gate"] = dict(f["il2cpp-release"]["gate"], confirmed=False, range=[0.9, 1.2], p90_deviation=0.1)
        self.assertEqual(self.flags_after(new), [])

    def test_a_floor_that_cannot_be_read_fails_closed(self):
        gate = PLAYER_FLOOR["il2cpp-release"]["gate"]
        for content in ("{ not json", '{"mono": {"mixed_range": [1, NaN], "mixed_p90_deviation": 0, '
                                      '"time_gate": ["advisory", "x"]}}',
                        dict(PLAYER_FLOOR, mono=dict(PLAYER_FLOOR["mono"], gate=[])),
                        dict(PLAYER_FLOOR, mono=dict(PLAYER_FLOOR["mono"], gate=dict(gate, range=[1.1, 0.9]))),
                        dict(PLAYER_FLOOR, mono=dict(PLAYER_FLOOR["mono"], gate=dict(gate, p90_deviation=None))),
                        dict(PLAYER_FLOOR, mono=dict(PLAYER_FLOOR["mono"], gate=dict(gate, confirmed="yes"))),
                        dict(PLAYER_FLOOR, mono=dict(PLAYER_FLOOR["mono"], mixed_range=[1.1, 0.9])),
                        dict(PLAYER_FLOOR, mono=dict(PLAYER_FLOOR["mono"], mixed_range=["0.9", 1.1])),
                        dict(PLAYER_FLOOR, mono={"time_gate": ["advisory", "x"]}),
                        dict(PLAYER_FLOOR, mono=dict(PLAYER_FLOOR["mono"], time_gate=["off", "x"])), []):
            with self.subTest(content=content):
                self.write(PLAYER_FLOOR_PATH, content)
                code, out = self.run_main("--base-ref", "HEAD")
                self.assertEqual(code, 2, out)
                self.assertIn("noise-floor.json", out)


class CodeSizeBudgetTests(Repo):
    """docs/testing/code-size-budget.json (#83): a higher reference is the decision a growth of NOPE's code needs."""

    def flags_after(self, change):
        budget = copy.deepcopy(CODE_SIZE)
        change(budget)
        self.write(CODE_SIZE_PATH, budget)
        return self.flags()

    def test_a_raised_reference_or_percentage_is_a_loosening(self):
        def grew(b):
            b["deltas"]["nope over base"]["minimal"]["sections"] = 3268009
            b["deltas"]["both over base"]["high"]["code"] = 300000
        self.assertEqual(self.flags_after(grew), [
            "code-size-budget.json: nope over base at minimal (sections) rose to 3,268,009 from 3,268,008",
            "code-size-budget.json: both over base at high (code) rose to 300,000 from 279,776"])
        self.assertEqual(self.flags_after(lambda b: b.update(threshold_percent=11)), [
            "code-size-budget.json: threshold_percent rose to 11 from 10"])
        self.assertEqual(self.flags_after(lambda b: b.update(stale_percent=5)), [
            "code-size-budget.json: stale_percent rose to 5 from 2"])

    def test_a_removed_reference_or_percentage_or_the_file_deleted_is_a_loosening(self):
        self.assertEqual(self.flags_after(lambda b: b["deltas"].pop("both over base")), [
            "code-size-budget.json: both over base at minimal (sections) was removed (it was 4,765,196)",
            "code-size-budget.json: both over base at minimal (code) was removed (it was 2,024,384)",
            "code-size-budget.json: both over base at high (sections) was removed (it was 542,088)",
            "code-size-budget.json: both over base at high (code) was removed (it was 279,776)"])
        self.assertEqual(self.flags_after(lambda b: b["deltas"]["nope over base"]["high"].pop("code")), [
            "code-size-budget.json: nope over base at high (code) was removed (it was 279,776)"])
        self.remove(CODE_SIZE_PATH)
        self.assertEqual(self.flags(), [CODE_SIZE_PATH + " was deleted"])

    def test_a_lower_reference_a_new_platform_or_a_new_file_is_not(self):
        def lower(b):
            b["deltas"]["nope over base"]["minimal"]["sections"] = 3000000
            b["threshold_percent"], b["stale_percent"] = 5, 1
            b["measured"] = dict(b["measured"], unity_version="6000.0.86f1", run="r", commit="d" * 40)
            b["deltas"]["cfe over base"] = {"minimal": {"sections": 1}}
        self.assertEqual(self.flags_after(lower), [])
        self.remove(CODE_SIZE_PATH)
        git(self.root, "commit", "-qam", "no budget")
        self.write(CODE_SIZE_PATH, CODE_SIZE)
        self.assertEqual(self.flags(), [])

    def test_a_narrower_measurement_is_a_loosening(self):
        # #222 review (Opus B2): what the references measure shrinks, so the deltas shrink and lower references follow.
        def measured(change):
            def edit(b):
                change(b["measured"])
            return self.flags_after(edit)

        self.assertEqual(measured(lambda m: m["defines"].update(both=["NOPE_UNITASK"])), [
            "code-size-budget.json: the measurement changed: it no longer covers the define NOPE_AWAITABLE of both"])
        self.assertEqual(measured(lambda m: m["unity_packages"].pop("com.unity.modules.jsonserialize")), [
            "code-size-budget.json: the measurement changed: it no longer covers the Unity package com.unity.modules.jsonserialize"])
        self.assertEqual(measured(lambda m: m["rows"].update(nope=["A.completed.task.hand"])), [
            "code-size-budget.json: the measurement changed: it no longer covers the row A.completed.nope of nope"])
        self.assertEqual(measured(lambda m: [m["defines"].pop("both"), m["rows"].pop("both")]), [
            "code-size-budget.json: the measurement changed: it no longer covers the configuration both",
            "code-size-budget.json: the measurement changed: it no longer covers the define NOPE_AWAITABLE of both",
            "code-size-budget.json: the measurement changed: it no longer covers the define NOPE_UNITASK of both",
            "code-size-budget.json: the measurement changed: it no longer covers the row A.completed.nope of both",
            "code-size-budget.json: the measurement changed: it no longer covers the row A.completed.task.hand of both"])
        self.assertEqual(measured(lambda m: m.pop("rows")), [
            "code-size-budget.json: the measurement changed: it no longer covers the row {}".format(x) for x in (
                "A.completed.nope of both", "A.completed.nope of nope", "A.completed.task.hand of base",
                "A.completed.task.hand of both", "A.completed.task.hand of nope")])

        def no_high(b):
            for levels in b["deltas"].values():
                levels.pop("high")
        self.assertIn("code-size-budget.json: the measurement changed: it no longer covers the level high",
                      self.flags_after(no_high))

    def test_another_target_binary_format_or_il2cpp_setting_is_a_loosening(self):
        # #222 review round 2 (Opus N2): another target, binary format or IL2CPP setting measures other code; one that
        # the new budget no longer records leaves the measurement unstated. Either way the old setting is gone.
        def measured(change):
            def edit(b):
                change(b["measured"])
            return self.flags_after(edit)

        for key, value, name in (("target", "StandaloneOSX", "the target StandaloneLinux64"),
                                 ("format", "Mach-O 64", "the binary format ELF64"),
                                 ("il2cpp_compiler_configuration", "Master",
                                  "the IL2CPP compiler configuration Release"),
                                 ("il2cpp_code_generation", "OptimizeSize", "the IL2CPP code generation OptimizeSpeed")):
            with self.subTest(key=key):
                flag = ["code-size-budget.json: the measurement changed: it no longer covers " + name]
                self.assertEqual(measured(lambda m: m.update({key: value})), flag)
                self.assertEqual(measured(lambda m: m.pop(key)), flag)

    def test_a_setting_the_base_did_not_record_is_no_loosening(self):
        # A base budget from before the settings were recorded: recording them widens what the budget states.
        base = json.loads(json.dumps(CODE_SIZE))
        for key in ("il2cpp_compiler_configuration", "il2cpp_code_generation"):
            base["measured"].pop(key)
        self.write(CODE_SIZE_PATH, base)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "a budget without IL2CPP settings")
        self.write(CODE_SIZE_PATH, CODE_SIZE)
        self.assertEqual(self.flags(), [])

    def test_a_new_version_or_a_wider_measurement_is_not(self):
        # Re-measuring under another Unity, UniTask or toolchain stays label-free: its references are judged as numbers.
        def versions(b):
            b["measured"].update(unity_version="6000.0.90f1", run="r2", commit="e" * 40)
            b["measured"]["unity_packages"].update({"com.cysharp.unitask": "2.5.12",
                                                    "com.unity.toolchain.linux-x86_64": "2.0.12"})
        self.assertEqual(self.flags_after(versions), [])

        def wider(b):
            b["measured"]["defines"]["nope"].append("NOPE_EXTRA")
            b["measured"]["rows"]["base"].append("B.new.hand")
            b["measured"]["unity_packages"]["com.unity.modules.unitywebrequest"] = "1.0.0"
            b["measured"]["defines"]["cfe"] = ["NOPE_UNITASK"]
        self.assertEqual(self.flags_after(wider), [])

    def test_a_budget_that_cannot_be_read_fails_closed(self):
        measured = CODE_SIZE["measured"]
        for content in ("{ not json", json.dumps(CODE_SIZE)[:-1] + ', "stale_percent": 2}',
                        # #222 review (Neon M44, M42): an empty object is not a budget; a percentage is not negative.
                        {}, dict(CODE_SIZE, threshold_percent=-1), dict(CODE_SIZE, stale_percent=-1),
                        dict(CODE_SIZE, measured=None), dict(CODE_SIZE, measured=dict(measured, defines=[])),
                        dict(CODE_SIZE, measured=dict(measured, defines={"nope": "NOPE_UNITASK"})),
                        dict(CODE_SIZE, measured=dict(measured, rows={"nope": [1]})),
                        dict(CODE_SIZE, measured=dict(measured, unity_packages=["x"])),
                        # #222 review round 2: a setting, when recorded, is a name.
                        dict(CODE_SIZE, measured=dict(measured, target=None)),
                        dict(CODE_SIZE, measured=dict(measured, il2cpp_code_generation="")),
                        dict(CODE_SIZE, measured=dict(measured, il2cpp_compiler_configuration=["Release"])),
                        dict(CODE_SIZE, threshold_percent=10.5), dict(CODE_SIZE, stale_percent=True),
                        dict(CODE_SIZE, threshold_percent=None), dict(CODE_SIZE, deltas=[]),
                        dict(CODE_SIZE, deltas={"nope over base": {"minimal": 5}}),
                        dict(CODE_SIZE, deltas={"nope over base": []}),
                        dict(CODE_SIZE, deltas={"nope over base": {"minimal": {"code": 0}}}),
                        dict(CODE_SIZE, deltas={"nope over base": {"minimal": {"code": 1.5}}}),
                        '{"threshold_percent": 10, "stale_percent": 2, "deltas": {"a": {"b": {"c": NaN}}}}', []):
            with self.subTest(content=content):
                self.write(CODE_SIZE_PATH, content)
                code, out = self.run_main("--base-ref", "HEAD")
                self.assertEqual(code, 2, out)
                self.assertIn("code-size-budget.json", out)


class RegressionMarkAndSinceTests(Repo):
    """#182: the per-framework zero-allocation mark (item 1) and `since` (item 2), read as strictly as regression.py
    reads them; and a stale file after a release move (item 3) that the ratchet still reads."""

    def flags_after(self, change, base_change=None):
        if base_change:
            base = copy.deepcopy(REGRESSION)
            base_change(base)
            self.write(REGRESSION_PATH, base)
            git(self.root, "commit", "-q", "-am", "the base")
        cfg = json.loads(subprocess.run(["git", "-C", self.root, "show", "HEAD:" + REGRESSION_PATH], check=True,
                                        capture_output=True, text=True).stdout)  # each change starts from the base
        change(cfg)
        self.write(REGRESSION_PATH, cfg)
        return self.flags()

    def cannot_read(self, content, message):
        self.write(REGRESSION_PATH, content)
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 2, out)
        self.assertIn(message, out)

    def test_a_framework_that_leaves_the_mark_clears_it_there(self):
        def mark(sid, value):
            return lambda cfg: cfg["catalogue"][sid].update(zero_allocation=value)
        self.assertEqual(self.flags_after(mark("S1.100", ["net9.0"])), [
            "Regression/baseline.json: the zero-allocation mark of S1.100 was cleared on net8.0"])
        self.assertEqual(self.flags_after(mark("S1.100", False)), [
            "Regression/baseline.json: the zero-allocation mark of S1.100 was cleared"])
        self.assertEqual(self.flags_after(mark("S4", False), base_change=mark("S4", ["net9.0"])), [
            "Regression/baseline.json: the zero-allocation mark of S4 was cleared on net9.0"])
        self.assertEqual(self.flags_after(mark("S4", ["net8.0"])), [
            "Regression/baseline.json: the zero-allocation mark of S4 was cleared on net9.0"])

    def test_a_mark_that_widens_tightens(self):
        def widen(cfg):
            cfg["catalogue"]["S5"]["zero_allocation"] = ["net9.0"]       # false to one framework
            cfg["catalogue"]["S4"]["zero_allocation"] = True             # one framework to both
        self.assertEqual(self.flags_after(widen, base_change=lambda cfg: cfg["catalogue"]["S4"].update(
            zero_allocation=["net8.0"])), [])

    def test_a_mark_regression_py_refuses_cannot_be_read(self):
        for mark in ([], ["net8.0", "net9.0"], ["net9.0", "net8.0"], ["net9.0", "net9.0"], ["net7.0"], "net9.0", None, 1,
                     [1], {"net9.0": True}):
            with self.subTest(mark=mark):
                cfg = copy.deepcopy(REGRESSION)
                cfg["catalogue"]["S4"]["zero_allocation"] = mark
                self.cannot_read(cfg, "the zero_allocation of S4 is not true, false or a list of some of net8.0, net9.0")
        cfg = copy.deepcopy(REGRESSION)
        del cfg["catalogue"]["S4"]["zero_allocation"]
        self.cannot_read(cfg, "the zero_allocation of S4 is not true, false")

    def test_since_removed_or_raised_or_added_loosens(self):
        with_since = lambda cfg: cfg["catalogue"]["S5"].update(since="v1.7.0")  # noqa: E731
        self.assertEqual(self.flags_after(lambda cfg: cfg["catalogue"]["S5"].pop("since"), base_change=with_since), [
            "Regression/baseline.json: the since of S5 (v1.7.0) was removed while the release is v1.6.0, which lacks its "
            "API"])
        self.assertEqual(self.flags_after(lambda cfg: cfg["catalogue"]["S5"].update(since="v1.8.0")), [
            "Regression/baseline.json: the since of S5 was raised from v1.7.0 to v1.8.0: the baseline role skips it "
            "longer"])
        self.assertEqual(self.flags_after(lambda cfg: cfg["catalogue"]["S4"].update(since="v1.7.0")), [
            "Regression/baseline.json: since v1.7.0 was added to S4, which the baseline role ran: it no longer does"])

    def test_since_that_tightens_or_comes_with_a_new_scenario(self):
        with_since = lambda cfg: cfg["catalogue"]["S5"].update(since="v1.8.0")  # noqa: E731

        def tighten(cfg):
            cfg["catalogue"]["S5"]["since"] = "v1.7.0"                    # lowered: the baseline role runs it sooner
            cfg["catalogue"]["N1"] = {"kind": "sync", "ops": 1000, "zero_allocation": True, "since": "v1.7.0"}
        self.assertEqual(self.flags_after(tighten, base_change=with_since), [])

    def test_the_release_move_that_reaches_since_removes_it_without_a_label(self):
        def base(cfg):
            cfg["catalogue"]["S5"]["since"] = "v1.7.0"
            cfg["catalogue"]["A4"]["since"] = "v1.8.0"

        def move(cfg):  # step 5: the move to v1.7.0 removes the `since` it reaches, and keeps the later one
            cfg.update(release="v1.7.0", commit="7" * 40, allocation_ceilings=[], allocation_increases=[], declared=[])
            del cfg["catalogue"]["S5"]["since"]
        self.assertEqual(self.flags_after(move, base_change=base), [])

        def too_far(cfg):  # the same move removing A4's `since` too: v1.7.0 does not have A4's API
            move(cfg)
            del cfg["catalogue"]["A4"]["since"]
        self.assertEqual(self.flags_after(too_far), [
            "Regression/baseline.json: the since of A4 (v1.8.0) was removed while the release is v1.7.0, which lacks its "
            "API"])

    def test_a_since_that_is_not_a_release_tag_cannot_be_read(self):
        for since in ("1.7.0", "v1.7", "v1.7.0-preview.1", "v1.7.0\n", 170, None):
            with self.subTest(since=since):
                cfg = copy.deepcopy(REGRESSION)
                cfg["catalogue"]["S4"]["since"] = since
                self.cannot_read(cfg, "the since of S4 is not a release tag such as v1.7.0")

    def test_a_stale_file_after_a_release_move_is_still_read(self):
        # Item 3: a PR branched before the move merges after it. develop's file then has an increase against the last
        # release and a `since` the release reached; regression.py refuses both when the job measures. The ratchet must
        # still read it, or it would fail on every PR into develop until someone fixes the file.
        def stale(cfg):
            cfg.update(release="v1.7.0", commit="7" * 40)
            cfg["catalogue"]["S5"]["since"] = "v1.7.0"
        self.flags_after(lambda cfg: None, base_change=stale)
        self.assertEqual(self.flags_after(lambda cfg: None), [])
        code, out = self.run_main("--base-ref", "HEAD")
        self.assertEqual(code, 0, out)

    def test_it_refuses_what_regression_py_refuses(self):
        # "As strictly as regression.py": every mark and `since` that regression.py cannot use is unreadable here, and
        # every one it reads is read here. (A `since` that is not newer than the release is valid JSON for both: only
        # regression.py refuses it, when the job measures; see test_a_stale_file_after_a_release_move_is_still_read.)
        tools = str(Path(__file__).resolve().parents[2] / "dotnet" / "benchmarks" / "Regression" / "tools")
        sys.path.insert(0, tools)
        try:
            import regression
        finally:
            sys.path.remove(tools)
        values = {"zero_allocation": [True, False, ["net8.0"], ["net9.0"], [], ["net8.0", "net9.0"], ["net9.0", "net8.0"],
                                      ["net9.0", "net9.0"], ["net7.0"], "net9.0", None, 0, 1, [1], {"net9.0": True}],
                  "since": ["v1.7.0", "v10.0.0", "1.7.0", "v1.7", "v1.7.0-preview.1", "v1.7.0\n", " v1.7.0", 170, None]}
        for key, cases in values.items():
            for value in cases:
                with self.subTest(key=key, value=value):
                    cfg = copy.deepcopy(REGRESSION)
                    cfg["catalogue"]["S4"][key] = value
                    refused = any(p.startswith("catalogue.S4: '{}'".format(key))
                                  for p in regression.validate_baseline(cfg))
                    try:
                        cr.catalogue(cfg, "x")
                        unreadable = False
                    except cr.CannotRead:
                        unreadable = True
                    self.assertEqual(unreadable, refused)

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

    def test_a_push_needs_a_merged_pull_request_with_the_label_and_commit_bound_review(self):
        self.lower()
        sha = "a" * 40
        pr_head = "b" * 40
        approved = lambda repo, num, head, label: (True, "review 1 by @kwan3854 (admin) on commit " + head[:12])
        unapproved = lambda repo, num, head, label: (False, "PR #{} has no commit-bound review".format(num))
        for found, appr, code_ in (
            ((142, True, pr_head), approved, 0),
            ((142, True, pr_head), unapproved, 1),
            ((142, True, ""), approved, 2),
            ((142, True), approved, 2),
            ((142, False, pr_head), approved, 1),
            (None, approved, 1),
        ):
            with self.subTest(found=found, approved=appr is approved):
                code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", sha,
                                          lookup=lambda repo, s, found=found: found, approval=appr)
                self.assertEqual(code, code_, out)
        # API failures during lookup or review check fail closed (exit 2).
        code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", sha,
                                  lookup=lambda repo, s: (_ for _ in ()).throw(cr.CannotRead("HTTP 502")))
        self.assertEqual(code, 2, out)
        self.assertIn("HTTP 502", out)
        code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", sha,
                                  lookup=lambda repo, s: (142, True, pr_head),
                                  approval=lambda *a: (_ for _ in ()).throw(cr.CannotRead("HTTP 503")))
        self.assertEqual(code, 2, out)
        self.assertIn("HTTP 503", out)

    def test_a_push_says_how_to_allow_it(self):
        self.lower()
        code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", "a" * 40,
                                  lookup=lambda repo, s: (142, False, "b" * 40))
        self.assertEqual(code, 1, out)
        self.assertIn("Approval added to a merged pull request does not run this check again: add it, then re-run", out)
        self.assertNotIn("either event runs this check again", out)

    def test_a_push_without_a_loosening_does_not_ask_github(self):
        code, out = self.run_main("--base-ref", "HEAD", "--allow-if-merged-pr-labelled", "a" * 40,
                                  lookup=lambda repo, s: self.fail("asked GitHub"),
                                  approval=lambda *a: self.fail("asked GitHub"))
        self.assertEqual(code, 0, out)

    def test_the_repository_files_can_be_read(self):
        # The working tree may differ from HEAD locally; the files must be readable either way.
        root = str(Path(__file__).resolve().parents[2])
        self.assertIsInstance(cr.loosened(root, cr.resolve(root, "HEAD")), list)


HEAD_SHA = "f" * 40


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
            self.assertEqual(
                output.read_text(encoding="utf-8"),
                'prs=[{"number":42,"labels":["ratchet-loosening"]}]\ncount=1\n')
            for broken in ("[{\"no\": 1}]", "not json", json.dumps([{"number": 42, "state": "open", "labels": []}])):
                pulls.write_text(broken, encoding="utf-8")
                with contextlib.redirect_stdout(io.StringIO()) as out:
                    self.assertEqual(cr.main(["--list-prs", HEAD_SHA, "--pulls", str(pulls)]), 2)
                self.assertIn("cannot list the open pull requests", out.getvalue())

    def test_an_empty_list_fails_closed(self):
        # #237: the API prints [] when no PR is open, so an empty file means the listing printed nothing. It read as
        # "no open PR" (count=0), which skips the required check under another name. Now the job `prs` fails, and the
        # PRs on the commit wait for their check.
        for empty in ("", "\n", " \t\n"):
            with self.subTest(text=empty), tempfile.TemporaryDirectory() as tmp:
                pulls, output = Path(tmp, "pulls.json"), Path(tmp, "out")
                pulls.write_text(empty, encoding="utf-8")
                with contextlib.redirect_stdout(io.StringIO()) as out:
                    code = cr.main(["--list-prs", HEAD_SHA, "--pulls", str(pulls), "--github-output", str(output)])
                self.assertEqual(code, 2, out.getvalue())
                self.assertIn("::error title=Ratchet::cannot list the open pull requests: the pull request list is "
                              "empty", out.getvalue())
                self.assertFalse(output.exists(), "no count=0 for the job ratchet")
                with self.assertRaises(cr.CannotRead):
                    cr.open_prs(empty, HEAD_SHA)
        for text in ("null", "[null]", "{\"message\": \"Bad credentials\"}"):  # already refused before #237
            with self.subTest(text=text), self.assertRaises(cr.CannotRead):
                cr.open_prs(text, HEAD_SHA)
        self.assertEqual(cr.open_prs("[]\n[]", HEAD_SHA), [])  # no open PR at all: an answer, count=0

    def test_an_entry_that_is_not_a_pull_request_or_misses_facts_fails_closed(self):
        # #237, #161 (non-blocking 1): missing or malformed number, state, head.sha, base.ref, or labels fails closed.
        good = pull(42)
        for bad in (
            dict(good, number=True), dict(good, number=False),
            dict(good, state=None), dict(good, state=""),
            dict(good, head=None), dict(good, head={}), dict(good, head={"sha": ""}),
            dict(good, base=None), dict(good, base={}), dict(good, base={"ref": ""}),
            dict(good, labels="ratchet-loosening"), dict(good, labels=["ratchet-loosening"]),
            dict(good, labels=[{"name": None}]), dict(good, labels=None),
        ):
            with self.subTest(entry=bad), self.assertRaises(cr.CannotRead):
                cr.open_prs(json.dumps([bad]), HEAD_SHA)
        with self.assertRaises(cr.CannotRead):
            cr.open_prs("[]", "")
        with tempfile.TemporaryDirectory() as tmp:
            pulls, output = Path(tmp, "pulls.json"), Path(tmp, "out")
            pulls.write_text(json.dumps([dict(good, number=True)]), encoding="utf-8")
            with contextlib.redirect_stdout(io.StringIO()) as out:
                code = cr.main(["--list-prs", HEAD_SHA, "--pulls", str(pulls), "--github-output", str(output)])
            self.assertEqual(code, 2, out.getvalue())
            self.assertIn("::error title=Ratchet::cannot list the open pull requests: the pull request list has an "
                          "entry without a number", out.getvalue())
            self.assertFalse(output.exists())
        no_labels = {k: v for k, v in good.items() if k != "labels"}  # no key at all: no labels (the review of #240)
        self.assertNotIn("labels", no_labels)
        self.assertEqual(cr.open_prs(json.dumps([no_labels]), HEAD_SHA), [{"number": 42, "labels": []}])
        self.assertEqual(cr.open_prs(json.dumps([dict(good, labels=[])]), HEAD_SHA),
                         [{"number": 42, "labels": []}])
        for prs in ('[{"number": true, "labels": []}]', '[{"number": 42, "labels": [1]}]',
                    '[{"number": 42, "labels": [{"name": "ratchet-loosening"}]}]'):
            with self.subTest(prs=prs), self.assertRaises(cr.CannotRead):
                cr.read_prs(prs)
        self.assertEqual(cr.read_prs('[{"number": 42, "labels": ["ratchet-loosening"]}]'),
                         [{"number": 42, "labels": ["ratchet-loosening"]}])

    def test_the_event_pr_alone_is_not_the_list(self):
        # The review of #240 (non-blocking 2): a listing that printed nothing with exit 0, then the PR the workflow
        # appends, is not empty, but it is not the list of open PRs: the other PRs on the commit would not be judged.
        for text, count in ((json.dumps(pull(42)), 1), (json.dumps(pull(42)) + "\n" + json.dumps(pull(43)), 2)):
            with self.subTest(text=text), tempfile.TemporaryDirectory() as tmp:
                with self.assertRaises(cr.CannotRead):
                    cr.open_prs(text, HEAD_SHA)
                pulls, output = Path(tmp, "pulls.json"), Path(tmp, "out")
                pulls.write_text(text, encoding="utf-8")
                with contextlib.redirect_stdout(io.StringIO()) as out:
                    code = cr.main(["--list-prs", HEAD_SHA, "--pulls", str(pulls), "--github-output", str(output)])
                self.assertEqual(code, 2, out.getvalue())
                self.assertIn("::error title=Ratchet::cannot list the open pull requests: the pull request list has no "
                              "list of the open pull requests, only {} pull request(s) fetched on their own".format(count),
                              out.getvalue())
                self.assertFalse(output.exists())
        self.assertEqual(cr.open_prs("[]\n" + json.dumps(pull(42)), HEAD_SHA), [{"number": 42, "labels": []}])
        with self.assertRaises(cr.CannotRead) as caught:  # an entry that is no PR keeps its own message
            cr.open_prs("null", HEAD_SHA)
        self.assertIn("an entry without a number", str(caught.exception))

    def test_a_closed_pr_that_the_list_still_shows_open_is_left_out(self):
        # #237: the run of a `closed` event also fetches the closed PR on its own, after the list. If the list lags and
        # still shows it open, the later copy wins, so only the PRs still open on the commit are judged.
        pages = (json.dumps([pull(42), pull(43, labels=["ratchet-loosening"])]) + "\n"
                 + json.dumps(pull(43, state="closed", labels=["ratchet-loosening"])))
        self.assertEqual(cr.open_prs(pages, HEAD_SHA), [{"number": 42, "labels": []}])


class ReviewApprovalTests(unittest.TestCase):
    """#161: loosening approval is bound to the exact head commit via commit_id and the exact SHA approval line."""

    APPROVE_LINE = "Approve ratchet-loosening for " + HEAD_SHA
    _DEFAULT = object()

    def review(self, commit_id=HEAD_SHA, state="COMMENTED", body=_DEFAULT,
               login="kwan3854", review_id=101):
        return {
            "id": review_id,
            "state": state,
            "commit_id": commit_id,
            "body": self.APPROVE_LINE if body is self._DEFAULT else body,
            "user": {"login": login} if login is not None else None,
        }

    def perms(self, mapping):
        return lambda login: mapping[login]

    def test_comment_or_approve_review_on_head_by_writer_maintainer_or_admin_approves(self):
        for state in ("COMMENTED", "APPROVED"):
            for perm in ("write", "maintain", "admin"):
                for body in (
                    self.APPROVE_LINE,
                    "  " + self.APPROVE_LINE + "  ",
                    "   " + self.APPROVE_LINE,
                    self.APPROVE_LINE + "\n\nFloor change is intentional.",
                    self.APPROVE_LINE + "\r\nChecked the summary.\r\n> quote",
                    self.APPROVE_LINE + "\n<!-- trailing comment -->\n```text\nnotes\n```",
                ):
                    with self.subTest(state=state, perm=perm, body=body):
                        raw = json.dumps([self.review(state=state, body=body, login="maint")])
                        ok, detail = cr.check_review_approval(raw, 42, HEAD_SHA, self.perms({"maint": perm}))
                        self.assertTrue(ok, detail)
                        self.assertIn("@maint ({})".format(perm), detail)
                        self.assertIn(HEAD_SHA[:12], detail)

    def test_stale_commit_id_fails(self):
        old_sha = "a" * 40
        for body in (self.APPROVE_LINE, "Approve ratchet-loosening for " + old_sha):
            with self.subTest(body=body):
                raw = json.dumps([self.review(commit_id=old_sha, body=body)])
                ok, detail = cr.check_review_approval(raw, 42, HEAD_SHA, lambda u: self.fail("should not check perm for stale commit"))
                self.assertFalse(ok, detail)
                self.assertIn("only earlier commit(s)", detail)
                self.assertIn("aaaaaaaaaaaa", detail)
                self.assertIn(self.APPROVE_LINE, detail)

    def test_dismissed_changes_requested_and_pending_reviews_fail(self):
        for state, expected in (("DISMISSED", "were dismissed"), ("CHANGES_REQUESTED", "requested changes"), ("PENDING", "no non-dismissed")):
            with self.subTest(state=state):
                raw = json.dumps([self.review(state=state)])
                ok, detail = cr.check_review_approval(raw, 42, HEAD_SHA, lambda u: self.fail("should not check perm"))
                self.assertFalse(ok, detail)
                self.assertIn(expected, detail)

    def test_reviewer_without_write_access_or_deleted_user_fails(self):
        for perm in ("read", "triage", "none", ""):
            with self.subTest(perm=perm):
                raw = json.dumps([self.review(login="outsider")])
                ok, detail = cr.check_review_approval(raw, 42, HEAD_SHA, self.perms({"outsider": perm}))
                self.assertFalse(ok, detail)
                self.assertIn("without write/maintain/admin access", detail)
                self.assertIn("@outsider", detail)
        # Deleted/ghost user (user: null).
        raw = json.dumps([self.review(login=None)])
        ok, detail = cr.check_review_approval(raw, 42, HEAD_SHA, lambda u: self.fail("should not check perm for ghost"))
        self.assertFalse(ok, detail)
        self.assertIn("@ghost", detail)

    def test_body_without_exact_approval_line_fails(self):
        # Reviewer's false approvals, short SHAs, another commit's SHA, wrong casing/extra text, quotes,
        # HTML comments, fenced/indented code, second-position lines, Unicode line separators, and
        # tab/lazy-blockquote/closing-fence/details edge cases (#161 / #254 delta reviews) must all fail.
        other_sha = "a" * 40
        bodies = (
            "",
            None,
            "LGTM",
            "ratchet-loosening",
            "`ratchet-loosening`",
            "ratchet-loosening is NOT approved: the new floor drop hides a regression.",
            "ratchet-loosening: rejected",
            "ratchet-loosening must be removed and re-applied after the last push",
            "`ratchet-loosening` approves only the head commit it was applied to",
            "Do not approve ratchet-loosening on this commit.",
            "- On 0781660, every check except Ratchet (maintainer-approved `ratchet-loosening` once reviews clear) passed.",
            "Approve ratchet-loosening for " + HEAD_SHA[:7],
            "Approve ratchet-loosening for " + HEAD_SHA[:12],
            "Approve ratchet-loosening for " + HEAD_SHA[:39],
            "Approve ratchet-loosening for " + other_sha,
            "approve ratchet-loosening for " + HEAD_SHA,
            "APPROVE ratchet-loosening for " + HEAD_SHA,
            self.APPROVE_LINE + ": extra text",
            "`" + self.APPROVE_LINE + "`",
            "> " + self.APPROVE_LINE,
            "- " + self.APPROVE_LINE,
            "    " + self.APPROVE_LINE,
            "\t" + self.APPROVE_LINE,
            "  \t" + self.APPROVE_LINE,
            self.APPROVE_LINE + "\t",
            "\u200b" + self.APPROVE_LINE,
            self.APPROVE_LINE + "\u00a0",
            # Second position / not the first line:
            "\n" + self.APPROVE_LINE,
            "\r\n" + self.APPROVE_LINE,
            "Checked the summary.\n" + self.APPROVE_LINE,
            "Checked the summary.\n\n" + self.APPROVE_LINE + "\n\nFloor change is intentional.",
            "<!-- note -->\n" + self.APPROVE_LINE,
            "> Ratchet asks for:\n" + self.APPROVE_LINE,
            "```\n    ```\n" + self.APPROVE_LINE + "\n```",
            "<details><summary>notes</summary>\n\n" + self.APPROVE_LINE + "\n</details>",
            # HTML comments and code fences:
            "<!--\n" + self.APPROVE_LINE + "\n-->",
            "<!-- " + self.APPROVE_LINE + " -->",
            "<!--\n" + self.APPROVE_LINE,
            "Approve <!-- x -->ratchet-loosening for " + HEAD_SHA,
            "<!-- x -->" + self.APPROVE_LINE,
            "```\n" + self.APPROVE_LINE + "\n```",
            "~~~\n" + self.APPROVE_LINE + "\n~~~",
            # Unicode line separators, bare CR, VT, FF, and extra CR inside the first line (splitlines() hazards):
            "    code\u2028" + self.APPROVE_LINE,
            "> quote\u2028" + self.APPROVE_LINE,
            "Do not paste\x85" + self.APPROVE_LINE,
            self.APPROVE_LINE + "\u2028more",
            self.APPROVE_LINE + "\u2029more",
            self.APPROVE_LINE + "\x85more",
            self.APPROVE_LINE + "\x0bmore",
            self.APPROVE_LINE + "\x0cmore",
            self.APPROVE_LINE + "\rmore",
            self.APPROVE_LINE + "\r\r\nmore",
            "\r" + self.APPROVE_LINE,
        )
        for body in bodies:
            with self.subTest(body=body):
                raw = json.dumps([self.review(body=body)])
                ok, detail = cr.check_review_approval(raw, 42, HEAD_SHA, lambda u: self.fail("should not check perm"))
                self.assertFalse(ok, detail)
                self.assertIn(self.APPROVE_LINE, detail)

    def test_paginated_reviews_and_permission_caching_and_subsequent_writer_review(self):
        # Page 1 has an outsider + a stale review; page 2 has an admin approval on HEAD_SHA.
        page1 = json.dumps([
            self.review(commit_id="a" * 40, body="Approve ratchet-loosening for " + "a" * 40, login="kwan3854", review_id=1),
            self.review(commit_id=HEAD_SHA, login="outsider", review_id=2),
            self.review(commit_id=HEAD_SHA, login="outsider", review_id=3),
        ])
        page2 = json.dumps([self.review(commit_id=HEAD_SHA, login="kwan3854", review_id=4)])
        calls = []

        def lookup_perm(login):
            calls.append(login)
            return {"outsider": "read", "kwan3854": "admin"}[login]

        ok, detail = cr.check_review_approval(page1 + "\n" + page2, 42, HEAD_SHA, lookup_perm)
        self.assertTrue(ok, detail)
        self.assertEqual(calls, ["outsider", "kwan3854"])  # outsider cached across reviews 2 and 3
        self.assertIn("review 4 by @kwan3854 (admin)", detail)

    def test_empty_review_list_fails_without_error_and_api_errors_fail_closed(self):
        ok, detail = cr.check_review_approval("[]", 42, HEAD_SHA, lambda u: self.fail("no review"))
        self.assertFalse(ok, detail)
        # Malformed reviews responses or non-40-hex head SHAs raise CannotRead (exit 2).
        for broken in ("", "{}", "[1]", json.dumps([{"id": 1}])):
            with self.subTest(broken=broken), self.assertRaises(cr.CannotRead):
                cr.check_review_approval(broken, 42, HEAD_SHA, lambda u: "admin")
        for bad_sha in ("", HEAD_SHA[:12], "g" * 40):
            with self.subTest(bad_sha=bad_sha), self.assertRaises(cr.CannotRead):
                cr.check_review_approval("[]", 42, bad_sha, lambda u: "admin")
        # Permission API error propagates as CannotRead (exit 2).
        with self.assertRaises(cr.CannotRead):
            cr.check_review_approval(json.dumps([self.review()]), 42, HEAD_SHA,
                                     lambda u: (_ for _ in ()).throw(cr.CannotRead("HTTP 502")))

    def test_user_permission_url_encodes_bot_logins_handles_404_and_fails_closed_on_other_errors(self):
        seen = []
        orig = cr.gh_api
        try:
            cr.gh_api = lambda ep, paginate=False: (seen.append(ep), '{"permission":"none"}')[1]
            self.assertEqual(cr.user_permission("o/r", "github-actions[bot]"), "none")
            self.assertEqual(seen, ["repos/o/r/collaborators/github-actions%5Bbot%5D/permission"])
            # Unknown reviewer login (HTTP 404) counts as unauthorized ('none'), not exit 2.
            cr.gh_api = lambda ep, paginate=False: (_ for _ in ()).throw(cr.CannotRead("gh api failed: gh: Not Found (HTTP 404)"))
            self.assertEqual(cr.user_permission("o/r", "unknown-user"), "none")
            # Server error (HTTP 502) still fails closed.
            cr.gh_api = lambda ep, paginate=False: (_ for _ in ()).throw(cr.CannotRead("gh api failed: HTTP 502"))
            with self.assertRaises(cr.CannotRead):
                cr.user_permission("o/r", "kwan3854")
            cr.gh_api = lambda ep, paginate=False: '{"role_name":"admin"}'
            with self.assertRaises(cr.CannotRead):
                cr.user_permission("o/r", "kwan3854")
        finally:
            cr.gh_api = orig


class JudgeHeadTests(Repo):
    """A pull_request or pull_request_review run: merges head into develop and requires label + commit-bound review."""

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

    def judge(self, head, *prs, approval=None):
        stub = approval or (lambda repo, num, sha, label: (True, "review 1 by @kwan3854 (admin) on commit " + sha[:12]))
        return self.run_main("--judge-head", head, "--prs",
                             json.dumps([{"number": n, "labels": list(l)} for n, l in prs]),
                             approval=stub)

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
                # Without the label on any PR, the review API must not even be called.
                appr = (lambda *a: self.fail("should not query reviews without label")) if expected else None
                code, out = self.judge(head, *prs, approval=appr)
                self.assertEqual(code, expected, out)
                self.assertIn("test-floors.json: the floor of P (net8.0) was lowered from 10 to 9", out)
                if expected:
                    self.assertIn("the pull request #{} does not carry the label ratchet-loosening".format(prs[-1][0]), out)

    def test_missing_or_stale_review_on_any_pr_fails_and_api_error_fails_closed(self):
        head = self.lowered_head()
        # Label carried, but no commit-bound review for head.
        code, out = self.judge(head, (42, ("ratchet-loosening",)),
                               approval=lambda *a: (False, "PR #42 has no review on head"))
        self.assertEqual(code, 1, out)
        self.assertIn("PR #42 has no review on head", out)
        self.assertIn("Approve ratchet-loosening for " + head, out)

        # Two PRs both carry the label, but #46 lacks a commit-bound review.
        git(self.root, "checkout", "-q", "feature")
        code, out = self.judge(head, (42, ("ratchet-loosening",)), (46, ("ratchet-loosening",)),
                               approval=lambda repo, num, *a: (
                                   (True, "review 1 by @kwan3854 (admin)") if num == 42 else (False, "PR #46 review is stale")))
        self.assertEqual(code, 1, out)
        self.assertIn("PR #46 review is stale", out)

        # API lookup failure fails closed (exit 2).
        git(self.root, "checkout", "-q", "feature")
        code, out = self.judge(head, (42, ("ratchet-loosening",)),
                               approval=lambda *a: (_ for _ in ()).throw(cr.CannotRead("HTTP 502")))
        self.assertEqual(code, 2, out)
        self.assertIn("HTTP 502", out)

    def test_nothing_loosened_does_not_check_review_approval(self):
        self.write("README.md", "hi\n")
        head = self.commit("no loosening")
        code, out = self.judge(head, (42, ("ratchet-loosening",)),
                               approval=lambda *a: self.fail("should not query GitHub when nothing is loosened"))
        self.assertEqual(code, 0, out)
        self.assertIn("nothing loosened", out)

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

    def test_after_a_pr_is_closed_the_labels_of_the_open_ones_decide(self):
        # #237: closing a PR runs the check (ratchet.yml, types: closed). --list-prs leaves the closed PR out and
        # --judge-head decides with the labels of the PRs still open on the head: the closed PR's label no longer
        # allows a loosening, and its missing label no longer blocks one. Without a loosening the label plays no part.
        head = self.lowered_head()

        def listed(*pulls):
            with tempfile.TemporaryDirectory() as tmp:
                path, output = Path(tmp, "pulls.json"), Path(tmp, "out")
                # As the workflow writes it: the listing's array, then the event's PR fetched on its own.
                path.write_text(json.dumps(list(pulls[:-1])) + "\n" + json.dumps(pulls[-1]), encoding="utf-8")
                with contextlib.redirect_stdout(io.StringIO()):
                    self.assertEqual(cr.main(["--list-prs", head, "--pulls", str(path), "--github-output", str(output)]), 0)
                return output.read_text(encoding="utf-8").splitlines()[0][len("prs="):]
        cases = (
            ("the labelled PR was closed", [pull(42, head), pull(43, head, labels=["ratchet-loosening"]),
                                            pull(43, head, state="closed", labels=["ratchet-loosening"])], 1),
            ("the unlabelled PR was closed", [pull(42, head, labels=["ratchet-loosening"]), pull(43, head),
                                              pull(43, head, state="closed")], 0),
            ("both still open", [pull(42, head, labels=["ratchet-loosening"]), pull(43, head)], 1),
        )
        for name, pulls, expected in cases:
            with self.subTest(name):
                git(self.root, "checkout", "-q", "feature")
                code, out = self.run_main("--judge-head", head, "--prs", listed(*pulls),
                                          approval=lambda *a: (True, "review 1 by @kwan3854 (admin)"))
                self.assertEqual(code, expected, out)
                self.assertIn("test-floors.json: the floor of P (net8.0) was lowered from 10 to 9", out)
                if expected:
                    self.assertIn("does not carry the label ratchet-loosening", out)
                else:
                    self.assertIn("allowed: #42 carries the label ratchet-loosening", out)



# #279: the MSBuild indirections and the lock file that #255's reviews left open. The base is the fixture plus what the
# repository has: path properties, the suite's compile item, a UnityTestFolder, the lock properties, a solution and a
# packages.lock.json that pins the analyzer.
LOCK = {"version": 1, "dependencies": {
    fw: {"Microsoft.CodeAnalysis.BannedApiAnalyzers": {"type": "Direct", "requested": "[3.3.4, )", "resolved": "3.3.4",
                                                         "contentHash": "abc"},
         "NUnit": {"type": "Direct", "requested": "[4.2.2, )", "resolved": "4.2.2", "contentHash": "def"}}
    for fw in ("net8.0", "net9.0")}}
DIR_PROPS_279 = (
    "<Project>\n  <PropertyGroup>\n    <EnableNETAnalyzers>true</EnableNETAnalyzers>\n"
    "    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>\n"
    "    <RepoRoot>$([MSBuild]::NormalizeDirectory($(MSBuildThisFileDirectory), '..'))</RepoRoot>\n"
    "    <NopeTestsDir>$(RepoRoot)Assets/Tests/</NopeTestsDir>\n"
    "    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>\n"
    "    <RestoreLockedMode Condition=\"'$(CI)' == 'true'\">true</RestoreLockedMode>\n"
    "  </PropertyGroup>\n</Project>\n")
SUITE_279 = (
    '<Project>\n  <Import Project="NOPE.BannedApis.targets" />\n'
    "  <PropertyGroup>\n    <NopeSuiteDir Condition=\"'$(NopeSuiteDir)' == ''\">Suite/</NopeSuiteDir>\n  </PropertyGroup>\n"
    '  <ItemGroup>\n    <Compile Include="$(NopeTestsDir)$(NopeSuiteDir)**/*.cs" />\n  </ItemGroup>\n</Project>\n')
CSPROJ_279 = (
    '<Project Sdk="Microsoft.NET.Sdk">\n  <Import Project="../../build/NOPE.Suite.targets" />\n'
    '  <ItemGroup>\n    <UnityTestFolder Include="Regression" />\n'
    '    <PackageReference Include="NUnit" />\n  </ItemGroup>\n</Project>\n')
MULTILINE_BANNED = (
    "<Project>\n  <ItemGroup>\n"
    '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers"\n'
    '                      PrivateAssets="all"\n'
    '                      IncludeAssets="runtime; build; analyzers" />\n'
    '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" Link="BannedSymbols.txt" />\n'
    "  </ItemGroup>\n</Project>\n")


class MsBuildRepo(Repo):
    """The fixture plus what the repository has (#279); the tests of MsBuildIndirectionTests and of #311 start here."""
    def setUp(self):
        super().setUp()
        self.write("dotnet/Directory.Build.props", DIR_PROPS_279)
        self.write("dotnet/build/NOPE.Suite.targets", SUITE_279)
        self.write("dotnet/build/NOPE.BannedApis.targets", MULTILINE_BANNED)
        self.write("dotnet/tests/NOPE.Tests/NOPE.Tests.csproj", CSPROJ_279)
        self.write("dotnet/tests/NOPE.Tests/packages.lock.json", json.dumps(LOCK, indent=2))
        self.write("dotnet/NOPE.sln", "Microsoft Visual Studio Solution File, Format Version 12.00\n")
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "the repository's build files")

    def reset(self):
        git(self.root, "reset", "-q", "--hard")
        git(self.root, "clean", "-fdxq")

    def add_to(self, path, text_, before="</Project>"):
        content = Path(self.root, path).read_text(encoding="utf-8")
        self.assertIn(before, content)
        self.write(path, content.replace(before, text_ + before, 1))


class MsBuildIndirectionTests(MsBuildRepo):
    def test_the_base_is_clean(self):
        self.assertEqual(self.flags(), [])

    def test_each_vector_is_flagged(self):
        lock_without = copy.deepcopy(LOCK)
        del lock_without["dependencies"]["net9.0"]["Microsoft.CodeAnalysis.BannedApiAnalyzers"]
        lock_bumped = copy.deepcopy(LOCK)
        lock_bumped["dependencies"]["net8.0"]["Microsoft.CodeAnalysis.BannedApiAnalyzers"]["contentHash"] = "zzz"
        lock_moved = {"version": 1, "dependencies": {"net10.0": LOCK["dependencies"]["net9.0"]}}
        del lock_moved["dependencies"]["net10.0"]  # rebuilt below without the analyzer
        lock_moved["dependencies"]["net10.0"] = {"NUnit": LOCK["dependencies"]["net9.0"]["NUnit"]}
        csproj = "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj"
        props = "dotnet/Directory.Build.props"
        vectors = (
            # 1. Package items that drop the analyzer without naming it.
            ("Remove through an item transform", props,
             '  <ItemGroup><PackageReference Remove="@(PackageReference->WithMetadataValue(\'PrivateAssets\', \'all\'))" /></ItemGroup>\n',
             "PackageReference"),
            ("Remove by a wildcard", csproj, '  <ItemGroup><PackageReference Remove="Microsoft.*" /></ItemGroup>\n',
             "packagereference"),
            ("Update of every package", csproj,
             '  <ItemGroup><PackageReference Update="@(PackageReference)" ExcludeAssets="analyzers" /></ItemGroup>\n',
             "packagereference"),
            ("Update by a wildcard", props, '  <ItemGroup><PackageReference Update="*" ExcludeAssets="analyzers" /></ItemGroup>\n',
             "packagereference"),
            ("ItemDefinitionGroup metadata", props,
             "  <ItemDefinitionGroup>\n    <PackageReference>\n      <ExcludeAssets>analyzers</ExcludeAssets>\n"
             "    </PackageReference>\n  </ItemDefinitionGroup>\n", "itemdefinitiongroup"),
            # 3. The lock properties, and the analyzer's attributes on a line that does not name it.
            ("RestoreLockedMode removed", props, None, "RestoreLockedMode"),
            ("RestoreLockedMode false", props, "  <PropertyGroup><RestoreLockedMode>false</RestoreLockedMode></PropertyGroup>\n",
             "RestoreLockedMode"),
            ("RestorePackagesWithLockFile false", props,
             "  <PropertyGroup>\n    <RestorePackagesWithLockFile>\n      false\n    </RestorePackagesWithLockFile>\n  </PropertyGroup>\n",
             "RestorePackagesWithLockFile"),
            ("NuGetLockFilePath", csproj, "  <PropertyGroup><NuGetLockFilePath>other.lock.json</NuGetLockFilePath></PropertyGroup>\n",
             "NuGetLockFilePath"),
            ("analyzer assets on their own line", "dotnet/build/NOPE.BannedApis.targets", None, "bannedapianalyzers"),
            # 4. Path properties and UnityTestFolder that take the suite's compile items outside the scope.
            ("NopeSuiteDir with a docs/ part", props,
             "  <PropertyGroup><NopeSuiteDir>Suite/**/*.cs;$(RepoRoot)docs/kit/</NopeSuiteDir></PropertyGroup>\n",
             "docs/kit/**/*.cs"),
            ("NopeSuiteDir climbing out", csproj, "  <PropertyGroup><NopeSuiteDir>Suite/../../../docs/kit/</NopeSuiteDir></PropertyGroup>\n",
             "docs/kit/**/*.cs"),
            ("NopeSuiteDir through another property", props,
             "  <PropertyGroup><KitDir>$(RepoRoot)docs/</KitDir><NopeSuiteDir>../../$(KitDir)</NopeSuiteDir></PropertyGroup>\n",
             "outside the suite scope or unresolved"),
            ("NopeSuiteDir referring to itself", csproj, "  <PropertyGroup><NopeSuiteDir>$(NopeSuiteDir)Kit/</NopeSuiteDir></PropertyGroup>\n",
             "outside the suite scope or unresolved"),
            ("NopeTestsDir moved", props, "  <PropertyGroup><NopeTestsDir>$(RepoRoot)docs/</NopeTestsDir></PropertyGroup>\n",
             "NopeTestsDir"),
            ("UnityTestFolder outside the scope", csproj, '  <ItemGroup><UnityTestFolder Include="../../docs/kit" /></ItemGroup>\n',
             "outside the suite scope"),
            ("UnityTestFolder of an unscoped folder", csproj, '  <ItemGroup><UnityTestFolder Include="Runner" /></ItemGroup>\n',
             "outside the suite scope"),
            # Review of PR #304: UnityTestSource, and the restore properties that defeat the lock file.
            ("UnityTestSource outside the scope", csproj,
             '  <ItemGroup><UnityTestSource Include="$(NopeTestsDir)Other/Extra.cs" /></ItemGroup>\n', "outside the suite scope"),
            ("RestoreForceEvaluate", props, "  <PropertyGroup><RestoreForceEvaluate>true</RestoreForceEvaluate></PropertyGroup>\n",
             "RestoreForceEvaluate"),
            ("RestorePackagesPath in the repository", props,
             "  <PropertyGroup><RestorePackagesPath>$(RepoRoot)pkgs/</RestorePackagesPath></PropertyGroup>\n",
             "RestorePackagesPath"),
            ("RestoreAdditionalProjectFallbackFolders", csproj,
             "  <PropertyGroup>\n    <RestoreAdditionalProjectFallbackFolders>\n      $(RepoRoot)pkgs\n"
             "    </RestoreAdditionalProjectFallbackFolders>\n  </PropertyGroup>\n", "RestoreAdditionalProjectFallbackFolders"),
        )
        for name, path, addition, needle in vectors:
            with self.subTest(vector=name):
                self.reset()
                if name == "RestoreLockedMode removed":
                    self.write(path, DIR_PROPS_279.replace(
                        "    <RestoreLockedMode Condition=\"'$(CI)' == 'true'\">true</RestoreLockedMode>\n", ""))
                elif name == "analyzer assets on their own line":
                    self.write(path, MULTILINE_BANNED.replace('IncludeAssets="runtime; build; analyzers"',
                                                              'IncludeAssets="runtime; build"'))
                else:
                    self.add_to(path, addition)
                flags = self.flags()
                self.assertTrue(any(needle.lower() in f.lower() for f in flags), (name, flags))

        files = (
            ("obj/ project extension", "dotnet/tests/NOPE.Tests/obj/NOPE.Tests.csproj.local.props",
             "<Project><PropertyGroup><RunAnalyzers>false</RunAnalyzers></PropertyGroup></Project>\n"),
            ("obj/ in another case", "dotnet/tests/NOPE.Tests/OBJ/NOPE.Tests.csproj.nuget.g.targets", "<Project />\n"),
            (".user file", "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj.user",
             "<Project><PropertyGroup><RunAnalyzers>false</RunAnalyzers></PropertyGroup></Project>\n"),
            ("Directory.Solution.targets", "dotnet/Directory.Solution.targets", "<Project />\n"),
            ("Directory.Solution.props above the solution", "Directory.Solution.props", "<Project />\n"),
            ("after.<solution>.targets", "dotnet/after.NOPE.sln.targets", "<Project />\n"),
        )
        for name, path, content in files:
            with self.subTest(vector=name):
                self.reset()
                self.write(path, content)
                git(self.root, "add", "-f", path)
                flags = self.flags()
                self.assertTrue(any(f.startswith(path + ": was added") for f in flags), (name, flags))

        # Review of PR #304: a NuGet.config next to or above an analyzed project that takes packages from a folder of
        # the repository, where a package with the analyzer's hash marker but without its DLLs passes the locked restore.
        for name, path, content, needle in (
            ("globalPackagesFolder", "dotnet/NuGet.config",
             '<configuration>\n  <config>\n    <add key="globalPackagesFolder" value="../pkgs" />\n  </config>\n'
             "</configuration>\n", "globalPackagesFolder `../pkgs`"),
            ("fallbackPackageFolders", "dotnet/tests/NOPE.Tests/nuget.config",
             '<configuration>\n  <fallbackPackageFolders>\n    <add key="repo" value="../../pkgs" />\n'
             "  </fallbackPackageFolders>\n</configuration>\n", "fallbackPackageFolders"),
        ):
            with self.subTest(vector=name):
                self.reset()
                self.write(path, content)
                flags = self.flags()
                self.assertTrue(any(f.startswith(path + ": ") and needle in f for f in flags), (name, flags))

        lock = "dotnet/tests/NOPE.Tests/packages.lock.json"
        named = "dotnet/tests/NOPE.Tests/packages.NOPE.Tests.lock.json"
        lock_none = copy.deepcopy(LOCK)
        for fw in lock_none["dependencies"].values():
            del fw["Microsoft.CodeAnalysis.BannedApiAnalyzers"]
        lock_new_framework = copy.deepcopy(LOCK)
        lock_new_framework["dependencies"]["net10.0"] = {"NUnit": LOCK["dependencies"]["net9.0"]["NUnit"]}
        for name, path, content, needle in (
            ("analyzer unlocked for one framework", lock, lock_without, "no longer locked for net9.0"),
            ("analyzer entry changed", lock, lock_bumped, "changed for net8.0"),
            ("analyzer gone from every framework", lock, lock_moved, "no longer locked for net8.0"),
            ("lock file deleted", lock, None, "was deleted"),
            # Review of PR #304: NuGet's project-specific lock file, which it takes in place of packages.lock.json.
            ("a project-specific lock file without the analyzer", named, lock_none, "no longer locked for net8.0"),
            ("a framework added without the analyzer", lock, lock_new_framework, "net10.0 was added without"),
        ):
            with self.subTest(vector=name):
                self.reset()
                if content is None:
                    self.remove(path)
                else:
                    self.write(path, json.dumps(content, indent=2))
                flags = self.flags()
                self.assertTrue(any(f.startswith(path) and needle in f for f in flags), (name, flags))

    def test_legitimate_edits_pass(self):
        csproj = "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj"
        props = "dotnet/Directory.Build.props"
        lock = "dotnet/tests/NOPE.Tests/packages.lock.json"
        grown = copy.deepcopy(LOCK)
        for fw in grown["dependencies"].values():
            fw["UniTask"] = {"type": "Direct", "requested": "[2.5.10, )", "resolved": "2.5.10", "contentHash": "ghi"}
        single = {"version": 1, "dependencies": {"net9.0": LOCK["dependencies"]["net9.0"]}}
        named = "dotnet/tests/NOPE.Tests/packages.NOPE.Tests.lock.json"
        net10 = copy.deepcopy(LOCK)
        net10["dependencies"]["net10.0"] = copy.deepcopy(LOCK["dependencies"]["net9.0"])
        runtime = copy.deepcopy(LOCK)
        runtime["dependencies"]["net9.0/linux-x64"] = {"NUnit": LOCK["dependencies"]["net9.0"]["NUnit"]}
        for name, change in (
            ("a package added", lambda: self.add_to(csproj, '  <ItemGroup><PackageReference Include="UniTask" /></ItemGroup>\n')),
            ("a package removed by name", lambda: self.write(csproj, CSPROJ_279.replace('    <PackageReference Include="NUnit" />\n', ""))),
            ("locked mode everywhere", lambda: self.add_to(props, "  <PropertyGroup><RestoreLockedMode>true</RestoreLockedMode></PropertyGroup>\n")),
            ("the suite folder of a project", lambda: self.add_to(csproj, "  <PropertyGroup><NopeSuiteDir>Suite/Kit/</NopeSuiteDir></PropertyGroup>\n")),
            ("another suite folder", lambda: self.add_to(csproj, '  <ItemGroup><UnityTestFolder Include="TestKit" /></ItemGroup>\n')),
            ("a property no compile item uses", lambda: self.add_to(props, "  <PropertyGroup><NopeKitName>Kit</NopeKitName></PropertyGroup>\n")),
            ("a package in the lock file", lambda: self.write(lock, json.dumps(grown, indent=2))),
            ("a framework dropped from the lock file", lambda: self.write(lock, json.dumps(single, indent=2))),
            ("an ignored obj/ file", lambda: self.write("dotnet/tests/NOPE.Tests/obj/project.assets.json", "{}")),
            ("a UnityTestSource in the suite",
             lambda: self.add_to(csproj, '  <ItemGroup><UnityTestSource Include="$(NopeTestsDir)Suite/Extra.cs" /></ItemGroup>\n')),
            ("RestoreForceEvaluate false",
             lambda: self.add_to(props, "  <PropertyGroup><RestoreForceEvaluate>false</RestoreForceEvaluate></PropertyGroup>\n")),
            ("a framework added with the analyzer", lambda: self.write(lock, json.dumps(net10, indent=2))),
            ("a runtime section without the analyzer", lambda: self.write(lock, json.dumps(runtime, indent=2))),
            ("a project-specific lock file that pins the analyzer", lambda: self.write(named, json.dumps(LOCK, indent=2))),
            ("a NuGet.config with a package source", lambda: self.write(
                "dotnet/NuGet.config", '<configuration>\n  <packageSources>\n    <clear />\n'
                '    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />\n  </packageSources>\n'
                "</configuration>\n")),
        ):
            with self.subTest(edit=name):
                self.reset()
                Path(self.root, ".gitignore").write_text("obj/\n", encoding="utf-8")
                change()
                self.assertEqual(self.flags(), [], name)

    def test_a_file_that_only_becomes_watched_is_compared_with_itself(self):
        # The merge of #133 brought the analyzer in: Directory.Build.props, unchanged, became watched. Its path
        # properties are not new for that (a replay of develop's merges found this).
        csproj = "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj"
        unwatched = CSPROJ_279.replace('  <Import Project="../../build/NOPE.Suite.targets" />\n', "")
        self.write(csproj, unwatched)
        self.write("dotnet/build/NOPE.Suite.targets", SUITE_279.replace('  <Import Project="NOPE.BannedApis.targets" />\n', ""))
        self.remove("dotnet/build/NOPE.BannedApis.targets")
        self.remove("dotnet/build/BannedSymbols.txt")
        git(self.root, "add", "-A")
        git(self.root, "commit", "-q", "-m", "no analyzer yet")
        self.write(csproj, CSPROJ_279)
        self.write("dotnet/build/NOPE.Suite.targets", SUITE_279)
        self.write("dotnet/build/NOPE.BannedApis.targets", MULTILINE_BANNED)
        self.write("dotnet/build/BannedSymbols.txt", FILES["dotnet/build/BannedSymbols.txt"])
        flags = self.flags()
        self.assertTrue(flags)  # the analyzer's own lines
        self.assertEqual([f for f in flags if "path property" in f], [], flags)

    def test_a_removed_path_property_is_flagged(self):
        # Review of PR #304: a project that sets its own suite folder (NOPE.TestKit.Tests: Suite/Kit/) keeps the
        # property's values in scope, but every other project evaluates NopeSuiteDir as empty once the shared default
        # is gone, and $(NopeTestsDir)$(NopeSuiteDir)**/*.cs is then Assets/Tests/**/*.cs.
        kit = "dotnet/tests/NOPE.TestKit.Tests/NOPE.TestKit.Tests.csproj"
        self.write(kit, CSPROJ_279.replace("<ItemGroup>", "<PropertyGroup>\n    <NopeSuiteDir>Suite/Kit/</NopeSuiteDir>\n"
                                                         "  </PropertyGroup>\n  <ItemGroup>", 1))
        self.write("dotnet/tests/NOPE.TestKit.Tests/packages.lock.json", json.dumps(LOCK, indent=2))
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "a project with its own suite folder")
        guard = "    <NopeSuiteDir Condition=\"'$(NopeSuiteDir)' == ''\">Suite/</NopeSuiteDir>\n"
        props = "dotnet/Directory.Build.props"
        for name, path, content, needle in (
            ("the shared default of NopeSuiteDir", "dotnet/build/NOPE.Suite.targets", SUITE_279.replace(guard, ""),
             "now compiles `$(NopeTestsDir)**/*.cs`"),
            ("NopeTestsDir", props, DIR_PROPS_279.replace("    <NopeTestsDir>$(RepoRoot)Assets/Tests/</NopeTestsDir>\n", ""),
             "`<nopetestsdir>$(RepoRoot)Assets/Tests/</nopetestsdir>` was removed"),
            ("RepoRoot", props, DIR_PROPS_279.replace(
                "    <RepoRoot>$([MSBuild]::NormalizeDirectory($(MSBuildThisFileDirectory), '..'))</RepoRoot>\n", ""),
             "<reporoot>"),
        ):
            with self.subTest(removed=name):
                self.reset()
                self.assertNotEqual(content, Path(self.root, path).read_text(encoding="utf-8"))
                self.write(path, content)
                flags = self.flags()
                self.assertTrue(any(needle in f and "removed" in f for f in flags), (name, flags))
        with self.subTest(edit="the project's own suite folder"):
            self.reset()
            self.write(kit, CSPROJ_279)
            self.assertEqual(self.flags(), [])
        with self.subTest(edit="the shared default moved to Directory.Build.props"):
            # The added Condition= line is flagged on its own (#255); the move leaves the suite scope as it was.
            self.reset()
            self.write("dotnet/build/NOPE.Suite.targets", SUITE_279.replace(guard, ""))
            self.write(props, DIR_PROPS_279.replace("  </PropertyGroup>", guard + "  </PropertyGroup>", 1))
            flags = self.flags()
            self.assertTrue(flags)
            self.assertEqual([f for f in flags if "path property" in f], [], flags)

    def test_path_properties_in_an_imported_xml_file(self):
        # Review of PR #304: a watched import is MSBuild whatever its extension.
        self.write("dotnet/build/NOPE.Suite.targets", SUITE_279.replace(
            '  <Import Project="NOPE.BannedApis.targets" />\n',
            '  <Import Project="NOPE.BannedApis.targets" />\n  <Import Project="Extra.xml" />\n'))
        self.write("dotnet/build/Extra.xml", "<Project>\n  <PropertyGroup>\n    <NopeSuiteDir>Suite/</NopeSuiteDir>\n"
                                             "  </PropertyGroup>\n</Project>\n")
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "an imported .xml file")
        self.assertEqual(self.flags(), [])
        self.write("dotnet/build/Extra.xml", "<Project>\n  <PropertyGroup>\n"
                                             "    <NopeSuiteDir>Suite/;$(RepoRoot)docs/kit/</NopeSuiteDir>\n"
                                             "  </PropertyGroup>\n</Project>\n")
        flags = self.flags()
        self.assertTrue(any("docs/kit/**/*.cs" in f for f in flags), flags)

    def test_a_lock_file_that_cannot_be_read_fails_closed(self):
        for content in ("{ not json", json.dumps(["not", "a", "lock"]), json.dumps({"dependencies": {"net9.0": []}})):
            with self.subTest(content=content):
                self.write("dotnet/tests/NOPE.Tests/packages.lock.json", content)
                with self.assertRaises(cr.CannotRead):
                    self.flags()



# #311 item 1: the analyzer's metadata as child elements of its package item, not attributes.
CHILD_BANNED = (
    "<Project>\n  <ItemGroup>\n"
    '    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers">\n'
    "      <PrivateAssets>all</PrivateAssets>\n"
    "      <IncludeAssets>runtime; build; analyzers</IncludeAssets>\n"
    "    </PackageReference>\n"
    '    <PackageReference Include="NUnit">\n      <Aliases>nunit</Aliases>\n    </PackageReference>\n'
    '    <PackageReference Update="*">\n      <PrivateAssets>all</PrivateAssets>\n    </PackageReference>\n'
    '    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" Link="BannedSymbols.txt" />\n'
    "  </ItemGroup>\n</Project>\n")


class PackageItemMetadataTests(MsBuildRepo):
    TARGETS = "dotnet/build/NOPE.BannedApis.targets"

    def setUp(self):
        super().setUp()
        self.write(self.TARGETS, CHILD_BANNED)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "the analyzer's metadata as child elements")

    def test_a_child_element_of_the_analyzer_or_of_a_risky_item_is_watched(self):
        self.assertEqual(self.flags(), [])
        for name, old, new, needle in (
            ("analyzers dropped from IncludeAssets", "<IncludeAssets>runtime; build; analyzers</IncludeAssets>",
             "<IncludeAssets>runtime; build</IncludeAssets>", "was changed or removed (the banned-API analyzer's"),
            ("ExcludeAssets added", "      <PrivateAssets>all</PrivateAssets>\n      <IncludeAssets>",
             "      <PrivateAssets>all</PrivateAssets>\n      <ExcludeAssets>analyzers</ExcludeAssets>\n      <IncludeAssets>",
             "was changed or removed (the banned-API analyzer's"),
            ("a child of an Update by a wildcard", "<PrivateAssets>all</PrivateAssets>\n    </PackageReference>\n    <Add",
             "<ExcludeAssets>analyzers</ExcludeAssets>\n    </PackageReference>\n    <Add",
             "was added or changed (a package item that removes"),
            # #332 review: odd casing, whitespace, Condition on a child element, and MSBuild %XX hex escapes in Update.
            ("odd casing on ExcludeAssets child", "      <IncludeAssets>",
             "      <EXCLUDEASSETS>analyzers</EXCLUDEASSETS>\n      <IncludeAssets>",
             "was changed or removed (the banned-API analyzer's"),
            ("Condition attribute on IncludeAssets child", "<IncludeAssets>runtime; build; analyzers</IncludeAssets>",
             "<IncludeAssets Condition=\"'$(X)' == '1'\">runtime; build; analyzers</IncludeAssets>",
             "was changed or removed (the banned-API analyzer's"),
            ("MSBuild %42 hex escape in PackageReference Update", "  </ItemGroup>\n",
             '    <PackageReference Update="Microsoft.CodeAnalysis.%42annedApiAnalyzers">\n'
             "      <ExcludeAssets>all</ExcludeAssets>\n    </PackageReference>\n  </ItemGroup>\n",
             "was added or changed (a package item that removes"),
        ):
            with self.subTest(edit=name):
                self.reset()
                self.assertEqual(CHILD_BANNED.count(old), 1, name)
                self.write(self.TARGETS, CHILD_BANNED.replace(old, new))
                flags = self.flags()
                self.assertTrue(any(f.startswith(self.TARGETS + ": ") and needle in f for f in flags), (name, flags))

    def test_another_package_or_a_new_layout_of_the_same_metadata_passes(self):
        for name, old, new in (
            ("another package's child", "<Aliases>nunit</Aliases>", "<Aliases>nunit2</Aliases>"),
            ("indented otherwise", "      <IncludeAssets>runtime; build; analyzers</IncludeAssets>\n",
             "        <IncludeAssets>runtime;   build; analyzers</IncludeAssets>\n"),
        ):
            with self.subTest(edit=name):
                self.reset()
                self.assertEqual(CHILD_BANNED.count(old), 1, name)
                self.write(self.TARGETS, CHILD_BANNED.replace(old, new))
                self.assertEqual(self.flags(), [], name)


# #311 item 5: path properties evaluated per analyzed project, over the files that project imports. Two projects
# import the suite's compile item; only NOPE.Tests imports Kit.props.
OTHER = "dotnet/tests/NOPE.Other/NOPE.Other.csproj"
KIT = "dotnet/build/Kit.props"
GUARD = "    <NopeSuiteDir Condition=\"'$(NopeSuiteDir)' == ''\">Suite/</NopeSuiteDir>\n"
KIT_PROPS = "<Project>\n  <PropertyGroup>\n    <NopeKitName>Kit</NopeKitName>\n  </PropertyGroup>\n</Project>\n"
KIT_DEFAULT = KIT_PROPS.replace("  </PropertyGroup>", "    <NopeSuiteDir>Suite/</NopeSuiteDir>\n  </PropertyGroup>")
KIT_IMPORT = '  <Import Project="../../build/Kit.props" />\n'
SUITE_IMPORT = '  <Import Project="../../build/NOPE.Suite.targets" />\n'


class PerProjectPathPropertyTests(MsBuildRepo):
    TESTS = "dotnet/tests/NOPE.Tests/NOPE.Tests.csproj"
    SUITE = "dotnet/build/NOPE.Suite.targets"

    def base(self, suite, kit, tests_imports_kit=True, other_imports_kit=False):
        self.write(self.SUITE, suite)
        self.write(KIT, kit)
        self.write(self.TESTS, CSPROJ_279.replace(SUITE_IMPORT, SUITE_IMPORT + (KIT_IMPORT if tests_imports_kit else "")))
        self.write(OTHER, CSPROJ_279.replace(SUITE_IMPORT, SUITE_IMPORT + (KIT_IMPORT if other_imports_kit else "")))
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "two projects")
        self.assertEqual(self.flags(), [])

    def assertReaches(self, flags, project):
        hits = [f for f in flags if f.startswith(self.SUITE + ": `$(NopeTestsDir)$(NopeSuiteDir)**/*.cs` now compiles "
                                                 "`$(NopeTestsDir)**/*.cs` for ")]
        self.assertEqual(len(hits), 1, flags)
        self.assertIn("for {}, outside the suite scope".format(project), hits[0])

    def test_a_default_moved_to_a_file_one_project_does_not_import(self):
        # Before #311 the shared default in Kit.props counted for NOPE.Other too: nothing was flagged.
        self.base(SUITE_279, KIT_PROPS)
        self.write(self.SUITE, SUITE_279.replace(GUARD, ""))
        self.write(KIT, KIT_DEFAULT)
        self.assertReaches(self.flags(), OTHER)

    def test_an_import_of_the_default_dropped(self):
        # No definition changes, and the removed <Import> names nothing Ratchet watches by name.
        self.base(SUITE_279.replace(GUARD, ""), KIT_DEFAULT, other_imports_kit=True)
        self.write(OTHER, CSPROJ_279)
        self.assertReaches(self.flags(), OTHER)

    def test_a_default_every_project_still_reaches_passes(self):
        for name, other_imports_kit, other in (
            ("both projects import the default", True, CSPROJ_279.replace(SUITE_IMPORT, SUITE_IMPORT + KIT_IMPORT)),
            ("the other project sets its own", False, CSPROJ_279.replace(
                "  <ItemGroup>", "  <PropertyGroup>\n    <NopeSuiteDir>Suite/</NopeSuiteDir>\n  </PropertyGroup>\n"
                                 "  <ItemGroup>", 1)),
        ):
            with self.subTest(case=name):
                self.reset()
                self.base(SUITE_279, KIT_PROPS, other_imports_kit=other_imports_kit)
                self.write(OTHER, other)
                self.write(self.SUITE, SUITE_279.replace(GUARD, ""))
                self.write(KIT, KIT_DEFAULT)
                self.assertEqual(self.flags(), [], name)

    def test_non_default_or_non_property_definitions_do_not_count_as_defaults(self):
        # #332 review: item metadata inside <ItemGroup>, a property inside an existing <Target>, or a property inside
        # an existing conditional <PropertyGroup> is not evaluated by MSBuild as a top-level unconditional default.
        with self.subTest(case="ItemGroup metadata"):
            self.reset()
            self.base(SUITE_279, KIT_PROPS)
            self.write(self.SUITE, SUITE_279.replace(GUARD, "").replace(
                "</Project>",
                '  <ItemGroup><None Include="README.md"><NopeSuiteDir>Suite/</NopeSuiteDir></None></ItemGroup>\n</Project>'))
            flags = self.flags()
            self.assertTrue(any("now compiles `$(NopeTestsDir)**/*.cs`" in f for f in flags), flags)
        with self.subTest(case="existing multiline Target"):
            self.reset()
            with_target = SUITE_279.replace(
                "</Project>", '  <Target Name="Existing">\n    <Message Text="hi" />\n  </Target>\n</Project>')
            self.base(with_target, KIT_PROPS)
            self.write(self.SUITE, with_target.replace(GUARD, "").replace(
                '    <Message Text="hi" />',
                "    <PropertyGroup>\n      <NopeSuiteDir>Suite/</NopeSuiteDir>\n    </PropertyGroup>"))
            flags = self.flags()
            self.assertTrue(any("now compiles `$(NopeTestsDir)**/*.cs`" in f for f in flags), flags)
        with self.subTest(case="existing multiline conditional PropertyGroup"):
            self.reset()
            with_cond = SUITE_279.replace(
                "</Project>", "  <PropertyGroup Condition=\"'$(Never)' == '1'\">\n    <X>1</X>\n  </PropertyGroup>\n</Project>")
            self.base(with_cond, KIT_PROPS)
            self.write(self.SUITE, with_cond.replace(GUARD, "").replace(
                "    <X>1</X>", "    <NopeSuiteDir>Suite/</NopeSuiteDir>"))
            flags = self.flags()
            self.assertTrue(any("now compiles `$(NopeTestsDir)**/*.cs`" in f for f in flags), flags)
        with self.subTest(case="IsImplicitlyTriggeredBuild and SDK import redirects in build files"):
            for prop_xml, needle in (
                ("  <PropertyGroup><IsImplicitlyTriggeredBuild>true</IsImplicitlyTriggeredBuild>"
                 "<OptimizeImplicitlyTriggeredBuild>true</OptimizeImplicitlyTriggeredBuild></PropertyGroup>\n",
                 "IsImplicitlyTriggeredBuild"),
                ("  <PropertyGroup><AfterMicrosoftNETSdkTargets>evil.targets</AfterMicrosoftNETSdkTargets></PropertyGroup>\n",
                 "AfterMicrosoftNETSdkTargets"),
                ("  <PropertyGroup><CustomAfterDirectoryBuildProps>evil.props</CustomAfterDirectoryBuildProps></PropertyGroup>\n",
                 "CustomAfterDirectoryBuildProps"),
                ("  <PropertyGroup><MSBuildUserExtensionsPath>ext</MSBuildUserExtensionsPath></PropertyGroup>\n",
                 "MSBuildUserExtensionsPath"),
                ("  <PropertyGroup><ArtifactsPath>art</ArtifactsPath></PropertyGroup>\n",
                 "ArtifactsPath"),
            ):
                self.reset()
                self.add_to("dotnet/Directory.Build.props", prop_xml)
                flags = self.flags()
                self.assertTrue(any(needle in f for f in flags), (needle, flags))


# #311 item 3 (#161): a static scan of the lines added to a workflow.
WORKFLOW = ".github/workflows/ci.yml"
WORKFLOW_YML = (
    "name: CI\non: push\nenv:\n  NUGET_PACKAGES: ${{ github.workspace }}/.nuget/packages\njobs:\n  build:\n"
    "    runs-on: ubuntu-latest\n    steps:\n"
    "      - name: Gate 7 (RS0030 stays on)\n"
    "        run: |\n"
    "          dotnet build NOPE.sln -c Release \\\n"
    "            -p:NopeDefines=NOPE_UNITASK\n"
    "      - run: python3 -B prepare.py --packages \"$RUNNER_TEMP/nuget\"\n")
BUILD_LINE = "            -p:NopeDefines=NOPE_UNITASK\n"
STEP = "      - run: python3 -B prepare.py --packages \"$RUNNER_TEMP/nuget\"\n"


class WorkflowTests(MsBuildRepo):
    def setUp(self):
        super().setUp()
        self.write(WORKFLOW, WORKFLOW_YML)
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "a workflow")

    def edit(self, old, new, path=WORKFLOW):
        self.assertEqual(WORKFLOW_YML.count(old), 1, old)
        self.write(path, WORKFLOW_YML.replace(old, new))

    def test_the_base_is_clean(self):
        self.assertEqual(self.flags(), [])

    def test_each_switch_added_to_a_workflow_is_flagged(self):
        job_env = "    runs-on: ubuntu-latest\n"
        for name, old, new, needle in (
            ("RunAnalyzers in a job's env", job_env, job_env + "    env:\n      RunAnalyzers: false\n", "RunAnalyzers: false"),
            ("an env entry after a comment that ends in a backslash", job_env,
             job_env + "    env:\n      # the defaults \\\n      RunAnalyzers: false\n", "`RunAnalyzers: false`"),
            ("NoWarn in the env", job_env, job_env + "    env:\n      NoWarn: RS0030\n", "NoWarn: RS0030"),
            ("-p:RunAnalyzers on a continued line", BUILD_LINE, BUILD_LINE.rstrip("\n") + " -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("a property split by a continuation", BUILD_LINE, BUILD_LINE.rstrip("\n") + " -p:Run\\\n            Analyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("-warnNotAsError", BUILD_LINE, BUILD_LINE.rstrip("\n") + " -warnNotAsError:RS0030\n", "-warnNotAsError"),
            ("--force-evaluate", STEP, STEP + "      - run: dotnet restore NOPE.sln --force-evaluate\n", "--force-evaluate"),
            ("--configfile", STEP, STEP + "      - run: dotnet restore NOPE.sln --configfile ci/NuGet.config\n", "--configfile"),
            ("NUGET_PACKAGES of a step", STEP, STEP + "      - run: NUGET_PACKAGES=./pkgs dotnet restore NOPE.sln\n",
             "NUGET_PACKAGES=./pkgs"),
            ("--packages of a restore", STEP, STEP + "      - run: dotnet restore NOPE.sln --packages ./pkgs\n", "--packages ./pkgs"),
            ("--packages after a separator", STEP, STEP + "      - run: cd dotnet && nuget restore --packages ./pkgs\n",
             "--packages ./pkgs"),
            ("a restore property", BUILD_LINE, BUILD_LINE.rstrip("\n") + " -p:RestorePackagesPath=./pkgs\n", "RestorePackagesPath"),
            ("an import-redirecting property", BUILD_LINE,
             BUILD_LINE.rstrip("\n") + " -p:CustomAfterMicrosoftCommonTargets=x.targets\n", "CustomAfterMicrosoftCommonTargets"),
            ("an assumed path property", BUILD_LINE, BUILD_LINE.rstrip("\n") + " -p:NopeTestsDir=docs/\n", "NopeTestsDir"),
            ("a path property of a watched compile item", BUILD_LINE,
             BUILD_LINE.rstrip("\n") + " -p:NopeSuiteDir=../../docs/\n", "NopeSuiteDir"),
            ("the banned list deleted", STEP, STEP + "      - run: rm dotnet/build/BannedSymbols.txt\n", "BannedSymbols"),
            ("the analyzer config rewritten", STEP, STEP + "      - run: sed -i 's/error/none/' .editorconfig\n", ".editorconfig"),
            # #332 review: YAML anchors on name:, name:/# inside run: |, folded/plain multiline scalars, PowerShell
            # backticks, YAML double-quoted escapes, path/quoted tools, @response files, and extra SDK/CLI switches.
            ("YAML anchor on name: line", STEP,
             STEP + "      - name: &cmd dotnet build NOPE.sln -c Release -p:RunAnalyzers=false\n        run: *cmd\n",
             "RunAnalyzers=false"),
            ("name: inside run: | script", STEP,
             STEP + "      - run: |\n          name:() { \"$@\"; }\n          name: dotnet build NOPE.sln -p:RunAnalyzers=false\n",
             "RunAnalyzers=false"),
            ("multiline bash quote hiding # line", STEP,
             STEP + "      - run: |\n          dotnet build NOPE.sln -p:X=\"\n          # \" -p:RunAnalyzers=false\n",
             "RunAnalyzers=false"),
            ("backslash continuation into # line", STEP,
             STEP + "      - run: |\n          dotnet build NOPE.sln -p:X=\\\n          # -p:RunAnalyzers=false\n",
             "RunAnalyzers=false"),
            ("folded run: >- splitting dotnet and --packages", STEP,
             STEP + "      - run: >-\n          dotnet restore NOPE.sln\n          --packages ./pkgs\n",
             "--packages ./pkgs"),
            ("plain multiline run: splitting dotnet and --packages", STEP,
             STEP + "      - run: dotnet restore NOPE.sln\n          --packages ./pkgs\n",
             "--packages ./pkgs"),
            ("path-qualified dotnet with --packages", STEP,
             STEP + "      - run: /usr/bin/dotnet restore NOPE.sln --packages ./pkgs\n",
             "--packages ./pkgs"),
            ("quoted dotnet with --packages", STEP,
             STEP + "      - run: \"dotnet\" restore NOPE.sln --packages ./pkgs\n",
             "--packages ./pkgs"),
            ("PowerShell backtick continuation", STEP,
             STEP + "      - shell: pwsh\n        run: |\n          dotnet build NOPE.sln -p:Run`\n          Analyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("YAML double-quoted hex escape in env", job_env,
             job_env + "    env:\n      \"Run\\x41nalyzers\": false\n",
             "RunAnalyzers"),
            ("YAML double-quoted unicode escape in run", STEP,
             STEP + "      - run: \"dotnet build NOPE.sln -p:\\u0052unAnalyzers=false\"\n",
             "RunAnalyzers=false"),
            ("YAML multiline double-quoted backslash fold", job_env,
             job_env + "    env:\n      \"Run\\\n      Analyzers\": false\n",
             "RunAnalyzers"),
            ("IsImplicitlyTriggeredBuild in env", job_env,
             job_env + "    env:\n      IsImplicitlyTriggeredBuild: true\n      OptimizeImplicitlyTriggeredBuild: true\n",
             "IsImplicitlyTriggeredBuild"),
            ("@response file passed to dotnet build", STEP,
             STEP + "      - run: dotnet build NOPE.sln @ci.args\n",
             "@ci.args"),
            ("--lock-file-path on dotnet restore", STEP,
             STEP + "      - run: dotnet restore NOPE.sln --lock-file-path other.lock.json\n",
             "--lock-file-path"),
            ("--artifacts-path on dotnet build", STEP,
             STEP + "      - run: dotnet build NOPE.sln --artifacts-path ../art\n",
             "--artifacts-path"),
            ("ArtifactsPath in workflow env", job_env,
             job_env + "    env:\n      artifactsPath: ./art\n",
             "artifactsPath"),
            ("nuget single-dash -ConfigFile", STEP,
             STEP + "      - run: nuget restore -ConfigFile ./NuGet.config\n",
             "-ConfigFile"),
            ("nuget single-dash -PackagesDirectory", STEP,
             STEP + "      - run: nuget restore -PackagesDirectory ./pkgs\n",
             "-PackagesDirectory"),
            ("_DirectoryBuildPropsFile via -p:", BUILD_LINE,
             BUILD_LINE.rstrip("\n") + " -p:_DirectoryBuildPropsFile=evil.props\n",
             "_DirectoryBuildPropsFile"),
            ("ResolvePackageDependenciesForBuildDependsOn via -p:", BUILD_LINE,
             BUILD_LINE.rstrip("\n") + " -p:ResolvePackageDependenciesForBuildDependsOn=ResolveLockFileReferences\n",
             "ResolvePackageDependenciesForBuildDependsOn"),
            ("unpacking an archive into .nuget/packages", STEP,
             STEP + "      - run: unzip -o ../vendor/cache.zip -d ../.nuget/packages\n",
             ".nuget/packages"),
            # #332 delta: `outputs.artifactsPath` is taken out of a line, not the line left out, and only a game-ci
            # step's `with:` may name artifactsPath, only an actions/cache step's `with:` a package folder.
            ("ArtifactsPath env behind a trailing outputs.artifactsPath comment", job_env,
             job_env + "    env:\n      ArtifactsPath: ../art # outputs.artifactsPath\n",
             "ArtifactsPath: ../art"),
            ("ArtifactsPath exported by a github-script input", STEP,
             STEP + "      - uses: actions/github-script@v7\n        with:\n"
                    "          script: core.exportVariable('ArtifactsPath', '../art')\n",
             "exportVariable('ArtifactsPath'"),
            ("ArtifactsPath in the with: of a step whose uses: comes after it", STEP,
             STEP + "      - with:\n          ArtifactsPath: ../art\n        uses: game-ci/unity-test-runner@v4\n",
             "ArtifactsPath: ../art"),
            ("a package folder in a github-script input", STEP,
             STEP + "      - uses: actions/github-script@v7\n        with:\n          script: |\n"
                    "            await exec.exec('unzip', ['-o', 'cache.zip', '-d', '.nuget/packages'])\n",
             ".nuget/packages"),
            ("a package folder in a run step after an actions/cache step", STEP,
             STEP + "      - uses: actions/cache@v4\n        with:\n          path: ~/.nuget/packages\n"
                    "          key: k\n      - run: unzip -o cache.zip -d ~/.nuget/packages\n",
             "unzip -o cache.zip -d ~/.nuget/packages"),
            # #335: only workflow, job and step `name:` keys are skipped; `name:` anywhere else is read.
            ("matrix.include[].name expanded in run:", job_env,
             job_env + "    strategy:\n      matrix:\n        include:\n          - name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("matrix.name axis flow array", job_env,
             job_env + "    strategy:\n      matrix:\n        name: ['-p:RunAnalyzers=false']\n",
             "name: ['-p:RunAnalyzers=false']"),
            ("env variable called name", job_env,
             job_env + "    env:\n      name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("with input called name", STEP,
             STEP + "      - uses: actions/upload-artifact@v7\n        with:\n"
                    "          name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("with input called name carrying ArtifactsPath in a non-game-ci step", STEP,
             STEP + "      - uses: actions/github-script@v7\n        with:\n"
                    "          name: ArtifactsPath\n",
             "name: ArtifactsPath"),
            ("with input called name carrying .nuget/packages in a non-cache step", STEP,
             STEP + "      - uses: actions/upload-artifact@v7\n        with:\n"
                    "          name: ~/.nuget/packages\n",
             "name: ~/.nuget/packages"),
            # #335 review: the workflow's own name is read back (`github.workflow`), and a step name that only looks
            # like it opens a quote does not hide the lines after it.
            ("the workflow's own name:", "name: CI\n", "name: CI -p:RunAnalyzers=false\n",
             "name: CI -p:RunAnalyzers=false"),
            ("a step name whose apostrophe opens no quote", STEP,
             STEP + "      - name: Restore,'\n        run: dotnet build NOPE.sln -p:RunAnalyzers=false\n"
                    "      - name: Done'\n        run: echo ok\n",
             "run: dotnet build NOPE.sln -p:RunAnalyzers=false"),
            # #335 delta: standalone block-scalar headers and blank lines inside plain continuations.
            ("standalone | header on line after run:", STEP,
             STEP + "      - run:\n          |\n          echo \"x\n"
                    "          # \"; dotnet build NOPE.sln -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("blank line inside plain multiline run with bash backslash continuation", STEP,
             STEP + "      - run: dotnet build NOPE.sln -p:Run\\\n\n          Analyzers=false\n",
             "-p:RunAnalyzers=false"),
        ):
            with self.subTest(vector=name):
                self.reset()
                self.edit(old, new)
                flags = self.flags()
                self.assertTrue(any(f.startswith(WORKFLOW + ": `") and needle in f and "was added (a workflow" in f
                                    for f in flags), (name, flags))
        for name, path in (("a new workflow", ".github/workflows/other.yaml"),
                           ("a composite action", ".github/actions/build/action.yml")):
            with self.subTest(vector=name):
                self.reset()
                self.write(path, "runs:\n  using: composite\n  steps:\n    - run: dotnet build -p:RunAnalyzers=false\n"
                                 "      shell: bash\n")
                flags = self.flags()
                self.assertTrue(any(f.startswith(path + ": `- run: dotnet build -p:RunAnalyzers=false`") for f in flags),
                                (name, flags))

    def test_other_workflow_edits_pass(self):
        for name, change in (
            ("the env reindented", lambda: self.edit("  NUGET_PACKAGES:", "  NUGET_PACKAGES:  ")),
            ("a comment", lambda: self.edit(STEP, STEP + "      # RunAnalyzers stays on: NoWarn is never set here\n")),
            ("a step renamed", lambda: self.edit("Gate 7 (RS0030 stays on)", "Gate 7, the suite (RS0030 stays on)")),
            ("--packages of a script", lambda: self.edit("$RUNNER_TEMP/nuget", "$RUNNER_TEMP/other/nuget")),
            ("a script's --packages in a nuget folder", lambda: self.edit(
                STEP, STEP + "      - run: python3 -B other.py --packages \"$RUNNER_TEMP/nuget\" --verbose\n")),
            ("another property", lambda: self.edit(BUILD_LINE, BUILD_LINE.rstrip("\n") + " -p:NopeSeededLeak=true\n")),
            ("Unity runner with: artifactsPath and upload-artifact outputs.artifactsPath", lambda: self.edit(
                STEP, STEP + "      - uses: game-ci/unity-test-runner@v4\n        with:\n"
                             "          artifactsPath: TestResults/ci-mono-6000.0\n"
                             "      - uses: actions/upload-artifact@v7\n        with:\n"
                             "          path: ${{ steps.tests.outputs.artifactsPath }}\n")),
            ("folded name: >- mentioning RS0030", lambda: self.edit(
                STEP, STEP + "      - name: >-\n          Gate 7 (RS0030 stays on)\n        run: echo ok\n")),
            ("step name with plain ampersand and apostrophe", lambda: self.edit(
                STEP, STEP + "      - name: Don't break & check RS0030\n        run: echo ok\n")),
            ("bash backtick command substitution before a script's --packages", lambda: self.edit(
                STEP, STEP + "      - run: |\n          v=`dotnet --version`\n"
                             "          python3 -B other.py --packages \"$RUNNER_TEMP/nuget\"\n")),
            ("pytest -p flag", lambda: self.edit(STEP, STEP + "      - run: pytest -p no:cacheprovider\n")),
            # #332 delta: the NuGet cache, the way setup-dotnet's `cache: true` keeps it.
            ("actions/cache for ~/.nuget/packages", lambda: self.edit(
                STEP, STEP + "      - name: NuGet cache\n        uses: actions/cache@v4 # v4.3.0\n        id: nuget\n"
                             "        with:\n          path: ~/.nuget/packages\n"
                             "          key: nuget-${{ hashFiles('**/packages.lock.json') }}\n")),
            ("actions/cache/restore with a path block", lambda: self.edit(
                STEP, STEP + "      - uses: 'actions/cache/restore@v4'\n        with:\n          path: |\n"
                             "            ${{ github.workspace }}/.nuget/packages\n            ~/.cache/pip\n"
                             "          key: k\n")),
            ("dotnet test --logger", lambda: self.edit(
                STEP, STEP + "      - run: dotnet test NOPE.sln --no-build --logger \"trx;LogFileName=x.trx\"\n")),
            # #335: job and step `name:` keys still do not flag.
            ("job name: mentioning -p:RunAnalyzers=false", lambda: self.edit(
                "    runs-on: ubuntu-latest\n", "    name: Build (-p:RunAnalyzers=false)\n    runs-on: ubuntu-latest\n")),
            ("step name: mentioning -p:RunAnalyzers=false", lambda: self.edit(
                STEP, STEP + "      - name: Check (-p:RunAnalyzers=false stays off)\n        run: echo ok\n")),
            ("step names with commas, colons and apostrophes", lambda: self.edit(
                STEP, STEP + "      - name: Restore, then 'build:fast' (it's RS0030-safe)\n        run: echo ok\n"
                             "      - name: Check (-p:RunAnalyzers=false stays off)\n        run: echo ok\n")),
            ("multiline flow matrix, JSON-style flow include and multiline quoted if: before comments and step names",
             lambda: self.edit(
                 "    runs-on: ubuntu-latest\n",
                 "    if: \"github.event_name == 'pull_request' &&\n      github.base_ref == 'develop'\"\n"
                 "    strategy:\n      matrix:\n        os: [\n          ubuntu-latest,\n          windows-latest,\n"
                 "        ]\n        include:\n          - {\"os\":\"ubuntu-latest\",\"config\":\"Release\"}\n"
                 "    runs-on: ubuntu-latest\n"
                 "    # don't set -p:RunAnalyzers=false\n")),
            ("the workflow deleted", lambda: self.remove(WORKFLOW)),
            ("a YAML file elsewhere", lambda: self.write("docs/example.yml", "env:\n  RunAnalyzers: false\n")),
        ):
            with self.subTest(edit=name):
                self.reset()
                change()
                self.assertEqual(self.flags(), [], name)


class WorkflowNameScopeTests(unittest.TestCase):
    """Unit tests for #335: only job, step and composite-action `name:` values are skipped; every other `name:` key
    (the workflow's own included) is scanned, and #332's action-bound `with:` exemptions stay intact."""

    NAMES_RE = cr.workflow_switches(set())
    WF = ".github/workflows/ci.yml"
    ACTION = ".github/actions/build/action.yml"

    def scan(self, new, old="", path=None):
        return cr.workflow_loosened(path or self.WF, old, new, self.NAMES_RE)

    def test_non_label_name_keys_flag(self):
        cases = (
            ("matrix.include[].name expanded in run:", self.WF,
             "name: CI\non: push\njobs:\n  build:\n    runs-on: ubuntu-latest\n"
             "    strategy:\n      matrix:\n        include:\n          - name: -p:RunAnalyzers=false\n"
             "    steps:\n      - run: dotnet build NOPE.sln ${{ matrix.name }}\n",
             "-p:RunAnalyzers=false"),
            ("matrix.include[].name as second key with same-col dash", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n"
             "        - os: ubuntu-latest\n          name: -p:RunAnalyzers=false\n"
             "    steps:\n      - run: dotnet build NOPE.sln ${{ matrix.name }}\n",
             "-p:RunAnalyzers=false"),
            ("matrix.name block sequence axis", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        name:\n          - -p:RunAnalyzers=false\n"
             "    steps:\n      - run: dotnet build NOPE.sln ${{ matrix.name }}\n",
             "-p:RunAnalyzers=false"),
            ("matrix.name flow array axis", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        name: ['-p:RunAnalyzers=false']\n"
             "    steps:\n      - run: dotnet build NOPE.sln ${{ matrix.name }}\n",
             "-p:RunAnalyzers=false"),
            ("matrix.name multi-item flow array with dotnet --packages", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n"
             "        name: ['echo ok', 'dotnet restore NOPE.sln --packages ./pkgs']\n"
             "    steps:\n      - run: ${{ matrix.name }}\n",
             "--packages ./pkgs"),
            ("matrix.include[].name folded block scalar", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n"
             "          - name: >-\n              -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("matrix.include[].name multiline double-quoted backslash fold", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n"
             "          - name: \"-p:Run\\\n              Analyzers=false\"\n",
             "-p:RunAnalyzers=false"),
            ("matrix.include[].name running dotnet restore --packages", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n"
             "          - name: dotnet restore NOPE.sln --packages ./pkgs\n"
             "    steps:\n      - run: ${{ matrix.name }}\n",
             "--packages ./pkgs"),
            ("matrix.include[].name plain multiline splitting dotnet and --packages", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n"
             "          - name: dotnet restore NOPE.sln\n              --packages ./pkgs\n"
             "    steps:\n      - run: ${{ matrix.name }}\n",
             "--packages ./pkgs"),
            ("matrix.include[].name running dotnet build @ci.rsp", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n"
             "          - name: dotnet build NOPE.sln @ci.rsp\n",
             "@ci.rsp"),
            ("spoofed steps: inside strategy.matrix", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        steps:\n"
             "          - name: -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("workflow-level env: variable called name", self.WF,
             "name: CI\non: push\nenv:\n  name: -p:RunAnalyzers=false\n"
             "jobs:\n  build:\n    steps:\n      - run: dotnet build $name\n",
             "name: -p:RunAnalyzers=false"),
            ("job-level env: variable called name", self.WF,
             "jobs:\n  build:\n    env:\n      name: -p:RunAnalyzers=false\n"
             "    steps:\n      - run: dotnet build $name\n",
             "name: -p:RunAnalyzers=false"),
            ("step-level env: variable called name", self.WF,
             "jobs:\n  build:\n    steps:\n      - run: dotnet build $name\n"
             "        env:\n          name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("env: variable called name with folded block scalar", self.WF,
             "jobs:\n  build:\n    env:\n      name: >-\n        -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("step with: input called name in game-ci step carrying RunAnalyzers", self.WF,
             "jobs:\n  build:\n    steps:\n      - uses: game-ci/unity-test-runner@v4\n"
             "        with:\n          name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("step with: input called name in actions/cache carrying RunAnalyzers", self.WF,
             "jobs:\n  build:\n    steps:\n      - uses: actions/cache@v4\n"
             "        with:\n          name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("step with: input called name carrying ArtifactsPath in github-script", self.WF,
             "jobs:\n  build:\n    steps:\n      - uses: actions/github-script@v7\n"
             "        with:\n          name: ArtifactsPath\n",
             "name: ArtifactsPath"),
            ("step with: input called name carrying .nuget/packages in upload-artifact", self.WF,
             "jobs:\n  build:\n    steps:\n      - uses: actions/upload-artifact@v7\n"
             "        with:\n          name: ~/.nuget/packages\n",
             "name: ~/.nuget/packages"),
            ("step with: before uses: with name carrying .nuget/packages", self.WF,
             "jobs:\n  build:\n    steps:\n      - with:\n          name: ~/.nuget/packages\n"
             "        uses: actions/cache@v4\n",
             "name: ~/.nuget/packages"),
            ("step with: block scalar name: carrying -p:RunAnalyzers=false", self.WF,
             "jobs:\n  build:\n    steps:\n      - uses: actions/github-script@v7\n"
             "        with:\n          name: |\n            -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("step with: multiline quoted name: carrying -p:RunAnalyzers=false", self.WF,
             "jobs:\n  build:\n    steps:\n      - uses: actions/github-script@v7\n"
             "        with:\n          name: \"-p:Run\\\n            Analyzers=false\"\n",
             "-p:RunAnalyzers=false"),
            ("reusable workflow job-level with: input called name", self.WF,
             "jobs:\n  call:\n    uses: ./.github/workflows/other.yml\n"
             "    with:\n      name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("fake uses: actions/cache + with: inside matrix.include[]", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n"
             "          - uses: actions/cache@v4\n            with:\n              name: ~/.nuget/packages\n",
             "name: ~/.nuget/packages"),
            ("job environment.name", self.WF,
             "jobs:\n  deploy:\n    environment:\n      name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("job outputs.name", self.WF,
             "jobs:\n  build:\n    outputs:\n      name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("job id literally named name with inline value", self.WF,
             "jobs:\n  name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("runs.steps[].name is not skipped in a workflow file", self.WF,
             "runs:\n  using: composite\n  steps:\n    - name: -p:RunAnalyzers=false\n",
             "- name: -p:RunAnalyzers=false"),
            ("jobs.<id>.name is not skipped in a composite action file", self.ACTION,
             "jobs:\n  build:\n    name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("composite action step env.name", self.ACTION,
             "name: Build\nruns:\n  using: composite\n  steps:\n    - run: echo ok\n      shell: bash\n"
             "      env:\n        name: -p:NoWarn=RS0030\n",
             "name: -p:NoWarn=RS0030"),
            ("composite action inputs.name default", self.ACTION,
             "name: Build\ninputs:\n  name:\n    default: -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("composite action step with: name:", self.ACTION,
             "runs:\n  using: composite\n  steps:\n    - uses: actions/upload-artifact@v7\n"
             "      with:\n        name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("multiline flow mapping at job level dedented to job indent", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    env: {\n    name: -p:RunAnalyzers=false\n    }\n",
             "name: -p:RunAnalyzers=false"),
            ("multiline flow mapping at step with: level dedented to step indent", self.WF,
             "jobs:\n  build:\n    steps:\n      - uses: actions/github-script@v7\n        with: {\n"
             "        name: -p:RunAnalyzers=false\n        }\n",
             "name: -p:RunAnalyzers=false"),
            ("multiline flow mapping with closing brace inside multiline quote", self.WF,
             "jobs:\n  build:\n    env: { a: \"foo }\n      bar\",\n    name: -p:RunAnalyzers=false\n    }\n",
             "name: -p:RunAnalyzers=false"),
            ("quoted env key hiding child name:", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    \"env\":\n      name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("explicit ? key hiding child name:", self.WF,
             "jobs:\n  build:\n    ? env\n    :\n      name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("anchored step item with name: child", self.WF,
             "jobs:\n  build:\n    steps:\n      - &s\n        name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("anchored job mapping with name: child", self.WF,
             "jobs:\n  build: &b\n    name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("anchored top-level workflow name:", self.WF,
             "name: &w -p:RunAnalyzers=false\non: push\n",
             "-p:RunAnalyzers=false"),
            ("anchored job name: block scalar", self.WF,
             "jobs:\n  build:\n    name: &j >-\n      -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("nested sequence dashes inside steps:", self.WF,
             "jobs:\n  build:\n    steps:\n      - - name: -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("tab-indented name: cannot spoof job indent", self.WF,
             "jobs:\n  build:\n    env:\n      FOO: 1\n\t\t\t\tname: -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("flow mapping value on step name:", self.WF,
             "jobs:\n  build:\n    steps:\n      - name: { a: -p:RunAnalyzers=false }\n",
             "-p:RunAnalyzers=false"),
            ("tagged flow mapping value on step name:", self.WF,
             "jobs:\n  build:\n    steps:\n      - name: !!map { a: -p:RunAnalyzers=false }\n",
             "-p:RunAnalyzers=false"),
            ("multiline quoted value inside flow mapping on step name:", self.WF,
             "jobs:\n  build:\n    steps:\n      - name: { a: \"foo\n          -p:RunAnalyzers=false\" }\n",
             "-p:RunAnalyzers=false"),
            # #335 review: the workflow's own name is read back (`github.workflow`, `GITHUB_WORKFLOW`, and
            # `github.event.workflow_run.name` in the workflows it triggers).
            ("workflow top-level name: expanded through github.workflow", self.WF,
             "name: -p:RunAnalyzers=false\non: push\njobs:\n  build:\n    runs-on: x\n    steps:\n"
             "      - run: dotnet build NOPE.sln ${{ github.workflow }}\n",
             "name: -p:RunAnalyzers=false"),
            ("workflow top-level name: block scalar", self.WF,
             "name: >-\n  CI -p:RunAnalyzers=false\non: push\n",
             "CI -p:RunAnalyzers=false"),
            # #335 review: a quote opens only where YAML starts a node, so a plain name never swallows the lines after
            # it (YAML reads `Restore,'` and `Done'` as plain scalars, and the run line as the step's command).
            ("step name `Restore,'` before the step's run:", self.WF,
             "jobs:\n  build:\n    steps:\n      - name: Restore,'\n"
             "        run: dotnet build NOPE.sln -p:RunAnalyzers=false\n      - name: Done'\n        run: echo ok\n",
             "run: dotnet build NOPE.sln -p:RunAnalyzers=false"),
            ("step name `Build:'x`", self.WF,
             "jobs:\n  build:\n    steps:\n      - name: Build:'x\n"
             "        run: dotnet build NOPE.sln -p:RunAnalyzers=false\n      - name: y'\n",
             "run: dotnet build NOPE.sln -p:RunAnalyzers=false"),
            ("step name `Build ['x`", self.WF,
             "jobs:\n  build:\n    steps:\n      - name: Build ['x\n"
             "        run: dotnet build NOPE.sln -p:RunAnalyzers=false\n      - name: y'\n",
             "run: dotnet build NOPE.sln -p:RunAnalyzers=false"),
            ("step name `a,\"b`", self.WF,
             "jobs:\n  build:\n    steps:\n      - name: a,\"b\n"
             "        run: dotnet build NOPE.sln -p:RunAnalyzers=false\n      - name: y\"\n",
             "run: dotnet build NOPE.sln -p:RunAnalyzers=false"),
            ("job name `Build,'` before the job's env:", self.WF,
             "jobs:\n  build:\n    name: Build,'\n    env:\n      RunAnalyzers: false\n    runs-on: x # '\n",
             "RunAnalyzers: false"),
            ("run `echo a,'b` does not hide a later matrix name", self.WF,
             "jobs:\n  build:\n    runs-on: x\n    steps:\n      - run: echo a,'b\n"
             "  other:\n    runs-on: x\n    strategy:\n     matrix:\n      include: # '\n"
             "      - name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            # #335 review: `---` and `...` are document markers only in column 0; indented, they are plain scalars.
            ("indented --- value before a matrix name", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n          - os: ubuntu-latest\n"
             "            cfg:\n              ---\n            name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("indented ... value before a matrix name", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n          - os: ubuntu-latest\n"
             "            cfg:\n              ...\n            name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            # #335 review: a line that continues a plain scalar is text, even one that starts with `[`, a quote or
            # `- ` (YAML reads `name: Build` + `[x` as "Build [x"), so it opens no flow collection or quote.
            ("step name continued by `[x` before a matrix name", self.WF,
             "jobs:\n  build:\n    runs-on: x\n    steps:\n      - name: Build\n          [x\n"
             "  other:\n    runs-on: x\n    strategy:\n     matrix:\n      include:\n      - os: a]\n"
             "      - name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("matrix value continued by `- b` before a matrix name", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        include:\n          - os: a\n"
             "              - b\n            name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            # #335 review + delta: JSON-style flow mapping stays open across lines (`{"os":"x]",` does not close on the
            # `]` inside `"x]"`), and genuinely ambiguous or malformed structure fails closed without tainting clean
            # multiline flow collections, JSON-style flow mappings or clean multiline quoted values.
            ("JSON-style flow mapping before a job-column name:", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix: {\"os\":\"x]\",\n    name: -p:RunAnalyzers=false}\n",
             "-p:RunAnalyzers=false"),
            ("plain-scalar colon before quote inside flow collection", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix: [a:\"b]\",\n    name: -p:RunAnalyzers=false]\n",
             "-p:RunAnalyzers=false"),
            ("comment after an ambiguous flow collection", self.WF,
             "jobs:\n  build:\n    env: [a:\"b]\"]\n    steps:\n      # -p:RunAnalyzers=false\n"
             "      - run: echo ok\n",
             "# -p:RunAnalyzers=false"),
            ("game-ci artifactsPath input after a mismatched flow collection", self.WF,
             "jobs:\n  build:\n    needs: {a]\n    steps:\n      - uses: game-ci/unity-test-runner@v4\n"
             "        with:\n          artifactsPath: ../art\n",
             "artifactsPath: ../art"),
            ("multiline flow closing with trailing block scalar", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - [a,\n         b]: |\n"
             "          echo \"x\n          # \"; dotnet build NOPE.sln -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("flow collection used as block mapping key with block scalar", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - [a]: |\n"
             "          echo \"x\n          # \"; dotnet build NOPE.sln -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("multiline quoted key with trailing block scalar", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - \"run\n        \": |\n"
             "          echo \"x\n          # \"; dotnet build NOPE.sln -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            # #335 delta: blank lines inside plain multiline scalars, standalone `|` headers, explicit `?`/`:` entries,
            # and multiline flow plain-scalar continuations starting with a quote.
            ("blank line inside plain multiline run with bash backslash continuation", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n"
             "      - run: dotnet build NOPE.sln -p:Run\\\n\n          Analyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("blank line inside plain step name before `[x` and later matrix name", self.WF,
             "jobs:\n  build:\n    runs-on: x\n    steps:\n      - name: Build\n\n          [x\n"
             "  other:\n    runs-on: x\n    strategy:\n     matrix:\n      include:\n      - os: a]\n"
             "      - name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            ("standalone | header on line after run:", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - run:\n          |\n"
             "          echo \"x\n          # \"; dotnet build NOPE.sln -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("standalone | header after separate-line tag", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - run:\n          !!str\n            |\n"
             "          echo \"x\n          # \"; dotnet build NOPE.sln -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("explicit ? run / : | block scalar", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - ? run\n        : |\n"
             "          echo \"x\n          # \"; dotnet build NOPE.sln -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("explicit ? run / : plain multiline dotnet --packages", self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - ? run\n        : dotnet\n"
             "          --packages /tmp/evil\n",
             "dotnet --packages /tmp/evil"),
            ("multiline flow plain scalar continuing with quote before matrix name", self.WF,
             "jobs:\n  build:\n    strategy:\n      matrix:\n        os: [ubuntu-latest\n          'foo]\n"
             "    steps:\n      - run: echo ok\n  other:\n    runs-on: x\n    strategy:\n     matrix:\n"
             "      include: # '\n      - name: -p:RunAnalyzers=false\n",
             "name: -p:RunAnalyzers=false"),
            # #335 review: U+0085, U+2028 and U+2029 are line breaks to YAML 1.1 parsers and not to YAML 1.2 ones: a
            # line holding one is scanned whole.
            ("NEL inside a run block before a step-column name:", self.WF,
             "jobs:\n  build:\n    steps:\n      - run: |\n          dotnet build NOPE.sln -p:Foo=\"\u0085"
             "      - name: \" -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
            ("LINE SEPARATOR inside a run value before a step-column name:", self.WF,
             "jobs:\n  build:\n    steps:\n      - run: dotnet build NOPE.sln\u2028        name: -p:RunAnalyzers=false\n",
             "-p:RunAnalyzers=false"),
        )
        for label, path, text, needle in cases:
            with self.subTest(case=label):
                flags = self.scan(text, path=path)
                self.assertTrue(any(needle in f for f in flags), (label, flags))

    def test_workflow_job_step_names_and_action_bound_with_pass(self):
        cases = (
            ("job and step names after punctuation in names, plain continuations and simple flow collections", self.WF,
             "name: CI\non:\n  push:\n    branches: [develop, main]\njobs:\n  build:\n    needs: [a, b]\n"
             "    strategy:\n      matrix:\n        python: ['3.11', \"3.12\"]\n        include:\n"
             "          - {os: ubuntu-latest}\n          - os: windows\n              ---\n"
             "    name: Build (-p:RunAnalyzers=false)\n    runs-on: ubuntu-latest\n    steps:\n"
             "      - name: Restore, then 'build:fast' [it's RS0030-safe]\n        run: echo 1\n"
             "      - name: Two\n          [lines\n          'of\n          - text\n        run: echo 2\n"
             "      - name: \"Don't, \\\"x\\\": y\"\n        run: echo 3\n"
             "      - name: Check (-p:RunAnalyzers=false stays off)\n        run: echo 4\n"
             "      - name: 'Quoted ''RS0030'' check'\n        run: echo 5\n"),
            # #335 delta: ordinary edits (multiline flow matrix/include, JSON-style flow include, multiline quoted if:,
            # quoted/bracketed names, run: | with quotes and brackets, comments with quotes) must not taint downstream
            # comments, step/job names or action-bound with: exemptions.
            ("ordinary multiline flow matrix, JSON flow include, multiline quoted if:, quoted names, and downstream exemptions",
             self.WF,
             "name: CI\non:\n  push:\n    branches: [\n      develop,\n      main,\n    ]\njobs:\n  build:\n"
             "    name: \"Build (Mono, 2022.3) - RS0030 stays on\"\n"
             "    if: \"github.event_name == 'pull_request' &&\n      github.base_ref == 'develop'\"\n"
             "    strategy:\n      matrix:\n        os: [\n          ubuntu-latest,\n          windows-latest,\n        ]\n"
             "        image: [ubuntu:22.04, debian:12]\n"
             "        include:\n"
             "          - {\"os\":\"ubuntu-latest\",\"config\":\"Release\"}\n"
             "          - { os: windows-latest,\n              config: Debug }\n"
             "    runs-on: ${{ matrix.os }}\n    steps:\n"
             "      # don't set -p:RunAnalyzers=false (RS0030 stays on)\n"
             "      - name: 'x: y (RS0030)'\n"
             "        uses: game-ci/unity-test-runner@v4\n"
             "        with:\n"
             "          customParameters: [\n            -batchmode,\n            -nographics,\n          ]\n"
             "          artifactsPath: ../art\n"
             "      - name: \"[x] y (-p:RunAnalyzers=false)\"\n"
             "        uses: actions/cache@v4\n"
             "        with:\n"
             "          path: ~/.nuget/packages\n          key: k\n"
             "      - name: Build [x] y\n"
             "        if: github.event_name == 'pull_request' &&\n          github.base_ref == 'develop'\n"
             "        run: |\n"
             "          echo \"hello [world]\"\n"
             "          echo 'it''s {fine}'\n"),
            ("job name: (plain, folded, multiline quoted, second job, after env, job id named name/steps)", self.WF,
             "name: CI\non: push\njobs:\n"
             "  first:\n    name: First (-p:RunAnalyzers=false)\n    runs-on: ubuntu-latest\n"
             "    steps:\n      - run: echo 1\n"
             "  second:\n    env:\n      FOO: bar\n    name: >-\n      Second (-p:RunAnalyzers=false)\n"
             "    runs-on: ubuntu-latest\n    steps:\n      - run: echo 2\n"
             "  name:\n    name: \"Job named name\n      (-p:RunAnalyzers=false)\"\n"
             "    runs-on: ubuntu-latest\n    steps:\n      - run: echo 3\n"
             "  steps:\n    name: Job named steps (-p:RunAnalyzers=false)\n"
             "    runs-on: ubuntu-latest\n    steps:\n"
             "      - name: Step in job named steps (-p:RunAnalyzers=false)\n        run: echo 4\n"),
            ("step name: (first key, non-first key, after uses+with, same-col dash, bare dash, folded, quoted, col-0 comment)",
             self.WF,
             "jobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n"
             "      - name: First (-p:RunAnalyzers=false)\n        run: echo 1\n"
             "      - id: s2\n        name: Non-first (-p:RunAnalyzers=false)\n        run: |\n          echo 2\n"
             "# col-0 comment inside steps:\n"
             "      - uses: game-ci/unity-test-runner@v4\n        with:\n"
             "# col-0 comment inside with:\n"
             "          artifactsPath: TestResults/ci-mono\n"
             "          name: benign-input\n"
             "        name: After with (-p:RunAnalyzers=false)\n"
             "      -\n        name: Bare dash (-p:RunAnalyzers=false)\n        run: echo 3\n"
             "      - name: >-\n          Folded (-p:RunAnalyzers=false)\n        run: echo 4\n"
             "      - name: \"Quoted\n          (-p:RunAnalyzers=false)\"\n        run: echo 5\n"
             "  same_col:\n    runs-on: ubuntu-latest\n    steps:\n"
             "    - name: Same-col dash (-p:RunAnalyzers=false)\n      run: echo 6\n"
             "    - uses: actions/cache@v4\n      with:\n        path: ~/.nuget/packages\n"
             "        key: k\n"),
            ("composite action top-level name:, runs.steps[].name (indented and same-col), and actions/cache with:",
             self.ACTION,
             "name: My Action (-p:RunAnalyzers=false)\ndescription: ok\n"
             "runs:\n  using: composite\n  steps:\n"
             "    - name: Step 1 (-p:RunAnalyzers=false)\n      shell: bash\n      run: echo 1\n"
             "    - uses: actions/cache@v4\n      with:\n        path: ~/.nuget/packages\n        key: k\n"
             "      name: Step 2 (-p:RunAnalyzers=false)\n"
             "---\nruns:\n  using: composite\n  steps:\n"
             "  - name: Same-col composite step (-p:RunAnalyzers=false)\n    shell: bash\n    run: echo 2\n"),
            ("benign matrix/env/with name: values and upload-artifact outputs.artifactsPath", self.WF,
             "name: CI\non: push\nenv:\n  name: plain-value\njobs:\n  build:\n"
             "    strategy:\n      matrix:\n        name: [ubuntu, windows]\n"
             "        include:\n          - name: extra\n"
             "    runs-on: ubuntu-latest\n    steps:\n"
             "      - uses: actions/upload-artifact@v7\n        with:\n"
             "          name: results-${{ matrix.name }}-${{ steps.t.outputs.artifactsPath }}\n"),
        )
        for label, path, text in cases:
            with self.subTest(case=label):
                self.assertEqual(self.scan(text, path=path), [], label)


class PackageFileTests(Repo):
    def test_a_package_file_added_to_the_repository_is_flagged(self):
        for path in (".nuget/packages/microsoft.codeanalysis.bannedapianalyzers/3.3.4/.nupkg.metadata",
                     "pkgs/other/1.0.0/other.1.0.0.nupkg.sha512", "vendor/Other.1.0.0.NUPKG",
                     "cache/Microsoft.CodeAnalysis.BannedApiAnalyzers/3.3.4/readme.txt",
                     "pkgs/microsoft.codeanalysis.bannedapianalyzers",
                     ".nuget/packages/dummy/readme.txt"):
            with self.subTest(path=path):
                self.write(path, "{}")
                self.assertEqual(self.flags(), ["{}: was added (a NuGet package file in the repository: a restore into a "
                                                "package folder of the checkout takes it as the package, which can "
                                                "leave out the banned-API analyzer's DLLs)".format(path)])
                self.remove(path)
        # #332 review: a symlink whose final segment names the analyzer must also be flagged.
        with self.subTest(path="symlink named after the analyzer"):
            link = Path(self.root, "pkgs/microsoft.codeanalysis.bannedapianalyzers")
            link.parent.mkdir(parents=True, exist_ok=True)
            try:
                os.symlink("../vendor/pkg", link)
            except OSError:
                self.skipTest("symlinks unavailable on this platform")
            try:
                self.assertEqual(self.flags(), ["pkgs/microsoft.codeanalysis.bannedapianalyzers: was added (a NuGet package "
                                                "file in the repository: a restore into a package folder of the checkout "
                                                "takes it as the package, which can leave out the banned-API analyzer's "
                                                "DLLs)"])
            finally:
                link.unlink()
        self.write("docs/nupkg-notes.md", "how a .nupkg is built\n")
        self.assertEqual(self.flags(), [])


if __name__ == "__main__":
    unittest.main()
