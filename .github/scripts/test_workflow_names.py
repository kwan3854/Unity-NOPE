#!/usr/bin/env python3
"""Which events run the jobs of the suite gates that may become required, and under which name (#133 review).

GitHub counts a skipped job as passed, so a job that may become a required check must never be skipped under its
required name: its `name:` carries the condition of its `if:`, and a skipped job's check run is named after the
text of that expression (#136, #138; .github/scripts/test_release.py checks the Package gate the same way).
Also: the Mono jobs of unity-tests.yml run a test mode again only after a crash before results (#320,
.github/scripts/unity_retry.py), and every other failure keeps the job red.
Run: python3 .github/scripts/test_workflow_names.py"""
import contextlib
import io
import itertools
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import unity_retry  # noqa: E402

WORKFLOWS = Path(__file__).resolve().parents[1] / "workflows"
RATCHET_YML = WORKFLOWS / "ratchet.yml"
UNITY_YML = WORKFLOWS / "unity-tests.yml"
DOTNET_YML = WORKFLOWS / "dotnet-ci.yml"
CODE_SIZE_YML = WORKFLOWS / "code-size.yml"
# #83: the code-size gate's verdict, to become required on develop after its first green run.
CODE_SIZE = "Code size and stripped players"
RATCHET = {"ratchet": "Ratchet"}
UNITY = {"mono-awaitable-tests": "Mono (EditMode + PlayMode, Awaitable) — Unity 6000.0.85f2",
         "il2cpp-awaitable-player-tests": "IL2CPP (Linux Standalone Player, Awaitable) — Unity 6000.0.85f2"}
# The nine required checks of develop; this PR must not rename any of them.
REQUIRED_TODAY = (
    "Format (dotnet format --verify-no-changes)",
    "Build, analyzers, API gate, tests (ubuntu-latest)",
    "Build, analyzers, API gate, tests (windows-latest)",
    "Benchmark smoke (BenchmarkDotNet --job dry)",
    "Package content (.meta, artifacts, package.json, npm pack)",
    "Release rules (CHANGELOG / version)",
    "Release tooling tests + dry run",
    "Compile with NOPE_UNITASK + NOPE_AWAITABLE",
    "Mono (EditMode + PlayMode) — Unity 6000.0.85f2",
)


def folded_values(text):
    """{(section, key): value} of name and if of each job and of the concurrency group ('>-' scalars folded)."""
    out, section, lines = {}, None, text.split("\n")
    for i, line in enumerate(lines):
        m = re.match(r"^(?:  ([a-z0-9-]+)|(concurrency)):\s*$", line)
        if m:
            section = m.group(1) or m.group(2)
        m = re.match(r"^(    )(name|if): (.*)$", line) or re.match(r"^(  )(group): (.*)$", line)
        if not m:
            continue
        if m.group(3).strip() != ">-":
            out.setdefault((section, m.group(2)), m.group(3).strip())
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
    """Evaluate the subset of GitHub Actions expressions these files use (github.*, needs.*, steps.*, always(),
    !cancelled()). cancelled() is ctx["cancelled"]: whether the run was cancelled (False when not given)."""
    def get(path):
        cur = ctx
        for part in path.split("."):
            cur = cur.get(part) if isinstance(cur, dict) else None
        return cur
    parts = re.split(r"('[^']*')", expr)
    for i in range(0, len(parts), 2):  # code, not string literals
        code = parts[i].replace("cancelled()", "CANCELLED").replace("always()", "True")
        code = code.replace("&&", " and ").replace("||", " or ")
        code = code.replace("!=", " NE ").replace("!", " not ").replace(" NE ", " != ")
        parts[i] = re.sub(r"\b(?:github|needs|steps)(?:\.[A-Za-z_][\w-]*)+", lambda m: "get({!r})".format(m.group(0)),
                          code)
    env = {"get": get, "False": False, "True": True, "CANCELLED": bool(ctx.get("cancelled")),
           "format": lambda f, *a: re.sub(r"\{(\d+)\}", lambda m: str(a[int(m.group(1))]), f)}
    return eval("".join(parts), {"__builtins__": {}}, env)  # noqa: S307 (our own workflow files)


def gh_render(template, ctx):
    return re.sub(r"\$\{\{(.*?)\}\}", lambda m: str(gh_eval(m.group(1), ctx)), template)


def job_steps(text, job):
    """The steps of a job as dicts: name, id, if, uses, run (a `|` block, unindented; a `>-` one folded) and env."""
    lines = text.split("\n")
    start = lines.index("  {}:".format(job))
    end = next((i for i in range(start + 1, len(lines)) if re.match(r"^  [a-z0-9-]+:\s*$", lines[i])), len(lines))
    steps, cur, i = [], None, start + 1
    while i < end:
        line = lines[i]
        m = re.match(r"^      - (.*)$", line)
        if m:
            cur = {"env": {}}
            steps.append(cur)
            line = "        " + m.group(1)
        m = re.match(r"^        ([a-z-]+):(?: (.*))?$", line) if cur is not None else None
        if m:
            key, value = m.group(1), (m.group(2) or "").strip()
            if key == "run" and value in ("|", ">-"):
                body = []
                while i + 1 < end and (not lines[i + 1].strip() or lines[i + 1].startswith("          ")):
                    i += 1
                    body.append(lines[i][10:])
                while body and not body[-1].strip():
                    body.pop()
                value = "\n".join(body) + "\n" if value == "|" else " ".join(b.strip() for b in body)
            elif key == "env":
                while i + 1 < end and lines[i + 1].startswith("          "):
                    i += 1
                    k, v = lines[i].strip().split(": ", 1)
                    cur["env"][k] = v
                value = None
            if value is not None:
                cur[key] = value
        i += 1
    return steps


def job_mapping(text, job, key):
    """{name: value} of a job-level mapping such as env: or outputs:, as written; None when the job has none."""
    lines = text.split("\n")
    start = lines.index("  {}:".format(job))
    end = next((i for i in range(start + 1, len(lines)) if re.match(r"^  [a-z0-9-]+:\s*$", lines[i])), len(lines))
    try:
        at = lines.index("    {}:".format(key), start, end)
    except ValueError:
        return None
    out = {}
    for line in lines[at + 1:end]:
        if not line.startswith("      ") or line.startswith("       "):
            break
        k, v = line.strip().split(": ", 1)
        assert k not in out, "repeated key " + k
        out[k] = v
    return out


def step(steps, name_or_id):
    found = [s for s in steps if s.get("id") == name_or_id or s.get("name", "").startswith(name_or_id)]
    assert len(found) == 1, (name_or_id, [s.get("name") for s in steps])
    return found[0]


def run_bash(script, env, cwd, path=None):
    """The script as GitHub runs a `shell: bash` step: bash --noprofile --norc -eo pipefail."""
    full = {"PATH": (path + os.pathsep if path else "") + os.environ["PATH"], "HOME": str(cwd), "LC_ALL": "C"}
    full.update(env)
    return subprocess.run(["bash", "--noprofile", "--norc", "-eo", "pipefail", "-c", script], cwd=cwd, env=full,
                          stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, timeout=60)


def condition(value):
    value = value.strip()
    return value[3:-2] if value.startswith("${{") else value


def pr_event(action, state="open", label=None, prs=None, event_name="pull_request"):
    """A pull_request or pull_request_review event; prs is (result of the job prs, count it found)."""
    event = {"action": action, "pull_request": {"state": state, "number": 42, "head": {"sha": "h" * 40}}}
    if label:
        event["label"] = {"name": label}
    result, count = prs or ("success", "1")
    return {"github": {"event_name": event_name, "event": event, "ref": "refs/pull/42/merge", "run_id": 99,
                       "sha": "m" * 40},
            "needs": {"prs": {"result": result, "outputs": {"count": count}}}}


