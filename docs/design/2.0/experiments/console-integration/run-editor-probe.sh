#!/usr/bin/env bash
# Runs the Editor probe (src/editor/ConsoleProbe.cs) in a project made by setup.sh.
#   usage: run-editor-probe.sh <unity-version> <project-name> <label> [batch|gui] [timeout-seconds]
# batch: -batchmode -nographics. gui: a normal Editor window (needed only if batch mode cannot do something);
# either way the probe exits the Editor by itself; the watchdog kills only the Editor this script started.
# Results: results/editor-<label>.tsv, results/editor-<label>-capture-cost.tsv (+ uptime before/after: Editor timings
# are an order of magnitude only), results/editor-<label>-detail.compact.txt (compact-detail.py; the full detail file,
# > 200 kB, is moved to work*/editor-<label>-detail.txt). This repository's path is replaced by <REPO>.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VERSION="$1"; NAME="$2"; LABEL="$3"; MODE="${4:-batch}"; TIMEOUT="${5:-1500}"
case "$VERSION" in 7000.*) WORK="$HERE/work-u7" ;; *) WORK="$HERE/work" ;; esac
UNITY="/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity"
P="$WORK/$NAME"; OUT="$HERE/results"; LOG="$WORK/editor-$LABEL.log"
REPO="$(cd "$HERE/../../../../.." && pwd)"
mkdir -p "$OUT"
ARGS=(-projectPath "$P" -executeMethod Probe.EditorSide.ConsoleProbe.Run -probeOut "$OUT" -probeLabel "$LABEL" -logFile "$LOG")
[ "$MODE" = batch ] && ARGS=(-batchmode -nographics "${ARGS[@]}")
echo "$(date +%H:%M:%S) start $VERSION $NAME $LABEL ($MODE)"
BEFORE="$(uptime)"
"$UNITY" "${ARGS[@]}" &
PID=$!
( sleep "$TIMEOUT"; if kill -0 "$PID" 2>/dev/null; then echo "watchdog: killing $PID" >&2; kill "$PID"; fi ) &
WD=$!
set +e; wait "$PID"; RC=$?; set -e
kill "$WD" 2>/dev/null || true
echo "$(date +%H:%M:%S) exit=$RC log=$LOG"
AFTER="$(uptime)"
if [ -f "$OUT/editor-$LABEL-capture-cost.tsv" ]; then
  printf 'uptime.before\t%s\nuptime.after\t%s\n' "$BEFORE" "$AFTER" >> "$OUT/editor-$LABEL-capture-cost.tsv"
fi
if [ -f "$OUT/editor-$LABEL-detail.txt" ]; then
  mv "$OUT/editor-$LABEL-detail.txt" "$WORK/editor-$LABEL-detail.txt"
  python3 -I "$HERE/compact-detail.py" "$WORK/editor-$LABEL-detail.txt" "$OUT/editor-$LABEL-detail.compact.txt" "$REPO"
fi
for f in "$OUT/editor-$LABEL.tsv" "$OUT/editor-$LABEL-capture-cost.tsv"; do
  [ -f "$f" ] && sed -i '' -e "s#$REPO#<REPO>#g" -e 's#/Users/bokken/build/output/unity/unity#<UNITY_SRC>#g' "$f"
done
grep -E 'error CS|ConsoleProbe (started|finished)|PROBE FAILED|Scripts have compiler errors' "$LOG" | head -40 || true
exit $RC
