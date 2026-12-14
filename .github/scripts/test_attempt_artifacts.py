#!/usr/bin/env python3
"""Unit tests for attempt_artifacts.py (#224, #193). Run: python3 .github/scripts/test_attempt_artifacts.py"""
import contextlib
import io
import json
import os
import re
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import attempt_artifacts as A  # noqa: E402

RUN = 48474360298
HEAD = "963bc4754521f668fb368269bd18ef5b58311358"


def artifact(name, ident, run=RUN, head=HEAD, expired=False):
    return {"id": ident, "name": name, "expired": expired,
            "workflow_run": {"id": run, "head_sha": head, "head_branch": "kwan3854/nope-opt-100"}}


# What GitHub listed for run 48474360298 at attempt 2, a re-run of the failed jobs (#193): the CoreCLR job and the
# Mono player passed in attempt 1 and were not run again; the IL2CPP player failed in both.
LISTED_193 = [artifact("benchmark-players-il2cpp-release-attempt2", 16368798122),
              artifact("benchmark-players-il2cpp-release-attempt1", 16368780426),
              artifact("benchmark-players-mono-attempt1", 16368580385),
              artifact("benchmark-players-coreclr-attempt1", 16368360186)]


def choose(artifacts, attempt=2, slots=(), pattern=None):
    return A.choose(artifacts, RUN, attempt, HEAD, slots, re.compile(pattern) if pattern else None)


