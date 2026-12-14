#!/usr/bin/env python3
"""The artifacts a job of a workflow run reads, each from the newest attempt of the run that uploaded it (#224, #193).

code-size.yml and benchmark-players.yml name each artifact after its slot and the attempt that uploaded it:
<slot>-attempt<N>. "Re-run failed jobs" starts attempt N+1 with the jobs that failed and the jobs that need them; the
jobs that passed are not run again, and their artifacts stay those of the attempt that ran them. A job that reads them
(the code-size verdict, a player job that needs the CoreCLR checksums, the tracking issue) therefore takes, for each
slot, the newest attempt up to its own that has it. Before, each read its own attempt's artifacts only, so a
failed-jobs re-run could not pass (#193: "Artifact not found: benchmark-players-coreclr-attempt2").

What makes that safe:
- GitHub's list of a run's artifacts keeps the artifacts of the attempts that a failed-jobs re-run built on (run
  48474360298, attempt 2, lists benchmark-players-coreclr-attempt1); "Re-run all jobs" runs every job again, so each
  slot has an artifact of its own attempt, the newest.
- Every attempt of a run builds the same commit: a re-run keeps the event's GITHUB_SHA and GITHUB_REF. Checked here all
  the same: the run must be --run-id at attempt --attempt with head commit --head-sha, and every artifact read must name
  that run and that head commit; an artifact of a later attempt, or two of one name, fail closed.
- Whether the jobs that uploaded them passed is the caller's to judge (the verdict reads needs.<job>.result, which a
  failed-jobs re-run reports for the jobs it did not run as they ended).

    attempt_artifacts.py --repo OWNER/NAME --run-id ID --attempt N --head-sha SHA
                         [--slot NAME ...] [--pattern REGEX] --out DIR [--flat] [--summary FILE]

--slot names a slot that must have an artifact; --pattern takes every slot it matches in full (none is an error only
for --slot). Each artifact is downloaded into DIR/<its name>/ (gh run download), as actions/download-artifact lays out
several; with --flat (one --slot, no --pattern) into DIR itself, as download-artifact puts the one artifact it is named.
Exit 1, with an ::error annotation, when the run, a slot or an artifact is not as above or a download fails. A
problem found before the downloads downloads nothing and writes no summary (#249): two artifacts of one name make
`gh run download --name` ambiguous, and a step that goes on after a failure (the tracking issue's continue-on-error)
must not read some of the slots as if they were all.
"""
import argparse
import json
import os
import re
import subprocess
import sys

NAME = re.compile(r"^(?P<slot>[A-Za-z0-9._-]+?)-attempt(?P<attempt>[1-9][0-9]*)$")
REPO = re.compile(r"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")
SHA = re.compile(r"^[0-9a-f]{40}$")
TITLE = "Artifacts of the newest attempts"


class GateError(Exception):
    pass


def gh(*args):
    try:
        r = subprocess.run(["gh"] + list(args), capture_output=True, text=True)
    except OSError as e:
        raise GateError("gh (the GitHub CLI) cannot be started: {}".format(e))
    if r.returncode != 0:
        raise GateError("gh {} failed: {}".format(" ".join(args[:3]), (r.stderr or r.stdout).strip()))
    return r.stdout


def json_values(what, text):
    """The JSON values gh printed one after another (gh api --paginate prints one per page)."""
    values, dec, pos = [], json.JSONDecoder(), 0
    try:
        while True:
            while pos < len(text) and text[pos].isspace():
                pos += 1
            if pos == len(text):
                break
            value, pos = dec.raw_decode(text, pos)
            values.append(value)
    except ValueError as e:
        raise GateError("{}: gh answered with something that is not JSON ({}): {!r}".format(what, e, text[:200]))
    if not values:
        raise GateError("{}: gh answered with nothing".format(what))
    return values


def read_run(repo, run_id):
    what = "run {} of {}".format(run_id, repo)
    values = json_values(what, gh("api", "repos/{}/actions/runs/{}".format(repo, run_id)))
    run = values[0]
    if len(values) != 1 or not isinstance(run, dict):
        raise GateError("{}: expected one object, got {!r}".format(what, values)[:300])
    return run


def read_artifacts(repo, run_id):
    """Every artifact GitHub lists for the run, every page; GateError when the pages do not add up to total_count."""
    what = "the artifacts of run {}".format(run_id)
    pages = json_values(what, gh("api", "--paginate", "repos/{}/actions/runs/{}/artifacts?per_page=100".format(
        repo, run_id)))
    out, total = [], None
    for page in pages:
        if not (isinstance(page, dict) and isinstance(page.get("artifacts"), list)
                and isinstance(page.get("total_count"), int)):
            raise GateError("{}: a page is not {{total_count, artifacts}}: {!r}".format(what, page)[:300])
        total = page["total_count"]
        out += page["artifacts"]
    if total != len(out):
        raise GateError("{}: {} listed of {}".format(what, len(out), total))
    return out


def run_problems(run, run_id, attempt, head_sha):
    """The run must be the one the job runs in: its id, its attempt (the job's own) and its head commit."""
    if not isinstance(run, dict):
        return ["run {}: not an object".format(run_id)]
    out = []
    if run.get("id") != run_id:
        out.append("the API answered run {!r} for run {}".format(run.get("id"), run_id))
    if run.get("run_attempt") != attempt:
        out.append("run {} is at attempt {!r}, but this job runs in attempt {}".format(run_id, run.get("run_attempt"),
                                                                                       attempt))
    if run.get("head_sha") != head_sha:
        out.append("run {} has the head commit {!r}, not {}".format(run_id, run.get("head_sha"), head_sha))
    return out


