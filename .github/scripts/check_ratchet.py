#!/usr/bin/env python3
"""The ratchet of the suite gates (#73; docs/testing/README.md, "Lowering a gate"): a change that loosens a gate
fails, unless a maintainer approves it for the current head commit with both the label ratchet-loosening and a
non-dismissed pull request review whose commit_id equals that head commit and whose first line is
`Approve ratchet-loosening for <40-hex head sha>` (#161).

  check_ratchet.py --base-ref REF [--root DIR] [--allow-loosening WHY]
                   [--allow-if-merged-pr-labelled SHA --repo OWNER/REPO] [--summary FILE]
      Compares the gate files of the working tree with REF (a push: github.event.before; by hand: origin/develop).

  check_ratchet.py --list-prs HEAD_SHA --pulls FILE [--github-output FILE]
      The open pull requests into develop whose head is HEAD_SHA, with their labels as they are now: FILE holds the
      pull requests as the REST API lists them (`gh api --paginate .../pulls?state=open`; several JSON values are
      read one after the other, a later copy of a PR replacing an earlier one). Writes prs=<JSON> and count=<n>.
      An empty FILE, text that is not JSON, or an entry that is not a pull request (missing number, state, labels,
      head.sha or base.ref) fails closed (exit 2, #237, #161).

  check_ratchet.py --judge-head HEAD_SHA --prs JSON [--root DIR] [--repo OWNER/REPO] [--summary FILE]
      A pull_request or pull_request_review run. Merges HEAD_SHA afresh into the current tip of develop (git fetch
      origin develop; the working tree of --root is changed) and compares the merge with that tip. A loosening is
      allowed only when every PR of JSON (the prs that --list-prs wrote) carries the label ratchet-loosening now AND
      has a non-dismissed review (APPROVED or COMMENTED) by a user with write, maintain, or admin permission on the
      repository whose `commit_id` equals HEAD_SHA and whose first line (split on LF only, stripping one trailing CR
      and spaces, not indented 4+ spaces) is `Approve ratchet-loosening for <40-hex HEAD_SHA>` (#161). So any push
      changes HEAD_SHA and fails again while the merge still loosens a gate, until a
      maintainer reviews the new head and submits a review with that first line for the new head. No extra API
      calls are made when nothing is loosened or when the label is absent. The event, its PR, its labels and its merge
      commit do not matter: a re-run judges with today's labels, reviews and develop, and an event on a closed PR
      judges the open ones that share its head (.github/workflows/ratchet.yml).

A loosening is:
  - docs/testing/baseline.json (gates 2 to 4): an entry removed, a metric whose lowest allowed ratio is lower
    (a lower count, a range that reaches lower, a larger denominator), a denominator that fell to 0, the file
    deleted. An entry whose code moved to another file is not removed when the move is declared and checked (#206,
    baseline_moves): an entry that is new at the head names the old file in "movedFrom", the old file is gone at the
    head and was a file of the base, the new entry's file is there at the head, both files are runtime files or both
    are analyzer files (NOPE.Analyzers/), the base has the old file's entry in the same region, the head no longer
    has it, no other entry claims it, and every number of the new entry is at least the old one's (unreferenced at
    most), each end of a range too, with no lower ratio. Anything else about a "movedFrom" is a loosening of its own,
    and the old entry still counts as removed. Every number of both files' entries must be a whole number of at
    least 0 or a [lowest, highest] range of two (check_baseline.read_entries), or the check cannot read them;
  - docs/testing/not-yet-referenced.*.txt (gate 5), dotnet/tests/flavor-parity-exceptions.txt (gate 6),
    docs/testing/measurement-exclusions.txt (gates 2 to 4), docs/testing/thread-hops.txt (gate 7, the statements that
    may hop threads): a line added, or the file new with lines;
  - dotnet/tests/unity-smoke-tests.json (gate 11): a name or a flavor removed, the file deleted;
  - dotnet/tests/test-floors.json (gate 1): a floor lowered or removed (project, framework, Unity job,
    platform), maxAboveFloor raised or removed, the file deleted;
  - dotnet/build/BannedSymbols.txt (gate 7): a banned symbol removed;
  - dotnet/benchmarks/Regression/baseline.json (the regression benchmark gates, #97): `release` moved to a lower
    version, or its `commit` changed while `release` stays; a scenario removed from `catalogue`, its zero-allocation
    mark cleared (per framework, #182: a framework that leaves the mark's list clears it there), its kind or its ops
    changed, the order of the scenarios changed (a new one may come anywhere); a `since` raised, added to a scenario
    the base had, or removed while `release` is older than it (#182); an allocation ceiling raised, or removed while
    `release` stays; an allocation increase added, raised, widened to both frameworks or re-pointed (its `against`
    changed); a declared worst case or cross-runtime trade added or re-pointed, its bound or effective player bound
    raised, a target removed, a player's ratio raised or the player removed; when `release` changes, every increase
    and declaration it keeps (they were approved against the last release); the file deleted (a new file is compared with an empty one). The file is read
    strictly: a repeated key, NaN or Infinity, a `release` that is not vX.Y.Z, a `commit` that is not 40 lowercase hex
    digits, an `ops` that is not a whole number above 0, a `zero_allocation` that is not true, false or a list of
    some frameworks, or a `since` that is not vX.Y.Z cannot be read. What depends on the release (an `against`, a
    `since` not newer than `release`) is regression.py's to refuse: a release move can leave develop's file so;
  - dotnet/benchmarks/Regression/results/players/noise-floor.json (the players' time gates, #97 phase 2): a player
    configuration's entry removed, its recorded time gate moved down (blocking to advisory or informational, advisory
    to informational), its floor widened (a lower low or a higher high of `mixed_range`, a higher
    `mixed_p90_deviation`); the file deleted (a new file is compared with an empty one). Read strictly, as above; an
    entry without those three fields, or with a range that is not two finite numbers, the lower first, cannot be read;
  - docs/testing/code-size-budget.json (the code-size gate, #83; dotnet/benchmarks/HeadToHead/README.md, "The code-size
    gate"): a reference raised or removed (what nope or both adds over base, per level and measure), threshold_percent
    or stale_percent raised or removed, the file deleted (a new file is compared with none). A higher reference is the
    explicit decision a growth of NOPE's code needs. Also a narrower measurement (#222 review), which shrinks the
    deltas so that lower references follow: a configuration, a define or a row of one, a Unity package or a level
    removed from what the base's budget measured. A changed version (Unity, a package, the toolchain) alone is not
    one: a re-measured budget's references are judged as numbers. Read strictly, as above; an empty object, a
    percentage that is not a whole number 0 or more, a reference that is not a whole number above 0, or a `measured`
    whose defines, rows or packages are not of the budget's shape, cannot be read;
  - the switches of the banned-API analyzer (gate 7), in any tracked .editorconfig or *.globalconfig (the root one
    and any other, which check_suite_sources.py shape fails anyway): any change to the lines that name RS0030 or
    dotnet_analyzer_diagnostic, or set root, is_global or generated_code, or to the sections that hold them; in any
    *.props, *.targets or *.csproj (XML comments left out): a line removed that names BannedApi, BannedSymbols or
    TreatWarningsAsErrors (the analyzer, its list, warnings as errors), or a line added that names RS0030,
    RunAnalyzers, TreatWarningsAsErrors, WarningsNotAsErrors or the analyzer config files (a <NoWarn>RS0030</NoWarn>,
    say).

What it cannot read fails closed (exit 2): a REF that does not resolve to a commit (a missing or empty
--base-ref, a shallow checkout without the base), a gate file that is not valid JSON or has the wrong shape, a git
error, a head that does not merge cleanly into develop, a --prs that is not the list --list-prs writes, a --pulls
that is empty or is not a list of pull requests.

Each loosening is an error (exit 1), unless:
  --judge-head: every open PR on the head carries the label ratchet-loosening (as the API has it when the run starts)
      AND has a non-dismissed review (APPROVED or COMMENTED) by a user with write, maintain or admin permission on the
      repository with commit_id == HEAD_SHA and an approval line naming ratchet-loosening (GitHub REST API through
      `gh api`, GH_TOKEN in CI; #161). Any API error or unreadable response fails closed (exit 2).
  --allow-loosening WHY: by hand; the loosenings are listed as warnings and in the job summary, for the review.
  --allow-if-merged-pr-labelled SHA: a push. The pushed commit must be the merge (or squash) commit of a merged
      pull request that carries the label AND has a commit-bound approval review for that merged PR's head commit
      (GitHub REST API through `gh api`, GH_TOKEN in CI; #161). A push that no such pull request explains fails, and
      an API error fails closed (exit 2).

Exit code 0 when nothing is loosened or the loosening is allowed, 1 when a loosening is not allowed, 2 when an
input cannot be read. Standard library only.
"""
import argparse
import json
import math
import os
import re
import subprocess
import sys
import urllib.parse

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from check_baseline import METRICS, high, is_analyzer, lowest_ratio, number_ends, read_entries, text  # noqa: E402

