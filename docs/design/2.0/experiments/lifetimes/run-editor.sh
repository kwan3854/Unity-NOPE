#!/usr/bin/env bash
# Usage: run-editor.sh <unity-version> [label]
# Runs the Editor driver (three play sessions, domain reload on, off, off) in a batch-mode Editor.
# Raw log: results/editor-<version>[-label].tsv; Unity's own log: work*/editor-<label>.log
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
LABEL="${2:-run1}"
"$HERE/setup.sh" "$UNITY_VERSION"
OUT="$RESULTS/editor-$UNITY_VERSION-$LABEL.tsv"
rm -f "$OUT"
start=$(date +%s)
rc=0
run_with_watchdog 2400 "$UNITY" -batchmode -nographics -projectPath "$P" \
  -executeMethod Lifetimes.EditorSide.Driver.Start -lifetimesLog "$OUT" -logFile "$WORK/editor-$LABEL.log" || rc=$?
echo "editor $UNITY_VERSION $LABEL exit=$rc seconds=$(( $(date +%s) - start ))" | tee "$RESULTS/editor-$UNITY_VERSION-$LABEL.exit.txt"
