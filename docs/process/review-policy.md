# Code review policy and reviewer fallback

Every pull request into `develop` or `main` needs all of the following before it is merged:

1. All CI checks green on the PR head commit.
2. At least one **completed** independent AI code review of the PR head commit, with every blocking finding resolved or explicitly answered.
3. A coordinator check of the review outcome. Release PRs into `main` also need maintainer approval.

The primary reviewer is the **Codex GitHub connector** (`chatgpt-codex-connector[bot]`), which reviews automatically when a PR is opened or marked ready, or when someone comments `@codex review`.

## When Codex cannot review

Codex counts as **unavailable** for a PR head commit when any of these is true:

- its summary comment (`<!-- codex-review-state:v1 {...} -->`) reports `code_review.status: "failed"` for that commit,
- it posts "You have reached your Codex usage limits",
- it has not reviewed the head commit 15 minutes after the push.

Check with:

```sh
scripts/review/codex-status.sh <pr-number>
```

It prints one line: `codex=<success|failed|limit|pending|none> reviewed_sha=<sha> head_sha=<sha>`, and exits `0` for `success`, `2` when a fallback review is needed (`failed`, `limit`, or `none` on a stale head), and `3` for `pending`.

When Codex is unavailable, the coordinator adds the `codex-review-failed` label and starts the fallback chain.

## Fallback chain

Reviewers are Orca workers running on the maintainer's machine. Each one runs in a fresh session that did not author the PR.

| Step | Reviewer | Orca launch |
|---|---|---|
| 1 | Claude | `--agent claude --model claude-opus-5-5 --effort high` |
| 1 (high risk) | Claude Fable | `--agent claude --model claude-fable-5-2 --effort xhigh` |
| 2 | Antigravity | `--agent antigravity --model gemini-4-neon-high` |
| 3 | Antigravity on its Claude quota | `--agent antigravity --model claude-opus-5-5-high` |
| — | nobody available | label `review-blocked`, do not merge, notify the maintainer |

A step is skipped when its reviewer hits a usage or rate limit, errors out, or stops without posting a review. The chain then continues with the next step.

**High-risk PRs get two independent reviews: one Claude (step 1, high risk) and one Antigravity (step 2).** This replaces the cross-vendor signal Codex would have provided. A PR is high risk when it:

- changes the public API or observable behavior in `Packages/Unity-NOPE/Runtime/**`,
- touches async code (UniTask / `Awaitable`), or code with a performance claim,
- changes CI gates or release workflows, or
- is a release PR into `main`.

Where possible, the reviewer's model differs from the model that wrote the PR.

## What a fallback review must contain

The reviewer posts a single PR review with `gh pr review <n> --comment --body-file <file>`. All agents share the maintainer's GitHub account, so approve and request-changes are not available. Then add the `fallback-review` label through the REST API. `gh pr edit --add-label` currently fails on this repository with a Projects (classic) deprecation error.

```sh
gh api -X POST repos/kwan3854/Unity-NOPE/issues/<n>/labels -f 'labels[]=fallback-review'
```

The review body starts with:

```
### Fallback review — <agent> / <model>
Codex status: <failed|limit|none> on <sha>. Reviewed commit: <head sha>.
```

It then lists findings, each with:

- severity: **blocking**, **non-blocking**, or **nit**,
- location: `path:line`,
- the concrete failure scenario,
- a suggested fix.

Reviewers verify claims before posting. Where a finding depends on behavior, they build and run the relevant tests rather than guessing. Reviewers never push commits to the PR branch.

The review ends with a verdict: `No blocking findings` or `N blocking findings`.

## Re-review

After the author pushes fixes, the **same** fallback reviewer re-checks the blocking findings against the new head commit and posts a short follow-up review. If Codex becomes available again, `@codex review` may be used instead, but only one completed review per head commit is required.

## Agent availability fallback (implementation work)

The same principle applies to implementation workers. If a worker stops on a usage or rate limit, the task is retried with the next agent in its chain, in the same branch or worktree, with a note about what was already done.

- Architecture and performance-critical work: Fable xhigh → Opus xhigh → Antigravity `claude-opus-5-5-high` → Antigravity `gemini-4-neon-xhigh`
- Other work: Opus high ↔ Antigravity `gemini-4-neon-high`, whichever is available, then Antigravity `claude-opus-5-5-high`
