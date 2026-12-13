#!/usr/bin/env python3
"""Unit tests for release.py. Run: python3 .github/scripts/test_release.py"""
import argparse
import contextlib
import io
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import release as r  # noqa: E402
import datetime  # noqa: E402

# Pin "today" so dated fixtures (2026-12-24 and so on) are never "in the future".
r.today = lambda: datetime.date(2026, 12, 24)
# prepare asks players.py release-check (GitHub API) whether the player benchmarks allow a release. These tests never
# call the API: the check passes here, and PlayerBenchmarkTests below test it with the subprocess mocked.
REAL_PLAYER_BENCHMARKS = r.player_benchmarks
r.player_benchmarks = lambda against="HEAD", repo=None: None

CHANGELOG_TMPL = """# Changelog

## [Unreleased]
{unreleased}
## [1.4.1] - 2025-08-06
### Fixed
- Combine fix.

## [1.4.0] - 2025-06-24
### Added
- Or / OrElse.

[Unreleased]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.1...HEAD
[1.4.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.0...v1.4.1
[1.4.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.5...v1.4.0
"""
META = "fileFormatVersion: 2\nguid: {}\nDefaultImporter:\n"


def sh(*args, cwd):
    subprocess.run(args, cwd=cwd, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)


class TempRepo:
    """A throwaway git repo shaped like this one (Packages/Unity-NOPE/...)."""

    def __init__(self, unreleased=""):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        sh("git", "init", "-q", "-b", "develop", cwd=self.root)
        sh("git", "config", "user.email", "ci@example.invalid", cwd=self.root)
        sh("git", "config", "user.name", "ci", cwd=self.root)
        self.write("Packages/Unity-NOPE/package.json",
                   json.dumps({"name": "com.kwanjoong.nope", "version": "1.4.1", "unity": "2022.3"}, indent=2) + "\n")
        self.write("Packages/Unity-NOPE/package.json.meta", META.format("a" * 32))
        self.write("Packages/Unity-NOPE/CHANGELOG.md", CHANGELOG_TMPL.format(unreleased=unreleased))
        self.write("Packages/Unity-NOPE/CHANGELOG.md.meta", META.format("b" * 32))
        self.write("Packages/Unity-NOPE/Runtime.meta", META.format("c" * 32))
        self.write("Packages/Unity-NOPE/Runtime/A.cs", "class A {}\n")
        self.write("Packages/Unity-NOPE/Runtime/A.cs.meta", META.format("d" * 32))
        self.commit("base")
        for t in ("v1.4.0", "v1.4.1"):
            sh("git", "tag", t, cwd=self.root)
        # As in a CI checkout: origin/main is the last release, and develop contains it.
        sh("git", "update-ref", "refs/remotes/origin/main", "HEAD", cwd=self.root)

    def write(self, rel, text):
        p = self.root / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(text, encoding="utf-8")

    def commit(self, msg):
        sh("git", "add", "-A", cwd=self.root)
        sh("git", "commit", "-q", "-m", msg, cwd=self.root)

    def __enter__(self):
        self.old = os.getcwd()
        os.chdir(self.root)
        return self

    def __exit__(self, *exc):
        os.chdir(self.old)
        self.tmp.cleanup()


def quiet(fn, *a):
    buf = io.StringIO()
    with contextlib.redirect_stdout(buf):
        code = fn(*a)
    return code, buf.getvalue()


class SemverTests(unittest.TestCase):
    def test_parse_and_order(self):
        versions = ["1.0.0", "2.0.0-preview.2", "1.10.0", "2.0.0-preview.10", "2.0.0", "1.2.3"]
        self.assertEqual(sorted(versions, key=r.semver_key),
                         ["1.0.0", "1.2.3", "1.10.0", "2.0.0-preview.2", "2.0.0-preview.10", "2.0.0"])

    def test_rejects_invalid(self):
        for bad in ["1.0", "v1.0.0", "01.0.0", "1.0.0-beta", "1.0.0-preview", "1.0.0+build"]:
            with self.assertRaises(r.GateError, msg=bad):
                r.parse_semver(bad)

    def test_bump_kind(self):
        self.assertEqual(r.bump_kind("1.4.1", "1.4.2"), "patch")
        self.assertEqual(r.bump_kind("1.4.1", "1.5.0"), "minor")
        self.assertEqual(r.bump_kind("1.4.1", "2.0.0-preview.1"), "major")
        self.assertEqual(r.bump_kind("2.0.0-preview.1", "2.0.0"), "prerelease")


class VersionPolicyTests(unittest.TestCase):
    tags = ["1.4.0", "1.4.1"]

    def check(self, version, kinds):
        problems, _ = r.validate_new_version(version, self.tags, set(kinds), current="1.4.1")
        return problems

    def test_patch_for_fixes(self):
        self.assertEqual(self.check("1.4.2", {"fixed"}), [])

    def test_patch_rejected_for_additions(self):
        self.assertTrue(self.check("1.4.2", {"added", "fixed"}))
        self.assertEqual(self.check("1.5.0", {"added", "fixed"}), [])

    def test_major_requires_breaking(self):
        self.assertTrue(self.check("2.0.0", {"added"}))
        self.assertEqual(self.check("2.0.0", {"breaking"}), [])
        self.assertTrue(self.check("1.5.0", {"breaking"}))
        self.assertTrue(self.check("1.5.0", {"removed"}))

    def test_major_preview(self):
        self.assertEqual(self.check("2.0.0-preview.1", {"breaking"}), [])
        self.assertTrue(self.check("2.1.0-preview.1", {"breaking"}))

    def test_no_skipping_and_monotonic(self):
        self.assertTrue(self.check("1.6.0", {"added"}))
        self.assertTrue(self.check("1.4.1", {"fixed"}))
        self.assertTrue(self.check("1.4.0", {"fixed"}))

    def test_nothing_to_release(self):
        self.assertTrue(self.check("1.4.2", set()))

    def test_unknown_section(self):
        with self.assertRaises(r.GateError):
            self.check("1.4.2", {"misc"})

    def test_previews_only_for_majors_and_start_at_1(self):
        self.assertTrue(self.check("1.5.0-preview.1", {"added"}))
        self.assertTrue(self.check("2.0.0-preview.0", {"breaking"}))
        self.assertTrue(self.check("2.0.0-preview.2", {"breaking"}))

    def test_preview_series_continues_or_graduates(self):
        tags = self.tags + ["2.0.0-preview.1"]
        ok = lambda v: r.validate_new_version(v, tags, {"fixed"})[0]
        self.assertEqual(ok("2.0.0-preview.2"), [])
        self.assertEqual(ok("2.0.0"), [])
        for bad in ["2.0.0-preview.99", "2.5.0", "2.0.1", "99.0.0", "3.0.0-preview.1"]:
            self.assertTrue(ok(bad), bad)


class ChangelogTests(unittest.TestCase):
    def test_sections_ignore_link_definitions(self):
        text = CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- x\n")
        self.assertEqual([s[0] for s in r.changelog_sections(text)], ["Unreleased", "1.4.1", "1.4.0"])
        self.assertNotIn("[Unreleased]:", r.section_body(text, "1.4.0"))
        self.assertEqual(r.entry_kinds(r.section_body(text, "Unreleased")), {"fixed"})

    def test_update_changelog(self):
        text = CHANGELOG_TMPL.format(unreleased="\n### Added\n- New API.\n")
        out = r.update_changelog(text, "1.5.0", "2026-12-24", "1.4.1")
        self.assertIn("## [Unreleased]\n\n## [1.5.0] - 2026-12-24\n### Added\n- New API.", out)
        self.assertFalse(r.has_entries(r.section_body(out, "Unreleased")))
        self.assertIn("[Unreleased]: https://github.com/kwan3854/Unity-NOPE/compare/v1.5.0...HEAD\n"
                      "[1.5.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.1...v1.5.0\n", out)
        self.assertIn("- Combine fix.", r.section_body(out, "1.4.1"))

    def test_update_package_json_keeps_formatting(self):
        src = '{\n  "name": "com.kwanjoong.nope",\n  "version": "1.4.1",\n  "unity": "2022.3"\n}'
        self.assertEqual(r.update_package_json(src, "1.5.0"), src.replace("1.4.1", "1.5.0"))

    def test_update_package_json_refuses_nested_version_first(self):
        src = '{\n  "name": "x",\n  "samples": {"version": "0.1.0"},\n  "version": "1.4.1"\n}'
        with self.assertRaises(r.GateError):
            r.update_package_json(src, "1.5.0")

    def test_bullets_without_heading(self):
        body = "\n- Orphan.\n### Fixed\n- Fine.\n"
        self.assertEqual(r.bullets_without_heading(body), ["- Orphan."])
        self.assertTrue(r.section_problems(body, "Unreleased"))
        self.assertEqual(r.section_problems("\n### Fixed\n- Fine.\n", "Unreleased"), [])


