"""Regression tests for the parser embedded in scripts/review/codex-status.sh.

Run: python3 -I scripts/review/test_codex_status.py
Builds synthetic GitHub comment/review data and checks the classification
(success / pending / failed / limit / unknown / none). No network access.
"""
import json, os, subprocess, sys, tempfile
from datetime import datetime, timedelta, timezone

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPT = os.path.join(HERE, "codex-status.sh")

def extract_parser():
    lines = open(SCRIPT, encoding="utf-8").read().splitlines()
    start = next(i for i, l in enumerate(lines) if l.rstrip().endswith("<<'PY'"))
    end = next(i for i in range(start + 1, len(lines)) if lines[i] == "PY")
    fd, path = tempfile.mkstemp(suffix=".py")
    with os.fdopen(fd, "w") as f:
        f.write("\n".join(lines[start + 1:end]) + "\n")
    return path

P = extract_parser()
BOT = "chatgpt-codex-connector[bot]"
H, OLD = "h" * 40, "o" * 40
now = datetime.now(timezone.utc)
def t(mins): return (now - timedelta(minutes=mins)).strftime("%Y-%m-%dT%H:%M:%SZ")
def state(sha, status, created, updated=None):
    body = '<!-- codex-review-state:v1 {"code_review":{"commit_sha":"%s","status":"%s"}} -->' % (sha, status)
    return {"login": BOT, "created_at": created, "updated_at": updated or created, "body": body}
def limit(at): return {"login": BOT, "created_at": at, "updated_at": at, "body": "You have reached your Codex usage limits."}
def human(at, body): return {"login": "kwan3854", "created_at": at, "updated_at": at, "body": body}
cases = [
  ("no codex, head 5m old", t(5), [], [], "pending"),
  ("no codex, head 20m old", t(20), [], [], "none"),
  ("completed on head", t(20), [state(H, "completed", t(10))], [], "success"),
  ("cancelled on head -> fail closed", t(20), [state(H, "cancelled", t(10))], [], "unknown"),
  ("skipped on head -> fail closed", t(20), [state(H, "skipped", t(10))], [], "unknown"),
  ("running on head, old commit", t(60), [state(H, "running", t(1))], [], "pending"),
  ("limit then @codex review succeeds", t(60), [limit(t(50)), human(t(30), "@codex review"), state(H, "completed", t(55), t(20))], [], "success"),
  ("limit then codex PR review on head", t(60), [limit(t(50))], [{"login": BOT, "commit_id": H, "submitted_at": t(10), "body": ""}], "success"),
  ("completed on old sha, new head 20m", t(20), [state(OLD, "completed", t(40))], [], "none"),
  ("null-ish body", t(20), [{"login": BOT, "created_at": t(10), "updated_at": t(10), "body": ""}], [], "none"),
  ("limit before head commit (old)", t(20), [limit(t(30))], [], "none"),
  ("limit after head", t(20), [limit(t(10))], [], "limit"),
  ("failed on head", t(20), [state(H, "failed", t(10))], [], "failed"),
  ("PR opened 20m after commit, no codex yet, opened 5m ago", t(25), [], [], "pending"),
]
fails = 0
for name, head_time, comments, reviews, want in cases:
    d = tempfile.mkdtemp()
    with open(os.path.join(d, "comments.jsonl"), "w") as f: f.write("".join(json.dumps(c) + "\n" for c in comments))
    with open(os.path.join(d, "reviews.jsonl"), "w") as f: f.write("".join(json.dumps(r) + "\n" for r in reviews))
    open(os.path.join(d, "ready.jsonl"), "w").close()
    pr_created = t(5) if name.startswith("PR opened") else head_time
    out = subprocess.run([sys.executable, "-I", P, BOT, H, head_time, pr_created, "900", d], capture_output=True, text=True)
    got = out.stdout.split()[0].split("=")[1] if out.stdout else "ERR:" + out.stderr.strip()[-80:]
    ok = got == want
    fails += not ok
    print(("PASS" if ok else "FAIL"), f"{name}: got={got} want={want} exit={out.returncode}")
sys.exit(fails)