def choose(artifacts, run_id, attempt, head_sha, slots=(), pattern=None):
    """({slot: artifact}, problems, notes): for each slot that --slot names or --pattern matches in full, the artifact
    of the newest attempt up to `attempt`. Pure, for the tests."""
    wanted = lambda slot: slot in slots or (pattern is not None and pattern.fullmatch(slot) is not None)  # noqa: E731
    problems, notes, by_slot, names = [], [], {}, {}
    for a in artifacts:
        if not (isinstance(a, dict) and isinstance(a.get("name"), str) and isinstance(a.get("id"), int)):
            problems.append("an artifact without a name or an id: {!r}".format(a)[:300])
            continue
        m = NAME.match(a["name"])
        if not m or not wanted(m["slot"]):
            continue
        n = int(m["attempt"])
        wr = a.get("workflow_run") if isinstance(a.get("workflow_run"), dict) else {}
        if wr.get("id") != run_id or wr.get("head_sha") != head_sha:
            problems.append("{} (id {}) names run {!r} at {!r}, not run {} at {}: not read".format(
                a["name"], a["id"], wr.get("id"), wr.get("head_sha"), run_id, head_sha))
            continue
        if n > attempt:
            problems.append("{} (id {}) is of attempt {}, after this job's attempt {}".format(a["name"], a["id"], n,
                                                                                         attempt))
            continue
        if a["name"] in names:
            problems.append("two artifacts are named {} (ids {} and {}): which one is meant is not known".format(
                a["name"], names[a["name"]], a["id"]))
            continue
        names[a["name"]] = a["id"]
        by_slot.setdefault(m["slot"], []).append((n, a))
    chosen = {}
    for slot, found in sorted(by_slot.items()):
        n, a = max(found, key=lambda x: x[0])
        if a.get("expired") is not False:
            problems.append("{} (id {}), the newest artifact of {}, has expired".format(a["name"], a["id"], slot))
            continue
        chosen[slot] = a
        if n != attempt:
            notes.append("{}: attempt {}'s (this is attempt {}; the job that uploads it did not run again)".format(
                slot, n, attempt))
    for slot in slots:
        if slot not in by_slot:
            problems.append("no artifact of {} in run {} up to attempt {} (named {}-attempt<N>)".format(
                slot, run_id, attempt, slot))
    if pattern is not None and not slots and not by_slot:
        notes.append("no artifact matches {} in run {} up to attempt {}".format(pattern.pattern, run_id, attempt))
    return chosen, problems, notes


def download(repo, run_id, artifact, out, flat=False):
    dest = out if flat else os.path.join(out, artifact["name"])
    os.makedirs(dest, exist_ok=True)
    gh("run", "download", str(run_id), "--repo", repo, "--name", artifact["name"], "--dir", dest)
    return dest


def summary_lines(chosen, attempt):
    lines = ["### " + TITLE, "", "| Slot | Artifact | Attempt |", "|---|---|---|"]
    for slot, a in sorted(chosen.items()):
        n = int(NAME.match(a["name"])["attempt"])
        lines.append("| {} | {} (id {}) | {}{} |".format(slot, a["name"], a["id"], n,
                                                        "" if n == attempt else " (an earlier attempt's)"))
    return lines + [""]


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--repo", required=True)
    p.add_argument("--run-id", required=True, type=int)
    p.add_argument("--attempt", required=True, type=int)
    p.add_argument("--head-sha", required=True)
    p.add_argument("--slot", action="append", default=[], help="a slot that must have an artifact")
    p.add_argument("--pattern", help="a regular expression: every slot it matches in full")
    p.add_argument("--out", required=True, help="each artifact goes to OUT/<its name>/")
    p.add_argument("--flat", action="store_true", help="the one --slot's files go to OUT itself")
    p.add_argument("--summary", help="a Markdown file to append the table to ($GITHUB_STEP_SUMMARY)")
    args = p.parse_args(argv)
    try:
        if not REPO.match(args.repo):
            raise GateError("--repo is OWNER/NAME, not {!r}".format(args.repo))
        if not SHA.match(args.head_sha):
            raise GateError("--head-sha is a full commit SHA, not {!r}".format(args.head_sha))
        if args.run_id < 1 or args.attempt < 1:
            raise GateError("--run-id and --attempt are numbers from 1")
        if not args.slot and not args.pattern:
            raise GateError("name the artifacts to read: --slot, --pattern or both")
        if args.flat and (len(args.slot) != 1 or args.pattern):
            raise GateError("--flat puts one artifact's files in --out: one --slot, and no --pattern")
        try:
            pattern = re.compile(args.pattern) if args.pattern else None
        except re.error as e:
            raise GateError("--pattern is not a regular expression: {}".format(e))
        problems = run_problems(read_run(args.repo, args.run_id), args.run_id, args.attempt, args.head_sha)
        if problems:
            raise GateError("; ".join(problems))
        chosen, problems, notes = choose(read_artifacts(args.repo, args.run_id), args.run_id, args.attempt,
                                         args.head_sha, tuple(args.slot), pattern)
        for n in notes:
            print("note: " + n)
        if problems:  # nothing downloaded (#249)
            for problem in problems:
                print("::error title={}::{}".format(TITLE, problem))
            return 1
        for slot, a in sorted(chosen.items()):
            print("{}: {} (id {}) -> {}".format(slot, a["name"], a["id"],
                                                download(args.repo, args.run_id, a, args.out, args.flat)))
        if args.summary and chosen:
            with open(args.summary, "a", encoding="utf-8") as fh:
                fh.write("\n".join(summary_lines(chosen, args.attempt)) + "\n")
        return 0
    except GateError as e:
        print("::error title={}::{}".format(TITLE, str(e).splitlines()[0]))
        print(str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