class RepoTests(unittest.TestCase):
    def test_feature_pr_runtime_change_needs_changelog(self):
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
            repo.commit("change runtime")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("does not add an entry", out)
            code, _ = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop",
                                     "--no-remote", "--skip-changelog"])
            self.assertEqual(code, 0)
            repo.write("Packages/Unity-NOPE/CHANGELOG.md",
                       CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- A no longer breaks.\n"))
            repo.commit("changelog")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop", "--no-remote"])
            self.assertEqual(code, 0, out)

    def test_feature_pr_must_not_bump_version(self):
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write("Packages/Unity-NOPE/package.json",
                       json.dumps({"name": "com.kwanjoong.nope", "version": "1.4.2", "unity": "2022.3"}))
            repo.commit("bump")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop", "--no-remote"])
            self.assertEqual(code, 1)
            self.assertIn("must not change package.json version", out)

    def test_prepare_then_release_pr_gate(self):
        with TempRepo(unreleased="\n### Added\n- New API.\n") as repo:
            sh("git", "branch", "main", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "1.4.2", "--no-remote"])
            self.assertEqual(code, 1, out)  # additions need a minor
            code, out = quiet(r.main, ["prepare", "--version", "1.5.0", "--date", "2026-12-24",
                                       "--write", "--no-remote"])
            self.assertEqual(code, 0, out)
            sh("git", "switch", "-q", "-c", "release/v1.5.0", cwd=repo.root)
            repo.commit("Release 1.5.0")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "main", "--target", "main",
                                       "--head-branch", "release/v1.5.0", "--no-remote"])
            self.assertEqual(code, 0, out)
            code, out = quiet(r.main, ["notes", "--version", "1.5.0"])
            self.assertIn("- New API.", out)
            self.assertIn("compare/v1.4.1...v1.5.0", out)
            code, out = quiet(r.main, ["publish-plan", "--no-remote"])
            self.assertIn("release=True", out)
            sh("git", "tag", "v1.5.0", cwd=repo.root)
            code, out = quiet(r.main, ["publish-plan", "--no-remote"])
            self.assertIn("release=False", out)
            code, out = quiet(r.main, ["pr-check", "--base-ref", "main", "--target", "main",
                                       "--head-branch", "release/v1.5.0", "--no-remote"])
            self.assertEqual(code, 1)
            self.assertIn("already exists", out)

    def test_prepare_auto_resolves_from_changelog(self):
        with TempRepo(unreleased="\n### Fixed\n- Bug.\n") as repo:
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote"])
            self.assertEqual(code, 0, out)
            self.assertIn("Resolved 'auto' to 1.4.2", out)
            code, out = quiet(r.main, ["prepare", "--version", "major", "--no-remote"])
            self.assertEqual(code, 1, out)  # no Breaking entry

    def test_backmerge_from_main_may_carry_released_version(self):
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "main", cwd=repo.root)
            repo.write("Packages/Unity-NOPE/package.json",
                       json.dumps({"name": "com.kwanjoong.nope", "version": "1.4.2", "unity": "2022.3"}))
            repo.commit("Release 1.4.2")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop",
                                       "--head-branch", "main", "--no-remote"])
            self.assertEqual(code, 1)  # not tagged yet
            sh("git", "tag", "v1.4.2", cwd=repo.root)
            code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop",
                                       "--head-branch", "main", "--no-remote"])
            self.assertEqual(code, 0, out)

    def test_release_pr_from_wrong_branch(self):
        with TempRepo() as repo:
            code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "main",
                                       "--head-branch", "develop", "--no-remote"])
            self.assertEqual(code, 1)
            self.assertIn("release/v<version>", out)

    def test_feature_pr_rejects_bullets_without_heading(self):
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
            repo.write("Packages/Unity-NOPE/CHANGELOG.md", CHANGELOG_TMPL.format(unreleased="\n- No heading.\n"))
            repo.commit("change")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("not under a '### <Heading>'", out)
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote"])
            self.assertEqual(code, 1, out)

    def test_fork_branch_named_main_is_a_feature_pr(self):
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "main", cwd=repo.root)  # the fork's own main branch
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
            repo.commit("change runtime")
            args = ["pr-check", "--base-ref", "develop", "--target", "develop", "--head-branch", "main", "--no-remote"]
            # Same version as develop: nothing to back-merge, so feature rules apply even in this repository
            # (#117 review nit 1); a real back-merge carries a higher version (test_backmerge_from_main_...).
            for extra in ([], ["--from-fork"]):
                code, out = quiet(r.main, args + extra)
                self.assertEqual(code, 1, out)
                self.assertIn("does not add an entry", out)

    def test_release_pr_from_fork_rejected(self):
        with TempRepo(unreleased="\n### Fixed\n- Bug.\n") as repo:
            sh("git", "branch", "main", cwd=repo.root)
            quiet(r.main, ["prepare", "--version", "1.4.2", "--date", "2026-12-24", "--write", "--no-remote"])
            sh("git", "switch", "-q", "-c", "release/v1.4.2", cwd=repo.root)
            repo.commit("Release 1.4.2")
            args = ["pr-check", "--base-ref", "main", "--target", "main", "--head-branch", "release/v1.4.2",
                    "--no-remote"]
            self.assertEqual(quiet(r.main, args)[0], 0)
            code, out = quiet(r.main, args + ["--from-fork"])
            self.assertEqual(code, 1)
            self.assertIn("not from a fork", out)

    def test_hand_made_release_pr_gets_the_same_version_rules(self):
        with TempRepo() as repo:
            sh("git", "branch", "main", cwd=repo.root)
            sh("git", "switch", "-q", "-c", "release/v9.0.0", cwd=repo.root)
            repo.write("Packages/Unity-NOPE/package.json",
                       json.dumps({"name": "com.kwanjoong.nope", "version": "9.0.0", "unity": "2022.3"}))
            log = CHANGELOG_TMPL.format(unreleased="").replace(
                "## [1.4.1]", "## [9.0.0] - 2026-12-24\n### Fixed\n- Bug.\n\n## [1.4.1]")
            repo.write("Packages/Unity-NOPE/CHANGELOG.md", log)
            repo.commit("Release 9.0.0")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "main", "--target", "main",
                                       "--head-branch", "release/v9.0.0", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("skips versions", out)
            self.assertIn("requires a 'Breaking' or 'Removed' entry", out)

    def test_package_check_meta_rules(self):
        with TempRepo() as repo:
            code, out = quiet(r.main, ["package-check", "--skip-npm", "--base-ref", "HEAD"])
            self.assertEqual(code, 0, out)
            repo.write("Packages/Unity-NOPE/Runtime/B.cs", "class B {}\n")          # missing .meta
            repo.write("Packages/Unity-NOPE/Runtime/Gone.cs.meta", META.format("e" * 32))  # orphan
            repo.write("Packages/Unity-NOPE/Docs~/notes.md", "ignored by Unity\n")  # needs no .meta
            repo.write("Packages/Unity-NOPE/Runtime/bin/x.dll", "")                 # artifact (and no .meta)
            repo.commit("bad")
            code, out = quiet(r.main, ["package-check", "--skip-npm"])
            self.assertEqual(code, 1)
            self.assertIn("missing .meta for 'Packages/Unity-NOPE/Runtime/B.cs'", out)
            self.assertIn("orphan .meta 'Packages/Unity-NOPE/Runtime/Gone.cs.meta'", out)
            self.assertIn("build/tool output folder", out)
            self.assertNotIn("Docs~", out)

    def test_package_check_binaries(self):
        analyzer_meta = (Path(__file__).resolve().parents[2] / "Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll.meta").read_text(encoding="utf-8")
        with TempRepo() as repo:
            # The one binary the package may hold, at its path, passes.
            repo.write("Packages/Unity-NOPE/Runtime/Analyzers.meta", "fileFormatVersion: 2\nguid: {}\nfolderAsset: yes\n".format("1" * 32))
            repo.write("Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll", "MZ stand-in")
            repo.write("Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll.meta", analyzer_meta)
            repo.commit("the analyzer")
            code, out = quiet(r.main, ["package-check", "--skip-npm"])
            self.assertEqual(code, 0, out)
            # A second DLL with the analyzer label: the seeded case of the review.
            repo.write("Packages/Unity-NOPE/Runtime/Analyzers/Extra.dll", "MZ anything")
            repo.write("Packages/Unity-NOPE/Runtime/Analyzers/Extra.dll.meta", analyzer_meta.replace("41877ffb3aa24571912840f0133f1ded", "2" * 32))
            repo.write("Packages/Unity-NOPE/Runtime/Data.bytes", "MZ under another name")
            repo.write("Packages/Unity-NOPE/Runtime/Data.bytes.meta", META.format("3" * 32))
            repo.commit("a second binary")
            code, out = quiet(r.main, ["package-check", "--skip-npm"])
            self.assertEqual(code, 1, out)
            self.assertIn("Runtime/Analyzers/Extra.dll is a binary (the extension .dll)", out)
            self.assertIn("Extra.dll.meta carries the label RoslynAnalyzer", out)
            self.assertIn("Extra.dll.meta is a PluginImporter .meta", out)
            self.assertIn("Runtime/Data.bytes is a binary (its first bytes", out)
            self.assertNotIn("NOPE.Analyzers.dll is a binary", out)

    def test_package_check_unity_version_change(self):
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/package.json",
                       json.dumps({"name": "com.kwanjoong.nope", "version": "1.4.1", "unity": "2023.1"}))
            repo.commit("raise min unity")
            code, out = quiet(r.main, ["package-check", "--skip-npm", "--base-ref", "HEAD~1"])
            self.assertEqual(code, 1)
            self.assertIn("minimum Unity version changed", out)
            code, _ = quiet(r.main, ["package-check", "--skip-npm", "--base-ref", "HEAD~1", "--allow-unity-change"])
            self.assertEqual(code, 0)
            # A major release ships the (already approved) change without the label: release PR / prepare.
            repo.write("Packages/Unity-NOPE/package.json",
                       json.dumps({"name": "com.kwanjoong.nope", "version": "2.0.0", "unity": "2023.1"}))
            repo.commit("Release 2.0.0")
            code, out = quiet(r.main, ["package-check", "--skip-npm", "--base-ref", "HEAD~2"])
            self.assertEqual(code, 0, out)
            self.assertIn("shipped in major release 2.0.0", out)

    def test_package_check_reports_broken_package_json(self):
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/package.json", "{ not json")
            code, out = quiet(r.main, ["package-check", "--skip-npm"])
            self.assertEqual(code, 1)
            self.assertIn("::error title=Package content::cannot read Packages/Unity-NOPE/package.json", out)


class ZeroDependencyTests(unittest.TestCase):
    """#83: no dependency in package.json, no foreign reference in the package's assemblies, no linker root."""

    PACKAGE = {"name": "com.kwanjoong.nope", "version": "1.4.1", "unity": "2022.3"}
    RUNTIME_ASMDEF = {"name": "NOPE.Runtime", "references": ["UniTask"], "precompiledReferences": [],
                      "overrideReferences": False, "autoReferenced": True}
    # A folder of Samples~ needs its entry in package.json (#108, SamplesTests).
    INTEROP = [{"displayName": "Interop", "description": "conversions", "path": "Samples~/Interop"}]

    def package(self, repo, **fields):
        repo.write("Packages/Unity-NOPE/package.json", json.dumps(dict(self.PACKAGE, **fields), indent=2) + "\n")

    def asmdef(self, repo, rel, data, guid):
        repo.write("Packages/Unity-NOPE/" + rel, json.dumps(data, indent=4) + "\n")
        repo.write("Packages/Unity-NOPE/" + rel + ".meta", META.format(guid))

    def check(self, base_ref=None):
        return quiet(r.main, ["package-check", "--skip-npm"] + (["--base-ref", base_ref] if base_ref else []))

    def test_any_dependency_fails_with_or_without_a_base(self):
        with TempRepo() as repo:
            self.package(repo, dependencies={})
            repo.commit("an empty dependencies object")
            code, out = self.check("HEAD~1")
            self.assertEqual(code, 0, out)
            self.package(repo, dependencies={"com.unity.collections": "2.1.4"})
            repo.commit("a dependency")
            for base in (None, "HEAD~1", "HEAD"):
                code, out = self.check(base)
                self.assertEqual(code, 1, out)
                self.assertIn('package.json lists dependencies {"com.unity.collections": "2.1.4"}', out)
                self.assertIn("::error title=Package content::", out)
            self.package(repo, dependencies=["com.unity.collections"])
            repo.commit("not an object")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            self.assertIn("package.json 'dependencies' must be an object", out)

    def test_the_package_assemblies_reference_only_unitask_and_each_other(self):
        with TempRepo() as repo:
            self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", self.RUNTIME_ASMDEF, "1" * 32)
            # Another assembly of the package may reference NOPE.Runtime, by name or by GUID.
            repo.write("Packages/Unity-NOPE/Editor.meta", META.format("2" * 32))
            self.asmdef(repo, "Editor/NOPE.Editor.asmdef", {"name": "NOPE.Editor", "references": [
                "NOPE.Runtime", "GUID:" + "1" * 32, "UniTask"], "includePlatforms": ["Editor"]}, "3" * 32)
            # A sample is the game's code once imported; Unity compiles nothing under Samples~ before that (#217).
            self.package(repo, samples=self.INTEROP)
            repo.write("Packages/Unity-NOPE/Samples~/Interop/Interop.asmdef", json.dumps({
                "name": "Interop", "references": ["NOPE.Runtime"], "overrideReferences": True,
                "precompiledReferences": ["CSharpFunctionalExtensions.dll"]}))
            repo.commit("the package's assemblies")
            code, out = self.check()
            self.assertEqual(code, 0, out)

            self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", dict(self.RUNTIME_ASMDEF, references=[
                "UniTask", "Unity.Collections", "GUID:" + "9" * 32]), "1" * 32)
            repo.commit("a foreign assembly")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            self.assertIn('Runtime/NOPE.Runtime.asmdef\' references ["Unity.Collections", "GUID:{}"]'.format("9" * 32), out)

            self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", dict(self.RUNTIME_ASMDEF, precompiledReferences=[
                "Newtonsoft.Json.dll"]), "1" * 32)
            repo.commit("a DLL")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            self.assertIn('Runtime/NOPE.Runtime.asmdef\' has precompiledReferences ["Newtonsoft.Json.dll"]', out)

            repo.write("Packages/Unity-NOPE/Runtime/NOPE.Runtime.asmdef", "{ not json")
            repo.commit("unreadable")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            self.assertIn("cannot read 'Packages/Unity-NOPE/Runtime/NOPE.Runtime.asmdef'", out)

    def test_unitask_by_guid_any_case_of_extension_and_assembly_definition_references(self):
        with TempRepo() as repo:
            self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", dict(self.RUNTIME_ASMDEF, references=[
                "GUID:" + r.UNITASK_ASMDEF_GUID]), "1" * 32)
            # An assembly definition reference adds its folder's sources to one of the package's assemblies.
            repo.write("Packages/Unity-NOPE/Runtime/Extra.meta", META.format("4" * 32))
            repo.write("Packages/Unity-NOPE/Runtime/Extra/Extra.asmref", json.dumps({"reference": "NOPE.Runtime"}))
            repo.write("Packages/Unity-NOPE/Runtime/Extra/Extra.asmref.meta", META.format("5" * 32))
            repo.write("Packages/Unity-NOPE/Runtime/Extra2.meta", META.format("6" * 32))
            repo.write("Packages/Unity-NOPE/Runtime/Extra2/Extra2.asmref", json.dumps({"reference": "GUID:" + "1" * 32}))
            repo.write("Packages/Unity-NOPE/Runtime/Extra2/Extra2.asmref.meta", META.format("7" * 32))
            # Under Samples~ it is the game's own once imported, as an asmdef there is.
            self.package(repo, samples=self.INTEROP)
            repo.write("Packages/Unity-NOPE/Samples~/Interop/Interop.asmref", json.dumps({"reference": "Game"}))
            repo.commit("UniTask by GUID, and references to the package's own assembly")
            code, out = self.check()
            self.assertEqual(code, 0, out)

            # Unity reads extensions in any case, and so does the check.
            repo.write("Packages/Unity-NOPE/Editor.meta", META.format("2" * 32))
            self.asmdef(repo, "Editor/NOPE.Editor.ASMDEF", {"name": "NOPE.Editor", "references": [
                "Unity.Collections"]}, "3" * 32)
            repo.write("Packages/Unity-NOPE/Runtime/Extra/Extra.asmref", json.dumps({"reference": "Unity.Collections"}))
            repo.write("Packages/Unity-NOPE/Runtime/Extra2/Extra2.asmref", json.dumps({"reference": "GUID:" + "9" * 32}))
            # Not into UniTask either, by name or GUID (#222 review round 2): NOPE's sources would compile into it.
            for name, ref in (("Extra5", "UniTask"), ("Extra6", "GUID:" + r.UNITASK_ASMDEF_GUID)):
                repo.write("Packages/Unity-NOPE/Runtime/{}.meta".format(name), META.format(name.encode().hex().ljust(32, "0")))
                repo.write("Packages/Unity-NOPE/Runtime/{0}/{0}.asmref".format(name), json.dumps({"reference": ref}))
                repo.write("Packages/Unity-NOPE/Runtime/{0}/{0}.asmref.meta".format(name),
                           META.format(name.encode().hex().ljust(32, "1")))
            repo.write("Packages/Unity-NOPE/Runtime/Extra3.meta", META.format("8" * 32))
            repo.write("Packages/Unity-NOPE/Runtime/Extra3/Extra3.AsmRef", json.dumps({"references": "NOPE.Runtime"}))
            repo.write("Packages/Unity-NOPE/Runtime/Extra3/Extra3.AsmRef.meta", META.format("a" * 31 + "b"))
            repo.write("Packages/Unity-NOPE/Runtime/Extra4.meta", META.format("c" * 32))
            repo.write("Packages/Unity-NOPE/Runtime/Extra4/Extra4.asmref", "{ not json")
            repo.write("Packages/Unity-NOPE/Runtime/Extra4/Extra4.asmref.meta", META.format("d" * 32))
            repo.commit("foreign references, in any case of extension")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            self.assertIn('Editor/NOPE.Editor.ASMDEF\' references ["Unity.Collections"]', out)
            self.assertIn('Runtime/Extra/Extra.asmref\' adds its folder to "Unity.Collections"', out)
            self.assertIn('Runtime/Extra2/Extra2.asmref\' adds its folder to "GUID:{}"'.format("9" * 32), out)
            self.assertIn("Runtime/Extra3/Extra3.AsmRef' adds its folder to null", out)
            self.assertIn('Runtime/Extra5/Extra5.asmref\' adds its folder to "UniTask"', out)
            self.assertIn('Runtime/Extra6/Extra6.asmref\' adds its folder to "GUID:{}"'.format(r.UNITASK_ASMDEF_GUID), out)
            self.assertIn("cannot read 'Packages/Unity-NOPE/Runtime/Extra4/Extra4.asmref'", out)
            self.assertNotIn("Samples~", out)

    def test_the_package_assemblies_are_known_and_the_editor_one_stays_in_the_editor(self):
        # #104: NOPE.Editor (the setup warning) never reaches a player, so the code-size gate need not measure it.
        editor = {"name": "NOPE.Editor", "references": [], "includePlatforms": ["Editor"], "excludePlatforms": []}
        with TempRepo() as repo:
            self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", self.RUNTIME_ASMDEF, "1" * 32)
            repo.write("Packages/Unity-NOPE/Editor.meta", META.format("2" * 32))
            self.asmdef(repo, "Editor/NOPE.Editor.asmdef", editor, "3" * 32)
            repo.commit("the two assemblies")
            code, out = self.check()
            self.assertEqual(code, 0, out)

            for platforms, said in (({"includePlatforms": []}, 'includePlatforms [] and excludePlatforms []'),
                                    ({"includePlatforms": ["Editor", "LinuxStandalone64"]},
                                     'includePlatforms ["Editor", "LinuxStandalone64"]'),
                                    ({"excludePlatforms": ["Android"]}, 'excludePlatforms ["Android"]'),
                                    ({"includePlatforms": None}, "includePlatforms null")):
                with self.subTest(platforms=platforms):
                    self.asmdef(repo, "Editor/NOPE.Editor.asmdef", dict(editor, **platforms), "3" * 32)
                    repo.commit("NOPE.Editor on more than the Editor")
                    code, out = self.check()
                    self.assertEqual(code, 1, out)
                    self.assertIn("Editor/NOPE.Editor.asmdef' must compile for the Editor only", out)
                    self.assertIn(said, out)
            self.asmdef(repo, "Editor/NOPE.Editor.asmdef", editor, "3" * 32)

            for ref in ("NOPE.Editor", "GUID:" + "3" * 32):
                with self.subTest(ref=ref):
                    self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", dict(self.RUNTIME_ASMDEF, references=["UniTask", ref]),
                                "1" * 32)
                    repo.commit("the runtime references the Editor assembly")
                    code, out = self.check()
                    self.assertEqual(code, 1, out)
                    self.assertIn("Runtime/NOPE.Runtime.asmdef' references the Editor-only [{}]: a player assembly "
                                  "cannot".format(json.dumps(ref)), out)
            self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", self.RUNTIME_ASMDEF, "1" * 32)

            repo.write("Packages/Unity-NOPE/Integrations.meta", META.format("4" * 32))
            self.asmdef(repo, "Integrations/NOPE.Extra.asmdef", {"name": "NOPE.Extra", "references": ["NOPE.Runtime"]},
                        "5" * 32)
            repo.commit("an assembly the gate does not know")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            self.assertIn("Integrations/NOPE.Extra.asmdef' defines the assembly \"NOPE.Extra\", which is not one of the "
                          "package's assemblies (NOPE.Editor, NOPE.MemoryPack, NOPE.R3, NOPE.Runtime): add it to "
                          "PACKAGE_ASSEMBLIES", out)

    def test_references_and_precompiled_references_that_are_not_lists(self):
        with TempRepo() as repo:
            for precompiled in ("", None, {}, 0, "Newtonsoft.Json.dll"):
                self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", dict(self.RUNTIME_ASMDEF,
                                                                      precompiledReferences=precompiled), "1" * 32)
                repo.commit("precompiledReferences {!r}".format(precompiled))
                code, out = self.check()
                self.assertEqual(code, 1, out)
                self.assertIn("Runtime/NOPE.Runtime.asmdef' has precompiledReferences {}".format(
                    json.dumps(precompiled)), out)
            for refs in ("UniTask", None, {"UniTask": True}, 0):
                self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", dict(self.RUNTIME_ASMDEF, references=refs), "1" * 32)
                repo.commit("references {!r}".format(refs))
                code, out = self.check()
                self.assertEqual(code, 1, out)
                self.assertIn("Runtime/NOPE.Runtime.asmdef' has references {}, not a list".format(json.dumps(refs)), out)

    def test_no_compiler_response_file_and_no_symbolic_link(self):
        with TempRepo() as repo:
            for rel in ("Runtime/csc.rsp", "Editor/mcs.rsp", "Samples~/Interop/CSC.RSP", "Tests/Runtime/Mcs.Rsp"):
                repo.write("Packages/Unity-NOPE/" + rel, "-define:NOPE_SECRET\n")
            Path(repo.root, "Packages/Unity-NOPE/Runtime/Linked.cs").symlink_to("../../../outside.cs")
            Path(repo.root, "Packages/Unity-NOPE/Samples~").joinpath("Linked").symlink_to("../Runtime")
            repo.write("outside.cs", "[UnityEngine.Scripting.Preserve] class Outside {}\n")
            repo.commit("response files and links")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            for rel in ("Runtime/csc.rsp", "Editor/mcs.rsp", "Samples~/Interop/CSC.RSP", "Tests/Runtime/Mcs.Rsp"):
                self.assertIn("'Packages/Unity-NOPE/{}' must not be in the package (compiler response file".format(
                    rel), out)
            for rel in ("Runtime/Linked.cs", "Samples~/Linked"):
                self.assertIn("'Packages/Unity-NOPE/{}' is a symbolic link".format(rel), out)
            self.assertEqual(out.count("is a symbolic link"), 2, out)

    def test_a_linked_meta_file_is_reported_as_a_link_and_never_read(self):
        # #224 (Neon delta review of #222): check_meta_files read every .meta before the links were filtered, so a
        # tracked broken link named *.meta stopped package-check with FileNotFoundError instead of this annotation.
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/Runtime/B.cs", "class B {}\n")
            Path(repo.root, "Packages/Unity-NOPE/Runtime/B.cs.meta").symlink_to("../../../nowhere.meta")
            # A link to a readable .meta outside the package is not read either: its GUID (the same as A.cs.meta's)
            # would otherwise be reported as a duplicate.
            repo.write("outside.meta", META.format("d" * 32))
            repo.write("Packages/Unity-NOPE/Runtime/C.cs", "class C {}\n")
            Path(repo.root, "Packages/Unity-NOPE/Runtime/C.cs.meta").symlink_to("../../../outside.meta")
            repo.commit("links named *.meta")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            for rel in ("Runtime/B.cs.meta", "Runtime/C.cs.meta"):
                self.assertIn("'Packages/Unity-NOPE/{}' is a symbolic link".format(rel), out)
            self.assertEqual(out.count("::error"), 2, out)
            self.assertNotIn("duplicate guid", out)
            self.assertNotIn("missing .meta", out)

    def test_a_linked_asmdef_meta_is_never_read(self):
        # #249 (the review of #233): check_assembly_definitions read an assembly definition's .meta whenever it
        # existed, so a link to a folder stopped package-check with IsADirectoryError, and a link to a .meta outside
        # the package made that file's GUID one of the package's own assemblies.
        with TempRepo() as repo:
            self.asmdef(repo, "Runtime/NOPE.Runtime.asmdef", self.RUNTIME_ASMDEF, "1" * 32)
            repo.write("outside.meta", META.format("7" * 32))
            Path(repo.root, "Packages/Unity-NOPE/Runtime/NOPE.Runtime.asmdef.meta").unlink()
            Path(repo.root, "Packages/Unity-NOPE/Runtime/NOPE.Runtime.asmdef.meta").symlink_to("../../../outside.meta")
            Path(repo.root, "outside-folder").mkdir()
            repo.write("outside-folder/keep", "")
            repo.write("Packages/Unity-NOPE/Runtime/Extra/Extra.asmdef", json.dumps({"name": "NOPE.Extra"}))
            repo.write("Packages/Unity-NOPE/Runtime/Extra.meta", META.format("8" * 32))
            Path(repo.root, "Packages/Unity-NOPE/Runtime/Extra/Extra.asmdef.meta").symlink_to("../../../../outside-folder")
            repo.write("Packages/Unity-NOPE/Editor.meta", META.format("2" * 32))
            self.asmdef(repo, "Editor/NOPE.Editor.asmdef", {"name": "NOPE.Editor", "references": [
                "NOPE.Runtime", "GUID:" + "7" * 32], "includePlatforms": ["Editor"]}, "3" * 32)
            repo.commit("assembly definitions whose .meta is a link")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            for rel in ("Runtime/NOPE.Runtime.asmdef.meta", "Runtime/Extra/Extra.asmdef.meta"):
                self.assertIn("'Packages/Unity-NOPE/{}' is a symbolic link".format(rel), out)
            # The GUID behind the link is not the package's: a reference to it is a foreign one.
            self.assertIn('Editor/NOPE.Editor.asmdef\' references ["GUID:{}"]'.format("7" * 32), out)
            # NOPE.Extra is no assembly of PACKAGE_ASSEMBLIES (#104): reported as such, its link read no more than
            # NOPE.Runtime's.
            self.assertIn("'Packages/Unity-NOPE/Runtime/Extra/Extra.asmdef' defines the assembly \"NOPE.Extra\", which "
                          "is not one of the package's assemblies", out)
            self.assertEqual(out.count("::error"), 4, out)

    def test_an_uncommitted_link_in_place_of_a_tracked_file_is_reported(self):
        # The os.path.islink fallback of symbolic_links (#224, mutant N31 of the review of #222): git's index still
        # records a regular file, but the working tree that the checks read holds a link.
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/Runtime/B.cs", "class B {}\n")
            repo.write("Packages/Unity-NOPE/Runtime/B.cs.meta", META.format("e" * 32))
            repo.commit("a regular file")
            code, out = self.check()
            self.assertEqual(code, 0, out)
            repo.write("outside.cs", "[UnityEngine.Scripting.Preserve] class Outside {}\n")
            Path(repo.root, "Packages/Unity-NOPE/Runtime/B.cs").unlink()
            Path(repo.root, "Packages/Unity-NOPE/Runtime/B.cs").symlink_to("../../../outside.cs")
            # The .meta too, with a link that points nowhere: reported, not read.
            Path(repo.root, "Packages/Unity-NOPE/Runtime/B.cs.meta").unlink()
            Path(repo.root, "Packages/Unity-NOPE/Runtime/B.cs.meta").symlink_to("../../../nowhere.meta")
            self.assertIn("100644 ", r.git("ls-files", "-s", "--", "Packages/Unity-NOPE/Runtime/B.cs"))
            code, out = self.check()
            self.assertEqual(code, 1, out)
            for rel in ("Runtime/B.cs", "Runtime/B.cs.meta"):
                self.assertIn("'Packages/Unity-NOPE/{}' is a symbolic link".format(rel), out)
            # The checks that read files skip the link: what it points at is not the package's.
            self.assertNotIn("names Preserve", out)
            self.assertEqual(out.count("::error"), 2, out)

    def test_no_linker_file_and_no_linker_attribute(self):
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/Runtime/A.cs",
                       "// [Preserve] in a comment, and RequiredMember in a string, are no attributes\n"
                       "class A { string s = \"[Preserve]\"; void Preserved() {} }\n")
            repo.commit("words, not attributes")
            code, out = self.check()
            self.assertEqual(code, 0, out)
            seeded = {
                "B": "using UnityEngine.Scripting;\n[Preserve] class B {}\n",
                "C": "[UnityEngine.Scripting.PreserveAttribute] class C {}\n",
                "D": "[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]\nclass D {}\n",
                "E": "class E { [System.Diagnostics.CodeAnalysis.DynamicDependency(\"M\", typeof(E))] void F() {} }\n",
                "G": "[UnityEngine.Scripting.RequireDerived, UnityEngine.Scripting.RequireImplementors] interface G {}\n",
                "H": "class H { [UnityEngine.Scripting.RequiredMember] int x; }\n",
                "I": "[UnityEngine.Scripting.RequireAttributeUsages] class I : System.Attribute {}\n",
                "J": "class J { string s = $\"{nameof(Preserve)}\"; }\n",
                "K": "[UnityEngine.Scripting.RequiredInterface(typeof(System.IDisposable))] class K {}\n",
                "L": "class L { void M([System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembersAttribute(0)] "
                     "System.Type t) {} }\n",
                "N": "class N { [UnityEngine.RuntimeInitializeOnLoadMethod] static void Init() {} }\n",
                "O": "class O : UnityEditor.Build.IUnityLinkerProcessor { }\n",
            }
            for name, text in seeded.items():
                repo.write("Packages/Unity-NOPE/Runtime/{}.cs".format(name), text)
                repo.write("Packages/Unity-NOPE/Runtime/{}.cs.meta".format(name), META.format("{:032x}".format(ord(name))))
            repo.write("Packages/Unity-NOPE/Runtime/link.xml", "<linker />\n")
            repo.write("Packages/Unity-NOPE/Runtime/link.xml.meta", META.format("0" * 31 + "1"))
            repo.commit("linker roots")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            for name, attribute in (("B", "Preserve"), ("C", "PreserveAttribute"), ("D", "AlwaysLinkAssembly"),
                                    ("E", "DynamicDependency"), ("G", "RequireDerived"), ("G", "RequireImplementors"),
                                    ("H", "RequiredMember"), ("I", "RequireAttributeUsages"), ("J", "Preserve"),
                                    ("K", "RequiredInterface"), ("L", "DynamicallyAccessedMembersAttribute"),
                                    ("N", "RuntimeInitializeOnLoadMethod"), ("O", "IUnityLinkerProcessor")):
                self.assertIn("Runtime/{}.cs' line ".format(name), out)
                self.assertIn("names {}: NOPE needs no linker root".format(attribute), out)
            self.assertIn("'Packages/Unity-NOPE/Runtime/link.xml' must not be in the package (linker file", out)
            self.assertNotIn("Runtime/A.cs' line", out)

    def test_samples_and_any_case_of_extension_are_read_for_linker_roots(self):
        # An imported sample is the game's own code: a root there keeps NOPE's code in the game's player all the same.
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/Samples~/Interop/Interop.cs", "[UnityEngine.Scripting.Preserve] class S {}\n")
            repo.write("Packages/Unity-NOPE/Runtime/Upper.CS", "[UnityEngine.Scripting.Preserve] class U {}\n")
            repo.write("Packages/Unity-NOPE/Runtime/Upper.CS.meta", META.format("e" * 32))
            repo.write("Packages/Unity-NOPE/Documentation~/LINK.XML", "<linker />\n")
            repo.commit("roots in a sample, an upper-case source and an upper-case link.xml")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            self.assertIn("'Packages/Unity-NOPE/Samples~/Interop/Interop.cs' line 1 names Preserve", out)
            self.assertIn("'Packages/Unity-NOPE/Runtime/Upper.CS' line 1 names Preserve", out)
            self.assertIn("'Packages/Unity-NOPE/Documentation~/LINK.XML' must not be in the package (linker file", out)

    def test_a_source_the_lexer_cannot_read_is_reported(self):
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { string s = \"unterminated; }\n")
            repo.write("Packages/Unity-NOPE/Runtime/B.cs", "[Pre\u200cserve] class B {}\n")
            repo.write("Packages/Unity-NOPE/Runtime/B.cs.meta", META.format("b" * 32))
            repo.commit("unreadable")
            code, out = self.check()
            self.assertEqual(code, 1, out)
            self.assertIn("cannot read 'Packages/Unity-NOPE/Runtime/A.cs' for linker attributes", out)
            self.assertIn("cannot read 'Packages/Unity-NOPE/Runtime/B.cs' for linker attributes", out)
            self.assertIn("a format character U+200C", out)



class SamplesTests(unittest.TestCase):
    """#108: package.json's samples and the folders of Samples~ match one to one."""

    BASICS = {"displayName": "Basics", "description": "Result, Maybe", "path": "Samples~/Basics"}
    ASYNC = {"displayName": "Async with UniTask", "description": "UniTask", "path": "Samples~/AsyncUniTask"}

    def package(self, repo, samples):
        data = {"name": "com.kwanjoong.nope", "version": "1.4.1", "unity": "2022.3"}
        if samples is not None:
            data["samples"] = samples
        repo.write("Packages/Unity-NOPE/package.json", json.dumps(data, indent=2) + "\n")

    def check(self, repo):
        sh("git", "add", "-A", cwd=repo.root)
        sh("git", "commit", "-q", "--allow-empty", "-m", "change", cwd=repo.root)
        return quiet(r.main, ["package-check", "--skip-npm"])

    def test_each_folder_has_one_entry_and_each_entry_a_folder(self):
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/Samples~/Basics/Basics.cs", "class B {}\n")
            repo.write("Packages/Unity-NOPE/Samples~/AsyncUniTask/Nested/Async.cs", "class A {}\n")
            # A file directly in Samples~ is no sample.
            repo.write("Packages/Unity-NOPE/Samples~/README.md", "the samples\n")
            self.package(repo, [self.BASICS, self.ASYNC])
            code, out = self.check(repo)
            self.assertEqual(code, 0, out)

            for samples, message in (
                    ([self.BASICS], "'Packages/Unity-NOPE/Samples~/AsyncUniTask' is not in package.json's samples"),
                    (None, "'Packages/Unity-NOPE/Samples~/Basics' is not in package.json's samples"),
                    ([self.BASICS, self.ASYNC, dict(self.ASYNC, displayName="Gone", path="Samples~/Gone")],
                     'samples[2]: the path "Samples~/Gone" is not a folder of Packages/Unity-NOPE/Samples~'),
                    ([self.BASICS, self.ASYNC, dict(self.ASYNC, displayName="Readme", path="Samples~/README.md")],
                     'samples[2]: the path "Samples~/README.md" is not a folder'),
                    ([self.BASICS, dict(self.ASYNC, path="Samples~/AsyncUniTask/Nested")],
                     'samples[1]: the path "Samples~/AsyncUniTask/Nested" is not a folder'),
                    ([self.BASICS, dict(self.ASYNC, path="Runtime")], 'samples[1]: the path "Runtime" is not'),
                    ([self.BASICS, self.ASYNC, dict(self.BASICS, displayName="Basics again")],
                     'two samples with the path "Samples~/Basics"'),
                    ([self.BASICS, dict(self.ASYNC, displayName="Basics")], 'two samples with the displayName "Basics"'),
                    ([self.BASICS, dict(self.ASYNC, displayName="Async/UniTask")], 'the displayName "Async/UniTask" names'),
                    ([self.BASICS, dict(self.ASYNC, displayName=".hidden")], 'the displayName ".hidden" names'),
                    ([self.BASICS, dict(self.ASYNC, description="")], "samples[1] needs a displayName, a description"),
                    ([self.BASICS, {"displayName": "Async", "path": "Samples~/AsyncUniTask"}], "samples[1] needs"),
                    ([self.BASICS, "Samples~/AsyncUniTask"], "samples[1] needs"),
                    ({"Basics": self.BASICS}, "package.json 'samples' must be a list")):
                with self.subTest(samples=samples):
                    self.package(repo, samples)
                    code, out = self.check(repo)
                    self.assertEqual(code, 1, out)
                    self.assertIn(message, out)
                    self.assertIn("::error title=Package content::", out)

    def test_a_package_without_samples_needs_no_entry(self):
        with TempRepo() as repo:
            self.package(repo, None)
            code, out = self.check(repo)
            self.assertEqual(code, 0, out)
            self.package(repo, [])
            code, out = self.check(repo)
            self.assertEqual(code, 0, out)

    def test_the_repository_package_passes(self):
        """The package of this repository: five samples, each with its folder (run from the repository root)."""
        root = Path(__file__).resolve().parents[2]
        old = os.getcwd()
        os.chdir(root)
        try:
            files, _ = r.tracked_package_paths()
            self.assertEqual(r.check_samples(files), [])
            listed = [s["path"] for s in json.loads((root / r.PACKAGE_JSON).read_text(encoding="utf-8"))["samples"]]
            self.assertEqual(sorted(listed), ["Samples~/AsyncUniTask", "Samples~/Basics",
                                              "Samples~/CSharpFunctionalExtensionsInterop",
                                              "Samples~/MessagePipe", "Samples~/VContainer"])
        finally:
            os.chdir(old)


class MainReleaseRuleTests(unittest.TestCase):
    """On main (the default and only released branch): greater than every tag, by SemVer precedence."""

    def check(self, version, tags, kinds, current=None):
        return r.validate_new_version(version, tags, set(kinds), current=current)[0]

    REAL_TAGS = ["0.1.0", "0.2.0", "0.2.1", "0.3.0", "1.0.0", "1.4.0", "1.4.1"]

    def test_older_line_refused_today(self):
        problems = self.check("0.4.0", self.REAL_TAGS, {"added"}, current="1.4.1")
        self.assertTrue(any("not greater than every existing tag" in p for p in problems), problems)
        self.assertTrue(self.check("0.3.1", self.REAL_TAGS, {"fixed"}))

    def test_1x_refused_after_2_0_preview(self):
        tags = ["1.4.0", "1.4.1", "2.0.0-preview.1"]
        self.assertTrue(self.check("1.4.2", tags, {"fixed"}))
        self.assertTrue(self.check("1.5.0", tags, {"added"}))
        self.assertEqual(self.check("2.0.0-preview.2", tags, {"fixed"}), [])
        self.assertEqual(self.check("2.0.0", tags, {"breaking"}), [])  # graduation still works

    def test_1x_refused_after_2_0_0(self):
        self.assertTrue(self.check("1.4.2", ["1.4.1", "2.0.0"], {"fixed"}))
        self.assertEqual(self.check("2.0.1", ["1.4.1", "2.0.0"], {"fixed"}), [])

    def test_not_greater_than_branch_version(self):
        problems = self.check("1.4.2", ["1.4.1"], {"fixed"}, current="1.5.0")
        self.assertTrue(any("package.json version 1.5.0" in p for p in problems), problems)

    def test_no_tags_and_no_current_refused(self):
        self.assertTrue(self.check("7.3.9", [], {"fixed"}))


