#!/usr/bin/env python3
"""Source gates of the test suite (docs/testing/test-architecture.md, section 10): gates 7, 8 and 14.

  check_suite_sources.py shape [--root DIR]
      Gate 7, the part a compiler cannot see. BannedApiAnalyzers (dotnet/build/NOPE.BannedApis.targets) checks
      the APIs that .NET compiles; this checks every source of Assets/Tests/Suite and Assets/Tests/TestKit
      as text, including code that only Unity compiles (#if UNITY_5_3_OR_NEWER):
        - no asynchronous test method: a [Test], [TestCase], [TestCaseSource], [Theory] or [UnityTest] method
          that is `async` or returns Task, ValueTask, UniTask, UniTaskVoid or Awaitable;
        - [UnityTest] only in Suite/UnitySmoke (the smoke set, section 3);
        - none of the waits that only exist in Unity (UniTask.Delay, DelayFrame, NextFrame, ...;
          Awaitable.NextFrameAsync, WaitForSecondsAsync, ...) and none of the banned names of
          BannedSymbols.txt, outside Suite/UnitySmoke.
      The legacy folders are exempt until they are deleted (section 12).

  check_suite_sources.py skips [--root DIR] [--repo OWNER/REPO] [--offline]
      Gate 8: every [Ignore], [Explicit], Ignore = / IgnoreReason = / Explicit = of a test attribute,
      .Ignore( / .Explicit( of a TestCaseData, Assert.Ignore and Assert.Inconclusive names an issue as #<number>
      in its reason, and that issue is open (GitHub REST API through `gh api`; GH_TOKEN in CI). A kit helper
      that skips with the issue of its caller (SKIP_HELPERS) is checked at its call sites, which must pass the
      issue as a number. Scope: every *.cs under Assets/Tests, dotnet/tests and dotnet/tools.
      --offline checks the reasons but not the issue states.

  check_suite_sources.py meta [--root DIR]
      Gate 14: every file and folder under Assets/Tests that git tracks has a .meta next to it, and every
      .meta belongs to a tracked file or folder. Names Unity ignores (a leading '.', a trailing '~') need none.

Exit code 0 when the gate passes, 1 when it fails, 2 for a wrong command line. Standard library only.
"""
import argparse
import json
import os
import re
import subprocess
import sys

SUITE_DIRS = ("Assets/Tests/Suite/", "Assets/Tests/TestKit/")
SMOKE_DIR = "Assets/Tests/Suite/UnitySmoke/"
SKIP_SCOPE = ("Assets/Tests/", "dotnet/tests/", "dotnet/tools/")
META_ROOT = "Assets/Tests"

# Kit methods that skip a test with an issue their caller passes (Assert.Ignore("... #" + issue)): the call
# must pass the issue as an integer literal. The kit's self-tests of a helper (Suite/Kit) call it to check
# the skip itself and catch it; they are not skipped.
SKIP_HELPERS = ("RequireOptimizedCode",)
SKIP_HELPER_SELF_TESTS = "Assets/Tests/Suite/Kit/"

TEST_ATTRIBUTES = ("Test", "TestCase", "TestCaseSource", "Theory", "UnityTest")
ASYNC_RETURN = re.compile(r"^(?:System\.Threading\.Tasks\.|Cysharp\.Threading\.Tasks\.|UnityEngine\.)?"
                          r"(?:Task|ValueTask|UniTask|UniTaskVoid|Awaitable)\b")
UNITY_TEST_ATTRIBUTE = re.compile(r"(?:(?<=\[)|(?<=,))\s*(?:UnityEngine\.TestTools\.)?UnityTest(?:Attribute)?\s*(?=[\](,])")

