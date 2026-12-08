# Code review policy and reviewer fallback

Every pull request into `develop` or `main` needs all of the following before it is merged:

1. All CI checks green on the PR head commit.
2. At least one **completed** independent AI code review of the PR head commit, with every blocking finding resolved or explicitly answered.
3. A coordinator check of the review outcome. Release PRs into `main` also need maintainer approval.

The primary reviewer is the **Codex GitHub connector** (`chatgpt-codex-connector[bot]`). It reviews automatically when a PR is opened or marked ready, and otherwise only when a comment or review body contains `@codex review`. **It does not review new pushes on its own.** After every push to an open PR, the coordinator posts `@codex review` as a top-level PR comment (not an inline review comment, which the status script does not scan). The exception: if Codex hit its usage limit on any PR in this repository within the last 24 hours (limits are per account), the coordinator goes straight to the fallback chain. In that case the status script reports `pending` (exit 3) for the grace window because nothing was triggered; that is expected and does not delay the fallback.

**Trigger hygiene:** GitHub delivers the trigger phrase to Codex from issue comments and PR review bodies alike, even inside backticks. Never write the literal phrase in a review or comment unless you want a Codex run. Refer to it as "the Codex review command" instead. A fallback review on #49 accidentally re-triggered Codex this way.

## When Codex cannot review

Only an explicit, completed Codex review of the head commit counts. That means either:

- its summary comment (`<!-- codex-review-state:v1 {...} -->`) reports `code_review.status: "completed"` for the head commit, or
- Codex posted a PR review on the head commit.

Codex counts as **unavailable** for the head commit in any other case, including when:

- the status for the head commit is `failed`, or any value other than `completed` or in-progress (fail closed),
- it posts "You have reached your Codex usage limits" after the latest trigger, unless a newer state update for the head supersedes it,
- it has not completed a review 15 minutes after the latest trigger. The trigger is the latest of: the head commit, the PR being opened or marked ready, and the most recent comment or review containing the review command.

Check with:

```sh
scripts/review/codex-status.sh <pr-number>
```

It prints one line: `codex=<success|pending|failed|limit|unknown|none> status=<raw> reviewed_sha=<sha> head_sha=<sha>`. Exit codes:

- `0`: success.
- `2`: a fallback review is needed (`failed`, `limit`, `unknown`, `none`).
- `3`: pending (Codex is running, or the trigger is within the grace window). A Codex run whose state has not been updated for four grace windows is reported as `unknown`, so a stalled run cannot block the fallback forever.
- **Any other exit code is a tool error and must never be read as success.**

`python3 -I scripts/review/test_codex_status.py` runs the script's regression tests.

When Codex is unavailable, the coordinator adds the `codex-review-failed` label and starts the fallback chain.

## Fallback chain

Reviewers are Orca workers running on the maintainer's machine. Each one runs in a fresh session that did not author the PR.

| Step | Reviewer | Orca launch |
|---|---|---|
| 1 | Claude | `--agent claude --model claude-opus-5-5 --effort high` |
| 1 (high risk) | Claude Fable | `--agent claude --model claude-fable-5-2 --effort xhigh`; if Fable is unavailable, `claude-opus-5-5 --effort xhigh`, then step 3 |
| 2 | Antigravity | `--agent antigravity --model gemini-4-neon-xhigh` |
| 3 | Antigravity on its Claude quota | `--agent antigravity --model claude-opus-5-5-high` |
| — | nobody available | label `review-blocked`, do not merge, notify the maintainer |

A step is skipped when its reviewer hits a usage or rate limit, errors out, or stops without posting a review. The chain then continues with the next step.

**High-risk PRs get two independent reviews: one Claude (step 1, high risk) and one Antigravity (step 2).** This replaces the cross-vendor signal Codex would have provided. A PR is high risk when it:

- changes the public API or the observable behavior of `Packages/Unity-NOPE/Runtime/**`,
- changes the behavior of async code (UniTask / `Awaitable`), or code that carries a performance claim,
- changes CI gates or release workflows, or
- is a release PR into `main`.

A mechanical change that is shown to compile to identical assemblies (imports, formatting, comments) is not high risk; PR #47 is an example. The coordinator records the classification before dispatching reviewers by adding the `risk:high` label to high-risk PRs.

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

After the author pushes fixes, the **same** fallback reviewer posts a follow-up review of the new head commit. The follow-up covers the full diff from the previously reviewed commit to the new head, not only the blocking findings. If Codex becomes available again, the Codex review command may be used instead. Only one completed review per head commit is required.

## Agent availability fallback (implementation work)

The same principle applies to implementation workers. If a worker stops on a usage or rate limit, the task is retried with the next agent in its chain, in the same branch or worktree, with a note about what was already done.

- Architecture and performance-critical work: Fable xhigh → Opus xhigh → Antigravity `claude-opus-5-5-high` → Antigravity `gemini-4-neon-xhigh`
- Other work: Opus high ↔ Antigravity `gemini-4-neon-xhigh`, whichever is available, then Antigravity `claude-opus-5-5-high`