class RatchetWorkflowTests(unittest.TestCase):
    LABELS = ("ratchet-loosening", "needs-approval", "fallback-review", "documentation")
    TYPES = ("opened", "synchronize", "reopened", "edited", "labeled", "unlabeled", "closed")
    REVIEW_TYPES = ("submitted", "edited", "dismissed")

    def setUp(self):
        self.text = RATCHET_YML.read_text(encoding="utf-8")
        self.values = folded_values(self.text)

    def events(self):
        """(what, context, whether the job runs). The PR's own state does not matter: the job prs lists the open PRs
        into develop on the head commit, and the job runs when it found one."""
        push = {"github": {"event_name": "push", "event": {}, "ref": "refs/heads/develop", "run_id": 99, "sha": "p" * 40},
                "needs": {"prs": {"result": "skipped", "outputs": {}}}}
        yield "push", push, True
        for action in self.TYPES:
            for label in (self.LABELS if action in ("labeled", "unlabeled") else (None,)):
                for state in ("open", "closed"):
                    for prs, runs in ((("success", "1"), True), (("success", "2"), True), (("success", "0"), False),
                                      (("failure", None), False), (("cancelled", None), False)):
                        what = "pull_request {} {} on a {} PR, prs {}".format(action, label or "", state, prs)
                        yield what, pr_event(action, state, label, prs), runs
        for action in self.REVIEW_TYPES:
            for state in ("open", "closed"):
                for prs, runs in ((("success", "1"), True), (("success", "2"), True), (("success", "0"), False),
                                  (("failure", None), False), (("cancelled", None), False)):
                    what = "pull_request_review {} on a {} PR, prs {}".format(action, state, prs)
                    yield what, pr_event(action, state, None, prs, event_name="pull_request_review"), runs

    def test_the_job_runs_exactly_when_it_carries_its_name(self):
        for event, ctx, runs in self.events():
            with self.subTest(event=event):
                self.assertEqual(bool(gh_eval(condition(self.values[("ratchet", "if")]), ctx)), runs)
                name = gh_render(self.values[("ratchet", "name")], ctx)
                self.assertEqual(name == RATCHET["ratchet"], runs, name)
                lists = bool(gh_eval(condition(self.values[("prs", "if")]), ctx))
                self.assertEqual(lists, ctx["github"]["event_name"] in ("pull_request", "pull_request_review"))

    def test_runs_on_one_commit_replace_each_other(self):
        for event, ctx, _ in self.events():
            with self.subTest(event=event):
                group = gh_render(self.values[("concurrency", "group")], ctx)
                is_push = ctx["github"]["event_name"] == "push"
                sha = ("p" if is_push else "h") * 40
                self.assertEqual(group, "ratchet-{}-{}".format("push" if is_push else "pr", sha))

    # #152's pattern (Fable, PR #133 delta review, finding 4): the labels come from the API when the run starts, never
    # from the event; a base changed to develop (edited) runs the check; a fresh merge into develop's tip.
    def test_the_labels_come_from_the_api_and_every_event_runs_it(self):
        self.assertIn("types: [{}]".format(", ".join(self.TYPES)), self.text)
        self.assertIn("pull_request_review:", self.text)
        self.assertIn("types: [{}]".format(", ".join(self.REVIEW_TYPES)), self.text)
        self.assertNotIn("github.event.pull_request.labels", self.text)
        self.assertIn('--list-prs "$HEAD_SHA" --pulls "$pulls" --github-output "$GITHUB_OUTPUT"', self.text)
        self.assertIn('--judge-head "$HEAD_SHA" --prs "$PRS"', self.text)
        self.assertIn('--allow-if-merged-pr-labelled "$GITHUB_SHA"', self.text)
        self.assertIn('if [ "$EVENT" = pull_request ] || [ "$EVENT" = pull_request_review ]; then', self.text)
        self.assertEqual(self.text.count("pull-requests: read"), 2)
        self.assertNotIn("issues: read", self.text)
        self.assertNotIn("actions: read", self.text)

    def test_a_skipped_job_is_not_named_after_its_check(self):
        raw = self.values[("ratchet", "name")].strip()
        self.assertTrue(raw.startswith("${{") and raw.endswith("}}"), raw)
        self.assertEqual(self.text.count("'Ratchet'"), 1)

    def test_closing_one_of_two_prs_judges_the_other_again(self):
        # #237 (as the Package gate since #236): two open PRs on one commit share the verdict. Closing (or merging) one
        # of them started no run, so the other kept a verdict that was the closed one's until its next event. Now a
        # `closed` event runs the check: with another open PR into develop on the commit, the job judges it under its
        # required name; with none left, or when listing the PRs fails, it is skipped under another name.
        types = re.search(r"types: \[([^\]]*)\]", self.text).group(1).split(", ")
        self.assertIn("closed", types)
        for prs, runs in ((("success", "1"), True), (("success", "2"), True), (("success", "0"), False),
                          (("failure", None), False)):
            with self.subTest(prs=prs):
                ctx = pr_event("closed", "closed", prs=prs)
                self.assertEqual(bool(gh_eval(condition(self.values[("ratchet", "if")]), ctx)), runs)
                self.assertEqual(gh_render(self.values[("ratchet", "name")], ctx) == RATCHET["ratchet"], runs)
                self.assertEqual(gh_render(self.values[("concurrency", "group")], ctx), "ratchet-pr-" + "h" * 40)

    def test_pull_request_review_reports_the_same_required_check_and_shares_concurrency(self):
        # #161: submitting or dismissing a review re-runs Ratchet on the head commit under its exact required name,
        # shares the PR concurrency group with pull_request events so label+review never race, and skips under the
        # non-required name when no open PR into develop has that head (e.g. a review on a PR into main).
        for action in self.REVIEW_TYPES:
            for prs, runs in ((("success", "1"), True), (("success", "2"), True), (("success", "0"), False),
                              (("failure", None), False)):
                with self.subTest(action=action, prs=prs):
                    ctx = pr_event(action, "open", prs=prs, event_name="pull_request_review")
                    self.assertEqual(bool(gh_eval(condition(self.values[("prs", "if")]), ctx)), True)
                    self.assertEqual(bool(gh_eval(condition(self.values[("ratchet", "if")]), ctx)), runs)
                    self.assertEqual(gh_render(self.values[("ratchet", "name")], ctx) == RATCHET["ratchet"], runs)
                    self.assertEqual(gh_render(self.values[("concurrency", "group")], ctx), "ratchet-pr-" + "h" * 40)


class UnityAwaitableJobTests(unittest.TestCase):
    def setUp(self):
        self.text = UNITY_YML.read_text(encoding="utf-8")
        self.values = folded_values(self.text)

    def test_each_job_runs_exactly_when_it_carries_its_name(self):
        for available in ("true", "false", None):
            ctx = {"needs": {"unity-credentials": {"outputs": {"available": available}}}}
            for job, required in UNITY.items():
                with self.subTest(job=job, available=available):
                    runs = bool(gh_eval(condition(self.values[(job, "if")]), ctx))
                    name = gh_render(self.values[(job, "name")], ctx)
                    self.assertEqual(runs, available == "true")
                    self.assertEqual(name == required, runs, name)

    def test_a_skipped_job_is_not_named_after_its_check(self):
        # GitHub does not evaluate the name of a skipped job: its check run is named after the expression text.
        for job, required in UNITY.items():
            with self.subTest(job=job):
                raw = self.values[(job, "name")].strip()
                self.assertTrue(raw.startswith("${{") and raw.endswith("}}"), raw)
                self.assertNotEqual(raw[3:-2].strip(), required)
                self.assertEqual(self.text.count("'{}'".format(required)), 1, required)