class ReleaseLineTests(unittest.TestCase):
    """Per-line rule (per_line=True), kept for a future support/v<major> branch (#80); not used on main."""

    def check(self, version, tags, kinds):
        return r.validate_new_version(version, tags, set(kinds), per_line=True)[0]

    def test_fix_on_1x_while_2_0_preview_is_latest(self):
        tags = ["1.4.0", "1.4.1", "2.0.0-preview.1"]
        self.assertEqual(self.check("1.4.2", tags, {"fixed"}), [])
        self.assertEqual(self.check("1.5.0", tags, {"added"}), [])
        self.assertTrue(self.check("1.4.1", tags, {"fixed"}))        # already tagged
        self.assertTrue(self.check("1.4.3", tags, {"fixed"}))        # skips 1.4.2
        self.assertTrue(self.check("1.4.2", tags, {"added"}))        # additions need a minor

    def test_graduation_after_preview_3(self):
        tags = ["1.4.1", "2.0.0-preview.1", "2.0.0-preview.2", "2.0.0-preview.3"]
        self.assertEqual(self.check("2.0.0", tags, {"breaking"}), [])
        self.assertEqual(self.check("2.0.0-preview.4", tags, {"fixed"}), [])
        for bad in ["2.0.0-preview.2", "2.0.0-preview.5", "2.0.1", "2.1.0"]:
            self.assertTrue(self.check(bad, tags, {"breaking"}), bad)

    def test_new_major_line_starts_above_every_tag(self):
        tags = ["1.4.1", "2.0.0-preview.1"]
        self.assertTrue(self.check("3.0.0-preview.1", tags, {"breaking"}))  # 2.0.0 is not out yet
        self.assertEqual(self.check("2.1.0", ["1.4.1", "2.0.0"], {"added"}), [])
        self.assertEqual(self.check("1.4.2", ["1.4.1", "2.0.0"], {"fixed"}), [])

    def test_previous_release_for_notes(self):
        tags = ["1.4.1", "2.0.0-preview.1", "2.0.0-preview.2"]
        self.assertEqual(r.previous_release("2.0.0", tags), "1.4.1")
        self.assertEqual(r.previous_release("2.0.0-preview.3", tags), "2.0.0-preview.2")
        self.assertEqual(r.previous_release("1.4.2", tags), "1.4.1")
        self.assertFalse(r.is_greatest("1.4.2", tags))


def write_version(repo, version, changelog=None):
    repo.write("Packages/Unity-NOPE/package.json",
               json.dumps({"name": "com.kwanjoong.nope", "version": version, "unity": "2022.3"}, indent=2) + "\n")
    if changelog is not None:
        repo.write("Packages/Unity-NOPE/CHANGELOG.md", changelog)


PREVIEW_LOG = """# Changelog

## [Unreleased]
{unreleased}
## [2.0.0-preview.2] - 2026-11-02
### Fixed
- Preview 2 fix.

## [2.0.0-preview.1] - 2026-11-01
### Breaking
- Preview 1 break.

### Added
- Preview 1 API.

## [1.4.1] - 2025-08-06
### Fixed
- Combine fix.

[Unreleased]: https://github.com/kwan3854/Unity-NOPE/compare/v2.0.0-preview.2...HEAD
[2.0.0-preview.2]: https://github.com/kwan3854/Unity-NOPE/compare/v2.0.0-preview.1...v2.0.0-preview.2
[2.0.0-preview.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.1...v2.0.0-preview.1
[1.4.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.0...v1.4.1
"""


class HardeningRepoTests(unittest.TestCase):
    """#76 items 1, 2, 4, 5 and 7, against throwaway repositories."""

    def test_publish_plan_applies_the_version_rules(self):
        with TempRepo() as repo:
            log = CHANGELOG_TMPL.format(unreleased="").replace(
                "## [1.4.1]", "## [9.9.9] - 2026-12-24\n### Fixed\n- Bug.\n\n## [1.4.1]")
            write_version(repo, "9.9.9", log)
            repo.commit("jump to 9.9.9")
            code, out = quiet(r.main, ["publish-plan", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("release=False", out)
            self.assertIn("skips versions", out)
            write_version(repo, "1.4.2", log.replace("9.9.9", "1.4.2"))
            repo.commit("1.4.2")
            code, out = quiet(r.main, ["publish-plan", "--no-remote"])
            self.assertEqual(code, 0, out)
            self.assertIn("release=True latest=True", out)

    def plan(self, repo, version, kinds="### Fixed\n- Bug.", date=" - 2026-12-24"):
        log = CHANGELOG_TMPL.format(unreleased="").replace(
            "## [1.4.1]", "## [{}]{}\n{}\n\n## [1.4.1]".format(version, date, kinds))
        write_version(repo, version, log)
        repo.commit("release " + version)
        return quiet(r.main, ["publish-plan", "--no-remote"])

    def test_publish_plan_refuses_older_lines_on_main(self):
        cases = [  # (extra tags, version, CHANGELOG headings)
            ([], "0.4.0", "### Added\n- Old line."),                       # today: a 0.x line exists
            (["v2.0.0-preview.1"], "1.4.2", "### Fixed\n- Bug."),
            (["v2.0.0-preview.1"], "1.5.0", "### Added\n- API."),
            (["v2.0.0"], "1.4.2", "### Fixed\n- Bug."),
        ]
        for extra, version, kinds in cases:
            with self.subTest(version=version, tags=extra), TempRepo() as repo:
                sh("git", "tag", "v0.3.0", cwd=repo.root)
                for t in extra:
                    sh("git", "tag", t, cwd=repo.root)
                code, out = self.plan(repo, version, kinds)
                self.assertEqual(code, 1, out)
                self.assertIn("release=False", out)
                self.assertIn("not greater than every existing tag", out)

    def test_latest_only_for_the_highest_stable_version(self):
        with TempRepo() as repo:
            code, out = self.plan(repo, "2.0.0-preview.1", "### Breaking\n- Break.")
            self.assertEqual(code, 0, out)
            self.assertIn("release=True latest=False", out)   # preview: --prerelease --latest=false
        with TempRepo() as repo:
            code, out = self.plan(repo, "1.4.2")
            self.assertIn("release=True latest=True", out)    # newest stable: --latest
        with TempRepo() as repo:
            code, out = self.plan(repo, "1.4.1")
            self.assertIn("release=False latest=False", out)  # already tagged: nothing

    def test_prepare_refuses_older_lines_and_non_increasing_versions(self):
        with TempRepo(unreleased="\n### Added\n- Old line.\n") as repo:
            sh("git", "tag", "v0.3.0", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "0.4.0", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("not greater than this branch's package.json version 1.4.1", out)
        with TempRepo() as repo:
            sh("git", "tag", "v2.0.0-preview.1", cwd=repo.root)
            write_version(repo, "2.0.0-preview.1", CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- Bug.\n"))
            repo.commit("develop on the 2.0 preview")
            sh("git", "update-ref", "refs/remotes/origin/main", "HEAD", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "1.4.2", "--write", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("not greater than every existing tag", out)
            self.assertIn('"version": "2.0.0-preview.1"', (repo.root / r.PACKAGE_JSON).read_text())  # untouched
            code, out = quiet(r.main, ["prepare", "--version", "2.0.0-preview.2", "--no-remote"])
            self.assertEqual(code, 0, out)

    def test_back_merge_detects_entries_that_slid_into_the_released_section(self):
        with TempRepo(unreleased="\n### Fixed\n- Bug one.\n") as repo:
            # Cut and release 1.4.2 on main.
            sh("git", "switch", "-q", "-c", "main", cwd=repo.root)
            quiet(r.main, ["prepare", "--version", "1.4.2", "--date", "2026-12-24", "--write", "--no-remote"])
            repo.commit("Release v1.4.2")
            sh("git", "tag", "v1.4.2", cwd=repo.root)
            # Meanwhile develop gets a new bullet under the same heading.
            sh("git", "switch", "-q", "develop", cwd=repo.root)
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("- Bug one.\n", "- Bug one.\n- Bug two.\n", 1))
            repo.commit("feature: bug two")
            # The back-merge PR's merge result (what CI checks out): no conflict, but Bug two moved into [1.4.2].
            sh("git", "switch", "-q", "-c", "pr-merge", cwd=repo.root)
            sh("git", "merge", "-q", "--no-edit", "main", cwd=repo.root)
            merged = (repo.root / r.CHANGELOG).read_text()
            self.assertIn("- Bug two.", r.section_body(merged, "1.4.2"))
            args = ["pr-check", "--base-ref", "develop", "--target", "develop", "--head-branch", "back-merge/v1.4.2",
                    "--released-ref", "main", "--no-remote"]
            code, out = quiet(r.main, args)
            self.assertEqual(code, 1, out)
            self.assertIn("released section [1.4.2] has lines that main lacks", out)
            self.assertIn("Bug two", out)
            # The documented fix: move the entry back under [Unreleased] on the back-merge branch.
            fixed = merged.replace("- Bug one.\n- Bug two.\n", "- Bug one.\n", 1).replace(
                "## [Unreleased]\n", "## [Unreleased]\n\n### Fixed\n- Bug two.\n", 1)
            repo.write(r.CHANGELOG, fixed)
            repo.commit("move Bug two back to [Unreleased]")
            code, out = quiet(r.main, args)
            self.assertEqual(code, 0, out)

    def test_publish_plan_requires_a_dated_heading(self):
        with TempRepo() as repo:
            code, out = self.plan(repo, "1.4.2", date="")
            self.assertEqual(code, 1, out)
            self.assertIn("has no date", out)

    def test_tag_lookups_fail_closed(self):
        with TempRepo() as repo:
            sh("git", "remote", "add", "origin", str(repo.root / "does-not-exist.git"), cwd=repo.root)
            log = CHANGELOG_TMPL.format(unreleased="").replace(
                "## [1.4.1]", "## [1.4.2] - 2026-12-24\n### Fixed\n- Bug.\n\n## [1.4.1]")
            write_version(repo, "1.4.2", log)
            repo.commit("1.4.2")
            out_file = repo.root / "gh_output"
            code, out = quiet(r.main, ["publish-plan", "--github-output", str(out_file)])
            self.assertEqual(code, 1, out)
            self.assertIn("cannot list the tags on origin", out)
            self.assertFalse(out_file.exists())  # no release=true for the workflow to act on
            with self.assertRaises(r.GateError):
                r.tag_exists("1.4.2")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "HEAD~1", "--target", "main",
                                       "--head-branch", "release/v1.4.2"])
            self.assertEqual(code, 1, out)
            self.assertIn("cannot list the tags on origin", out)
            code, out = quiet(r.main, ["prepare", "--version", "1.4.3"])
            self.assertEqual(code, 1, out)
            self.assertIn("cannot list the tags on origin", out)

    def test_graduation_combines_previews(self):
        with TempRepo() as repo:
            for t in ("v2.0.0-preview.1", "v2.0.0-preview.2"):
                sh("git", "tag", t, cwd=repo.root)
            write_version(repo, "2.0.0-preview.2", PREVIEW_LOG.format(unreleased=""))
            repo.commit("on preview 2")
            sh("git", "update-ref", "refs/remotes/origin/main", "HEAD", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "2.0.0", "--date", "2026-12-24", "--write",
                                       "--no-remote"])
            self.assertEqual(code, 0, out)  # an empty [Unreleased] is fine for a graduation
            log = (repo.root / "Packages/Unity-NOPE/CHANGELOG.md").read_text(encoding="utf-8")
            body = r.section_body(log, "2.0.0")
            self.assertEqual(r.entry_kinds(body), {"breaking", "added", "fixed"})
            for entry in ("- Preview 1 break.", "- Preview 1 API.", "- Preview 2 fix."):
                self.assertIn(entry, body)
            self.assertLess(body.index("### Breaking"), body.index("### Added"))
            self.assertIsNotNone(r.section_body(log, "2.0.0-preview.1"))  # history is kept
            self.assertIn("[2.0.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.1...v2.0.0", log)
            self.assertIn("[Unreleased]: https://github.com/kwan3854/Unity-NOPE/compare/v2.0.0...HEAD", log)
            code, out = quiet(r.main, ["notes", "--version", "2.0.0"])
            self.assertIn("- Preview 1 API.", out)
            self.assertIn("compare/v1.4.1...v2.0.0", out)
            repo.commit("Release 2.0.0")
            code, out = quiet(r.main, ["publish-plan", "--no-remote"])
            self.assertIn("release=True latest=True", out)

    def test_graduation_includes_unreleased(self):
        with TempRepo() as repo:
            for t in ("v2.0.0-preview.1", "v2.0.0-preview.2"):
                sh("git", "tag", t, cwd=repo.root)
            write_version(repo, "2.0.0-preview.2", PREVIEW_LOG.format(unreleased="\n### Fixed\n- Last fix.\n"))
            repo.commit("on preview 2")
            sh("git", "update-ref", "refs/remotes/origin/main", "HEAD", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "2.0.0", "--date", "2026-12-24", "--write",
                                       "--no-remote"])
            self.assertEqual(code, 0, out)
            body = r.section_body((repo.root / "Packages/Unity-NOPE/CHANGELOG.md").read_text(), "2.0.0")
            self.assertIn("### Fixed\n- Last fix.\n- Preview 2 fix.", body)

    def test_prepare_requires_develop_to_contain_main(self):
        with TempRepo(unreleased="\n### Fixed\n- Bug.\n") as repo:
            sh("git", "switch", "-q", "-c", "main", cwd=repo.root)
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { /* hotfix on main */ }\n")
            repo.commit("release commit only on main")
            sh("git", "update-ref", "refs/remotes/origin/main", "HEAD", cwd=repo.root)
            sh("git", "switch", "-q", "develop", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("does not contain origin/main", out)
            self.assertIn("back-merge", out)
            sh("git", "merge", "-q", "--no-edit", "main", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote"])
            self.assertEqual(code, 0, out)

    def test_package_check_case_insensitive_artifacts_and_private(self):
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/Runtime/Bin/x.dll", "")
            repo.write("Packages/Unity-NOPE/Runtime/OBJ/y.cache", "")
            repo.write("Packages/Unity-NOPE/Runtime/A.PDB", "")
            repo.commit("artifacts with odd case")
            code, out = quiet(r.main, ["package-check", "--skip-npm"])
            self.assertEqual(code, 1)
            self.assertIn("Runtime/Bin/x.dll' must not be in the package", out)
            self.assertIn("Runtime/OBJ/y.cache' must not be in the package", out)
            self.assertIn("Runtime/A.PDB' must not be in the package", out)
        with TempRepo() as repo:
            repo.write("Packages/Unity-NOPE/package.json", json.dumps(
                {"name": "com.kwanjoong.nope", "version": "1.4.1", "unity": "2022.3", "private": True}))
            repo.commit("private")
            code, out = quiet(r.main, ["package-check", "--skip-npm"])
            self.assertEqual(code, 1)
            self.assertIn('package.json has \"private\": true', out.replace("%22", '"'))


def release_on_main(repo, unreleased_bullet="- API one.", version="1.5.0", heading="### Added"):
    """develop -> main: prepare and release `version`; tag it; origin/main = main. Returns to develop."""
    sh("git", "switch", "-q", "-c", "main", cwd=repo.root)
    code, out = quiet(r.main, ["prepare", "--version", version, "--date", "2026-12-24", "--write", "--no-remote",
                               "--main-ref", "none"])
    assert code == 0, out
    repo.commit("Release v" + version)
    sh("git", "tag", "v" + version, cwd=repo.root)
    sh("git", "update-ref", "refs/remotes/origin/main", "HEAD", cwd=repo.root)
    sh("git", "switch", "-q", "develop", cwd=repo.root)


class Round2Tests(unittest.TestCase):
    """#115: follow-up findings of the PR #77 reviews."""

    def test_prepare_refuses_entries_that_slid_into_a_released_section(self):
        # Item 1, Fable's timing path: the back-merge check passed, then a feature PR merged, then the back-merge
        # merged cleanly; 'API two' now sits in [1.5.0] on develop and [Unreleased] is empty.
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            release_on_main(repo)
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("- API one.\n", "- API one.\n- API two.\n", 1))
            repo.commit("feature: API two")
            sh("git", "merge", "-q", "--no-edit", "main", cwd=repo.root)  # the back-merge, no conflict
            merged = (repo.root / r.CHANGELOG).read_text()
            self.assertIn("- API two.", r.section_body(merged, "1.5.0"))
            self.assertFalse(r.has_entries(r.section_body(merged, "Unreleased")))
            # One more fix: before #115, 'auto' resolved 1.5.1 and released the new API as a patch.
            repo.write(r.CHANGELOG, merged.replace("## [Unreleased]\n", "## [Unreleased]\n\n### Fixed\n- Fix.\n", 1))
            repo.commit("fix")
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--write", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("[1.5.0] added ['### Added: - API two.']", out)
            self.assertIn('"version": "1.5.0"', (repo.root / r.PACKAGE_JSON).read_text())  # untouched
            # The fix: move it back under [Unreleased] (a PR into develop); then 'auto' is a minor again.
            fixed = (repo.root / r.CHANGELOG).read_text().replace("- API one.\n- API two.\n", "- API one.\n", 1)
            fixed = fixed.replace("### Fixed\n- Fix.\n", "### Added\n- API two.\n\n### Fixed\n- Fix.\n", 1)
            repo.write(r.CHANGELOG, fixed)
            repo.commit("move API two back")
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote"])
            self.assertEqual(code, 0, out)
            self.assertIn("Resolved 'auto' to 1.6.0", out)

    def test_prepare_skips_the_comparison_while_main_has_no_changelog(self):
        with TempRepo(unreleased="\n### Fixed\n- Bug.\n") as repo:
            self.assertIsNone(r.check_released_sections("anything", "none"))
            empty_tree = "4b825dc642cb6eb9a060e54bf8d69288fbee4904"  # git's well-known empty tree
            main = subprocess.run(["git", "commit-tree", empty_tree, "-m", "main without a CHANGELOG"], cwd=repo.root,
                                  check=True, stdout=subprocess.PIPE, text=True).stdout.strip()
            sh("git", "update-ref", "refs/remotes/origin/main", main, cwd=repo.root)
            self.assertIsNone(r.check_released_sections((repo.root / r.CHANGELOG).read_text(), "origin/main"))

    def test_feature_pr_that_adds_bullets_to_a_released_section_fails(self):
        # Item 1, second path: a PR that was open across the release is checked after the back-merge.
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("- Combine fix.\n", "- Combine fix.\n- Slid fix.\n", 1))
            repo.commit("bullet in [1.4.1]")
            args = ["pr-check", "--base-ref", "develop", "--target", "develop", "--no-remote", "--skip-changelog"]
            code, out = quiet(r.main, args)
            self.assertEqual(code, 1, out)
            self.assertIn("released CHANGELOG sections differ from develop: [1.4.1] added ['### Fixed: - Slid fix.']", out)
            # Extending or rewording a released bullet changes released notes too (#117 review finding 1).
            repo.write(r.CHANGELOG, log.replace("- Combine fix.\n", "- Combine fix and a new API.\n", 1))
            repo.commit("extend")
            code, out = quiet(r.main, args)
            self.assertEqual(code, 1, out)
            self.assertIn("added ['### Fixed: - Combine fix and a new API.'], removed ['### Fixed: - Combine fix.']", out)
            # A deliberate edit passes with --allow-released-edits (label 'released-changelog-edit'), as a warning.
            code, out = quiet(r.main, args + ["--allow-released-edits"])
            self.assertEqual(code, 0, out)
            self.assertIn("::warning title=CHANGELOG::released sections differ from develop (allowed)", out)
            # Non-bullet edits (spacing) only warn.
            repo.write(r.CHANGELOG, log.replace("### Fixed\n- Combine fix.\n", "### Fixed\n\n- Combine fix.\n", 1))
            repo.commit("spacing")
            code, out = quiet(r.main, args)
            self.assertEqual(code, 0, out)
            self.assertIn("::warning title=CHANGELOG::released section [1.4.1] was edited", out)

    def back_merge(self, repo, edit):
        """Release 1.4.2 on main, then check a back-merge whose merge result has `edit` applied."""
        sh("git", "switch", "-q", "-c", "main", cwd=repo.root)
        quiet(r.main, ["prepare", "--version", "1.4.2", "--date", "2026-12-24", "--write", "--no-remote"])
        repo.commit("Release v1.4.2")
        sh("git", "tag", "v1.4.2", cwd=repo.root)
        sh("git", "switch", "-q", "-c", "back-merge/v1.4.2", cwd=repo.root)
        repo.write(r.CHANGELOG, edit((repo.root / r.CHANGELOG).read_text()))
        sh("git", "commit", "-q", "--allow-empty", "-am", "edit", cwd=repo.root)
        return quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop",
                              "--head-branch", "back-merge/v1.4.2", "--released-ref", "main", "--no-remote"])

    def test_back_merge_compares_dates_and_reports_removed_lines(self):
        # Item 6 and Fable nit 6 (a removed bullet printed "extra lines: []").
        with TempRepo(unreleased="\n### Fixed\n- Bug one.\n- Bug two.\n") as repo:
            code, out = self.back_merge(repo, lambda t: t.replace("## [1.4.2] - 2026-12-24", "## [1.4.2] - 2026-12-25"))
            self.assertEqual(code, 1, out)
            self.assertIn("released section [1.4.2] has the date 2026-12-25 instead of 2026-12-24", out)
        with TempRepo(unreleased="\n### Fixed\n- Bug one.\n- Bug two.\n") as repo:
            code, out = self.back_merge(repo, lambda t: t.replace("- Bug two.\n", "", 1))
            self.assertEqual(code, 1, out)
            self.assertIn("lacks lines that main has: ['- Bug two.']", out)
            self.assertNotIn("slid into it", out)
        with TempRepo(unreleased="\n### Fixed\n- Bug one.\n") as repo:
            code, out = self.back_merge(repo, lambda t: t)
            self.assertEqual(code, 0, out)

    def test_back_merge_path_needs_the_exact_branch_name(self):
        # Fable nit 6: back-merge/v9-anything took the back-merge path and skipped the CHANGELOG rule.
        for branch in ("back-merge/v9-anything", "back-merge/v1.4.0", "back-merge/x"):
            with self.subTest(branch=branch), TempRepo() as repo:
                sh("git", "switch", "-q", "-c", branch, cwd=repo.root)
                repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
                repo.commit("runtime change, no CHANGELOG entry")
                code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop",
                                           "--head-branch", branch, "--no-remote"])
                self.assertEqual(code, 1, out)
                self.assertIn("must be named back-merge/v<package.json version> (back-merge/v1.4.1)", out)
        self.assertTrue(r.is_back_merge_branch("back-merge/v1.4.2", "1.4.2"))
        self.assertTrue(r.is_back_merge_branch("main", "1.4.2"))
        self.assertFalse(r.is_back_merge_branch("back-merge/v1.4.2", "1.4.3"))

    def test_heading_dates_must_be_real_dates(self):
        # Item 7: the shape alone let 2026-13-45 and 0000-00-00 through.
        for bad in ("2026-13-45", "0000-00-00", "2026-02-30"):
            with self.subTest(date=bad), TempRepo() as repo:
                code, out = HardeningRepoTests.plan(self, repo, "1.4.2", date=" - " + bad)
                self.assertEqual(code, 1, out)
                self.assertIn("release=False", out)
                self.assertIn("{}, which is not a real date".format(bad), out)
                sh("git", "branch", "-f", "main", "HEAD~1", cwd=repo.root)
                sh("git", "switch", "-q", "-c", "release/v1.4.2", cwd=repo.root)
                code, out = quiet(r.main, ["pr-check", "--base-ref", "main", "--target", "main",
                                           "--head-branch", "release/v1.4.2", "--no-remote"])
                self.assertEqual(code, 1, out)
                self.assertIn("not a real date", out)
        with TempRepo(unreleased="\n### Fixed\n- Bug.\n") as repo:
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--date", "2026-02-30", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("not a real date", out)
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--date", "2026-12-25", "--no-remote"])
            self.assertEqual(code, 0, out)  # tomorrow is allowed (time zones)

    def test_unrecognized_v_tags_fail_closed(self):
        # Fable nit 9: with v3.0.0-rc.1 present, 2.0.0 was "greater than every tag".
        with TempRepo() as repo:
            sh("git", "tag", "v3.0.0-rc.1", cwd=repo.root)
            code, out = HardeningRepoTests.plan(self, repo, "1.4.2")
            self.assertEqual(code, 1, out)
            self.assertIn("v3.0.0-rc.1 are not vX.Y.Z or vX.Y.Z-preview.N", out)
            self.assertNotIn("release=True", out)