# Waits, clocks and schedulers (section 3). BannedApiAnalyzers checks what .NET compiles; this list also
# covers Unity-only APIs (UniTask's PlayerLoop methods, UnityEngine.Awaitable's frame methods) and code
# that only Unity compiles.
BANNED = [
    (re.compile(r"\bUniTask\s*\.\s*(Delay|DelayFrame|NextFrame|Yield|WaitForEndOfFrame|WaitForFixedUpdate|"
                r"WaitForSeconds|WaitUntil|WaitWhile|WaitUntilValueChanged|WaitUntilCanceled|Run|RunOnThreadPool|"
                r"SwitchToThreadPool|SwitchToTaskPool|SwitchToMainThread|SwitchToSynchronizationContext|"
                r"ReturnToMainThread|ReturnToSynchronizationContext|ReturnToCurrentSynchronizationContext)\b"),
     "a frame, a delay or a thread switch is a wait; complete a ManualUniTask instead"),
    (re.compile(r"\bAwaitable\s*\.\s*(NextFrameAsync|WaitForSecondsAsync|FixedUpdateAsync|EndOfFrameAsync|"
                r"BackgroundThreadAsync|MainThreadAsync|FromAsyncOperation)\b"),
     "a frame, a delay or a thread switch is a wait; complete a ManualAwaitable instead"),
    (re.compile(r"\bTask\s*\.\s*Delay\b|\bThread\s*\.\s*Sleep\b|\bWaitForSeconds(?:Realtime)?\b"),
     "a test never waits; complete a kit source instead"),
    (re.compile(r"\bStopwatch\b|\bDateTime\s*\.\s*(?:Now|UtcNow)\b|\bTime\s*\.\s*(?:time|deltaTime|frameCount|"
                r"realtimeSinceStartup|unscaledTime)\b"),
     "a test never reads a clock or a frame counter"),
    (re.compile(r"\bSystem\s*\.\s*Random\b|\bnew\s+Random\s*\("), "use the kit's Rng (a fixed seed)"),
    (re.compile(r"\bAssert\s*\.\s*(?:ThrowsAsync|CatchAsync|DoesNotThrowAsync)\b"),
     "no asynchronous assertions; read the outcome through a probe"),
]


def strip_code(text, keep_strings=False):
    """The text with comments (and, unless keep_strings, the contents of string and char literals) replaced
    by spaces. Line breaks and offsets are kept, so a position in the result is the same position in text."""
    out = list(text)
    i, n = 0, len(text)

    def blank(a, b):
        for k in range(a, b):
            if out[k] != "\n":
                out[k] = " "

    while i < n:
        c = text[i]
        if text.startswith("//", i):
            j = text.find("\n", i)
            j = n if j < 0 else j
            blank(i, j)
            i = j
        elif text.startswith("/*", i):
            j = text.find("*/", i + 2)
            j = n if j < 0 else j + 2
            blank(i, j)
            i = j
        elif c == '"' or (c in "@$" and text.startswith('"', i + 1)) or text.startswith(('$@"', '@$"'), i):
            start = i
            prefix = 0
            while text[i] in "@$":
                prefix += 1
                i += 1
            verbatim = "@" in text[start:i]
            i += 1  # the opening quote
            while i < n:
                if verbatim and text.startswith('""', i):
                    i += 2
                elif not verbatim and text[i] == "\\":
                    i += 2
                elif text[i] == '"':
                    break
                else:
                    i += 1
            if not keep_strings:
                blank(start + prefix + 1, min(i, n))
            i += 1
        elif c == "'":
            j = i + 1
            while j < n and text[j] != "'" and text[j] != "\n":
                j += 2 if text[j] == "\\" else 1
            if not keep_strings:
                blank(i + 1, min(j, n))
            i = j + 1
        else:
            i += 1
    return "".join(out)


def line_of(text, pos):
    return text.count("\n", 0, pos) + 1


def matching(text, open_pos, opening="(", closing=")"):
    """Index of the bracket that closes the one at open_pos (in code without strings and comments)."""
    depth = 0
    for k in range(open_pos, len(text)):
        if text[k] == opening:
            depth += 1
        elif text[k] == closing:
            depth -= 1
            if depth == 0:
                return k
    return -1