LABEL = "ratchet-loosening"
BASELINE = "docs/testing/baseline.json"
LISTS = ("docs/testing/not-yet-referenced.unitask.txt", "docs/testing/not-yet-referenced.awaitable.txt",
         "dotnet/tests/flavor-parity-exceptions.txt", "docs/testing/measurement-exclusions.txt",
         "docs/testing/thread-hops.txt")
SMOKE = "dotnet/tests/unity-smoke-tests.json"
FLOORS = "dotnet/tests/test-floors.json"
BANNED = "dotnet/build/BannedSymbols.txt"
REGRESSION = "dotnet/benchmarks/Regression/baseline.json"
REGRESSION_NAME = "Regression/baseline.json"
PLAYER_FLOOR = "dotnet/benchmarks/Regression/results/players/noise-floor.json"
PLAYER_FLOOR_NAME = "players/noise-floor.json"
CODE_SIZE = "docs/testing/code-size-budget.json"
CODE_SIZE_NAME = "code-size-budget.json"
CODE_SIZE_PERCENTS = ("threshold_percent", "stale_percent")
# A player configuration's time gate (players.py time_gate), from the strictest down.
PLAYER_GATES = {"blocking": 2, "advisory": 1, "informational": 0}
FRAMEWORKS = ("net8.0", "net9.0")
# regression.py PLAYER_CEILING: what a declared worst case without player_bound may lose on a player.
PLAYER_BOUND = 0.10
COMMIT = re.compile(r"[0-9a-f]{40}")
EDITORCONFIG = ".editorconfig"
ISSUE_SUFFIX = re.compile(r"\s+#\d+\b.*$")
BASE_BRANCH = "develop"
# The switches of the banned-API analyzer (RS0030), by kind of file.
CONFIG_SWITCH = re.compile(r"RS0030|dotnet_analyzer_diagnostic|^\s*(?:root|is_global|generated_code)\s*=", re.IGNORECASE)
MSBUILD_REMOVED = re.compile(r"BannedApi|BannedSymbols|TreatWarningsAsErrors", re.IGNORECASE)
MSBUILD_ADDED = re.compile(r"RS0030|RunAnalyzers|TreatWarningsAsErrors|WarningsNotAsErrors|AnalyzerConfigFiles|"
                           r"EditorConfigFiles", re.IGNORECASE)
XML_COMMENT = re.compile(r"<!--.*?-->", re.DOTALL)
IDENTITY = ["-c", "user.name=ratchet", "-c", "user.email=ratchet@invalid"]


class CannotRead(Exception):
    pass


# --- Reading both sides ------------------------------------------------------------------------------------------

def git(root, *args):
    return subprocess.run(["git", "-C", root] + list(args), capture_output=True, text=True)


def resolve(root, ref):
    if not ref:
        raise CannotRead("no base to compare with (an empty --base-ref; on a push, github.event.before is missing)")
    r = git(root, "rev-parse", "--verify", "--quiet", "--end-of-options", ref + "^{commit}")
    if r.returncode != 0 or not r.stdout.strip():
        raise CannotRead("the base {} is not a commit of this checkout (a shallow clone, or a ref that does not "
                         "exist); the ratchet cannot tell what the change loosens".format(ref))
    return r.stdout.strip()


def at_base(root, sha, path):
    """The file at the base commit, or None when it did not exist there."""
    listed = git(root, "ls-tree", "--name-only", sha, "--", path)
    if listed.returncode != 0:
        raise CannotRead("git ls-tree {} {}: {}".format(sha, path, listed.stderr.strip()))
    if listed.stdout.strip() != path:
        return None
    shown = git(root, "show", "{}:{}".format(sha, path))
    if shown.returncode != 0:
        raise CannotRead("git show {}:{}: {}".format(sha, path, shown.stderr.strip()))
    return shown.stdout


def in_tree(root, path):
    full = os.path.join(root, path)
    if not os.path.exists(full):
        return None
    try:
        with open(full, encoding="utf-8") as fh:
            return fh.read()
    except (OSError, UnicodeDecodeError) as e:
        raise CannotRead("{}: {}".format(path, e))


def _no_constant(name):
    raise ValueError("{} is not a number (JSON has no NaN or Infinity)".format(name))


def _no_repeated_key(pairs):
    out = {}
    for key, value in pairs:
        if key in out:
            raise ValueError("the key {!r} appears twice in one object".format(key))
        out[key] = value
    return out


def parse_json(text_, where, strict=False):
    """strict: NaN, Infinity and a key that appears twice are errors, as regression.py's load() reads the benchmark
    baseline. A plain parse keeps the last copy of a repeated key, which could hide a looser first copy."""
    try:
        if strict:
            return json.loads(text_, parse_constant=_no_constant, object_pairs_hook=_no_repeated_key)
        return json.loads(text_)
    except ValueError as e:
        raise CannotRead("{} is not valid JSON: {}".format(where, e))


# --- What loosens ------------------------------------------------------------------------------------------------

def list_keys(text_):
    """The entries of a list file: each line that is not blank or a // comment, without its #issue and reason."""
    keys = []
    for line in text_.splitlines():
        s = line.strip()
        if s and not s.startswith("//"):
            keys.append(ISSUE_SUFFIX.sub("", s))
    return keys


def banned_keys(text_):
    keys = set()
    for line in text_.splitlines():
        s = line.strip()
        if s and not s.startswith("#") and not s.startswith("//"):
            keys.add(s.split(";", 1)[0].strip())
    return keys


def is_config(path):
    name = os.path.basename(path)
    return name == ".editorconfig" or name.endswith(".globalconfig")


def is_msbuild(path):
    return path.endswith((".props", ".targets", ".csproj"))


def config_switches(text_):
    """(section, line) of the lines of an analyzer config that switch the banned-API analyzer."""
    section, found = "", []
    for line in text_.splitlines():
        s = line.strip()
        if s.startswith("[") and s.endswith("]"):
            section = s
        elif CONFIG_SWITCH.search(s) and not s.startswith("#") and not s.startswith(";"):
            found.append((section, re.sub(r"\s+", " ", s)))
    return sorted(found)


def msbuild_lines(text_):
    code = XML_COMMENT.sub(lambda m: "\n" * m.group(0).count("\n"), text_)
    return {re.sub(r"\s+", " ", line.strip()) for line in code.splitlines() if line.strip()}


def analyzer_loosened(path, old, new):
    if is_config(path):
        then, now = config_switches(old or ""), config_switches(new or "")
        if then == now:
            return []
        return ["{}: the switches of the banned-API analyzer (RS0030) changed: {} before, {} now".format(
            path, [line for _, line in then] or "none", [line for _, line in now] or "none")]
    then, now = msbuild_lines(old or ""), msbuild_lines(new or "")
    flags = ["{}: `{}` was removed (the banned-API analyzer, its list or warnings as errors)".format(path, line)
             for line in sorted(then - now) if MSBUILD_REMOVED.search(line)]
    flags += ["{}: `{}` was added (it can switch the banned-API analyzer off)".format(path, line)
              for line in sorted(now - then) if MSBUILD_ADDED.search(line)]
    return flags


def tracked(root, sha=None):
    """The paths of a commit, or of the working tree (tracked and untracked files git does not ignore)."""
    if sha:
        r = git(root, "ls-tree", "-r", "--name-only", "-z", sha)
    else:
        r = git(root, "ls-files", "-z", "--cached", "--others", "--exclude-standard")
    if r.returncode != 0:
        raise CannotRead("git ls-files / ls-tree: {}".format(r.stderr.strip()))
    return {p for p in r.stdout.split("\0") if p}


def floors_of(spec):
    """[(framework, floor)] of a project entry of test-floors.json."""
    if not isinstance(spec, dict):
        return []
    value = spec.get("minPassed")
    if isinstance(value, dict):
        return sorted(value.items())
    return [(f, value) for f in (spec.get("frameworks") or [])]


# The roots of baseline.json's files (its "root", and check_baseline.ANALYZER_PREFIX's files under dotnet/src/).
RUNTIME_ROOT = "Packages/Unity-NOPE/Runtime/Core/"
ANALYZER_ROOT = "dotnet/src/"
# The numbers of an entry that a move must keep or raise, and the one it must keep or lower.
MOVE_AT_LEAST = ("mutants", "killed", "lines", "linesCovered", "branches", "branchesCovered", "members")
MOVE_AT_MOST = ("unreferenced",)


def entry_path(file):
    """The repository path of a file of baseline.json."""
    return (ANALYZER_ROOT if is_analyzer(file) else RUNTIME_ROOT) + file