class ChooseTests(unittest.TestCase):
    def test_the_run_of_193_reads_the_coreclr_artifact_of_attempt_1(self):
        chosen, problems, notes = choose(LISTED_193, slots=("benchmark-players-coreclr",))
        self.assertEqual(problems, [])
        self.assertEqual({s: a["name"] for s, a in chosen.items()},
                         {"benchmark-players-coreclr": "benchmark-players-coreclr-attempt1"})
        self.assertEqual(notes, ["benchmark-players-coreclr: attempt 1's (this is attempt 2; the job that uploads it "
                                 "did not run again)"])

    def test_each_slot_takes_its_newest_attempt_up_to_this_one(self):
        chosen, problems, _ = choose(LISTED_193, pattern=r"benchmark-players-.+")
        self.assertEqual(problems, [])
        self.assertEqual({s: a["id"] for s, a in chosen.items()}, {
            "benchmark-players-coreclr": 16368360186, "benchmark-players-mono": 16368580385,
            "benchmark-players-il2cpp-release": 16368798122})
        # In attempt 1 (its own job, before the re-run), attempt 2's artifact is not this job's to read.
        chosen, problems, _ = choose(LISTED_193[1:], attempt=1, pattern=r"benchmark-players-.+")
        self.assertEqual(problems, [])
        self.assertEqual(chosen["benchmark-players-il2cpp-release"]["id"], 16368780426)

    def test_a_slot_is_matched_in_full_and_other_names_are_left_alone(self):
        listed = [artifact("code-size-sizes-base-attempt1", 1), artifact("code-size-sizes-nope-attempt2", 2),
                  artifact("code-size-mono-players-attempt1", 3), artifact("code-size-verdict-attempt1", 4),
                  artifact("code-size-sizes-base", 5), artifact("code-size-sizes-both-attempt0", 6),
                  artifact("code-size-sizes-both-attempt01", 7), artifact("other-attempt1", 8)]
        chosen, problems, _ = choose(listed, pattern=r"code-size-(sizes-[a-z0-9-]+|mono-players)")
        self.assertEqual(problems, [])
        self.assertEqual(sorted(a["id"] for a in chosen.values()), [1, 2, 3])
        # A slot named by --slot is matched by its whole name too: "code-size-sizes" is not "code-size-sizes-base".
        chosen, problems, _ = choose(listed, slots=("code-size-sizes",))
        self.assertEqual(chosen, {})
        self.assertEqual(len(problems), 1)
        self.assertIn("no artifact of code-size-sizes in run {} up to attempt 2".format(RUN), problems[0])

    def test_a_missing_slot_fails_and_an_empty_pattern_only_notes(self):
        chosen, problems, notes = choose([], slots=("benchmark-players-coreclr",))
        self.assertEqual(chosen, {})
        self.assertEqual(problems, ["no artifact of benchmark-players-coreclr in run {} up to attempt 2 (named "
                                    "benchmark-players-coreclr-attempt<N>)".format(RUN)])
        chosen, problems, notes = choose([], pattern="code-size-.+")
        self.assertEqual((chosen, problems), ({}, []))
        self.assertEqual(notes, ["no artifact matches code-size-.+ in run {} up to attempt 2".format(RUN)])

    def test_an_artifact_of_another_run_or_commit_or_a_later_attempt_is_never_read(self):
        cases = (
            (artifact("benchmark-players-coreclr-attempt1", 9, run=1), "names run 1 at"),
            (artifact("benchmark-players-coreclr-attempt1", 9, head="b" * 40), "at '{}', not run".format("b" * 40)),
            (dict(artifact("benchmark-players-coreclr-attempt1", 9), workflow_run=None), "names run None at None"),
            (artifact("benchmark-players-coreclr-attempt3", 9), "is of attempt 3, after this job's attempt 2"),
        )
        for bad, text in cases:
            with self.subTest(text):
                chosen, problems, _ = choose([bad], slots=("benchmark-players-coreclr",))
                self.assertEqual(chosen, {})
                self.assertTrue(any(text in p for p in problems), problems)
                # Beside a good artifact of the slot, it still fails the step: something is not as it should be.
                chosen, problems, _ = choose([bad, LISTED_193[3]], slots=("benchmark-players-coreclr",))
                self.assertEqual(chosen["benchmark-players-coreclr"]["id"], 16368360186)
                self.assertEqual(len(problems), 1, problems)

    def test_two_artifacts_of_one_name_and_an_expired_newest_fail_closed(self):
        chosen, problems, _ = choose([LISTED_193[3], dict(LISTED_193[3], id=1)], slots=("benchmark-players-coreclr",))
        self.assertEqual(len(problems), 1)
        self.assertIn("two artifacts are named benchmark-players-coreclr-attempt1 (ids 16368360186 and 1)", problems[0])
        listed = [artifact("benchmark-players-coreclr-attempt2", 2, expired=True), LISTED_193[3]]
        chosen, problems, _ = choose(listed, slots=("benchmark-players-coreclr",))
        self.assertEqual(chosen, {})
        self.assertEqual(problems, ["benchmark-players-coreclr-attempt2 (id 2), the newest artifact of "
                                    "benchmark-players-coreclr, has expired"])
        # Not known to be unexpired is not unexpired.
        chosen, problems, _ = choose([{k: v for k, v in LISTED_193[3].items() if k != "expired"}],
                                     slots=("benchmark-players-coreclr",))
        self.assertEqual(chosen, {})
        self.assertIn("has expired", problems[0])

    def test_an_artifact_without_a_name_or_an_id_fails(self):
        for bad in ({"name": "x-attempt1"}, {"id": 1}, "x", {"id": "1", "name": "x-attempt1"}):
            with self.subTest(bad=bad):
                _, problems, _ = choose([bad], pattern=".+")
                self.assertEqual(len(problems), 1)
                self.assertIn("without a name or an id", problems[0])


class RunTests(unittest.TestCase):
    def test_the_run_is_the_jobs_own(self):
        run = {"id": RUN, "run_attempt": 2, "head_sha": HEAD}
        self.assertEqual(A.run_problems(run, RUN, 2, HEAD), [])
        self.assertEqual(A.run_problems(dict(run, id=1), RUN, 2, HEAD), ["the API answered run 1 for run {}".format(RUN)])
        self.assertEqual(A.run_problems(run, RUN, 1, HEAD),
                         ["run {} is at attempt 2, but this job runs in attempt 1".format(RUN)])
        self.assertEqual(A.run_problems(dict(run, head_sha="c" * 40), RUN, 2, HEAD),
                         ["run {} has the head commit '{}', not {}".format(RUN, "c" * 40, HEAD)])
        self.assertEqual(len(A.run_problems({}, RUN, 2, HEAD)), 3)
        self.assertEqual(A.run_problems([], RUN, 2, HEAD), ["run {}: not an object".format(RUN)])


