#!/usr/bin/env bash
# Usage: stripping-check.sh [unity-version]
# Builds players of the "nope" and "cfe" variants with managed stripping level Minimal and High and runs every
# scenario of the variant once. The back end is the JIT one of the Unity version: Mono up to Unity 6, CoreCLR
# from Unity 7. Prints one line per player: did it run, and if not, where it stopped.
# (IL2CPP players are checked the same way by the "sizes" step of run-all.sh.)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
L="$HERE/../results/logs"
mkdir -p "$L"
case "$UNITY_VERSION" in 7000.*) BACKEND=coreclr; LABEL="CoreCLR player"; TAG="u7-" ;; *) BACKEND=mono; LABEL="Mono player"; TAG="" ;; esac

for strip in minimal high; do
  for variant in nope cfe; do
    name="$variant, $LABEL, managed stripping $strip"
    if ! "$HERE/build.sh" "$variant" "$BACKEND" "$strip" "$UNITY_VERSION" > "$L/build-$TAG$variant-$BACKEND-$strip.txt" 2>&1; then
      echo "$name: BUILD FAILED"; continue
    fi
    report="$L/smoke-$TAG$variant-$BACKEND-$strip.md"
    rm -f "$report"
    "$WORK/$variant/Build/$BACKEND-$strip/Bench.app/Contents/MacOS/Bench" -batchmode -nographics \
      -benchIters 1 -benchPasses 1 -benchOut "$report" -logFile "$L/smoke-$TAG$variant-$BACKEND-$strip.log" > /dev/null 2>&1 &
    pid=$!
    ( sleep 600; kill -9 "$pid" 2> /dev/null ) > /dev/null 2>&1 & watchdog=$!
    wait "$pid"; rc=$?
    pkill -P "$watchdog" 2> /dev/null; kill "$watchdog" 2> /dev/null; wait "$watchdog" 2> /dev/null
    if [ "$rc" = 0 ]; then
      echo "$name: ran every scenario (exit code 0, $(grep -c '| ok |' "$report") rows with a matching checksum)"
    else
      echo "$name: FAILED (exit code $rc)"
      grep -m1 'While running' "$report" 2> /dev/null | sed 's/^- /    /'
      grep 'Rethrow as' "$report" 2> /dev/null | tail -1 | sed 's/^/    /'
    fi
  done
done
