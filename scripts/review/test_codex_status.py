"""Regression tests for the parser embedded in scripts/review/codex-status.sh.

Run: python3 -I scripts/review/test_codex_status.py
Builds synthetic GitHub comment / review / timeline data and checks the
classification (success / pending / failed / limit / unknown / none) and the
exit code. No network access. Exits 1 if any case fails.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
from datetime import datetime, timedelta, timezone

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPT = os.path.join(HERE, "codex-status.sh")
FIXTURE_PR47 = os.path.join(HERE, "fixtures", "codex-summary-failed-pr47.md")

BOT = "chatgpt-codex-connector[bot]"
HUMAN = "kwan3854"
H, OLD = "h" * 40, "o" * 40
PR47_SHA = "7fcdac1cdf5dbae0dc896a78e553f3855bb5f4f5"
TRIGGER = "@" + "codex review"  # split so this file never reads as a trigger
NOW = datetime.now(timezone.utc)
EXIT = {"success": 0, "pending": 3}


def t(mins):
    return (NOW - timedelta(minutes=mins)).strftime("%Y-%m-%dT%H:%M:%SZ")


def state(sha, status, created, updated=None):
    body = ('<!-- codex-review-state:v1 {"code_review":{"commit_sha":"%s","status":"%s"}} -->'
            % (sha, status))
    return {"login": BOT, "created_at": created, "updated_at": updated or created, "body": body}


def limit(at):
    return {"login": BOT, "created_at": at, "updated_at": at,
            "body": "You have reached your Codex usage limits."}


def comment(at, body, login=HUMAN):
    return {"login": login, "created_at": at, "updated_at": at, "body": body}


def review(at, commit, body="", login=HUMAN):
    return {"login": login, "commit_id": commit, "submitted_at": at, "body": body}


def extract_parser(dest):
    lines = open(SCRIPT, encoding="utf-8").read().splitlines()
    start = next(i for i, l in enumerate(lines) if l.rstrip().endswith("<<'PY'"))
    end = next(i for i in range(start + 1, len(lines)) if lines[i] == "PY")
    path = os.path.join(dest, "parser.py")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines[start + 1:end]) + "\n")
    return path


def case(name, want, head_time, comments=(), reviews=(), ready=(), head=H, pr_created=None):
    return dict(name=name, want=want, head_time=head_time, comments=list(comments),
                reviews=list(reviews), ready=list(ready), head=head,
                pr_created=pr_created or head_time)


pr47_body = open(FIXTURE_PR47, encoding="utf-8").read()

CASES = [
    case("no codex, head 5m old", "pending", t(5)),
    case("no codex, head 20m old", "none", t(20)),
    case("completed on head", "success", t(20), [state(H, "completed", t(10))]),
    case("cancelled on head -> fail closed", "unknown", t(20), [state(H, "cancelled", t(10))]),
    case("skipped on head -> fail closed", "unknown", t(20), [state(H, "skipped", t(10))]),
    case("running on head, recently updated", "pending", t(60), [state(H, "running", t(1))]),
    case("running on head, stale (no update for 4 windows)", "unknown", t(120),
         [state(H, "running", t(90))]),
    case("running on head, then newer limit notice", "limit", t(60),
         [state(H, "running", t(20)), limit(t(10))]),
    case("limit, then trigger, then completed on head", "success", t(60),
         [limit(t(50)), comment(t(30), TRIGGER), state(H, "completed", t(55), t(20))]),
    case("limit, then Codex PR review on head", "success", t(60), [limit(t(50))],
         [review(t(10), H, login=BOT)]),
    case("Codex PR review on an older commit only", "none", t(20), [],
         [review(t(30), OLD, login=BOT)]),
    case("completed on old sha, new head 20m", "none", t(20), [state(OLD, "completed", t(40))]),
    case("empty bot comment body", "none", t(20), [comment(t(10), "", login=BOT)]),
    case("limit before head commit", "none", t(20), [limit(t(30))]),
    case("limit after head", "limit", t(20), [limit(t(10))]),
    case("failed on head", "failed", t(20), [state(H, "failed", t(10))]),
    case("PR opened 20m after commit, opened 5m ago", "pending", t(25), pr_created=t(5)),
    case("trigger in a review body restarts the window", "pending", t(60), [],
         [review(t(5), H, body="please run " + TRIGGER)]),
    case("ready_for_review restarts the window", "pending", t(60), ready=[{"created_at": t(5)}]),
    case("trigger text inside Codex's own comment is ignored", "none", t(60),
         [comment(t(5), "Comment `" + TRIGGER + "` to try again.", login=BOT)]),
    case("real #47 summary comment parses as failed", "failed", t(60),
         [{"login": BOT, "created_at": t(30), "updated_at": t(30), "body": pr47_body}],
         head=PR47_SHA),
]


def run(parser, tmp, c):
    d = tempfile.mkdtemp(dir=tmp)
    for name, rows in (("comments.jsonl", c["comments"]), ("reviews.jsonl", c["reviews"]),
                       ("ready.jsonl", c["ready"])):
        with open(os.path.join(d, name), "w", encoding="utf-8") as f:
            f.write("".join(json.dumps(r) + "\n" for r in rows))
    out = subprocess.run(
        [sys.executable, "-I", parser, BOT, c["head"], c["head_time"], c["pr_created"], "900", d],
        capture_output=True, text=True)
    got = out.stdout.split()[0].split("=", 1)[1] if out.stdout else "ERROR"
    ok = got == c["want"] and out.returncode == EXIT.get(c["want"], 2)
    detail = "" if out.stdout else " stderr=" + out.stderr.strip()[-120:]
    return ok, f"{c['name']}: got={got} exit={out.returncode} want={c['want']}{detail}"


def main():
    tmp = tempfile.mkdtemp()
    try:
        parser = extract_parser(tmp)
        fails = 0
        for c in CASES:
            ok, msg = run(parser, tmp, c)
            fails += not ok
            print(("PASS " if ok else "FAIL ") + msg)
        print(f"{len(CASES) - fails}/{len(CASES)} passed")
        return 1 if fails else 0
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main())