class CodeSizeWorkflowTests(unittest.TestCase):
    """#83: the verdict carries the required name and always runs; the Unity jobs build only when an input of the gate
    changed and the secrets are there, and never carry that name."""

    def setUp(self):
        self.text = CODE_SIZE_YML.read_text(encoding="utf-8")
        self.values = folded_values(self.text)

    def test_the_verdict_always_runs_under_the_required_name(self):
        self.assertEqual(self.values[("verdict", "name")], CODE_SIZE)
        self.assertEqual(self.values[("verdict", "if")], "${{ always() }}")
        self.assertIn("    needs: [changes, sizes, mono-players]\n", self.text)
        names = {job: v for (job, key), v in self.values.items() if key == "name" and job != "verdict"}
        self.assertEqual(set(names), {"changes", "sizes", "mono-players", "tracking-issue", "tracking-issue-dry-run"})
        for job, name in names.items():
            self.assertNotIn(CODE_SIZE, name, job)
        self.assertNotIn(("changes", "if"), self.values)  # what decides never skips

    def test_every_pull_request_into_develop_and_every_push_to_it_has_a_verdict(self):
        # A path filter would leave the required check missing on a pull request that does not touch the inputs:
        # the job changes filters instead, and the verdict passes when nothing changed.
        on = self.text[self.text.index("\non:\n"):self.text.index("\npermissions:")]
        self.assertEqual(on, "\non:\n  pull_request:\n    branches: [develop]\n  push:\n    branches: [develop]\n"
                             "  workflow_dispatch:\n")
        self.assertIn("headtohead.py gate-changes", self.text)

    def test_the_unity_jobs_build_only_when_an_input_changed_and_the_secrets_are_there(self):
        for run in ("true", "false", None):
            for unity in ("true", "false", None):
                ctx = {"needs": {"changes": {"outputs": {"run": run, "unity": unity}}}}
                for job in ("sizes", "mono-players"):
                    with self.subTest(job=job, run=run, unity=unity):
                        self.assertEqual(bool(gh_eval(condition(self.values[(job, "if")]), ctx)),
                                         run == "true" and unity == "true")

    def test_a_push_the_gate_judged_updates_the_tracking_issue_and_a_dispatch_only_says_what_it_would_do(self):
        # #224: a push run that built (or whose job that decides failed) opens or comments on the issue; a push that
        # changed no input judged nothing; a pull request never touches the issue; a dispatch runs the dry run.
        for event in ("push", "pull_request", "workflow_dispatch"):
            for result in ("success", "failure"):
                for run in ("true", "false", None):
                    ctx = {"github": {"event_name": event},
                           "needs": {"changes": {"result": result, "outputs": {"run": run}}}}
                    with self.subTest(event=event, result=result, run=run):
                        self.assertEqual(bool(gh_eval(condition(self.values[("tracking-issue", "if")]), ctx)),
                                         event == "push" and (result != "success" or run == "true"))
                        self.assertEqual(bool(gh_eval(condition(self.values[("tracking-issue-dry-run", "if")]), ctx)),
                                         event == "workflow_dispatch")
        for job, dry in (("tracking-issue", False), ("tracking-issue-dry-run", True)):
            steps = job_steps(self.text, job)
            self.assertIn("    needs: [changes, verdict]\n", self.text.split("\n  {}:\n".format(job))[1])
            fetch = next(s for s in steps if "attempt_artifacts.py" in (s.get("run") or ""))
            self.assertIn("--slot code-size-verdict --flat --out artifacts/code-size/verdict", fetch["run"])
            self.assertIn('--head-sha "$H2H_HEAD_SHA"', fetch["run"])
            post = next(s for s in steps if "gate-tracking-issue" in (s.get("run") or ""))
            self.assertIn("--tables artifacts/code-size/verdict/gate.json", post["run"])
            self.assertEqual(post["run"].endswith("--dry-run"), dry, job)
            self.assertEqual(post["env"]["STATUS"], "${{ needs.verdict.result == 'success' && 'passed' || 'failed' }}")
        # A failed pull request names develop's last push run that built (gate-develop), and never fails for it.
        step = next(s for s in self.verdict_steps() if "gate-develop" in (s.get("run") or ""))
        self.assertEqual(condition(step["if"]).strip(),
                         "failure() && github.event_name == 'pull_request' && steps.what.outputs.judge == 'true'")
        self.assertIn("continue-on-error: true", self.text.split("Where develop stands")[1].split("run:")[0])

    def test_a_cancelled_run_leaves_the_issue_alone_and_one_push_run_writes_it_at_a_time(self):
        # #249 (the review of #241): under always(), a push run cancelled by hand reported its verdict, which did not
        # judge, as a failure of the gate; and two push runs that failed together could each open an issue.
        for event, job in (("push", "tracking-issue"), ("workflow_dispatch", "tracking-issue-dry-run")):
            for cancelled in (False, True):
                ctx = {"github": {"event_name": event}, "cancelled": cancelled,
                       "needs": {"changes": {"result": "success", "outputs": {"run": "true"}}}}
                with self.subTest(job=job, cancelled=cancelled):
                    self.assertEqual(bool(gh_eval(condition(self.values[(job, "if")]), ctx)), not cancelled)
        writer = self.text.split("\n  tracking-issue:\n")[1].split("\n  tracking-issue-dry-run:")[0]
        self.assertIn("\n    concurrency:\n      group: code-size-tracking-issue\n      cancel-in-progress: false\n",
                      writer)
        self.assertEqual(self.text.count("code-size-tracking-issue"), 1)

    def verdict_steps(self):
        return job_steps(self.text, "verdict")

    def test_the_verdict_reads_each_jobs_newest_attempt_and_the_secrets_stay_with_unity(self):
        # #224, #193: "Re-run failed jobs" keeps the jobs that passed, and their artifacts stay those of the attempt
        # that ran them; the verdict takes each slot's newest attempt (attempt_artifacts.py), never this attempt's alone.
        self.assertFalse("uses: actions/download-artifact@" in self.text)
        self.assertFalse("pattern: code-size-*-attempt" in self.text)
        uploads = re.findall(r"^          name: (code-size-.+)$", self.text, re.MULTILINE)
        self.assertEqual(len(uploads), 3, uploads)
        for name in uploads:
            self.assertTrue(name.endswith("-attempt${{ github.run_attempt }}"), name)
        # Only the verdict and the two tracking jobs list the run's artifacts (actions: read); only the push run's
        # tracking job writes, and only issues.
        self.assertEqual(self.text.count("actions: read"), 3)
        self.assertIn("    permissions:\n      contents: read\n      actions: read", self.text.split("\n  verdict:\n")[1])
        self.assertEqual(re.findall(r"^ +[a-z-]+: write$", self.text, re.MULTILINE), ["      issues: write"])
        self.assertIn("      issues: write\n", self.text.split("\n  tracking-issue:\n")[1].split("\n  tracking-issue-dry-run:")[0])
        # The two IL2CPP size builds, the stripped players' three Mono builds and IL2CPP build (#224), each with one
        # il2cpp/UnityLinker segfault retry (#328), and the check that tells whether the secrets are there.
        for secret in ("UNITY_LICENSE", "UNITY_EMAIL", "UNITY_PASSWORD", "UNITY_SERIAL"):
            self.assertEqual(self.text.count("${{ secrets." + secret + " }}"), 13, secret)
        self.assertEqual(self.text.count("uses: game-ci/unity-builder@"), 12)


