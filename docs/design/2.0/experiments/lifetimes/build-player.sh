#!/usr/bin/env bash
# Usage: build-player.sh <unity-version> <il2cpp|mono|coreclr>
# Non-development macOS arm64 player; -releaseCodeOptimization (Unity 7000.0.0a23 otherwise compiles player C# unoptimized).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
BACKEND="$2"
"$HERE/setup.sh" "$UNITY_VERSION"
APP="$WORK/build-$BACKEND/Lifetimes.app"
rm -rf "$WORK/build-$BACKEND"
mkdir -p "$WORK/build-$BACKEND"
# The disk is shared with other agents' builds: refuse to start below 6 GB free for IL2CPP (it writes about 2 GB into
# Library/Bee) and below 3 GB for Mono / CoreCLR.
need_kb=6000000; [ "${2:-}" = il2cpp ] || need_kb=3000000
free_kb=$(df -k "$WORK" | awk 'NR==2 {print $4}')
if [ "$free_kb" -lt "$need_kb" ]; then echo "not enough free disk space: $((free_kb / 1024)) MB" >&2; exit 2; fi
start=$(date +%s)
rc=0
run_with_watchdog 2400 "$UNITY" -batchmode -nographics -releaseCodeOptimization -projectPath "$P" \
  -executeMethod Lifetimes.EditorSide.BuildScript.Build -lifetimesBackend "$BACKEND" -lifetimesOut "$APP" \
  -logFile "$WORK/build-$BACKEND.log" || rc=$?
echo "build $UNITY_VERSION $BACKEND exit=$rc seconds=$(( $(date +%s) - start ))"
# IL2CPP debug information next to the app: not needed to run the player.
rm -rf "$WORK/build-$BACKEND/Lifetimes_BackUpThisFolder_ButDontShipItWithYourGame"
cat "$APP.build.txt" 2> /dev/null | tee "$RESULTS/player-$UNITY_VERSION-$BACKEND.build.txt" || true
exit "$rc"
