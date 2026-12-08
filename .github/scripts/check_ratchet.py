#!/usr/bin/env python3
"""The ratchet of the suite gates (#73; docs/testing/README.md, "Lowering a gate"): a change that loosens a gate
fails, unless a maintainer allowed it with the label ratchet-loosening on the pull request.

  check_ratchet.py --base-ref REF [--root DIR] [--allow-loosening WHY]
                   [--allow-if-merged-pr-labelled SHA --repo OWNER/REPO] [--summary FILE]

Compares the gate files of the working tree with REF (in CI: HEAD^1 of the merge commit of a pull request, the
base branch GitHub merged it into; github.event.before for a push). A loosening is:
  - docs/testing/baseline.json (gates 2 to 4): an entry removed, a metric whose lowest allowed ratio is lower
    (a lower count, a range that reaches lower, a larger denominator), a denominator that fell to 0, the file
    deleted;
  - docs/testing/not-yet-referenced.*.txt (gate 5), dotnet/tests/flavor-parity-exceptions.txt (gate 6),
    docs/testing/measurement-exclusions.txt (gates 2 to 4): a line added, or the file new with lines;
  - dotnet/tests/unity-smoke-tests.json (gate 11): a name or a flavor removed, the file deleted;
  - dotnet/tests/test-floors.json (gate 1): a floor lowered or removed (project, framework, Unity job,
    platform), maxAboveFloor raised or removed, the file deleted;
  - dotnet/build/BannedSymbols.txt (gate 7): a banned symbol removed; .editorconfig: any change to the lines
    that set RS0030 (the banned-API diagnostic), or to the sections that hold them.

What it cannot read fails closed (exit 2): a REF that does not resolve to a commit (a missing or empty
--base-ref, a shallow checkout without the base), a gate file that is not valid JSON, a git error.

Each loosening is an error (exit 1), unless:
  --allow-loosening WHY: the pull request carries the label ratchet-loosening (the workflow passes it); the
      loosenings are listed as warnings and in the job summary, for the review.
  --allow-if-merged-pr-labelled SHA: a push. The pushed commit must be the merge (or squash) commit of a merged
      pull request that carries the label (GitHub REST API through `gh api`, GH_TOKEN in CI). A push that no such
      pull request explains fails, and so does an API error.

Exit code 0 when nothing is loosened or the loosening is allowed, 1 when a loosening is not allowed, 2 when an
input cannot be read. Standard library only.
"""
import argparse
import json
import os
import re
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from check_baseline import METRICS, high, lowest_ratio, read_entries, text  # noqa: E402

LABEL = "ratchet-loosening"
BASELINE = "docs/testing/baseline.json"
LISTS = ("docs/testing/not-yet-referenced.unitask.txt", "docs/testing/not-yet-referenced.awaitable.txt",
         "dotnet/tests/flavor-parity-exceptions.txt", "docs/testing/measurement-exclusions.txt")
SMOKE = "dotnet/tests/unity-smoke-tests.json"
FLOORS = "dotnet/tests/test-floors.json"
BANNED = "dotnet/build/BannedSymbols.txt"
EDITORCONFIG = ".editorconfig"
ISSUE_SUFFIX = re.compile(r"\s+#\d+\b.*$")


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


def parse_json(text_, where):
    try:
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


def rs0030_lines(text_):
    """(section, line) of every setting that names RS0030."""
    section, found = "", []
    for line in text_.splitlines():
        s = line.strip()
        if s.startswith("[") and s.endswith("]"):
            section = s
        elif "RS0030" in s and not s.startswith("#") and not s.startswith(";"):
            found.append((section, re.sub(r"\s+", " ", s)))
    return found


def floors_of(spec):
    """[(framework, floor)] of a project entry of test-floors.json."""
    if not isinstance(spec, dict):
        return []
    value = spec.get("minPassed")
    if isinstance(value, dict):
        return sorted(value.items())
    return [(f, value) for f in (spec.get("frameworks") or [])]