def baseline_moves(old, new, files):
    """(moved, flags): the base's entries that moved to an entry new at the head (#206), and what is wrong with the
    head's "movedFrom" claims. files(file) gives (in the base's tree, in the head's tree) for a file of baseline.json.
    Only an entry that is new at the head may claim: an entry the base has keeps its own key, and its movedFrom (left
    over from the PR that moved it) is not read. A claim keeps its region (it is part of the claimed key) and its
    side: runtime to runtime, or analyzers to analyzers, as check_baseline.BUILDS splits the entries; the region none
    is in both."""
    moved, flags, claims = set(), [], {}
    for key in sorted(set(new) - set(old)):
        entry = new[key]
        if "movedFrom" not in entry:
            continue
        source = entry["movedFrom"]
        if not isinstance(source, str) or not source:
            raise CannotRead("baseline.json: the movedFrom of {} ({}) is not a file name: {!r}".format(key[0], key[1], source))
        claims.setdefault((source, key[1]), []).append(key)
    for claimed, by in sorted(claims.items()):
        file, region = claimed
        who = ", ".join("{} ({})".format(*k) for k in by)
        problems = []
        if len(by) > 1:
            problems.append("{} entries claim it ({}); one old entry moves to one new entry".format(len(by), who))
        if claimed not in old:
            regions = sorted(r for f, r in old if f == file)
            problems.append("the base has no {} entry of {}{}".format(
                region, file, " (it has {}; a move keeps its region)".format(", ".join(regions)) if regions else ""))
        elif claimed in new:
            problems.append("the head still has that entry")
        for key in by:
            if is_analyzer(key[0]) != is_analyzer(file):
                problems.append("{} ({}) is {} and {} {}: a move stays on its side".format(
                    key[0], key[1], "an analyzer file" if is_analyzer(key[0]) else "a runtime file", file,
                    "is not" if is_analyzer(key[0]) else "is one of the analyzers"))
            if not files(key[0])[1]:
                problems.append("{}, the file of {} ({}), is not there at the head".format(entry_path(key[0]), *key))
        in_base, in_head = files(file)
        if not in_base:
            problems.append("{} is not a file of the base".format(entry_path(file)))
        if in_head:
            problems.append("{} is still there at the head".format(entry_path(file)))
        if not problems:
            before, after = old[claimed], new[by[0]]
            where = "baseline.json: {} ({})".format(*by[0])
            for field in MOVE_AT_LEAST + MOVE_AT_MOST:
                then = number_ends(before, field, "the base's baseline.json: {} ({})".format(*claimed))
                now = number_ends(after, field, where)
                lower = now[0] < then[0] or now[1] < then[1]
                if lower if field in MOVE_AT_LEAST else (now[0] > then[0] or now[1] > then[1]):
                    problems.append("its {} is {} {} the old entry's {}".format(
                        field, list(now) if now[0] != now[1] else now[0], "below" if field in MOVE_AT_LEAST else "above",
                        list(then) if then[0] != then[1] else then[0]))
            for label, num, den in METRICS:
                if lowest_ratio(after, num, den) < lowest_ratio(before, num, den):
                    problems.append("its {} is lower: {} against {}".format(label, text(after, num, den), text(before, num, den)))
        if problems:
            flags.append("baseline.json: {} claims to be the moved entry {} ({}), but {}".format(
                who, file, region, "; ".join(problems)))
        else:
            moved.add(claimed)
    return moved, flags


def baseline_loosened(before, after, where, files=None):
    """files: as baseline_moves; without it, no move is accepted (every removed entry is a loosening)."""
    flags = []
    old = read_entries(before, where)
    new = read_entries(after, BASELINE)
    moved, move_flags = baseline_moves(old, new, files) if files else (set(), [])
    flags += move_flags
    for key in sorted(set(old) - set(new) - moved):
        flags.append("baseline.json: the entry {} ({}) was removed".format(*key))
    for key in sorted(set(old) & set(new)):
        for label, num, den in METRICS:
            try:
                then, now = lowest_ratio(old[key], num, den), lowest_ratio(new[key], num, den)
                emptied = high(old[key][den]) > 0 and high(new[key][den]) == 0
            except (KeyError, TypeError, IndexError) as e:
                raise CannotRead("baseline.json: the entry {} ({}) has no valid {}: {!r}".format(key[0], key[1], label, e))
            if now < then:
                flags.append("baseline.json: the {} of {} ({}) was lowered from {} to {}".format(
                    label, key[0], key[1], text(old[key], num, den), text(new[key], num, den)))
            elif emptied:
                flags.append("baseline.json: the {} of {} ({}) has nothing to measure any more: {} before, {} now".format(
                    label, key[0], key[1], text(old[key], num, den), text(new[key], num, den)))
    return flags


def smoke_loosened(before, after):
    flags = []
    for flavor, names in sorted(before.items()):
        if not isinstance(names, list):
            continue
        now = after.get(flavor)
        if not isinstance(now, list):
            flags.append("unity-smoke-tests.json: the {} smoke set was removed".format(flavor))
            continue
        for name in sorted(set(names) - set(now)):
            flags.append("unity-smoke-tests.json: the {} smoke test {} was removed".format(flavor, name))
    return flags


def floors_loosened(before, after):
    flags = []
    old_max, new_max = before.get("maxAboveFloor"), after.get("maxAboveFloor")
    if old_max is not None and new_max is None:
        flags.append("test-floors.json: maxAboveFloor was removed")
    elif isinstance(old_max, int) and (not isinstance(new_max, int) or new_max > old_max):
        flags.append("test-floors.json: maxAboveFloor was raised from {} to {!r}".format(old_max, new_max))
    old_projects, new_projects = before.get("projects") or {}, after.get("projects") or {}
    for name, spec in sorted(old_projects.items()):
        if name not in new_projects:
            flags.append("test-floors.json: the project {} was removed".format(name))
            continue
        now = dict(floors_of(new_projects[name]))
        for framework, floor in floors_of(spec):
            if framework not in now:
                flags.append("test-floors.json: the floor of {} ({}) was removed".format(name, framework))
            elif not isinstance(now[framework], int) or isinstance(now[framework], bool):
                flags.append("test-floors.json: the floor of {} ({}) is not a number any more: {!r}".format(
                    name, framework, now[framework]))
            elif isinstance(floor, int) and now[framework] < floor:
                flags.append("test-floors.json: the floor of {} ({}) was lowered from {} to {}".format(
                    name, framework, floor, now[framework]))
    old_unity, new_unity = before.get("unity") or {}, after.get("unity") or {}
    for job, platforms in sorted(old_unity.items()):
        if not isinstance(platforms, dict):
            continue
        if job not in new_unity:
            flags.append("test-floors.json: the Unity job {} was removed".format(job))
            continue
        for platform, floor in sorted(platforms.items()):
            now = (new_unity.get(job) or {}).get(platform)
            if now is None:
                flags.append("test-floors.json: the floor of {} {} was removed".format(job, platform))
            elif not isinstance(now, int) or isinstance(now, bool):
                flags.append("test-floors.json: the floor of {} {} is not a number any more: {!r}".format(job, platform, now))
            elif isinstance(floor, int) and now < floor:
                flags.append("test-floors.json: the floor of {} {} was lowered from {} to {}".format(job, platform, floor, now))
    return flags


def release_key(tag, where):
    m = re.fullmatch(r"v(\d+)\.(\d+)\.(\d+)", tag) if isinstance(tag, str) else None
    if not m:
        raise CannotRead("{}: 'release' is not a release tag such as v1.6.0: {!r}".format(where, tag))
    return tuple(int(x) for x in m.groups())


def finite(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)


def pin(cfg, where):
    """(release key, commit) of a benchmark baseline: the release tag and the 40 lowercase hex digits of its commit."""
    key = release_key(cfg.get("release"), where)
    commit = cfg.get("commit")
    if not (isinstance(commit, str) and COMMIT.fullmatch(commit)):
        raise CannotRead("{}: 'commit' is not the 40 lowercase hex digits of the release's commit: {!r}".format(
            where, commit))
    return key, commit


def catalogue(cfg, where):
    """The scenarios of a benchmark baseline, in their order; every `ops` is a whole number above 0, every mark and
    `since` is one regression.py reads (zero_frameworks, since_key)."""
    cat = cfg.get("catalogue", {})
    if not isinstance(cat, dict) or not all(isinstance(e, dict) for e in cat.values()):
        raise CannotRead("{}: 'catalogue' is not an object of scenarios".format(where))
    for sid, e in cat.items():
        ops = e.get("ops")
        if not (isinstance(ops, int) and not isinstance(ops, bool) and ops > 0):
            raise CannotRead("{}: the ops of {} are not a whole number above 0: {!r}".format(where, sid, ops))
        zero_frameworks(e, sid, where)
        since_key(e, sid, where)
    return cat


