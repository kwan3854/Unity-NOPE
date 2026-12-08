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
      The reason is the text of the string literals of the skip's own argument: of Ignore = or IgnoreReason =,
      and of Reason = for Explicit = (Explicit = false is no skip); never a comment or another argument. The
      gate cannot see types, so it reads every .Ignore( and .Explicit( call as a TestCaseData one; a method of
      another type with that name needs an issue in its argument as well (none exists today).

  Gates 7 and 8 read the sources with cs_source.py, a C# lexer and declaration parser (interpolated, verbatim
  and raw strings, directives, attribute targets and arguments). A source it cannot read fails the gate:
  a construct it does not know is a problem, never code it skips.

  check_suite_sources.py exclusions [--root DIR] [--repo OWNER/REPO] [--offline]
      Gates 2 to 4, what the measurement cannot see: no source of Packages/Unity-NOPE/Runtime hides code from
      mutation or coverage (a `Stryker disable` comment; ExcludeFromCodeCoverage, ExcludeFromCoverage,
      GeneratedCode or CompilerGenerated, as an attribute or any other use of the name), unless
      docs/testing/measurement-exclusions.txt lists the file with an open issue (`<path>  #<issue> <reason>`).
      A listed file that has no such exclusion any more fails too: the list only shrinks. An exclusion removes
      mutants or lines from both sides of a ratio, so the ratio of baseline.json could rise while a survivor
      is hidden (#133 review).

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

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cs_source  # noqa: E402

SUITE_DIRS = ("Assets/Tests/Suite/", "Assets/Tests/TestKit/")
SMOKE_DIR = "Assets/Tests/Suite/UnitySmoke/"
SKIP_SCOPE = ("Assets/Tests/", "dotnet/tests/", "dotnet/tools/")
RUNTIME_DIR = "Packages/Unity-NOPE/Runtime/"
EXCLUSIONS = "docs/testing/measurement-exclusions.txt"
EXCLUDING_NAMES = ("ExcludeFromCodeCoverage", "ExcludeFromCoverage", "GeneratedCode", "CompilerGenerated")
STRYKER_DISABLE = re.compile(r"\bStryker\s+disable\b", re.IGNORECASE)
META_ROOT = "Assets/Tests"

# Kit methods that skip a test with an issue their caller passes (Assert.Ignore("... #" + issue)): the call
# must pass the issue as an integer literal. The kit's self-tests of a helper (Suite/Kit) call it to check
# the skip itself and catch it; they are not skipped.
SKIP_HELPERS = ("RequireOptimizedCode",)
SKIP_HELPER_SELF_TESTS = "Assets/Tests/Suite/Kit/"

TEST_ATTRIBUTES = ("Test", "TestCase", "TestCaseSource", "Theory", "UnityTest")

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
    """The text with comments, directive lines and (unless keep_strings) the contents of string and char
    literals replaced by spaces; interpolation holes stay code. Offsets and line breaks are kept. Raises
    cs_source.CsSyntaxError for a source it cannot read."""
    return cs_source.code_view(text, keep_strings)


def unreadable(rel, error):
    return ("{}:{}: the gate cannot read this file ({}); it fails closed rather than skip code it does not "
            "understand. Write the construct more plainly, or teach .github/scripts/cs_source.py to read it"
            .format(rel, error.line, error.reason))


def line_of(text, pos):
    return text.count("\n", 0, pos) + 1


def git_files(root, prefixes):
    out = subprocess.run(["git", "-C", root, "ls-files", "-z", "--"] + list(prefixes),
                         check=True, capture_output=True).stdout.decode("utf-8")
    return sorted(p for p in out.split("\0") if p)


def read(root, rel):
    with open(os.path.join(root, rel), encoding="utf-8-sig") as fh:
        return fh.read()


# --- gate 7 ---------------------------------------------------------------------------------------------

ASYNC_TYPES = ("Task", "ValueTask", "UniTask", "UniTaskVoid", "Awaitable")


def type_name(tokens):
    """The simple name of a type written as tokens: Task for global::System.Threading.Tasks.Task<int>?."""
    name = None
    for tok in tokens:
        if tok.kind == "punct" and tok.text in ("<", "?", "[", "("):
            break
        if tok.kind == "ident":
            name = tok.text
    return name


def nothing_to_check(scope):
    return ("no C# source under {}: the gate checked nothing (a wrong --root, or the folders moved); it fails "
            "rather than pass on an empty scope".format(", ".join(scope)))


def check_shape(root):
    problems = []
    sources = [rel for rel in git_files(root, SUITE_DIRS) if rel.endswith(".cs")]
    if not sources:
        return [nothing_to_check(SUITE_DIRS)]
    for rel in sources:
        text = read(root, rel)
        try:
            declarations, parser = cs_source.parse(text)
            code = cs_source.code_view(text)
        except cs_source.CsSyntaxError as e:
            problems.append(unreadable(rel, e))
            continue
        line = parser.lexer.line
        smoke = rel.startswith(SMOKE_DIR)
        for decl in cs_source.walk(declarations):
            names = [a.name for a in decl.attributes if a.target in (None, "method")]
            if decl.is_method and any(n in TEST_ATTRIBUTES for n in names):
                written = "".join(t.text for t in decl.return_type)
                if "async" in decl.modifiers or type_name(decl.return_type) in ASYNC_TYPES:
                    problems.append("{}:{}: {} is an asynchronous test ({}{}); every test of the suite is a synchronous "
                                    "[Test] public void that completes its inputs itself (test-architecture.md section 3)"
                                    .format(rel, line(decl.name_token.start), decl.name,
                                            "async " if "async" in decl.modifiers else "", written))
            if not smoke:
                for attribute in decl.attributes:
                    if attribute.name == "UnityTest":
                        problems.append("{}:{}: [UnityTest] outside Suite/UnitySmoke; the smoke set is the only place for "
                                        "frame-based tests (test-architecture.md section 3)".format(rel, line(attribute.token.start)))
        if not smoke:
            for pattern, why in BANNED:
                for m in pattern.finditer(code):
                    problems.append("{}:{}: {}: {} (test-architecture.md section 3)".format(
                        rel, line_of(code, m.start()), re.sub(r"\s+", "", m.group(0)), why))
    return problems


# --- gate 8 ---------------------------------------------------------------------------------------------

ISSUE = re.compile(r"#(\d+)")


def closing(tokens, open_index):
    """Index of the token that closes the bracket at open_index (the lexer checked that brackets balance)."""
    depth = 0
    for k in range(open_index, len(tokens)):
        tok = tokens[k]
        if tok.kind == "punct" and tok.text in "([{":
            depth += 1
        elif tok.kind == "punct" and tok.text in ")]}":
            depth -= 1
            if depth == 0:
                return k
    raise cs_source.CsSyntaxError("a bracket is not closed", 0)


def forwarded_issue(tokens):
    """A reason that ends in '#' + an identifier: the issue a kit helper received from its caller."""
    return any(t.kind == "string" and t.value.rstrip().endswith("#") and k + 2 < len(tokens)
               and tokens[k + 1].is_("+") and tokens[k + 2].kind == "ident" for k, t in enumerate(tokens))


def skip_sites(rel, text):
    """[(line, construct, issues, problem)] for one file: issues found in the reason, or a problem. The reason
    is the text of the string literals of the skip's own argument (comments are not arguments). Raises
    cs_source.CsSyntaxError for a source the gate cannot read."""
    declarations, parser = cs_source.parse(text)
    line = parser.lexer.line
    sites = []

    def add(tok, construct, arguments, allow_forwarded=False):
        issues = [int(n) for n in ISSUE.findall(cs_source.string_text(arguments))]
        problem = None
        if not issues:
            if allow_forwarded and forwarded_issue(arguments):
                return
            problem = "{} without an issue: the reason must name an open issue as #<number>".format(construct)
        sites.append((line(tok.start), construct, issues, problem))

    members = []
    names = set()
    for decl in cs_source.walk(declarations):
        if decl.name_token is not None:
            names.add(id(decl.name_token))
        if decl.kind == "member" and decl.body:
            members.append((decl.body[0], decl.body[1], decl.name))
        for attribute in decl.attributes:
            named = {name: value for name, value in attribute.args if name}
            if attribute.name in ("Ignore", "Explicit"):
                positional = [value for name, value in attribute.args if name is None]
                add(attribute.token, "[{}]".format(attribute.name), positional[0] if positional else [])
            for key in ("Ignore", "IgnoreReason"):
                if key in named:
                    add(attribute.token, "{} = in an attribute".format(key), named[key])
            if "Explicit" in named:
                value = named["Explicit"]
                if not (len(value) == 1 and value[0].is_("false")):
                    add(attribute.token, "Explicit = in an attribute", named.get("Reason", []))

    def enclosing(index):
        inside = [m for m in members if m[0] <= index <= m[1]]
        return min(inside, key=lambda m: m[1] - m[0])[2] if inside else None

    in_kit = rel.startswith("Assets/Tests/TestKit/")

    def calls(tokens, owner):
        for k, tok in enumerate(tokens):
            if tok.kind == "string":
                for hole in tok.holes:
                    calls(hole, k if owner is None else owner)
            if not tok.is_("(") or k == 0 or tokens[k - 1].kind != "ident":
                continue
            name = tokens[k - 1]
            arguments = tokens[k + 1:closing(tokens, k)]
            at = k if owner is None else owner
            dotted = k >= 2 and tokens[k - 2].is_(".")
            receiver = tokens[k - 3] if dotted and k >= 3 else None
            if dotted and receiver is not None and receiver.is_("Assert") and name.text in ("Ignore", "Inconclusive"):
                add(name, "Assert.{}".format(name.text), arguments,
                    allow_forwarded=in_kit and enclosing(at) in SKIP_HELPERS)
            elif dotted and name.text in ("Ignore", "Explicit"):
                add(name, ".{}(...)".format(name.text), arguments)
            elif name.text in SKIP_HELPERS and id(name) not in names and not rel.startswith(SKIP_HELPER_SELF_TESTS):
                if len(arguments) == 1 and arguments[0].kind == "number" and arguments[0].text.isdigit():
                    sites.append((line(name.start), name.text, [int(arguments[0].text)], None))
                else:
                    written = text[arguments[0].start:arguments[-1].end] if arguments else ""
                    sites.append((line(name.start), name.text, [],
                                  "{}({}): pass the issue as a number, so that the gate can check it".format(name.text, written)))

    calls(parser.tokens, None)
    return sorted(sites, key=lambda site: site[0])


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
    sources = [rel for rel in git_files(root, SKIP_SCOPE) if rel.endswith(".cs")]
    if not sources:
        return [nothing_to_check(SKIP_SCOPE)], []
    for rel in sources:
        try:
            found = skip_sites(rel, read(root, rel))
        except cs_source.CsSyntaxError as e:
            problems.append(unreadable(rel, e))
            continue
        for line, construct, issues, problem in found:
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


# --- gates 2 to 4: exclusions in the runtime ---------------------------------------------------------------

def exclusion_sites(text):
    """[(line, what)] of the comments and names that hide code from Stryker or coverlet. Raises CsSyntaxError."""
    tokens, lexer = cs_source.lex(text)
    sites = []
    for start, end in lexer.trivia:
        if STRYKER_DISABLE.search(text[start:end]):
            sites.append((lexer.line(start), "a `Stryker disable` comment"))
    for tok in cs_source.all_tokens(tokens):
        name = tok.text.lstrip("@") if tok.kind == "ident" else ""
        if name.endswith("Attribute"):
            name = name[:-len("Attribute")]
        if name in EXCLUDING_NAMES:
            sites.append((lexer.line(tok.start), name))
    return sorted(sites)


def read_exclusions(root):
    """({path: issue}, problems) of docs/testing/measurement-exclusions.txt; a missing file lists nothing."""
    listed, problems = {}, []
    full = os.path.join(root, EXCLUSIONS)
    if not os.path.exists(full):
        return listed, problems
    for number, line in enumerate(read(root, EXCLUSIONS).splitlines(), 1):
        s = line.strip()
        if not s or s.startswith("//"):
            continue
        m = re.match(r"^(\S+)\s+#(\d+)\s+\S", s)
        if not m:
            problems.append("{}:{}: expected `<path>  #<issue> <reason>`: {}".format(EXCLUSIONS, number, s))
        elif m.group(1) in listed:
            problems.append("{}:{}: {} is listed twice".format(EXCLUSIONS, number, m.group(1)))
        else:
            listed[m.group(1)] = int(m.group(2))
    return listed, problems


def check_exclusions(root, repo, offline, state=issue_state):
    listed, problems = read_exclusions(root)
    sources = [rel for rel in git_files(root, [RUNTIME_DIR]) if rel.endswith(".cs")]
    if not sources:
        return [nothing_to_check([RUNTIME_DIR])], []
    report, found = [], set()
    for rel in sources:
        try:
            sites = exclusion_sites(read(root, rel))
        except cs_source.CsSyntaxError as e:
            problems.append(unreadable(rel, e))
            continue
        if sites:
            found.add(rel)
        for line, what in sites:
            if rel in listed:
                report.append("{}:{}: {} (listed, #{})".format(rel, line, what, listed[rel]))
            else:
                problems.append("{}:{}: {} hides code from the mutation score or the coverage (gates 2 to 4): a hidden "
                                "survivor or uncovered line raises the ratio instead of failing it. Remove it, or list "
                                "the file in {} with an open issue".format(rel, line, what, EXCLUSIONS))
    for rel in sorted(set(listed) - found):
        problems.append("{}: {} has no Stryker disable comment or coverage exclusion (any more): remove its line, the "
                        "list only shrinks".format(EXCLUSIONS, rel))
    if not offline:
        for rel, number in sorted(listed.items()):
            status = state(repo, number)
            if status != "open":
                problems.append("{}: {} names #{}, which is {}; an exclusion needs an open issue".format(
                    EXCLUSIONS, rel, number, status))
    report.append("{} runtime sources checked, {} listed in {}".format(len(sources), len(listed), EXCLUSIONS))
    return problems, report


# --- gate 14 --------------------------------------------------------------------------------------------

def unity_ignores(name):
    return name.startswith(".") or name.endswith("~") or name.lower() == "cvs" or name.endswith(".tmp")


def check_meta(root):
    files = git_files(root, [META_ROOT + "/", META_ROOT + ".meta"])
    if not files:
        return ["no file under {}: the gate checked nothing (a wrong --root?); it fails rather than pass on an "
                "empty scope".format(META_ROOT)], []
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
    p.add_argument("gate", choices=("shape", "skips", "exclusions", "meta"))
    p.add_argument("--root", default=".", help="the repository root (default: the current directory)")
    p.add_argument("--repo", default=os.environ.get("GITHUB_REPOSITORY", "kwan3854/Unity-NOPE"))
    p.add_argument("--offline", action="store_true", help="skips, exclusions: do not ask GitHub whether the issues are open")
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
    if args.gate == "exclusions":
        try:
            problems, report = check_exclusions(root, args.repo, args.offline)
        except RuntimeError as e:
            return finish("Gates 2 to 4 (exclusions)", [str(e)], [])
        return finish("Gates 2 to 4 (exclusions)", problems, report)
    problems, report = check_meta(root)
    return finish("Gate 14 (.meta files)", problems, report)


if __name__ == "__main__":
    sys.exit(main())