def baseline_loosened(before, after, where):
    flags = []
    old = read_entries(before, where)
    new = read_entries(after, BASELINE)
    for key in sorted(set(old) - set(new)):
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
        flags.append("test-floors.json: maxAboveFloor was raised from {} to {}".format(old_max, new_max))
    old_projects, new_projects = before.get("projects") or {}, after.get("projects") or {}
    for name, spec in sorted(old_projects.items()):
        if name not in new_projects:
            flags.append("test-floors.json: the project {} was removed".format(name))
            continue
        now = dict(floors_of(new_projects[name]))
        for framework, floor in floors_of(spec):
            if framework not in now:
                flags.append("test-floors.json: the floor of {} ({}) was removed".format(name, framework))
            elif not isinstance(now[framework], int) or (isinstance(floor, int) and now[framework] < floor):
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
            elif not isinstance(now, int) or (isinstance(floor, int) and now < floor):
                flags.append("test-floors.json: the floor of {} {} was lowered from {} to {}".format(job, platform, floor, now))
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
        try:
            flags += baseline_loosened(parse_json(old, "the base's " + BASELINE), parse_json(new, BASELINE),
                                       "the base's " + BASELINE)
        except (ValueError, KeyError, TypeError) as e:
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
        flags += smoke_loosened(parse_json(old, "the base's " + SMOKE), parse_json(new, SMOKE))

    old, new = pair(FLOORS)
    if old is not None and new is None:
        flags.append("{} was deleted".format(FLOORS))
    elif old is not None:
        flags += floors_loosened(parse_json(old, "the base's " + FLOORS), parse_json(new, FLOORS))

    old, new = pair(BANNED)
    if old is not None:
        for key in sorted(banned_keys(old) - banned_keys(new or "")):
            flags.append("BannedSymbols.txt: {} is no longer banned".format(key))

    old, new = pair(EDITORCONFIG)
    if old is not None and rs0030_lines(old) != rs0030_lines(new or ""):
        flags.append(".editorconfig: the RS0030 settings (where the banned-API analyzer is an error) changed: {} before, "
                     "{} now".format(rs0030_lines(old), rs0030_lines(new or "")))
    return flags


# --- Who allowed it ----------------------------------------------------------------------------------------------

def labelled_pr(repo, sha, label=LABEL):
    """(number, labelled) of the merged pull request whose merge commit is sha, or None. Raises RuntimeError."""
    r = subprocess.run(["gh", "api", "repos/{}/commits/{}/pulls".format(repo, sha)], capture_output=True, text=True)
    if r.returncode != 0:
        raise RuntimeError("gh api repos/{}/commits/{}/pulls failed: {}".format(repo, sha, (r.stderr or r.stdout).strip()))
    for pr in json.loads(r.stdout):
        if pr.get("merged_at") and pr.get("merge_commit_sha") == sha:
            return pr["number"], label in [lab.get("name") for lab in pr.get("labels") or []]
    return None


def main(argv=None, lookup=labelled_pr):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--base-ref", required=True)
    p.add_argument("--root", default=".")
    p.add_argument("--allow-loosening", metavar="WHY")
    p.add_argument("--allow-if-merged-pr-labelled", metavar="SHA")
    p.add_argument("--repo", default=os.environ.get("GITHUB_REPOSITORY", "kwan3854/Unity-NOPE"))
    p.add_argument("--summary")
    args = p.parse_args(argv)
    root = os.path.abspath(args.root)
    out = ["## Ratchet", ""]
    try:
        sha = resolve(root, args.base_ref)
        flags = loosened(root, sha)
    except CannotRead as e:
        print("::error title=Ratchet::cannot compare the gate files with the base: {}".format(e))
        write(args.summary, out + ["The ratchet failed closed: {}".format(e)])
        return 2
    out.append("Compared with {} ({}).".format(args.base_ref, sha[:12]))
    if not flags:
        print("ratchet: nothing loosened (compared with {} {})".format(args.base_ref, sha[:12]))
        write(args.summary, out + ["", "No gate is loosened."])
        return 0
    allowed = args.allow_loosening
    if not allowed and args.allow_if_merged_pr_labelled:
        try:
            found = lookup(args.repo, args.allow_if_merged_pr_labelled)
        except (RuntimeError, ValueError) as e:
            print("::error title=Ratchet::cannot find the pull request of {}: {}".format(args.allow_if_merged_pr_labelled, e))
            found = None
        if found and found[1]:
            allowed = "the merged pull request #{} carries the label {}".format(found[0], LABEL)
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
    else:
        verdict = ("{} change(s) loosen a gate. Each needs a maintainer's approval: the label {} on the pull request "
                   "(CONTRIBUTING.md); adding it runs this check again.".format(len(flags), LABEL))
    print("ratchet: " + verdict)
    write(args.summary, out + ["", verdict, ""] + ["- " + line for line in flags])
    return 0 if allowed else 1


def write(path, lines):
    if path:
        with open(path, "a", encoding="utf-8") as fh:
            fh.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    sys.exit(main())