class Round2ReviewTests(unittest.TestCase):
    """Fallback reviews of PR #117 at 3a49772 (finding 1 and nits 1-4)."""

    def extended_slide(self, repo):
        """Fable's run: the back-merge merges after a feature PR extended an unreleased bullet."""
        release_on_main(repo)
        log = (repo.root / r.CHANGELOG).read_text()
        # The feature branch was cut before the release: its CHANGELOG still has the bullet under [Unreleased].
        sh("git", "switch", "-q", "-c", "feature", "HEAD", cwd=repo.root)
        repo.write(r.CHANGELOG, log.replace("- API one.\n", "- API one and API two.\n", 1))
        repo.commit("feature: extend the bullet")
        sh("git", "switch", "-q", "develop", cwd=repo.root)
        sh("git", "merge", "-q", "--no-edit", "feature", cwd=repo.root)
        sh("git", "merge", "-q", "--no-edit", "main", cwd=repo.root)   # the back-merge, clean
        merged = (repo.root / r.CHANGELOG).read_text()
        self.assertIn("- API one and API two.", r.section_body(merged, "1.5.0"))
        repo.write(r.CHANGELOG, merged.replace("## [Unreleased]\n", "## [Unreleased]\n\n### Fixed\n- Fix.\n", 1))
        repo.commit("fix")

    def test_prepare_refuses_an_extended_bullet_in_a_released_section(self):
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            self.extended_slide(repo)
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("[1.5.0] added ['### Added: - API one and API two.'], removed ['### Added: - API one.']", out)
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote", "--allow-released-edits"])
            self.assertEqual(code, 0, out)
            self.assertIn("released sections differ from origin/main (allowed)", out)

    def test_release_pr_gate_compares_released_sections_with_main(self):
        # A hand-made release branch bypasses prepare; the gate checks the same thing.
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            self.extended_slide(repo)
            sh("git", "switch", "-q", "-c", "release/v1.5.1", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "1.5.1", "--write", "--no-remote", "--main-ref", "none"])
            self.assertEqual(code, 0, out)
            repo.commit("Release v1.5.1 by hand")
            args = ["pr-check", "--base-ref", "main", "--target", "main", "--head-branch", "release/v1.5.1", "--no-remote"]
            code, out = quiet(r.main, args)
            self.assertEqual(code, 1, out)
            self.assertIn("released CHANGELOG sections differ from main: [1.5.0] added", out)
            code, out = quiet(r.main, args + ["--allow-released-edits"])
            self.assertEqual(code, 0, out)

    def test_back_merge_branch_with_develops_version_is_a_feature_pr(self):
        # Nit 1: back-merge/v<current develop version> after the real back-merge must not skip feature rules.
        for branch in ("back-merge/v1.4.1", "main"):
            with self.subTest(branch=branch), TempRepo() as repo:
                sh("git", "switch", "-q", "-c", branch, cwd=repo.root)
                repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
                repo.commit("runtime change, no CHANGELOG entry")
                code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop",
                                           "--head-branch", branch, "--no-remote"])
                self.assertEqual(code, 1, out)
                self.assertIn("does not add an entry", out)

    def test_back_merge_refuses_new_and_repeated_released_headings(self):
        # Nit 2.
        edits = {
            "a second [1.4.2] heading": lambda t: t.replace("## [1.4.1]", "## [1.4.2] - 2026-12-24\n### Fixed\n- Extra.\n\n## [1.4.1]", 1),
            "a released heading main lacks": lambda t: t.replace("## [1.4.2]", "## [1.4.3] - 2026-12-24\n### Fixed\n- Extra.\n\n## [1.4.2]", 1),
        }
        expected = {"a second [1.4.2] heading": "more than one '## [1.4.2]' section",
                    "a released heading main lacks": "a released section [1.4.3] that main does not have"}
        for name, edit in edits.items():
            with self.subTest(name), TempRepo(unreleased="\n### Fixed\n- Bug one.\n") as repo:
                code, out = Round2Tests.back_merge(self, repo, edit)
                self.assertEqual(code, 1, out)
                self.assertIn(expected[name], out)

    def test_dates_must_be_plausible(self):
        # Nit 3: real but wrong dates, and fromisoformat's extra formats.
        cases = {"2025-08-05": "before [1.4.1] (2025-08-06)", "1970-01-01": "before [1.4.1]",
                 "2099-12-31": "in the future", "2026-12-26": "in the future"}
        for date, message in cases.items():
            with self.subTest(date=date), TempRepo() as repo:
                code, out = HardeningRepoTests.plan(self, repo, "1.4.2", date=" - " + date)
                self.assertEqual(code, 1, out)
                self.assertIn(message, out)
        for ok in ("2025-08-06", "2026-12-25"):
            with self.subTest(date=ok), TempRepo() as repo:
                code, out = HardeningRepoTests.plan(self, repo, "1.4.2", date=" - " + ok)
                self.assertEqual(code, 0, out)
        for bad in ("20261224", "2026-W52-4", "2026-12-24T00:00", "2025-08-05"):
            with self.subTest(prepare_date=bad), TempRepo(unreleased="\n### Fixed\n- Bug.\n") as repo:
                code, out = quiet(r.main, ["prepare", "--version", "auto", "--date", bad, "--write", "--no-remote"])
                self.assertEqual(code, 1, out)
                self.assertIn('"version": "1.4.1"', (repo.root / r.PACKAGE_JSON).read_text())  # untouched

    def test_every_tag_form_openupm_might_read_fails_closed(self):
        # Nit 4: non-v tags and non-ASCII digits.
        for tag in ("3.0.0", "V3.0.0", "upm/3.0.0", "v1.1\u0662.0"):
            with self.subTest(tag=tag), TempRepo() as repo:
                sh("git", "tag", tag, cwd=repo.root)
                code, out = HardeningRepoTests.plan(self, repo, "1.4.2")
                self.assertEqual(code, 1, out)
                self.assertIn("are not vX.Y.Z or vX.Y.Z-preview.N", out)
                self.assertNotIn("release=True", out)
        with self.assertRaises(r.GateError):
            r.parse_semver("1.1\u0662.0")



class Round3ReviewTests(unittest.TestCase):
    """Fallback re-reviews of PR #117 at 890aeb9: wrapped bullets, moved bullets, repeated headings."""

    WRAPPED = "- Combine fix for\n  empty inputs.\n"
    SLID = "- Combine fix for\n  empty inputs, and new `OrElse` overloads.\n"

    def wrapped_slide(self, repo):
        """Claude's case: main's released bullet wraps, and text slides into its continuation line on develop."""
        release_on_main(repo)
        sh("git", "merge", "-q", "--no-edit", "main", cwd=repo.root)  # the back-merge
        log = (repo.root / r.CHANGELOG).read_text()
        self.assertIn(self.WRAPPED, r.section_body(log, "1.5.0"))
        log = log.replace(self.WRAPPED, self.SLID, 1)
        repo.write(r.CHANGELOG, log.replace("## [Unreleased]\n", "## [Unreleased]\n\n### Fixed\n- Fix.\n", 1))
        repo.commit("slid into the continuation line, then a fix")

    def test_entries_include_continuation_lines_and_the_heading(self):
        body = "### Fixed\n- One\n  two.\n- Three.\nlazy line\n\n  second paragraph\n\nProse.\n### Added\n- Four.\n"
        self.assertEqual(r.entries(body), ["### Fixed: - One two.", "### Fixed: - Three. lazy line second paragraph",
                                           "### Fixed: Prose.", "### Added: - Four."])
        # Re-wrapping the same words is not a change.
        self.assertEqual(r.entries("### Fixed\n- One two.\n"), r.entries("### Fixed\n- One\n  two.\n"))

    def test_entries_treat_issue_references_as_continuation_lines(self):
        # A continuation line that starts with "#46" is text, not a heading: editing it must be a change.
        body = "### Fixed\n- Fix the overload\n  #46 for both backends.\n"
        self.assertEqual(r.entries(body), ["### Fixed: - Fix the overload #46 for both backends."])
        self.assertNotEqual(r.entries(body), r.entries(body.replace("#46 for both", "#46 for all")))
        self.assertEqual(r.entries("## Notes\n#46 stays text\n"), ["## Notes: #46 stays text"])

    def test_prepare_refuses_text_slid_into_a_wrapped_bullet(self):
        with TempRepo(unreleased="\n### Fixed\n" + self.WRAPPED) as repo:
            self.wrapped_slide(repo)
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("[1.5.0] added ['### Fixed: - Combine fix for empty inputs, and new `OrElse` overloads.'], "
                          "removed ['### Fixed: - Combine fix for empty inputs.']", out)
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote", "--allow-released-edits"])
            self.assertEqual(code, 0, out)

    def test_release_pr_gate_refuses_text_slid_into_a_wrapped_bullet(self):
        with TempRepo(unreleased="\n### Fixed\n" + self.WRAPPED) as repo:
            self.wrapped_slide(repo)
            sh("git", "switch", "-q", "-c", "release/v1.5.1", cwd=repo.root)
            code, out = quiet(r.main, ["prepare", "--version", "1.5.1", "--write", "--no-remote", "--main-ref", "none"])
            self.assertEqual(code, 0, out)
            repo.commit("Release v1.5.1 by hand")
            args = ["pr-check", "--base-ref", "main", "--target", "main", "--head-branch", "release/v1.5.1", "--no-remote"]
            code, out = quiet(r.main, args)
            self.assertEqual(code, 1, out)
            self.assertIn("released CHANGELOG sections differ from main: [1.5.0] added", out)
            self.assertEqual(quiet(r.main, args + ["--allow-released-edits"])[0], 0)

    def test_feature_pr_that_extends_a_continuation_line_fails(self):
        with TempRepo() as repo:
            log = (repo.root / r.CHANGELOG).read_text().replace("- Combine fix.\n", self.WRAPPED, 1)
            repo.write(r.CHANGELOG, log)
            repo.commit("develop: the released bullet wraps")
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write(r.CHANGELOG, log.replace(self.WRAPPED, self.SLID, 1))
            repo.commit("extend the continuation line")
            args = ["pr-check", "--base-ref", "develop", "--target", "develop", "--no-remote", "--skip-changelog"]
            code, out = quiet(r.main, args)
            self.assertEqual(code, 1, out)
            self.assertIn("removed ['### Fixed: - Combine fix for empty inputs.']", out)
            # Re-wrapping the same words only warns (the section text changed, its entries did not).
            repo.write(r.CHANGELOG, log.replace(self.WRAPPED, "- Combine fix for empty inputs.\n", 1))
            repo.commit("re-wrap")
            code, out = quiet(r.main, args)
            self.assertEqual(code, 0, out)
            self.assertIn("released section [1.4.1] was edited", out)

    def test_bullet_moved_to_another_heading_fails(self):
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            log = (repo.root / r.CHANGELOG).read_text()
            self.assertEqual(log.count("### Fixed\n- Combine fix.\n"), 1)
            repo.write(r.CHANGELOG, log.replace("### Fixed\n- Combine fix.\n", "### Added\n- Combine fix.\n", 1))
            repo.commit("move the bullet to Added")
            args = ["pr-check", "--base-ref", "develop", "--target", "develop", "--no-remote", "--skip-changelog"]
            code, out = quiet(r.main, args)
            self.assertEqual(code, 1, out)
            self.assertIn("added ['### Added: - Combine fix.'], removed ['### Fixed: - Combine fix.']", out)
            code, out = quiet(r.main, args + ["--allow-released-edits"])
            self.assertEqual(code, 0, out)
            self.assertIn("released sections differ from develop (allowed)", out)

    def test_feature_pr_that_repeats_a_released_heading_fails(self):
        # Antigravity's re-review nit: section_body only sees the first '## [1.4.1]'.
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            log = (repo.root / r.CHANGELOG).read_text()
            i = log.index("\n[Unreleased]:")
            repo.write(r.CHANGELOG, log[:i] + "\n## [1.4.1] - 2025-08-06\n### Fixed\n- Slid fix.\n" + log[i:])
            repo.commit("second [1.4.1]")
            code, out = quiet(r.main, ["pr-check", "--base-ref", "develop", "--target", "develop", "--no-remote",
                                       "--skip-changelog"])
            self.assertEqual(code, 1, out)
            self.assertIn("2 copies of the '## [1.4.1]' heading", out)


def rev(repo, ref="HEAD"):
    return subprocess.run(["git", "rev-parse", ref], cwd=repo.root, check=True, stdout=subprocess.PIPE,
                          text=True).stdout.strip()


def merge_into(repo, base, branch):
    """Check out what GitHub checks out for a PR: `branch` merged into `base` (detached). None if it conflicts."""
    sh("git", "switch", "-q", "--detach", base, cwd=repo.root)
    res = subprocess.run(["git", "merge", "-q", "--no-ff", "--no-edit", branch], cwd=repo.root,
                         stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if res.returncode != 0:
        sh("git", "merge", "--abort", cwd=repo.root)
        return None
    return rev(repo)


@contextlib.contextmanager
def dated(when):
    """Commits made inside get this author and committer date. `git merge-base` without --all picks the newest
    of several merge bases, so the tests of criss-cross histories fix the dates."""
    keys = ("GIT_AUTHOR_DATE", "GIT_COMMITTER_DATE")
    old = {k: os.environ.get(k) for k in keys}
    os.environ.update({k: when for k in keys})
    try:
        yield
    finally:
        for k, v in old.items():
            if v is None:
                os.environ.pop(k, None)
            else:
                os.environ[k] = v


def git_out(repo, *args):
    return subprocess.run(["git"] + list(args), cwd=repo.root, check=True, stdout=subprocess.PIPE,
                          text=True).stdout.split()


def merge_resolved(repo, branch, files):
    """Merge `branch` into the current branch (--no-ff), taking `files` {path: text} as the resolution."""
    subprocess.run(["git", "merge", "-q", "--no-ff", "--no-commit", branch], cwd=repo.root,
                   stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    for path, text in files.items():
        repo.write(path, text)
    sh("git", "add", "-A", cwd=repo.root)
    sh("git", "commit", "-q", "--no-edit", cwd=repo.root)
    return rev(repo)


FEATURE_CHECK = ["pr-check", "--base-ref", "develop", "--target", "develop", "--head-branch", "feature", "--no-remote"]


class MergeBaseTests(unittest.TestCase):
    """#136 item 1: Release rules judge the PR's own change (HEAD against its merge base), not the tip of develop.

    PR #129's run 48138212170 checked out refs/pull/129/merge, which GitHub had computed against develop before
    the v1.5.0 back-merge, and compared it with origin/develop after it: "package.json version 1.5.0 -> 1.4.1" and
    "[1.5.0] removed", although the PR touched neither.
    """

    def stale(self, repo, edit):
        """A feature branch cut before a release. Returns (stale_merge, fresh_merge) as GitHub would check them out.

        stale_merge: the PR merged into develop as it was before the release (a merge ref GitHub has not
        recomputed yet, as in #129). fresh_merge: merged into develop after the release and its back-merge,
        or None when that merge conflicts (GitHub runs no PR checks then). Leaves develop past the release.
        """
        sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
        edit(repo)
        repo.commit("feature")
        stale_merge = merge_into(repo, "develop", "feature")
        sh("git", "switch", "-q", "develop", cwd=repo.root)
        log = (repo.root / r.CHANGELOG).read_text()
        repo.write(r.CHANGELOG, log.replace("## [Unreleased]\n", "## [Unreleased]\n\n### Added\n- API one.\n", 1))
        repo.commit("another PR: API one")
        release_on_main(repo)
        sh("git", "merge", "-q", "--no-ff", "--no-edit", "main", cwd=repo.root)  # the back-merge
        self.assertIn('"version": "1.5.0"', (repo.root / r.PACKAGE_JSON).read_text())
        fresh_merge = merge_into(repo, "develop", "feature")
        sh("git", "switch", "-q", "develop", cwd=repo.root)
        return stale_merge, fresh_merge

    def check_at(self, repo, ref, extra=()):
        sh("git", "switch", "-q", "--detach", ref, cwd=repo.root)
        return quiet(r.main, FEATURE_CHECK + list(extra))

    def test_stale_branch_behind_a_release_passes(self):
        def docs_only(repo):  # like #129: nothing in the package
            repo.write("docs/notes.md", "notes\n")

        def runtime_and_entry(repo):
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
            repo.write(r.CHANGELOG, CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- A no longer breaks.\n"))

        for edit in (docs_only, runtime_and_entry):
            with self.subTest(edit.__name__), TempRepo() as repo:
                stale_merge, fresh_merge = self.stale(repo, edit)
                for name, ref in (("branch tip", "feature"), ("stale merge ref", stale_merge),
                                  ("fresh merge ref", fresh_merge)):
                    if ref is None:  # runtime_and_entry conflicts with the release in [Unreleased]
                        continue
                    code, out = self.check_at(repo, ref)
                    self.assertEqual(code, 0, "{}: {}".format(name, out))
                    self.assertNotIn("must not change package.json version", out)
                # The tip of develop is past the release: comparing with it was the bug.
                code, out = self.check_at(repo, stale_merge)
                self.assertIn("develop at the merge base", out)
                self.assertIn("::notice title=Release rules::judged against develop at the merge base", out)
        with TempRepo() as repo:
            self.assertIsNotNone(self.stale(repo, docs_only)[1])  # the docs-only PR merges cleanly

    def test_feature_pr_that_bumps_the_version_fails(self):
        def bump(repo):
            write_version(repo, "1.4.2")
        with TempRepo() as repo:
            stale_merge, fresh_merge = self.stale(repo, bump)
            self.assertIsNone(fresh_merge)  # 1.4.2 against the released 1.5.0: a conflict, so no PR run
            for ref in ("feature", stale_merge):
                code, out = self.check_at(repo, ref)
                self.assertEqual(code, 1, out)
                self.assertIn("must not change package.json version (1.4.1 -> 1.4.2)", out)
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:  # a branch cut after the release
            release_on_main(repo)
            sh("git", "merge", "-q", "--no-ff", "--no-edit", "main", cwd=repo.root)
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            write_version(repo, "1.5.1")
            repo.commit("bump")
            code, out = self.check_at(repo, merge_into(repo, "develop", "feature"))
            self.assertEqual(code, 1, out)
            self.assertIn("must not change package.json version (1.5.0 -> 1.5.1)", out)

    def test_released_changelog_edit_fails_and_passes_with_the_label(self):
        def reword(repo):
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("- Combine fix.\n", "- Combine fix, reworded.\n", 1))
        with TempRepo() as repo:
            stale_merge, fresh_merge = self.stale(repo, reword)
            self.assertIsNotNone(fresh_merge)
            for ref in ("feature", stale_merge, fresh_merge):
                code, out = self.check_at(repo, ref)
                self.assertEqual(code, 1, out)
                self.assertIn("[1.4.1] added ['### Fixed: - Combine fix, reworded.'], removed ['### Fixed: - Combine fix.']",
                              out)
                # Label 'released-changelog-edit' -> --allow-released-edits: a warning instead.
                code, out = self.check_at(repo, ref, ["--allow-released-edits"])
                self.assertEqual(code, 0, out)
                self.assertIn("released sections differ from develop", out)

    def test_feature_pr_that_adds_a_released_section_fails(self):
        def add_section(repo):
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("## [1.4.1]", "## [1.4.2] - 2026-12-24\n### Fixed\n- Sneaky.\n\n## [1.4.1]", 1))
        with TempRepo() as repo:
            stale_merge, _fresh = self.stale(repo, add_section)
            for ref in ("feature", stale_merge):
                code, out = self.check_at(repo, ref)
                self.assertEqual(code, 1, out)
                self.assertIn("must not add or remove released CHANGELOG sections ([1.4.2])", out)
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:  # cut after the release: merges cleanly
            release_on_main(repo)
            sh("git", "merge", "-q", "--no-ff", "--no-edit", "main", cwd=repo.root)
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("## [1.5.0]", "## [1.5.1] - 2026-12-24\n### Fixed\n- Sneaky.\n\n## [1.5.0]", 1))
            repo.commit("released section")
            code, out = self.check_at(repo, merge_into(repo, "develop", "feature"))
            self.assertEqual(code, 1, out)
            self.assertIn("must not add or remove released CHANGELOG sections ([1.5.1])", out)

    def test_entry_that_slides_into_a_released_section_through_the_merge_fails(self):
        # The merge result is still what is judged: a bullet added under a heading that the release moved into
        # [1.5.0] lands in [1.5.0] when the PR merges into today's develop.
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("- API one.\n", "- API one.\n- API two.\n", 1))
            repo.commit("feature: API two")
            sh("git", "switch", "-q", "develop", cwd=repo.root)
            release_on_main(repo)
            sh("git", "merge", "-q", "--no-ff", "--no-edit", "main", cwd=repo.root)
            merged = merge_into(repo, "develop", "feature")
            self.assertIn("- API two.", r.section_body((repo.root / r.CHANGELOG).read_text(), "1.5.0"))
            code, out = self.check_at(repo, merged)
            self.assertEqual(code, 1, out)
            self.assertIn("[1.5.0] added ['### Added: - API two.']", out)
            code, out = self.check_at(repo, "feature")  # the branch itself only adds an [Unreleased] entry
            self.assertEqual(code, 0, out)

    def test_package_check_compares_the_unity_version_with_the_merge_base(self):
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write("docs/notes.md", "notes\n")
            repo.commit("docs")
            sh("git", "switch", "-q", "develop", cwd=repo.root)
            repo.write(r.PACKAGE_JSON, json.dumps({"name": "com.kwanjoong.nope", "version": "1.4.1", "unity": "2023.1"}))
            repo.commit("approved: raise the minimum Unity version")
            for ref in ("feature", merge_into(repo, "develop", "feature")):
                sh("git", "switch", "-q", "--detach", ref, cwd=repo.root)
                code, out = quiet(r.main, ["package-check", "--skip-npm", "--base-ref", "develop"])
                self.assertEqual(code, 0, out)  # before #136: "minimum Unity version changed (2023.1 -> 2022.3)"
            sh("git", "switch", "-q", "feature", cwd=repo.root)
            repo.write(r.PACKAGE_JSON, json.dumps({"name": "com.kwanjoong.nope", "version": "1.4.1", "unity": "6000.0"}))
            repo.commit("raise it again, unapproved")
            code, out = quiet(r.main, ["package-check", "--skip-npm", "--base-ref", "develop"])
            self.assertEqual(code, 1, out)
            self.assertIn("minimum Unity version changed (2022.3 -> 6000.0)", out)

    def test_unrelated_histories_fail_closed(self):
        with TempRepo() as repo:
            sh("git", "switch", "-q", "--orphan", "other", cwd=repo.root)
            repo.write("x.txt", "x\n")
            repo.commit("unrelated")
            code, out = quiet(r.main, FEATURE_CHECK)
            self.assertEqual(code, 1, out)
            self.assertIn("have no common commit", out)

    def test_a_base_ref_that_does_not_exist_says_so(self):
        with TempRepo() as repo:
            code, out = quiet(r.main, ["pr-check", "--base-ref", "origin/no-such-branch", "--target", "develop",
                                       "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertIn("origin/no-such-branch does not name a commit in this clone", out)

    # Several merge bases (#138 reviews). In CI, HEAD is GitHub's merge commit, whose first parent is the commit
    # of develop it was merged into; a stale one can have a second merge base with today's develop, a commit
    # that the PR already contained and that reached develop another way since.

    def test_pr_that_merged_main_is_measured_from_the_commit_github_merged_it_into(self):
        # Fable's case: the PR merged main (release commit R) and changes Runtime/ without a CHANGELOG entry. Its
        # merge ref was computed against develop D1, before the back-merge. Against today's develop, it has two
        # merge bases, D1 and R; git alone took R (the newer), where develop's own [Unreleased] entry counted as
        # the PR's entry, and the check passed.
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            d0 = rev(repo)
            cut_log = (repo.root / r.CHANGELOG).read_text()
            with dated("2030-01-01T00:00:00 +0000"):  # develop after the release cut: an entry of another PR
                repo.write(r.CHANGELOG, cut_log.replace("- API one.\n", "- API one.\n\n### Fixed\n- Fix two.\n", 1))
                repo.commit("another PR: Fix two")
                d1 = rev(repo)
            with dated("2030-01-02T00:00:00 +0000"):  # the release, cut at d0
                sh("git", "switch", "-q", "--detach", d0, cwd=repo.root)
                release_on_main(repo)
                released = rev(repo, "main")
            main_log = subprocess.run(["git", "show", "main:" + r.CHANGELOG], cwd=repo.root, check=True,
                                      stdout=subprocess.PIPE, text=True).stdout
            # Both merges of main below resolve the CHANGELOG as they should: Fix two stays unreleased.
            resolved = {r.CHANGELOG: main_log.replace("## [Unreleased]\n\n## [1.5.0]",
                                                      "## [Unreleased]\n\n### Fixed\n- Fix two.\n\n## [1.5.0]", 1)}
            with dated("2030-01-03T00:00:00 +0000"):
                sh("git", "switch", "-q", "-c", "feature", d1, cwd=repo.root)
                merge_resolved(repo, "main", resolved)
                repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
                repo.commit("feature: a Runtime change, no CHANGELOG entry")
                stale_merge = merge_into(repo, d1, "feature")
            with dated("2030-01-04T00:00:00 +0000"):  # the back-merge reaches develop
                sh("git", "switch", "-q", "develop", cwd=repo.root)
                merge_resolved(repo, "main", resolved)
            self.assertEqual(sorted(git_out(repo, "merge-base", "--all", stale_merge, "develop")), sorted([d1, released]))
            self.assertEqual(git_out(repo, "merge-base", stale_merge, "develop"), [released])  # what git alone takes
            sh("git", "switch", "-q", "--detach", stale_merge, cwd=repo.root)
            self.assertEqual(r.merge_base("develop"), d1)
            code, out = quiet(r.main, FEATURE_CHECK + ["--base-ref", released])  # measured from R, it passed
            self.assertEqual(code, 0, out)
            code, out = self.check_at(repo, stale_merge)
            self.assertEqual(code, 1, out)
            self.assertIn("develop at the merge base {}".format(d1[:7]), out)
            self.assertIn("must not change package.json version (1.4.1 -> 1.5.0)", out)
            fresh_merge = merge_into(repo, "develop", "feature")
            self.assertIsNotNone(fresh_merge)
            code, out = self.check_at(repo, fresh_merge)
            self.assertEqual(code, 1, out)
            self.assertIn("does not add an entry under '## [Unreleased]'", out)

    def test_stacked_pr_whose_base_pr_merged_later(self):
        # Neon's case: PR A was cut before the release. PR B is stacked on A; its merge ref was computed against
        # develop D1 (after the release and its back-merge); then A merged (D2 = D1 + A). The stale merge ref and
        # D2 have two merge bases, D1 and A, and git alone took A (the newer): an honest B failed for "changing"
        # the version back (A has 1.4.1), and a B that reverts the release passed.
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            d0 = rev(repo)
            with dated("2030-01-01T00:00:00 +0000"):
                release_on_main(repo)
                sh("git", "merge", "-q", "--no-ff", "--no-edit", "main", cwd=repo.root)  # the back-merge
                d1 = rev(repo)
            with dated("2030-01-02T00:00:00 +0000"):
                sh("git", "switch", "-q", "-c", "a", d0, cwd=repo.root)
                repo.write("docs/a.md", "a\n")
                repo.commit("PR A: docs")
                a = rev(repo)
            with dated("2030-01-03T00:00:00 +0000"):
                sh("git", "switch", "-q", "-c", "feature", a, cwd=repo.root)  # honest B: docs only
                repo.write("docs/b.md", "b\n")
                repo.commit("PR B: docs")
                honest = merge_into(repo, d1, "feature")
                sh("git", "switch", "-q", "-c", "revert", a, cwd=repo.root)  # B that merges D1, then undoes the release
                sh("git", "merge", "-q", "--no-ff", "--no-edit", d1, cwd=repo.root)
                sh("git", "checkout", "-q", d0, "--", r.CHANGELOG, r.PACKAGE_JSON, cwd=repo.root)
                repo.commit("PR B: back to 1.4.1")
                reverting = merge_into(repo, d1, "revert")
            with dated("2030-01-04T00:00:00 +0000"):  # A merges
                sh("git", "switch", "-q", "develop", cwd=repo.root)
                sh("git", "merge", "-q", "--no-ff", "--no-edit", "a", cwd=repo.root)
            for merge_ref in (honest, reverting):
                self.assertEqual(sorted(git_out(repo, "merge-base", "--all", merge_ref, "develop")), sorted([d1, a]))
                self.assertEqual(git_out(repo, "merge-base", merge_ref, "develop"), [a])  # what git alone takes
            code, out = self.check_at(repo, honest)
            self.assertEqual(code, 0, out)  # measured from A: "1.4.1 -> 1.5.0" and "[1.5.0]" added
            code, out = self.check_at(repo, "feature")
            self.assertEqual(code, 0, out)
            # The reverting B fails on its merge ref (first parent D1) and on its branch tip, whose merge bases are
            # also D1 and A, through the first-parent history of develop (D2's first parent is D1).
            for ref in (reverting, "revert"):
                code, out = self.check_at(repo, ref)
                self.assertEqual(code, 1, "{}: {}".format(ref, out))
                self.assertIn("must not change package.json version (1.5.0 -> 1.4.1)", out)
                self.assertIn("must not add or remove released CHANGELOG sections ([1.5.0])", out)

    def test_merge_bases_that_nothing_picks_fail_closed(self):
        with TempRepo() as repo:
            d0 = rev(repo)
            with dated("2030-01-01T00:00:00 +0000"):
                for name in ("x", "y", "z"):
                    sh("git", "switch", "-q", "-c", name, d0, cwd=repo.root)
                    repo.write("docs/{}.md".format(name), name + "\n")
                    repo.commit(name)
                x, y = rev(repo, "x"), rev(repo, "y")
                sh("git", "switch", "-q", "x", cwd=repo.root)
                sh("git", "merge", "-q", "--no-ff", "--no-edit", "y", cwd=repo.root)
                sh("git", "switch", "-q", "develop", cwd=repo.root)  # develop: d0, z, then x and y on the side
                sh("git", "merge", "-q", "--no-ff", "--no-edit", "z", cwd=repo.root)
                sh("git", "merge", "-q", "--no-ff", "--no-edit", "x", cwd=repo.root)
                sh("git", "switch", "-q", "-c", "feature", "y", cwd=repo.root)  # criss-cross: y, then x merged
                sh("git", "merge", "-q", "--no-ff", "--no-edit", x, cwd=repo.root)
                repo.write("docs/f.md", "f\n")
                repo.commit("feature")
            self.assertEqual(sorted(git_out(repo, "merge-base", "--all", "HEAD", "develop")), sorted([x, y]))
            code, out = quiet(r.main, FEATURE_CHECK)
            self.assertEqual(code, 1, out)
            self.assertIn("have 2 merge bases", out)

    def test_changed_date_of_a_released_heading_fails_and_passes_with_the_label(self):
        # Fable's finding 3 (older than #136): only the bullets were compared, so a new date passed.
        for new in ("## [1.4.0] - 2025-06-25", "## [1.4.0]"):
            def redate(repo, new=new):
                log = (repo.root / r.CHANGELOG).read_text()
                repo.write(r.CHANGELOG, log.replace("## [1.4.0] - 2025-06-24", new, 1))
            with self.subTest(new), TempRepo() as repo:
                stale_merge, fresh_merge = self.stale(repo, redate)
                self.assertIsNotNone(fresh_merge)
                for ref in ("feature", stale_merge, fresh_merge):
                    code, out = self.check_at(repo, ref)
                    self.assertEqual(code, 1, out)
                    self.assertIn("[1.4.0] added ['heading date {}'], removed ['heading date 2025-06-24']".format(
                        new[len("## [1.4.0] - "):] or "(none)"), out)
                    code, out = self.check_at(repo, ref, ["--allow-released-edits"])
                    self.assertEqual(code, 0, out)

    def test_prepare_refuses_a_changed_date_of_a_released_heading(self):
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("## [1.4.1] - 2025-08-06", "## [1.4.1] - 2025-08-07", 1))
            repo.commit("redate [1.4.1]")
            code, out = quiet(r.main, ["prepare", "--version", "1.5.0", "--date", "2026-12-24", "--no-remote",
                                       "--main-ref", "origin/main"])
            self.assertEqual(code, 1, out)
            self.assertIn("released CHANGELOG sections differ from origin/main: [1.4.1] added ['heading date 2025-08-07']",
                          out)


BACK_MERGE_SCRIPT = str(Path(__file__).resolve().parent / "back-merge-branch.sh")


class BackMergeBranchTests(unittest.TestCase):
    """#136 item 2: the back-merge PR's head is a commit of its own, so its checks come from its own runs."""

    def run_script(self, repo, tag, sha):
        return subprocess.run(["bash", BACK_MERGE_SCRIPT, tag, sha], cwd=repo.root, stdout=subprocess.PIPE,
                              stderr=subprocess.STDOUT, text=True)

    def remote_head(self, repo, branch):
        out = subprocess.run(["git", "ls-remote", "--heads", "origin", "refs/heads/" + branch], cwd=repo.root,
                             check=True, stdout=subprocess.PIPE, text=True).stdout.split()
        return out[0] if out else None

    def with_origin(self, repo):
        origin = repo.root.parent / (repo.root.name + "-origin.git")
        sh("git", "init", "-q", "--bare", str(origin), cwd=repo.root)
        sh("git", "remote", "add", "origin", str(origin), cwd=repo.root)
        sh("git", "push", "-q", "origin", "develop", "main", cwd=repo.root)
        return origin

    def test_branch_gets_a_back_merge_commit_on_top_of_the_release(self):
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            release_on_main(repo)
            self.with_origin(repo)
            released = rev(repo, "main")
            res = self.run_script(repo, "v1.5.0", "main")
            self.assertEqual(res.returncode, 0, res.stdout)
            head = self.remote_head(repo, "back-merge/v1.5.0")
            sh("git", "fetch", "-q", "origin", "back-merge/v1.5.0", cwd=repo.root)
            self.assertNotEqual(head, released)                            # not main's commit: no inherited checks
            self.assertEqual(rev(repo, head + "^"), released)              # on top of the released commit
            self.assertEqual(rev(repo, head + "^{tree}"), rev(repo, "main^{tree}"))  # with the released tree
            # Re-run: the branch is reused, not moved.
            res = self.run_script(repo, "v1.5.0", released)
            self.assertEqual(res.returncode, 0, res.stdout)
            self.assertIn("reusing it", res.stdout)
            self.assertEqual(self.remote_head(repo, "back-merge/v1.5.0"), head)

    def test_branch_made_by_the_old_job_gets_the_commit_and_a_foreign_branch_fails(self):
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            release_on_main(repo)
            self.with_origin(repo)
            released = rev(repo, "main")
            sh("git", "push", "-q", "origin", "main:refs/heads/back-merge/v1.5.0", cwd=repo.root)  # the old job
            res = self.run_script(repo, "v1.5.0", released)
            self.assertEqual(res.returncode, 0, res.stdout)
            self.assertIn("is the released commit itself", res.stdout)
            head = self.remote_head(repo, "back-merge/v1.5.0")
            sh("git", "fetch", "-q", "origin", "back-merge/v1.5.0", cwd=repo.root)
            self.assertEqual(rev(repo, head + "^"), released)
            sh("git", "push", "-q", "-f", "origin", "develop:refs/heads/back-merge/v1.5.0", cwd=repo.root)
            res = self.run_script(repo, "v1.5.0", released)
            self.assertEqual(res.returncode, 1, res.stdout)
            self.assertIn("exists but does not contain", res.stdout)

    def test_a_local_ref_named_like_the_remote_branch_does_not_shadow_it(self):
        # Neon's nit: the script reads refs/remotes/origin/<branch> in full; 'origin/back-merge/v1.5.0' alone would
        # name a local branch of that name first.
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            release_on_main(repo)
            self.with_origin(repo)
            released = rev(repo, "main")
            sh("git", "push", "-q", "origin", "main:refs/heads/back-merge/v1.5.0", cwd=repo.root)  # the old job
            sh("git", "branch", "origin/back-merge/v1.5.0", "develop", cwd=repo.root)  # a stray local branch
            res = self.run_script(repo, "v1.5.0", released)
            self.assertEqual(res.returncode, 0, res.stdout)
            self.assertIn("is the released commit itself", res.stdout)
            head = self.remote_head(repo, "back-merge/v1.5.0")
            self.assertEqual(rev(repo, head + "^"), released)

    def test_release_rules_on_the_back_merge_pr(self):
        # What the back-merge PR's own Release rules run sees: the new branch merged into develop.
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            release_on_main(repo)
            self.with_origin(repo)
            self.assertEqual(self.run_script(repo, "v1.5.0", "main").returncode, 0)
            sh("git", "fetch", "-q", "origin", "back-merge/v1.5.0:back-merge/v1.5.0", cwd=repo.root)
            args = ["pr-check", "--base-ref", "develop", "--target", "develop", "--head-branch", "back-merge/v1.5.0",
                    "--released-ref", "main", "--no-remote"]
            merge_into(repo, "develop", "back-merge/v1.5.0")
            code, out = quiet(r.main, args)
            self.assertEqual(code, 0, out)
            # develop got an entry under the released heading after the cut: it slides, and the check fails.
            sh("git", "switch", "-q", "develop", cwd=repo.root)
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("- API one.\n", "- API one.\n- API two.\n", 1))
            repo.commit("feature after the cut: API two")
            merge_into(repo, "develop", "back-merge/v1.5.0")
            code, out = quiet(r.main, args)
            self.assertEqual(code, 1, out)
            self.assertIn("released section [1.5.0] has lines that main lacks: ['- API two.']", out)

    def test_publish_workflow_uses_the_script(self):
        text = (Path(__file__).resolve().parents[1] / "workflows" / "release-publish.yml").read_text(encoding="utf-8")
        self.assertIn('.github/scripts/back-merge-branch.sh "$TAG" "$GITHUB_SHA"', text)
        self.assertNotIn('git push origin "$GITHUB_SHA:refs/heads/$branch"', text)