@unittest.skipUnless(shutil.which("bash"), "needs bash")
class CodeSizeVerdictShellTests(unittest.TestCase):
    """#83 review: the verdict's shell steps fail closed. They run here under bash, as on the runner, with a stub of
    headtohead.py, for every combination of what the jobs before them can hand over."""

    RESULTS = ("success", "failure", "cancelled", "skipped", "")
    FLAGS = ("true", "false", "", "True", "1")

    def setUp(self):
        self.text = CODE_SIZE_YML.read_text(encoding="utf-8")
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        # The job's working directory is dotnet/, and the repository's .github/scripts sits beside it.
        self.root = Path(self.tmp.name) / "dotnet"
        tools = self.root / "benchmarks" / "HeadToHead" / "tools"
        tools.mkdir(parents=True)
        scripts = Path(self.tmp.name) / ".github" / "scripts"
        scripts.mkdir(parents=True)
        # The stubs record their arguments and exit with $STUB_EXIT.
        stub = ("import os, sys\n"
                "open(os.environ['STUB_ARGS'], 'w').write('\\n'.join(sys.argv[1:]))\n"
                "sys.exit(int(os.environ.get('STUB_EXIT', '0')))\n")
        (tools / "headtohead.py").write_text(stub)
        (scripts / "attempt_artifacts.py").write_text(stub)
        self.verdict = job_steps(self.text, "verdict")

    def files(self):
        out, summary, args = self.root / "out", self.root / "summary", self.root / "args"
        for f in (out, summary, args):
            f.write_text("")
        return {"GITHUB_OUTPUT": str(out), "GITHUB_STEP_SUMMARY": str(summary), "STUB_ARGS": str(args)}

    def outputs(self, env):
        return dict(line.split("=", 1) for line in Path(env["GITHUB_OUTPUT"]).read_text().splitlines() if "=" in line)

    def verdict_passes(self, changes, run, unity, sizes, mono, gate_exit):
        """Run the verdict's steps as the runner would; True when every step that runs passes."""
        env = dict(self.files(), CHANGES=changes, RUN=run, UNITY=unity, SIZES=sizes, MONO=mono, STUB_EXIT=str(gate_exit))
        what = step(self.verdict, "what")
        if run_bash(what["run"], env, self.root).returncode != 0:
            return False
        ctx = {"steps": {"what": {"outputs": self.outputs(env)}}}
        gate = step(self.verdict, "The gate")
        if not gate_eval(gate["if"], ctx):
            return True
        return run_bash(gate["run"], env, self.root).returncode == 0

    def test_the_verdict_passes_only_when_nothing_changed_or_everything_passed(self):
        for changes, run, unity, sizes, mono, gate_exit in itertools.product(
                self.RESULTS, self.FLAGS, self.FLAGS, self.RESULTS, self.RESULTS, (0, 1)):
            # Results other than success matter only once; skip the long tail of equivalent ones.
            if (changes != "success" and (run, unity, sizes, mono, gate_exit) != ("true", "true", "success", "success", 0)) \
                    or (run != "true" and (unity, sizes, mono, gate_exit) != ("true", "skipped", "skipped", 0)):
                continue
            expected = changes == "success" and (run == "false" or (
                run == "true" and unity == "true" and sizes == "success" and mono == "success" and gate_exit == 0))
            with self.subTest(changes=changes, run=run, unity=unity, sizes=sizes, mono=mono, gate=gate_exit):
                self.assertEqual(self.verdict_passes(changes, run, unity, sizes, mono, gate_exit), expected)

    def test_what_judges_only_after_a_change_with_the_secrets(self):
        for run, unity in itertools.product(self.FLAGS, self.FLAGS):
            env = dict(self.files(), CHANGES="success", RUN=run, UNITY=unity)
            result = run_bash(step(self.verdict, "what")["run"], env, self.root)
            with self.subTest(run=run, unity=unity):
                judge = self.outputs(env).get("judge")
                if run == "false":
                    self.assertEqual((result.returncode, judge), (0, "false"), result.stdout)
                elif run == "true" and unity == "true":
                    self.assertEqual((result.returncode, judge), (0, "true"), result.stdout)
                else:
                    self.assertEqual((result.returncode, judge), (1, None), result.stdout)
                    self.assertIn("::error title=Code size and stripped players::", result.stdout)
                if run == "true" and unity == "false":
                    self.assertIn("open the pull request from there", result.stdout)

    def test_the_gate_step_runs_after_a_failed_download_and_passes_the_downloaded_files(self):
        gate = step(self.verdict, "The gate")
        self.assertTrue(gate_eval(gate["if"], {"steps": {"what": {"outputs": {"judge": "true"}}}}))
        self.assertIn("always()", gate["if"])
        for judge in ("false", "", None):
            self.assertFalse(gate_eval(gate["if"], {"steps": {"what": {"outputs": {"judge": judge}}}}))
        for rel in ("run/code-size-sizes-base-attempt1/sizes-base.json",
                    "run/code-size-mono-players-attempt1/stripped-full.json"):
            (self.root / "artifacts" / "code-size" / rel).parent.mkdir(parents=True, exist_ok=True)
            (self.root / "artifacts" / "code-size" / rel).write_text("{}")
        env = dict(self.files(), SIZES="success", MONO="success", STUB_EXIT="0")
        result = run_bash(gate["run"], env, self.root)
        self.assertEqual(result.returncode, 0, result.stdout)
        args = Path(env["STUB_ARGS"]).read_text().split("\n")
        self.assertEqual(args[:3], ["sizes-gate", "artifacts/code-size/run/code-size-sizes-base-attempt1/sizes-base.json",
                                    "artifacts/code-size/run/code-size-mono-players-attempt1/stripped-full.json"])

    def test_the_files_step_reads_the_build_jobs_slots_of_this_run_and_commit(self):
        files = step(self.verdict, "The build jobs' files")
        self.assertEqual(files["if"], "${{ steps.what.outputs.judge == 'true' }}")
        self.assertEqual(files["env"], {"GH_TOKEN": "${{ github.token }}"})
        self.assertNotIn("continue-on-error", files)
        env = dict(self.files(), STUB_EXIT="0", GITHUB_REPOSITORY="o/r", GITHUB_RUN_ID="77", GITHUB_RUN_ATTEMPT="2",
                   H2H_HEAD_SHA="h" * 40)
        result = run_bash(files["run"], env, self.root)
        self.assertEqual(result.returncode, 0, result.stdout)
        args = Path(env["STUB_ARGS"]).read_text().split("\n")
        self.assertEqual(args, ["--repo", "o/r", "--run-id", "77", "--attempt", "2", "--head-sha", "h" * 40, "--pattern",
                                "code-size-(sizes-[a-z0-9-]+|mono-players)", "--out", "artifacts/code-size/run",
                                "--summary", env["GITHUB_STEP_SUMMARY"]])
        # The slots of the build jobs' uploads, and not the verdict's own.
        pattern = re.compile(args[args.index("--pattern") + 1])
        for config in ("base", "nope", "both"):
            self.assertTrue(pattern.fullmatch("code-size-sizes-" + config), config)
        self.assertTrue(pattern.fullmatch("code-size-mono-players"))
        self.assertFalse(pattern.fullmatch("code-size-verdict"))
        # H2H_HEAD_SHA is the head the run names (a pull request's head, not its merge commit).
        self.assertIn("H2H_HEAD_SHA: ${{ github.event.pull_request.head.sha || github.sha }}", self.text)
        # The step fails the job when the script does: an artifact of another run, commit or later attempt.
        env["STUB_EXIT"] = "1"
        self.assertEqual(run_bash(files["run"], env, self.root).returncode, 1)

    def test_the_changes_step_compares_a_pull_request_from_its_merge_base(self):
        changes = step(job_steps(self.text, "changes"), "changes")
        events = {"pull_request": ["gate-changes", "--event", "pull_request", "--base", "b" * 40, "--head", "h" * 40,
                                   "--merge-base"],
                  "push": ["gate-changes", "--event", "push", "--base", "p" * 40, "--head", "s" * 40],
                  "workflow_dispatch": ["gate-changes", "--event", "workflow_dispatch"]}
        for event, expected in events.items():
            env = dict(self.files(), EVENT=event, PR_BASE="b" * 40, PR_HEAD="h" * 40, BEFORE="p" * 40,
                       GITHUB_SHA="s" * 40)
            result = run_bash(changes["run"], env, self.root)
            with self.subTest(event=event):
                self.assertEqual(result.returncode, 0, result.stdout)
                self.assertEqual(Path(env["STUB_ARGS"]).read_text().split("\n"),
                                 expected + ["--github-output", env["GITHUB_OUTPUT"]])

    def test_the_verdict_reads_what_the_jobs_before_it_hand_over(self):
        # #222 review round 2 (Opus N3): the shell tests set RUN, UNITY, SIZES and MONO themselves, so the wiring that
        # fills them is pinned here as written. A hard-wired `RUN: false` or `run: false` would pass every pull
        # request without building (W10-W13).
        self.assertEqual(job_mapping(self.text, "verdict", "env"), {
            "CHANGES": "${{ needs.changes.result }}",
            "RUN": "${{ needs.changes.outputs.run }}",
            "UNITY": "${{ needs.changes.outputs.unity }}",
            "SIZES": "${{ needs.sizes.result }}",
            "MONO": "${{ needs.mono-players.result }}"})
        self.assertEqual(job_mapping(self.text, "changes", "outputs"), {
            "run": "${{ steps.changes.outputs.run }}",
            "unity": "${{ steps.unity.outputs.available }}"})
        # No step of the verdict sets them over again, and the steps that write the outputs are the ones named.
        for s in self.verdict:
            self.assertFalse(set(s["env"]) & {"CHANGES", "RUN", "UNITY", "SIZES", "MONO"}, s.get("name"))
        changes = job_steps(self.text, "changes")
        self.assertIn("headtohead.py gate-changes", step(changes, "changes")["run"])
        self.assertIn('echo "available=true" >> "$GITHUB_OUTPUT"', step(changes, "unity")["run"])

    def test_each_unity_job_pulls_its_editor_image_with_three_tries_first(self):
        bin_ = self.root / "bin"
        bin_.mkdir()
        # A docker that fails until $DOCKER_OK tries, and a sleep that does not wait.
        (bin_ / "docker").write_text("#!/bin/sh\nn=$(($(cat \"$TRIES\") + 1)); echo $n > \"$TRIES\"\n"
                                     "echo \"$@\" >> \"$PULLED\"\n[ \"$n\" -ge \"$DOCKER_OK\" ]\n")
        (bin_ / "sleep").write_text("#!/bin/sh\nexit 0\n")
        for f in ("docker", "sleep"):
            (bin_ / f).chmod(0o755)
        for job in ("sizes", "mono-players"):
            steps = job_steps(self.text, job)
            pulls = [i for i, s in enumerate(steps) if s.get("name", "").startswith("Pull the Editor image")]
            builds = [i for i, s in enumerate(steps) if s.get("uses", "").startswith("game-ci/unity-builder@")]
            self.assertEqual(len(pulls), 1, job)
            self.assertLess(pulls[0], builds[0], job)
            pull = steps[pulls[0]]
            images = set(re.findall(r"^          customImage: (.+)$", self.text, re.MULTILINE))
            self.assertEqual(images, {pull["env"]["IMAGE"]}, job)
            for ok, code, tries in ((1, 0, 1), (3, 0, 3), (4, 1, 3)):
                with self.subTest(job=job, ok=ok):
                    (self.root / "tries").write_text("0")
                    (self.root / "pulled").write_text("")
                    env = {"IMAGE": "unityci/editor:x", "DOCKER_OK": str(ok), "TRIES": str(self.root / "tries"),
                           "PULLED": str(self.root / "pulled")}
                    result = run_bash(pull["run"], env, self.root, path=str(bin_))
                    self.assertEqual(result.returncode, code, result.stdout)
                    self.assertEqual((self.root / "pulled").read_text().splitlines(),
                                     ["pull unityci/editor:x"] * tries)


