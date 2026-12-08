#!/usr/bin/env bash
# Usage: run-player.sh <unity-version> <il2cpp|mono|coreclr> [label] [extra player args...]
# Runs the built player with -batchmode -nographics; it runs every probe group and ends with Application.Quit().
# A windowed run (-screen-fullscreen 0 -screen-width 320 -screen-height 240) hung at frame 3 with the main thread in a
# semaphore wait inside the player loop while the display was idle (results/failed/); pass those args as extra args to
# try again with a window.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
BACKEND="$2"; LABEL="${3:-run1}"; shift 3 || true
EXE="$WORK/build-$BACKEND/Lifetimes.app/Contents/MacOS/Lifetimes"
OUT="$RESULTS/player-$UNITY_VERSION-$BACKEND-$LABEL.tsv"
rm -f "$OUT"
start=$(date +%s)
rc=0
run_with_watchdog 240 "$EXE" -batchmode -nographics "$@" \
  -lifetimesLog "$OUT" -logFile "$WORK/player-$BACKEND-$LABEL.log" || rc=$?
echo "player $UNITY_VERSION $BACKEND $LABEL args=[$*] exit=$rc seconds=$(( $(date +%s) - start ))" | tee "$RESULTS/player-$UNITY_VERSION-$BACKEND-$LABEL.exit.txt"
