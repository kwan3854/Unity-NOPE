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


def pr_event(action, state="open", label=None):
    event = {"action": action, "pull_request": {"state": state, "number": 42}}
    if label:
        event["label"] = {"name": label}
    return {"github": {"event_name": "pull_request", "event": event, "ref": "refs/pull/42/merge", "run_id": 99}}


class RatchetWorkflowTests(unittest.TestCase):
    LABELS = ("ratchet-loosening", "needs-approval", "fallback-review", "documentation")

    def setUp(self):
        self.text = RATCHET_YML.read_text(encoding="utf-8")
        self.values = folded_values(self.text)

    def events(self):
        yield "push", {"github": {"event_name": "push", "event": {}, "ref": "refs/heads/develop", "run_id": 99}}, True
        for action in ("opened", "synchronize", "reopened"):
            yield action, pr_event(action), True
            yield action + " on a closed PR", pr_event(action, "closed"), False
        for label in self.LABELS:
            for action in ("labeled", "unlabeled"):
                yield "{} {}".format(action, label), pr_event(action, label=label), True
                yield "{} {} on a closed PR".format(action, label), pr_event(action, "closed", label), False

    def test_the_job_runs_exactly_when_it_carries_its_name(self):
        for event, ctx, runs in self.events():
            with self.subTest(event=event):
                self.assertEqual(bool(gh_eval(condition(self.values[("ratchet", "if")]), ctx)), runs)
                name = gh_render(self.values[("ratchet", "name")], ctx)
                self.assertEqual(name == RATCHET["ratchet"], runs, name)
                group = gh_render(self.values[("concurrency", "group")], ctx)
                prefix = "ratchet-" + ("42" if ctx["github"]["event_name"] == "pull_request" else "refs/heads/develop")
                self.assertEqual(group, prefix if runs else prefix + "-idle-99")

    def test_label_events_re_run_it_and_the_label_is_read(self):
        self.assertIn("types: [opened, synchronize, reopened, labeled, unlabeled]", self.text)
        self.assertIn("contains(github.event.pull_request.labels.*.name, 'ratchet-loosening')", self.text)
        self.assertIn("--allow-if-merged-pr-labelled \"$GITHUB_SHA\"", self.text)
        self.assertIn("pull-requests: read", self.text)

    def test_a_skipped_job_is_not_named_after_its_check(self):
        raw = self.values[("ratchet", "name")].strip()
        self.assertTrue(raw.startswith("${{") and raw.endswith("}}"), raw)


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
