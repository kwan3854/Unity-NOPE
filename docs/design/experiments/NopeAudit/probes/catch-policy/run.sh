#!/usr/bin/env bash
# Runs the probe: extracts the package sources of a release (git archive of its tag, v1.8.0 unless another commit is
# given as the first argument, origin/develop for example) next to it, compiles and runs the call sites against them
# and against the working tree, and writes results.md and details.txt.
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_UI_LANGUAGE=en
root="$(git rev-parse --show-toplevel)"
release="${1:-v1.8.0}"
copy="obj/$(printf '%s' "$release" | tr '/' '-')"
rm -rf "$copy" && mkdir -p "$copy"
git -C "$root" archive "$release^{commit}" Packages/Unity-NOPE/Runtime | tar -x -C "$copy"
dotnet run -c Release --project Probe.csproj -- "$release" \
  "$copy/Packages/Unity-NOPE/Runtime" "$root/Packages/Unity-NOPE/Runtime" Sites results.md details.txt
