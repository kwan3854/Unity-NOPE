#!/usr/bin/env bash
# Runs the probe: extracts the package sources of a release (git archive of its tag, v1.8.0 unless another is given as
# the first argument) next to it, compiles and runs the call sites against them and against the working tree, and
# writes results.md and details.txt.
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_UI_LANGUAGE=en
root="$(git rev-parse --show-toplevel)"
release="${1:-v1.8.0}"
rm -rf "obj/$release" && mkdir -p "obj/$release"
git -C "$root" archive "$release^{commit}" Packages/Unity-NOPE/Runtime | tar -x -C "obj/$release"
dotnet run -c Release --project Probe.csproj -- "$release" \
  "obj/$release/Packages/Unity-NOPE/Runtime" "$root/Packages/Unity-NOPE/Runtime" Sites results.md details.txt