# #320: the Mono jobs run a test mode again only when the Editor crashed before writing its results.
MONO_JOBS = {"mono-tests": "TestResults/ci-mono-${{ matrix.unityVersion }}",
             "mono-debug-tests": "TestResults/ci-mono-debug-6000.0.85f2",
             "mono-awaitable-tests": "TestResults/ci-mono-awaitable-6000.0.85f2"}
GAME_CI = "game-ci/unity-test-runner@fa6ced25861c16ef56187828c43f76d00df43a23 # v4.3.2"
GATE_CONDITION = "${{ !cancelled() && (steps.tests.outcome == 'success' || steps.tests.outcome == 'failure') }}"
RETRY_IDS = ("tests", "missing1", "retry1", "missing2", "retry2")
NO_JOB_COE_WORKFLOWS = ("unity-tests.yml", "unity-samples.yml", "dotnet-ci.yml", "package-gate.yml", "ratchet.yml",
                        "code-size.yml")


def workflow_jobs(text):
    """Every job id defined under `jobs:` in a workflow file, in file order."""
    body = text.split("\njobs:\n", 1)[1]
    return re.findall(r"^  ([a-z0-9-]+):\s*$", body, re.M)


def unity_continue_on_error_problems(text, filename="unity-tests.yml"):
    """Fail closed if any job uses job-level continue-on-error or any continue-on-error runner step lacks a verdict."""
    problems = []
    body = text.split("\njobs:\n", 1)[1]
    for job_text in re.split(r"^  (?=[A-Za-z0-9_-]+:\s*$)", body, flags=re.M)[1:]:
        job_id = job_text.split(":", 1)[0]
        header = job_text.split("\n    steps:\n", 1)[0]
        if re.search(r"^    continue-on-error:", header, re.M):
            problems.append("{}:{}: job-level continue-on-error is not allowed".format(filename, job_id))
        steps = job_steps(text, job_id)
        runners = [i for i, s in enumerate(steps) if s.get("uses", "").startswith("game-ci/unity-test-runner@")]
        if not runners:
            continue
        for idx, s in enumerate(steps):
            if idx not in runners and s.get("continue-on-error"):
                problems.append("{}:{}: non-runner step {!r} must not use continue-on-error".format(
                    filename, job_id, s.get("name") or s.get("id")))
        coe_runners = [i for i in runners if steps[i].get("continue-on-error")]
        if coe_runners:
            last = max(runners)
            verdicts = [i for i in range(last + 1, len(steps)) if "unity_retry.py verdict" in (steps[i].get("run") or "")]
            if len(verdicts) != 1:
                problems.append("{}:{}: continue-on-error runner steps need one unity_retry.py verdict step after them"
                                .format(filename, job_id))
    return problems


def step_mapping(text, job, step_id, key):
    """{name: value} of a step's `with:` or `env:` mapping, as written (one line per entry)."""
    lines = text.split("\n")
    start = lines.index("  {}:".format(job))
    at = lines.index("        id: {}".format(step_id), start)
    begin = max(i for i in range(start, at + 1) if lines[i].startswith("      - "))
    end = next(i for i in range(at + 1, len(lines)) if lines[i].startswith("      - ") or re.match(r"^  \S", lines[i]))
    try:
        k = lines.index("        {}:".format(key), begin, end)
    except ValueError:
        return None
    out = {}
    for line in lines[k + 1:end]:
        if not line.startswith("          ") or line.startswith("           "):
            break
        name, value = line.strip().split(": ", 1)
        out[name] = value
    return out


def nunit(failed, total=3, inconclusive=0, result=None):
    cases = "".join('<test-case name="T{}" result="{}" />'.format(
        i, "Failed" if i < failed else ("Inconclusive" if i < failed + inconclusive else "Passed"))
        for i in range(total))
    if result is None:
        result = "Failed(Child)" if failed else ("Inconclusive" if inconclusive else "Passed")
    return ('<?xml version="1.0" encoding="utf-8"?>\n<test-run id="2" testcasecount="{t}" result="{r}" total="{t}" '
            'passed="{p}" failed="{f}" inconclusive="{inc}" skipped="0">{c}</test-run>\n').format(
        t=total, r=result, p=total - failed - inconclusive, f=failed, inc=inconclusive, c=cases)


class StepOutputs(dict):
    """A step's outputs as an expression reads them: an output the step did not write is ''."""

    def get(self, key, default=None):
        return super().get(key, "")


