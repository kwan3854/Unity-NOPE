#!/usr/bin/env python3
"""Release tooling for com.kwanjoong.nope (OpenUPM, git tracking mode).

Single source of truth: Packages/Unity-NOPE/package.json "version". A release is the tag
v<version> on main; OpenUPM builds and publishes every new semver tag permanently.

Subcommands (all read-only unless --write is given):
  package-check   Package-content gate: .meta files, no orphans, no build artifacts,
                  package.json validity, `npm pack --dry-run` file list.
  pr-check        CHANGELOG / version rules for a PR (feature PR into develop, or release PR into main).
  prepare         Validate a new version, then (with --write) bump package.json and move
                  [Unreleased] to [<version>] - <date> in the CHANGELOG.
  notes           Print the CHANGELOG section of a version (GitHub Release notes).
  publish-plan    Decide what a push to main must do (tag + release, or nothing).
  version         Print the package.json version.

Standard library only (Python 3.8+), so it runs on any GitHub runner and locally.
"""
import argparse
import datetime
import json
import os
import re
import subprocess
import sys
from pathlib import Path

PACKAGE_NAME = "com.kwanjoong.nope"
PACKAGE_DIR = "Packages/Unity-NOPE"
RUNTIME_DIR = PACKAGE_DIR + "/Runtime/"
PACKAGE_JSON = PACKAGE_DIR + "/package.json"
CHANGELOG = PACKAGE_DIR + "/CHANGELOG.md"
REPO_URL = "https://github.com/kwan3854/Unity-NOPE"

# SemVer 2.0.0 (https://semver.org), no build metadata (OpenUPM / UPM do not use it).
SEMVER_RE = re.compile(
    r"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)"
    r"(?:-((?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*))*))?$"
)
# Pre-releases of this package must look like X.Y.Z-preview.N.
PRERELEASE_RE = re.compile(r"^preview\.(0|[1-9]\d*)$")
GUID_RE = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)

# Paths inside the package that must never be committed / shipped.
FORBIDDEN_PATTERNS = [
    (re.compile(r"(^|/)(bin|obj|Library|Temp|Logs|node_modules|TestResults|BenchmarkDotNet\.Artifacts)/"), "build/tool output folder"),
    (re.compile(r"\.(csproj|sln|slnx|user|suo|pdb|mdb|nupkg|tgz|log)$"), "build/IDE artifact"),
    (re.compile(r"(^|/)\.DS_Store$"), "OS junk"),
    (re.compile(r"(^|/)(packages\.lock\.json|global\.json|Directory\.(Build|Packages)\.props)$"), ".NET build file"),
]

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


def release_tags():
    out = git("tag", "--list", "v*")
    tags = []
    for t in out.split():
        try:
            parse_semver(t[1:])
            tags.append(t[1:])
        except GateError:
            pass
    return sorted(tags, key=semver_key)


def tag_exists(version, remote=True):
    if git("tag", "--list", "v" + version).strip():
        return True
    if remote:
        res = run(["git", "ls-remote", "--tags", "origin", "refs/tags/v" + version], check=False)
        return bool(res.stdout.strip())
    return False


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


# ---------------------------------------------------------------------------- CHANGELOG model

SECTION_HEADER_RE = re.compile(r"^## \[(?P<name>[^\]]+)\](?: - (?P<date>\d{4}-\d{2}-\d{2}))?\s*$", re.M)


def changelog_sections(text):
    """Return list of (name, date, body, start, end) for each '## [name]' section."""
    heads = list(SECTION_HEADER_RE.finditer(text))
    out = []
    for i, m in enumerate(heads):
        end = heads[i + 1].start() if i + 1 < len(heads) else len(text)
        body = text[m.end():end]
        # Link reference definitions at the bottom ([1.0.0]: https://...) are not part of the last section.
        link_defs = re.search(r"^\[[^\]]+\]: \S+", body, re.M)
        if link_defs:
            end = m.end() + link_defs.start()
            body = text[m.end():end]
        out.append((m.group("name"), m.group("date"), body, m.start(), end))
    return out


def section_body(text, name):
    for n, _date, body, _s, _e in changelog_sections(text):
        if n == name:
            return body
    return None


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


