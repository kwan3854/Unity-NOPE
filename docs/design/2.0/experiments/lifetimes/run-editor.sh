#!/usr/bin/env bash
# Usage: run-editor.sh <unity-version> [label]
# Runs the Editor driver (four play sessions: domain reload on, on, off, off) in a batch-mode Editor.
# Full log: work/raw/editor-<version>-<label>.tsv (about 380 kB, git-ignored); then run `python3 summarize.py --compact`
# to write results/editor-<version>-<label>.compact.tsv. Unity's own log: work*/editor-<label>.log
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
LABEL="${2:-run1}"
preflight_unity || exit 2
"$HERE/setup.sh" "$UNITY_VERSION"
mkdir -p "$RAW"
OUT="$RAW/editor-$UNITY_VERSION-$LABEL.tsv"
rm -f "$OUT"
start=$(date +%s)
rc=0
run_with_watchdog 2400 "$UNITY" -batchmode -nographics -projectPath "$P" \
  -executeMethod Lifetimes.EditorSide.Driver.Start -lifetimesLog "$OUT" -logFile "$WORK/editor-$LABEL.log" || rc=$?
echo "editor $UNITY_VERSION $LABEL exit=$rc seconds=$(( $(date +%s) - start ))" | tee "$RESULTS/editor-$UNITY_VERSION-$LABEL.exit.txt"
