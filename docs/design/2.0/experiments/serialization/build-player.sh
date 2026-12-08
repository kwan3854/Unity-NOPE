#!/usr/bin/env bash
# Builds one macOS arm64 player of the serialization check and runs it.
#   usage: build-player.sh <unity-version> <IL2CPP|CoreCLR> <Minimal|High>
# Run run-editor.sh for the same version first (it creates the project). Release (non-development) build,
# IL2CPP compiler configuration Release, code generation OptimizeSpeed. Unity 7 gets -releaseCodeOptimization
# (7000.0.0a23 otherwise compiles player scripts unoptimised in batch mode).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VER="$1"; BACKEND="$2"; STRIP="$3"
case "$VER" in 7000.*) P="$HERE/work-u7/$VER"; W="$HERE/work-u7"; EXTRA=(-releaseCodeOptimization) ;;
                    *) P="$HERE/work/$VER"; W="$HERE/work"; EXTRA=() ;; esac
UNITY="/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents/MacOS/Unity"
OUT="$HERE/results/$VER/player-$BACKEND-$STRIP"; LOGS="$W/logs-$VER"
APP="$P/Build/$BACKEND-$STRIP/SerProbe.app"
mkdir -p "$OUT" "$LOGS"
"$HERE/setup.sh" "$VER" > /dev/null
rm -rf "$P/Build/$BACKEND-$STRIP"

run_watched() { # timeout-seconds, command...
  local to="$1"; shift
  "$@" &
  local pid=$!
  ( sleep "$to"; if kill -0 "$pid" 2> /dev/null; then echo "WATCHDOG: killing $pid after $to s"; kill "$pid"; fi ) &
  local wd=$!
  set +e; wait "$pid"; local rc=$?; set -e
  kill "$wd" 2> /dev/null || true
  return "$rc"
}

set +e
run_watched 2400 "$UNITY" -batchmode -nographics -quit ${EXTRA[@]+"${EXTRA[@]}"} -projectPath "$P" \
  -executeMethod SerProbe.EditorProbe.BuildScript.Build -serBackend "$BACKEND" -serStrip "$STRIP" \
  -serBuildOut "$APP" -serReport "$OUT/build-report.txt" -logFile "$LOGS/build-$BACKEND-$STRIP.log"
echo "build exit $?"
set -e
cp "$P/Assets/PlayerGen/PlayerScene.unity" "$OUT/yaml-PlayerScene.unity.txt"
cp "$P/Assets/PlayerGen/PlayerSO.asset" "$OUT/yaml-PlayerSO.asset.txt"
set +e
run_watched 180 "$APP/Contents/MacOS/SerProbe" -batchmode -nographics -serOut "$OUT/player.tsv" \
  -logFile "$LOGS/player-$BACKEND-$STRIP.log"
echo "player exit $?"
set -e
grep -E "error|Error|Exception" "$LOGS/player-$BACKEND-$STRIP.log" | head -20 > "$OUT/player-log-errors.txt" || true
cat "$OUT/build-report.txt"