def zero_frameworks(entry, sid, where):
    """The frameworks on which a scenario's zero-allocation mark holds (#182): true is every framework, false none, a
    list the frameworks it names. regression.py's is_mark: a list names some but not all of FRAMEWORKS, each once, in
    that order (all of them is written true). Anything else, a missing mark included, cannot be read."""
    mark = entry.get("zero_allocation")
    if mark is True:
        return set(FRAMEWORKS)
    if mark is False:
        return set()
    if (isinstance(mark, list) and 0 < len(mark) < len(FRAMEWORKS) and all(isinstance(f, str) for f in mark)
            and mark == [f for f in FRAMEWORKS if f in mark]):
        return set(mark)
    raise CannotRead("{}: the zero_allocation of {} is not true, false or a list of some of {} (each once, in that "
                     "order): {!r}".format(where, sid, ", ".join(FRAMEWORKS), mark))


def since_key(entry, sid, where):
    """The release whose API a scenario needs (`since`, #182), or None. Whether it is newer than `release` is not read
    here: a release move makes an open PR's `since` stale, and regression.py check-baseline refuses that when the job
    measures; refusing it here would fail the ratchet of every PR (the base is develop) until someone fixes it."""
    if "since" not in entry:
        return None
    m = re.fullmatch(r"v(\d+)\.(\d+)\.(\d+)", entry["since"]) if isinstance(entry["since"], str) else None
    if not m:
        raise CannotRead("{}: the since of {} is not a release tag such as v1.7.0: {!r}".format(where, sid, entry["since"]))
    return tuple(int(x) for x in m.groups())


def allowances(cfg, key, where):
    """{(scenario, framework): bytes per op} of allocation_ceilings or allocation_increases. An entry without
    `framework` holds for both. Entries that overlap (regression.py refuses them) count with the larger number."""
    entries = cfg.get(key, [])
    if not isinstance(entries, list):
        raise CannotRead("{}: '{}' is not a list".format(where, key))
    out = {}
    for e in entries:
        if not (isinstance(e, dict) and isinstance(e.get("scenario"), str) and finite(e.get("bytes_per_op"))
                and e.get("framework", FRAMEWORKS[0]) in FRAMEWORKS):
            raise CannotRead("{}: an entry of '{}' has no scenario, finite bytes_per_op or known framework: {!r}".format(
                where, key, e)[:300])
        for fw in ([e["framework"]] if "framework" in e else FRAMEWORKS):
            k = (e["scenario"], fw)
            out[k] = max(out.get(k, e["bytes_per_op"]), e["bytes_per_op"])
    return out


def increase_against(cfg):
    """{(scenario, framework): the `against` of each allocation increase that covers it}, after allowances() has read
    the entries. Compared as JSON text: any change to an entry's `against` counts."""
    out = {}
    for e in cfg.get("allocation_increases", []):
        for fw in ([e["framework"]] if "framework" in e else FRAMEWORKS):
            out.setdefault((e["scenario"], fw), set()).add(json.dumps(e.get("against")))
    return out


def declarations(cfg, where):
    """{(kind, scenario): entry} of `declared`, and the keys that appear more than once."""
    entries = cfg.get("declared", [])
    if not isinstance(entries, list):
        raise CannotRead("{}: 'declared' is not a list".format(where))
    out, repeated = {}, set()
    for e in entries:
        if not (isinstance(e, dict) and isinstance(e.get("kind"), str) and isinstance(e.get("scenario"), str)
                and isinstance(e.get("players", {}), dict) and isinstance(e.get("targets", []), list)):
            raise CannotRead("{}: an entry of 'declared' has no kind, scenario, players or targets: {!r}".format(
                where, e)[:300])
        key = (e["kind"], e["scenario"])
        if key in out:
            repeated.add(key)
        out[key] = e
    return out, repeated


def player_ratio(entry, name, where):
    p = entry.get("players", {}).get(name)
    if not (isinstance(p, dict) and finite(p.get("ratio"))):
        raise CannotRead("{}: players.{} of {} {} has no finite ratio".format(where, name, entry["kind"], entry["scenario"]))
    return p["ratio"]


def bound(entry, key, default, where):
    value = entry.get(key, default)
    if not finite(value):
        raise CannotRead("{}: '{}' of the worst case {} is not a finite number: {!r}".format(where, key, entry["scenario"],
                                                                                           value))
    return value


def regression_loosened(before, after):
    """What a change to the regression suite's baseline.json loosens (#97; its README, "baseline.json"). `before` is
    {} when the base has no such file, so a new file that arrives with records is judged like any other change."""
    old_where, new_where = "the base's " + REGRESSION, REGRESSION
    for where, cfg in ((old_where, before), (new_where, after)):
        if not isinstance(cfg, dict):
            raise CannotRead("{} is not a JSON object".format(where))
    old_cat, new_cat = catalogue(before, old_where), catalogue(after, new_where)
    name = REGRESSION_NAME
    flags = []

    # The pin: a valid release and commit on both sides (a new file too). Under the same release, another commit is
    # another baseline; across a release move, every increase and declaration is judged as new (they were approved
    # against the last release), while a ceiling may go (the release now holds the gain, or the move drops it).
    now_release, now_commit = pin(after, new_where)
    moved_up = moved = False
    if before:
        then_release, then_commit = pin(before, old_where)
        if now_release < then_release:
            flags.append("{}: release was moved down from {} to {}".format(name, before["release"], after["release"]))
        moved_up, moved = now_release > then_release, now_release != then_release
        if not moved and now_commit != then_commit:
            flags.append("{}: the pin of {} changed from {} to {}: the baseline is another commit".format(
                name, after["release"], then_commit, now_commit))
    again = " (the release moved to {}: an entry kept across the move is approved again)".format(
        after["release"]) if moved else ""

    for sid, e in old_cat.items():
        now = new_cat.get(sid)
        if now is None:
            flags.append("{}: the scenario {} was removed from the catalogue".format(name, sid))
            continue
        # Per framework (#182): a framework that leaves the mark's list clears the mark there; one that joins it, or
        # a list that becomes true, tightens.
        was, kept = zero_frameworks(e, sid, old_where), zero_frameworks(now, sid, new_where)
        if was and not kept and was == set(FRAMEWORKS):
            flags.append("{}: the zero-allocation mark of {} was cleared".format(name, sid))
        elif was - kept:
            flags.append("{}: the zero-allocation mark of {} was cleared on {}".format(
                name, sid, ", ".join(f for f in FRAMEWORKS if f in was - kept)))
        # `since` (#182) exempts the baseline role, which runs a release without the scenario's API. Kept longer (raised)
        # or put on a scenario the baseline ran, it exempts more; removed, the scenario counts for both roles again,
        # which is the job of the release move that reaches `since` (step 5) and a loosening before it.
        then_since, now_since = since_key(e, sid, old_where), since_key(now, sid, new_where)
        if then_since is None and now_since is not None:
            flags.append("{}: since {} was added to {}, which the baseline role ran: it no longer does".format(
                name, now["since"], sid))
        elif then_since is not None and now_since is None and now_release < then_since:
            flags.append("{}: the since of {} ({}) was removed while the release is {}, which lacks its API".format(
                name, sid, e["since"], after["release"]))
        elif then_since is not None and now_since is not None and now_since > then_since:
            flags.append("{}: the since of {} was raised from {} to {}: the baseline role skips it longer".format(
                name, sid, e["since"], now["since"]))
        if now.get("kind") != e.get("kind"):
            flags.append("{}: the kind of {} changed from {} to {}".format(name, sid, e.get("kind"), now.get("kind")))
        if now["ops"] != e["ops"]:
            flags.append("{}: the ops of {} changed from {} to {} (AllocAssert's window and every B/op figure depend "
                         "on them)".format(name, sid, e["ops"], now["ops"]))
    then_order = [sid for sid in old_cat if sid in new_cat]
    now_order = [sid for sid in new_cat if sid in old_cat]
    if now_order != then_order:
        k = next(i for i, (a, b) in enumerate(zip(then_order, now_order)) if a != b)
        flags.append("{}: the order of the catalogue changed: {} now comes where {} was (mixed mode runs the scenarios "
                     "in catalogue order, B-4)".format(name, now_order[k], then_order[k]))

    old_ceil, new_ceil = allowances(before, "allocation_ceilings", old_where), allowances(after, "allocation_ceilings",
                                                                                          new_where)
    for (sid, fw), value in sorted(old_ceil.items()):
        if (sid, fw) not in new_ceil:
            if not moved_up:
                flags.append("{}: the allocation ceiling of {} ({}, {:g} B/op) was removed".format(name, sid, fw, value))
        elif new_ceil[(sid, fw)] > value:
            flags.append("{}: the allocation ceiling of {} ({}) was raised from {:g} to {:g} B/op".format(
                name, sid, fw, value, new_ceil[(sid, fw)]))

    old_inc, new_inc = allowances(before, "allocation_increases", old_where), allowances(after, "allocation_increases",
                                                                                         new_where)
    if moved:
        old_inc = {}
    # An entry re-pointed to another release without a move (#183 review, N4: the fix-up of a stale entry that a pull
    # request merged after the move) is approved again, as the move itself would have it.
    old_at, new_at = increase_against(before), increase_against(after)
    for (sid, fw), value in sorted(new_inc.items()):
        if (sid, fw) not in old_inc:
            flags.append("{}: an allocation increase of {} ({}, {:g} B/op) was added{}".format(name, sid, fw, value,
                                                                                               again))
        elif value > old_inc[(sid, fw)]:
            flags.append("{}: the allocation increase of {} ({}) was raised from {:g} to {:g} B/op".format(
                name, sid, fw, old_inc[(sid, fw)], value))
        elif new_at[(sid, fw)] != old_at[(sid, fw)]:
            flags.append("{}: the allocation increase of {} ({}) was re-pointed from {} to {}: an entry approved "
                         "against one release is approved again for another".format(
                             name, sid, fw, ", ".join(sorted(old_at[(sid, fw)])), ", ".join(sorted(new_at[(sid, fw)]))))

    old_dec, _ = declarations(before, old_where)
    new_dec, repeated = declarations(after, new_where)
    if moved:
        old_dec = {}
    for kind, sid in sorted(repeated):
        flags.append("{}: there are two {} declarations for {}".format(name, kind, sid))
    for (kind, sid), e in sorted(new_dec.items()):
        then = old_dec.get((kind, sid))
        if then is None:
            flags.append("{}: a {} declaration for {} was added{}".format(name, kind, sid, again))
            continue
        if e.get("against") != then.get("against"):
            flags.append("{}: the {} declaration for {} was re-pointed from {} to {}: an entry approved against one "
                         "release is approved again for another".format(name, kind, sid, json.dumps(then.get("against")),
                                                                        json.dumps(e.get("against"))))
        if kind == "worst-case":
            for key, default in (("bound", None), ("player_bound", PLAYER_BOUND)):
                was, now = bound(then, key, default, old_where), bound(e, key, default, new_where)
                if now > was:
                    flags.append("{}: the {} of the worst case {} was raised from {:g} to {:g}".format(
                        name, key, sid, was, now))
            for target in sorted(set(then.get("targets", [])) - set(e.get("targets", []))):
                flags.append("{}: the target {} of the worst case {} was removed".format(name, target, sid))
        for player in sorted(then.get("players", {})):
            if player not in e.get("players", {}):
                flags.append("{}: players.{} of the {} {} was removed".format(name, player, kind, sid))
            elif player_ratio(e, player, new_where) > player_ratio(then, player, old_where):
                flags.append("{}: players.{}.ratio of the {} {} was raised from {:g} to {:g}".format(
                    name, player, kind, sid, player_ratio(then, player, old_where), player_ratio(e, player, new_where)))
    return flags


