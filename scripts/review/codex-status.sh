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
comments="$(gh api --paginate "repos/$repo/issues/$pr/comments")"
reviews="$(gh api --paginate "repos/$repo/pulls/$pr/reviews")"

python3 -I - "$bot" "$head_sha" "$head_time" "$grace_seconds" "$comments" "$reviews" <<'PY'
import json, re, sys
from datetime import datetime, timezone

bot, head, head_time, grace, comments, reviews = sys.argv[1:7]
grace = int(grace)

def load(text):
    # gh --paginate concatenates JSON arrays page by page.
    out, dec, i = [], json.JSONDecoder(), 0
    text = text.strip()
    while i < len(text):
        obj, i = dec.raw_decode(text, i)
        out.extend(obj)
        while i < len(text) and text[i].isspace():
            i += 1
    return out

def ts(s):
    return datetime.fromisoformat(s.replace("Z", "+00:00"))

comments = [c for c in load(comments) if c["user"]["login"] == bot]
reviews = [r for r in load(reviews) if r["user"]["login"] == bot]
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
