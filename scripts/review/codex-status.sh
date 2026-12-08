#!/usr/bin/env bash
# Reports whether the Codex GitHub connector completed a review of a PR's head commit.
# Usage: scripts/review/codex-status.sh <pr-number> [owner/repo]
# Output: codex=<success|pending|failed|limit|unknown|none> status=<raw|-> reviewed_sha=<sha|-> head_sha=<sha>
# Exit:   0 success
#         2 fallback review needed (failed, limit, unknown, none)
#         3 pending (Codex is running, or the trigger is younger than the grace window;
#           a run with no state update for 4 grace windows becomes "unknown")
#         anything else: tool or usage error; never treat it as success.
# Fails closed: only an explicit completed review of the head commit counts as success.
# See docs/process/review-policy.md.
set -euo pipefail

pr="${1:?usage: codex-status.sh <pr-number> [owner/repo]}"
repo="${2:-kwan3854/Unity-NOPE}"
bot="chatgpt-codex-connector[bot]"
grace_seconds="${CODEX_GRACE_SECONDS:-900}"

read -r head_sha pr_created < <(
  gh pr view "$pr" -R "$repo" --json headRefOid,createdAt -q '.headRefOid + " " + .createdAt'
)
head_time="$(gh api "repos/$repo/commits/$head_sha" -q .commit.committer.date)"

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
# One compact JSON object per line; keeps payloads small and avoids ARG_MAX.
gh api --paginate "repos/$repo/issues/$pr/comments" \
  --jq ".[] | {login: .user.login, created_at, updated_at, body: (.body // \"\")}" >"$tmp/comments.jsonl"
gh api --paginate "repos/$repo/pulls/$pr/reviews" \
  --jq ".[] | {login: .user.login, commit_id, submitted_at, body: (.body // \"\")}" >"$tmp/reviews.jsonl"
gh api --paginate "repos/$repo/issues/$pr/timeline" \
  --jq '.[] | select(.event == "ready_for_review") | {created_at}' >"$tmp/ready.jsonl"

python3 -I - "$bot" "$head_sha" "$head_time" "$pr_created" "$grace_seconds" "$tmp" <<'PY'
import json, os, re, sys
from datetime import datetime, timezone

bot, head, head_time, pr_created, grace, tmp = sys.argv[1:7]
grace = int(grace)

# Observed values: "completed" (success, nbeyond-website#9), "failed" (Unity-NOPE#47).
SUCCESS = {"completed"}
IN_PROGRESS = {"queued", "pending", "running", "in_progress"}

def load(name):
    with open(os.path.join(tmp, name), encoding="utf-8") as f:
        return [json.loads(line) for line in f if line.strip()]

def ts(s):
    return datetime.fromisoformat(s.replace("Z", "+00:00"))

comments = sorted(load("comments.jsonl"), key=lambda c: c["created_at"])
codex_comments = [c for c in comments if c["login"] == bot]
reviews = load("reviews.jsonl")
codex_reviews = [r for r in reviews if r["login"] == bot]

# The review was requested at the latest of: head commit, PR opened, marked ready, or
# any comment / review body mentioning "@codex review" (GitHub triggers on both).
trigger = max(
    [ts(head_time), ts(pr_created)]
    + [ts(e["created_at"]) for e in load("ready.jsonl")]
    + [ts(c["created_at"]) for c in comments
       if c["login"] != bot and "@codex review" in c["body"]]
    + [ts(r["submitted_at"]) for r in reviews
       if r["login"] != bot and r.get("submitted_at") and "@codex review" in r["body"]]
)

status, reviewed, state_updated = None, "-", None
for c in codex_comments:
    m = re.search(r"codex-review-state:v1 (\{.*?\}) -->", c["body"])
    if m:
        cr = json.loads(m.group(1)).get("code_review") or {}
        reviewed = cr.get("commit_sha") or "-"
        status = cr.get("status")
        state_updated = ts(c.get("updated_at") or c["created_at"])

on_head = reviewed == head
review_on_head = any(r.get("commit_id") == head for r in codex_reviews)
limit_times = [ts(c["created_at"]) for c in codex_comments
               if "reached your Codex usage limits" in c["body"]]
# A limit notice counts only if it follows the latest trigger and is not superseded
# by a newer state update for the head commit.
limited = any(
    t >= trigger and not (on_head and state_updated and state_updated > t)
    for t in limit_times
)

now = datetime.now(timezone.utc)
if review_on_head or (on_head and status in SUCCESS):
    result = "success"
elif limited:
    result = "limit"
elif on_head and status in IN_PROGRESS:
    # A run that stalls never resolves; stop waiting after 4 grace windows.
    stale = state_updated and (now - state_updated).total_seconds() >= 4 * grace
    result = "unknown" if stale else "pending"
elif on_head and status == "failed":
    result = "failed"
elif on_head and status is not None:
    result = "unknown"
elif (now - trigger).total_seconds() < grace:
    result = "pending"
else:
    result = "none"

print(f"codex={result} status={status or '-'} reviewed_sha={reviewed} head_sha={head}")
sys.exit({"success": 0, "pending": 3}.get(result, 2))
PY
