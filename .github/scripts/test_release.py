#!/usr/bin/env python3
"""Unit tests for release.py. Run: python3 .github/scripts/test_release.py"""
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

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import release as r  # noqa: E402
import datetime  # noqa: E402

# Pin "today" so dated fixtures (2026-12-24 and so on) are never "in the future".
r.today = lambda: datetime.date(2026, 12, 24)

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


def folded_values(text):
    """{(section, key): value} for the '>-' scalars of package-gate.yml, folded into one line as YAML does.

    section is the job id, or 'concurrency'. Every line of those scalars has the same indentation in the file,
    so folding is joining the lines with spaces (the test fails if that stops being true).
    """
    out, section, lines = {}, None, text.split("\n")
    for i, line in enumerate(lines):
        m = re.match(r"^(?:  ([a-z-]+)|(concurrency)):\s*$", line)
        if m:
            section = m.group(1) or m.group(2)
        m = re.match(r"^(\s+)(name|if|group): >-\s*$", line)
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
    """Evaluate a GitHub Actions expression (the subset package-gate.yml uses) against a context dict."""
    def get(path):
        cur = ctx
        for part in path.split(".")[1:]:
            cur = cur.get(part) if isinstance(cur, dict) else None
        return cur
    parts = re.split(r"('[^']*')", expr)
    for i in range(0, len(parts), 2):  # code, not string literals
        code = parts[i].replace("&&", " and ").replace("||", " or ").replace("!=", " NE ")
        code = code.replace("!", " not ").replace(" NE ", " != ")
        parts[i] = re.sub(r"\bgithub(?:\.[A-Za-z_]+)+", lambda m: "get({!r})".format(m.group(0)), code)
    env = {"get": get, "fromJSON": json.loads,
           "contains": lambda seq, item: item is not None and str(item).lower() in [str(s).lower() for s in seq],
           "format": lambda f, *a: re.sub(r"\{(\d+)\}", lambda m: str(a[int(m.group(1))]), f)}
    return eval("".join(parts), {"__builtins__": {}}, env)  # noqa: S307 (our own workflow file)


def gh_render(template, ctx):
    return re.sub(r"\$\{\{(.*?)\}\}", lambda m: str(gh_eval(m.group(1), ctx)), template)


def pr_event(action, state="open", label=None):
    event = {"action": action, "pull_request": {"state": state, "number": 42}}
    if label:
        event["label"] = {"name": label}
    return {"event_name": "pull_request", "event": event, "ref": "refs/pull/42/merge", "run_id": 99}


class GateTriggerTests(unittest.TestCase):
    """#136 items 2 and 3: which events run which Package gate job, and under which name.

    #138 review: for the merge box, the newest run of the workflow on the PR's head commit replaces the older ones,
    so any event of an open PR, every label included, must run all three jobs under their required names.
    """

    EVENTS = {
        "push": ({"event_name": "push", "event": {}, "ref": "refs/heads/main", "run_id": 99},
                 {"package-content", "release-tooling"}),
        "workflow_dispatch": ({"event_name": "workflow_dispatch", "event": {}, "ref": "refs/heads/develop",
                               "run_id": 99}, {"package-content", "release-tooling"}),
    }
    ALL = set(REQUIRED)
    for action in ("opened", "synchronize", "reopened"):
        EVENTS[action] = (pr_event(action), ALL)
    LABELS = ("skip-changelog", "released-changelog-edit", "breaking-change", "needs-approval",  # read by the jobs
              "risk:high", "fallback-review", "codex-review-failed", "documentation", "some-new-label")  # not read
    for label in LABELS:
        for action in ("labeled", "unlabeled"):
            EVENTS["{} {}".format(action, label)] = (pr_event(action, label=label), ALL)
            EVENTS["{} {} on a closed PR".format(action, label)] = (pr_event(action, "closed", label), set())
    EVENTS["synchronize on a closed PR"] = (pr_event("synchronize", "closed"), set())

    def setUp(self):
        self.values = folded_values(GATE_YML.read_text(encoding="utf-8"))

    def test_each_job_runs_exactly_when_it_carries_its_required_name(self):
        for event, (ctx, runs) in self.EVENTS.items():
            for job, required in REQUIRED.items():
                with self.subTest(event=event, job=job):
                    runs_now = bool(gh_eval(self.values[(job, "if")].strip()[3:-2], ctx))
                    name = gh_render(self.values[(job, "name")], ctx)
                    self.assertEqual(runs_now, job in runs)
                    if runs_now:
                        self.assertEqual(name, required)
                    else:
                        self.assertNotEqual(name, required)  # a skip must never pass for the required check
                        self.assertTrue(name.endswith(": not run for this event"), name)

    def test_a_skipped_job_is_not_named_after_its_required_check(self):
        # GitHub does not evaluate the name of a skipped job: its check run is named after the expression text
        # (seen in #136 on the idle runs of #138). That text must not be a required name, so the name has to be an
        # expression and not the required name itself, which is the old trap (the static name of #135's skip).
        for job, required in REQUIRED.items():
            with self.subTest(job=job):
                raw = self.values[(job, "name")].strip()
                self.assertTrue(raw.startswith("${{") and raw.endswith("}}"), raw)
                self.assertNotIn(raw[3:-2].strip(), REQUIRED.values())

    def test_no_event_of_an_open_pr_skips_a_job(self):
        # A run that skips the jobs would hide the required checks of the runs before it (#138, finding 1: the
        # fallback-review label blocked #138; on sandbox PR 23 a documentation label made a failing PR clean).
        types = re.search(r"types: \[([^\]]*)\]", GATE_YML.read_text(encoding="utf-8")).group(1).split(", ")
        for action in types:
            for label in (None,) + self.LABELS:
                with self.subTest(action=action, label=label):
                    ctx = pr_event(action, label=label if action in ("labeled", "unlabeled") else None)
                    for job in REQUIRED:
                        self.assertTrue(gh_eval(self.values[(job, "if")].strip()[3:-2], ctx), job)

    def test_a_run_that_runs_nothing_never_cancels_one_that_does(self):
        for event, (ctx, runs) in self.EVENTS.items():
            with self.subTest(event=event):
                group = gh_render(self.values[("concurrency", "group")], ctx)
                prefix = "package-gate-" + ("42" if ctx["event_name"] == "pull_request" else ctx["ref"])
                self.assertEqual(group, prefix if runs else prefix + "-idle-99")

    def test_triggers_and_required_names(self):
        text = GATE_YML.read_text(encoding="utf-8")
        self.assertIn("types: [opened, synchronize, reopened, labeled, unlabeled]", text)
        for name in REQUIRED.values():
            self.assertEqual(text.count("'{}'".format(name)), 1, name)

if __name__ == "__main__":
    unittest.main(verbosity=1)