# ---------------------------------------------------------------------------- package-gate.yml triggers

GATE_YML = Path(__file__).resolve().parents[1] / "workflows" / "package-gate.yml"
REQUIRED = {  # exact names of required checks (branch protection); they must never change
    "package-content": "Package content (.meta, artifacts, package.json, npm pack)",
    "release-rules": "Release rules (CHANGELOG / version)",
    "release-tooling": "Release tooling tests + dry run",
}
CHECK_OF_JOB = {"package-content": "package", "release-rules": "rules", "release-tooling": "tooling"}


def folded_values(text):
    """{(job, key): value} for the '>-' scalars of package-gate.yml, folded into one line as YAML does.

    Every line of those scalars has the same indentation in the file, so folding is joining the lines with
    spaces (the test fails if that stops being true).
    """
    out, section, lines = {}, None, text.split("\n")
    for i, line in enumerate(lines):
        m = re.match(r"^  ([a-z-]+):\s*$", line)
        if m:
            section = m.group(1)
        m = re.match(r"^(\s+)(name|if): >-\s*$", line)
        if not m:
            continue
        body, indent = [], None
        for nxt in lines[i + 1:]:
            if not nxt.strip() or len(nxt) - len(nxt.lstrip()) <= len(m.group(1)):
                break
            indent = indent if indent is not None else len(nxt) - len(nxt.lstrip())
            assert len(nxt) - len(nxt.lstrip()) == indent, "more-indented line would not fold: " + nxt
            body.append(nxt.strip())
        out[(section, m.group(2))] = " ".join(body)
    return out


def gh_eval(expr, ctx):
    """Evaluate a GitHub Actions expression (the subset package-gate.yml uses) against {'github': .., 'needs': ..}."""
    def get(path):
        cur = ctx
        for part in path.split("."):
            cur = cur.get(part) if isinstance(cur, dict) else None
        return "" if cur is None and path.startswith("needs.") else cur  # an unset output is ''
    parts = re.split(r"('[^']*')", expr)
    for i in range(0, len(parts), 2):  # code, not string literals
        code = parts[i].replace("&&", " and ").replace("||", " or ").replace("!=", " NE ")
        code = code.replace("!", " not ").replace(" NE ", " != ")
        parts[i] = re.sub(r"\b(?:github|needs)(?:\.[A-Za-z_]+)+", lambda m: "get({!r})".format(m.group(0)), code)
    return eval("".join(parts), {"__builtins__": {}}, {"get": get})  # noqa: S307 (our own workflow file)


def gh_render(template, ctx):
    return re.sub(r"\$\{\{(.*?)\}\}", lambda m: str(gh_eval(m.group(1), ctx)), template)


def gate_ctx(event_name, count, action=None, state="open", label=None, head="h" * 40, number=42):
    github = {"event_name": event_name, "sha": "s" * 40, "ref": "refs/heads/develop", "run_id": 99, "event": {}}
    if event_name == "pull_request":
        github["event"] = {"action": action, "pull_request": {"state": state, "number": number, "head": {"sha": head}}}
        if label:
            github["event"]["label"] = {"name": label}
        if action == "edited":
            github["event"]["changes"] = {"base": {"ref": {"from": "develop"}}}
    return {"github": github, "needs": {"prs": {"outputs": {"count": count}}}}


class GateTriggerTests(unittest.TestCase):
    """#149 items 1 and 2: which runs judge what, and under which name.

    In the merge box, the newest run of the workflow on a commit replaces the older ones for every PR whose head
    is that commit, whichever PR or push started it. So whether a job runs may depend on nothing but the event
    name and the number of open PRs on the commit (`needs.prs.outputs.count`, from the API), and when it runs,
    it judges all of those PRs.
    """

    LABELS = ("skip-changelog", "released-changelog-edit", "breaking-change", "needs-approval", "risk:high",
              "fallback-review", "documentation", "some-new-label")

    def setUp(self):
        self.text = GATE_YML.read_text(encoding="utf-8")
        self.values = folded_values(self.text)
        self.types = re.search(r"types: \[([^\]]*)\]", self.text).group(1).split(", ")

    def events(self):
        """(description, context, jobs that must run) for every event this workflow gets."""
        for count in ("0", "1", "2"):
            for name in ("push", "workflow_dispatch"):
                yield ("{} count={}".format(name, count), gate_ctx(name, count),
                       set(REQUIRED) if count != "0" else {"package-content", "release-tooling"})
            for action in self.types:
                for state in ("open", "closed"):
                    for label in self.LABELS if action in ("labeled", "unlabeled") else (None,):
                        yield ("{} {} on a {} PR, count={}".format(action, label or "", state, count),
                               gate_ctx("pull_request", count, action, state, label),
                               set(REQUIRED) if count != "0" else set())

    def test_each_job_runs_exactly_when_it_carries_its_required_name(self):
        for event, ctx, runs in self.events():
            for job, required in REQUIRED.items():
                with self.subTest(event=event, job=job):
                    runs_now = bool(gh_eval(self.values[(job, "if")].strip()[3:-2], ctx))
                    name = gh_render(self.values[(job, "name")], ctx)
                    self.assertEqual(runs_now, job in runs)
                    if runs_now:
                        self.assertEqual(name, required)
                    else:
                        self.assertNotEqual(name, required)  # a skip must never pass for the required check
                        self.assertTrue(name.endswith(": no open PR on this commit"), name)

    def test_a_skipped_job_is_not_named_after_its_required_check(self):
        # GitHub does not evaluate the name of a skipped job: its check run is named after the expression text
        # (seen in #136 on the idle runs of #138). That text must not be a required name, so the name has to be an
        # expression and not the required name itself, which is the old trap (the static name of #135's skip).
        for job, required in REQUIRED.items():
            with self.subTest(job=job):
                raw = self.values[(job, "name")].strip()
                self.assertTrue(raw.startswith("${{") and raw.endswith("}}"), raw)
                self.assertNotIn(raw[3:-2].strip(), REQUIRED.values())
                self.assertIn("needs.prs.outputs.count", raw)  # not known before `prs` ends: never evaluated early

    def test_the_run_takes_nothing_from_the_event_but_its_commit(self):
        # #149 item 2: a label on a closed PR made the run skip (state closed) and hid the checks of an open PR
        # with the same head; item 1: the base of the event decided the target. Now the state, labels and base
        # come from the API (job prs), so the event itself may be read for its name, commit and number only.
        used = set(re.findall(r"github\.(?:event\.[a-z_.]+|base_ref|head_ref)", self.text))
        self.assertEqual(used, {"github.event.pull_request.head.sha", "github.event.pull_request.number"})
        for (job, key), value in self.values.items():
            with self.subTest(job=job, key=key):
                self.assertEqual(set(re.findall(r"\b(?:github|needs)(?:\.[A-Za-z_]+)+", value)) -
                                 {"github.event_name", "needs.prs.outputs.count"}, set())
        for event, ctx, runs in self.events():  # the state and the label of the event change nothing
            with self.subTest(event=event):
                ctx["github"]["event"].get("pull_request", {})["state"] = "open"
                ctx["github"]["event"].pop("label", None)
                self.assertEqual({job for job in REQUIRED if gh_eval(self.values[(job, "if")].strip()[3:-2], ctx)},
                                 runs)

    def test_runs_on_one_commit_share_one_concurrency_group(self):
        group = re.search(r"^  group: (.*)$", self.text, re.M).group(1)
        same = {gh_render(group, gate_ctx("pull_request", "1", action, number=n)) for action in self.types
                for n in (41, 42)}
        self.assertEqual(same, {"package-gate-" + "h" * 40})  # two PRs with the same head: one group
        self.assertEqual(gh_render(group, gate_ctx("push", "1")), "package-gate-" + "s" * 40)
        self.assertIn("cancel-in-progress: true", self.text)

    def test_triggers_and_required_names(self):
        self.assertEqual(self.types, ["opened", "synchronize", "reopened", "edited", "labeled", "unlabeled", "closed"])
        self.assertIn("  pull-requests: read", self.text)
        for name in REQUIRED.values():
            self.assertEqual(self.text.count("'{}'".format(name)), 1, name)
        jobs = re.split(r"^  (?=[a-z-]+:\s*$)", self.text.split("\njobs:\n", 1)[1], flags=re.M)
        jobs = {j.split(":", 1)[0]: j for j in jobs if j.strip()}
        self.assertEqual(set(jobs), set(REQUIRED) | {"prs"})
        self.assertIn("release.py gate-prs", jobs["prs"])
        for job, check in CHECK_OF_JOB.items():
            with self.subTest(job=job):
                self.assertIn("needs: prs", jobs[job])
                self.assertIn("release.py gate --check {} ".format(check), jobs[job])

    def test_closing_one_of_two_prs_judges_the_other_again(self):
        # #158 item 1 (Fable's finding 1 on #152): sandbox PR 51 into main and PR 42 into develop had one head; #51
        # failed Release rules, so both were red. Closing #51 started no run, and #42 stayed red until its next
        # event. Now closing (or merging) a PR runs the gate: with another open PR on the commit, the three required
        # jobs judge it under their required names; with none left, they are skipped under other names.
        self.assertIn("closed", self.types)
        for count, runs in (("1", set(REQUIRED)), ("2", set(REQUIRED)), ("0", set())):
            ctx = gate_ctx("pull_request", count, "closed", "closed")
            for job, required in REQUIRED.items():
                with self.subTest(count=count, job=job):
                    self.assertEqual(bool(gh_eval(self.values[(job, "if")].strip()[3:-2], ctx)), job in runs)
                    name = gh_render(self.values[(job, "name")], ctx)
                    self.assertEqual(name == required, job in runs, name)


# ---------------------------------------------------------------------------- gate-prs and gate (#149)

def api_pr(number, head="h" * 40, base="develop", state="open", repo="me/repo", labels=(), head_ref="feature"):
    return {"number": number, "state": state, "labels": [{"name": n} for n in labels],
            "base": {"ref": base}, "head": {"sha": head, "ref": head_ref, "repo": repo and {"full_name": repo}}}