class UnityRetryScriptTests(unittest.TestCase):
    """.github/scripts/unity_retry.py on its own."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.dir = Path(self.tmp.name)

    def write(self, name, text):
        (self.dir / name).write_text(text, encoding="utf-8")

    def test_the_modes_without_results_and_the_test_mode_that_runs_them(self):
        for present, missing, mode in (((), ["editmode", "playmode"], "all"), (("editmode",), ["playmode"], "playmode"),
                                       (("playmode",), ["editmode"], "editmode"), (("editmode", "playmode"), [], "")):
            with self.subTest(present=present):
                for f in self.dir.iterdir():
                    f.unlink()
                for m in present:
                    self.write(m + "-results.xml", nunit(0))
                self.assertEqual(unity_retry.missing_modes(str(self.dir)), missing)
                self.assertEqual(unity_retry.test_mode(missing), mode)

    def test_an_empty_results_file_counts_as_missing(self):
        self.write("editmode-results.xml", nunit(0))
        self.write("playmode-results.xml", "")
        self.assertEqual(unity_retry.missing_modes(str(self.dir)), ["playmode"])

    def test_missing_keeps_the_log_of_the_editor_that_left_no_results_and_writes_the_output(self):
        self.write("editmode-results.xml", nunit(0))
        for name in ("editmode.log", "playmode.log", "COMBINE_RESULTS.log"):
            self.write(name, name)
        out = self.dir / "out"
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            code = unity_retry.main(["missing", "--results-dir", str(self.dir), "--attempt", "1", "--github-output", str(out)])
        self.assertEqual(code, 0)
        self.assertEqual(out.read_text(), "modes=playmode\n")
        self.assertEqual(sorted(f.name for f in self.dir.iterdir() if f.suffix == ".log"),
                         ["COMBINE_RESULTS.log", "editmode.log", "playmode.no-results-1.log"])
        self.assertIn("::warning::run 1: no results for playmode", printed.getvalue())
        # A second attempt keeps its own log; an existing name is never overwritten.
        self.write("playmode.log", "second")
        self.assertEqual(unity_retry.set_aside_logs(str(self.dir), ["playmode"], 2), ["playmode.no-results-2.log"])
        self.write("playmode.log", "third")
        with self.assertRaises(ValueError):
            unity_retry.set_aside_logs(str(self.dir), ["playmode"], 2)

    def test_missing_writes_an_empty_output_when_every_mode_has_results(self):
        for m in ("editmode", "playmode"):
            self.write(m + "-results.xml", nunit(1))
            self.write(m + ".log", m)
        out = self.dir / "out"
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(unity_retry.main(["missing", "--results-dir", str(self.dir), "--attempt", "1",
                                               "--github-output", str(out)]), 0)
        self.assertEqual(out.read_text(), "modes=\n")
        self.assertTrue((self.dir / "playmode.log").exists())

    def verdict(self, editmode=0, playmode=0, **outcomes):
        for mode, failed in (("editmode", editmode), ("playmode", playmode)):
            path = self.dir / (mode + "-results.xml")
            if failed is None:
                if path.exists():
                    path.unlink()
            else:
                path.write_text(failed if isinstance(failed, str) else nunit(failed), encoding="utf-8")
        return unity_retry.verdict(str(self.dir), **outcomes)

    def test_the_verdict(self):
        cases = (
            # (results: failed tests per mode, None = missing), step outcomes, passes, notes
            ((0, 0), dict(first="success"), True, 0),
            ((1, 0), dict(first="failure"), False, 0),           # a failed test: no run again, red
            ((0, 0), dict(first="failure"), False, 0),           # another error with the results there: red
            ((0, 0), dict(first="failure", missing1="playmode", retry1="success"), True, 1),
            ((1, 0), dict(first="failure", missing1="playmode", retry1="success"), False, 1),  # the crashed run's other mode
            ((0, 1), dict(first="failure", missing1="playmode", retry1="failure"), False, 1),  # the run again failed a test
            ((0, 0), dict(first="failure", missing1="playmode", retry1="failure"), False, 1),
            ((0, 0), dict(first="failure", missing1="playmode", retry1="failure", missing2="playmode",
                          retry2="success"), True, 2),
            ((0, None), dict(first="failure", missing1="playmode", retry1="failure", missing2="playmode",
                             retry2="failure"), False, 2),
            ((0, 0), dict(first="failure", missing1="playmode", retry1="failure", missing2="playmode",
                          retry2="failure"), False, 2),  # the second run again erred with clean results
            ((0, 0), dict(first="failure", missing1="all", retry1="success"), True, 1),
            ((0, None), dict(first="success"), False, 0),        # no results after a passed step: red too
            ((0, 1), dict(first="success"), False, 0),
            ((0, "<test-run"), dict(first="success"), False, 0),  # unreadable
            ((0, "<other />"), dict(first="success"), False, 0),
            # #322 review: fail closed on unexpected outcomes and non-failed-counter NUnit failures.
            ((0, 0), dict(first="skipped"), False, 0),
            ((0, 0), dict(first="cancelled"), False, 0),
            ((0, 0), dict(first=""), False, 0),
            ((0, 0), dict(first="failure", missing1="playmode", retry1="cancelled"), False, 1),
            ((0, 0), dict(first="failure", missing1="playmode", retry1="skipped"), False, 1),
            ((0, 0), dict(first="failure", missing1="playmode", retry1=""), False, 1),
            ((0, 0), dict(first="failure", missing1="playmode", retry1="failure", missing2="playmode",
                          retry2="cancelled"), False, 2),
            ((0, 0), dict(first="failure", missing1="playmode", retry1="failure", missing2="playmode",
                          retry2="skipped"), False, 2),
            ((0, 0), dict(first="failure", missing1="bogus", retry1="success"), False, 0),
            ((0, 0), dict(first="success", retry1="cancelled"), False, 0),
            ((nunit(0, result="Failed(Child)"), 0), dict(first="failure", missing1="playmode", retry1="success"), False, 1),
            ((nunit(0, result="Failed:Error"), 0), dict(first="failure", missing1="playmode", retry1="success"), False, 1),
            ((nunit(0, inconclusive=1), 0), dict(first="failure", missing1="playmode", retry1="success"), False, 1),
            ((nunit(0).replace('result="Passed" />', 'result="Failed" />', 1), 0),
             dict(first="failure", missing1="playmode", retry1="success"), False, 1),
            ((nunit(0).replace('failed="0"', 'failed="-1"'), 0), dict(first="success"), False, 0),
        )
        for (editmode, playmode), outcomes, passes, notes in cases:
            with self.subTest(results=(editmode, playmode), outcomes=outcomes):
                problems, said = self.verdict(editmode, playmode, **outcomes)
                self.assertEqual(not problems, passes, problems)
                self.assertEqual(len(said), notes, said)

    def test_a_truncated_or_whitespace_results_file_does_not_retry_and_fails_verdict(self):
        for name, text in (("truncated", '<?xml version="1.0"?><test-run id="2"'), ("whitespace", "   \n")):
            with self.subTest(name=name):
                self.write("editmode-results.xml", nunit(0))
                self.write("playmode-results.xml", text)
                self.assertEqual(unity_retry.missing_modes(str(self.dir)), [])
                problems, notes = unity_retry.verdict(str(self.dir), first="failure")
                self.assertEqual(notes, [])
                self.assertEqual(len(problems), 2, problems)
                self.assertIn("not a readable NUnit XML file", problems[1])

    def test_the_verdict_command_exits_with_the_verdict_and_writes_the_summary(self):
        self.verdict(0, 0, first="success")
        summary = self.dir / "summary.md"
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            code = unity_retry.main(["verdict", "--results-dir", str(self.dir), "--first", "failure", "--missing1",
                                     "playmode", "--retry1", "success", "--missing2", "", "--retry2", "skipped",
                                     "--summary", str(summary)])
        self.assertEqual(code, 0)
        self.assertIn("::warning::the test step left no results for playmode", printed.getvalue())
        self.assertIn("run again: success", summary.read_text())
        with contextlib.redirect_stdout(io.StringIO()) as printed:
            code = unity_retry.main(["verdict", "--results-dir", str(self.dir), "--first", "failure", "--missing1", "",
                                     "--retry1", "skipped", "--missing2", "", "--retry2", "skipped"])
        self.assertEqual(code, 1)
        self.assertIn("::error::the test step failed and every mode left its results", printed.getvalue())


class UnityRetryWorkflowTests(unittest.TestCase):
    """#320: how the Mono jobs wire unity_retry.py, and what a whole job concludes for crashes and failures. The
    simulation walks each job's real steps from the test step to the verdict: `if:` evaluated as GitHub does, `run:`
    under bash, game-ci replaced by a fake that writes results for the modes it is given."""

    def setUp(self):
        self.text = UNITY_YML.read_text(encoding="utf-8")
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)

    def test_only_the_test_step_and_its_runs_again_continue_on_error(self):
        all_jobs = workflow_jobs(self.text)
        self.assertTrue(set(MONO_JOBS).issubset(set(all_jobs)), all_jobs)
        # No job-level continue-on-error in any gate or Unity test workflow.
        for name in NO_JOB_COE_WORKFLOWS:
            wf = (WORKFLOWS / name).read_text(encoding="utf-8")
            self.assertIsNone(re.search(r"^    continue-on-error:", wf, re.M), name)
        # Raw non-comment continue-on-error count in unity-tests.yml must equal the 3 Mono jobs x 3 runner steps.
        raw_coe = [line for line in self.text.splitlines()
                   if not line.lstrip().startswith("#") and "continue-on-error:" in line]
        self.assertEqual(len(raw_coe), 3 * len(MONO_JOBS), raw_coe)
        for job in all_jobs:
            with self.subTest(job=job):
                steps = job_steps(self.text, job)
                if job in MONO_JOBS:
                    self.assertEqual([s.get("id") for s in steps if s.get("continue-on-error")], ["tests", "retry1", "retry2"])
                    self.assertTrue(all(s["continue-on-error"] == "true" for s in steps if s.get("continue-on-error")))
                    runners = [s for s in steps if s.get("uses", "").startswith("game-ci/unity-test-runner@")]
                    self.assertEqual([s.get("id") for s in runners], ["tests", "retry1", "retry2"])
                    self.assertTrue(all(s["uses"] == GAME_CI for s in runners))
                else:
                    self.assertFalse([s for s in steps if s.get("continue-on-error")], job)
        # Across every workflow in the repository, any continue-on-error unity-test-runner step must be followed by a verdict.
        for path in sorted(WORKFLOWS.glob("*.yml")):
            wf = path.read_text(encoding="utf-8")
            if "game-ci/unity-test-runner@" in wf:
                self.assertEqual(unity_continue_on_error_problems(wf, path.name), [], path.name)

    def test_continue_on_error_pin_catches_deleted_verdict_and_bypasses(self):
        self.assertEqual(unity_continue_on_error_problems(self.text), [])
        start_v = self.text.index("      - name: Test verdict")
        end_v = self.text.index("      - name: Save the Unity Library", start_v)
        mutants = {
            "deleted verdict": self.text[:start_v] + self.text[end_v:],
            "job-level continue-on-error": self.text.replace(
                "    runs-on: ubuntu-latest\n    timeout-minutes: 30",
                "    runs-on: ubuntu-latest\n    continue-on-error: true\n    timeout-minutes: 30", 1),
            "continue-on-error on verdict": self.text.replace(
                "      - name: Test verdict",
                "      - name: Test verdict\n        continue-on-error: true", 1),
            "continue-on-error on il2cpp without verdict": self.text.replace(
                "        id: il2cpp\n        uses: game-ci/unity-test-runner@",
                "        id: il2cpp\n        continue-on-error: true\n        uses: game-ci/unity-test-runner@", 1),
        }
        for name, text in mutants.items():
            with self.subTest(name=name):
                self.assertTrue(unity_continue_on_error_problems(text), name)

    def test_a_run_again_is_the_test_step_for_the_modes_without_results(self):
        for job, results in MONO_JOBS.items():
            first = step_mapping(self.text, job, "tests", "with")
            self.assertEqual(first["testMode"], "all")
            self.assertEqual(first["artifactsPath"], results)
            for n in ("1", "2"):
                with self.subTest(job=job, run=n):
                    again = step_mapping(self.text, job, "retry" + n, "with")
                    self.assertEqual(again.pop("testMode"), "${{ steps.missing%s.outputs.modes }}" % n)
                    self.assertEqual(again, {k: v for k, v in first.items() if k != "testMode"})
                    self.assertEqual(step_mapping(self.text, job, "retry" + n, "env"),
                                     step_mapping(self.text, job, "tests", "env"))

    def test_the_steps_their_conditions_and_their_order(self):
        for job, results in MONO_JOBS.items():
            with self.subTest(job=job):
                steps = job_steps(self.text, job)
                ids = [s.get("id") or s["name"] for s in steps]
                at = [ids.index(i) for i in RETRY_IDS]
                verdict = ids.index(next(s["name"] for s in steps if s["name"].startswith("Test verdict")))
                self.assertEqual(at + [verdict], list(range(at[0], at[0] + 6)), ids)
                s = {i: step(steps, i) for i in RETRY_IDS}
                self.assertEqual(s["missing1"]["if"], "${{ !cancelled() && steps.tests.outcome == 'failure' }}")
                self.assertEqual(s["missing2"]["if"], "${{ !cancelled() && steps.retry1.outcome == 'failure' }}")
                for n in ("1", "2"):
                    self.assertEqual(s["retry" + n]["if"], "${{ !cancelled() && steps.missing%s.outputs.modes != '' }}" % n)
                    self.assertEqual(s["missing" + n]["run"],
                                     'python3 -B .github/scripts/unity_retry.py missing --attempt {} --results-dir {} '
                                     '--github-output "$GITHUB_OUTPUT"'.format(n, results))
                v = steps[verdict]
                self.assertNotIn("continue-on-error", v)
                self.assertEqual(v["if"], GATE_CONDITION)
                self.assertEqual(v["env"], {"FIRST": "${{ steps.tests.outcome }}",
                                            "MISSING1": "${{ steps.missing1.outputs.modes }}",
                                            "RETRY1": "${{ steps.retry1.outcome }}",
                                            "MISSING2": "${{ steps.missing2.outputs.modes }}",
                                            "RETRY2": "${{ steps.retry2.outcome }}"})
                self.assertEqual(
                    v["run"],
                    'python3 -B .github/scripts/unity_retry.py verdict --results-dir {} '
                    '--first "$FIRST" --missing1 "$MISSING1" --retry1 "$RETRY1" '
                    '--missing2 "$MISSING2" --retry2 "$RETRY2" --summary "$GITHUB_STEP_SUMMARY"'.format(results),
                )
                # The folder exists before the container writes into it, so that a log can be renamed in it.
                clean = next(x for x in steps if x["name"].startswith("Clean per-run"))
                self.assertEqual(clean["run"], "rm -rf {0} && mkdir -p {0}".format(results))
                self.assertLess(ids.index(clean["name"]), at[0])
                # Everything that reads the results comes after the verdict, under its condition of before (#122).
                readers = [i for i, x in enumerate(steps) if x["name"].startswith(("Executed-test gate", "Analyzer probe",
                                                                                     "Fixture failures"))]
                self.assertGreaterEqual(len(readers), 2)
                for i in readers:
                    self.assertGreater(i, verdict)
                    self.assertEqual(steps[i]["if"], GATE_CONDITION)
                    self.assertIn("--results-dir {}".format(results) if "probe" not in steps[i]["name"]
                                  else "--logs {}".format(results), steps[i]["run"])

    def fake_game_ci(self, results, run, plan, test_mode):
        """What game-ci does for testMode: PlayMode, then EditMode, each in its own Editor that writes <mode>.log and,
        unless it crashes, <mode>-results.xml. The step fails when a mode crashed, failed a test or erred."""
        modes = {"all": ["playmode", "editmode"], "playmode": ["playmode"], "editmode": ["editmode"]}[test_mode]
        self.assertEqual(sorted(plan), sorted(modes), "the run's plan names the modes it runs")
        for mode in modes:
            (results / (mode + ".log")).write_text("run {} {}\n".format(run, mode))
            what = plan[mode]
            if what == "crash":
                continue
            elif what == "empty":
                xml = ""
            elif what == "truncated":
                xml = '<?xml version="1.0"?><test-run id="2"'
            elif what == "teardown_fail":
                xml = nunit(0, result="Failed(Child)")
            elif what == "inconclusive":
                xml = nunit(0, inconclusive=1)
            else:
                xml = nunit(1 if what == "fail" else 0)
            (results / (mode + "-results.xml")).write_text(xml)
        return "success" if all(plan[m] == "pass" for m in modes) else "failure"

    def simulate(self, job, plans, version="2022.3.62f2"):
        """(the job passed, the testMode of each run, the results folder) for runs that behave as `plans` say."""
        text = self.text.replace("${{ matrix.unityVersion }}", version)
        steps = job_steps(text, job)
        root = Path(self.tmp.name) / job
        scripts = root / ".github" / "scripts"
        scripts.mkdir(parents=True)
        shutil.copy(Path(__file__).resolve().parent / "unity_retry.py", scripts)
        results = root / MONO_JOBS[job].replace("${{ matrix.unityVersion }}", version)
        results.mkdir(parents=True)
        ids = [s.get("id") or s["name"] for s in steps]
        first, last = ids.index("tests"), next(i for i, s in enumerate(steps) if s["name"].startswith("Test verdict"))
        ctx, passed, given, plans = {"steps": {}}, True, [], list(plans)
        for s in steps[first:last + 1]:
            sid = s.get("id") or s["name"]
            if not (gate_eval(s["if"], ctx) if s.get("if") else passed):
                ctx["steps"][sid] = {"outcome": "skipped", "conclusion": "skipped", "outputs": StepOutputs()}
                continue
            outputs = StepOutputs()
            if s.get("uses") == GAME_CI:
                mode = gh_render(step_mapping(text, job, sid, "with")["testMode"], ctx)
                given.append(mode)
                self.assertTrue(plans, "a run more than the plan has: {}".format(given))
                outcome = self.fake_game_ci(results, len(given), plans.pop(0), mode)
            else:
                out, summary = root / "out", root / "summary"
                out.write_text("")
                env = {k: gh_render(v, ctx) for k, v in s["env"].items()}
                env.update(GITHUB_OUTPUT=str(out), GITHUB_STEP_SUMMARY=str(summary))
                r = run_bash(s["run"], env, root)
                outcome = "success" if r.returncode == 0 else "failure"
                outputs.update(line.split("=", 1) for line in out.read_text().splitlines() if "=" in line)
            conclusion = "success" if s.get("continue-on-error") == "true" else outcome
            passed = passed and conclusion == "success"
            ctx["steps"][sid] = {"outcome": outcome, "conclusion": conclusion, "outputs": outputs}
        self.assertFalse(plans, "runs planned but not made")
        return passed, given, results

    def test_only_a_crash_before_results_runs_again_and_every_failure_stays_red(self):
        ok, fail, crash = "pass", "fail", "crash"
        scenarios = (
            # (runs: {mode: what its Editor does}, job passes, testMode of each run)
            ([dict(playmode=ok, editmode=ok)], True, ["all"]),
            ([dict(playmode=ok, editmode=fail)], False, ["all"]),
            ([dict(playmode=fail, editmode=ok)], False, ["all"]),
            ([dict(playmode="error", editmode=ok)], False, ["all"]),  # exit code 3, results there: no run again
            ([dict(playmode=crash, editmode=ok), dict(playmode=ok)], True, ["all", "playmode"]),
            ([dict(playmode=crash, editmode=fail), dict(playmode=ok)], False, ["all", "playmode"]),
            ([dict(playmode=crash, editmode=ok), dict(playmode=fail)], False, ["all", "playmode"]),
            ([dict(playmode=crash, editmode=ok), dict(playmode=crash), dict(playmode=ok)], True,
             ["all", "playmode", "playmode"]),
            ([dict(playmode=crash, editmode=ok), dict(playmode=crash), dict(playmode=fail)], False,
             ["all", "playmode", "playmode"]),
            ([dict(playmode=crash, editmode=ok), dict(playmode=crash), dict(playmode=crash)], False,
             ["all", "playmode", "playmode"]),
            ([dict(playmode=crash, editmode=ok), dict(playmode=crash), dict(playmode="error")], False,
             ["all", "playmode", "playmode"]),
            ([dict(playmode=crash, editmode=ok), dict(playmode="error")], False, ["all", "playmode"]),
            ([dict(playmode=ok, editmode=crash), dict(editmode=ok)], True, ["all", "editmode"]),
            ([dict(playmode=crash, editmode=crash), dict(playmode=ok, editmode=ok)], True, ["all", "all"]),
            ([dict(playmode=crash, editmode=crash), dict(playmode=ok, editmode=crash), dict(editmode=ok)], True,
             ["all", "all", "editmode"]),
            # A project that does not compile writes no results at all: three runs, then red.
            ([dict(playmode=crash, editmode=crash)] * 3, False, ["all", "all", "all"]),
            # #322 review: symmetric PlayMode fail + EditMode crash, truncated/empty XML, fixture/inconclusive failures.
            ([dict(playmode=fail, editmode=crash), dict(editmode=ok)], False, ["all", "editmode"]),
            ([dict(playmode="truncated", editmode=ok)], False, ["all"]),
            ([dict(playmode="empty", editmode=ok), dict(playmode=ok)], True, ["all", "playmode"]),
            ([dict(playmode=crash, editmode="teardown_fail"), dict(playmode=ok)], False, ["all", "playmode"]),
            ([dict(playmode=crash, editmode="inconclusive"), dict(playmode=ok)], False, ["all", "playmode"]),
        )
        for job in MONO_JOBS:
            for n, (plans, passes, modes) in enumerate(scenarios):
                with self.subTest(job=job, scenario=n):
                    self.tmp.cleanup()
                    self.tmp = tempfile.TemporaryDirectory()
                    self.addCleanup(self.tmp.cleanup)
                    passed, given, results = self.simulate(job, plans)
                    self.assertEqual((passed, given), (passes, modes))

    def test_a_run_again_keeps_the_first_runs_results_and_the_crashed_editors_log(self):
        for job in MONO_JOBS:
            with self.subTest(job=job):
                self.tmp.cleanup()
                self.tmp = tempfile.TemporaryDirectory()
                self.addCleanup(self.tmp.cleanup)
                passed, _, results = self.simulate(job, [dict(playmode="crash", editmode="pass"), dict(playmode="crash"),
                                                         dict(playmode="pass")])
                self.assertTrue(passed)
                self.assertEqual({f.name: f.read_text().strip() for f in results.glob("*.log")},
                                 {"editmode.log": "run 1 editmode", "playmode.no-results-1.log": "run 1 playmode",
                                  "playmode.no-results-2.log": "run 2 playmode", "playmode.log": "run 3 playmode"})
                self.assertEqual(sorted(f.name for f in results.glob("*-results.xml")),
                                 ["editmode-results.xml", "playmode-results.xml"])


def gate_eval(value, ctx):
    return bool(gh_eval(condition(value), ctx))


class RequiredNameTests(unittest.TestCase):
    def test_the_required_names_of_today_are_unchanged(self):
        text = "\n".join(p.read_text(encoding="utf-8") for p in WORKFLOWS.glob("*.yml"))
        # Matrix names are templates: build-test and mono-tests render the required names from their matrix.
        rendered = "\n".join(text.replace("${{ matrix.os }}", os_).replace("${{ matrix.unityVersion }}", "6000.0.85f2")
                             for os_ in ("ubuntu-latest", "windows-latest"))
        for name in REQUIRED_TODAY:
            with self.subTest(name=name):
                self.assertIn(name, rendered)

    def test_suite_gates_has_a_short_stable_name(self):
        values = folded_values(DOTNET_YML.read_text(encoding="utf-8"))
        self.assertEqual(values[("suite-gates", "name")], "Suite gates")
        self.assertNotIn(("suite-gates", "if"), values)  # it never skips


if __name__ == "__main__":
    unittest.main()