def git_files(root, prefixes):
    out = subprocess.run(["git", "-C", root, "ls-files", "-z", "--"] + list(prefixes),
                         check=True, capture_output=True).stdout.decode("utf-8")
    return sorted(p for p in out.split("\0") if p)


def read(root, rel):
    with open(os.path.join(root, rel), encoding="utf-8-sig") as fh:
        return fh.read()


# --- gate 7 ---------------------------------------------------------------------------------------------

ATTRIBUTE_SECTION = re.compile(r"\[[^\[\]]*\]")
METHOD = re.compile(
    r"(?P<attrs>(?:\[[^\[\]]*\]\s*)+)"
    r"(?P<mods>(?:(?:public|private|protected|internal|static|async|virtual|override|sealed|new|unsafe|extern)\s+)*)"
    r"(?P<ret>[A-Za-z_][\w.]*(?:\s*<[^;{}()]*?>)?(?:\s*\[\s*\])*\??)\s+(?P<name>[A-Za-z_]\w*)\s*(?:<[^;{}()]*?>)?\s*\(")


def attribute_names(attrs):
    names = []
    for section in ATTRIBUTE_SECTION.findall(attrs):
        body = section[1:-1]
        depth, start = 0, 0
        for k, ch in enumerate(body + ","):
            if ch in "(<":
                depth += 1
            elif ch in ")>":
                depth -= 1
            elif ch == "," and depth == 0:
                part = body[start:k].strip()
                start = k + 1
                m = re.match(r"(?:[A-Za-z_]\w*\s*:\s*)?([A-Za-z_][\w.]*)", part)
                if m:
                    name = m.group(1).rsplit(".", 1)[-1]
                    names.append(name[:-len("Attribute")] if name.endswith("Attribute") else name)
    return names


def check_shape(root):
    problems = []
    for rel in git_files(root, SUITE_DIRS):
        if not rel.endswith(".cs"):
            continue
        code = strip_code(read(root, rel))
        smoke = rel.startswith(SMOKE_DIR)
        for m in METHOD.finditer(code):
            names = attribute_names(m.group("attrs"))
            if not any(n in TEST_ATTRIBUTES for n in names):
                continue
            mods = m.group("mods").split()
            ret = re.sub(r"\s+", "", m.group("ret"))
            if "async" in mods or ASYNC_RETURN.match(ret):
                problems.append("{}:{}: {} is an asynchronous test ({}{}); every test of the suite is a synchronous "
                                "[Test] public void that completes its inputs itself (test-architecture.md section 3)"
                                .format(rel, line_of(code, m.start("name")), m.group("name"),
                                        "async " if "async" in mods else "", ret))
        if not smoke:
            for m in UNITY_TEST_ATTRIBUTE.finditer(code):
                problems.append("{}:{}: [UnityTest] outside Suite/UnitySmoke; the smoke set is the only place for "
                                "frame-based tests (test-architecture.md section 3)".format(rel, line_of(code, m.start())))
            for pattern, why in BANNED:
                for m in pattern.finditer(code):
                    problems.append("{}:{}: {}: {} (test-architecture.md section 3)".format(
                        rel, line_of(code, m.start()), re.sub(r"\s+", "", m.group(0)), why))
    return problems


# --- gate 8 ---------------------------------------------------------------------------------------------

SKIP_ATTRIBUTE = re.compile(r"(?:(?<=\[)|(?<=,))\s*(?:NUnit\.Framework\.)?(?P<kind>Ignore|Explicit)(?:Attribute)?\s*(?=[\](,])")
SKIP_PROPERTY = re.compile(r"\b(?P<kind>Ignore|IgnoreReason|Explicit)\s*=(?!=)")
SKIP_CALL = re.compile(r"(?:\bAssert\s*\.\s*(?P<assert>Ignore|Inconclusive)|\.\s*(?P<fluent>Ignore|Explicit))\s*\(")
ISSUE = re.compile(r"#(\d+)")


