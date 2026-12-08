#!/usr/bin/env bash
# Usage: player.sh <unity-version> <il2cpp|mono|coreclr> [tag]
# Builds a macOS arm64 player of the probe project laid out by run-editor.sh (release, not development, managed
# stripping Minimal, IL2CPP C++ configuration Release, code generation OptimizeSpeed; Unity 7 adds
# -releaseCodeOptimization) and runs it once: results/player-<version>-<backend>[-tag].tsv.
set -euo pipefail
. "$(cd "$(dirname "$0")" && pwd)/_common.sh" "$1"
BACKEND="$2"; TAG="${3:+-$3}"
APP="$PROJ/Build/$BACKEND$TAG/LangProbe.app"
LOG="$PROJ/Logs/build-$BACKEND$TAG.log"
OUT="$TOPIC/results/player-$UNITY_VERSION-$BACKEND$TAG.tsv"
rm -rf "$PROJ/Build/$BACKEND$TAG" "$OUT"
EXTRA=""; case "$UNITY_VERSION" in 7000.*) EXTRA="-releaseCodeOptimization";; esac
rc=0
run_unity 2400 "$LOG" $EXTRA -executeMethod LangProbe.EditorHost.LangProbeEditor.Build -langprobeBackend "$BACKEND" -langprobeApp "$APP" || rc=$?
grep -E 'LANGPROBE BUILD' "$LOG" || true
if [ "$rc" != 0 ] || [ ! -d "$APP" ]; then
  echo "BUILD FAILED ($rc): $LOG"
  grep -E 'error|Error|Exception' "$LOG" | grep -v -E 'PackageCache|^\s*$' | head -30 > "$TOPIC/results/build-errors-$UNITY_VERSION-$BACKEND$TAG.txt" || true
  exit 1
fi
EXE="$(find "$APP/Contents/MacOS" -type f -perm -u+x | head -1)"
echo "binary: $EXE ($(lipo -archs "$EXE"))"
"$EXE" -batchmode -nographics -langprobeOut "$OUT" -logFile "$PROJ/Logs/player-$BACKEND$TAG.log" &
pid=$!
( sleep 300; kill -0 "$pid" 2>/dev/null && { echo "WATCHDOG: killing player $pid"; kill "$pid"; } ) &
wd=$!
prc=0; wait "$pid" || prc=$?
kill "$wd" 2>/dev/null || true; wait "$wd" 2>/dev/null || true
echo "player exit=$prc"
tail -3 "$OUT" || echo "no output: $PROJ/Logs/player-$BACKEND$TAG.log"