class GatePrsTests(unittest.TestCase):
    def test_open_prs_on_the_commit_with_their_base_labels_and_fork(self):
        listed = [api_pr(1, labels=("skip-changelog", "a-label")), api_pr(2, base="main", repo="other/fork"),
                  api_pr(3, state="closed"), api_pr(4, head="x" * 40), api_pr(5, base="feature-x"),
                  api_pr(6, repo=None)]
        retargeted = api_pr(1, base="main", labels=("skip-changelog", "a-label"))  # fetched on its own, later
        with tempfile.TemporaryDirectory() as tmp:
            pulls, output = Path(tmp) / "pulls.json", Path(tmp) / "output"
            # As the workflow writes it: one array per page, then the event's PR on its own.
            pulls.write_text(json.dumps(listed[:3], indent=2) + json.dumps(listed[3:]) + "\n" +
                             json.dumps(retargeted, indent=2) + "\n", encoding="utf-8")
            code, out = quiet(r.main, ["gate-prs", "--head-sha", "h" * 40, "--repo", "me/repo", "--pulls", str(pulls),
                                       "--github-output", str(output)])
            self.assertEqual(code, 0, out)
            lines = output.read_text(encoding="utf-8").splitlines()
        self.assertEqual(lines[1], "count=3")
        self.assertEqual(json.loads(lines[0][len("prs="):]), [
            {"number": 1, "base": "main", "head_ref": "feature", "fork": False, "labels": ["a-label", "skip-changelog"]},
            {"number": 2, "base": "main", "head_ref": "feature", "fork": True, "labels": []},
            {"number": 6, "base": "develop", "head_ref": "feature", "fork": True, "labels": []}])
        self.assertIn("3 open PR(s) into develop or main with head hhhhhhh", out)

    def test_no_open_pr_on_the_commit(self):
        with tempfile.TemporaryDirectory() as tmp:
            pulls, output = Path(tmp) / "pulls.json", Path(tmp) / "output"
            pulls.write_text("[]\n" + json.dumps(api_pr(7, state="closed")), encoding="utf-8")
            code, out = quiet(r.main, ["gate-prs", "--head-sha", "h" * 40, "--repo", "me/repo", "--pulls", str(pulls),
                                       "--github-output", str(output)])
            self.assertEqual(code, 0, out)
            self.assertEqual(output.read_text(encoding="utf-8"), "prs=[]\ncount=0\n")

    def test_a_closed_pr_that_the_list_still_shows_open_is_left_out(self):
        # #158 item 1: the run of a `closed` event also fetches the closed PR on its own, after the list. If the list
        # lags and still shows it open, the newer copy wins: only the PRs still open on the commit are judged.
        with tempfile.TemporaryDirectory() as tmp:
            pulls, output = Path(tmp) / "pulls.json", Path(tmp) / "output"
            pulls.write_text(json.dumps([api_pr(42), api_pr(51, base="main")]) + "\n"
                             + json.dumps(api_pr(51, base="main", state="closed")), encoding="utf-8")
            code, out = quiet(r.main, ["gate-prs", "--head-sha", "h" * 40, "--repo", "me/repo", "--pulls", str(pulls),
                                       "--github-output", str(output)])
            self.assertEqual(code, 0, out)
            lines = output.read_text(encoding="utf-8").splitlines()
        self.assertEqual(lines[1], "count=1")
        self.assertEqual([pr["number"] for pr in json.loads(lines[0][len("prs="):])], [42])

    def test_an_empty_or_unreadable_list_fails_closed(self):
        # #158 item 7 (Neon's nit on #152): the API prints [] when no PR is open, so an empty file means the listing
        # printed nothing. It read as "no open PR" (count=0), which skips the required checks. Now it fails the job,
        # and so does anything that is not a list of PRs: the required checks then wait (fails closed).
        cases = {"": "is empty", "\n": "is empty", " \t\n": "is empty", "[] trailing": "is not JSON",
                 '{"message": "Bad credentials", "status": "401"}': "is not a pull request",
                 '[{"number": "7"}]': "is not a pull request", "[1]": "is not a pull request",
                 "null": "is not a pull request"}
        for text, why in cases.items():
            with self.subTest(text=text), tempfile.TemporaryDirectory() as tmp:
                pulls, output = Path(tmp) / "pulls.json", Path(tmp) / "output"
                pulls.write_text(text, encoding="utf-8")
                code, out = quiet(r.main, ["gate-prs", "--head-sha", "h" * 40, "--repo", "me/repo", "--pulls",
                                           str(pulls), "--github-output", str(output)])
                self.assertEqual(code, 1, out)
                self.assertIn(why, out)
                self.assertFalse(output.exists(), "no count=0 for the jobs")
        self.assertEqual(r.json_stream("[]\n"), [])
        self.assertEqual(r.json_stream("[]\n[]"), [])

    def test_the_event_pr_alone_is_not_the_list(self):
        # The review of #240 (non-blocking 2): a listing that printed nothing with exit 0, then the PR the workflow
        # appends, is not empty, but it is not the list of open PRs: the other PRs on the commit would not be judged.
        listed = [api_pr(42), api_pr(43)]
        for text, count in ((json.dumps(api_pr(42)), 1), (json.dumps(api_pr(42)) + "\n" + json.dumps(api_pr(43)), 2)):
            with self.subTest(text=text), tempfile.TemporaryDirectory() as tmp:
                pulls, output = Path(tmp) / "pulls.json", Path(tmp) / "output"
                pulls.write_text(text, encoding="utf-8")
                code, out = quiet(r.main, ["gate-prs", "--head-sha", "h" * 40, "--repo", "me/repo", "--pulls",
                                           str(pulls), "--github-output", str(output)])
                self.assertEqual(code, 1, out)
                self.assertIn("the list of pull requests has no list of the open pull requests, only {} pull request(s) "
                              "fetched on their own".format(count), out)
                self.assertFalse(output.exists(), "no count for the jobs")
        for text in ("[]\n" + json.dumps(api_pr(42)), json.dumps(listed) + "\n" + json.dumps(api_pr(42))):
            with self.subTest(text=text), tempfile.TemporaryDirectory() as tmp:  # with the listing's array: as before
                pulls, output = Path(tmp) / "pulls.json", Path(tmp) / "output"
                pulls.write_text(text, encoding="utf-8")
                code, out = quiet(r.main, ["gate-prs", "--head-sha", "h" * 40, "--repo", "me/repo", "--pulls",
                                           str(pulls), "--github-output", str(output)])
                self.assertEqual(code, 0, out)
        # An error object alone keeps its own message (gate_prs judges the entries first).
        with tempfile.TemporaryDirectory() as tmp:
            pulls = Path(tmp) / "pulls.json"
            pulls.write_text('{"message": "Bad credentials", "status": "401"}', encoding="utf-8")
            code, out = quiet(r.main, ["gate-prs", "--head-sha", "h" * 40, "--repo", "me/repo", "--pulls", str(pulls)])
        self.assertEqual(code, 1, out)
        self.assertIn("is not a pull request", out)
        self.assertNotIn("has no list", out)

    def test_gate_refuses_prs_that_gate_prs_would_not_write(self):
        # The review of #243: cmd_gate checked the keys only. It now checks --prs as check_ratchet.py's read_prs does:
        # a whole number (not a JSON true or false), a gate base, a branch name, a fork flag and label names.
        good = gate_pr(1, "develop", "feature", labels=("skip-changelog",))
        cases = {"number true": dict(good, number=True), "number false": dict(good, number=False),
                 "number as text": dict(good, number="1"), "labels not names": dict(good, labels=[1]),
                 "labels a string": dict(good, labels="skip-changelog"), "fork as text": dict(good, fork="false"),
                 "another base": dict(good, base="feature-x"), "head_ref a number": dict(good, head_ref=7),
                 "an entry that is no object": 7, "a key missing": {k: v for k, v in good.items() if k != "fork"}}
        for name, entry in cases.items():
            with self.subTest(name), TempRepo() as repo:
                head = rev(repo)
                code, out = quiet(r.main, ["gate", "--check", "rules", "--event", "pull_request", "--head-sha", head,
                                           "--prs", json.dumps([entry]), "--no-remote"])
                self.assertEqual(code, 1, out)
                self.assertIn("--prs is not the list that gate-prs writes", out)
                self.assertNotIn("judging", out)
        self.assertTrue(r.is_gate_prs_output([good, gate_pr(2, "main", "release/v1.7.0", fork=True)]))
        self.assertTrue(r.is_gate_prs_output([]))  # cmd_gate then says there is nothing to judge


RELEASE_PY = Path(__file__).resolve().parent / "release.py"
BINARY_CHECK_PY = RELEASE_PY.parent / "check_analyzer_binary.py"
CS_SOURCE_PY = RELEASE_PY.parent / "cs_source.py"


def gate_pr(number, base="develop", head_ref="feature", labels=(), fork=False):
    return {"number": number, "base": base, "head_ref": head_ref, "fork": fork, "labels": sorted(labels)}


class GateTests(unittest.TestCase):
    """#149 items 1 and 2: a run judges every open PR on its commit, each with the base and labels the API gives
    (gate-prs), on a fresh merge into the current tip of its base, and fails if any of them fails."""

    def setUp(self):
        self.repo = TempRepo()
        self.addCleanup(self.repo.tmp.cleanup)
        self.origin = tempfile.TemporaryDirectory()
        self.addCleanup(self.origin.cleanup)
        repo = self.repo
        repo.write(".gitignore", "__pycache__/\n")
        repo.write(".github/scripts/release.py", RELEASE_PY.read_text(encoding="utf-8"))
        # release.py imports the package-wide binary check (#146), so the two files travel together.
        repo.write(".github/scripts/check_analyzer_binary.py", BINARY_CHECK_PY.read_text(encoding="utf-8"))
        # And the source gates' lexer, which reads the package's C# for linker attributes (#83).
        repo.write(".github/scripts/cs_source.py", CS_SOURCE_PY.read_text(encoding="utf-8"))
        repo.write(".github/scripts/test_release.py", "print('stub tests: OK')\n")
        repo.write("scripts/ci/test-set-unity-secrets.sh", "echo 'stub secrets tests: OK'\n")
        repo.commit("tooling")
        sh("git", "branch", "-f", "main", "develop", cwd=repo.root)
        sh("git", "init", "-q", "--bare", self.origin.name, cwd=repo.root)
        sh("git", "remote", "add", "origin", self.origin.name, cwd=repo.root)
        sh("git", "push", "-q", "--tags", "origin", "develop", "main", cwd=repo.root)
        sh("git", "fetch", "-q", "origin", cwd=repo.root)

    def branch(self, name, edit, start="develop"):
        """A PR branch from `start` with one commit made by edit(repo); returns its head. Leaves develop checked out."""
        sh("git", "switch", "-q", "-c", name, start, cwd=self.repo.root)
        edit(self.repo)
        self.repo.commit(name)
        head = rev(self.repo)
        sh("git", "switch", "-q", "develop", cwd=self.repo.root)
        return head

    def push_develop(self, edit, msg="develop moves on"):
        edit(self.repo)
        self.repo.commit(msg)
        sh("git", "push", "-q", "origin", "develop", cwd=self.repo.root)
        return rev(self.repo)

    def gate(self, check, head, prs, event="pull_request", extra=("--no-remote", "--skip-npm")):
        res = subprocess.run([sys.executable, ".github/scripts/release.py", "gate", "--check", check, "--event", event,
                              "--head-sha", head, "--prs", prs if isinstance(prs, str) else json.dumps(prs)]
                             + list(extra), cwd=self.repo.root, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                             text=True)
        return res.returncode, res.stdout

    @staticmethod
    def docs(repo):
        repo.write("docs/feature.md", "feature\n")

    def test_every_open_pr_on_the_commit_is_judged_against_its_own_base(self):
        # Item 1: a PR retargeted from develop to main is judged as a PR into main, because the base comes from
        # the API (sandbox PR 32 kept its develop result). Two open PRs on one commit: both are judged.
        head = self.branch("feature", self.docs)
        code, out = self.gate("rules", head, [gate_pr(1)])
        self.assertEqual(code, 0, out)
        self.assertIn("PR #1 (feature -> develop): OK", out)
        for prs in ([gate_pr(1, "main")], [gate_pr(1), gate_pr(2, "main")]):
            with self.subTest(prs=prs):
                code, out = self.gate("rules", head, prs)
                self.assertEqual(code, 1, out)
                self.assertIn("PRs into main must come from a release/v<version> branch (got 'feature')", out)
                self.assertIn("Package gate::PR #{} (feature -> main): .github/scripts/release.py pr-check failed".format(
                    prs[-1]["number"]), out)
                self.assertIn("gate (rules): FAILED for PR #{} (feature -> main)".format(prs[-1]["number"]), out)

    def test_the_labels_are_the_ones_in_the_list(self):
        # Item 2: the labels come from the API (gate-prs), not from the event, so a label on another PR, an old
        # event or a re-run cannot stand in for them.
        def runtime(repo):
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
        head = self.branch("feature", runtime)
        code, out = self.gate("rules", head, [gate_pr(1)])
        self.assertEqual(code, 1, out)
        self.assertIn("does not add an entry under '## [Unreleased]'", out)
        code, out = self.gate("rules", head, [gate_pr(1, labels=["skip-changelog"])])
        self.assertEqual(code, 0, out)

        def unity(repo):
            repo.write(r.PACKAGE_JSON, json.dumps({"name": "com.kwanjoong.nope", "version": "1.4.1", "unity": "2023.1"},
                                                  indent=2) + "\n")
        head = self.branch("unity", unity)
        for labels, expected in (((), 1), (("breaking-change",), 0), (("breaking-change", "needs-approval"), 1)):
            with self.subTest(labels=labels):
                code, out = self.gate("package", head, [gate_pr(1, head_ref="unity", labels=labels)])
                self.assertEqual(code, expected, out)

    def test_released_edit_label_from_the_list(self):
        def edit(repo):
            log = (repo.root / r.CHANGELOG).read_text()
            repo.write(r.CHANGELOG, log.replace("- Combine fix.\n", "- Combine fix.\n- Another fix.\n", 1))
        head = self.branch("feature", edit)
        code, out = self.gate("rules", head, [gate_pr(1)])
        self.assertEqual(code, 1, out)
        self.assertIn("released CHANGELOG sections differ", out)
        code, out = self.gate("rules", head, [gate_pr(1, labels=["released-changelog-edit"])])
        self.assertEqual(code, 0, out)

    def test_each_pr_is_merged_into_the_current_tip_of_its_base(self):
        head = self.branch("feature", self.docs)
        tip = self.push_develop(lambda repo: repo.write("docs/other.md", "other\n"))
        sh("git", "update-ref", "refs/remotes/origin/develop", "develop~1", cwd=self.repo.root)  # a stale checkout
        code, out = self.gate("rules", head, [gate_pr(1)])
        self.assertEqual(code, 0, out)
        merged = re.search(r"judging PR #1 \(feature -> develop\) at ([0-9a-f]+)", out).group(1)
        self.assertEqual(git_out(self.repo, "rev-list", "--parents", "-n", "1", merged)[1:], [tip, head])
        self.assertNotIn("not against the tip", out)  # a fresh merge: its merge base is the tip

    def test_a_pr_that_does_not_merge_cleanly_fails_closed(self):
        head = self.branch("feature", lambda repo: repo.write("docs/x.md", "feature\n"))
        self.push_develop(lambda repo: repo.write("docs/x.md", "develop\n"))
        code, out = self.gate("package", head, [gate_pr(1)])
        self.assertEqual(code, 1, out)
        self.assertIn("PR #1 (feature -> develop): it does not merge cleanly into develop", out)
        self.assertEqual(git_out(self.repo, "status", "--porcelain"), [])

    def test_nothing_to_judge_fails_closed(self):
        head = rev(self.repo)
        for check, event in (("rules", "push"), ("package", "pull_request"), ("tooling", "pull_request")):
            with self.subTest(check=check, event=event):
                code, out = self.gate(check, head, [], event)
                self.assertEqual(code, 1, out)
                self.assertIn("no open PR into develop or main has the head {}".format(head[:7]), out)
        for prs in ("", "[{}]", "null"):  # the job that lists them failed or wrote something else
            with self.subTest(prs=prs):
                code, out = self.gate("package", head, prs, "push")
                self.assertEqual(code, 1, out)
                self.assertIn("--prs is not the list that gate-prs writes", out)

    def test_a_tree_with_changes_is_refused(self):
        self.repo.write("Packages/Unity-NOPE/Runtime/B.cs", "class B {}\n")
        code, out = self.gate("package", rev(self.repo), [], "push")
        self.assertEqual(code, 1, out)
        self.assertIn("the working tree has changes", out)

    def test_push_judges_the_commit_too_and_the_checkout_comes_back(self):
        head = self.branch("feature", self.docs)
        code, out = self.gate("package", head, [], "push")
        self.assertEqual(code, 0, out)
        self.assertIn("commit {}: OK".format(head[:7]), out)
        code, out = self.gate("package", head, [gate_pr(1)], "workflow_dispatch")
        self.assertEqual(code, 0, out)
        self.assertIn("gate (package): OK for 2 subject(s)", out)
        code, out = self.gate("rules", head, [gate_pr(1)], "push")  # Release rules judges PRs only
        self.assertIn("gate (rules): OK for 1 subject(s)", out)
        self.assertEqual(git_out(self.repo, "symbolic-ref", "--short", "HEAD"), ["develop"])

    def test_tooling_runs_the_tests_of_each_subject_and_a_dry_run(self):
        head = self.branch("feature", lambda repo: repo.write(".github/scripts/test_release.py",
                                                              "raise SystemExit('stub tests: FAILED')\n"))
        code, out = self.gate("tooling", head, [gate_pr(1)], extra=("--skip-dry-run",))
        self.assertEqual(code, 1, out)
        self.assertIn("stub tests: FAILED", out)
        self.assertIn("PR #1 (feature -> develop): .github/scripts/test_release.py failed", out)
        code, out = self.gate("tooling", rev(self.repo), [], "push", extra=())
        self.assertEqual(code, 0, out)
        self.assertIn("stub tests: OK", out)
        self.assertIn("stub secrets tests: OK", out)
        self.assertIn("## Release dry run (read-only): commit", out)
        self.assertIn("### Release notes for v1.4.1", out)
        self.assertEqual(git_out(self.repo, "status", "--porcelain"), [])

    def test_a_release_pr_waits_for_the_player_benchmarks(self):
        # #97: Release rules of a release PR into main also run players.py release-check on the merge (a stub here,
        # which says what it was asked; the real one asks the API). Its failure fails the required check.
        def stub(repo):
            repo.write(r.PLAYERS_TOOL, "import os, sys\nprint('stub players.py', ' '.join(sys.argv[1:]))\n"
                                       "sys.exit(int(os.environ['STUB_EXIT']))\n")

        def release(repo):
            log = r.update_changelog(CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- A fix.\n"), "1.4.2", "2026-12-09",
                                     "1.4.1", move_unreleased_link=True)
            repo.write(r.CHANGELOG, log)
            repo.write(r.PACKAGE_JSON, r.update_package_json((repo.root / r.PACKAGE_JSON).read_text(encoding="utf-8"),
                                                             "1.4.2"))
            stub(repo)

        def feature_change(repo):
            self.docs(repo)
            stub(repo)
        head = self.branch("release/v1.4.2", release)
        feature = self.branch("feature", feature_change)

        def gate(prs, exit_code):
            res = subprocess.run([sys.executable, ".github/scripts/release.py", "gate", "--check", "rules", "--event",
                                  "pull_request", "--head-sha", prs[0][1], "--prs", json.dumps([prs[0][0]]), "--no-remote"],
                                 cwd=self.repo.root, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                                 env=dict(os.environ, STUB_EXIT=str(exit_code), GITHUB_STEP_SUMMARY=""))
            return res.returncode, res.stdout
        code, out = gate([(gate_pr(1, "main", "release/v1.4.2"), head)], 1)
        self.assertEqual(code, 1, out)
        self.assertIn("stub players.py release-check --against HEAD", out)
        self.assertIn("PR #1 (release/v1.4.2 -> main): {} release-check failed".format(r.PLAYERS_TOOL), out)
        code, out = gate([(gate_pr(1, "main", "release/v1.4.2"), head)], 0)
        self.assertEqual(code, 0, out)
        self.assertIn("stub players.py release-check --against HEAD", out)
        # Any other PR: the same result as before, the stub is never run.
        code, out = gate([(gate_pr(2, "develop", "feature"), feature)], 1)
        self.assertEqual(code, 0, out)
        self.assertNotIn("stub players.py", out)

    def test_the_release_rules_of_a_release_pr_state_the_cfe_pin(self):
        # #213: Release rules of a release PR run cfe-check on the merge: a notice when the pin is current, a warning
        # when it is not or when NuGet cannot be read, in the annotations and the job summary. It never fails the check.
        def release(repo):
            log = r.update_changelog(CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- A fix.\n"), "1.4.2", "2026-12-09",
                                     "1.4.1", move_unreleased_link=True)
            repo.write(r.CHANGELOG, log)
            repo.write(r.PACKAGE_JSON, r.update_package_json((repo.root / r.PACKAGE_JSON).read_text(encoding="utf-8"),
                                                             "1.4.2"))
            repo.write(r.PLAYERS_TOOL, "print('stub players.py')\n")
            # A stub of headtohead.py: prints what the test asks, as cfe-latest would after asking NuGet.
            repo.write(r.CFE_TOOL, "import os, sys\nassert sys.argv[1:] == ['cfe-latest'], sys.argv\n"
                                   "print(os.environ['STUB_OUT'])\nsys.exit(int(os.environ['STUB_EXIT']))\n")
        head = self.branch("release/v1.4.2", release)
        feature = self.branch("feature", self.docs)
        cases = ((0, "CFE on NuGet: 3.7.0; pinned: 3.7.0", "notice", "current",
                  "The CFE pin is current: the head-to-head suite pins CSharpFunctionalExtensions 3.7.0"),
                 (1, "CFE on NuGet: 3.8.0; pinned: 3.7.0 (update Directory.Packages.props, restore, then cfe-pin)",
                  "warning", "not current", "The CFE pin is not current: NuGet's newest stable CSharpFunctionalExtensions "
                                            "is 3.8.0, the head-to-head suite pins 3.7.0"),
                 (2, "CFE on NuGet: unknown (https://api.nuget.org/v3-flatcontainer/csharpfunctionalextensions/index.json "
                     "could not be read: URLError: <urlopen error timed out>); pinned: 3.7.0", "warning", "unknown",
                  "Whether the CFE pin is current is unknown: headtohead.py cfe-latest could not tell (exit 2: "))
        for code_, line, level, state, says in cases:
            with self.subTest(state), tempfile.TemporaryDirectory() as tmp:
                summary = Path(tmp) / "summary.md"
                res = subprocess.run([sys.executable, ".github/scripts/release.py", "gate", "--check", "rules", "--event",
                                      "pull_request", "--head-sha", head, "--prs",
                                      json.dumps([gate_pr(1, "main", "release/v1.4.2")]), "--no-remote"],
                                     cwd=self.repo.root, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                                     env=dict(os.environ, STUB_EXIT=str(code_), STUB_OUT=line,
                                              GITHUB_STEP_SUMMARY=str(summary)))
                self.assertEqual(res.returncode, 0, res.stdout)
                self.assertIn("::{} title=CFE pin::{}".format(level, says), res.stdout)
                self.assertIn("### CFE pin: {}\n\n{}".format(state, says), summary.read_text(encoding="utf-8"))
                self.assertIn("PR #1 (release/v1.4.2 -> main): OK", res.stdout)
        # Any other PR: no CFE line.
        code, out = self.gate("rules", feature, [gate_pr(2, "develop", "feature")])
        self.assertEqual(code, 0, out)
        self.assertNotIn("CFE pin", out)

    def test_a_pr_from_a_fork_is_judged_as_one(self):
        # Item 5: the sandbox is private and cannot be forked, so the fork flag is tested here. A fork's branch
        # named release/v1.5.0 is not this repository's release branch.
        head = self.branch("release/v1.5.0", self.docs)
        code, out = self.gate("rules", head, [gate_pr(1, "main", "release/v1.5.0", fork=True)])
        self.assertEqual(code, 1, out)
        self.assertIn("PRs into main must come from a release/v<version> branch of this repository, not from a fork", out)

    def test_a_head_branch_that_starts_with_a_dash_is_a_value(self):
        # #158 item 2 (both reviews of #152; sandbox PR 49 from '-neon152-dash'): the branch reached pr-check as two
        # arguments, so argparse read '-x' as an option and exited 2, and such a PR could never pass. Now it is one
        # argument, '--head-branch=<name>'.
        args = argparse.Namespace(no_remote=True, skip_npm=True)
        cmd = r.gate_commands("rules", gate_pr(1, head_ref="-x"), args)[0]
        self.assertIn("--head-branch=-x", cmd)
        self.assertNotIn("--head-branch", cmd)
        head = self.branch("feature", self.docs)
        for name in ("-x", "--skip-changelog", "-h", "--"):
            with self.subTest(name=name):
                code, out = self.gate("rules", head, [gate_pr(1, head_ref=name)])
                self.assertEqual(code, 0, out)
                self.assertIn("PR #1 ({} -> develop): OK".format(name), out)
                self.assertNotIn("expected one argument", out)

        # A value, never the option it looks like: a Runtime change without an entry still fails from a branch named
        # --skip-changelog, and '-x' into main is not a release branch.
        def runtime(repo):
            repo.write("Packages/Unity-NOPE/Runtime/A.cs", "class A { int x; }\n")
        head = self.branch("runtime", runtime)
        code, out = self.gate("rules", head, [gate_pr(1, head_ref="--skip-changelog")])
        self.assertEqual(code, 1, out)
        self.assertIn("does not add an entry under '## [Unreleased]'", out)
        code, out = self.gate("rules", head, [gate_pr(1, "main", "-x")])
        self.assertEqual(code, 1, out)
        self.assertIn("PRs into main must come from a release/v<version> branch (got '-x')", out)

    def test_a_failing_publish_plan_fails_release_tooling(self):
        # #158 item 6 (Fable's finding 4 on #152): the old step ran the dry run in a shell group whose failure it
        # ignored; since #152 a failing publish plan fails Release tooling. That is intended (CONTRIBUTING.md,
        # release steps): Publish release runs the same plan on main after the merge and would refuse to tag, so the
        # PR finds out first. One cause: a tag that is not vX.Y.Z, while which no release check decides anything.
        sh("git", "tag", "nightly", cwd=self.repo.root)
        sh("git", "push", "-q", "origin", "nightly", cwd=self.repo.root)
        head = rev(self.repo)
        code, out = self.gate("tooling", head, [], "push", extra=())
        self.assertEqual(code, 1, out)
        self.assertIn("tag(s) nightly are not vX.Y.Z or vX.Y.Z-preview.N", out)
        self.assertIn("::error title=Package gate::commit {}: the dry run failed: publish-plan (exit 1)".format(head[:7]),
                      out)
        self.assertIn("**The dry run failed:** publish-plan (exit 1).", out)  # in the job summary too
        sh("git", "push", "-q", "--delete", "origin", "nightly", cwd=self.repo.root)
        sh("git", "tag", "-d", "nightly", cwd=self.repo.root)
        code, out = self.gate("tooling", head, [], "push", extra=())
        self.assertEqual(code, 0, out)
        self.assertNotIn("dry run failed", out)


