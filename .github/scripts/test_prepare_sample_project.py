#!/usr/bin/env python3
"""Tests of prepare_sample_project.py (#216). Run: python3 .github/scripts/test_prepare_sample_project.py"""
import contextlib
import hashlib
import io
import json
import os
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import prepare_sample_project as p  # noqa: E402

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
DLL = b"MZ the netstandard2.0 asset"
HASH = "eMZp8tc88O96eEFutiIskF3LE8lFY3fjbNRGfNa1ca0CD9sB8A00r5ltyYDih/7UFdJdVbhVq7tGeHI8xj6DlQ=="
SAMPLE_FOLDER = "Assets/Samples/Unity NOPE/1.7.0/CSharpFunctionalExtensions interop"

SETTINGS = """PlayerSettings:
  webWasm2023: 0
  scriptingDefineSymbols:
    Standalone: NOPE_UNITASK
  additionalCompilerArguments: {}
  platformArchitecture: {}
"""


class Repo:
    """A repository with the files the script reads, and a NuGet packages folder as a locked restore leaves it."""

    def __init__(self, root):
        self.root = root
        self.write("dotnet/migration/Directory.Packages.props",
                   "<Project>\n  <PropertyGroup>\n    <CfeVersion>3.7.0</CfeVersion>\n  </PropertyGroup>\n</Project>\n")
        for project in ("Sample", "Sample.Plain"):
            self.lock(project, "3.7.0", HASH)
        self.catalogue("3.7.0", hashlib.sha256(DLL).hexdigest(), HASH)
        self.write_json("Packages/manifest.json", {"dependencies": {p.UNITASK: "2.5.11"}})
        self.write_json(p.PACKAGE + "/package.json", {
            "name": "com.kwanjoong.nope", "version": "1.7.0", "displayName": "Unity NOPE",
            "samples": [{"displayName": "CSharpFunctionalExtensions interop", "path": p.SAMPLE_PATH}]})
        self.write(p.PACKAGE + "/" + p.SAMPLE_PATH + "/CfeResultInterop.cs", "// result\n")
        self.write(p.PACKAGE + "/" + p.SAMPLE_PATH + "/Nested/CfeTaskInterop.cs", "// task\n")
        self.write(p.PACKAGE + "/" + p.SAMPLE_PATH + "/NOPE.Samples.CSharpFunctionalExtensionsInterop.asmdef", "{}\n")
        self.write_json(p.PROJECT + "/Packages/manifest.json", {
            "dependencies": {"com.kwanjoong.nope": "file:../../../../Packages/Unity-NOPE", p.UNITASK: "2.5.11",
                             "com.unity.test-framework": "1.6.0"}})
        self.write(p.PROJECT + "/ProjectSettings/ProjectSettings.asset", SETTINGS)
        self.restored("packages", "3.7.0", HASH, DLL)

    def path(self, rel):
        return os.path.join(self.root, rel)

    def write(self, rel, text, binary=False):
        os.makedirs(os.path.dirname(self.path(rel)), exist_ok=True)
        with open(self.path(rel), "wb" if binary else "w", **({} if binary else {"encoding": "utf-8"})) as f:
            f.write(text)

    def write_json(self, rel, data):
        self.write(rel, json.dumps(data, indent=2) + "\n")

    def read(self, rel):
        with open(self.path(rel), encoding="utf-8") as f:
            return f.read()

    def lock(self, project, version, digest):
        self.write_json("dotnet/migration/{}/packages.lock.json".format(project), {"version": 1, "dependencies": {
            ".NETStandard,Version=v2.1": {
                p.CFE: {"type": "Direct", "requested": "[3.7.0, )", "resolved": version, "contentHash": digest},
                "NOPE.Runtime": {"type": "Project"}}}})

    def restored(self, packages, version, digest, dll, asset=p.CFE_ASSET):
        folder = "{}/csharpfunctionalextensions/{}/".format(packages, version)
        self.write_json(folder + ".nupkg.metadata", {"version": 2, "contentHash": digest, "source": "https://api.nuget.org/v3/index.json"})
        self.write(folder + asset, dll, binary=True)
        self.write(folder + "lib/net8.0/CSharpFunctionalExtensions.dll", b"another asset", binary=True)

    def catalogue(self, version, sha256, digest):
        self.write_json(p.CATALOGUE, {"cfe": {"package": p.CFE, "version": version, "content_hash": digest,
                                              "dll_sha256": {"net8.0": "0" * 64, "netstandard2.0": sha256}}})

    def prepare(self, config="unitask", packages="packages"):
        return p.prepare(self.root, p.PROJECT, config, self.path(packages))


class PrepareTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.repo = Repo(self.tmp.name)

    def tearDown(self):
        self.tmp.cleanup()

    def problem(self, config="unitask", packages="packages"):
        with self.assertRaises(p.Problem) as caught:
            self.repo.prepare(config, packages)
        return str(caught.exception)

    def test_unitask_copies_the_dll_and_the_sample_and_keeps_the_project(self):
        manifest = self.repo.read(p.PROJECT + "/Packages/manifest.json")
        notes = self.repo.prepare("unitask")
        with open(self.repo.path(p.PROJECT + "/Assets/Plugins/CSharpFunctionalExtensions.dll"), "rb") as f:
            self.assertEqual(f.read(), DLL)
        sample = self.repo.path(p.PROJECT + "/" + SAMPLE_FOLDER)
        self.assertEqual(sorted(os.path.relpath(os.path.join(d, f), sample).replace(os.sep, "/")
                                for d, _, files in os.walk(sample) for f in files),
                         ["CfeResultInterop.cs", "NOPE.Samples.CSharpFunctionalExtensionsInterop.asmdef",
                          "Nested/CfeTaskInterop.cs"])
        self.assertEqual(self.repo.read(p.PROJECT + "/Packages/manifest.json"), manifest)
        self.assertEqual(self.repo.read(p.PROJECT + "/ProjectSettings/ProjectSettings.asset"), SETTINGS)
        self.assertIn("SHA-256 {} as {} pins".format(hashlib.sha256(DLL).hexdigest(), p.CATALOGUE), "\n".join(notes))

    def test_plain_removes_unitask_and_its_define(self):
        self.repo.prepare("plain")
        manifest = json.loads(self.repo.read(p.PROJECT + "/Packages/manifest.json"))
        self.assertNotIn(p.UNITASK, manifest["dependencies"])
        self.assertIn("com.unity.test-framework", manifest["dependencies"])
        self.assertEqual(self.repo.read(p.PROJECT + "/ProjectSettings/ProjectSettings.asset"),
                         SETTINGS.replace("  scriptingDefineSymbols:\n    Standalone: NOPE_UNITASK\n",
                                          "  scriptingDefineSymbols: {}\n"))
        self.assertTrue(os.path.exists(self.repo.path(p.PROJECT + "/" + SAMPLE_FOLDER + "/CfeResultInterop.cs")))

    def test_plain_keeps_the_other_defines(self):
        text = SETTINGS.replace("    Standalone: NOPE_UNITASK\n",
                                "    Android: NOPE_UNITASK\n    Standalone: A;NOPE_UNITASK;B\n    iPhone: C\n")
        self.assertEqual(p.set_defines(text, "plain"), SETTINGS.replace(
            "    Standalone: NOPE_UNITASK\n", "    Standalone: A;B\n    iPhone: C\n"))
        self.assertEqual(p.set_defines(text, "unitask"), text)

    def test_unitask_needs_the_define_on_standalone(self):
        for text in (SETTINGS.replace("Standalone: NOPE_UNITASK", "Standalone: NOPE_AWAITABLE"),
                     SETTINGS.replace("Standalone: NOPE_UNITASK", "Android: NOPE_UNITASK"),
                     SETTINGS.replace("  scriptingDefineSymbols:\n    Standalone: NOPE_UNITASK\n",
                                      "  scriptingDefineSymbols: {}\n")):
            with self.subTest(text=text):
                self.repo.write(p.PROJECT + "/ProjectSettings/ProjectSettings.asset", text)
                self.assertIn("lack NOPE_UNITASK", self.problem("unitask"))
        self.repo.write(p.PROJECT + "/ProjectSettings/ProjectSettings.asset", "PlayerSettings:\n  other: 1\n")
        self.assertIn("no scriptingDefineSymbols block", self.problem("plain"))

    def test_a_second_run_replaces_the_copy(self):
        self.repo.prepare("unitask")
        stale = self.repo.path(p.PROJECT + "/" + SAMPLE_FOLDER + "/Removed.cs")
        with open(stale, "w", encoding="utf-8") as f:
            f.write("// gone from the package\n")
        self.repo.prepare("unitask")
        self.assertFalse(os.path.exists(stale))

    def test_the_restored_package_must_have_the_content_hash_of_the_lock_files(self):
        self.repo.restored("other", "3.7.0", "another", b"MZ tampered")
        self.assertIn("in {} has the content hash another, not {} as the lock files".format(self.repo.path("other"), HASH),
                      self.problem(packages="other"))
        self.assertFalse(os.path.exists(self.repo.path(p.PROJECT + "/Assets/Plugins")))

    def test_a_package_that_is_not_restored_fails(self):
        self.assertIn("CSharpFunctionalExtensions 3.7.0 is not restored in", self.problem(packages="nothing"))
        self.repo.restored("other", "3.7.0", HASH, DLL, asset="lib/netstandard2.1/CSharpFunctionalExtensions.dll")
        self.assertIn("is not restored in", self.problem(packages="other"))
        self.repo.restored("v36", "3.6.0", HASH, DLL)
        self.assertIn("is not restored in", self.problem(packages="v36"))

    def test_the_catalogue_at_the_same_version_must_agree(self):
        self.repo.catalogue("3.7.0", "f" * 64, HASH)
        self.assertIn("but {} pins {}".format(p.CATALOGUE, "f" * 64), self.problem())
        self.repo.catalogue("3.7.0", hashlib.sha256(DLL).hexdigest(), "another")
        self.assertIn("pins the content hash another", self.problem())

    def test_a_catalogue_at_another_version_is_reported_not_compared(self):
        self.repo.catalogue("3.6.0", "f" * 64, "another")
        notes = self.repo.prepare("unitask")
        self.assertIn("{} pins {} 3.6.0, not 3.7.0: no SHA-256 to compare".format(p.CATALOGUE, p.CFE), "\n".join(notes))

    def test_the_pins_of_dotnet_migration_must_agree(self):
        self.repo.lock("Sample.Plain", "3.7.0", "another")
        self.assertIn("the lock files of dotnet/migration disagree", self.problem())
        self.repo.lock("Sample", "3.6.0", "another")
        self.repo.lock("Sample.Plain", "3.6.0", "another")
        self.assertIn("pins CSharpFunctionalExtensions 3.7.0, but the lock files resolve 3.6.0", self.problem())
        self.repo.write("dotnet/migration/Directory.Packages.props", "<Project />\n")
        self.assertIn("no <CfeVersion>", self.problem())

    def test_unitask_must_be_the_version_of_the_main_project(self):
        self.repo.write_json("Packages/manifest.json", {"dependencies": {p.UNITASK: "2.5.10"}})
        self.assertIn("com.cysharp.unitask 2.5.11, the main project (Packages/manifest.json) 2.5.10", self.problem("plain"))

    def test_the_package_needs_one_samples_entry_for_the_folder(self):
        self.repo.write_json(p.PACKAGE + "/package.json", {"version": "1.7.0", "displayName": "Unity NOPE"})
        self.assertIn("one samples entry with the path " + p.SAMPLE_PATH, self.problem())

    def test_main_prints_the_problem(self):
        args = ["--root", self.repo.root, "--config", "plain", "--packages", self.repo.path("nothing")]
        for actions, prefix in (("", "error: "), ("true", "::error title=Sample project::")):
            with mock.patch.dict(os.environ, {"GITHUB_ACTIONS": actions}), \
                    contextlib.redirect_stdout(io.StringIO()) as out:
                self.assertEqual(p.main(args), 1)
            self.assertTrue(out.getvalue().startswith(prefix + "CSharpFunctionalExtensions 3.7.0 is not restored in"),
                            out.getvalue())
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(p.main(args[:-1] + [self.repo.path("packages")]), 0, out.getvalue())
        self.assertIn("sample project (plain): ready", out.getvalue())


