#!/usr/bin/env bash
# Usage: run-editor.sh <unity-version> <edit|play|playnodr>   (playnodr: play mode with domain reload disabled)
# Runs the probes in a batch-mode Editor: edit mode (executeMethod, no frames) or play mode (EnterPlaymode).
# Play mode also runs the cost bench (Editor numbers are for context only: Debug code, Editor runtime).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "$1"
MODE="$2"
LABEL="$MAJOR-editor-$MODE"
# Refresh the scripts (the generated assets stay).
cp "$HERE"/src/Runtime/*.cs "$PROJ/Assets/FakeNull/Runtime/"
cp "$HERE"/src/Editor/*.cs "$PROJ/Assets/FakeNull/Editor/"
rm -f "$RESULTS/$LABEL.tsv" "$RESULTS/$LABEL.tsv.FAILED.txt"
if [ "$MODE" = edit ]; then
  run_with_timeout 1200 "$UNITY" -batchmode -nographics -projectPath "$PROJ" \
    -executeMethod FakeNull.EditorTools.FakeNullEditor.RunEditMode \
    -fnOut "$RESULTS/$LABEL.tsv" -fnLabel "$LABEL" -logFile "$LOGS/$LABEL.log" || echo "exit code $?"
else
  METHOD=RunPlayMode; [ "$MODE" = playnodr ] && METHOD=RunPlayModeNoDomainReload
  run_with_timeout 1800 "$UNITY" -batchmode -nographics -projectPath "$PROJ" \
    -executeMethod "FakeNull.EditorTools.FakeNullEditor.$METHOD" \
    -fnOut "$RESULTS/$LABEL.tsv" -fnLabel "$LABEL" -fnBenchOut "$RESULTS/bench-$LABEL.tsv" -fnBenchPasses 2 -fnBenchSamples 7 -fnBenchOps 262144 \
    -logFile "$LOGS/$LABEL.log" || echo "exit code $?"
fi
ls -la "$RESULTS/$LABEL.tsv"