class PlayerBenchmarkTests(unittest.TestCase):
    """#97: a release waits for the player benchmarks. prepare asks players.py release-check (early feedback), and the
    Release rules check of a release PR into main runs it (the gate). The API is never called here."""

    def test_the_check_runs_players_py_on_the_release_head_and_fails_closed(self):
        calls = []

        def fake_run(cmd, **kw):
            calls.append(cmd)
            return subprocess.CompletedProcess(cmd, fake_run.code)
        with TempRepo() as repo:
            repo.write(r.PLAYERS_TOOL, "raise SystemExit('never run here')\n")
            for code, want in ((0, None), (1, "exit 1"), (2, "exit 2")):
                fake_run.code = code
                with mock.patch.object(r.subprocess, "run", side_effect=fake_run):
                    problem = REAL_PLAYER_BENCHMARKS("abc123")
                self.assertTrue(problem is None if want is None else want in problem, problem)
            self.assertEqual(calls[0][-4:], [r.PLAYERS_TOOL, "release-check", "--against", "abc123"])
            # --repo goes through when prepare has one; without it players.py finds the repository itself.
            fake_run.code = 0
            with mock.patch.object(r.subprocess, "run", side_effect=fake_run):
                REAL_PLAYER_BENCHMARKS("abc123", "o/r")
            self.assertEqual(calls[-1][-6:], [r.PLAYERS_TOOL, "release-check", "--against", "abc123", "--repo", "o/r"])
            os.remove(r.PLAYERS_TOOL)
            self.assertIn("is missing", REAL_PLAYER_BENCHMARKS("HEAD"))

    def test_prepare_stops_when_the_player_benchmarks_do_not_allow_a_release(self):
        asked = []

        def refuse(against="HEAD", repo=None):
            asked.append(against)
            return "no full nightly run measured the files this release has"
        with TempRepo(unreleased="\n### Added\n- New API.\n") as repo:
            sh("git", "branch", "main", cwd=repo.root)
            with mock.patch.object(r, "player_benchmarks", side_effect=refuse):
                code, out = quiet(r.main, ["prepare", "--version", "auto", "--write", "--no-remote"])
            self.assertEqual(code, 1, out)
            self.assertEqual(asked, ["HEAD"])
            self.assertIn("the player benchmarks do not allow this release: no full nightly run", out)
            self.assertEqual(git_out(repo, "status", "--porcelain"), [])  # nothing written
            with mock.patch.object(r, "player_benchmarks", side_effect=AssertionError("not asked")):
                code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote", "--skip-player-benchmarks"])
            self.assertEqual(code, 0, out)
            self.assertIn("the player benchmarks were not checked (--skip-player-benchmarks)", out)

    def test_prepare_passes_its_repo_through(self):
        seen = []
        with TempRepo(unreleased="\n### Added\n- New API.\n") as repo:
            sh("git", "branch", "main", cwd=repo.root)
            for argv, want in (([], None), (["--repo", "o/r"], "o/r")):
                with mock.patch.object(r, "player_benchmarks", side_effect=lambda a="HEAD", repo=None: seen.append(repo)):
                    code, out = quiet(r.main, ["prepare", "--version", "auto", "--no-remote"] + argv)
                self.assertEqual(code, 0, out)
                self.assertEqual(seen[-1], want)

    def test_only_a_release_pr_into_main_runs_the_player_check(self):
        args = argparse.Namespace(no_remote=True, skip_npm=True)
        tool = [sys.executable, "-B", r.PLAYERS_TOOL, "release-check", "--against", "HEAD"]
        release = r.gate_commands("rules", gate_pr(1, "main", "release/v1.7.0"), args)
        self.assertEqual(release[-1], tool)
        self.assertEqual(release[0][2], "pr-check")
        # A fork's release/v* PR into main fails pr-check --from-fork; it does not ask the API about the players.
        for pr in (gate_pr(1), gate_pr(2, "develop", "release/v1.7.0"), gate_pr(3, "main", "feature"),
                   gate_pr(4, "develop", "back-merge/v1.6.0"), gate_pr(5, "main", "release/v1.7.0", fork=True)):
            with self.subTest(pr=pr):
                cmds = r.gate_commands("rules", pr, args)
                self.assertEqual(len(cmds), 1)
                self.assertEqual(cmds[0][2], "pr-check")
        for check in ("package", "tooling"):
            self.assertNotIn(tool, r.gate_commands(check, gate_pr(1, "main", "release/v1.7.0"), args))


# ---------------------------------------------------------------------------- released text, dates, notice (#149)

def swap_released(log):
    """The CHANGELOG with its [1.4.1] and [1.4.0] sections swapped."""
    sections = {name: (start, end) for name, _d, _b, start, end in r.changelog_sections(log)}
    s41, s40 = log[slice(*sections["1.4.1"])], log[slice(*sections["1.4.0"])]
    return log[:sections["1.4.1"][0]] + s40.rstrip("\n") + "\n\n" + s41.rstrip("\n") + "\n\n" + log[sections["1.4.0"][1]:]


class ReleasedTextTests(unittest.TestCase):
    """#149 item 3 (Fable's delta review of #138, finding 3; Neon's delta review on date_problem)."""

    def test_reordered_released_sections_fail_and_pass_with_the_label(self):
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            log = (repo.root / r.CHANGELOG).read_text()
            swapped = swap_released(log)
            self.assertEqual([s[0] for s in r.changelog_sections(swapped)], ["Unreleased", "1.4.0", "1.4.1"])
            self.assertEqual(r.released_bullet_changes(swapped, log), {})  # what was compared before: nothing
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write(r.CHANGELOG, swapped)
            repo.commit("swap two released sections")
            code, out = quiet(r.main, FEATURE_CHECK)
            self.assertEqual(code, 1, out)
            self.assertIn("the order of the sections is ['Unreleased', '1.4.0', '1.4.1'] instead of "
                          "['Unreleased', '1.4.1', '1.4.0']", out)
            code, out = quiet(r.main, FEATURE_CHECK + ["--allow-released-edits"])
            self.assertEqual(code, 0, out)
            self.assertIn("::warning title=CHANGELOG::released sections differ from develop (allowed)", out)
            code, out = quiet(r.main, ["prepare", "--version", "1.5.0", "--date", "2026-12-24", "--no-remote",
                                       "--main-ref", "origin/main"])
            self.assertEqual(code, 1, out)
            self.assertIn("released CHANGELOG sections differ from origin/main: the order of the sections", out)
            self.assertIn("after the back-merge, the sections are in the order ['Unreleased', '1.4.0', '1.4.1'] instead "
                          "of ['Unreleased', '1.4.1', '1.4.0'] as on origin/main",
                          " ".join(r.released_sections_moved(swapped, log, "origin/main")))

    def test_a_bullet_after_a_link_definition_is_part_of_its_section(self):
        log = CHANGELOG_TMPL.format(unreleased="")
        inside = log.replace("- Combine fix.\n", "- Combine fix.\n[note]: https://example.invalid/note\n- Slid in.\n", 1)
        last = log + "- Slid in.\n"  # after the link definitions at the bottom: part of the last section
        between = log.replace("\n[1.4.0]: ", "\n- Slid in.\n[1.4.0]: ", 1)
        for name, text, section in (("inside [1.4.1]", inside, "1.4.1"), ("at the end", last, "1.4.0"),
                                    ("between the definitions", between, "1.4.0")):
            with self.subTest(name), TempRepo() as repo:
                self.assertIn("- Slid in.", r.section_body(text, section))
                sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
                repo.write(r.CHANGELOG, text)
                repo.commit("a bullet after a link definition")
                code, out = quiet(r.main, FEATURE_CHECK)
                self.assertEqual(code, 1, out)
                self.assertIn("released CHANGELOG sections differ from develop: [{}] added".format(section), out)
                self.assertIn("- Slid in.", out)
        # The block of definitions at the very end still belongs to no section.
        self.assertNotIn("[1.4.0]: ", r.section_body(log, "1.4.0"))
        self.assertEqual(r.link_definitions_start(log), log.index("[Unreleased]: "))
        self.assertEqual(r.link_definitions_start("no definitions\n"), len("no definitions\n"))

    def test_a_new_date_must_not_be_before_any_older_release(self):
        log = ("# Changelog\n\n## [Unreleased]\n\n## [1.4.2] - 2025-07-01\n### Fixed\n- c\n\n"
               "## [1.4.1] - 2025-06-01\n### Fixed\n- b\n\n## [1.4.0] - 2025-08-01\n### Added\n- a\n")
        self.assertEqual(r.date_problem(log, "1.4.2"),
                         "CHANGELOG heading '## [1.4.2]' has the date 2025-07-01, which is before [1.4.0] (2025-08-01)")
        self.assertIsNone(r.date_problem(log.replace("2025-07-01", "2025-08-01"), "1.4.2"))


class RepeatedSectionTests(unittest.TestCase):
    """A '## [x.y.z]' heading that is there twice (Neon's observation on #236, Refs #158): every check reads the first
    section of a name only, so the second one was never checked. Refused on every PR and by prepare."""

    SECOND = "## [1.5.0] - 2020-01-01\n### Removed\n- **Breaking:** the whole API.\n\n"

    def released(self):
        """What prepare writes for 1.5.0: its section right below [Unreleased], its links added."""
        return r.update_changelog(CHANGELOG_TMPL.format(unreleased="\n### Added\n- API one.\n"), "1.5.0", "2026-12-24",
                                  "1.4.1")

    def test_a_release_pr_with_two_sections_of_its_version_fails(self):
        # The valid [1.5.0] right below [Unreleased], and a backdated, breaking second [1.5.0] at the bottom: the date,
        # placement, bump and link checks all read the first, and the release PR passed Release rules.
        top = self.released()
        twice = top[:r.link_definitions_start(top)] + self.SECOND + top[r.link_definitions_start(top):]
        self.assertEqual([n for n, *_ in r.changelog_sections(twice)], ["Unreleased", "1.5.0", "1.4.1", "1.4.0", "1.5.0"])
        problem = ("CHANGELOG has more than one '## [1.5.0]' section (2 of them): the checks, prepare and the release "
                   "notes read only the first, so the others are never checked")
        self.assertEqual(len(r.repeated_section_problems(twice)), 1)
        self.assertIn(problem, r.repeated_section_problems(twice)[0])
        self.assertEqual(r.repeated_section_problems(top), [])
        for extra in ([], ["--allow-released-edits"]):  # no label relaxes it
            with self.subTest(extra=extra), TempRepo() as repo:
                sh("git", "switch", "-q", "-c", "release/v1.5.0", cwd=repo.root)
                write_version(repo, "1.5.0", twice)
                repo.commit("Release 1.5.0")
                code, out = quiet(r.main, RELEASE_CHECK + extra)
                self.assertEqual(code, 1, out)
                self.assertIn("::error title=Release rules::" + problem, out)
        with TempRepo() as repo:  # the same release with one [1.5.0] passes
            sh("git", "switch", "-q", "-c", "release/v1.5.0", cwd=repo.root)
            write_version(repo, "1.5.0", top)
            repo.commit("Release 1.5.0")
            code, out = quiet(r.main, RELEASE_CHECK)
            self.assertEqual(code, 0, out)

    def test_a_feature_pr_with_a_repeated_section_fails(self):
        # Every PR, as the link block: a second [Unreleased] (whose entries prepare would never release) or a second
        # copy of a released section.
        unreleased = "\n### Fixed\n- A fix.\n"
        base = CHANGELOG_TMPL.format(unreleased=unreleased)
        cases = {"[Unreleased]": base.replace("## [1.4.0]", "## [Unreleased]\n### Added\n- Forgotten.\n\n## [1.4.0]", 1),
                 "[1.4.1]": base.replace("## [1.4.0]", "## [1.4.1] - 2025-08-06\n### Fixed\n- Combine fix.\n\n## [1.4.0]",
                                         1)}
        for name, log in cases.items():
            with self.subTest(name), TempRepo(unreleased=unreleased) as repo:
                sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
                repo.write(r.CHANGELOG, log)
                repo.commit("a second " + name)
                for extra in ([], ["--allow-released-edits", "--skip-changelog"]):
                    code, out = quiet(r.main, FEATURE_CHECK + extra)
                    self.assertEqual(code, 1, out)
                    self.assertIn("::error title=Release rules::CHANGELOG has more than one '## {}' section (2 of "
                                  "them)".format(name), out)

    def test_prepare_refuses_to_repeat_a_draft_section(self):
        # The review of #247: a draft '## [1.4.2]' (no link, not on main) passed the check of the CHANGELOG as it is,
        # and prepare --version 1.4.2 wrote a second [1.4.2] above it. prepare now checks what it would write too.
        log = CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- A fix.\n").replace(
            "## [1.4.1]", "## [1.4.2] - 2026-12-20\n### Fixed\n- A draft.\n\n## [1.4.1]", 1)
        self.assertEqual(r.repeated_section_problems(log), [])
        with TempRepo() as repo:
            repo.write(r.CHANGELOG, log)
            repo.commit("a draft [1.4.2]")
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--date", "2026-12-24", "--no-remote", "--write"])
            self.assertEqual(code, 1, out)
            self.assertIn("after this release, CHANGELOG has more than one '## [1.4.2]' section (2 of them)", out)
            self.assertEqual((repo.root / r.CHANGELOG).read_text(encoding="utf-8"), log)  # nothing written
            self.assertIn('"version": "1.4.1"', (repo.root / r.PACKAGE_JSON).read_text(encoding="utf-8"))

    def test_prepare_refuses_a_changelog_with_a_repeated_section(self):
        log = CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- A fix.\n").replace(
            "## [1.4.0]", "## [Unreleased]\n### Added\n- Forgotten.\n\n## [1.4.0]", 1)
        with TempRepo() as repo:
            repo.write(r.CHANGELOG, log)
            repo.commit("a second [Unreleased]")
            code, out = quiet(r.main, ["prepare", "--version", "auto", "--date", "2026-12-24", "--no-remote", "--write"])
            self.assertEqual(code, 1, out)
            self.assertIn("CHANGELOG has more than one '## [Unreleased]' section (2 of them)", out)
            self.assertEqual((repo.root / r.CHANGELOG).read_text(encoding="utf-8"), log)  # nothing written
            self.assertIn('"version": "1.4.1"', (repo.root / r.PACKAGE_JSON).read_text(encoding="utf-8"))


class NoticeAndMergeBaseTests(unittest.TestCase):
    """#149 item 4 (Fable's delta review of #138, finding 4) and Neon's delta finding 1."""

    NOTICE = ("::notice title=Release rules::judged against develop at the merge base {}, not against the tip of "
              "develop ({}): changes on develop after the merge base are not part of this result.")

    def test_notice_on_a_local_branch_tip(self):
        with TempRepo() as repo:
            d0 = rev(repo)
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write("docs/f.md", "f\n")
            repo.commit("feature")
            sh("git", "switch", "-q", "develop", cwd=repo.root)
            repo.write("docs/d.md", "d\n")
            repo.commit("develop moves on")
            d1 = rev(repo)
            sh("git", "switch", "-q", "feature", cwd=repo.root)
            code, out = quiet(r.main, FEATURE_CHECK)
            self.assertEqual(code, 0, out)
            self.assertIn(self.NOTICE.format(d0[:7], d1[:7]), out)
            self.assertNotIn("merged with", out)

    def test_notice_with_one_merge_base_that_is_not_the_first_parent(self):
        # Fable's L10: the PR sits on the release commit R; GitHub merged it into d0, and develop has the
        # back-merge of R since. The one merge base is R, not d0 (the commit it was merged with).
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            d0 = rev(repo)
            release_on_main(repo)
            released = rev(repo, "main")
            sh("git", "switch", "-q", "-c", "feature", "main", cwd=repo.root)
            repo.write("docs/f.md", "f\n")
            repo.commit("feature on the release commit")
            stale_merge = merge_into(repo, d0, "feature")
            sh("git", "switch", "-q", "develop", cwd=repo.root)
            sh("git", "merge", "-q", "--no-ff", "--no-edit", "main", cwd=repo.root)  # the back-merge
            d1 = rev(repo)
            self.assertEqual(git_out(repo, "merge-base", "--all", stale_merge, "develop"), [released])
            sh("git", "switch", "-q", "--detach", stale_merge, cwd=repo.root)
            self.assertEqual(rev(repo, "HEAD^1"), d0)
            code, out = quiet(r.main, FEATURE_CHECK)
            self.assertEqual(code, 0, out)
            self.assertIn(self.NOTICE.format(released[:7], d1[:7]), out)
            self.assertNotIn("merged with", out)

    def test_local_merge_of_develop_into_a_stacked_branch(self):
        # Neon's delta finding 1: HEAD = Merge(a, d1), a bare merge commit made locally on a branch stacked on PR A,
        # after A merged into develop (d2 = d1 + A). The merge bases are d1 and A; HEAD^1 is A, which measured the
        # release that came in from d1 as the PR's own change. The first-parent history of develop picks d1.
        with TempRepo(unreleased="\n### Added\n- API one.\n") as repo:
            d0 = rev(repo)
            with dated("2030-01-01T00:00:00 +0000"):
                release_on_main(repo)
                sh("git", "merge", "-q", "--no-ff", "--no-edit", "main", cwd=repo.root)  # the back-merge
                d1 = rev(repo)
            with dated("2030-01-02T00:00:00 +0000"):
                sh("git", "switch", "-q", "-c", "a", d0, cwd=repo.root)
                repo.write("docs/a.md", "a\n")
                repo.commit("PR A: docs")
                a = rev(repo)
            with dated("2030-01-03T00:00:00 +0000"):
                sh("git", "switch", "-q", "develop", cwd=repo.root)
                sh("git", "merge", "-q", "--no-ff", "--no-edit", "a", cwd=repo.root)  # A merges: d2
                sh("git", "switch", "-q", "-c", "b", a, cwd=repo.root)
                sh("git", "merge", "-q", "--no-ff", "--no-edit", d1, cwd=repo.root)  # HEAD = Merge(a, d1)
            self.assertEqual(sorted(git_out(repo, "merge-base", "--all", "HEAD", "develop")), sorted([d1, a]))
            self.assertEqual(rev(repo, "HEAD^1"), a)
            self.assertEqual(r.merge_base("develop"), d1)
            code, out = quiet(r.main, FEATURE_CHECK)
            self.assertEqual(code, 0, out)


# ---------------------------------------------------------------------------- fail-safe nits of the #152 reviews (#158)

def move_section(log, name, before=None):
    """The CHANGELOG with section `name` moved above section `before`, or to the end of the sections (above the link
    definitions)."""
    spans = {n: (s, e) for n, _d, _b, s, e in r.changelog_sections(log)}
    s, e = spans[name]
    piece, rest = log[s:e].rstrip("\n") + "\n\n", log[:s] + log[e:]
    at = (r.link_definitions_start(rest) if before is None
          else {n: s for n, _d, _b, s, _e in r.changelog_sections(rest)}[before])
    return rest[:at] + piece + rest[at:]


RELEASE_CHECK = ["pr-check", "--base-ref", "origin/main", "--target", "main", "--head-branch=release/v1.5.0",
                 "--no-remote"]


class ReleaseChecksFailSafeTests(unittest.TestCase):
    """#158 items 3 to 5: dates, the place of '[Unreleased]' and of a new release, and the link definitions."""

    BASE = CHANGELOG_TMPL.format(unreleased="")

    def released(self, date="2026-12-24"):
        """BASE after prepare released 1.5.0 on `date`: the section right below [Unreleased], its links added."""
        return r.update_changelog(CHANGELOG_TMPL.format(unreleased="\n### Added\n- API one.\n"), "1.5.0", date, "1.4.1")

    @staticmethod
    def release_pr(repo, log):
        """A hand-made release/v1.5.0 with this CHANGELOG; Release rules of the release PR and the publish plan."""
        sh("git", "switch", "-q", "-c", "release/v1.5.0", cwd=repo.root)
        write_version(repo, "1.5.0", log)
        repo.commit("Release 1.5.0")
        return quiet(r.main, RELEASE_CHECK), quiet(r.main, ["publish-plan", "--no-remote"])

    def test_a_new_date_is_compared_with_every_dated_section(self):
        # Item 3 (Neon's finding 2 on #152): [1.5.0] - 2020-01-01 placed below [1.4.0]. date_problem compared only
        # with the sections below it, found none, and both pr-check --target main and publish-plan passed.
        for date in ("2020-01-01", "2026-12-24"):
            top = self.released(date)
            bottom = move_section(top, "1.5.0")
            self.assertEqual([n for n, *_ in r.changelog_sections(bottom)], ["Unreleased", "1.4.1", "1.4.0", "1.5.0"])
            self.assertEqual(r.link_block_problems(bottom), [])
            for name, log in (("right below [Unreleased]", top), ("at the bottom", bottom)):
                with self.subTest(date=date, place=name):
                    want = ("CHANGELOG heading '## [1.5.0]' has the date 2020-01-01, which is before [1.4.1] "
                            "(2025-08-06)") if date == "2020-01-01" else None
                    self.assertEqual(r.date_problem(log, "1.5.0"), want)
        with TempRepo() as repo:
            (code, out), (plan_code, plan) = self.release_pr(repo, move_section(self.released("2020-01-01"), "1.5.0"))
            self.assertEqual(code, 1, out)
            self.assertIn("has the date 2020-01-01, which is before [1.4.1] (2025-08-06)", out)
            self.assertEqual(plan_code, 1, plan)
            self.assertIn("release=False", plan)
            self.assertIn("has the date 2020-01-01, which is before [1.4.1] (2025-08-06)", plan)

    def test_a_release_section_sits_right_below_unreleased(self):
        # Items 3 and 4: the order rule compares the sections base and head share, so it cannot see where a new one
        # went. A release PR's section must be the newest released section, right below [Unreleased], as prepare
        # writes it. (Release notes are read by name, so publish-plan does not check where it sits.)
        top = self.released()
        cases = (("at the bottom", move_section(top, "1.5.0"),
                  "CHANGELOG section [1.5.0] must be the newest released section, right below '## [Unreleased]', "
                  "not below [1.4.1]"),
                 ("above [Unreleased]", move_section(top, "1.5.0", before="Unreleased"),
                  "CHANGELOG section [1.5.0] must be below '## [Unreleased]', not above it"))
        for name, log, problem in cases:
            with self.subTest(name), TempRepo() as repo:
                self.assertEqual(r.placement_problem(log, "1.5.0"), problem)
                (code, out), (plan_code, plan) = self.release_pr(repo, log)
                self.assertEqual(code, 1, out)
                self.assertIn(problem, out)
                self.assertEqual(plan_code, 0, plan)
        self.assertIsNone(r.placement_problem(top, "1.5.0"))
        with TempRepo() as repo:
            (code, out), _plan = self.release_pr(repo, top)
            self.assertEqual(code, 0, out)

    def test_unreleased_takes_part_in_the_order(self):
        # Item 4 (Fable's finding 2 on #152, O2 and O3): a released section above [Unreleased], or [Unreleased] below
        # every released section, passed without the label, and in the second case the next prepare wrote the new
        # release at the bottom of the file.
        before = "['Unreleased', '1.4.1', '1.4.0']"
        cases = (("[1.4.1] above [Unreleased]", move_section(self.BASE, "1.4.1", before="Unreleased"),
                  "['1.4.1', 'Unreleased', '1.4.0']"),
                 ("[Unreleased] at the bottom", move_section(self.BASE, "Unreleased"), "['1.4.1', '1.4.0', 'Unreleased']"))
        for name, log, now in cases:
            with self.subTest(name), TempRepo() as repo:
                self.assertEqual(r.released_bullet_changes(log, self.BASE), {})  # same text, other place
                self.assertEqual(r.link_block_problems(log), [])
                sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
                repo.write(r.CHANGELOG, log)
                repo.commit("move a section")
                code, out = quiet(r.main, FEATURE_CHECK)
                self.assertEqual(code, 1, out)
                self.assertIn("the order of the sections is {} instead of {}".format(now, before), out)
                code, out = quiet(r.main, FEATURE_CHECK + ["--allow-released-edits"])
                self.assertEqual(code, 0, out)  # a deliberate edit, as for released sections
                code, out = quiet(r.main, ["prepare", "--version", "1.4.2", "--no-remote", "--main-ref", "origin/main"])
                self.assertEqual(code, 1, out)
                self.assertIn("released CHANGELOG sections differ from origin/main: the order of the sections is {}"
                              .format(now), out)
                self.assertIn("after the back-merge, the sections are in the order {}".format(now),
                              " ".join(r.released_sections_moved(log, self.BASE, "origin/main")))

    def test_a_line_after_the_link_definitions_is_refused_with_a_clear_message(self):
        # Item 5, first half (Fable's finding 3 on #152, L9): a line after the definitions made them part of the
        # oldest section, [1.4.0], so the check charged it with every definition as an added line; merged with the
        # label, every later release PR, which adds its link to them, changed [1.4.0] again and failed. It is now
        # refused with its own message, also with the label, and prepare refuses it too.
        comment = "<!-- generated by hand -->"
        cases = (("an HTML comment after them", self.BASE + comment + "\n"),
                 ("text among them", self.BASE.replace("\n[1.4.0]: ", "\n{}\n[1.4.0]: ".format(comment), 1)),
                 ("a bullet after them", self.BASE + "- Slid in.\n"))
        for name, log in cases:
            with self.subTest(name), TempRepo(unreleased="\n### Fixed\n- A fix.\n") as repo:
                problems = r.link_block_problems(log)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("CHANGELOG has 1 line(s) among or after the link definitions at its end", problems[0])
                self.assertIn("Move the line above the definitions", problems[0])
                # Why: the next release would change the released section the definitions became part of.
                after = r.update_changelog(log, "1.4.2", "2026-12-24", "1.4.1")
                self.assertIn("1.4.0", r.released_bullet_changes(after, log))
                sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
                repo.write(r.CHANGELOG, log.replace("## [Unreleased]\n", "## [Unreleased]\n\n### Fixed\n- A fix.\n", 1))
                repo.commit(name)
                for extra in ([], ["--allow-released-edits"]):
                    code, out = quiet(r.main, FEATURE_CHECK + extra)
                    self.assertEqual(code, 1, out)
                    self.assertIn("::error title=Release rules::CHANGELOG has 1 line(s) among or after the link "
                                  "definitions at its end", out)
                code, out = quiet(r.main, ["prepare", "--version", "1.4.2", "--no-remote", "--allow-released-edits"])
                self.assertEqual(code, 1, out)
                self.assertIn("after this release, CHANGELOG has 1 line(s) among or after the link definitions", out)
        # Above the definitions, the same line is part of [1.4.0] (released text, with the label), and a release does
        # not touch it.
        above = self.BASE.replace("\n[Unreleased]: ", "\n{}\n\n[Unreleased]: ".format(comment), 1)
        self.assertEqual(r.link_block_problems(above), [])
        self.assertIn(comment, r.section_body(above, "1.4.0"))
        self.assertEqual(r.released_bullet_changes(r.update_changelog(above, "1.4.2", "2026-12-24", "1.4.1"), above), {})

    def test_the_link_definitions_are_compared_with_the_versions(self):
        # Item 5, second half (Fable's finding 3 on #152, L6 to L8): changing or deleting a released definition passed,
        # and so did a line that only looks like one. The block now holds what the versions give, as prepare writes it.
        url, base = r.REPO_URL, self.BASE
        self.assertEqual(r.link_block_problems(base), [])  # [1.4.0] compares with 1.3.5, which has no section here
        self.assertEqual(r.link_block_problems(PREVIEW_LOG.format(unreleased="")), [])
        self.assertEqual(r.link_block_problems("# Changelog\n\n## [Unreleased]\n"), [])  # nothing released yet
        # A tag the CHANGELOG has no section for may be compared with, as prepare (which reads the tags) does.
        preview = PREVIEW_LOG.format(unreleased="")
        spans = {n: (s, e) for n, _d, _b, s, e in r.changelog_sections(preview)}
        unlisted = (preview[:spans["2.0.0-preview.1"][0]] + preview[spans["2.0.0-preview.1"][1]:]).replace(
            "[2.0.0-preview.1]: {}/compare/v1.4.1...v2.0.0-preview.1\n".format(url), "")
        self.assertIn("compare/v2.0.0-preview.1...v2.0.0-preview.2", unlisted)
        self.assertEqual(r.link_block_problems(unlisted), [])
        defs = base[r.link_definitions_start(base):]
        cases = {
            "a released definition changed (L7)": (base.replace("v1.4.0...v1.4.1", "v1.3.5...v1.4.1"),
                                                   "[1.4.1] is '[1.4.1]: {}/compare/v1.3.5...v1.4.1' instead of "
                                                   "'[1.4.1]: {}/compare/v1.4.0...v1.4.1'".format(url, url)),
            "another target": (base.replace("v1.4.0...v1.4.1", "v1.4.0...v1.4.2"), "[1.4.1] is "),
            "a released definition removed (L8)": (base.replace("[1.4.1]: {}/compare/v1.4.0...v1.4.1\n".format(url), ""),
                                                   "[1.4.1] is missing"),
            "a line that only looks like one (L6)": (base + "[note]: see the README\n", "[note] has no section"),
            "a version without a section": (base + "[1.3.5]: {}/compare/v1.3.4...v1.3.5\n".format(url),
                                            "[1.3.5] has no section"),
            "a repeated definition": (base + "[1.4.1]: {}/compare/v1.4.0...v1.4.1\n".format(url), "[1.4.1] is "),
            "[Unreleased] behind the newest version": (base.replace("v1.4.1...HEAD", "v1.4.0...HEAD"), "[Unreleased] is"),
            "another order": (base.replace(defs, defs.splitlines(keepends=True)[1] + defs.splitlines(keepends=True)[0]
                                           + "".join(defs.splitlines(keepends=True)[2:])), "they are in another order"),
            "a skipped version the CHANGELOG has": (
                preview.replace("v2.0.0-preview.1...v2.0.0-preview.2", "v1.4.1...v2.0.0-preview.2"),
                "[2.0.0-preview.2] is "),
            "no definitions": (base[:r.link_definitions_start(base)], "CHANGELOG has no link definitions at its end"),
        }
        for name, (log, problem) in cases.items():
            with self.subTest(name):
                problems = r.link_block_problems(log)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(problem, problems[0])
        with TempRepo() as repo:  # on a PR, with or without the label: prepare writes the block, nobody edits it
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write(r.CHANGELOG, cases["a released definition changed (L7)"][0])
            repo.commit("edit a released link")
            for extra in ([], ["--allow-released-edits"]):
                code, out = quiet(r.main, FEATURE_CHECK + extra)
                self.assertEqual(code, 1, out)
                self.assertIn("::error title=Release rules::the link definitions at the end of the CHANGELOG do not "
                              "match its versions: [1.4.1] is", out)
        # What prepare writes always passes: a release, a preview and a graduation.
        self.assertEqual(r.link_block_problems(self.released()), [])
        for version, previous in (("2.0.0-preview.3", "2.0.0-preview.2"), ("2.0.0", "1.4.1")):
            with self.subTest(prepared=version):
                log = r.update_changelog(PREVIEW_LOG.format(unreleased="\n### Fixed\n- Bug.\n"), version, "2026-12-24",
                                         previous)
                self.assertEqual(r.link_block_problems(log), [])


