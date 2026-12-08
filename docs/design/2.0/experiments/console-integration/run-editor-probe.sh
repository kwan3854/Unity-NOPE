#!/usr/bin/env bash
# Runs the Editor probe (src/editor/ConsoleProbe.cs) in a project made by setup.sh.
#   usage: run-editor-probe.sh <unity-version> <project-name> <label> [batch|gui] [timeout-seconds]
# batch: -batchmode -nographics. gui: a normal Editor window (needed only if batch mode cannot do something);
# either way the probe exits the Editor by itself; the watchdog kills only the Editor this script started.
# Results: results/editor-<label>.tsv, results/editor-<label>-detail.txt, results/editor-<label>-capture-cost.tsv
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VERSION="$1"; NAME="$2"; LABEL="$3"; MODE="${4:-batch}"; TIMEOUT="${5:-1500}"
case "$VERSION" in 7000.*) WORK="$HERE/work-u7" ;; *) WORK="$HERE/work" ;; esac
UNITY="/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity"
P="$WORK/$NAME"; OUT="$HERE/results"; LOG="$WORK/editor-$LABEL.log"
mkdir -p "$OUT"
ARGS=(-projectPath "$P" -executeMethod Probe.EditorSide.ConsoleProbe.Run -probeOut "$OUT" -probeLabel "$LABEL" -logFile "$LOG")
[ "$MODE" = batch ] && ARGS=(-batchmode -nographics "${ARGS[@]}")
echo "$(date +%H:%M:%S) start $VERSION $NAME $LABEL ($MODE)"
"$UNITY" "${ARGS[@]}" &
PID=$!
( sleep "$TIMEOUT"; if kill -0 "$PID" 2>/dev/null; then echo "watchdog: killing $PID" >&2; kill "$PID"; fi ) &
WD=$!
set +e; wait "$PID"; RC=$?; set -e
kill "$WD" 2>/dev/null || true
echo "$(date +%H:%M:%S) exit=$RC log=$LOG"
grep -E 'error CS|ConsoleProbe (started|finished)|PROBE FAILED|Scripts have compiler errors' "$LOG" | head -40 || true
exit $RC
