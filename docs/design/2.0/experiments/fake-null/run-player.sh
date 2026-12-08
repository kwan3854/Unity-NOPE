#!/usr/bin/env bash
# Usage: run-player.sh <unity-version> <mono|il2cpp|coreclr> <release|dev>
# Runs the probes in an already built player (build-player.sh). Output: work/raw/<u6|u7>-<backend>-<config>.tsv.
# No timing here: bench.sh runs the cost bench on the already built release players.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "$1"
BACKEND="$2"; CONFIG="$3"
LABEL="$MAJOR-$BACKEND-$CONFIG"
EXE="$WORK/builds/$BACKEND-$CONFIG/FakeNull.app/Contents/MacOS/FakeNull"
rm -f "$RAW/$LABEL.tsv" "$RAW/$LABEL.tsv.FAILED.txt"
preflight
run_with_timeout 900 "$EXE" -batchmode -nographics -fnOut "$RAW/$LABEL.tsv" -fnLabel "$LABEL" \
  -logFile "$LOGS/player-$LABEL.log" || echo "player exit code $?"
ls -la "$RAW/$LABEL.tsv"
