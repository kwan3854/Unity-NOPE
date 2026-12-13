#!/usr/bin/env python3
"""Tests of prepare_sample_project.py (#216, #108, #295). Run: python3 .github/scripts/test_prepare_sample_project.py"""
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
BASICS_FOLDER = "Assets/Samples/Unity NOPE/1.7.0/Basics"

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
        self.write_json("Packages/manifest.json", {"dependencies": {p.UNITASK: "2.5.11", p.VCONTAINER: "1.19.0"}})
        self.write_json(p.COEXISTENCE_MANIFEST, {"dependencies": {p.MESSAGEPIPE: "1.8.2"}})
        self.write_json(p.PACKAGE + "/package.json", {
            "name": "com.kwanjoong.nope", "version": "1.7.0", "displayName": "Unity NOPE",
            "samples": [{"displayName": "Basics", "path": "Samples~/Basics"},
                        {"displayName": "CSharpFunctionalExtensions interop", "path": p.CFE_SAMPLE}]})
        self.write(p.PACKAGE + "/" + p.CFE_SAMPLE + "/CfeResultInterop.cs", "// result\n")
        self.write(p.PACKAGE + "/" + p.CFE_SAMPLE + "/Nested/CfeTaskInterop.cs", "// task\n")
        self.write(p.PACKAGE + "/" + p.CFE_SAMPLE + "/NOPE.Samples.CSharpFunctionalExtensionsInterop.asmdef", "{}\n")
        self.write(p.PACKAGE + "/Samples~/Basics/Basics.cs", "// basics\n")
        self.write(p.PACKAGE + "/Samples~/README.md", "a file of Samples~, not a sample\n")
        self.write_json(p.PROJECT + "/Packages/manifest.json", {
            "dependencies": {"com.kwanjoong.nope": "file:../../../../Packages/Unity-NOPE",
                             p.UNITASK: "2.5.11", p.VCONTAINER: "1.19.0", p.MESSAGEPIPE: "1.8.2",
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

    def files(self, rel):
        top = self.path(rel)
        return sorted(os.path.relpath(os.path.join(d, f), top).replace(os.sep, "/") for d, _, fs in os.walk(top) for f in fs)

    def samples(self, entries):
        package = json.loads(self.read(p.PACKAGE + "/package.json"))
        package["samples"] = entries
        self.write_json(p.PACKAGE + "/package.json", package)

    def prepare(self, config="unitask", packages="packages"):
        return p.prepare(self.root, p.PROJECT, config, self.path(packages))

    def asmdef(self, rel, *version_defines):
        self.write_json(rel, {"name": os.path.basename(rel)[:-len(".asmdef")], "versionDefines": [
            {"name": name, "expression": expression, "define": "D"} for name, expression in version_defines]})

    def floored_samples(self, vcontainer="1.7.0", messagepipe="1.3.0"):
        """The VContainer and MessagePipe samples, with version defines on their packages, and the project's checks."""
        nope = ("com.kwanjoong.nope", "")
        self.asmdef(p.PACKAGE + "/Samples~/VContainer/NOPE.Samples.VContainer.asmdef", (p.VCONTAINER, vcontainer), nope)
        self.asmdef(p.PACKAGE + "/Samples~/MessagePipe/NOPE.Samples.MessagePipe.asmdef", (p.MESSAGEPIPE, messagepipe), nope)
        self.asmdef(p.PROJECT + "/Assets/SampleChecks/Editor/Checks.asmdef", (p.VCONTAINER, vcontainer),
                    (p.MESSAGEPIPE, messagepipe), (p.UNITASK, ""))
        package = json.loads(self.read(p.PACKAGE + "/package.json"))
        self.samples(package["samples"] + [{"displayName": "VContainer", "path": "Samples~/VContainer"},
                                           {"displayName": "MessagePipe", "path": "Samples~/MessagePipe"}])

    def lock_resolves(self, **versions):
        self.write_json(p.PROJECT + "/Packages/packages-lock.json", {"dependencies": {
            pkg: {"version": version, "depth": 0, "source": "registry"} for pkg, version in (
                (p.UNITASK, versions.get("unitask")), (p.VCONTAINER, versions.get("vcontainer")),
                (p.MESSAGEPIPE, versions.get("messagepipe")), ("com.unity.test-framework", "1.6.0")) if version}})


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

    def test_unitask_copies_the_dll_and_every_sample_and_keeps_the_project(self):
        manifest = self.repo.read(p.PROJECT + "/Packages/manifest.json")
        notes = self.repo.prepare("unitask")
        with open(self.repo.path(p.PROJECT + "/Assets/Plugins/CSharpFunctionalExtensions.dll"), "rb") as f:
            self.assertEqual(f.read(), DLL)
        self.assertEqual(self.repo.files(p.PROJECT + "/" + SAMPLE_FOLDER),
                         ["CfeResultInterop.cs", "NOPE.Samples.CSharpFunctionalExtensionsInterop.asmdef",
                          "Nested/CfeTaskInterop.cs"])
        self.assertEqual(self.repo.files(p.PROJECT + "/Assets/Samples"),
                         ["Unity NOPE/1.7.0/Basics/Basics.cs"] + ["Unity NOPE/1.7.0/CSharpFunctionalExtensions interop/" + f
                                                                  for f in self.repo.files(p.PROJECT + "/" + SAMPLE_FOLDER)])
        self.assertIn("{}/Samples~/Basics -> {}/{}".format(p.PACKAGE, p.PROJECT, BASICS_FOLDER), notes)
        self.assertEqual(self.repo.read(p.PROJECT + "/Packages/manifest.json"), manifest)
        self.assertEqual(self.repo.read(p.PROJECT + "/ProjectSettings/ProjectSettings.asset"), SETTINGS)
        self.assertIn("SHA-256 {} as {} pins".format(hashlib.sha256(DLL).hexdigest(), p.CATALOGUE), "\n".join(notes))

    def test_plain_removes_optional_packages_and_unitask_define(self):
        self.repo.prepare("plain")
        manifest = json.loads(self.repo.read(p.PROJECT + "/Packages/manifest.json"))
        for pkg in p.OPTIONAL_PACKAGES:
            self.assertNotIn(pkg, manifest["dependencies"])
        self.assertIn("com.unity.test-framework", manifest["dependencies"])
        self.assertEqual(self.repo.read(p.PROJECT + "/ProjectSettings/ProjectSettings.asset"),
                         SETTINGS.replace("  scriptingDefineSymbols:\n    Standalone: NOPE_UNITASK\n",
                                          "  scriptingDefineSymbols: {}\n"))
        self.assertTrue(os.path.exists(self.repo.path(p.PROJECT + "/" + SAMPLE_FOLDER + "/CfeResultInterop.cs")))
        self.assertTrue(os.path.exists(self.repo.path(p.PROJECT + "/" + BASICS_FOLDER + "/Basics.cs")))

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

    def test_awaitable_installs_vcontainer_at_its_floor_without_unitask(self):
        self.repo.floored_samples()
        notes = self.repo.prepare("awaitable")
        manifest = json.loads(self.repo.read(p.PROJECT + "/Packages/manifest.json"))["dependencies"]
        self.assertEqual({pkg: manifest.get(pkg) for pkg in p.OPTIONAL_PACKAGES},
                         {p.UNITASK: None, p.VCONTAINER: "1.7.0", p.MESSAGEPIPE: None})
        self.assertIn("com.unity.test-framework", manifest)
        self.assertEqual(self.repo.read(p.PROJECT + "/ProjectSettings/ProjectSettings.asset"),
                         SETTINGS.replace("Standalone: NOPE_UNITASK", "Standalone: NOPE_AWAITABLE"))
        self.assertIn("awaitable: jp.hadashikick.vcontainer 1.7.0, NOPE_AWAITABLE (Standalone)", notes)
        self.assertTrue(os.path.exists(self.repo.path(p.PROJECT + "/Assets/Samples/Unity NOPE/1.7.0/VContainer")))

    def test_floors_installs_messagepipe_at_its_floor_and_vcontainer_below_its_floor(self):
        self.repo.floored_samples()
        notes = self.repo.prepare("floors")
        manifest = json.loads(self.repo.read(p.PROJECT + "/Packages/manifest.json"))["dependencies"]
        self.assertEqual({pkg: manifest.get(pkg) for pkg in p.OPTIONAL_PACKAGES},
                         {p.UNITASK: "2.5.11", p.VCONTAINER: "1.6.0", p.MESSAGEPIPE: "1.3.0"})
        self.assertEqual(self.repo.read(p.PROJECT + "/ProjectSettings/ProjectSettings.asset"), SETTINGS)
        self.assertIn("floors: com.cysharp.unitask 2.5.11, jp.hadashikick.vcontainer 1.6.0, "
                      "com.cysharp.messagepipe 1.3.0, NOPE_UNITASK (Standalone)", notes)

    def test_the_configurations_swap_the_nope_defines_on_standalone_only(self):
        text = SETTINGS.replace("    Standalone: NOPE_UNITASK\n",
                                "    Android: NOPE_AWAITABLE;NOPE_UNITASK\n    Standalone: A;NOPE_UNITASK;B\n")
        self.assertEqual(p.set_defines(text, "awaitable"), SETTINGS.replace(
            "    Standalone: NOPE_UNITASK\n", "    Standalone: A;B;NOPE_AWAITABLE\n"))
        self.assertEqual(p.set_defines(text, "floors"), SETTINGS.replace(
            "    Standalone: NOPE_UNITASK\n", "    Standalone: A;B;NOPE_UNITASK\n"))
        empty = SETTINGS.replace("  scriptingDefineSymbols:\n    Standalone: NOPE_UNITASK\n", "  scriptingDefineSymbols: {}\n")
        self.assertEqual(p.set_defines(empty, "awaitable"), SETTINGS.replace("NOPE_UNITASK", "NOPE_AWAITABLE"))
        self.assertEqual(p.set_defines(SETTINGS, "floors"), SETTINGS)

    def test_a_sample_floor_must_be_a_version(self):
        for expression in ("", "[1.7.0,2.0.0)", "1.7.0-preview"):
            with self.subTest(expression=expression):
                self.repo.floored_samples(vcontainer=expression)
                message = self.problem("unitask")
                self.assertIn("{} in {}/Samples~/VContainer/NOPE.Samples.VContainer.asmdef: a sample's version define on "
                              "jp.hadashikick.vcontainer needs a minimum version".format(json.dumps(expression), p.PACKAGE),
                              message)

    def test_the_samples_must_agree_on_a_floor(self):
        self.repo.floored_samples()
        self.repo.asmdef(p.PACKAGE + "/Samples~/MessagePipe/NOPE.Samples.MessagePipe.asmdef",
                         (p.MESSAGEPIPE, "1.3.0"), (p.VCONTAINER, "1.6.3"))
        self.assertIn("the samples disagree on the minimum jp.hadashikick.vcontainer: 1.6.3 in", self.problem("plain"))

    def test_the_checks_must_name_the_samples_floor(self):
        self.repo.floored_samples()
        self.repo.asmdef(p.PROJECT + "/Assets/SampleChecks/Editor/Checks.asmdef", (p.VCONTAINER, "1.7.0"), (p.MESSAGEPIPE, ""))
        self.assertIn('{}/Assets/SampleChecks/Editor/Checks.asmdef sets its define from com.cysharp.messagepipe "", the '
                      'samples from "1.3.0"'.format(p.PROJECT), self.problem("plain"))

    def test_a_configuration_by_floor_needs_a_floor_and_below_means_below(self):
        self.assertIn("--config awaitable sets jp.hadashikick.vcontainer by its floor, but no sample has a version define",
                      self.problem("awaitable"))
        self.repo.floored_samples(vcontainer="1.6.0")
        self.assertIn("--config floors installs jp.hadashikick.vcontainer 1.6.0 to be below the samples' floor, which is 1.6.0",
                      self.problem("floors"))
        self.assertFalse(os.path.exists(self.repo.path(p.PROJECT + "/Assets/Samples")))
        self.assertEqual(p.config_versions("floors", {p.UNITASK: "2.5.11"}, {p.VCONTAINER: "1.10.0", p.MESSAGEPIPE: "1.3"}),
                         {p.UNITASK: "2.5.11", p.VCONTAINER: "1.6.0", p.MESSAGEPIPE: "1.3"})

    def test_resolved_compares_the_lock_with_the_manifest(self):
        self.repo.floored_samples()
        committed = self.repo.read(p.PROJECT + "/Packages/manifest.json")
        self.repo.prepare("floors")
        self.repo.lock_resolves(unitask="2.5.11", vcontainer="1.6.0", messagepipe="1.3.0")
        self.assertEqual(p.check_resolved(self.repo.root, p.PROJECT), [
            "com.cysharp.unitask: 2.5.11", "jp.hadashikick.vcontainer: 1.6.0", "com.cysharp.messagepipe: 1.3.0"])
        for lock, message in (
                (dict(unitask="2.5.11", vcontainer="1.19.0", messagepipe="1.3.0"),
                 "jp.hadashikick.vcontainer 1.6.0 in the manifest, 1.19.0 in packages-lock.json"),
                (dict(unitask="2.5.11", vcontainer="1.6.0"), "com.cysharp.messagepipe 1.3.0 in the manifest, None in")):
            with self.subTest(lock=lock):
                self.repo.lock_resolves(**lock)
                with self.assertRaises(p.Problem) as caught:
                    p.check_resolved(self.repo.root, p.PROJECT)
                self.assertIn(message, str(caught.exception))
        self.repo.write(p.PROJECT + "/Packages/manifest.json", committed)  # a fresh checkout, as each CI job has
        self.repo.prepare("awaitable")
        self.repo.lock_resolves(vcontainer="1.7.0")
        self.assertEqual(p.check_resolved(self.repo.root, p.PROJECT)[0], "com.cysharp.unitask: not installed")
        self.repo.lock_resolves(vcontainer="1.7.0", unitask="2.5.11")
        with self.assertRaises(p.Problem) as caught:
            p.check_resolved(self.repo.root, p.PROJECT)
        self.assertIn("com.cysharp.unitask None in the manifest, 2.5.11 in packages-lock.json", str(caught.exception))

    def test_a_second_run_replaces_the_copies(self):
        self.repo.prepare("unitask")
        stale = [p.PROJECT + "/" + SAMPLE_FOLDER + "/Removed.cs", p.PROJECT + "/Assets/Samples/Unity NOPE/1.6.0/Basics/Old.cs"]
        for rel in stale:
            self.repo.write(rel, "// gone from the package\n")
        self.repo.prepare("unitask")
        for rel in stale:
            self.assertFalse(os.path.exists(self.repo.path(rel)), rel)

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

    def test_optional_packages_must_match_the_reference_manifests(self):
        self.repo.write_json("Packages/manifest.json", {"dependencies": {p.UNITASK: "2.5.10", p.VCONTAINER: "1.19.0"}})
        self.assertIn("com.cysharp.unitask 2.5.11, Packages/manifest.json has 2.5.10", self.problem("plain"))
        self.repo.write_json("Packages/manifest.json", {"dependencies": {p.UNITASK: "2.5.11", p.VCONTAINER: "1.18.0"}})
        self.assertIn("jp.hadashikick.vcontainer 1.19.0, Packages/manifest.json has 1.18.0", self.problem("plain"))
        self.repo.write_json("Packages/manifest.json", {"dependencies": {p.UNITASK: "2.5.11", p.VCONTAINER: "1.19.0"}})
        self.repo.write_json(p.COEXISTENCE_MANIFEST, {"dependencies": {p.MESSAGEPIPE: "1.8.1"}})
        self.assertIn("com.cysharp.messagepipe 1.8.2, {} has 1.8.1".format(p.COEXISTENCE_MANIFEST), self.problem("plain"))

    def test_every_folder_of_samples_needs_one_entry_and_every_entry_a_folder(self):
        basics = {"displayName": "Basics", "path": "Samples~/Basics"}
        cfe = {"displayName": "CSharpFunctionalExtensions interop", "path": p.CFE_SAMPLE}
        for entries, message in (
                (None, "lists no samples"),
                ([], "lists no samples"),
                ([cfe], "lists no sample for Samples~/Basics (a folder of Samples~"),
                ([basics, cfe, {"displayName": "Gone", "path": "Samples~/Gone"}], 'the sample path "Samples~/Gone" is not'),
                ([basics, cfe, {"displayName": "Readme", "path": "Samples~/README.md"}], '"Samples~/README.md" is not'),
                ([basics, cfe, {"displayName": "Runtime", "path": "Runtime"}], 'the sample path "Runtime" is not'),
                ([basics, cfe, {"displayName": "Nested", "path": p.CFE_SAMPLE + "/Nested"}], "is not a folder of"),
                ([basics, {"path": p.CFE_SAMPLE}], "make no folder"),
                ([basics, dict(cfe, displayName="../x")], "make no folder"),
                ([basics, cfe, dict(basics, displayName="Again")], "two samples share a path or a displayName"),
                ([dict(basics, displayName="Same"), dict(cfe, displayName="Same")], "two samples share"),
                (["Samples~/Basics", cfe], "the sample path null is not")):
            with self.subTest(entries=entries):
                self.repo.samples(entries)
                self.assertIn(message, self.problem())
        self.assertFalse(os.path.exists(self.repo.path(p.PROJECT + "/Assets/Samples")))

    def test_the_project_needs_the_cfe_sample(self):
        os.rename(self.repo.path(p.PACKAGE + "/" + p.CFE_SAMPLE), self.repo.path(p.PACKAGE + "/Samples~/Other"))
        self.repo.samples([{"displayName": "Basics", "path": "Samples~/Basics"},
                           {"displayName": "Other", "path": "Samples~/Other"}])
        self.assertIn("lists no sample " + p.CFE_SAMPLE + ", the one this project needs", self.problem())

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

    def test_main_checks_the_resolved_packages(self):
        self.repo.lock_resolves(unitask="2.5.11", vcontainer="1.19.0", messagepipe="1.8.2")
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(p.main(["--root", self.repo.root, "--resolved"]), 0, out.getvalue())
        self.assertIn("packages resolved as configured", out.getvalue())
        self.repo.lock_resolves(unitask="2.5.11", vcontainer="1.19.0")
        with mock.patch.dict(os.environ, {"GITHUB_ACTIONS": "true"}), contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(p.main(["--root", self.repo.root, "--resolved"]), 1)
        self.assertTrue(out.getvalue().startswith("::error title=Sample project::Unity did not resolve"), out.getvalue())
        with contextlib.redirect_stderr(io.StringIO()) as err, self.assertRaises(SystemExit):
            p.main(["--root", self.repo.root, "--config", "plain"])
        self.assertIn("--config and --packages are required", err.getvalue())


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
        main_deps = p.read_json(REPO, p.MAIN_MANIFEST)["dependencies"]
        coexistence_deps = p.read_json(REPO, p.COEXISTENCE_MANIFEST)["dependencies"]
        self.assertEqual(manifest[p.UNITASK], main_deps[p.UNITASK])
        self.assertEqual(manifest[p.VCONTAINER], main_deps[p.VCONTAINER])
        self.assertEqual(manifest[p.MESSAGEPIPE], coexistence_deps[p.MESSAGEPIPE])
        self.assertEqual(manifest["com.kwanjoong.nope"], "file:../../../../Packages/Unity-NOPE")
        self.assertTrue(os.path.isfile(os.path.normpath(os.path.join(
            REPO, p.PROJECT, "Packages", manifest["com.kwanjoong.nope"][len("file:"):], "package.json"))))

    def test_every_configuration_resolves_from_the_committed_files(self):
        floors = p.sample_floors(REPO, p.PROJECT)
        self.assertEqual(sorted(floors), sorted(p.FLOORED_PACKAGES), "every floored package has a floor in the samples")
        with open(os.path.join(REPO, p.PROJECT, "ProjectSettings", "ProjectSettings.asset"), encoding="utf-8") as f:
            settings = f.read()
        committed = p.read_json(REPO, p.PROJECT + "/Packages/manifest.json")["dependencies"]
        for config, (packages, defines) in p.CONFIGS.items():
            with self.subTest(config=config):
                self.assertEqual(sorted(p.config_versions(config, committed, floors)), sorted(packages))
                self.assertEqual(p.scripting_defines(p.set_defines(settings, config))[1].get("Standalone", []), list(defines))

    def test_every_sample_of_the_package_is_imported(self):
        project = os.path.join(REPO, p.PROJECT)
        destinations = p.sample_destinations(REPO, project)
        self.assertEqual(sorted(path for path, _ in destinations),
                         ["Samples~/AsyncUniTask", "Samples~/Basics", p.CFE_SAMPLE,
                          "Samples~/MessagePipe", "Samples~/VContainer"])
        for _, destination in destinations:
            self.assertEqual(os.path.dirname(os.path.dirname(destination)), os.path.join(project, "Assets", "Samples", "Unity NOPE"))


if __name__ == "__main__":
    unittest.main()