class MainTests(unittest.TestCase):
    """The script as a step runs it, with gh mocked."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.out = os.path.join(self.tmp.name, "run")
        self.summary = os.path.join(self.tmp.name, "summary.md")
        self.run_answer = {"id": RUN, "run_attempt": 2, "head_sha": HEAD}
        self.pages = [{"total_count": 4, "artifacts": LISTED_193[:2]}, {"total_count": 4, "artifacts": LISTED_193[2:]}]
        self.calls = []
        self.fail_download = False

    def gh(self, *args):
        self.calls.append(args)
        if args == ("api", "repos/o/r/actions/runs/{}".format(RUN)):
            return json.dumps(self.run_answer)
        if args == ("api", "--paginate", "repos/o/r/actions/runs/{}/artifacts?per_page=100".format(RUN)):
            return "".join(json.dumps(p) for p in self.pages)
        if args[:2] == ("run", "download"):
            if self.fail_download:
                raise A.GateError("gh run download failed: HTTP 410")
            dest = args[args.index("--dir") + 1]
            with open(os.path.join(dest, "f.json"), "w", encoding="utf-8") as fh:
                fh.write(args[args.index("--name") + 1])
            return ""
        raise AssertionError(args)

    def main(self, *extra, head=HEAD, attempt="2"):
        argv = ["--repo", "o/r", "--run-id", str(RUN), "--attempt", attempt, "--head-sha", head, "--out", self.out,
                "--summary", self.summary] + list(extra)
        buf = io.StringIO()
        with mock.patch.object(A, "gh", side_effect=self.gh), contextlib.redirect_stdout(buf), \
                contextlib.redirect_stderr(io.StringIO()):
            code = A.main(argv)
        return code, buf.getvalue()

    def test_each_artifact_goes_to_its_own_folder(self):
        code, out = self.main("--slot", "benchmark-players-coreclr", "--pattern", "benchmark-players-[a-z0-9-]+")
        self.assertEqual(code, 0, out)
        downloads = [c for c in self.calls if c[:2] == ("run", "download")]
        self.assertEqual(sorted(c[c.index("--name") + 1] for c in downloads), [
            "benchmark-players-coreclr-attempt1", "benchmark-players-il2cpp-release-attempt2",
            "benchmark-players-mono-attempt1"])
        for c in downloads:
            self.assertEqual(c[:5], ("run", "download", str(RUN), "--repo", "o/r"))
            name = c[c.index("--name") + 1]
            with open(os.path.join(self.out, name, "f.json"), encoding="utf-8") as fh:
                self.assertEqual(fh.read(), name)
        with open(self.summary, encoding="utf-8") as fh:
            summary = fh.read()
        self.assertIn("| benchmark-players-coreclr | benchmark-players-coreclr-attempt1 (id 16368360186) | 1 (an earlier "
                      "attempt's) |", summary)
        self.assertIn("| benchmark-players-il2cpp-release | benchmark-players-il2cpp-release-attempt2 (id 16368798122) "
                      "| 2 |", summary)
        self.assertNotIn("::error", out)

    def test_flat_puts_the_one_slots_files_in_out(self):
        code, out = self.main("--slot", "benchmark-players-coreclr", "--flat")
        self.assertEqual(code, 0, out)
        with open(os.path.join(self.out, "f.json"), encoding="utf-8") as fh:
            self.assertEqual(fh.read(), "benchmark-players-coreclr-attempt1")
        self.assertEqual(os.listdir(self.out), ["f.json"])
        for extra in (("--slot", "a", "--slot", "b"), ("--slot", "a", "--pattern", "b"), ("--pattern", "b")):
            with self.subTest(extra=extra):
                code, out = self.main(*(extra + ("--flat",)))
                self.assertEqual(code, 1, out)
                self.assertIn("--flat puts one artifact's files in --out", out)

    def test_it_fails_closed(self):
        cases = [
            ("a missing slot", lambda: None, ("--slot", "benchmark-players-mono-aa"), "no artifact of benchmark-players"),
            ("another head commit", lambda: None, ("--slot", "x", "--head", "c" * 40), "has the head commit"),
            ("another attempt", lambda: None, ("--slot", "x", "--attempt", "1"), "is at attempt 2"),
            ("pages that do not add up", lambda: self.pages.pop(), ("--slot", "x"), "2 listed of 4"),
            ("a page that is not one", lambda: self.pages.append([]), ("--slot", "x"), "a page is not"),
            ("a download that fails", lambda: setattr(self, "fail_download", True),
             ("--slot", "benchmark-players-coreclr"), "HTTP 410"),
            ("no slot and no pattern", lambda: None, (), "--slot, --pattern or both"),
            ("a pattern that is not one", lambda: None, ("--pattern", "("), "not a regular expression"),
            ("a head that is not a SHA", lambda: None, ("--slot", "x", "--head", "main"), "full commit SHA"),
            ("an attempt 0", lambda: None, ("--slot", "x", "--attempt", "0"), "numbers from 1"),
        ]
        for what, arrange, extra, text in cases:
            with self.subTest(what):
                self.setUp()
                arrange()
                extra = list(extra)
                head, attempt = HEAD, "2"
                if "--head" in extra:
                    i = extra.index("--head")
                    head = extra[i + 1]
                    del extra[i:i + 2]
                if "--attempt" in extra:
                    i = extra.index("--attempt")
                    attempt = extra[i + 1]
                    del extra[i:i + 2]
                code, out = self.main(*extra, head=head, attempt=attempt)
                self.assertEqual(code, 1, out)
                self.assertIn("::error title=Artifacts of the newest attempts::", out)
                self.assertIn(text, out)

    def test_a_problem_downloads_nothing(self):
        # #249 (the review of #235): main downloaded the slots it had chosen and wrote the summary before it looked at
        # the problems, so two artifacts of one name went to `gh run download --name` (ambiguous), and the tracking
        # issue's step (continue-on-error) read some slots as if they were all.
        cases = [
            ("two artifacts of one name", artifact("benchmark-players-coreclr-attempt1", 16368360999),
             "two artifacts are named benchmark-players-coreclr-attempt1"),
            ("a later attempt's", artifact("benchmark-players-mono-attempt3", 16368999999), "after this job's attempt 2"),
            ("another commit's", artifact("benchmark-players-mono-attempt2", 16368999998, head="d" * 40),
             "not run {} at {}: not read".format(RUN, HEAD)),
            ("an expired newest", artifact("benchmark-players-mono-attempt2", 16368999997, expired=True), "has expired"),
        ]
        for what, extra_artifact, text in cases:
            for extra in (("--pattern", "benchmark-players-.+"), ("--slot", "benchmark-players-coreclr", "--pattern",
                                                                   "benchmark-players-.+")):
                with self.subTest(what, extra=extra):
                    self.setUp()
                    self.pages[1] = {"total_count": 5, "artifacts": LISTED_193[2:] + [extra_artifact]}
                    self.pages[0]["total_count"] = 5
                    code, out = self.main(*extra)
                    self.assertEqual(code, 1, out)
                    self.assertIn(text, out)
                    self.assertEqual([c for c in self.calls if c[:2] == ("run", "download")], [])
                    self.assertFalse(os.path.exists(self.out), out)
                    self.assertFalse(os.path.exists(self.summary), out)
        # A slot that --slot names and the run lacks, next to slots that --pattern finds, downloads nothing either.
        self.setUp()
        code, out = self.main("--slot", "benchmark-players-mono-aa", "--pattern", "benchmark-players-.+")
        self.assertEqual(code, 1, out)
        self.assertIn("no artifact of benchmark-players-mono-aa", out)
        self.assertEqual([c for c in self.calls if c[:2] == ("run", "download")], [])

    def test_gh_that_cannot_start_or_answers_garbage(self):
        with mock.patch.object(A.subprocess, "run", side_effect=FileNotFoundError("gh")):
            with self.assertRaisesRegex(A.GateError, "cannot be started"):
                A.gh("api", "x")
        for text, error in (("", "answered with nothing"), ("{", "not JSON"), ("<html>", "not JSON")):
            with self.assertRaisesRegex(A.GateError, error):
                A.json_values("x", text)
        self.assertEqual(A.json_values("x", '{"a": 1}\n{"a": 2}'), [{"a": 1}, {"a": 2}])


if __name__ == "__main__":
    unittest.main()
