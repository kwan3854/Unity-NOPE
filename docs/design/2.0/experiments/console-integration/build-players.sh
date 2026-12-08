#!/usr/bin/env bash
# Builds and runs the player probe (src/player/PlayerProbe.cs) in a project made by setup.sh.
#   usage: build-players.sh <unity-version> <project-name> <backend: il2cpp|coreclr> [build|run|both]
# Two players per backend: release (BuildOptions.None) and development (BuildOptions.Development).
# Unity 7 builds always get -releaseCodeOptimization (otherwise a23 compiles the player's C# unoptimized).
# Each player is run three times; the probe interleaves its own passes. These runs are for the correctness part (what
# Player.log gets); their timing sections are valid only on a quiet machine: use time-players.sh for timings. Results:
#   results/player-<ver>-<backend>-<rel|dev>-run<N>.tsv  probe output
#   results/player-<ver>-<backend>-<rel|dev>-entries.txt  the Player.log lines of the entries section
#   results/build-<ver>-<backend>-<rel|dev>.json          build settings
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VERSION="$1"; NAME="$2"; BACKEND="$3"; WHAT="${4:-both}"
case "$VERSION" in 7000.*) WORK="$HERE/work-u7"; EXTRA=(-releaseCodeOptimization); SHORT=u7 ;; *) WORK="$HERE/work"; EXTRA=(); SHORT=u6 ;; esac
UNITY="/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity"
P="$WORK/$NAME"; OUT="$HERE/results"; mkdir -p "$OUT" "$P/Build"

watch_run() { # timeout-seconds command...
  local t="$1"; shift
  "$@" & local pid=$!
  ( sleep "$t"; if kill -0 "$pid" 2>/dev/null; then echo "watchdog: killing $pid" >&2; kill "$pid"; fi ) & local wd=$!
  set +e; wait "$pid"; local rc=$?; set -e
  kill "$wd" 2>/dev/null || true
  return $rc
}

# Unity merges its default packages into a new project's manifest; put the lean one back (see setup.sh).
if ! cmp -s "$P/manifest.expected.json" "$P/Packages/manifest.json"; then
  cp "$P/manifest.expected.json" "$P/Packages/manifest.json"; rm -f "$P/Packages/packages-lock.json"
fi

for DEV in false true; do
  TAG="$SHORT-$BACKEND-$([ $DEV = true ] && echo dev || echo rel)"
  APP="$P/Build/$TAG/ConsoleProbe.app"
  if [ "$WHAT" != run ]; then
    rm -rf "$P/Build/$TAG"
    echo "$(date +%H:%M:%S) build $TAG"
    watch_run 2400 "$UNITY" -batchmode -nographics -quit ${EXTRA[@]+"${EXTRA[@]}"} -projectPath "$P" \
      -executeMethod Probe.EditorSide.BuildScript.Build -probeBackend "$BACKEND" -probeDev "$DEV" \
      -probeBuildOut "$APP" -probeReport "$OUT/build-$TAG.json" -logFile "$WORK/build-$TAG.log" \
      || { echo "BUILD FAILED $TAG, see $WORK/build-$TAG.log" >&2; grep -E 'error|Error' "$WORK/build-$TAG.log" | head -20 >&2; continue; }
    echo "$(date +%H:%M:%S) built $TAG"
  fi
  if [ "$WHAT" != build ]; then
    for N in 1 2 3; do
      LOG="$WORK/player-$TAG-run$N.log"
      echo "$(date +%H:%M:%S) run $TAG #$N"
      BEFORE="$(uptime)"
      watch_run 900 "$APP/Contents/MacOS/ConsoleProbe" -batchmode -nographics -logFile "$LOG" \
        -probeOut "$OUT/player-$TAG-run$N.tsv" > /dev/null 2>&1 || echo "player exit code $? ($TAG run $N)"
      printf 'uptime.before\t%s\nuptime.after\t%s\n' "$BEFORE" "$(uptime)" >> "$OUT/player-$TAG-run$N.tsv"
      if [ "$N" = 1 ]; then
        awk '/=== PROBE-ENTRIES-BEGIN/{on=1} on{print} /=== PROBE-ENTRIES-END StackTraceLogType.None/{exit}' "$LOG" > "$OUT/player-$TAG-entries.txt"
      fi
    done
  fi
done
