#!/usr/bin/env bash
# Runs the probe: extracts the package sources of v1.7.0 (git archive of its tag) next to it, compiles and runs the
# call sites against them and against the working tree, and writes results.md and details.txt.
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_UI_LANGUAGE=en
root="$(git rev-parse --show-toplevel)"
release="v1.7.0"
rm -rf "obj/$release" && mkdir -p "obj/$release"
git -C "$root" archive "$release^{commit}" Packages/Unity-NOPE/Runtime | tar -x -C "obj/$release"
dotnet run -c Release --project Probe.csproj -- \
  "obj/$release/Packages/Unity-NOPE/Runtime" "$root/Packages/Unity-NOPE/Runtime" Sites results.md details.txt
