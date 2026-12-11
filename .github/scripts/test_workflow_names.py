#!/usr/bin/env python3
"""Which events run the jobs of the suite gates that may become required, and under which name (#133 review).

GitHub counts a skipped job as passed, so a job that may become a required check must never be skipped under its
required name: its `name:` carries the condition of its `if:`, and a skipped job's check run is named after the
text of that expression (#136, #138; .github/scripts/test_release.py checks the Package gate the same way).
Run: python3 .github/scripts/test_workflow_names.py"""
import re
import unittest
from pathlib import Path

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
    """Evaluate the subset of GitHub Actions expressions these files use (github.*, needs.*, !cancelled())."""
    def get(path):
        cur = ctx
        for part in path.split("."):
            cur = cur.get(part) if isinstance(cur, dict) else None
        return cur
    parts = re.split(r"('[^']*')", expr)
    for i in range(0, len(parts), 2):  # code, not string literals
        code = parts[i].replace("cancelled()", "False").replace("&&", " and ").replace("||", " or ")
        code = code.replace("!=", " NE ").replace("!", " not ").replace(" NE ", " != ")
        parts[i] = re.sub(r"\b(?:github|needs)(?:\.[A-Za-z_][\w-]*)+", lambda m: "get({!r})".format(m.group(0)), code)
    env = {"get": get, "False": False,
           "format": lambda f, *a: re.sub(r"\{(\d+)\}", lambda m: str(a[int(m.group(1))]), f)}
    return eval("".join(parts), {"__builtins__": {}}, env)  # noqa: S307 (our own workflow files)


def gh_render(template, ctx):
    return re.sub(r"\$\{\{(.*?)\}\}", lambda m: str(gh_eval(m.group(1), ctx)), template)


def condition(value):
    value = value.strip()
    return value[3:-2] if value.startswith("${{") else value


def pr_event(action, state="open", label=None, prs=None):
    """A pull_request event; prs is (result of the job prs, count it found)."""
    event = {"action": action, "pull_request": {"state": state, "number": 42, "head": {"sha": "h" * 40}}}
    if label:
        event["label"] = {"name": label}
    result, count = prs or ("success", "1")
    return {"github": {"event_name": "pull_request", "event": event, "ref": "refs/pull/42/merge", "run_id": 99,
                       "sha": "m" * 40},
            "needs": {"prs": {"result": result, "outputs": {"count": count}}}}


class RatchetWorkflowTests(unittest.TestCase):
    LABELS = ("ratchet-loosening", "needs-approval", "fallback-review", "documentation")
    TYPES = ("opened", "synchronize", "reopened", "edited", "labeled", "unlabeled")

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
                        what = "{} {} on a {} PR, prs {}".format(action, label or "", state, prs)
                        yield what, pr_event(action, state, label, prs), runs

    def test_the_job_runs_exactly_when_it_carries_its_name(self):
        for event, ctx, runs in self.events():
            with self.subTest(event=event):
                self.assertEqual(bool(gh_eval(condition(self.values[("ratchet", "if")]), ctx)), runs)
                name = gh_render(self.values[("ratchet", "name")], ctx)
                self.assertEqual(name == RATCHET["ratchet"], runs, name)
                lists = bool(gh_eval(condition(self.values[("prs", "if")]), ctx))
                self.assertEqual(lists, ctx["github"]["event_name"] == "pull_request")

    def test_runs_on_one_commit_replace_each_other(self):
        for event, ctx, _ in self.events():
            with self.subTest(event=event):
                group = gh_render(self.values[("concurrency", "group")], ctx)
                sha = ("h" if ctx["github"]["event_name"] == "pull_request" else "p") * 40
                self.assertEqual(group, "ratchet-{}-{}".format(ctx["github"]["event_name"], sha))

    # #152's pattern (Fable, PR #133 delta review, finding 4): the labels come from the API when the run starts, never
    # from the event; a base changed to develop (edited) runs the check; a fresh merge into develop's tip.
    def test_the_labels_come_from_the_api_and_every_event_runs_it(self):
        self.assertIn("types: [{}]".format(", ".join(self.TYPES)), self.text)
        self.assertNotIn("github.event.pull_request.labels", self.text)
        self.assertIn('--list-prs "$HEAD_SHA" --pulls "$pulls" --github-output "$GITHUB_OUTPUT"', self.text)
        self.assertIn('--judge-head "$HEAD_SHA" --prs "$PRS"', self.text)
        self.assertIn('--allow-if-merged-pr-labelled "$GITHUB_SHA"', self.text)
        self.assertEqual(self.text.count("pull-requests: read"), 2)

    def test_a_skipped_job_is_not_named_after_its_check(self):
        raw = self.values[("ratchet", "name")].strip()
        self.assertTrue(raw.startswith("${{") and raw.endswith("}}"), raw)
        self.assertEqual(self.text.count("'Ratchet'"), 1)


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
        self.assertEqual(set(names), {"changes", "sizes", "mono-players"})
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

    def test_the_verdict_reads_only_this_attempts_files_and_the_secrets_stay_with_unity(self):
        self.assertIn("pattern: code-size-*-attempt${{ github.run_attempt }}", self.text)
        uploads = re.findall(r"^          name: (code-size-.+)$", self.text, re.MULTILINE)
        self.assertEqual(len(uploads), 3, uploads)
        for name in uploads:
            self.assertTrue(name.endswith("-attempt${{ github.run_attempt }}"), name)
        # The two IL2CPP builds, the three Mono builds and the check that tells whether the secrets are there.
        for secret in ("UNITY_LICENSE", "UNITY_EMAIL", "UNITY_PASSWORD", "UNITY_SERIAL"):
            self.assertEqual(self.text.count("${{ secrets." + secret + " }}"), 6, secret)
        self.assertEqual(self.text.count("uses: game-ci/unity-builder@"), 5)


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