def player_floor(floor, config, where):
    """(low, high, p90, gate) of a configuration's entry in the players' noise floor; CannotRead for another shape."""
    e = floor[config]
    if not isinstance(e, dict):
        raise CannotRead("{}: the entry of {} is not an object".format(where, config))
    rng, p90, gate = e.get("mixed_range"), e.get("mixed_p90_deviation"), e.get("time_gate")
    if not (isinstance(rng, list) and len(rng) == 2 and all(finite(v) for v in rng) and rng[0] <= rng[1]):
        raise CannotRead("{}: the mixed_range of {} is not two finite numbers, the lower first: {!r}".format(
            where, config, rng))
    if not (finite(p90) and p90 >= 0):
        raise CannotRead("{}: the mixed_p90_deviation of {} is not a finite number, 0 or more: {!r}".format(
            where, config, p90))
    if not (isinstance(gate, list) and len(gate) == 2 and gate[0] in PLAYER_GATES):
        raise CannotRead("{}: the time_gate of {} is not [{}, why]: {!r}".format(where, config, " | ".join(PLAYER_GATES),
                                                                                  gate))
    return rng[0], rng[1], p90, gate[0]


def player_floor_loosened(before, after):
    """What a change to the players' noise floor loosens (#97 phase 2; the regression README, "The players' noise
    floor"): the floor decides whether a configuration's time gate blocks, so a gate moved down, a floor widened or an
    entry removed is a loosening. `before` is {} when the base has no such file."""
    old_where, new_where = "the base's " + PLAYER_FLOOR, PLAYER_FLOOR
    for where, floor in ((old_where, before), (new_where, after)):
        if not isinstance(floor, dict):
            raise CannotRead("{} is not a JSON object".format(where))
    for config in after:
        player_floor(after, config, new_where)
    flags = []
    for config in sorted(before):
        low, high, p90, gate = player_floor(before, config, old_where)
        if config not in after:
            flags.append("{}: the floor of {} was removed (its time gate was {})".format(PLAYER_FLOOR_NAME, config, gate))
            continue
        new_low, new_high, new_p90, new_gate = player_floor(after, config, new_where)
        if PLAYER_GATES[new_gate] < PLAYER_GATES[gate]:
            flags.append("{}: the time gate of {} went from {} to {}".format(PLAYER_FLOOR_NAME, config, gate, new_gate))
        if new_low < low or new_high > high:
            flags.append("{}: the floor of {} widened: {:g} to {:g}, was {:g} to {:g}".format(
                PLAYER_FLOOR_NAME, config, new_low, new_high, low, high))
        if new_p90 > p90:
            flags.append("{}: the 90% deviation of {} rose to {:g} from {:g}".format(PLAYER_FLOOR_NAME, config, new_p90, p90))
    return flags


def code_size_numbers(budget, where):
    """{what: number} of the code-size budget that the gate compares with (#83): its two percentages and every
    reference ("nope over base at minimal (sections)"); {} for None, the missing file a new budget is compared with.
    An empty object is not a budget (#222 review)."""
    if budget is None:
        return {}
    if not isinstance(budget, dict):
        raise CannotRead("{} is not a JSON object".format(where))
    out = {}
    for key in CODE_SIZE_PERCENTS:
        v = budget.get(key)
        if not (isinstance(v, int) and not isinstance(v, bool) and v >= 0):
            raise CannotRead("{}: {} is not a whole number, 0 or more: {!r}".format(where, key, v))
        out[key] = v
    deltas = budget.get("deltas")
    if not isinstance(deltas, dict):
        raise CannotRead("{}: `deltas` is not an object".format(where))
    for name, levels in deltas.items():
        for level, measures in (levels.items() if isinstance(levels, dict) else [(None, None)]):
            if not isinstance(measures, dict):
                raise CannotRead("{}: the references of {} are not {{level: {{measure: bytes}}}}".format(where, name))
            for measure, n in measures.items():
                if not (isinstance(n, int) and not isinstance(n, bool) and n > 0):
                    raise CannotRead("{}: the reference of {} at {} ({}) is not a whole number above 0: {!r}".format(
                        where, name, level, measure, n))
                out["{} at {} ({})".format(name, level, measure)] = n
    return out


# The build settings of `measured` that the size depends on (#222 review round 2): (key, name in the scope).
CODE_SIZE_SETTINGS = (("target", "the target"), ("format", "the binary format"),
                      ("il2cpp_compiler_configuration", "the IL2CPP compiler configuration"),
                      ("il2cpp_code_generation", "the IL2CPP code generation"))


def code_size_scope(budget, where):
    """What the code-size budget's references measure (#222 review), as a set of names: each configuration of
    `measured`, each define and row of each, each Unity package the projects resolved, each level of `deltas`, and
    the target, binary format and IL2CPP settings with their values ("the target StandaloneLinux64"). A name the base
    has and the change drops narrows or changes the measurement: fewer rows or defines make the deltas shrink, and the
    stale rule then asks for lower references, which need no label; another target or IL2CPP setting measures other
    code. Versions are not part of it: a new Unity, UniTask or toolchain re-measures, and the references it records are
    judged as numbers. A setting the budget does not record adds no name. Empty for None, the missing file."""
    if budget is None:
        return set()
    m = budget.get("measured")
    if not isinstance(m, dict):
        raise CannotRead("{}: `measured` is not an object".format(where))
    out = set()

    def names(field, value):
        if not (isinstance(value, list) and all(isinstance(x, str) for x in value)):
            raise CannotRead("{}: `measured.{}` is not {{configuration: [names]}}".format(where, field))
        return value

    for field, what in (("defines", "define"), ("rows", "row")):
        value = m.get(field, {}) if field == "rows" else m.get(field)
        if not isinstance(value, dict):
            raise CannotRead("{}: `measured.{}` is not an object".format(where, field))
        for config, items in value.items():
            out.add("the configuration {}".format(config))
            out.update("the {} {} of {}".format(what, x, config) for x in names(field, items))
    packages = m.get("unity_packages")
    if not isinstance(packages, dict):
        raise CannotRead("{}: `measured.unity_packages` is not an object".format(where))
    out.update("the Unity package {}".format(k) for k in packages)
    for key, what in CODE_SIZE_SETTINGS:
        if key in m:
            if not (isinstance(m[key], str) and m[key]):
                raise CannotRead("{}: `measured.{}` is not a name: {!r}".format(where, key, m[key]))
            out.add("{} {}".format(what, m[key]))
    deltas = budget.get("deltas")
    if isinstance(deltas, dict):
        out.update("the level {}".format(level) for levels in deltas.values() if isinstance(levels, dict)
                   for level in levels)
    return out


