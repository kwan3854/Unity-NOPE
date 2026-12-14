#!/usr/bin/env python3
"""Release tooling for com.kwanjoong.nope (OpenUPM, git tracking mode).

Single source of truth: Packages/Unity-NOPE/package.json "version". A release is the tag
v<version> on main; OpenUPM builds and publishes every new semver tag permanently.

Subcommands (all read-only unless --write is given):
  package-check   Package-content gate: .meta files, no orphans, no build artifacts,
                  package.json validity, no dependencies (#83), `npm pack --dry-run` file list.
  pr-check        CHANGELOG / version rules for a PR (feature PR into develop, or release PR into main).
  prepare         Validate a new version and check that the player benchmarks allow a release, then (with
                  --write) bump package.json and move [Unreleased] to [<version>] - <date> in the CHANGELOG.
  notes           Print the CHANGELOG section of a version (GitHub Release notes).
  publish-plan    Decide what a push to main must do (tag + release, or nothing).
  version         Print the package.json version.
  gate-prs        Package gate: the open PRs into develop/main whose head is a given commit (from the API).
  gate            Package gate: run one check for that commit and for each of those PRs, merged afresh.
  cfe-check       Whether the head-to-head suite's CSharpFunctionalExtensions pin is NuGet's newest stable version
                  (headtohead.py cfe-latest): current, not current or unknown. Warns, never fails (#213).

Standard library only (Python 3.8+), so it runs on any GitHub runner and locally.
"""
import argparse
import collections
import datetime
import json
import os
import re
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_analyzer_binary  # noqa: E402
import cs_source  # noqa: E402

PACKAGE_NAME = "com.kwanjoong.nope"
PACKAGE_DIR = "Packages/Unity-NOPE"
RUNTIME_DIR = PACKAGE_DIR + "/Runtime/"
PACKAGE_JSON = PACKAGE_DIR + "/package.json"
CHANGELOG = PACKAGE_DIR + "/CHANGELOG.md"
REPO_URL = "https://github.com/kwan3854/Unity-NOPE"
# The player benchmarks (#97): `players.py release-check --against REF` says whether they allow a release whose head is
# REF (CONTRIBUTING.md, release step 0). The Release rules check of a release PR into main runs it, and so does prepare.
PLAYERS_TOOL = "dotnet/benchmarks/Regression/tools/players.py"
# The head-to-head suite's tool: `cfe-latest` compares its CFE pin with NuGet (#213, cfe-check below).
CFE_TOOL = "dotnet/benchmarks/HeadToHead/tools/headtohead.py"
RELEASE_BRANCH_RE = re.compile(r"^release/v")

# SemVer 2.0.0 (https://semver.org), no build metadata (OpenUPM / UPM do not use it).
# [0-9], not \d: \d also matches other Unicode digits, so v1.1\u0662.0 would read as 1.12.0.
SEMVER_RE = re.compile(
    r"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)"
    r"(?:-((?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*))*))?$"
)
# Pre-releases of this package must look like X.Y.Z-preview.N.
PRERELEASE_RE = re.compile(r"^preview\.(0|[1-9][0-9]*)$")
GUID_RE = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)

# Paths inside the package that must never be committed / shipped.
FORBIDDEN_PATTERNS = [
    (r"(^|/)(bin|obj|Library|Temp|Logs|node_modules|TestResults|BenchmarkDotNet\.Artifacts)/", "build/tool output folder"),
    (r"\.(csproj|sln|slnx|user|suo|pdb|mdb|nupkg|tgz|log)$", "build/IDE artifact"),
    (r"(^|/)\.DS_Store$", "OS junk"),
    (r"(^|/)(packages\.lock\.json|global\.json|Directory\.(Build|Packages)\.props)$", ".NET build file"),
    # #83: NOPE runs in stripped Mono and IL2CPP players without one, and must keep doing so.
    (r"(^|/)link\.xml$", "linker file: NOPE needs none in a stripped player (#83)"),
    # #83: a response file next to a game's sources adds defines, references and compiler options to their assembly,
    # out of sight of the asmdef checks below. A package has no use for one.
    (r"(^|/)(csc|mcs)\.rsp$", "compiler response file: it would give the package's assemblies options, defines or "
                              "references that no asmdef shows (#83)"),
]
# Case-insensitive: Windows and macOS file systems are, so Runtime/Bin/ is as much an artifact as bin/.
FORBIDDEN_PATTERNS = [(re.compile(pattern, re.I), why) for pattern, why in FORBIDDEN_PATTERNS]

# Keep a Changelog headings and the minimum bump each one implies (for versions >= 1.0.0).
SECTION_BUMP = {
    "breaking": "major",
    "removed": "major",
    "added": "minor",
    "changed": "minor",
    "deprecated": "minor",
    "performance": "minor",
    "fixed": "patch",
    "security": "patch",
}
BUMP_ORDER = {"patch": 0, "minor": 1, "major": 2}


class GateError(Exception):
    pass


# ---------------------------------------------------------------------------- helpers