def check_meta_files(files, dirs):
    errors = []
    tracked = set(files)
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
        if base.get("dependencies", {}) != data.get("dependencies", {}):
            gh_annotation("warning", "package.json", "dependencies changed: {} -> {}".format(
                base.get("dependencies"), data.get("dependencies")))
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
    errors += check_meta_files(files, dirs)
    errors += check_forbidden(files)
    errors += check_package_json(args.base_ref, args.allow_unity_change)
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


def cmd_pr_check(args):
    errors = []
    base_ref, target = args.base_ref, args.target
    changed = changed_files(base_ref)
    head_version = read_json_at(None, PACKAGE_JSON)["version"]
    base_version = read_json_at(base_ref, PACKAGE_JSON)["version"]
    head_log = read_text_at(None, CHANGELOG) or ""
    base_log = read_text_at(base_ref, CHANGELOG) or ""
    head_unreleased = section_body(head_log, "Unreleased")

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
        else:
            # Same rules as 'prepare' (bump size matches the entries, no skipped versions, previews),
            # so a hand-made release branch gets no more leeway than the workflow.
            section_errors = section_problems(body, head_version)
            errors += section_errors
            if not section_errors:
                try:
                    problems, _ = validate_new_version(head_version, base_version, release_tags(),
                                                       entry_kinds(body), section="[{}]".format(head_version))
                    errors += problems
                except GateError as e:
                    errors.append(str(e))
        if has_entries(head_unreleased):
            errors.append("CHANGELOG [Unreleased] must be empty in a release PR (entries belong to [{}])".format(head_version))
    elif args.head_branch == "main" and not args.from_fork:
        # Back-merge after a release (main -> develop): carries the released version and CHANGELOG section.
        # A fork's branch that happens to be named 'main' is a feature PR (next branch).
        try:
            if semver_key(head_version) < semver_key(base_version):
                errors.append("back-merge would lower the version ({} -> {})".format(base_version, head_version))
        except GateError as e:
            errors.append(str(e))
        if not tag_exists(head_version, remote=not args.no_remote):
            errors.append("back-merge of version {} but tag v{} does not exist yet".format(head_version, head_version))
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
        for n in sorted(released_now & released_before) if base_log else []:
            if section_body(head_log, n) != section_body(base_log, n):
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

