#!/usr/bin/env bash
# Usage: stripping-check.sh [unity-version]
# Builds Mono players of the "nope" and "cfe" variants with managed stripping level Minimal and High and runs
# every scenario of the variant once. Prints one line per player: did it run, and if not, where it stopped.
# (IL2CPP players are checked the same way by the "sizes" step of run-all.sh.)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
L="$HERE/../results/logs"
mkdir -p "$L"

for strip in minimal high; do
  for variant in nope cfe; do
    name="$variant, Mono player, managed stripping $strip"
    if ! "$HERE/build.sh" "$variant" mono "$strip" "$UNITY_VERSION" > "$L/build-$variant-mono-$strip.txt" 2>&1; then
      echo "$name: BUILD FAILED"; continue
    fi
    report="$L/smoke-$variant-mono-$strip.md"
    rm -f "$report"
    "$WORK/$variant/Build/mono-$strip/Bench.app/Contents/MacOS/Bench" -batchmode -nographics \
      -benchIters 1 -benchPasses 1 -benchOut "$report" -logFile "$L/smoke-$variant-mono-$strip.log" > /dev/null 2>&1 &
    pid=$!
    ( sleep 600; kill -9 "$pid" 2> /dev/null ) & watchdog=$!
    wait "$pid"; rc=$?
    kill "$watchdog" 2> /dev/null; wait "$watchdog" 2> /dev/null
    if [ "$rc" = 0 ]; then
      echo "$name: ran every scenario (exit code 0, $(grep -c '| ok |' "$report") rows with a matching checksum)"
    else
      echo "$name: FAILED (exit code $rc)"
      grep -m1 'While running' "$report" 2> /dev/null | sed 's/^- /    /'
      grep 'Rethrow as' "$report" 2> /dev/null | tail -1 | sed 's/^/    /'
    fi
  done
done
