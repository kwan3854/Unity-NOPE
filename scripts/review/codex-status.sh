#!/usr/bin/env bash
# Reports whether the Codex GitHub connector reviewed the head commit of a PR.
# Usage: scripts/review/codex-status.sh <pr-number> [owner/repo]
# Output: codex=<success|failed|limit|pending|none> reviewed_sha=<sha|-> head_sha=<sha>
# Exit:   0 success, 2 fallback review needed, 3 pending, 1 usage/tool error.
# See docs/process/review-policy.md.
set -euo pipefail

pr="${1:?usage: codex-status.sh <pr-number> [owner/repo]}"
repo="${2:-kwan3854/Unity-NOPE}"
bot="chatgpt-codex-connector[bot]"
grace_seconds="${CODEX_GRACE_SECONDS:-900}"

head_sha="$(gh pr view "$pr" -R "$repo" --json headRefOid -q .headRefOid)"
head_time="$(gh api "repos/$repo/commits/$head_sha" -q .commit.committer.date)"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
# One compact JSON object per line, Codex bot entries only (keeps payloads small).
gh api --paginate "repos/$repo/issues/$pr/comments" \
  --jq ".[] | select(.user.login == \"$bot\") | {created_at, body}" >"$tmp/comments.jsonl"
gh api --paginate "repos/$repo/pulls/$pr/reviews" \
  --jq ".[] | select(.user.login == \"$bot\") | {commit_id}" >"$tmp/reviews.jsonl"

python3 -I - "$head_sha" "$head_time" "$grace_seconds" "$tmp/comments.jsonl" "$tmp/reviews.jsonl" <<'PY'
import json, re, sys
from datetime import datetime, timezone

head, head_time, grace, comments_path, reviews_path = sys.argv[1:6]
grace = int(grace)

def load(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(line) for line in f if line.strip()]

def ts(s):
    return datetime.fromisoformat(s.replace("Z", "+00:00"))

comments = sorted(load(comments_path), key=lambda c: c["created_at"])
reviews = load(reviews_path)
pushed = ts(head_time)

status, reviewed = None, "-"
for c in comments:
    m = re.search(r"codex-review-state:v1 (\{.*?\}) -->", c["body"])
    if m:
        cr = json.loads(m.group(1)).get("code_review") or {}
        reviewed = cr.get("commit_sha") or "-"
        status = cr.get("status")

limit_after_push = any(
    "reached your Codex usage limits" in c["body"] and ts(c["created_at"]) >= pushed
    for c in comments
)
review_on_head = any(r.get("commit_id") == head for r in reviews)

if limit_after_push:
    result = "limit"
elif reviewed == head and status == "failed":
    result = "failed"
elif review_on_head or (
    reviewed == head and status not in (None, "queued", "pending", "running", "in_progress")
):
    result = "success"
elif (datetime.now(timezone.utc) - pushed).total_seconds() < grace:
    result = "pending"
else:
    result = "none"

print(f"codex={result} reviewed_sha={reviewed} head_sha={head}")
sys.exit({"success": 0, "pending": 3}.get(result, 2))
PY