def code_size_loosened(before, after):
    """What a change to the code-size budget loosens (#83): a number that rose, or one removed; and what narrows or
    changes its measurement (code_size_scope, #222 review). `before` is None when the base has no such file."""
    old = code_size_numbers(before, "the base's " + CODE_SIZE)
    new = code_size_numbers(after, CODE_SIZE)
    flags = []
    for key, value in old.items():
        if key not in new:
            flags.append("{}: {} was removed (it was {:,})".format(CODE_SIZE_NAME, key, value))
        elif new[key] > value:
            flags.append("{}: {} rose to {:,} from {:,}".format(CODE_SIZE_NAME, key, new[key], value))
    kept = code_size_scope(after, CODE_SIZE)
    for name in sorted(code_size_scope(before, "the base's " + CODE_SIZE) - kept):
        flags.append("{}: the measurement changed: it no longer covers {}".format(CODE_SIZE_NAME, name))
    return flags


def loosened(root, sha):
    """What the working tree loosens compared with the commit sha, one line each."""
    flags = []

    def pair(path):
        return at_base(root, sha, path), in_tree(root, path)

    old, new = pair(BASELINE)
    if old is not None and new is None:
        flags.append("{} was deleted".format(BASELINE))
    elif old is not None:
        base_files = tracked(root, sha)

        def files(file):
            path = entry_path(file)
            # lexists: a symbolic link left at the old path, even a broken one, is still there.
            return path in base_files, os.path.lexists(os.path.join(root, path))

        try:
            flags += baseline_loosened(parse_json(old, "the base's " + BASELINE), parse_json(new, BASELINE),
                                       "the base's " + BASELINE, files)
        except (ValueError, KeyError, TypeError, IndexError) as e:
            raise CannotRead("{}: {!r}".format(BASELINE, e))

    for path in LISTS:
        old, new = pair(path)
        if new is None:
            continue
        added = sorted(set(list_keys(new)) - set(list_keys(old or "")))
        if old is None and added:
            flags.append("{} is new, with {} line(s)".format(path, len(added)))
            continue
        for key in added:
            flags.append("{}: {} was added".format(os.path.basename(path), key))

    old, new = pair(SMOKE)
    if old is not None and new is None:
        flags.append("{} was deleted".format(SMOKE))
    elif old is not None:
        try:
            flags += smoke_loosened(parse_json(old, "the base's " + SMOKE), parse_json(new, SMOKE))
        except (AttributeError, TypeError) as e:
            raise CannotRead("{} does not have the shape of the smoke list: {!r}".format(SMOKE, e))

    old, new = pair(FLOORS)
    if old is not None and new is None:
        flags.append("{} was deleted".format(FLOORS))
    elif old is not None:
        try:
            flags += floors_loosened(parse_json(old, "the base's " + FLOORS), parse_json(new, FLOORS))
        except (AttributeError, TypeError) as e:
            raise CannotRead("{} does not have the shape of the floors: {!r}".format(FLOORS, e))

    old, new = pair(BANNED)
    if old is not None:
        for key in sorted(banned_keys(old) - banned_keys(new or "")):
            flags.append("BannedSymbols.txt: {} is no longer banned".format(key))

    old, new = pair(REGRESSION)
    if old is not None and new is None:
        flags.append("{} was deleted".format(REGRESSION))
    elif new is not None:
        try:
            flags += regression_loosened(parse_json(old, "the base's " + REGRESSION, strict=True) if old is not None
                                         else {}, parse_json(new, REGRESSION, strict=True))
        except (AttributeError, TypeError, ValueError) as e:
            raise CannotRead("{} does not have the shape of the benchmark baseline: {!r}".format(REGRESSION, e))

    old, new = pair(PLAYER_FLOOR)
    if old is not None and new is None:
        flags.append("{} was deleted".format(PLAYER_FLOOR))
    elif new is not None:
        try:
            flags += player_floor_loosened(parse_json(old, "the base's " + PLAYER_FLOOR, strict=True) if old is not None
                                           else {}, parse_json(new, PLAYER_FLOOR, strict=True))
        except (AttributeError, TypeError, ValueError) as e:
            raise CannotRead("{} does not have the shape of the players' noise floor: {!r}".format(PLAYER_FLOOR, e))

    old, new = pair(CODE_SIZE)
    if old is not None and new is None:
        flags.append("{} was deleted".format(CODE_SIZE))
    elif new is not None:
        try:
            flags += code_size_loosened(parse_json(old, "the base's " + CODE_SIZE, strict=True) if old is not None
                                        else None, parse_json(new, CODE_SIZE, strict=True))
        except (AttributeError, TypeError, ValueError) as e:
            raise CannotRead("{} does not have the shape of the code-size budget: {!r}".format(CODE_SIZE, e))

    for path in sorted(p for p in tracked(root, sha) | tracked(root) if is_config(p) or is_msbuild(p)):
        flags += analyzer_loosened(path, *pair(path))
    return flags


# --- The open PRs on a commit, and a fresh merge -----------------------------------------------------------------

def json_values(text_, what="the pull request list"):
    """Every JSON value of text_, one after the other (gh api --paginate writes one array per page).

    Fails closed on a text with no value at all (#237): the API prints [] when no PR is open, so an empty file means
    the listing printed nothing, and reading it as "no open PR" would skip the required check."""
    if not text_.strip():
        if what == "the pull request list":
            raise CannotRead("the pull request list is empty: the API printed nothing, not even [] (no open PR)")
        raise CannotRead("{} is empty".format(what))
    decoder, k, values = json.JSONDecoder(), 0, []
    while True:
        while k < len(text_) and text_[k].isspace():
            k += 1
        if k >= len(text_):
            return values
        try:
            value, k = decoder.raw_decode(text_, k)
        except ValueError as e:
            raise CannotRead("{} is not JSON: {}".format(what, e))
        values.append(value)


def is_pr_number(value):
    """A whole number that is not a JSON true or false (bool is an int in Python, #237)."""
    return isinstance(value, int) and not isinstance(value, bool)


def open_prs(pulls_text, head_sha):
    """[{number, labels}] of the open PRs into develop whose head is head_sha, a later copy of a PR winning.

    Fails closed on an entry that is not a pull request as the API lists it (#237, #161): missing or invalid number,
    state, labels, head.sha, or base.ref. And on a text without a list (the review of #240): the listing prints a
    list, [] when no PR is open, so a listing that printed nothing plus the event's PR, which the workflow appends,
    is not the list of open PRs."""
    if not isinstance(head_sha, str) or not head_sha:
        raise CannotRead("head_sha is empty")
    latest = {}
    values = json_values(pulls_text)
    for value in values:
        for pr in value if isinstance(value, list) else [value]:
            if not isinstance(pr, dict) or not is_pr_number(pr.get("number")):
                raise CannotRead("the pull request list has an entry without a number: {!r}".format(pr)[:300])
            number = pr["number"]
            if not isinstance(pr.get("state"), str) or not pr["state"]:
                raise CannotRead("PR #{} has no valid state: {!r}".format(number, pr.get("state"))[:300])
            head = pr.get("head")
            if not isinstance(head, dict) or not isinstance(head.get("sha"), str) or not head["sha"]:
                raise CannotRead("PR #{} has no valid head.sha: {!r}".format(number, head)[:300])
            base = pr.get("base")
            if not isinstance(base, dict) or not isinstance(base.get("ref"), str) or not base["ref"]:
                raise CannotRead("PR #{} has no valid base.ref: {!r}".format(number, base)[:300])
            labels = pr.get("labels", [])
            if not isinstance(labels, list) or not all(
                    isinstance(lab, dict) and isinstance(lab.get("name"), str) for lab in labels):
                raise CannotRead("the labels of #{} cannot be read: {!r}".format(number, labels)[:300])
            latest[number] = pr
    if not any(isinstance(value, list) for value in values):
        raise CannotRead("the pull request list has no list of the open pull requests, only {} pull request(s) "
                         "fetched on their own: the listing prints a list ([] when none is open), so its answer is "
                         "missing".format(len(values)))
    return [{"number": number, "labels": sorted(lab["name"] for lab in pr.get("labels", []))}
            for number, pr in sorted(latest.items())
            if pr["state"] == "open" and pr["head"]["sha"] == head_sha and pr["base"]["ref"] == BASE_BRANCH]


