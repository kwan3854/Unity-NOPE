#!/usr/bin/env python3
"""Unit tests for release.py. Run: python3 .github/scripts/test_release.py"""
import contextlib
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import release as r  # noqa: E402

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
        problems, _ = r.validate_new_version(version, "1.4.1", self.tags, set(kinds))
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
        ok = lambda v: r.validate_new_version(v, "2.0.0-preview.1", tags, {"fixed"})[0]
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
            code, out = quiet(r.main, args)
            self.assertEqual(code, 0, out)  # same repository: treated as a back-merge
            code, out = quiet(r.main, args + ["--from-fork"])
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


if __name__ == "__main__":
    unittest.main(verbosity=1)