def validate_new_version(version, current, tags, unreleased_kinds, section="[Unreleased]"):
    parse_semver(version)
    problems = []
    latest = tags[-1] if tags else None
    if latest and semver_key(version) <= semver_key(latest):
        problems.append("{} is not greater than the latest tag v{}".format(version, latest))
    if semver_key(version) <= semver_key(current):
        problems.append("{} is not greater than package.json version {}".format(version, current))
    if not unreleased_kinds:
        problems.append("CHANGELOG {} has no entries; nothing to release".format(section))
        return problems, None
    need = required_bump(unreleased_kinds)
    base = latest or current
    kind = bump_kind(base, version)
    is_zero = parse_semver(base)[0] == 0
    major, minor, patch, pre = parse_semver(version)
    stable_base = parse_semver(base)
    base_pre = stable_base[3]
    if base_pre is not None:
        # The latest release is X.Y.Z-preview.N: continue the series or graduate it, nothing else.
        n = int(base_pre.split(".")[1])
        allowed = ["{}.{}.{}-preview.{}".format(*stable_base[:3], n + 1), "{}.{}.{}".format(*stable_base[:3])]
        if version not in allowed:
            problems.append("the latest release is {}; the next version must be {} or {}".format(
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


def update_changelog(text, version, date, previous):
    m = re.search(r"^## \[Unreleased\]\s*$", text, re.M)
    if not m:
        raise GateError("CHANGELOG has no '## [Unreleased]' heading")
    text = text[:m.end()] + "\n\n## [{}] - {}".format(version, date) + text[m.end():]
    # Collapse the blank lines between the new empty [Unreleased] and the new heading.
    text = re.sub(r"(## \[Unreleased\])\n{2,}(## \[)", r"\1\n\n\2", text)
    unreleased_link = "[Unreleased]: {}/compare/v{}...HEAD".format(REPO_URL, version)
    new_link = ("[{}]: {}/compare/v{}...v{}".format(version, REPO_URL, previous, version)
                if previous else "[{}]: {}/releases/tag/v{}".format(version, REPO_URL, version))
    if re.search(r"^\[Unreleased\]: .*$", text, re.M):
        text = re.sub(r"^\[Unreleased\]: .*$", unreleased_link + "\n" + new_link, text, count=1, flags=re.M)
    else:
        text = text.rstrip("\n") + "\n\n" + unreleased_link + "\n" + new_link + "\n"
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
        raise GateError("latest version {} is a preview; give the exact next version".format(base))
    return {"major": "{}.0.0".format(major + 1),
            "minor": "{}.{}.0".format(major, minor + 1),
            "patch": "{}.{}.{}".format(major, minor, patch + 1)}[kind]


def cmd_prepare(args):
    version = args.version.strip().lstrip("v")
    current = read_json_at(None, PACKAGE_JSON)["version"]
    log = read_text_at(None, CHANGELOG)
    if log is None:
        raise GateError("{} not found".format(CHANGELOG))
    unreleased = section_body(log, "Unreleased")
    structure = section_problems(unreleased, "Unreleased") if has_entries(unreleased) else []
    if structure:
        raise GateError("; ".join(structure))
    tags = release_tags()
    if version in ("auto", "major", "minor", "patch"):
        kinds = entry_kinds(unreleased)
        kind = required_bump(kinds) if version == "auto" else version
        if version == "auto" and not kinds:
            raise GateError("CHANGELOG [Unreleased] has no entries; nothing to release")
        version = next_version(tags[-1] if tags else current, kind)
        print("Resolved '{}' to {}".format(args.version, version))
    problems, need = validate_new_version(version, current, tags, entry_kinds(unreleased))
    if tag_exists(version, remote=not args.no_remote):
        problems.append("tag v{} already exists".format(version))
    for p in problems:
        gh_annotation("error", "Prepare release", p)
    if problems:
        return 1
    date = args.date or datetime.date.today().isoformat()
    previous = tags[-1] if tags else None
    print("Release {} (previous v{}, changes require at least a {} bump)".format(version, previous, need))
    if args.write:
        Path(PACKAGE_JSON).write_text(update_package_json(Path(PACKAGE_JSON).read_text(encoding="utf-8"), version),
                                      encoding="utf-8")
        Path(CHANGELOG).write_text(update_changelog(log, version, date, previous), encoding="utf-8")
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
    tags = [t for t in release_tags() if semver_key(t) < semver_key(version)]
    if tags:
        notes += "\n**Full Changelog**: {}/compare/v{}...v{}\n".format(REPO_URL, tags[-1], version)
    if args.output:
        Path(args.output).write_text(notes, encoding="utf-8")
    else:
        sys.stdout.write(notes)
    return 0


def cmd_publish_plan(args):
    version = read_json_at(None, PACKAGE_JSON)["version"]
    parse_semver(version)
    exists = tag_exists(version, remote=not args.no_remote)
    body = section_body(read_text_at(None, CHANGELOG) or "", version)
    problems = []
    if not exists:
        if body is None or not has_entries(body):
            problems.append("package.json is {} but CHANGELOG has no non-empty [{}] section".format(version, version))
        tags = release_tags()
        if tags and semver_key(version) <= semver_key(tags[-1]):
            problems.append("{} is not greater than the latest tag v{}".format(version, tags[-1]))
    for p in problems:
        gh_annotation("error", "Publish", p)
    release = (not exists) and not problems
    print("version={} tag_exists={} release={}".format(version, exists, release))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("version={}\ntag=v{}\nrelease={}\nprerelease={}\n".format(
                version, version, "true" if release else "false",
                "true" if parse_semver(version)[3] else "false"))
    return 1 if problems else 0


def cmd_version(_args):
    print(read_json_at(None, PACKAGE_JSON)["version"])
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
    s.add_argument("--from-fork", action="store_true",
                   help="the PR head is in another repository (its branch names mean nothing here)")
    s.add_argument("--skip-changelog", action="store_true")
    s.add_argument("--no-remote", action="store_true", help="only look at local tags")
    s.set_defaults(func=cmd_pr_check)

    s = sub.add_parser("prepare")
    s.add_argument("--version", required=True, help="X.Y.Z, X.Y.Z-preview.N, or major|minor|patch|auto")
    s.add_argument("--date")
    s.add_argument("--write", action="store_true")
    s.add_argument("--no-remote", action="store_true")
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

    args = p.parse_args(argv)
    try:
        return args.func(args)
    except GateError as e:
        gh_annotation("error", args.cmd, str(e))
        return 1


if __name__ == "__main__":
    sys.exit(main())
