#!/usr/bin/env bash
# Usage: run-player.sh <unity-version> <mono|il2cpp|coreclr> <release|dev> [bench]
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "$1"
BACKEND="$2"; CONFIG="$3"; BENCH="${4:-}"
LABEL="$MAJOR-$BACKEND-$CONFIG"
EXE="$WORK/builds/$BACKEND-$CONFIG/FakeNull.app/Contents/MacOS/FakeNull"
rm -f "$RESULTS/$LABEL.tsv" "$RESULTS/$LABEL.tsv.FAILED.txt"
ARGS=(-batchmode -nographics -fnOut "$RESULTS/$LABEL.tsv" -fnLabel "$LABEL" -logFile "$LOGS/player-$LABEL.log")
if [ "$BENCH" = bench ]; then ARGS+=(-fnBenchOut "$RESULTS/bench-$LABEL.tsv"); fi
run_with_timeout 900 "$EXE" "${ARGS[@]}" || echo "player exit code $?"
ls -la "$RESULTS/$LABEL.tsv"
