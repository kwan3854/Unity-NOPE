#!/usr/bin/env python3
"""Tests of check_coexistence.py (#109). Run: python3 .github/scripts/test_check_coexistence.py"""
import json
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_coexistence as cc  # noqa: E402

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))

README = """# NOPE

> **R3 in the same file**
> ```csharp
> using Result = NOPE.Runtime.Core.Result.Result;
> using Unit = NOPE.Runtime.Core.Unit;
> ```
"""

GUIDE = """# Getting started

```csharp
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
```
"""

API = """#nullable enable
NOPE.Runtime.Core.Unit
NOPE.Runtime.Core.Result.Result<T, E>
NOPE.Runtime.Core.Result.Result
static NOPE.Runtime.Core.Result.Result.Of<T>(System.Func<T>! func) -> NOPE.Runtime.Core.Result.Result<T, System.Exception!>
NOPE.Runtime.UnityKit.NopeErrorKind
NOPE.Runtime.UnityKit.NopeErrorKind.None = 0 -> NOPE.Runtime.UnityKit.NopeErrorKind
*REMOVED*NOPE.Runtime.Gone.Type
"""

ALL_NAMESPACES = """// using Wrong = System.String; is a comment
using System;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using R3;
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;
"""

WITHOUT_NOPE = """using System;
using R3;
"""

PROPS = """<Project>
  <ItemGroup>
    <PackageVersion Include="UniTask" Version="2.5.10" />
    <PackageVersion Include="R3" Version="1.3.1" />
    <PackageVersion Include="MessagePipe" Version="1.8.2" />
    <PackageVersion Include="MemoryPack" Version="1.22.0" />
  </ItemGroup>
</Project>
"""

MANIFEST = {
    "dependencies": {
        "com.kwanjoong.nope": "file:../../../../../Packages/Unity-NOPE",
        "com.cysharp.unitask": "2.5.11",
        "org.nuget.r3": "1.3.1",
        "com.cysharp.r3": "1.3.1",
        "jp.hadashikick.vcontainer": "1.19.0",
        "com.cysharp.messagepipe": "1.8.2",
        "com.cysharp.messagepipe.vcontainer": "1.8.2",
        "com.cysharp.memorypack": "1.22.0",
    }
}

R3_ASMDEF = {
    "name": "NOPE.R3",
    "versionDefines": [{"name": "com.cysharp.r3", "expression": "1.0.4", "define": "NOPE_R3_INTEGRATION"}],
}

R3_FLOOR_PROPS = """<Project>
  <ItemGroup>
    <PackageVersion Update="R3" Version="1.0.4" />
  </ItemGroup>
</Project>
"""

R3_FLOOR_LOCK = {
    "version": 1,
    "dependencies": {
        ".NETStandard,Version=v2.1": {
            "R3": {"type": "Direct", "requested": "[1.0.4, )", "resolved": "1.0.4", "contentHash": "abc=="}
        }
    },
}

MEMORYPACK_ASMDEF = {
    "name": "NOPE.MemoryPack",
    "versionDefines": [
        {"name": "com.cysharp.memorypack", "expression": "1.21.0", "define": "NOPE_MEMORYPACK_INTEGRATION"}
    ],
}

MEMORYPACK_FLOOR_PROPS = """<Project>
  <ItemGroup>
    <PackageVersion Update="MemoryPack" Version="1.21.0" />
  </ItemGroup>
</Project>
"""

MEMORYPACK_FLOOR_LOCK = {
    "version": 2,
    "dependencies": {
        ".NETStandard,Version=v2.1": {
            "MemoryPack": {"resolved": "1.21.0", "contentHash": "hash-1210"},
        },
        "net8.0": {
            "MemoryPack": {"resolved": "1.21.0", "contentHash": "hash-1210"},
        },
    },
}


class CheckCoexistenceTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.root = self.dir.name
        self.write("README.md", README)
        self.write("Packages/Unity-NOPE/Documentation~/getting-started.md", GUIDE)
        self.write("dotnet/api/core/PublicAPI.Shipped.txt", API)
        self.write(cc.ALL_NAMESPACES, ALL_NAMESPACES)
        self.write(cc.WITHOUT_NOPE, WITHOUT_NOPE)
        self.write(cc.SMOKE + "/KnownCollisions.cs", "using R3;\nusing NOPE.Runtime.Core;\n")
        self.write(cc.PACKAGES_PROPS, PROPS)
        self.write(cc.COEXISTENCE_MANIFEST, json.dumps(MANIFEST))
        self.write(cc.MAIN_MANIFEST, json.dumps({"dependencies": {"com.cysharp.unitask": "2.5.11"}}))
        self.write(cc.R3_ASMDEF, json.dumps(R3_ASMDEF))
        self.write(cc.R3_FLOOR_PROPS, R3_FLOOR_PROPS)
        self.write(cc.R3_FLOOR_LOCK, json.dumps(R3_FLOOR_LOCK))
        self.write(cc.MEMORYPACK_ASMDEF, json.dumps(MEMORYPACK_ASMDEF))
        self.write(cc.MEMORYPACK_FLOOR_PROPS, MEMORYPACK_FLOOR_PROPS)
        self.write(cc.MEMORYPACK_FLOOR_LOCK, json.dumps(MEMORYPACK_FLOOR_LOCK))

    def tearDown(self):
        self.dir.cleanup()

    def write(self, rel, text):
        path = os.path.join(self.root, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as f:
            f.write(text)

    def manifest(self, **changes):
        manifest = json.loads(json.dumps(MANIFEST))
        manifest["dependencies"].update(changes)
        self.write(cc.COEXISTENCE_MANIFEST, json.dumps(manifest))

    def problems(self):
        return cc.check(self.root)[0]

    def assert_one_problem(self, *fragments):
        problems = self.problems()
        self.assertEqual(len(problems), 1, problems)
        for fragment in fragments:
            self.assertIn(fragment, problems[0])

    def test_the_fixture_passes_and_reads_the_aliases_of_a_blockquote_and_a_code_block(self):
        problems, aliases = cc.check(self.root)
        self.assertEqual(problems, [])
        self.assertEqual(aliases, {"Result": "NOPE.Runtime.Core.Result.Result", "Unit": "NOPE.Runtime.Core.Unit"})

    def test_the_repository_passes(self):
        problems, aliases = cc.check(REPO)
        self.assertEqual(problems, [])
        self.assertIn("Result", aliases)
        self.assertIn("Unit", aliases)

    def test_an_alias_the_documentation_does_not_give_fails(self):
        self.write(cc.SMOKE + "/KnownCollisions.cs", "using R3;\nusing Maybe = NOPE.Runtime.Core.Maybe.Maybe<int>;\n")
        self.assert_one_problem("KnownCollisions.cs:2", "`using Maybe = NOPE.Runtime.Core.Maybe.Maybe<int>;`")

    def test_an_alias_with_another_target_fails(self):
        self.write(cc.ALL_NAMESPACES, ALL_NAMESPACES.replace("using Unit = NOPE.Runtime.Core.Unit;", "using Unit = R3.Unit;"))
        problems = self.problems()
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("`using Unit = R3.Unit;` is not one the documentation gives", problems[0])
        self.assertIn("does not declare the documented alias `using Unit = NOPE.Runtime.Core.Unit;`", problems[1])

    def test_a_documented_alias_missing_from_all_namespaces_fails(self):
        self.write(cc.ALL_NAMESPACES, ALL_NAMESPACES.replace("using Result = NOPE.Runtime.Core.Result.Result;\n", ""))
        self.assert_one_problem("AllNamespaces.cs", "`using Result = NOPE.Runtime.Core.Result.Result;`")

    def test_a_commented_out_alias_does_not_count(self):
        self.write(cc.ALL_NAMESPACES, ALL_NAMESPACES.replace("using Unit = NOPE", "// using Unit = NOPE"))
        self.assert_one_problem("does not declare the documented alias `using Unit")

    def test_documents_that_disagree_fail(self):
        self.write("README-KR.md", README.replace("NOPE.Runtime.Core.Unit", "NOPE.Runtime.Unit"))
        self.assert_one_problem("two targets for the alias Unit", "NOPE.Runtime.Unit (README-KR.md:6)", "NOPE.Runtime.Core.Unit (")

    def test_documentation_without_aliases_fails(self):
        self.write("README.md", "# NOPE\n")
        self.write("Packages/Unity-NOPE/Documentation~/getting-started.md", "# Getting started\n")
        problems = self.problems()
        self.assertIn("have moved", problems[0])

    def test_a_missing_nope_namespace_fails(self):
        self.write(cc.ALL_NAMESPACES, ALL_NAMESPACES.replace("using NOPE.Runtime.UnityKit;\n", ""))
        self.assert_one_problem("does not import NOPE's namespace NOPE.Runtime.UnityKit")

    def test_the_namespaces_come_from_type_lines_only(self):
        self.assertEqual(cc.nope_namespaces(self.root), {"NOPE.Runtime.Core", "NOPE.Runtime.Core.Result", "NOPE.Runtime.UnityKit"})

    def test_the_twin_without_nope_imports_no_nope_namespace_and_no_alias(self):
        self.write(cc.WITHOUT_NOPE, WITHOUT_NOPE + "using NOPE.Runtime.Core.Result;\nusing Unit = NOPE.Runtime.Core.Unit;\n")
        problems = self.problems()
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("ForeignCallsWithoutNope.cs:3: imports NOPE's namespace NOPE.Runtime.Core.Result", problems[0])
        self.assertIn("ForeignCallsWithoutNope.cs:4: declares an alias", problems[1])

    def test_r3_in_two_versions_fails(self):
        self.manifest(**{"com.cysharp.r3": "1.3.0"})
        self.assert_one_problem("R3 is 1.3.1 in dotnet/Directory.Packages.props but com.cysharp.r3 is 1.3.0")

    def test_messagepipe_in_two_versions_fails(self):
        self.write(cc.PACKAGES_PROPS, PROPS.replace('"MessagePipe" Version="1.8.2"', '"MessagePipe" Version="1.8.1"'))
        problems = self.problems()
        self.assertEqual(len(problems), 2, problems)
        self.assertTrue(all("MessagePipe is 1.8.1" in problem for problem in problems))

    def test_a_version_range_or_a_git_url_fails(self):
        self.manifest(**{"jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer"})
        self.assert_one_problem("jp.hadashikick.vcontainer", "not an exact version")

    def test_a_missing_library_fails(self):
        manifest = json.loads(json.dumps(MANIFEST))
        del manifest["dependencies"]["com.cysharp.messagepipe.vcontainer"]
        self.write(cc.COEXISTENCE_MANIFEST, json.dumps(manifest))
        self.assert_one_problem("no com.cysharp.messagepipe.vcontainer")

    def test_a_unitask_other_than_the_main_projects_fails(self):
        self.manifest(**{"com.cysharp.unitask": "2.5.10"})
        self.assert_one_problem("com.cysharp.unitask is 2.5.10", "but 2.5.11 in Packages/manifest.json")

    def test_r3_floor_asmdef_mismatch_with_floor_props_fails(self):
        self.write(cc.R3_FLOOR_PROPS, R3_FLOOR_PROPS.replace("1.0.4", "1.1.0"))
        self.assert_one_problem(cc.R3_FLOOR_PROPS, "expected 1.0.4")

    def test_r3_floor_lock_mismatch_fails(self):
        lock = json.loads(json.dumps(R3_FLOOR_LOCK))
        lock["dependencies"][".NETStandard,Version=v2.1"]["R3"]["resolved"] = "1.3.1"
        self.write(cc.R3_FLOOR_LOCK, json.dumps(lock))
        self.assert_one_problem(cc.R3_FLOOR_LOCK, "expected 1.0.4")

    def test_r3_floor_non_exact_expression_fails(self):
        asmdef = json.loads(json.dumps(R3_ASMDEF))
        asmdef["versionDefines"][0]["expression"] = "[1.0.4,2.0.0)"
        self.write(cc.R3_ASMDEF, json.dumps(asmdef))
        self.assert_one_problem(cc.R3_ASMDEF, "not an exact version")

    def test_memorypack_floor_mismatch_fails(self):
        self.write(cc.MEMORYPACK_FLOOR_PROPS, MEMORYPACK_FLOOR_PROPS.replace("1.21.0", "1.22.0"))
        self.assert_one_problem("MemoryPack floor is ['1.22.0']", "expected 1.21.0")

    def test_memorypack_floor_lock_mismatch_fails(self):
        bad_lock = json.loads(json.dumps(MEMORYPACK_FLOOR_LOCK))
        bad_lock["dependencies"]["net8.0"]["MemoryPack"]["resolved"] = "1.22.0"
        self.write(cc.MEMORYPACK_FLOOR_LOCK, json.dumps(bad_lock))
        self.assert_one_problem("resolves MemoryPack as", "expected 1.21.0")

    def test_main_prints_and_returns_one_on_a_problem(self):
        self.manifest(**{"com.cysharp.r3": "1.3.0"})
        with open(os.devnull, "w") as devnull:
            stdout = sys.stdout
            sys.stdout = devnull
            try:
                self.assertEqual(cc.main(["--root", self.root]), 1)
                self.manifest()
                self.assertEqual(cc.main(["--root", self.root]), 0)
            finally:
                sys.stdout = stdout


if __name__ == "__main__":
    unittest.main()