def enclosing_method(code, pos):
    found = None
    for m in re.finditer(r"\b(?:public|private|protected|internal)\b[^;{}=]*?\b([A-Za-z_]\w*)\s*\([^;{}]*\)\s*\{", code[:pos]):
        found = m.group(1)
    return found


def string_contents(text):
    """The contents of the string literals in an argument text (escapes left as written)."""
    return " ".join(m.group(1) for m in re.finditer(r'"((?:[^"\\]|\\.)*)"', text))


def skip_sites(rel, text):
    """[(line, construct, issues, problem)] for one file: issues found in the reason, or a problem."""
    code = strip_code(text)
    sites = []

    def add(pos, construct, argument_text, allow_forwarded=False):
        reason = string_contents(argument_text)
        issues = [int(n) for n in ISSUE.findall(reason)]
        problem = None
        if not issues:
            forwarded = allow_forwarded and re.search(r'#"\s*\+\s*[A-Za-z_]\w*', argument_text)
            if forwarded:
                return
            problem = "{} without an issue: the reason must name an open issue as #<number>".format(construct)
        sites.append((line_of(code, pos), construct, issues, problem))

    for m in SKIP_ATTRIBUTE.finditer(code):
        after = m.end()
        while after < len(code) and code[after] == " ":
            after += 1
        argument = ""
        if after < len(code) and code[after] == "(":
            close = matching(code, after)
            argument = text[after:close + 1]
        add(m.start("kind"), "[{}]".format(m.group("kind")), argument)
    for m in SKIP_PROPERTY.finditer(code):
        # A named argument of an attribute: Ignore = "...", IgnoreReason = "...", Explicit = true (with Reason = "...").
        section_start = code.rfind("[", 0, m.start())
        section_end = code.find("]", m.end())
        if section_start < 0 or section_end < 0 or code.rfind("]", 0, m.start()) > section_start:
            continue
        add(m.start("kind"), "{} = in an attribute".format(m.group("kind")), text[section_start:section_end + 1])
    for m in SKIP_CALL.finditer(code):
        close = matching(code, m.end() - 1)
        argument = text[m.end() - 1:close + 1]
        kind = m.group("assert") or m.group("fluent")
        construct = "Assert.{}".format(kind) if m.group("assert") else ".{}(...)".format(kind)
        helper = enclosing_method(code, m.start())
        add(m.start(), construct, argument, allow_forwarded=helper in SKIP_HELPERS and rel.startswith("Assets/Tests/TestKit/"))
    for helper in SKIP_HELPERS:
        for m in re.finditer(r"\b" + helper + r"\s*\(", code):
            before = code[:m.start()].rstrip()
            if before.endswith(("void", "static")) or re.search(r"\b(?:void|bool|int)\s*$", before):
                continue  # the declaration
            if rel.startswith(SKIP_HELPER_SELF_TESTS):
                continue
            close = matching(code, m.end() - 1)
            argument = text[m.end():close].strip()
            if re.fullmatch(r"\d+", argument):
                sites.append((line_of(code, m.start()), helper, [int(argument)], None))
            else:
                sites.append((line_of(code, m.start()), helper, [],
                              "{}({}): pass the issue as a number, so that the gate can check it".format(helper, argument)))
    return sites


def issue_state(repo, number):
    """'open', 'closed', 'pull request' or 'missing'."""
    r = subprocess.run(["gh", "api", "repos/{}/issues/{}".format(repo, number)], capture_output=True, text=True)
    if r.returncode != 0:
        if "Not Found" in r.stdout + r.stderr or "404" in r.stdout + r.stderr:
            return "missing"
        raise RuntimeError("gh api repos/{}/issues/{} failed: {}".format(repo, number, (r.stderr or r.stdout).strip()))
    data = json.loads(r.stdout)
    return "pull request" if "pull_request" in data else data.get("state", "missing")