def run(cmd, cwd=None, check=True):
    res = subprocess.run(cmd, cwd=cwd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
    if check and res.returncode != 0:
        raise GateError("command failed: {}\n{}{}".format(" ".join(cmd), res.stdout, res.stderr))
    return res


def git(*args, check=True):
    return run(["git"] + list(args), check=check).stdout


def gh_annotation(level, title, message):
    """Emit a GitHub Actions annotation (also readable in a local terminal)."""
    msg = message.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
    print("::{} title={}::{}".format(level, title, msg))


def parse_semver(v):
    m = SEMVER_RE.match(v or "")
    if not m:
        raise GateError("'{}' is not a valid semantic version (X.Y.Z or X.Y.Z-preview.N)".format(v))
    major, minor, patch, pre = m.groups()
    if pre is not None and not PRERELEASE_RE.match(pre):
        raise GateError("pre-release versions must be X.Y.Z-preview.N, got '{}'".format(v))
    return int(major), int(minor), int(patch), pre


def semver_key(v):
    """Sort key implementing SemVer precedence (pre-release < release)."""
    major, minor, patch, pre = parse_semver(v)
    if pre is None:
        pre_key = (1,)
    else:
        parts = []
        for ident in pre.split("."):
            parts.append((0, int(ident), "") if ident.isdigit() else (1, 0, ident))
        pre_key = (0, tuple(parts))
    return (major, minor, patch, pre_key)


def bump_kind(old, new):
    """Return 'major' | 'minor' | 'patch' | 'prerelease' for old -> new (new > old)."""
    o, n = parse_semver(old), parse_semver(new)
    if n[:3] == o[:3]:
        return "prerelease"  # e.g. 2.0.0-preview.1 -> 2.0.0-preview.2 or -> 2.0.0
    if n[0] != o[0]:
        return "major"
    if n[1] != o[1]:
        return "minor"
    return "patch"


def tag_names(remote=True):
    """Names of all tags (not only v*), local plus (unless remote=False) those on origin.

    Fails closed: if origin cannot be listed, raise instead of assuming a tag does not exist,
    because a missing tag is what allows a (permanent) release.
    """
    names = set(git("tag", "--list").split())
    if remote:
        res = run(["git", "ls-remote", "--tags", "--refs", "origin"], check=False)
        if res.returncode != 0:
            raise GateError("cannot list the tags on origin (git ls-remote exit {}: {}); refusing to decide "
                            "about a release without them".format(res.returncode, res.stderr.strip()))
        for line in res.stdout.splitlines():
            if "\trefs/tags/" in line:
                names.add(line.split("\trefs/tags/", 1)[1])
    return names


def release_tags(remote=True):
    """Released versions (tags v<semver>), oldest first.

    Fails closed on any tag that is not vX.Y.Z or vX.Y.Z-preview.N (e.g. v3.0.0-rc.1, 3.0.0, V3.0.0,
    upm/3.0.0): OpenUPM reads several tag forms and may have published it, and "greater than every tag"
    cannot be decided while it is ignored.
    """
    tags, unknown = [], []
    for t in tag_names(remote):
        try:
            if not t.startswith("v"):
                raise GateError(t)
            parse_semver(t[1:])
            tags.append(t[1:])
        except GateError:
            unknown.append(t)
    if unknown:
        raise GateError("tag(s) {} are not vX.Y.Z or vX.Y.Z-preview.N; refusing to decide about a release "
                        "while they exist (see CONTRIBUTING.md, versioning)".format(", ".join(sorted(unknown))))
    return sorted(tags, key=semver_key)


def tag_exists(version, remote=True):
    return "v" + version in tag_names(remote)


def line_base(version, tags, per_line=False):
    """The tag `version` must follow, as (base, new_line).

    Default (main, the only branch that is released today): the highest tag overall, so every new
    version is greater than every existing tag. `main` always carries the newest line; a 1.x version
    on a 2.0 tree would publish 2.0 code as 1.x.

    per_line=True is reserved for a future support/v<major> branch flow (#80) and is not reachable
    from the command line: the latest tag of the version's own major line, with a new line starting
    above every tag.
    """
    if not per_line:
        return (tags[-1] if tags else None), False
    major = parse_semver(version)[0]
    same = [t for t in tags if parse_semver(t)[0] == major]
    if same:
        return same[-1], False
    older = [t for t in tags if parse_semver(t)[0] < major]
    return (older[-1] if older else None), True


def previous_release(version, tags):
    """The release that `version`'s notes and compare link start from.

    A stable version compares with the previous stable one (so 2.0.0 lists everything since 1.x,
    including its previews); a preview compares with the tag right before it. Same major line first.
    """
    stable = parse_semver(version)[3] is None
    older = [t for t in tags if semver_key(t) < semver_key(version) and (not stable or parse_semver(t)[3] is None)]
    same = [t for t in older if parse_semver(t)[0] == parse_semver(version)[0]]
    return (same or older or [None])[-1]


def is_greatest(version, tags):
    return all(semver_key(version) > semver_key(t) for t in tags)


def read_json_at(ref, path):
    where = path if ref is None else "{}:{}".format(ref, path)
    try:
        text = Path(path).read_text(encoding="utf-8") if ref is None else git("show", where)
        data = json.loads(text)
    except (OSError, ValueError) as e:  # missing file, unreadable, invalid JSON
        raise GateError("cannot read {}: {}".format(where, e))
    if not isinstance(data, dict):
        raise GateError("{} must contain a JSON object".format(where))
    return data


def read_text_at(ref, path):
    if ref is None:
        p = Path(path)
        return p.read_text(encoding="utf-8") if p.exists() else None
    res = run(["git", "show", "{}:{}".format(ref, path)], check=False)
    return res.stdout if res.returncode == 0 else None


def resolve(ref):
    """The commit `ref` names, or '' if it names none."""
    return run(["git", "rev-parse", "--verify", "--quiet", ref + "^{commit}"], check=False).stdout.strip()


def merge_base(base_ref):
    """The commit a PR's own change is measured from: where HEAD and base_ref meet.

    In CI, HEAD is GitHub's merge commit (refs/pull/N/merge), whose first parent is the commit of base_ref that
    GitHub merged the PR into, even when base_ref (origin/develop, fetched later) has moved on since; locally it is
    where the branch left base_ref. The tip of base_ref is not a fair base: after a release, every PR that branched
    earlier "changed" the version back and "removed" the released CHANGELOG section (#136).

    There can be more than one merge base (criss-cross history): when the PR contains a commit that reached
    base_ref another way after GitHub computed the merge, such as a release commit (a branch that merged main) or
    a PR it was stacked on. `git merge-base` alone prints the one with the newest commit date, which can measure
    the PR from a commit it was never merged into, and so pass changes that are not its own or fail ones that are
    (#138 reviews). Of several merge bases this takes, in this order: the one on the first-parent history of
    base_ref (where base_ref was when the branch left it; at most one can be, and for a merge commit made by
    GitHub or by the Package gate it is the first parent); the first parent of HEAD. If neither picks one, the
    check fails closed. The history of base_ref comes first so that a local merge of base_ref into a branch
    (HEAD = Merge(branch, base_ref)) is measured from base_ref, not from the branch (#149, Neon's delta review).
    """
    if not resolve(base_ref):
        raise GateError("{} does not name a commit in this clone; fetch it (in CI: actions/checkout with "
                        "fetch-depth: 0 fetches every branch)".format(base_ref))
    res = run(["git", "merge-base", "--all", "HEAD", base_ref], check=False)
    bases = res.stdout.split()
    if res.returncode != 0 or not bases:
        raise GateError("HEAD and {} have no common commit; cannot tell what this branch changes (fetch the full "
                        "history: fetch-depth 0)".format(base_ref))
    if len(bases) == 1:
        return bases[0]
    mainline = set(git("rev-list", "--first-parent", base_ref).split())
    on_mainline = [b for b in bases if b in mainline]
    if len(on_mainline) == 1:
        return on_mainline[0]
    first_parent = resolve("HEAD^1")
    if first_parent in bases:
        return first_parent
    raise GateError("HEAD and {} have {} merge bases ({}), and neither the first-parent history of {} nor the "
                    "first parent of HEAD picks one, so it is not clear what this branch changes. Merge {} into the branch "
                    "(for a PR, push it so that GitHub computes a new merge commit)".format(
                        base_ref, len(bases), ", ".join(b[:7] for b in bases), base_ref, base_ref))


def describe_base(base_ref, base):
    """'origin/develop' when base is its tip, else 'origin/develop at the merge base 1a2b3c4' (for messages)."""
    return base_ref if resolve(base_ref) == base else "{} at the merge base {}".format(base_ref, base[:7])


# ---------------------------------------------------------------------------- CHANGELOG model

SECTION_HEADER_RE = re.compile(r"^## \[(?P<name>[^\]]+)\](?: - (?P<date>[0-9]{4}-[0-9]{2}-[0-9]{2}))?\s*$", re.M)
LINK_DEF_RE = re.compile(r"^\[[^\]]+\]: \S+")


def link_definitions_start(text):
    """Where the link reference definitions at the end of the file start (len(text) if there are none).

    Only the block at the very end counts ('[1.0.0]: https://...' lines and blank lines up to the end). A
    definition with anything else after it belongs to its section, so a bullet written after it is still part
    of the section and is compared like any other (#149; it used to end the section there).
    """
    start, offset = len(text), len(text)
    for line in reversed(text.splitlines(keepends=True)):
        offset -= len(line)
        if not line.strip():
            continue
        if not LINK_DEF_RE.match(line):
            break
        start = offset
    return start


LINK_LINE_RE = re.compile(r"^\[(?P<label>[^\]]+)\]: (?P<target>\S.*?)\s*$")


def version_link(version, previous):
    """The link definition of a release: the compare view from the release before it, or the tag of the first one."""
    if previous:
        return "[{}]: {}/compare/v{}...v{}".format(version, REPO_URL, previous, version)
    return "[{}]: {}/releases/tag/v{}".format(version, REPO_URL, version)


def unreleased_link(newest):
    return "[Unreleased]: {}/compare/v{}...HEAD".format(REPO_URL, newest)


def link_block_problems(text):
    """Problems of the link definitions at the end of the CHANGELOG, compared with its versions (#158 item 5).

    The block starts at the first definition of '[Unreleased]' or of a version after the last '## [...]' heading,
    and must run to the end of the file: nothing but definitions and blank lines in it or after it. A line after
    it is part of the oldest section (link_definitions_start), so the block would become part of that released
    section, and every later release PR, which adds its link to the block, would change released text. Another
    definition right above it (blank lines between at most) is refused too: link_definitions_start counts it as
    part of the block, not of the section above, so no check of released text would see a change to it.

    The block must hold what the versions give, in this order, as prepare writes it: '[Unreleased]' comparing the
    newest version with HEAD, then one line per version, newest first, comparing it with the release before it
    (previous_release among the versions of the CHANGELOG), or naming the tag of the first release. Newest first
    by version, not in the order of the sections, which a PR labelled released-changelog-edit may change. prepare
    takes the release before from the tags, so a line may instead compare with a lower version that has no
    section here, as long as it skips no version that has one (a CHANGELOG that starts after the first release, or
    a tag it does not list), and is not a preview when the version is stable (previous_release skips previews). Not relaxed by --allow-released-edits: prepare writes the block, so a difference is a
    mistake, not an edit of released notes.
    """
    sections = changelog_sections(text or "")
    versions = [n for n, *_ in sections if n != "Unreleased"]
    if not versions:
        return []
    try:
        ordered = sorted(set(versions), key=semver_key)  # previous_release takes them oldest first, as tags
        previous = {v: previous_release(v, ordered) for v in ordered}
    except GateError as e:
        return ["cannot check the link definitions at the end of the CHANGELOG: {}".format(e)]
    expected = [unreleased_link(ordered[-1])] + [version_link(v, previous[v]) for v in reversed(ordered)]

    def as_expected(line):
        """The expected line for a version's line that compares with an unlisted version between the two."""
        m = re.match(r"^\[(?P<v>[^\]]+)\]: " + re.escape(REPO_URL) + r"/compare/v(?P<p>\S+?)\.\.\.v(?P=v)$", line)
        if not m or m.group("v") not in previous or m.group("p") in previous:
            return line
        try:
            p, v = semver_key(m.group("p")), semver_key(m.group("v"))
        except GateError:
            return line
        low = previous[m.group("v")]
        # previous_release skips previews for a stable version, so prepare never compares one with a preview.
        kind = parse_semver(m.group("v"))[3] is not None or parse_semver(m.group("p"))[3] is None
        return version_link(m.group("v"), low) if kind and p < v and (low is None or p > semver_key(low)) else line

    want = ("as prepare writes them: '[Unreleased]: {}/compare/v<newest>...HEAD', then one per version, newest "
            "first, '[X.Y.Z]: {}/compare/v<the release before it>...vX.Y.Z', or '.../releases/tag/vX.Y.Z' for the "
            "first release".format(REPO_URL, REPO_URL))
    labels = {"Unreleased"} | set(versions)
    lines = text[sections[-1][3]:].splitlines()[1:]  # after the last heading
    # The line where link_definitions_start puts the end of the last section (None: no definitions at the end).
    tail, offset, tail_index = link_definitions_start(text), sections[-1][3], None
    for i, line in enumerate(text[offset:].splitlines(keepends=True)):
        if i and offset >= tail:
            tail_index = i - 1
            break
        offset += len(line)
    start = next((i for i, line in enumerate(lines)
                  if LINK_LINE_RE.match(line) and LINK_LINE_RE.match(line).group("label") in labels), None)
    if start is None:
        return ["CHANGELOG has no link definitions at its end ({})".format(want)]
    if tail_index is not None and tail_index < start:
        # Definitions right above the block, with nothing but blank lines between: link_definitions_start counts
        # them as part of the block, so they are not part of the section above, and no check would see a change to
        # them (Neon's item 1 on #236).
        extra = [line for line in lines[tail_index:start] if line.strip()]
        return ["CHANGELOG has {} link definition(s) right above the ones at its end that are not '[Unreleased]' or "
                "a version, such as {!r}. With only blank lines between, they count as part of the definitions at "
                "the end, not of the section above them, so a later change to them would go unchecked. Put a "
                "reference link's definition before the last entry of its section, or use an inline link".format(
                    len(extra), extra[0])]
    block = [line.rstrip() for line in lines[start:] if line.strip()]
    stray = [line for line in block if not LINK_LINE_RE.match(line)]
    if stray:
        return ["CHANGELOG has {} line(s) among or after the link definitions at its end, such as {!r}. The "
                "definitions must be the last lines of the file: each release adds its link to them, so a line "
                "after them makes them part of the oldest section, and every later release PR would then change "
                "released text. Move the line above the definitions".format(len(stray), stray[0])]
    if [as_expected(line) for line in block] == expected:
        return []
    found = {}
    for line in block:
        found.setdefault(LINK_LINE_RE.match(line).group("label"), []).append(line)
    details = []
    for line in expected:
        label = LINK_LINE_RE.match(line).group("label")
        if label not in found:
            details.append("[{}] is missing (expected {!r})".format(label, line))
        elif [as_expected(x) for x in found[label]] != [line]:
            details.append("[{}] is {} instead of {!r}".format(label, " and ".join(map(repr, found[label])), line))
    details += ["[{}] has no section".format(label) for label in found if label not in labels]
    if not details:
        details.append("they are in another order")
    return ["the link definitions at the end of the CHANGELOG do not match its versions: {} ({})".format(
        "; ".join(details[:5]), want)]


def changelog_sections(text):
    """Return list of (name, date, body, start, end) for each '## [name]' section."""
    heads = list(SECTION_HEADER_RE.finditer(text))
    tail = link_definitions_start(text)
    out = []
    for i, m in enumerate(heads):
        end = heads[i + 1].start() if i + 1 < len(heads) else len(text)
        if m.end() <= tail < end:  # the link definitions at the bottom are not part of the last section
            end = tail
        out.append((m.group("name"), m.group("date"), text[m.end():end], m.start(), end))
    return out


def section_body(text, name):
    for n, _date, body, _s, _e in changelog_sections(text):
        if n == name:
            return body
    return None


def section_date(text, name):
    for n, date, *_ in changelog_sections(text):
        if n == name:
            return date
    return None


def today():
    """Today in UTC (the tests pin it)."""
    return datetime.datetime.now(datetime.timezone.utc).date()


def parse_date(text):
    """datetime.date for a strict YYYY-MM-DD string, else None.

    fromisoformat alone also accepts 20261224 and 2026-W52-4 on Python 3.11+.
    """
    if not re.fullmatch(r"[0-9]{4}-[0-9]{2}-[0-9]{2}", text or ""):
        return None
    try:
        d = datetime.date.fromisoformat(text)
    except ValueError:
        return None
    return d if d.isoformat() == text else None


def date_problem(text, name):
    """None if '## [name]' has a plausible release date, else why not.

    `name` is the version being released, which is the newest one (main releases only the newest line). Its date
    must be a real date, not after tomorrow (UTC; time zones) and not before the date of any other dated section,
    wherever that section sits in the CHANGELOG: a new section placed below older ones is compared with them too
    (#158 item 3; before, only the sections below it were, #149).
    """
    date = section_date(text, name)
    if not date:
        return "CHANGELOG heading '## [{}]' has no date; it must be '## [{}] - YYYY-MM-DD'".format(name, name)
    d = parse_date(date)
    if d is None:
        return "CHANGELOG heading '## [{}]' has the date {}, which is not a real date".format(name, date)
    if d > today() + datetime.timedelta(days=1):
        return "CHANGELOG heading '## [{}]' has the date {}, which is in the future".format(name, date)
    others = [(n, dt) for n, dt, *_ in changelog_sections(text) if n not in ("Unreleased", name) and parse_date(dt)]
    newest = max(others, key=lambda s: parse_date(s[1]), default=None)
    if newest and d < parse_date(newest[1]):
        return "CHANGELOG heading '## [{}]' has the date {}, which is before [{}] ({})".format(
            name, date, newest[0], newest[1])
    return None


def repeated_section_problems(text):
    """One problem per '## [name]' heading that the CHANGELOG has more than once, '[Unreleased]' included.

    Every check, prepare and the release notes read the first section of a name only (section_body, section_date,
    placement_problem, the link block's set of versions), so a second one is never checked: a release PR with a valid
    [1.5.0] right below [Unreleased] and a backdated or breaking second [1.5.0] further down passed Release rules
    (Neon's observation on #236). Every PR, like the link block, and not relaxed by a label: no released text needs two
    sections of one name. It used to be a back-merge check only.
    """
    names = [n for n, *_ in changelog_sections(text or "")]
    repeated = sorted({n for n in names if names.count(n) > 1}, key=names.index)
    return ["CHANGELOG has more than one '## [{}]' section ({} of them): the checks, prepare and the release notes "
            "read only the first, so the others are never checked. Keep one section per version, and one "
            "'## [Unreleased]'".format(n, names.count(n)) for n in repeated]


def placement_problem(text, name):
    """None if '## [name]', the release, is the newest released section: right below '## [Unreleased]' when the
    CHANGELOG has one, as prepare writes it. Else why not (#158 items 3 and 4)."""
    names = [n for n, *_ in changelog_sections(text)]
    released = [n for n in names if n != "Unreleased"]
    if name not in released:
        return None  # reported elsewhere (no section)
    if released[0] != name:
        return ("CHANGELOG section [{}] must be the newest released section, right below '## [Unreleased]', not "
                "below [{}]".format(name, released[0]))
    if "Unreleased" in names and names.index("Unreleased") > names.index(name):
        return "CHANGELOG section [{}] must be below '## [Unreleased]', not above it".format(name)
    return None


def entries(body):
    """The entries of a section, in order: each bullet with its continuation lines, or any other text line.

    An entry is '### Heading: text' (the heading it sits under, so a bullet moved to another heading counts
    as a change), its lines stripped and joined with one space (re-wrapping is not a change, extending a
    wrapped line is). A continuation line is a non-blank line after a bullet that is not a bullet or a
    heading itself; after a blank line it must be indented (a second paragraph of the same bullet).
    """
    out, heading, cur, blank = [], "", None, False
    for line in (body or "").splitlines():
        text = line.strip()
        if not text:
            blank = True
            continue
        if re.match(r"^ {0,3}#{1,6}(?:\s|$)", line):  # a Markdown heading, not a line like "#46 ..."
            heading, cur = text, None
        elif re.match(r"^\s*[-*] \S", line):
            cur = [text]
            out.append((heading, cur))
        elif cur is not None and (not blank or line[:1] in " \t"):
            cur.append(text)
        else:
            cur = None
            out.append((heading, [text]))
        blank = False
    return ["{}: {}".format(h or "(no heading)", " ".join(lines)) for h, lines in out]


def released_bullet_changes(log, reference_log, skip=("Unreleased",)):
    """{section: (added, removed)} for each released section of `reference_log` whose entries differ in `log`.

    Entries (see entries()) are compared as text (a multiset), so an extended, reworded or moved bullet
    counts as one removed and one added: a slide can also extend an existing bullet, including a
    continuation line of a wrapped one, and that changes released notes as much as a new line does.
    A released section that `log` has more than once also counts (section_body only sees the first), and so
    does a changed date in its heading: the date is part of the released notes too (#138 review).
    """
    out = {}
    for name, date, body, _s, _e in changelog_sections(reference_log or ""):
        if name in skip:
            continue
        now, before = collections.Counter(entries(section_body(log, name))), collections.Counter(entries(body))
        added, removed = sorted((now - before).elements()), sorted((before - now).elements())
        copies = [n for n, *_ in changelog_sections(log or "")].count(name)
        if copies > 1:
            added.append("{} copies of the '## [{}]' heading".format(copies, name))
        if copies and section_date(log, name) != date:
            added.append("heading date {}".format(section_date(log, name) or "(none)"))
            removed.append("heading date {}".format(date or "(none)"))
        if added or removed:
            out[name] = (added, removed)
    return out


def released_order_change(log, reference_log, skip=()):
    """(now, before) when the sections that both logs have are in another order in `log`, else None.

    Names, bullets and dates are compared per section; without this, swapping two released sections passed
    (#149, delta reviews of #138). '[Unreleased]' takes part (#158 item 4): a released section moved above it, or
    '[Unreleased]' moved below a released one, changes the order too. Otherwise the next release would be written
    in the wrong place, below sections it is newer than.
    """
    now_names = [n for n, *_ in changelog_sections(log or "") if n not in skip]
    ref_names = [n for n, *_ in changelog_sections(reference_log or "") if n not in skip]
    common = set(now_names) & set(ref_names)
    now = [n for n in dict.fromkeys(now_names) if n in common]
    before = [n for n in dict.fromkeys(ref_names) if n in common]
    return (now, before) if now != before else None


def describe_bullet_changes(changes):
    parts = []
    for name, (added, removed) in sorted(changes.items()):
        what = []
        if added:
            what.append("added {}".format(added[:5]))
        if removed:
            what.append("removed {}".format(removed[:5]))
        parts.append("[{}] {}".format(name, ", ".join(what)))
    return "; ".join(parts)


ALLOW_EDITS_HINT = ("If the edit of released text is deliberate, pass --allow-released-edits (label "
                    "'released-changelog-edit' on the PR; input 'allow_released_edits' of Prepare release).")


def has_entries(body):
    return any(re.match(r"^\s*[-*] \S", line) for line in (body or "").splitlines())


def entry_kinds(body):
    """Set of lower-cased '### Heading' names that have at least one bullet under them."""
    kinds, current = set(), None
    for line in (body or "").splitlines():
        h = re.match(r"^###\s+(.+?)\s*$", line)
        if h:
            current = h.group(1).strip().lower()
            continue
        if current and re.match(r"^\s*[-*] \S", line):
            kinds.add(current)
    return kinds


def bullets_without_heading(body):
    """Bullets that are not under a '### Heading' (they would be ignored when choosing the version)."""
    out, current = [], None
    for line in (body or "").splitlines():
        if re.match(r"^###\s+\S", line):
            current = line
        elif current is None and re.match(r"^\s*[-*] \S", line):
            out.append(line.strip())
    return out


def section_problems(body, name):
    """Structural problems of a CHANGELOG section that has entries."""
    problems = []
    orphans = bullets_without_heading(body)
    if orphans:
        problems.append("CHANGELOG [{}] has bullets that are not under a '### <Heading>' ({}): {}".format(
            name, ", ".join(s.capitalize() for s in SECTION_BUMP), orphans[:3]))
    try:
        required_bump(entry_kinds(body))
    except GateError as e:
        problems.append(str(e))
    return problems


def required_bump(kinds):
    unknown = sorted(k for k in kinds if k not in SECTION_BUMP)
    if unknown:
        raise GateError("unknown CHANGELOG section(s) {} (use {})".format(
            unknown, ", ".join(s.capitalize() for s in SECTION_BUMP)))
    need = "patch"
    for k in kinds:
        if BUMP_ORDER[SECTION_BUMP[k]] > BUMP_ORDER[need]:
            need = SECTION_BUMP[k]
    return need


# ---------------------------------------------------------------------------- package-check

def tracked_package_paths():
    files = [f for f in git("ls-files", "-z", "--", PACKAGE_DIR).split("\0") if f]
    dirs = set()
    for f in files:
        parent = os.path.dirname(f)
        while parent and parent != PACKAGE_DIR and parent.startswith(PACKAGE_DIR):
            dirs.add(parent)
            parent = os.path.dirname(parent)
    return files, sorted(dirs)


def unity_ignores(rel):
    """Unity skips hidden (.x), ~-suffixed, cvs and *.tmp assets; they need no .meta."""
    for part in rel.split("/"):
        if part.startswith(".") or part.endswith("~") or part.lower() == "cvs" or part.endswith(".tmp"):
            return True
    return False


def check_meta_files(files, dirs, linked=()):
    """Every asset has its .meta, every .meta its asset and a GUID of its own. A .meta in `linked` (symbolic_links,
    reported as a link by package-check) still counts as present, but is not read: the link may point nowhere, or
    outside the package (#224)."""
    errors = []
    tracked = set(files)
    linked = set(linked)
    assets = [p for p in files + dirs if not p.endswith(".meta")]
    for asset in assets:
        rel = asset[len(PACKAGE_DIR) + 1:]
        if unity_ignores(rel):
            continue
        if asset + ".meta" not in tracked:
            errors.append("missing .meta for '{}' (Unity ignores it in an immutable package)".format(asset))
    asset_set = set(assets)
    guids = {}
    for meta in (f for f in files if f.endswith(".meta")):
        target = meta[:-5]
        if target not in asset_set:
            errors.append("orphan .meta '{}' (no file or folder '{}')".format(meta, target))
        if meta in linked:
            continue
        m = GUID_RE.search(Path(meta).read_text(encoding="utf-8", errors="replace"))
        if not m:
            errors.append("'{}' has no valid 32-hex guid".format(meta))
            continue
        if m.group(1) in guids:
            errors.append("duplicate guid {} in '{}' and '{}'".format(m.group(1), guids[m.group(1)], meta))
        guids[m.group(1)] = meta
    return errors


def check_forbidden(files):
    errors = []
    for f in files:
        rel = f[len(PACKAGE_DIR) + 1:]
        for pattern, why in FORBIDDEN_PATTERNS:
            if pattern.search(rel):
                errors.append("'{}' must not be in the package ({})".format(f, why))
    return errors


def symbolic_links(files):
    """The package's symbolic links, as git records them or as they are checked out. There must be none (#83): what
    one points at is outside what the checks read, and a packed tarball or a git URL install carries the link, not
    the file. The checks that read files skip them."""
    linked = [line.split("\t", 1)[1] for line in git("ls-files", "-s", "-z", "--", PACKAGE_DIR).split("\0")
              if line.startswith("120000 ")]
    return linked + [f for f in files if f not in linked and os.path.islink(f)]


def check_binaries(files):
    """The package may hold only the allowlisted analyzer DLLs that CI rebuilds and compares (check_analyzer_binary.py)."""
    rels = [f[len(PACKAGE_DIR) + 1:] for f in files]
    return check_analyzer_binary.stray_problems(PACKAGE_DIR, rels)


# Zero dependencies (#83; positioning.md 6.1, rank 6): a game, and any other UPM package, can install NOPE without a
# scoped registry or a repackaged library. So package.json lists no dependency, and no assembly the package compiles
# references a DLL or another package's assembly, apart from UniTask's, which the NOPE_UNITASK backend uses when the
# game has UniTask and which is not a dependency (without the define nothing of NOPE refers to it). An asmdef under a
# folder that Unity ignores (Samples~, Documentation~) is compiled only when a game imports it, as the game's code.
# UniTask by name, or by the GUID of its asmdef (UniTask/Runtime/UniTask.asmdef.meta), which is what the inspector
# writes when "Use GUIDs" is on.
UNITASK_ASMDEF_GUID = "f51ebe6a0ceec4240a699833d6309b23"
ASMDEF_REFERENCES_ALLOWED = ("UniTask", "GUID:" + UNITASK_ASMDEF_GUID)
# What Unity's linker keeps on its own say-so: these attributes (by name, in any namespace: UnityLinker honours any
# PreserveAttribute), a type implementing IUnityLinkerProcessor (it hands the linker more link.xml files at build
# time), and a link.xml (FORBIDDEN_PATTERNS). NOPE is to run in a stripped player without them (#83). Samples~ is
# read too: an imported sample is the game's own code, and a root there would keep NOPE's code in the game's player.
# cs_source.py holds them: the code-size gate refuses them in a size project's sources too (#224).
# The package's assemblies, by name, and where Unity compiles each one (#104). NOPE.Runtime goes into players.
# NOPE.Editor (the setup warning of K-1, and the drawer of SerializableMaybe<T> of #85) must stay Editor only:
# includePlatforms exactly ["Editor"]. Unity then never builds it into a player, and the code-size gate, which measures
# what NOPE adds to a player, does not have to see it.
# A player assembly may not reference an Editor-only one. NOPE.R3 and NOPE.MemoryPack, the optional R3 and MemoryPack
# adapters (#88), are player assemblies too, but Unity compiles each one only in a game that has its library: R3 1.0.4
# or later, MemoryPack 1.21.0 or later (their defineConstraints come from versionDefines). The code-size gate's
# projects have neither library, so it measures neither NOPE.R3 nor NOPE.MemoryPack. A new assembly is added here on
# purpose, with its rule.
PLAYER, EDITOR_ONLY = "player", "editor"
PACKAGE_ASSEMBLIES = {"NOPE.Runtime": PLAYER, "NOPE.Editor": EDITOR_ONLY, "NOPE.R3": PLAYER, "NOPE.MemoryPack": PLAYER}
LINKER_ROOTS = cs_source.LINKER_ROOTS
LINKER_ROOT_TYPES = cs_source.LINKER_ROOT_TYPES
LINKER_ROOT_NAMES = cs_source.LINKER_ROOT_NAMES


def has_extension(path, extension):
    """Unity matches an asset's extension without regard to case: A.CS is a script and B.Asmdef an assembly."""
    return path.lower().endswith(extension)


def check_dependencies(data):
    """package.json's dependencies: none at all (#83). The key may be missing or an empty object."""
    deps = data.get("dependencies", {})
    if not isinstance(deps, dict):
        return ["package.json 'dependencies' must be an object, got {}".format(json.dumps(deps))]
    if deps:
        return ["package.json lists dependencies {}: NOPE has none, so that any UPM package can depend on it without "
                "a scoped registry (#83)".format(json.dumps(deps, sort_keys=True))]
    return []


def check_assembly_definitions(files, linked=()):
    """Every assembly definition Unity compiles from the package: no precompiled reference, and no reference but
    UniTask's or another of the package's own assemblies. Every assembly definition reference: it adds its folder's
    sources to one of the package's own assemblies (#83). A .meta in `linked` (symbolic_links), or one that is a link
    or not a file where it is checked out, is not read, as in check_meta_files: its GUID is not the package's (#249).
    Each assembly is one of PACKAGE_ASSEMBLIES, and an Editor-only one compiles for the Editor alone, with no player
    assembly referencing it (#104)."""
    errors = []
    linked = set(linked)
    compiled = [f for f in files if not unity_ignores(f[len(PACKAGE_DIR) + 1:])]
    asmdefs = [f for f in compiled if has_extension(f, ".asmdef")]
    asmrefs = [f for f in compiled if has_extension(f, ".asmref")]
    own = set()
    parsed = []
    for f in asmdefs:
        try:
            data = json.loads(Path(f).read_text(encoding="utf-8-sig"))
        except (OSError, ValueError) as e:
            errors.append("cannot read '{}': {}".format(f, e))
            continue
        if not isinstance(data, dict) or not isinstance(data.get("name"), str):
            errors.append("'{}' is not an assembly definition with a name".format(f))
            continue
        own.add(data["name"])
        meta = f + ".meta"
        regular = meta not in linked and os.path.isfile(meta) and not os.path.islink(meta)
        m = GUID_RE.search(Path(meta).read_text(encoding="utf-8", errors="replace")) if regular else None
        if m:
            own.add("GUID:" + m.group(1))
        parsed.append((f, data, "GUID:" + m.group(1) if m else None))
    editor_only = {key for f, data, guid in parsed if PACKAGE_ASSEMBLIES.get(data["name"]) == EDITOR_ONLY
                   for key in (data["name"], guid) if key}
    for f, data, _ in parsed:
        kind = PACKAGE_ASSEMBLIES.get(data["name"])
        if kind is None:
            errors.append("'{}' defines the assembly {}, which is not one of the package's assemblies ({}): add it to "
                          "PACKAGE_ASSEMBLIES in .github/scripts/release.py, with where it compiles (#104)".format(
                              f, json.dumps(data["name"]), ", ".join(sorted(PACKAGE_ASSEMBLIES))))
        elif kind == EDITOR_ONLY and (data.get("includePlatforms") != ["Editor"]
                                      or data.get("excludePlatforms") not in (None, [])):
            errors.append("'{}' must compile for the Editor only (includePlatforms [\"Editor\"], no excludePlatforms), "
                          "has includePlatforms {} and excludePlatforms {}: it would reach players, which the code-size "
                          "gate does not measure (#104)".format(f, json.dumps(data.get("includePlatforms")),
                                                                 json.dumps(data.get("excludePlatforms"))))
        elif kind == PLAYER and isinstance(data.get("references"), list):
            into_editor = [ref for ref in data["references"] if isinstance(ref, str) and ref in editor_only]
            if into_editor:
                errors.append("'{}' references the Editor-only {}: a player assembly cannot (#104)".format(
                    f, json.dumps(into_editor)))
    for f, data, _ in parsed:
        precompiled = data.get("precompiledReferences", [])
        if not isinstance(precompiled, list) or precompiled:
            errors.append("'{}' has precompiledReferences {}: the package references no DLL (#83)".format(
                f, json.dumps(precompiled)))
        refs = data.get("references", [])
        if not isinstance(refs, list):
            errors.append("'{}' has references {}, not a list".format(f, json.dumps(refs)))
            continue
        foreign = [r for r in refs if not isinstance(r, str) or (r not in own and r not in ASMDEF_REFERENCES_ALLOWED)]
        if foreign:
            errors.append("'{}' references {}: the package's assemblies reference only UniTask (by name or GUID) and "
                          "each other (#83)".format(f, json.dumps(foreign)))
    for f in asmrefs:
        try:
            data = json.loads(Path(f).read_text(encoding="utf-8-sig"))
        except (OSError, ValueError) as e:
            errors.append("cannot read '{}': {}".format(f, e))
            continue
        # Only the package's own (#222 review round 2): one into UniTask would compile NOPE's sources into UniTask's
        # assembly, where they need UniTask installed.
        ref = data.get("reference") if isinstance(data, dict) else None
        if not isinstance(ref, str) or ref not in own:
            errors.append("'{}' adds its folder to {}: an assembly definition reference of the package names one of "
                          "the package's own assemblies (#83)".format(f, json.dumps(ref)))
    return errors


def check_linker_roots(files):
    """No C# source of the package names an attribute that makes Unity's linker keep code (#83). Read with the
    source gates' lexer, so a comment or a string does not count; a source it cannot read is reported."""
    errors = []
    for f in files:
        if not has_extension(f, ".cs"):
            continue
        try:
            found = cs_source.linker_roots(Path(f).read_text(encoding="utf-8-sig"))
        except (OSError, UnicodeDecodeError) as e:
            errors.append("cannot read '{}': {}".format(f, e))
            continue
        except cs_source.CsSyntaxError as e:
            errors.append("cannot read '{}' for linker attributes: {}".format(f, e))
            continue
        for line, name in found:
            errors.append("'{}' line {} names {}: NOPE needs no linker root in a stripped player (#83)".format(
                f, line, name))
    return errors


def is_major_release(base_version, version):
    try:
        return parse_semver(version)[0] > parse_semver(base_version)[0]
    except GateError:
        return False


def check_package_json(base_ref, allow_unity_change):
    errors = []
    try:
        data = read_json_at(None, PACKAGE_JSON)
        base = read_json_at(base_ref, PACKAGE_JSON) if base_ref else None
    except GateError as e:
        return [str(e)]
    if data.get("name") != PACKAGE_NAME:
        errors.append("package.json name is '{}', expected '{}'".format(data.get("name"), PACKAGE_NAME))
    try:
        parse_semver(data.get("version"))
    except GateError as e:
        errors.append("package.json version: {}".format(e))
    if data.get("private") not in (None, False):
        errors.append("package.json has \"private\": {}; a private package cannot be published "
                      "(remove the field)".format(json.dumps(data.get("private"))))
    if not re.match(r"^\d{4}\.\d+$", str(data.get("unity", ""))):
        errors.append("package.json 'unity' must look like '2022.3', got '{}'".format(data.get("unity")))
    if base is not None:
        if base.get("unity") != data.get("unity") or base.get("unityRelease") != data.get("unityRelease"):
            msg = "minimum Unity version changed ({} -> {}); this is a breaking change".format(
                base.get("unity"), data.get("unity"))
            if allow_unity_change:
                gh_annotation("warning", "package.json", msg + " (approved)")
            elif is_major_release(base.get("version"), data.get("version")):
                # Release PR / prepare: the change reached develop through an approved breaking-change PR,
                # and a major release is the only kind allowed to ship it.
                gh_annotation("warning", "package.json", msg + " (shipped in major release {})".format(
                    data.get("version")))
            else:
                errors.append(msg + " and needs an approved breaking-change issue (see CONTRIBUTING.md)")
    errors += check_dependencies(data)
    return errors


SAMPLES_DIR = PACKAGE_DIR + "/Samples~"


def check_samples(files):
    """package.json's "samples" and the folders of Samples~ match one to one (#108): the Package Manager offers an
    entry whose folder is missing and fails to import it, and a folder without an entry cannot be imported at all.
    Each entry has a displayName (the folder it is imported to, so without a slash), a description and a path, and
    no two share a path or a displayName."""
    try:
        data = read_json_at(None, PACKAGE_JSON)
    except GateError as e:
        return [str(e)]
    samples = data.get("samples", [])
    if not isinstance(samples, list):
        return ["package.json 'samples' must be a list, got {}".format(json.dumps(samples))]
    folders = sorted({f[len(SAMPLES_DIR) + 1:].split("/")[0] for f in files
                      if f.startswith(SAMPLES_DIR + "/") and "/" in f[len(SAMPLES_DIR) + 1:]})
    errors = []
    listed = []
    names = []
    for i, entry in enumerate(samples):
        fields = [entry.get(k) if isinstance(entry, dict) else None for k in ("displayName", "description", "path")]
        if not all(isinstance(v, str) and v.strip() for v in fields):
            errors.append("package.json samples[{}] needs a displayName, a description and a path: {}".format(
                i, json.dumps(entry)))
            continue
        name, _, path = fields
        if "/" in name or "\\" in name or name.startswith("."):
            errors.append("package.json samples[{}]: the displayName {} names the folder Unity imports the sample "
                          "to, so it has no slash and does not start with a dot".format(i, json.dumps(name)))
        folder = path[len("Samples~/"):] if path.startswith("Samples~/") else None
        if folder not in folders:
            errors.append("package.json samples[{}]: the path {} is not a folder of {} with tracked files".format(
                i, json.dumps(path), SAMPLES_DIR))
        listed.append(folder)
        names.append(name)
    for folder in folders:
        if folder not in listed:
            errors.append("'{}/{}' is not in package.json's samples: no one can import it (#108)".format(
                SAMPLES_DIR, folder))
    for kind, values in (("path", ["Samples~/" + f for f in listed if f]), ("displayName", names)):
        for value in sorted({v for v in values if values.count(v) > 1}):
            errors.append("package.json lists two samples with the {} {}".format(kind, json.dumps(value)))
    return errors


def npm_pack_files():
    res = run(["npm", "pack", "--dry-run", "--json", "--ignore-scripts"], cwd=PACKAGE_DIR)
    data = json.loads(res.stdout)
    return sorted(f["path"] for f in data[0]["files"])


def check_npm_pack(files):
    expected = sorted(f[len(PACKAGE_DIR) + 1:] for f in files)
    try:
        packed = npm_pack_files()
    except (GateError, FileNotFoundError) as e:
        return ["npm pack --dry-run failed: {}".format(e)], []
    errors = []
    missing = sorted(set(expected) - set(packed))
    extra = sorted(set(packed) - set(expected))
    if missing:
        errors.append("npm pack would NOT ship tracked files: {}".format(missing))
    if extra:
        errors.append("npm pack would ship untracked files: {}".format(extra))
    return errors, packed


def cmd_package_check(args):
    files, dirs = tracked_package_paths()
    errors = []
    # The links first (#224): the checks that read a file skip them, check_meta_files too (a broken link named *.meta
    # would otherwise stop the check with FileNotFoundError instead of this annotation).
    linked = symbolic_links(files)
    errors += ["'{}' is a symbolic link: the package holds files and folders only (#83)".format(f) for f in linked]
    errors += check_meta_files(files, dirs, linked)
    errors += check_forbidden(files)
    regular = [f for f in files if f not in linked]
    errors += check_binaries(regular)
    errors += check_assembly_definitions(regular, linked)
    errors += check_linker_roots(regular)
    errors += check_package_json(merge_base(args.base_ref) if args.base_ref else None, args.allow_unity_change)
    errors += check_samples(regular)
    if not args.skip_npm:
        npm_errors, packed = check_npm_pack(files)
        errors += npm_errors
        print("npm pack --dry-run: {} files".format(len(packed)))
        for f in packed:
            print("  " + f)
    for e in errors:
        gh_annotation("error", "Package content", e)
    if errors:
        print("package-check: FAILED ({} problem(s))".format(len(errors)))
        return 1
    print("package-check: OK ({} tracked files, {} folders)".format(len(files), len(dirs)))
    return 0


# ---------------------------------------------------------------------------- pr-check

def changed_files(base_ref):
    return [f for f in git("diff", "--name-only", "{}...HEAD".format(base_ref)).splitlines() if f]


def is_back_merge_branch(branch, version):
    """main, or back-merge/v<version> where version is the branch's package.json version."""
    return branch == "main" or branch == "back-merge/v" + version


def released_sections_moved(merged_log, released_log, released_ref):
    """Back-merge check: every released section must come out of the merge exactly as released.

    The release commit only adds a '## [X.Y.Z] - date' line above the headings that [Unreleased] had at
    the cut. If develop got new bullets under one of those headings afterwards, git merges without a
    conflict and the new bullets end up in the released section, so they would never be released.
    """
    if released_log is None:
        return ["cannot read {} at {}; refusing to judge the back-merge without it".format(CHANGELOG, released_ref)]
    problems = []
    released_names = {n for n, *_ in changelog_sections(released_log)}
    merged_names = [n for n, *_ in changelog_sections(merged_log) if n != "Unreleased"]
    # A repeated section is refused on every PR (repeated_section_problems), so not here a second time.
    for name in sorted(set(merged_names) - released_names):
        problems.append("after the back-merge, the CHANGELOG has a released section [{}] that {} does not "
                        "have".format(name, released_ref))
    order = released_order_change(merged_log, released_log)
    if order:
        problems.append("after the back-merge, the sections are in the order {} instead of {} as on "
                        "{}".format(order[0], order[1], released_ref))
    for name, date, body, _s, _e in changelog_sections(released_log):
        if name == "Unreleased":
            continue
        merged = section_body(merged_log, name)
        if merged is None:
            problems.append("released CHANGELOG section [{}] is missing after the back-merge".format(name))
            continue
        merged_date = section_date(merged_log, name)
        if merged_date != date:
            problems.append("after the back-merge, released section [{}] has the date {} instead of {} as on {}".format(
                name, merged_date or "(none)", date or "(none)", released_ref))
        if merged.strip() != body.strip():
            extra = sorted(set(merged.splitlines()) - set(body.splitlines()) - {""})
            missing = sorted(set(body.splitlines()) - set(merged.splitlines()) - {""})
            if extra:
                problems.append("after the back-merge, released section [{}] has lines that {} lacks: {}. "
                                "Entries added to develop after the release cut slid into it; move them back under "
                                "'## [Unreleased]' on this branch (see CONTRIBUTING.md, back-merge)".format(
                                    name, released_ref, extra[:5]))
            if missing:
                problems.append("after the back-merge, released section [{}] lacks lines that {} has: {}. "
                                "A released section must stay as it was released".format(name, released_ref, missing[:5]))
            if not extra and not missing:
                problems.append("after the back-merge, released section [{}] differs from {} (order or "
                                "repeated lines)".format(name, released_ref))
    return problems


def version_is_higher(version, other):
    try:
        return semver_key(version) > semver_key(other)
    except GateError:
        return False


def released_edit_problems(log, reference_log, reference_name, allow):
    """Errors (or, with allow, warnings) for released sections whose bullets, dates or order differ from reference_log."""
    changes = released_bullet_changes(log, reference_log)
    order = released_order_change(log, reference_log)
    if not changes and not order:
        return []
    text = "; ".join(([describe_bullet_changes(changes)] if changes else [])
                     + (["the order of the sections is {} instead of {}".format(order[0], order[1])] if order else []))
    if allow:
        gh_annotation("warning", "CHANGELOG", "released sections differ from {} (allowed): {}".format(reference_name, text))
        return []
    return ["released CHANGELOG sections differ from {}: {}. New entries belong under '## [Unreleased]'; if a "
            "back-merge slid them into a released section, move them back. {}".format(reference_name, text, ALLOW_EDITS_HINT)]


def cmd_pr_check(args):
    """Judge the PR's own change: HEAD against its merge base with --base-ref, never against the tip of --base-ref."""
    errors = []
    target = args.target
    base = merge_base(args.base_ref)
    base_ref = describe_base(args.base_ref, base)  # the name in messages
    print("pr-check: comparing HEAD ({}) with {}".format(
        git("rev-parse", "--short", "HEAD").strip(), base_ref if base_ref != args.base_ref else "{} ({})".format(base_ref, base[:7])))
    if base_ref != args.base_ref:
        gh_annotation("notice", "Release rules", "judged against {}, not against the tip of {} ({}): changes on {} "
                      "after the merge base are not part of this result.".format(
                          base_ref, args.base_ref, resolve(args.base_ref)[:7], args.base_ref))
    changed = changed_files(base)
    head_version = read_json_at(None, PACKAGE_JSON)["version"]
    base_version = read_json_at(base, PACKAGE_JSON)["version"]
    head_log = read_text_at(None, CHANGELOG) or ""
    base_log = read_text_at(base, CHANGELOG) or ""
    head_unreleased = section_body(head_log, "Unreleased")
    # Every PR: the link definitions are the last lines of the file and match the versions (#158 item 5), and no
    # section is there twice.
    errors += link_block_problems(head_log)
    errors += repeated_section_problems(head_log)

    if target == "main":
        # Release PR: release/vX.Y.Z (in this repository) -> main.
        if args.from_fork:
            errors.append("PRs into main must come from a release/v<version> branch of this repository, "
                          "not from a fork")
        if not re.match(r"^release/v\d", args.head_branch or ""):
            errors.append("PRs into main must come from a release/v<version> branch (got '{}'); "
                          "use the 'Prepare release' workflow".format(args.head_branch))
        try:
            if semver_key(head_version) <= semver_key(base_version):
                errors.append("release PR must bump package.json version (main: {}, PR: {})".format(
                    base_version, head_version))
        except GateError as e:
            errors.append(str(e))
        if args.head_branch and args.head_branch != "release/v" + head_version:
            errors.append("branch '{}' does not match package.json version {}".format(args.head_branch, head_version))
        if tag_exists(head_version, remote=not args.no_remote):
            errors.append("tag v{} already exists; versions are immutable on OpenUPM".format(head_version))
        body = section_body(head_log, head_version)
        if body is None:
            errors.append("CHANGELOG has no '## [{}] - YYYY-MM-DD' section".format(head_version))
        elif not has_entries(body):
            errors.append("CHANGELOG section [{}] is empty".format(head_version))
        elif date_problem(head_log, head_version):
            errors.append(date_problem(head_log, head_version))
        else:
            # Same rules as 'prepare' (bump size matches the entries, no skipped versions, previews),
            # so a hand-made release branch gets no more leeway than the workflow.
            section_errors = section_problems(body, head_version)
            errors += section_errors
            if not section_errors:
                try:
                    problems, _ = validate_new_version(head_version, release_tags(remote=not args.no_remote),
                                                       entry_kinds(body), current=base_version,
                                                       section="[{}]".format(head_version))
                    errors += problems
                except GateError as e:
                    errors.append(str(e))
        placement = placement_problem(head_log, head_version)
        if placement:
            errors.append(placement)
        if has_entries(head_unreleased):
            errors.append("CHANGELOG [Unreleased] must be empty in a release PR (entries belong to [{}])".format(head_version))
        # The sections main already released must reach it unchanged (#115 review): a slide on develop
        # that prepare missed, or a hand-made release branch, would otherwise rewrite published notes.
        errors += released_edit_problems(head_log, base_log, base_ref, args.allow_released_edits)
    elif (args.head_branch or "").startswith("back-merge/") and not is_back_merge_branch(args.head_branch, head_version):
        errors.append("a back-merge branch must be named back-merge/v<package.json version> (back-merge/v{}), "
                      "got '{}'".format(head_version, args.head_branch))
    elif (is_back_merge_branch(args.head_branch, head_version) and not args.from_fork
          and version_is_higher(head_version, base_version)):
        # Back-merge after a release (main or back-merge/v<version> -> develop): carries the released version
        # and CHANGELOG section, so its version is higher than develop's. A fork's branch named 'main', or one
        # of these branches after the real back-merge (same version), is a feature PR (next branch).
        if not tag_exists(head_version, remote=not args.no_remote):
            errors.append("back-merge of version {} but tag v{} does not exist yet".format(head_version, head_version))
        errors += released_sections_moved(head_log, read_text_at(args.released_ref, CHANGELOG), args.released_ref)
    else:
        # Feature PR into develop.
        if head_version != base_version:
            errors.append("feature PRs must not change package.json version ({} -> {}); "
                          "only release PRs bump it".format(base_version, head_version))
        if head_unreleased is None:
            errors.append("CHANGELOG has no '## [Unreleased]' section")
        released_now = {n for n, *_ in changelog_sections(head_log) if n != "Unreleased"}
        # Bootstrap: the PR that introduces the CHANGELOG brings the reconstructed history with it.
        released_before = ({n for n, *_ in changelog_sections(base_log) if n != "Unreleased"}
                           if base_log else released_now)
        for n in sorted(released_now ^ released_before):
            errors.append("feature PRs must not add or remove released CHANGELOG sections ([{}])".format(n))
        # Changed bullets in a released section mean entries slid into it (a back-merge merged after this PR
        # branched) or released notes were rewritten: either way they would not match what was released.
        changed_bullets = released_bullet_changes(head_log, base_log) if base_log else {}
        errors += released_edit_problems(head_log, base_log, base_ref, args.allow_released_edits) if base_log else []
        for n in sorted(released_now & released_before) if base_log else []:
            if n not in changed_bullets and section_body(head_log, n) != section_body(base_log, n):
                gh_annotation("warning", "CHANGELOG", "released section [{}] was edited".format(n))
        runtime_changed = [f for f in changed if f.startswith(RUNTIME_DIR)]
        if runtime_changed and not args.skip_changelog:
            if section_body(base_log, "Unreleased") == head_unreleased:
                errors.append("this PR changes {} file(s) under {} but does not add an entry under "
                              "'## [Unreleased]' in {} (label 'skip-changelog' for changes with no "
                              "user-visible effect)".format(len(runtime_changed), RUNTIME_DIR, CHANGELOG))
            elif not has_entries(head_unreleased):
                errors.append("'## [Unreleased]' has no bullet entries")
        if has_entries(head_unreleased):
            errors += section_problems(head_unreleased, "Unreleased")

    for e in errors:
        gh_annotation("error", "Release rules", e)
    if errors:
        print("pr-check ({}): FAILED".format(target))
        return 1
    print("pr-check ({}): OK (version {}, {} changed files)".format(target, head_version, len(changed)))
    return 0


# ---------------------------------------------------------------------------- prepare

def validate_new_version(version, tags, kinds, current=None, section="[Unreleased]", per_line=False):
    """Problems with releasing `version` after `tags`, given the CHANGELOG headings `kinds`.

    Rules (CONTRIBUTING.md "SemVer policy"):
    - not already tagged; greater than every existing tag and than `current` (the branch's
      package.json version), by SemVer precedence. (per_line=True: see line_base; not used yet);
    - after X.Y.Z-preview.N only X.Y.Z-preview.(N+1) or X.Y.Z (graduation) may follow;
    - otherwise the bump size matches the headings, nothing is skipped, and previews are
      X.0.0-preview.1 of the next major.
    """
    parse_semver(version)
    problems = []
    if version in tags:
        problems.append("v{} already exists; versions are immutable on OpenUPM".format(version))
    base, new_line = line_base(version, tags, per_line)
    major, minor, patch, pre = parse_semver(version)
    if not per_line:
        if tags and not is_greatest(version, tags):
            problems.append("{} is not greater than every existing tag (highest: v{}); main only releases "
                            "the newest line".format(version, tags[-1]))
        if current and semver_key(version) <= semver_key(current):
            problems.append("{} is not greater than this branch's package.json version {}".format(version, current))
        if base is None and current is None:
            problems.append("no v* tag and no current version to compare {} with; refusing".format(version))
    else:
        if new_line and tags and not is_greatest(version, tags):
            problems.append("{} would start the {}.x line below the latest tag v{}".format(version, major, tags[-1]))
        if base is not None and semver_key(version) <= semver_key(base):
            problems.append("{} is not greater than v{}, the latest release of the {}.x line".format(
                version, base, parse_semver(base)[0]))
    if base is None:
        base = current
    if not kinds:
        problems.append("CHANGELOG {} has no entries; nothing to release".format(section))
        return problems, None
    need = required_bump(kinds)
    if not base or problems:
        return problems, need
    kind = bump_kind(base, version)
    stable_base = parse_semver(base)
    is_zero = stable_base[0] == 0
    if stable_base[3] is not None:
        # The latest release of the line is X.Y.Z-preview.N: continue the series or graduate it.
        n = int(stable_base[3].split(".")[1])
        allowed = ["{}.{}.{}-preview.{}".format(*stable_base[:3], n + 1), "{}.{}.{}".format(*stable_base[:3])]
        if version not in allowed:
            problems.append("the latest release of the line is {}; the next version must be {} or {}".format(
                base, *allowed))
    elif kind == "prerelease":
        problems.append("{} is a pre-release of an already released version {}".format(version, base))
    else:
        if pre is not None and (kind != "major" or (minor, patch) != (0, 0)):
            problems.append("previews are only for major releases: X.0.0-preview.N (got {})".format(version))
        if pre is not None and pre != "preview.1":
            problems.append("a preview series starts at -preview.1 (got {})".format(version))
        if need == "major" and kind != "major" and not is_zero:
            problems.append("{} contains breaking/removed entries; the next version must be a major "
                            "({}.0.0), not a {} bump".format(section, stable_base[0] + 1, kind))
        if need == "minor" and kind == "patch":
            problems.append("{} contains Added/Changed/Deprecated/Performance entries; a patch "
                            "release is for fixes only, use {}.{}.0".format(section, stable_base[0], stable_base[1] + 1))
        if kind == "major" and need != "major" and not is_zero:
            problems.append("a major release requires a 'Breaking' or 'Removed' entry (an approved "
                            "breaking-change issue) in {}".format(section))
        # No skipping numbers: X.Y.Z -> next major/minor/patch only.
        expected = {
            "major": (stable_base[0] + 1, 0, 0),
            "minor": (stable_base[0], stable_base[1] + 1, 0),
            "patch": (stable_base[0], stable_base[1], stable_base[2] + 1),
        }[kind]
        if (major, minor, patch) != expected:
            problems.append("{} skips versions; the next {} after {} is {}.{}.{}".format(
                version, kind, base, *expected))
    return problems, need


HEADING_ORDER = ["breaking", "added", "changed", "deprecated", "removed", "fixed", "performance", "security"]


def combine_sections(bodies):
    """Merge CHANGELOG section bodies into one, grouped by heading (first body's entries first)."""
    groups = {}
    for body in bodies:
        current = None
        for line in (body or "").splitlines():
            h = re.match(r"^###\s+(.+?)\s*$", line)
            if h:
                current = h.group(1).strip().lower()
                continue
            if current and line.strip():
                groups.setdefault(current, []).append(line.rstrip())
    order = HEADING_ORDER + sorted(k for k in groups if k not in HEADING_ORDER)
    parts = ["### {}\n{}".format(k.capitalize(), "\n".join(groups[k])) for k in order if k in groups]
    return "\n" + "\n\n".join(parts) + "\n" if parts else ""


def graduation_sources(log, version, tags):
    """For a graduation X.Y.Z after X.Y.Z-preview.N: the preview section names, newest first; else []."""
    base, _ = line_base(version, tags)
    if not base or parse_semver(version)[3] is not None:
        return []
    b = parse_semver(base)
    if b[3] is None or b[:3] != parse_semver(version)[:3]:
        return []
    prefix = version + "-preview."
    names = [n for n, *_ in changelog_sections(log) if n.startswith(prefix)]
    return sorted(names, key=semver_key, reverse=True)


def update_changelog(text, version, date, previous, body=None, move_unreleased_link=True):
    """Turn [Unreleased] into [version] - date (or use `body` as its content) and add compare links."""
    sections = {n: (b, start, end) for n, _d, b, start, end in changelog_sections(text)}
    if "Unreleased" not in sections:
        raise GateError("CHANGELOG has no '## [Unreleased]' heading")
    unreleased, start, end = sections["Unreleased"]
    content = (unreleased if body is None else body).strip("\n")
    text = (text[:start] + "## [Unreleased]\n\n## [{}] - {}\n".format(version, date) + content + "\n\n"
            + text[end:].lstrip("\n"))
    new_link = version_link(version, previous)
    unreleased_re = re.compile(r"^\[Unreleased\]: .*$", re.M)
    if unreleased_re.search(text):
        current = unreleased_re.search(text).group(0)
        if move_unreleased_link:
            current = unreleased_link(version)
        text = unreleased_re.sub(lambda _m: current + "\n" + new_link, text, count=1)
    else:
        text = text.rstrip("\n") + "\n\n{}\n{}\n".format(unreleased_link(version), new_link)
    return text


def update_package_json(text, version):
    """Replace the top-level "version" value, keeping the file's formatting."""
    new, n = re.subn(r'("version"\s*:\s*")[^"]*(")', r"\g<1>{}\g<2>".format(version), text, count=1)
    if n != 1:
        raise GateError("could not find \"version\" in package.json")
    before, after = json.loads(text), json.loads(new)
    before["version"] = version
    if after != before:
        raise GateError("package.json: the first \"version\" key is not the top-level one; edit it by hand")
    return new


def next_version(base, kind):
    major, minor, patch, pre = parse_semver(base)
    if pre is not None:
        raise GateError("latest version {} is a preview; give the exact next version "
                        "({}.{}.{}-preview.{} or {}.{}.{})".format(base, major, minor, patch,
                                                                   int(pre.split(".")[1]) + 1, major, minor, patch))
    return {"major": "{}.0.0".format(major + 1),
            "minor": "{}.{}.0".format(major, minor + 1),
            "patch": "{}.{}.{}".format(major, minor, patch + 1)}[kind]


def check_contains_main(main_ref):
    """Releases are cut from develop; it must already contain main (the last back-merge)."""
    if main_ref == "none":
        return
    if run(["git", "rev-parse", "--verify", "--quiet", main_ref + "^{commit}"], check=False).returncode != 0:
        raise GateError("cannot find {} (fetch it, or pass --main-ref none if main does not exist yet)".format(main_ref))
    if run(["git", "merge-base", "--is-ancestor", main_ref, "HEAD"], check=False).returncode != 0:
        missing = git("log", "--oneline", "HEAD.." + main_ref).strip().splitlines()
        raise GateError("this branch does not contain {} ({} commit(s) missing, e.g. '{}'). Merge the open "
                        "back-merge PR (main -> develop) first; otherwise released CHANGELOG entries and the "
                        "version bump are not on this branch.".format(main_ref, len(missing), missing[0] if missing else ""))


def check_released_sections(log, main_ref, allow_edits=False):
    """The released sections on this branch must have the same bullets as on main (#115 item 1).

    The back-merge PR's check judges one merge result; develop moves afterwards (it has strict: false),
    so an entry can still slide into a released section, as a new bullet or by extending one. Checked
    again here, right before releasing, where it cannot go stale. Skipped while main has no CHANGELOG
    (before the first release).
    """
    if main_ref == "none":
        return
    released = read_text_at(main_ref, CHANGELOG)
    if released is None:
        return
    problems = released_edit_problems(log, released, main_ref, allow_edits)
    if problems:
        raise GateError(problems[0] + " Otherwise fix it with a PR into develop, then prepare again.")


def player_benchmarks(against="HEAD", repo=None):
    """None when the player benchmarks allow a release whose head is `against`, otherwise why not. One implementation:
    players.py release-check (GitHub API through gh; it prints what it found). `repo` (OWNER/NAME) goes through as
    --repo; without it players.py takes GITHUB_REPOSITORY, else origin's GitHub URL, and fails closed on neither.
    Fails closed: a missing tool or a gh error is a reason not to release."""
    if not os.path.exists(PLAYERS_TOOL):
        return "{} is missing".format(PLAYERS_TOOL)
    sys.stdout.flush()
    r = subprocess.run([sys.executable, "-B", PLAYERS_TOOL, "release-check", "--against", against]
                       + (["--repo", repo] if repo else []))
    if r.returncode != 0:
        return "{} release-check --against {} failed (exit {}; see its lines above)".format(PLAYERS_TOOL, against,
                                                                                         r.returncode)
    return None


# ---------------------------------------------------------------------------- the CFE pin (#213)

CFE_VERSION = r"[0-9]+(?:\.[0-9]+)+"
CFE_LINE_RE = re.compile(r"^CFE on NuGet: (?P<newest>{0}); pinned: (?P<pinned>{0})(?=\s|$)".format(CFE_VERSION))
CFE_MOVE = ('moving the pin needs new published runs (dotnet/benchmarks/HeadToHead/README.md, "A new CFE version")')


def cfe_latest_run():
    """(exit code, output) of headtohead.py cfe-latest, which asks NuGet; (None, why) when it cannot run. The tests
    replace it: they never reach NuGet."""
    if not os.path.exists(CFE_TOOL):
        return None, "{} is missing".format(CFE_TOOL)
    try:
        # errors="replace": bytes that are not UTF-8 are output to judge (unknown), not a crash (the review of #246).
        r = subprocess.run([sys.executable, "-B", CFE_TOOL, "cfe-latest"], stdout=subprocess.PIPE,
                           stderr=subprocess.STDOUT, text=True, errors="replace", timeout=120)
    except (OSError, subprocess.TimeoutExpired) as e:
        return None, str(e)
    return r.returncode, r.stdout


def ascii_line(text, limit=300):
    """text on one line, at most `limit` characters, non-ASCII escaped: an annotation and GITHUB_OUTPUT print it in
    any locale."""
    return " ".join(str(text).split())[:limit].encode("ascii", "backslashreplace").decode("ascii")


def cfe_pin_status():
    """('current' | 'not current' | 'unknown', one line for the release PR), as headtohead.py cfe-latest reports it.

    The maintainer's decision on #213: a newer CFE does not block a release (moving the pin needs new published runs,
    too heavy for release time), it warns. A result that is not exactly 'current' or 'not current' (NuGet
    unreachable, a crash, a missing tool, output that does not say both versions) is 'unknown', never a pass.
    """
    try:
        return cfe_judge(*cfe_latest_run())
    except Exception as e:  # any failure of the run or of reading it is "unknown", never a crash (the review of #246)
        return "unknown", ("Whether the CFE pin is current is unknown: cfe-check failed ({}: {}). This does not block "
                           "the release; run `python3 -B {} cfe-latest` again before merging.".format(
                               type(e).__name__, ascii_line(e), CFE_TOOL))


def cfe_judge(code, out):
    """cfe_pin_status for one result of cfe_latest_run: (exit code or None, output)."""
    lines = [line.strip() for line in (out or "").splitlines() if line.strip()]
    found = [m for m in map(CFE_LINE_RE.match, lines) if m]
    m = found[-1] if len(found) == 1 else None
    if m and code == 0 and m.group("newest") == m.group("pinned"):
        return "current", ("The CFE pin is current: the head-to-head suite pins CSharpFunctionalExtensions {}, NuGet's "
                           "newest stable version (headtohead.py cfe-latest).".format(m.group("pinned")))
    if m and code == 1 and m.group("newest") != m.group("pinned"):
        return "not current", ("The CFE pin is not current: NuGet's newest stable CSharpFunctionalExtensions is {}, the "
                               "head-to-head suite pins {} (headtohead.py cfe-latest). This does not block the release; "
                               "{}.".format(m.group("newest"), m.group("pinned"), CFE_MOVE))
    detail = ascii_line(lines[-1]) if lines else "no output"
    return "unknown", ("Whether the CFE pin is current is unknown: headtohead.py cfe-latest could not tell ({}{}). This "
                       "does not block the release; run `python3 -B {} cfe-latest` again before merging.".format(
                           "" if code is None else "exit {}: ".format(code), detail, CFE_TOOL))


def cmd_cfe_check(args):
    """Say whether the CFE pin is current: an annotation (a notice when it is, else a warning), the job summary with
    --summary, and cfe_state= / cfe= with --github-output (the release PR's body). Exits 0: it never blocks (#213)."""
    state, line = cfe_pin_status()
    line = ascii_line(line, limit=2000)  # one line, for the annotation and GITHUB_OUTPUT
    gh_annotation("notice" if state == "current" else "warning", "CFE pin", line)
    # A file that cannot be written is a warning, never an exit 1 (the review of #246): without cfe= in GITHUB_OUTPUT,
    # Prepare release writes "unknown" into the release PR's body.
    writes = []
    if args.summary and os.environ.get("GITHUB_STEP_SUMMARY"):
        writes.append(("the job summary", os.environ["GITHUB_STEP_SUMMARY"],
                       "### CFE pin: {}\n\n{}\n\n".format(state, line)))
    if args.github_output:
        writes.append(("--github-output", args.github_output, "cfe_state={}\ncfe={}\n".format(state, line)))
    for what, path, text in writes:
        try:
            with open(path, "a", encoding="utf-8") as f:
                f.write(text)
        except OSError as e:
            gh_annotation("warning", "CFE pin",
                          "cannot write {} ({}): {}".format(what, ascii_line(path), ascii_line(e)))
    return 0


def cmd_prepare(args):
    version = args.version.strip().lstrip("v")
    current = read_json_at(None, PACKAGE_JSON)["version"]
    log = read_text_at(None, CHANGELOG)
    if log is None:
        raise GateError("{} not found".format(CHANGELOG))
    repeated = repeated_section_problems(log)  # update_changelog would move one of them; the release PR would fail
    if repeated:
        raise GateError(repeated[0])
    unreleased = section_body(log, "Unreleased")
    if unreleased is None:
        raise GateError("CHANGELOG has no '## [Unreleased]' heading")
    structure = section_problems(unreleased, "Unreleased") if has_entries(unreleased) else []
    if structure:
        raise GateError("; ".join(structure))
    check_contains_main(args.main_ref)
    check_released_sections(log, args.main_ref, args.allow_released_edits)
    tags = release_tags(remote=not args.no_remote)
    if version in ("auto", "major", "minor", "patch"):
        # Main only releases the newest line: count from the highest of all tags and package.json.
        base = max([current] + tags[-1:], key=semver_key)
        kinds = entry_kinds(unreleased)
        if version == "auto" and not kinds:
            raise GateError("CHANGELOG [Unreleased] has no entries; nothing to release")
        version = next_version(base, required_bump(kinds) if version == "auto" else version)
        print("Resolved '{}' to {}".format(args.version, version))
    previews = graduation_sources(log, version, tags)
    if previews:
        # Graduation: [X.Y.Z] collects every X.Y.Z-preview.N section plus [Unreleased] (which may be empty),
        # so its notes list everything since the previous stable release.
        body = combine_sections([unreleased] + [section_body(log, n) for n in previews])
        print("Graduating {} to {}: combining [Unreleased] and {}".format(
            previews[0], version, ", ".join("[{}]".format(n) for n in previews)))
    else:
        body = unreleased
    problems, need = validate_new_version(version, tags, entry_kinds(body), current=current,
                                          section="[Unreleased]" if not previews else "[Unreleased] + previews")
    for p in problems:
        gh_annotation("error", "Prepare release", p)
    if problems:
        return 1
    date = args.date or today().isoformat()
    if parse_date(date) is None:
        raise GateError("--date {} is not a real date in the form YYYY-MM-DD".format(date))
    previous = previous_release(version, tags)
    new_log = update_changelog(log, version, date, previous, body=body, move_unreleased_link=is_greatest(version, tags))
    date_error = date_problem(new_log, version)  # same rule as the release-PR gate and publish-plan
    if date_error:
        raise GateError(date_error)
    placement = placement_problem(new_log, version)  # same rule as Release rules of the release PR
    if placement:
        raise GateError("after this release, " + placement)
    links = link_block_problems(new_log)  # same rule as Release rules on every PR, the release PR included
    if links:
        raise GateError("after this release, " + links[0])
    # A draft '## [<version>]' that the CHANGELOG already had becomes a second one (the review of #247).
    repeated = repeated_section_problems(new_log)
    if repeated:
        raise GateError("after this release, " + repeated[0])
    print("Release {} (previous v{}, changes require at least a {} bump)".format(version, previous, need))
    if args.skip_player_benchmarks:
        # A plain line, not an annotation: the tooling dry run of every PR passes the flag.
        print("the player benchmarks were not checked (--skip-player-benchmarks); the Release rules check of the "
              "release PR checks them (CONTRIBUTING.md, release step 0)")
    else:
        problem = player_benchmarks("HEAD", args.repo)
        if problem:
            raise GateError("the player benchmarks do not allow this release: {}. CONTRIBUTING.md, release step 0, says "
                            "what to run; --skip-player-benchmarks only moves the check to the release PR".format(problem))
    if args.write:
        Path(PACKAGE_JSON).write_text(update_package_json(Path(PACKAGE_JSON).read_text(encoding="utf-8"), version),
                                      encoding="utf-8")
        Path(CHANGELOG).write_text(new_log, encoding="utf-8")
        print("Updated {} and {}".format(PACKAGE_JSON, CHANGELOG))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("version={}\nprevious={}\nprerelease={}\n".format(
                version, previous or "", "true" if parse_semver(version)[3] else "false"))
    return 0


# ---------------------------------------------------------------------------- notes / publish-plan

def cmd_notes(args):
    version = (args.version or read_json_at(None, PACKAGE_JSON)["version"]).lstrip("v")
    body = section_body(read_text_at(None, CHANGELOG) or "", version)
    if body is None or not has_entries(body):
        raise GateError("CHANGELOG has no non-empty section for {}".format(version))
    notes = body.strip() + "\n"
    previous = previous_release(version, release_tags(remote=False))
    if previous:
        notes += "\n**Full Changelog**: {}/compare/v{}...v{}\n".format(REPO_URL, previous, version)
    if args.output:
        Path(args.output).write_text(notes, encoding="utf-8")
    else:
        sys.stdout.write(notes)
    return 0


def cmd_publish_plan(args):
    """What a push to main must do. Re-applies the release rules; any doubt means no release."""
    version = read_json_at(None, PACKAGE_JSON)["version"]
    parse_semver(version)
    tags = release_tags(remote=not args.no_remote)  # fails closed if origin's tags cannot be read
    exists = version in tags
    problems = []
    if not exists:
        body = section_body(read_text_at(None, CHANGELOG) or "", version)
        if body is None or not has_entries(body):
            problems.append("package.json is {} but CHANGELOG has no non-empty [{}] section".format(version, version))
        else:
            date_error = date_problem(read_text_at(None, CHANGELOG) or "", version)
            if date_error:
                problems.append(date_error)
            problems += section_problems(body, version)
            if not problems:
                found, _need = validate_new_version(version, tags, entry_kinds(body), section="[{}]".format(version))
                problems += found
    for p in problems:
        gh_annotation("error", "Publish", p)
    release = (not exists) and not problems
    prerelease = parse_semver(version)[3] is not None
    latest = release and not prerelease and is_greatest(version, tags)
    print("version={} tag_exists={} release={} latest={}".format(version, exists, release, latest))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("version={}\ntag=v{}\nrelease={}\nprerelease={}\nlatest={}\n".format(
                version, version, "true" if release else "false",
                "true" if prerelease else "false", "true" if latest else "false"))
    return 1 if problems else 0


def cmd_version(_args):
    print(read_json_at(None, PACKAGE_JSON)["version"])
    return 0


# ---------------------------------------------------------------------------- gate (package-gate.yml)
#
# Checks belong to commits, not to PRs: every Package gate run on a commit replaces, in the merge box of every PR
# whose head is that commit, the results of the runs before it. So each run judges every open PR with that head,
# with the base and labels the API gives now (not the ones in the event, which can be stale or belong to a closed
# PR), each on a fresh merge into the current tip of its base (#149).

GATE_BASES = ("develop", "main")
GATE_CHECKS = ("package", "rules", "tooling")
GATE_IDENTITY = ["-c", "user.name=Package gate", "-c", "user.email=package-gate@example.invalid",
                 "-c", "commit.gpgsign=false"]


def json_pages(text):
    """Every JSON value in text, one after another, as written: `gh api --paginate` prints one array per page, and the
    workflow appends the event's PR, an object.

    Fails closed on a text with no value at all (#158 item 7): the API prints `[]` for no open PR, so an empty file
    means the listing printed nothing, and reading it as "no open PR" would skip the required checks."""
    if not text.strip():
        raise GateError("the list of pull requests is empty: the API printed nothing, not even [] (no open PR)")
    out, pos, dec = [], 0, json.JSONDecoder()
    while True:
        while pos < len(text) and text[pos].isspace():
            pos += 1
        if pos >= len(text):
            return out
        try:
            value, pos = dec.raw_decode(text, pos)
        except ValueError as e:
            raise GateError("the list of pull requests is not JSON: {}".format(e))
        out.append(value)


def json_stream(text):
    """The values of json_pages, each page's array flattened: the pull requests one after another."""
    return [item for value in json_pages(text) for item in (value if isinstance(value, list) else [value])]


def gate_prs(pulls, head_sha, repo):
    """The open PRs into develop or main whose head is head_sha, as the gate needs them, by number."""
    latest = {}
    for pr in pulls:
        number = pr.get("number") if isinstance(pr, dict) else None
        # An error object, say, or a JSON true or false (bool is an int in Python): fails closed.
        if not isinstance(number, int) or isinstance(number, bool):
            raise GateError("the list of pull requests has an entry that is not a pull request: {}".format(
                json.dumps(pr)[:300]))
        labels = pr.get("labels", [])
        if not isinstance(labels, list) or not all(
                isinstance(label, dict) and isinstance(label.get("name"), str) for label in labels):
            raise GateError("the labels of pull request #{} cannot be read: {}".format(number, json.dumps(labels)[:300]))
        latest[number] = pr  # a PR fetched on its own comes after the list: the newer copy wins
    out = []
    for number, pr in sorted(latest.items()):
        head, base = pr.get("head") or {}, pr.get("base") or {}
        if pr.get("state") != "open" or head.get("sha") != head_sha or base.get("ref") not in GATE_BASES:
            continue
        out.append({"number": number, "base": base["ref"], "head_ref": head.get("ref") or "",
                    # A deleted fork has no repo; it is not this repository either.
                    "fork": ((head.get("repo") or {}).get("full_name") or "") != repo,
                    "labels": sorted(label["name"] for label in pr.get("labels", []))})
    return out


NO_LIST = ("the list of pull requests has no list of the open pull requests, only {} pull request(s) fetched on "
           "their own: `gh api --paginate .../pulls?state=open` prints a list ([] when none is open), so its answer "
           "is missing and the other open PRs on the commit would not be judged")


def cmd_gate_prs(args):
    pages = json_pages(Path(args.pulls).read_text(encoding="utf-8"))
    prs = gate_prs([pr for page in pages for pr in (page if isinstance(page, list) else [page])], args.head_sha,
                   args.repo)
    if not any(isinstance(page, list) for page in pages):  # after gate_prs: an error object keeps its own message
        # The review of #240: a listing that printed nothing (exit 0) plus the PR the workflow appends is not empty,
        # but it is not the list of open PRs either (fails closed).
        raise GateError(NO_LIST.format(len(pages)))
    for pr in prs:
        print("PR #{}: {} -> {}{}, labels {}".format(
            pr["number"], pr["head_ref"], pr["base"], " (fork)" if pr["fork"] else "", pr["labels"]))
    print("{} open PR(s) into {} with head {}".format(len(prs), " or ".join(GATE_BASES), args.head_sha[:7]))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as f:
            f.write("prs={}\ncount={}\n".format(json.dumps(prs, separators=(",", ":")), len(prs)))
    return 0


def has_commit(sha):
    return run(["git", "cat-file", "-e", sha + "^{commit}"], check=False).returncode == 0


def gate_checkout(subject, head_sha):
    """Check out what a subject is judged on: the commit itself, or the PR merged into the tip of its base now.

    Returns None, or the reason the subject cannot be judged (fails closed).
    """
    if subject is None:
        git("checkout", "-q", "--detach", head_sha)
        return None
    base = subject["base"]
    fetched = run(["git", "fetch", "-q", "--no-tags", "origin",
                   "+refs/heads/{0}:refs/remotes/origin/{0}".format(base)], check=False)
    if fetched.returncode != 0:
        print("cannot fetch {} (judging the local origin/{}): {}".format(base, base, fetched.stderr.strip()))
    if not has_commit(head_sha):
        run(["git", "fetch", "-q", "--no-tags", "origin", "refs/pull/{}/head".format(subject["number"])], check=False)
    if not has_commit(head_sha):
        return "the head commit {} is not available here".format(head_sha[:7])
    git("checkout", "-q", "--detach", "origin/" + base)
    merged = run(["git"] + GATE_IDENTITY + ["merge", "-q", "--no-ff", "--no-edit", head_sha], check=False)
    if merged.returncode != 0:
        run(["git", "merge", "--abort"], check=False)
        return "it does not merge cleanly into {} ({})".format(
            base, (merged.stdout + merged.stderr).strip().splitlines()[-1:] or "")
    return None


def gate_commands(check, subject, args):
    """The commands that make up one check of one subject, run from the checked-out tree."""
    py, tool = sys.executable, ".github/scripts/release.py"
    labels = set(subject["labels"]) if subject else set()
    if check == "rules":
        # One argument with '=': a branch named '-x' or '--skip-changelog' is a value, not an option (#158 item 2).
        cmd = [py, tool, "pr-check", "--base-ref", "origin/" + subject["base"], "--target", subject["base"],
               "--head-branch=" + subject["head_ref"]]
        cmd += ["--from-fork"] if subject["fork"] else []
        cmd += ["--skip-changelog"] if "skip-changelog" in labels else []
        cmd += ["--allow-released-edits"] if "released-changelog-edit" in labels else []
        cmd += ["--no-remote"] if args.no_remote else []
        if subject["base"] == "main" and RELEASE_BRANCH_RE.match(subject["head_ref"]) and not subject["fork"]:
            # A release PR: the player benchmarks must have measured the files it releases (CONTRIBUTING.md, release
            # step 0). HEAD is the PR merged into main's tip, what the merge will put on main. No other PR runs it; a
            # fork's release/v* PR fails pr-check --from-fork already. cfe-check says whether the CFE pin of the
            # head-to-head suite is current (#213): a notice or a warning and the job summary, never a failure.
            return [cmd, [py, tool, "cfe-check", "--summary"], [py, "-B", PLAYERS_TOOL, "release-check", "--against", "HEAD"]]
        return [cmd]
    if check == "package":
        cmd = [py, tool, "package-check"]
        if subject:
            cmd += ["--base-ref", "origin/" + subject["base"]]
            # A raised minimum Unity version needs an approved breaking-change issue: label breaking-change, and
            # needs-approval removed. A release PR to a new major version needs no label (package-check knows).
            if "breaking-change" in labels and "needs-approval" not in labels:
                cmd += ["--allow-unity-change"]
        cmd += ["--skip-npm"] if args.skip_npm else []
        return [cmd]
    return [[py, ".github/scripts/test_release.py"], ["bash", "scripts/ci/test-set-unity-secrets.sh"]]


def gate_dry_run(title):
    """Release tooling: a read-only dry run of every release step on the checked-out tree, for the job summary.

    Returns the steps that failed: publish-plan and version (nothing to prepare is not a failure). A failing
    publish-plan fails the check on purpose (#158 item 6, CONTRIBUTING.md): Publish release runs the same plan on
    main after the merge and would refuse to tag, so the PR finds out now. That covers a tag on origin that is not
    vX.Y.Z, tags that cannot be read, and a new version whose CHANGELOG section is not releasable. Before #152 the
    shell step ignored it. Leaves the tree as it was.
    """
    py, tool = sys.executable, ".github/scripts/release.py"
    lines, failed = ["## Release dry run (read-only): " + title, "", "```"], []
    plan = run([py, tool, "publish-plan"], check=False)
    if plan.returncode != 0:
        failed.append("publish-plan (exit {})".format(plan.returncode))
    lines.append((plan.stdout + plan.stderr).rstrip())
    # Not a release: the player benchmarks are the release PR's check (this job has no actions: read either).
    prep = run([py, tool, "prepare", "--version", "auto", "--write", "--skip-player-benchmarks"], check=False)
    lines.append((prep.stdout + prep.stderr).rstrip() + ("" if prep.returncode == 0 else "\n(nothing to prepare)"))
    lines += ["```", "", "### Diff a release PR would contain", "```diff",
              git("diff", "--", PACKAGE_JSON, CHANGELOG).rstrip(), "```"]
    version = run([py, tool, "version"], check=False)
    if version.returncode != 0:
        failed.append("version (exit {})".format(version.returncode))
    notes = run([py, tool, "notes", "--version", version.stdout.strip()], check=False) if version.returncode == 0 else None
    if notes is not None and notes.returncode == 0:
        lines += ["### Release notes for v" + version.stdout.strip(), notes.stdout.rstrip()]
    git("checkout", "-q", "--", PACKAGE_DIR)
    if failed:
        lines += ["", "**The dry run failed:** {}. A failing publish plan fails *Release tooling* on purpose: *Publish "
                  "release* would refuse the same way after the merge (CONTRIBUTING.md, release steps).".format(
                      ", ".join(failed))]
    text = "\n".join(lines) + "\n"
    print(text)
    if os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as f:
            f.write(text)
    return failed


def is_gate_prs_output(prs):
    """Whether prs is what gate-prs writes: a list of {number, base, head_ref, fork, labels} with a whole number (not a
    JSON true or false), a gate base, a branch name, a fork flag and label names. As check_ratchet.py's read_prs does
    for Ratchet (the review of #243): the producer's checks are not enough for the consumer."""
    return isinstance(prs, list) and all(
        isinstance(p, dict) and {"number", "base", "head_ref", "fork", "labels"} <= set(p)
        and isinstance(p["number"], int) and not isinstance(p["number"], bool)
        and p["base"] in GATE_BASES and isinstance(p["head_ref"], str) and isinstance(p["fork"], bool)
        and isinstance(p["labels"], list) and all(isinstance(label, str) for label in p["labels"]) for p in prs)


def cmd_gate(args):
    """Run one Package gate check for the run's commit (push / dispatch) and for every open PR on it.

    Fails when any subject fails, and when there is nothing to judge (fails closed).
    """
    try:
        prs = json.loads(args.prs)
    except ValueError:
        prs = None
    if not is_gate_prs_output(prs):
        raise GateError("--prs is not the list that gate-prs writes (got {!r}); the job that lists the open PRs "
                        "did not finish".format(args.prs[:200]))
    if git("status", "--porcelain").strip():
        raise GateError("the working tree has changes; the gate checks out other commits, so it needs a clean one")
    subjects = ([None] if args.event in ("push", "workflow_dispatch") and args.check != "rules" else []) + prs
    if not subjects:
        raise GateError("no open PR into {} has the head {}, so there is nothing to judge".format(
            " or ".join(GATE_BASES), args.head_sha[:7]))
    start = git("symbolic-ref", "-q", "--short", "HEAD", check=False).strip() or git("rev-parse", "HEAD").strip()
    failed = []
    try:
        for subject in subjects:
            title = ("commit {}".format(args.head_sha[:7]) if subject is None else "PR #{} ({} -> {})".format(
                subject["number"], subject["head_ref"], subject["base"]))
            print("::group::{}".format(title))
            problem = gate_checkout(subject, args.head_sha)
            problems = [problem] if problem else []
            if problem is None:
                print("judging {} at {}".format(title, git("rev-parse", "--short", "HEAD").strip()))
                for cmd in gate_commands(args.check, subject, args):
                    sys.stdout.flush()
                    if subprocess.run(cmd).returncode != 0:
                        problems.append("{} failed".format(" ".join([a for a in cmd[1:] if a != "-B"][:2]
                                                                     if cmd[0] == sys.executable else cmd)))
                dry_run_failed = gate_dry_run(title) if args.check == "tooling" and not args.skip_dry_run else []
                if dry_run_failed:
                    problems.append("the dry run failed: {}".format(", ".join(dry_run_failed)))
            print("::endgroup::")
            if problems:
                gh_annotation("error", "Package gate", "{}: {}".format(title, "; ".join(problems)))
                failed.append(title)
            else:
                print("{}: OK".format(title))
    finally:
        run(["git", "merge", "--abort"], check=False)
        git("checkout", "-q", start)
    if failed:
        print("gate ({}): FAILED for {}".format(args.check, ", ".join(failed)))
        return 1
    print("gate ({}): OK for {} subject(s)".format(args.check, len(subjects)))
    return 0


# ---------------------------------------------------------------------------- main

def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)

    s = sub.add_parser("package-check")
    s.add_argument("--base-ref", help="compare package.json 'unity' against this ref")
    s.add_argument("--allow-unity-change", action="store_true",
                   help="minimum Unity change is covered by an approved breaking-change issue "
                        "(implied when package.json goes to a new major version)")
    s.add_argument("--skip-npm", action="store_true")
    s.set_defaults(func=cmd_package_check)

    s = sub.add_parser("pr-check")
    s.add_argument("--base-ref", required=True)
    s.add_argument("--target", choices=["develop", "main"], required=True)
    s.add_argument("--head-branch", default="")
    s.add_argument("--released-ref", default="origin/main",
                   help="back-merge PRs: the released state the merged CHANGELOG sections must match")
    s.add_argument("--from-fork", action="store_true",
                   help="the PR head is in another repository (its branch names mean nothing here)")
    s.add_argument("--skip-changelog", action="store_true")
    s.add_argument("--allow-released-edits", action="store_true",
                   help="only warn when released CHANGELOG sections differ (deliberate edit of released text)")
    s.add_argument("--no-remote", action="store_true", help="only look at local tags")
    s.set_defaults(func=cmd_pr_check)

    s = sub.add_parser("prepare")
    s.add_argument("--version", required=True, help="X.Y.Z, X.Y.Z-preview.N, or major|minor|patch|auto")
    s.add_argument("--allow-released-edits", action="store_true",
                   help="only warn when released CHANGELOG sections differ from --main-ref")
    s.add_argument("--main-ref", default="origin/main",
                   help="the branch must contain this ref (the last release); 'none' to skip")
    s.add_argument("--date")
    s.add_argument("--write", action="store_true")
    s.add_argument("--no-remote", action="store_true")
    s.add_argument("--skip-player-benchmarks", action="store_true",
                   help="do not run players.py release-check here (the dry run; the release PR's Release rules run it)")
    s.add_argument("--repo", help="OWNER/NAME whose player benchmark runs release-check reads (default: "
                                  "GITHUB_REPOSITORY, else the GitHub URL of the remote origin)")
    s.add_argument("--github-output")
    s.set_defaults(func=cmd_prepare)

    s = sub.add_parser("notes")
    s.add_argument("--version")
    s.add_argument("--output")
    s.set_defaults(func=cmd_notes)

    s = sub.add_parser("publish-plan")
    s.add_argument("--no-remote", action="store_true")
    s.add_argument("--github-output")
    s.set_defaults(func=cmd_publish_plan)

    s = sub.add_parser("version")
    s.set_defaults(func=cmd_version)

    s = sub.add_parser("gate-prs")
    s.add_argument("--head-sha", required=True)
    s.add_argument("--repo", required=True, help="owner/name of this repository (a PR from elsewhere is a fork)")
    s.add_argument("--pulls", required=True, help="file with the PRs as the API returns them (one or more JSON values)")
    s.add_argument("--github-output")
    s.set_defaults(func=cmd_gate_prs)

    s = sub.add_parser("gate")
    s.add_argument("--check", choices=GATE_CHECKS, required=True)
    s.add_argument("--event", required=True, help="github.event_name: push and workflow_dispatch also judge the commit")
    s.add_argument("--head-sha", required=True)
    s.add_argument("--prs", required=True, help="the 'prs' output of gate-prs")
    s.add_argument("--no-remote", action="store_true", help="rules: only look at local tags")
    s.add_argument("--skip-npm", action="store_true", help="package: no npm pack")
    s.add_argument("--skip-dry-run", action="store_true", help="tooling: tests only")
    s.set_defaults(func=cmd_gate)

    s = sub.add_parser("cfe-check", help="whether the head-to-head suite's CFE pin is current (warns, never fails)")
    s.add_argument("--summary", action="store_true", help="also write it into $GITHUB_STEP_SUMMARY")
    s.add_argument("--github-output", help="append cfe_state=<state> and cfe=<line> to this file")
    s.set_defaults(func=cmd_cfe_check)

    args = p.parse_args(argv)
    try:
        return args.func(args)
    except GateError as e:
        gh_annotation("error", args.cmd, str(e))
        return 1


if __name__ == "__main__":
    sys.exit(main())