def read_prs(text_):
    prs = parse_json(text_ or "", "--prs")
    if not isinstance(prs, list) or not prs or not all(
            isinstance(pr, dict) and is_pr_number(pr.get("number")) and isinstance(pr.get("labels"), list)
            and all(isinstance(lab, str) for lab in pr["labels"]) for pr in prs):
        raise CannotRead("--prs is not a non-empty list that --list-prs writes: {!r}".format(text_)[:300])
    return prs


def merge_into_base(root, head_sha):
    """Merges head_sha into the tip of develop as origin has it now; returns that tip. Changes the working tree."""
    fetched = git(root, "fetch", "-q", "--no-tags", "origin",
                  "+refs/heads/{0}:refs/remotes/origin/{0}".format(BASE_BRANCH))
    if fetched.returncode != 0:
        raise CannotRead("git fetch origin {}: {}".format(BASE_BRANCH, fetched.stderr.strip()))
    tip = resolve(root, "refs/remotes/origin/" + BASE_BRANCH)
    if git(root, "cat-file", "-e", head_sha + "^{commit}").returncode != 0:
        git(root, "fetch", "-q", "--no-tags", "origin", head_sha)  # a re-run whose merge commit is gone, say
    head = resolve(root, head_sha)
    for args in (["checkout", "-q", "--detach", tip], IDENTITY + ["merge", "-q", "--no-ff", "--no-edit", head]):
        done = git(root, *args)
        if done.returncode != 0:
            git(root, "merge", "--abort")
            raise CannotRead("{} does not merge cleanly into {} {} ({}); merge {} into the branch".format(
                head_sha[:12], BASE_BRANCH, tip[:12], (done.stdout + done.stderr).strip().splitlines()[-1:],
                BASE_BRANCH))
    return tip


# --- Who allowed it ----------------------------------------------------------------------------------------------

REVIEW_APPROVAL_STATES = ("APPROVED", "COMMENTED")
WRITER_PERMISSIONS = ("write", "maintain", "admin")


def gh_api(endpoint, paginate=False):
    """Calls `gh api [--paginate] <endpoint>` and returns stdout; raises CannotRead on failure."""
    cmd = ["gh", "api"] + (["--paginate"] if paginate else []) + [endpoint]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        raise CannotRead("gh api{} {} failed: {}".format(" --paginate" if paginate else "", endpoint,
                                                         (r.stderr or r.stdout).strip()))
    return r.stdout


def approval_line_for(head_sha, label=LABEL):
    return "Approve {} for {}".format(label, head_sha)


def review_body_approves(body, head_sha, label=LABEL):
    """Whether the first line of a review body is the exact case-sensitive approval line
    `Approve <label> for <40-hex head_sha>` after splitting on LF only, stripping one trailing CR,
    rejecting 4+ leading spaces (Markdown indented code block), and trimming spaces (#161)."""
    if not isinstance(body, str) or not body:
        return False
    if not isinstance(head_sha, str) or not COMMIT.fullmatch(head_sha):
        return False
    first = body.split("\n", 1)[0]
    if first.endswith("\r"):
        first = first[:-1]
    if first.startswith("    "):
        return False
    return first.strip(" ") == approval_line_for(head_sha, label)


def user_permission(repo, login):
    """Repository permission string ('admin', 'maintain', 'write', 'read', 'none') for `login`.

    An unknown login (HTTP 404) counts as 'none' (unauthorized); any other API error fails closed (CannotRead)."""
    quoted = urllib.parse.quote(login, safe="")
    endpoint = "repos/{}/collaborators/{}/permission".format(repo, quoted)
    try:
        raw = gh_api(endpoint)
    except CannotRead as e:
        msg = str(e)
        if "HTTP 404" in msg or ("404" in msg and "Not Found" in msg):
            return "none"
        raise
    data = parse_json(raw, "collaborator permission for {}".format(login))
    if not isinstance(data, dict) or not isinstance(data.get("permission"), str):
        raise CannotRead("collaborator permission response for {} has no 'permission' string: {!r}".format(
            login, data)[:300])
    return data["permission"]


def check_review_approval(reviews_text, pr_number, head_sha, permission_of, label=LABEL):
    """Decides whether PR #pr_number has a commit-bound approval review for `head_sha` (#161).

    Approval holds only when a non-dismissed review (state APPROVED or COMMENTED) has `commit_id == head_sha`,
    its first line is `Approve <label> for <40-hex head_sha>`,
    and its author has write, maintain, or admin permission on the repository.

    Returns (approved: bool, detail: str). Raises CannotRead on unreadable JSON or permission lookup errors.
    """
    if not isinstance(head_sha, str) or not COMMIT.fullmatch(head_sha):
        raise CannotRead("PR #{} head_sha is not a 40-hex commit SHA: {!r}".format(pr_number, head_sha))
    pages = json_values(reviews_text, what="PR #{} reviews response".format(pr_number))
    reviews = []
    for page in pages:
        if not isinstance(page, list):
            raise CannotRead("PR #{} reviews page is not a JSON list".format(pr_number))
        for review in page:
            if not isinstance(review, dict) or not isinstance(review.get("state"), str):
                raise CannotRead("PR #{} reviews response contains an invalid entry: {!r}".format(pr_number, review)[:300])
            reviews.append(review)

    permissions = {}
    stale_commits = []
    dismissed_on_head = 0
    changes_requested_on_head = 0
    unauthorized = []

    for review in reviews:
        state = review["state"]
        commit_id = review.get("commit_id")
        body = review.get("body")
        body_ok = review_body_approves(body, head_sha, label)
        if state == "DISMISSED":
            if commit_id == head_sha and body_ok:
                dismissed_on_head += 1
            continue
        if state == "CHANGES_REQUESTED":
            if commit_id == head_sha and body_ok:
                changes_requested_on_head += 1
            continue
        if state not in REVIEW_APPROVAL_STATES:
            continue
        if commit_id != head_sha:
            if isinstance(commit_id, str) and COMMIT.fullmatch(commit_id) and (
                    body_ok or review_body_approves(body, commit_id, label)):
                stale_commits.append(commit_id[:12])
            continue
        if not body_ok:
            continue
        user = review.get("user")
        login = user.get("login") if isinstance(user, dict) else None
        if not isinstance(login, str) or not login:
            unauthorized.append(("ghost", "none"))
            continue
        if login not in permissions:
            permissions[login] = permission_of(login)
        perm = permissions[login]
        if perm in WRITER_PERMISSIONS:
            return True, "review {} by @{} ({}) on commit {}".format(review.get("id", "?"), login, perm, head_sha[:12])
        unauthorized.append((login, perm))

    reasons = []
    if unauthorized:
        who = ", ".join("@{} ({})".format(u, p) for u, p in unauthorized)
        reasons.append("review(s) on head {} by user(s) without write/maintain/admin access: {}".format(head_sha[:12], who))
    if dismissed_on_head:
        reasons.append("{} matching review(s) on head {} were dismissed".format(dismissed_on_head, head_sha[:12]))
    if changes_requested_on_head:
        reasons.append("{} review(s) on head {} requested changes".format(changes_requested_on_head, head_sha[:12]))
    if stale_commits:
        reasons.append("only earlier commit(s) {} had an approval review (head is now {})".format(
            ", ".join(sorted(set(stale_commits))), head_sha[:12]))
    suffix = " ({})".format("; ".join(reasons)) if reasons else ""
    line_to_paste = approval_line_for(head_sha, label)
    return False, (
        "PR #{} has no non-dismissed review by a maintainer (write/maintain/admin) on head {} whose first line is "
        "`{}`{}; review Ratchet's summary for head {} and submit a COMMENT or APPROVE review with `{}` as its "
        "first line"
    ).format(pr_number, head_sha[:12], line_to_paste, suffix, head_sha[:12], line_to_paste)


def review_approval(repo, pr_number, head_sha, label=LABEL):
    """Fetches PR #pr_number's paginated reviews and checks commit-bound approval for `head_sha` (#161)."""
    reviews_text = gh_api("repos/{}/pulls/{}/reviews?per_page=100".format(repo, pr_number), paginate=True)
    return check_review_approval(reviews_text, pr_number, head_sha,
                                 lambda login: user_permission(repo, login), label=label)


def labelled_pr(repo, sha, label=LABEL):
    """(number, labelled, head_sha) of the merged PR whose merge commit is sha, or None. Raises CannotRead."""
    raw = gh_api("repos/{}/commits/{}/pulls?per_page=100".format(repo, sha), paginate=True)
    for page in json_values(raw, what="merged pull requests for {}".format(sha[:12])):
        if not isinstance(page, list):
            raise CannotRead("commits/{}/pulls response is not a JSON list".format(sha[:12]))
        for pr in page:
            if not isinstance(pr, dict) or not is_pr_number(pr.get("number")):
                raise CannotRead("commits/{}/pulls contains an invalid entry: {!r}".format(sha[:12], pr)[:300])
            if pr.get("merged_at") and pr.get("merge_commit_sha") == sha:
                labels = pr.get("labels")
                if not isinstance(labels, list) or not all(
                        isinstance(lab, dict) and isinstance(lab.get("name"), str) for lab in labels):
                    raise CannotRead("PR #{} labels cannot be read".format(pr["number"]))
                head = pr.get("head")
                head_sha = head.get("sha") if isinstance(head, dict) else None
                if not isinstance(head_sha, str) or not head_sha:
                    raise CannotRead("merged PR #{} has no valid head.sha".format(pr["number"]))
                return pr["number"], label in [lab["name"] for lab in labels], head_sha
    return None