def check_skips(root, repo, offline, state=issue_state):
    problems, uses = [], []
    for rel in git_files(root, SKIP_SCOPE):
        if not rel.endswith(".cs"):
            continue
        for line, construct, issues, problem in skip_sites(rel, read(root, rel)):
            if problem:
                problems.append("{}:{}: {}".format(rel, line, problem))
            else:
                uses.append((rel, line, construct, issues))
    if not offline:
        states = {}
        for rel, line, construct, issues in uses:
            for number in issues:
                if number not in states:
                    states[number] = state(repo, number)
                if states[number] != "open":
                    problems.append("{}:{}: {} names #{}, which is {}; a skipped test needs an open issue (remove the "
                                    "skip when the issue is closed)".format(rel, line, construct, number, states[number]))
    report = ["{}:{}: {} #{}".format(rel, line, construct, ", #".join(str(n) for n in issues)) for rel, line, construct, issues in uses]
    return problems, report


# --- gate 14 --------------------------------------------------------------------------------------------

def unity_ignores(name):
    return name.startswith(".") or name.endswith("~") or name.lower() == "cvs" or name.endswith(".tmp")


def check_meta(root):
    files = git_files(root, [META_ROOT + "/", META_ROOT + ".meta"])
    tracked = set(files)
    assets, metas = set(), set()
    for path in files:
        parts = path.split("/")
        if any(unity_ignores(p) for p in parts[1:]):
            continue
        if path.endswith(".meta"):
            metas.add(path)
        else:
            assets.add(path)
        for k in range(2, len(parts)):  # every folder from Assets/Tests down
            assets.add("/".join(parts[:k]))
    assets.discard("Assets")
    problems = []
    for asset in sorted(assets):
        if asset + ".meta" not in tracked:
            problems.append("{}: no {}.meta; Unity would create one with a new GUID on every checkout (commit the one "
                            "Unity made)".format(asset, os.path.basename(asset)))
    for meta in sorted(metas):
        if meta[:-len(".meta")] not in assets:
            problems.append("{}: orphan .meta: no file or folder {} (delete it with the asset it belonged to)".format(
                meta, meta[:-len(".meta")]))
    return problems, ["{} assets, {} .meta files under {}".format(len(assets), len(metas), META_ROOT)]


def finish(gate, problems, report):
    for line in report:
        print(line)
    for problem in problems:
        print("::error title={}::{}".format(gate, problem))
    print("{}: {}".format(gate, "FAILED ({} problem(s))".format(len(problems)) if problems else "OK"))
    return 1 if problems else 0


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("gate", choices=("shape", "skips", "meta"))
    p.add_argument("--root", default=".", help="the repository root (default: the current directory)")
    p.add_argument("--repo", default=os.environ.get("GITHUB_REPOSITORY", "kwan3854/Unity-NOPE"))
    p.add_argument("--offline", action="store_true", help="skips: do not ask GitHub whether the issues are open")
    args = p.parse_args(argv)
    root = os.path.abspath(args.root)
    if args.gate == "shape":
        problems = check_shape(root)
        return finish("Gate 7 (suite shape)", problems, ["{} sources checked".format(
            len([f for f in git_files(root, SUITE_DIRS) if f.endswith(".cs")]))])
    if args.gate == "skips":
        try:
            problems, report = check_skips(root, args.repo, args.offline)
        except RuntimeError as e:
            return finish("Gate 8 (skipped tests)", [str(e)], [])
        if args.offline:
            report.append("--offline: the issue states were not checked")
        return finish("Gate 8 (skipped tests)", problems, report or ["no skipped or explicit tests"])
    problems, report = check_meta(root)
    return finish("Gate 14 (.meta files)", problems, report)


if __name__ == "__main__":
    sys.exit(main())
