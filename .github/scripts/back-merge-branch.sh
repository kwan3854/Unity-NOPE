#!/usr/bin/env bash
# Make sure origin has back-merge/<tag> for the released commit (Publish release, back-merge job; #136).
#
# The branch head is a commit of its own, with the released tree, on top of the released commit; it is never the
# released commit itself. Checks belong to commits, and the released commit is main's head, which already has the
# checks of main's push runs. A back-merge PR whose head is that commit inherits them, and so could merge before
# its own runs (which wait for *Approve and run* when GitHub Actions opened the PR) judged the merge result:
# that is how #135 merged. With a head of its own, every required check of the back-merge PR comes from its own
# runs, on the merge into develop.
#
# Usage: back-merge-branch.sh <tag> <released-commit>
# Run it in a clone whose `origin` is the repository; it pushes with that clone's credentials. Safe to re-run:
# an existing branch on top of the released commit is reused, one that is the released commit itself (made by
# an older version of this job) gets the back-merge commit, and one that does not contain the released commit
# is an error.
set -euo pipefail

if [ $# -ne 2 ]; then
  echo "usage: $0 <tag> <released-commit>" >&2
  exit 2
fi
tag=$1
sha=$(git rev-parse --verify "$2^{commit}")
branch="back-merge/$tag"

if ! heads=$(git ls-remote --heads origin "refs/heads/$branch"); then
  echo "::error::Cannot list branches on origin"
  exit 1
fi
if [ -n "$heads" ]; then
  tracking="refs/remotes/origin/$branch"  # in full: a local branch or tag named origin/... must not shadow it
  git fetch --quiet origin "+refs/heads/$branch:$tracking"
  if ! git merge-base --is-ancestor "$sha" "$tracking"; then
    echo "::error::$branch exists but does not contain $sha ($tag); delete or fix that branch, then re-run this job"
    exit 1
  fi
  if [ "$(git rev-parse --verify "$tracking^{commit}")" != "$sha" ]; then
    echo "$branch already exists on top of $sha; reusing it."
    exit 0
  fi
  echo "$branch is the released commit itself; adding the back-merge commit on top of it."
fi

commit=$(git -c user.name="github-actions[bot]" -c user.email="41898282+github-actions[bot]@users.noreply.github.com" \
  commit-tree "$sha^{tree}" -p "$sha" \
  -m "Back-merge $tag into develop" \
  -m "Same tree as the release commit $sha. The back-merge PR gets a head commit of its own, so its required checks come from its own runs and not from the push runs of main (#136).")
git push --quiet origin "$commit:refs/heads/$branch"
echo "Pushed $branch at $commit, on top of $sha ($tag)."