class ReleaseChecksReviewNitsTests(unittest.TestCase):
    """The four non-blocking items of Neon's review of #236 (Refs #158)."""

    BASE = CHANGELOG_TMPL.format(unreleased="")

    def test_a_definition_right_above_the_link_definitions_is_refused(self):
        # Item 1: link_definitions_start counts a definition right above '[Unreleased]: ...' (blank lines between at
        # most) as part of the block at the end, so it is not part of [1.4.0] and no released-text check sees it;
        # link_block_problems started at '[Unreleased]: ...' and skipped it too. Such a line passed pr-check unseen.
        for line in ("[note]: see the README", "[1.3.5]: https://evil.example/foo"):
            for gap in ("\n", "\n\n"):
                log = self.BASE.replace("\n[Unreleased]: ", "\n{}{}[Unreleased]: ".format(line, gap), 1)
                with self.subTest(line=line, gap=gap):
                    self.assertNotIn(line, r.section_body(log, "1.4.0"))  # why no other check sees it
                    problems = r.link_block_problems(log)
                    self.assertEqual(len(problems), 1, problems)
                    self.assertIn("CHANGELOG has 1 link definition(s) right above the ones at its end that are not "
                                  "'[Unreleased]' or a version, such as {!r}".format(line), problems[0])
                    with TempRepo() as repo:
                        sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
                        repo.write(r.CHANGELOG, log)
                        repo.commit("a definition above the block")
                        for extra in ([], ["--allow-released-edits"]):
                            code, out = quiet(r.main, FEATURE_CHECK + extra)
                            self.assertEqual(code, 1, out)
                            self.assertIn("::error title=Release rules::CHANGELOG has 1 link definition(s) right above "
                                          "the ones at its end", out)
        # Before the last entry of its section, a reference link's definition is part of the section: released text,
        # which the label allows, and a release does not touch it.
        inside = self.BASE.replace("- Or / OrElse.\n", "[note]: see the README\n- Or / OrElse.\n", 1)
        self.assertIn("[note]: see the README", r.section_body(inside, "1.4.0"))
        self.assertEqual(r.link_block_problems(inside), [])
        self.assertEqual(r.link_block_problems(self.BASE), [])

    def test_a_stable_version_never_compares_with_a_preview(self):
        # Item 2: previous_release skips previews for a stable version, so prepare never writes a preview as the base
        # of a stable release's compare link. The tolerance for a version the CHANGELOG has no section for accepted
        # one between the expected base and the version, a preview included.
        url = r.REPO_URL
        cases = {"1.4.1": ("v1.4.0...v1.4.1", "v1.4.1-preview.1...v1.4.1", "v1.4.0...v1.4.1"),
                 "1.4.0 (the oldest)": ("v1.3.5...v1.4.0", "v1.4.0-preview.2...v1.4.0", None)}
        for name, (now, preview, want) in cases.items():
            with self.subTest(name):
                problems = r.link_block_problems(self.BASE.replace(now, preview, 1))
                self.assertEqual(len(problems), 1, problems)
                version = name.split()[0]
                self.assertIn("[{}] is '[{}]: {}/compare/{}'".format(version, version, url, preview), problems[0])
                if want:
                    self.assertIn("instead of '[{}]: {}/compare/{}'".format(version, url, want), problems[0])
        # Still allowed: a stable version comparing with an unlisted stable one (here 1.3.5), and a preview comparing
        # with an unlisted preview (ReleaseChecksFailSafeTests.test_the_link_definitions_are_compared_with_the_versions).
        self.assertEqual(r.link_block_problems(self.BASE.replace("v1.3.5...v1.4.0", "v1.3.9...v1.4.0", 1)), [])
        self.assertEqual(r.link_block_problems(self.BASE), [])

    def test_prepare_refuses_to_write_a_release_below_a_released_section(self):
        # Item 3: with [Unreleased] moved below [1.4.1] (a released-changelog-edit), prepare wrote [1.4.2] below
        # [1.4.1], a release PR that Release rules then failed (placement_problem). prepare now runs the same rule.
        log = move_section(CHANGELOG_TMPL.format(unreleased="\n### Fixed\n- A fix.\n"), "Unreleased", before="1.4.0")
        self.assertEqual([n for n, *_ in r.changelog_sections(log)], ["1.4.1", "Unreleased", "1.4.0"])
        with TempRepo() as repo:
            sh("git", "switch", "-q", "-c", "feature", cwd=repo.root)
            repo.write(r.CHANGELOG, log)
            repo.commit("[Unreleased] below [1.4.1]")
            code, out = quiet(r.main, ["prepare", "--version", "1.4.2", "--date", "2026-12-24", "--no-remote",
                                       "--allow-released-edits", "--write"])
            self.assertEqual(code, 1, out)
            self.assertIn("after this release, CHANGELOG section [1.4.2] must be the newest released section, right "
                          "below '## [Unreleased]', not below [1.4.1]", out)
            self.assertEqual((repo.root / r.CHANGELOG).read_text(encoding="utf-8"), log)  # nothing written
            self.assertIn('"version": "1.4.1"', (repo.root / r.PACKAGE_JSON).read_text(encoding="utf-8"))
        with TempRepo(unreleased="\n### Fixed\n- A fix.\n") as repo:  # in its place, prepare writes the release
            code, out = quiet(r.main, ["prepare", "--version", "1.4.2", "--date", "2026-12-24", "--no-remote", "--write"])
            self.assertEqual(code, 0, out)
            names = [n for n, *_ in r.changelog_sections((repo.root / r.CHANGELOG).read_text(encoding="utf-8"))]
            self.assertEqual(names, ["Unreleased", "1.4.2", "1.4.1", "1.4.0"])

    def test_a_boolean_number_or_unreadable_labels_fail_closed(self):
        # Item 4: bool is an int in Python, so a JSON true or false passed as a PR number; labels that are not label
        # objects with a name failed with a traceback. Both now fail the job with a clear message (fails closed).
        cases = {json.dumps([dict(api_pr(42), number=True)]): "is not a pull request",
                 json.dumps([dict(api_pr(42), number=False)]): "is not a pull request",
                 '[{"number": true}]': "is not a pull request",
                 json.dumps([dict(api_pr(42), labels="skip-changelog")]): "the labels of pull request #42 cannot be read",
                 json.dumps([dict(api_pr(42), labels=["skip-changelog"])]): "the labels of pull request #42 cannot be read",
                 json.dumps([dict(api_pr(42), labels=[{"name": 7}])]): "the labels of pull request #42 cannot be read",
                 json.dumps([dict(api_pr(42), labels=None)]): "the labels of pull request #42 cannot be read"}
        for text, why in cases.items():
            with self.subTest(text=text), tempfile.TemporaryDirectory() as tmp:
                pulls, output = Path(tmp) / "pulls.json", Path(tmp) / "output"
                pulls.write_text(text, encoding="utf-8")
                code, out = quiet(r.main, ["gate-prs", "--head-sha", "h" * 40, "--repo", "me/repo", "--pulls",
                                           str(pulls), "--github-output", str(output)])
                self.assertEqual(code, 1, out)
                self.assertIn(why, out)
                self.assertFalse(output.exists(), "no count for the jobs")
        no_labels = {k: v for k, v in api_pr(42).items() if k != "labels"}  # no key at all: no labels
        self.assertEqual(r.gate_prs([no_labels], "h" * 40, "me/repo"),
                         [{"number": 42, "base": "develop", "head_ref": "feature", "fork": False, "labels": []}])


class CfePinTests(unittest.TestCase):
    """#213: every release PR states whether the head-to-head suite's CSharpFunctionalExtensions pin is current, as
    headtohead.py cfe-latest reports it. The maintainer's decision: a newer CFE warns, it does not block a release;
    NuGet out of reach is "unknown", never a pass. NuGet is never reached here: cfe_latest_run is replaced."""

    CURRENT = (0, "CFE on NuGet: 3.7.0; pinned: 3.7.0\n")
    NEWER = (1, "CFE on NuGet: 3.8.0; pinned: 3.7.0 (update Directory.Packages.props, restore, then cfe-pin)\n")
    UNREACHABLE = (2, "CFE on NuGet: unknown (https://api.nuget.org/v3-flatcontainer/csharpfunctionalextensions/"
                      "index.json could not be read: URLError: <urlopen error [Errno 8] nodename nor servname provided, "
                      "or not known>); pinned: 3.7.0\n")

    def status(self, result):
        with mock.patch.object(r, "cfe_latest_run", return_value=result):
            return r.cfe_pin_status()

    def test_current_not_current_or_unknown(self):
        state, line = self.status(self.CURRENT)
        self.assertEqual(state, "current")
        self.assertEqual(line, "The CFE pin is current: the head-to-head suite pins CSharpFunctionalExtensions 3.7.0, "
                               "NuGet's newest stable version (headtohead.py cfe-latest).")
        state, line = self.status(self.NEWER)
        self.assertEqual(state, "not current")
        self.assertIn("NuGet's newest stable CSharpFunctionalExtensions is 3.8.0, the head-to-head suite pins 3.7.0", line)
        self.assertIn('This does not block the release; moving the pin needs new published runs '
                      '(dotnet/benchmarks/HeadToHead/README.md, "A new CFE version")', line)
        state, line = self.status(self.UNREACHABLE)
        self.assertEqual(state, "unknown")
        self.assertIn("Whether the CFE pin is current is unknown: headtohead.py cfe-latest could not tell (exit 2: CFE on "
                      "NuGet: unknown (https://api.nuget.org/", line)
        self.assertIn("This does not block the release; run `python3 -B {} cfe-latest` again".format(r.CFE_TOOL), line)
        # Anything but exactly "current" or "not current" is unknown, never a pass. Exit 1 alone is not "not current":
        # before #213, cfe-latest also exited 1 with a traceback when NuGet could not be reached.
        for result, detail in (
                ((1, "Traceback (most recent call last):\nurllib.error.URLError: <urlopen error timed out>\n"),
                 "exit 1: urllib.error.URLError: <urlopen error timed out>"),
                ((1, "::error title=Head-to-head::catalogue.json: must be an object with schema 1\n"), "exit 1: ::error"),
                ((None, "{} is missing".format(r.CFE_TOOL)), "({} is missing)".format(r.CFE_TOOL)),
                ((0, "CFE on NuGet: 3.8.0; pinned: 3.7.0\n"), "exit 0: CFE on NuGet: 3.8.0"),
                ((1, "CFE on NuGet: 3.7.0; pinned: 3.7.0\n"), "exit 1: CFE on NuGet: 3.7.0"),
                ((0, "CFE on NuGet: 3.7.0; pinned: 3.7.0\nCFE on NuGet: 3.8.0; pinned: 3.7.0\n"), "exit 0: "),
                ((0, ""), "exit 0: no output"),
                ((None, "timed out after 120 seconds"), "(timed out after 120 seconds)")):
            with self.subTest(result=result):
                state, line = self.status(result)
                self.assertEqual(state, "unknown", line)
                self.assertIn(detail, line)

    def test_the_versions_in_the_line_are_numbers(self):
        # Item 3 of the review of #246: any token read as a version, so "unknown" with exit 1 read as "not current".
        for result in ((1, "CFE on NuGet: unknown; pinned: 3.7.0\n"), (1, "CFE on NuGet: 3.8.0x; pinned: 3.7.0\n"),
                       (1, "CFE on NuGet: 3.8.0; pinned: 3.7.0x\n"), (1, "CFE on NuGet: 3.8; pinned: v3.7.0\n"),
                       (0, "CFE on NuGet: latest; pinned: latest\n")):
            with self.subTest(result=result):
                self.assertEqual(self.status(result)[0], "unknown")
        self.assertEqual(self.status((1, "CFE on NuGet: 3.7.0.1; pinned: 3.7.0 (update ...)\n"))[0], "not current")
        self.assertEqual(self.status((0, "CFE on NuGet: 3.7.0.1; pinned: 3.7.0.1\n"))[0], "current")

    def test_no_path_exits_non_zero(self):
        # Item 1 of the review of #246: output that is not UTF-8, an exception while running or reading the tool, and a
        # summary or output file that cannot be written made cfe-check exit 1. Each is now unknown or a warning, exit 0.
        with tempfile.TemporaryDirectory() as tmp:
            old = os.getcwd()
            os.chdir(tmp)
            try:
                Path(r.CFE_TOOL).parent.mkdir(parents=True)
                Path(r.CFE_TOOL).write_text("import sys\nsys.stdout.buffer.write(b'bad \\xff\\xfe bytes\\n')\nsys.exit(1)\n",
                                            encoding="utf-8")
                code, out = r.cfe_latest_run()
                self.assertEqual((code, out), (1, "bad \ufffd\ufffd bytes\n"))
                state, line = r.cfe_pin_status()
                self.assertEqual(state, "unknown")
                self.assertIn("(exit 1: bad \\ufffd\\ufffd bytes)", line)  # ASCII, for the annotation in any locale
                code, out = quiet(r.main, ["cfe-check"])
                self.assertEqual(code, 0, out)
                self.assertTrue(out.startswith("::warning title=CFE pin::Whether the CFE pin is current is unknown"), out)
            finally:
                os.chdir(old)
        for failure in (RuntimeError("boom"), UnicodeDecodeError("utf-8", b"\xff", 0, 1, "invalid start byte"),
                        MemoryError()):
            with self.subTest(failure=failure), mock.patch.object(r, "cfe_latest_run", side_effect=failure):
                state, line = r.cfe_pin_status()
                self.assertEqual(state, "unknown")
                self.assertIn("cfe-check failed ({}".format(type(failure).__name__), line)
                code, out = quiet(r.main, ["cfe-check"])
                self.assertEqual(code, 0, out)
        with mock.patch.object(r, "cfe_judge", side_effect=IndexError("parse")):
            self.assertEqual(r.cfe_pin_status()[0], "unknown")
        with tempfile.TemporaryDirectory() as tmp, mock.patch.object(r, "cfe_latest_run", return_value=self.CURRENT):
            missing = str(Path(tmp) / "no-such-dir" / "file")
            with mock.patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": missing}):
                code, out = quiet(r.main, ["cfe-check", "--summary", "--github-output", missing])
            self.assertEqual(code, 0, out)
            self.assertIn("::notice title=CFE pin::The CFE pin is current", out)
            self.assertIn("::warning title=CFE pin::cannot write the job summary (", out)
            self.assertIn("::warning title=CFE pin::cannot write --github-output (", out)
            self.assertFalse(Path(missing).parent.exists())

    def test_the_command_warns_and_never_fails(self):
        for result, level, state in ((self.CURRENT, "notice", "current"), (self.NEWER, "warning", "not current"),
                                     (self.UNREACHABLE, "warning", "unknown")):
            with self.subTest(state), tempfile.TemporaryDirectory() as tmp, \
                    mock.patch.object(r, "cfe_latest_run", return_value=result):
                summary, output = Path(tmp) / "summary.md", Path(tmp) / "output"
                with mock.patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(summary)}):
                    code, out = quiet(r.main, ["cfe-check", "--summary", "--github-output", str(output)])
                self.assertEqual(code, 0, out)
                _, line = r.cfe_pin_status()
                self.assertEqual(out, "::{} title=CFE pin::{}\n".format(level, line))
                self.assertEqual(summary.read_text(encoding="utf-8"), "### CFE pin: {}\n\n{}\n\n".format(state, line))
                self.assertEqual(output.read_text(encoding="utf-8"), "cfe_state={}\ncfe={}\n".format(state, line))
                summary.unlink()
                with mock.patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(summary)}):
                    self.assertEqual(quiet(r.main, ["cfe-check"])[0], 0)
                self.assertFalse(summary.exists(), "the summary only with --summary")

    def test_it_runs_the_suite_tool(self):
        with tempfile.TemporaryDirectory() as tmp:
            old = os.getcwd()
            os.chdir(tmp)
            try:
                self.assertEqual(r.cfe_latest_run(), (None, "{} is missing".format(r.CFE_TOOL)))
                Path(r.CFE_TOOL).parent.mkdir(parents=True)
                Path(r.CFE_TOOL).write_text("import sys\nprint('args', sys.argv[1:])\nsys.exit(1)\n", encoding="utf-8")
                self.assertEqual(r.cfe_latest_run(), (1, "args ['cfe-latest']\n"))
            finally:
                os.chdir(old)

    def test_only_a_release_pr_states_it(self):
        args = argparse.Namespace(no_remote=True, skip_npm=True)
        cfe = [sys.executable, ".github/scripts/release.py", "cfe-check", "--summary"]
        self.assertIn(cfe, r.gate_commands("rules", gate_pr(1, "main", "release/v1.7.0"), args))
        for pr in (gate_pr(1), gate_pr(2, "develop", "release/v1.7.0"), gate_pr(3, "main", "feature"),
                   gate_pr(4, "develop", "back-merge/v1.6.0"), gate_pr(5, "main", "release/v1.7.0", fork=True)):
            with self.subTest(pr=pr):
                self.assertNotIn(cfe, r.gate_commands("rules", pr, args))
        for check in ("package", "tooling"):
            self.assertNotIn(cfe, r.gate_commands(check, gate_pr(1, "main", "release/v1.7.0"), args))

    def test_prepare_release_puts_it_in_the_release_pr(self):
        # The release PR's body and the run summary of Prepare release say it too (Release rules repeats it on every
        # run of the release PR). An empty output still says "unknown", never nothing.
        text = (Path(r.__file__).resolve().parents[1] / "workflows" / "release-prepare.yml").read_text(encoding="utf-8")
        step = text.index("      - name: CFE pin (headtohead.py cfe-latest)\n        id: cfe\n")
        self.assertLess(text.index("python3 .github/scripts/release.py prepare"), step)
        self.assertIn('run: python3 .github/scripts/release.py cfe-check --github-output "$GITHUB_OUTPUT"',
                      text[step:step + 600])
        self.assertNotIn("continue-on-error", text)
        self.assertEqual(text.count("          CFE: ${{ steps.cfe.outputs.cfe }}\n"), 2)
        line = 'echo "**CFE pin:** ${CFE:-unknown: the CFE pin step wrote nothing.}"'
        self.assertEqual(text.count(line), 2)
        body = text[text.index("Release **v$VERSION** of"):text.index("gh pr create --base main")]
        self.assertIn(line, body)
        self.assertLess(body.index(line), body.index('echo "## Release notes"'))
        summary = text[text.index("      - name: Release notes\n"):text.index("      - name: Push release branch")]
        self.assertIn(line, summary)
        self.assertIn("GITHUB_STEP_SUMMARY", summary)
        for cfe in ("", "The CFE pin is current: the head-to-head suite pins CSharpFunctionalExtensions 3.7.0."):
            with self.subTest(cfe=cfe):
                out = subprocess.run(["bash", "-c", line], env=dict(os.environ, CFE=cfe), stdout=subprocess.PIPE,
                                     text=True, check=True).stdout
                self.assertEqual(out, "**CFE pin:** {}\n".format(cfe or "unknown: the CFE pin step wrote nothing."))


if __name__ == "__main__":
    unittest.main(verbosity=1)