class RepositoryTests(unittest.TestCase):
    """The committed files: the checks that need no package download."""

    def test_the_pins_agree_with_the_catalogue(self):
        version, digest = p.pinned_cfe(REPO)
        cfe = p.read_json(REPO, p.CATALOGUE)["cfe"]
        self.assertEqual((cfe["version"], cfe["content_hash"]), (version, digest),
                         "the job compares the DLL with the catalogue only when both pin one package")
        self.assertRegex(cfe["dll_sha256"]["netstandard2.0"], r"^[0-9a-f]{64}$")

    def test_the_committed_project_is_the_unitask_configuration(self):
        with open(os.path.join(REPO, p.PROJECT, "ProjectSettings", "ProjectSettings.asset"), encoding="utf-8") as f:
            settings = f.read()
        self.assertEqual(p.scripting_defines(settings)[1], {"Standalone": [p.DEFINE]})
        self.assertEqual(p.scripting_defines(p.set_defines(settings, "plain"))[1], {})
        manifest = p.read_json(REPO, p.PROJECT + "/Packages/manifest.json")["dependencies"]
        self.assertEqual(manifest[p.UNITASK], p.read_json(REPO, p.MAIN_MANIFEST)["dependencies"][p.UNITASK])
        self.assertEqual(manifest["com.kwanjoong.nope"], "file:../../../../Packages/Unity-NOPE")
        self.assertTrue(os.path.isfile(os.path.normpath(os.path.join(
            REPO, p.PROJECT, "Packages", manifest["com.kwanjoong.nope"][len("file:"):], "package.json"))))
        self.assertTrue(p.sample_destination(REPO, os.path.join(REPO, p.PROJECT)).startswith(
            os.path.join(REPO, p.PROJECT, "Assets", "Samples", "Unity NOPE")))


if __name__ == "__main__":
    unittest.main()