def list_prs(args):
    try:
        with open(args.pulls, encoding="utf-8") as fh:
            prs = open_prs(fh.read(), args.list_prs)
    except (OSError, CannotRead) as e:
        print("::error title=Ratchet::cannot list the open pull requests: {}".format(e))
        return 2
    for pr in prs:
        print("PR #{} into {}, labels {}".format(pr["number"], BASE_BRANCH, pr["labels"]))
    print("{} open PR(s) into {} with head {}".format(len(prs), BASE_BRANCH, args.list_prs[:12]))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("prs={}\ncount={}\n".format(json.dumps(prs, separators=(",", ":")), len(prs)))
    return 0


def main(argv=None, lookup=labelled_pr, approval=review_approval):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    mode = p.add_mutually_exclusive_group(required=True)
    mode.add_argument("--base-ref")
    mode.add_argument("--judge-head", metavar="HEAD_SHA")
    mode.add_argument("--list-prs", metavar="HEAD_SHA")
    p.add_argument("--prs", metavar="JSON")
    p.add_argument("--pulls", metavar="FILE")
    p.add_argument("--github-output", metavar="FILE")
    p.add_argument("--root", default=".")
    p.add_argument("--allow-loosening", metavar="WHY")
    p.add_argument("--allow-if-merged-pr-labelled", metavar="SHA")
    p.add_argument("--repo", default=os.environ.get("GITHUB_REPOSITORY", "kwan3854/Unity-NOPE"))
    p.add_argument("--summary")
    args = p.parse_args(argv)
    if args.list_prs is not None:
        if not args.pulls:
            p.error("--list-prs needs --pulls")
        return list_prs(args)
    root = os.path.abspath(args.root)
    out = ["## Ratchet", ""]
    prs = []
    unlabelled = []
    try:
        if args.judge_head is not None:
            prs = read_prs(args.prs)
            sha = merge_into_base(root, args.judge_head)
            compared = "{} merged into {}".format(args.judge_head[:12], BASE_BRANCH)
            unlabelled = [pr["number"] for pr in prs if LABEL not in pr["labels"]]
            names = ", ".join("#{}".format(pr["number"]) for pr in prs)
        else:
            sha = resolve(root, args.base_ref)
            compared = args.base_ref
        flags = loosened(root, sha)
    except CannotRead as e:
        print("::error title=Ratchet::cannot compare the gate files with the base: {}".format(e))
        write(args.summary, out + ["The ratchet failed closed: {}".format(e)])
        return 2
    if args.judge_head is not None:
        out.append("Merged {} into {} ({}) and compared the merge with that tip; open PRs on the head: {}.".format(
            args.judge_head[:12], BASE_BRANCH, sha[:12], names))
    else:
        out.append("Compared the working tree with {} ({}).".format(args.base_ref, sha[:12]))
    if not flags:
        print("ratchet: nothing loosened (compared with {} {})".format(compared, sha[:12]))
        write(args.summary, out + ["", "No gate is loosened."])
        return 0
    allowed = args.allow_loosening
    unapproved_reasons = []
    if args.judge_head is not None:
        for number in unlabelled:
            print("::error title=Ratchet::the pull request #{} does not carry the label {}".format(number, LABEL))
        if not unlabelled:
            details = []
            try:
                for pr in prs:
                    ok, detail = approval(args.repo, pr["number"], args.judge_head, LABEL)
                    if ok:
                        details.append("#{} ({})".format(pr["number"], detail))
                    else:
                        unapproved_reasons.append(detail)
                        print("::error title=Ratchet::{}".format(detail))
            except CannotRead as e:
                print("::error title=Ratchet::cannot verify {} approval for head {}: {}".format(
                    LABEL, args.judge_head[:12], e))
                write(args.summary, out + ["", "The ratchet failed closed while checking {} approval: {}".format(LABEL, e)])
                return 2
            if not unapproved_reasons:
                allowed = "{} carr{} the label {} and commit-bound review for head {} ({})".format(
                    names, "ies" if len(prs) == 1 else "y", LABEL, args.judge_head[:12], "; ".join(details))
    elif not allowed and args.allow_if_merged_pr_labelled:
        try:
            found = lookup(args.repo, args.allow_if_merged_pr_labelled)
        except (CannotRead, RuntimeError, ValueError) as e:
            print("::error title=Ratchet::cannot find the pull request of {}: {}".format(args.allow_if_merged_pr_labelled, e))
            write(args.summary, out + ["", "The ratchet failed closed while looking up {}: {}".format(
                args.allow_if_merged_pr_labelled[:12], e)])
            return 2
        if found and found[1]:
            if len(found) < 3 or not isinstance(found[2], str) or not found[2]:
                msg = "merged pull request #{} has no head SHA to verify commit-bound review".format(found[0])
                print("::error title=Ratchet::{}".format(msg))
                write(args.summary, out + ["", "The ratchet failed closed: {}".format(msg)])
                return 2
            pr_number, _, pr_head = found[0], found[1], found[2]
            try:
                ok, detail = approval(args.repo, pr_number, pr_head, LABEL)
            except CannotRead as e:
                print("::error title=Ratchet::cannot verify {} review on merged PR #{}: {}".format(LABEL, pr_number, e))
                write(args.summary, out + ["", "The ratchet failed closed while checking {} review on #{}: {}".format(
                    LABEL, pr_number, e)])
                return 2
            if ok:
                allowed = "the merged pull request #{} carries the label {} and {}".format(pr_number, LABEL, detail)
            else:
                unapproved_reasons.append(detail)
                print("::error title=Ratchet::{}".format(detail))
        elif found:
            print("::error title=Ratchet::the merged pull request #{} does not carry the label {}".format(found[0], LABEL))
        else:
            print("::error title=Ratchet::no merged pull request has {} as its merge commit, so nothing allowed the "
                  "loosening".format(args.allow_if_merged_pr_labelled))
    kind = "warning" if allowed else "error"
    for line in flags:
        print("::{} title=Ratchet ({})::{}".format(kind, "allowed" if allowed else "loosened", line))
    if allowed:
        verdict = "{} change(s) loosen a gate, allowed: {}.".format(len(flags), allowed)
    elif unapproved_reasons and args.judge_head is not None:
        line_to_paste = approval_line_for(args.judge_head, LABEL)
        verdict = ("{} change(s) loosen a gate, and head {} has no commit-bound approval review ({}). "
                   "Read the list below, submit a COMMENT or APPROVE review with `{}` as its first line on head {}, "
                   "and keep {} on the PR (CONTRIBUTING.md).".format(
                       len(flags), args.judge_head[:12], "; ".join(unapproved_reasons), line_to_paste,
                       args.judge_head[:12], LABEL))
    elif unapproved_reasons and args.allow_if_merged_pr_labelled:
        verdict = ("{} change(s) loosen a gate, and the merged pull request has no commit-bound approval review ({}). "
                   "Submit a review with the exact approval line as its first line on the merged PR and re-run this "
                   "job, or revert the change (CONTRIBUTING.md).".format(len(flags), "; ".join(unapproved_reasons)))
    elif args.allow_if_merged_pr_labelled:
        verdict = ("{} change(s) loosen a gate, and no merged pull request with the label {} and a commit-bound review "
                   "brought them (CONTRIBUTING.md). Approval added to a merged pull request does not run this check "
                   "again: add it, then re-run this job, or revert the change.".format(len(flags), LABEL))
    else:
        exact_hint = ("`{}`".format(approval_line_for(args.judge_head, LABEL))
                      if args.judge_head is not None else "`Approve {} for <40-hex head sha>`".format(LABEL))
        verdict = ("{} change(s) loosen a gate. Each needs a maintainer's approval: read Ratchet's summary on the head "
                   "commit, submit a COMMENT or APPROVE review with {} as its first line, and add the label {} on the "
                   "pull request (CONTRIBUTING.md); either event runs this check again.".format(
                       len(flags), exact_hint, LABEL))
    print("ratchet: " + verdict)
    write(args.summary, out + ["", verdict, ""] + ["- " + line for line in flags])
    return 0 if allowed else 1


def write(path, lines):
    if path:
        with open(path, "a", encoding="utf-8") as fh:
            fh.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    sys.exit(main())
