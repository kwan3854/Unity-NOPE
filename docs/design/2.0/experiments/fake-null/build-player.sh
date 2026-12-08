#!/usr/bin/env bash
# Usage: build-player.sh <unity-version> <mono|il2cpp|coreclr> <release|dev>
# Builds the macOS arm64 player into work*/builds/<backend>-<config>/FakeNull.app (Mono exists up to Unity 6.x,
# CoreCLR from Unity 7); copies the build report to results/build-*.json. -releaseCodeOptimization asks for optimized
# script compilation (the release players report Assembly-CSharp optimized; dev players do not).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "$1"
BACKEND="$2"; CONFIG="$3"
DEV=0; [ "$CONFIG" = dev ] && DEV=1
OUT="$WORK/builds/$BACKEND-$CONFIG"
cp "$HERE"/src/Runtime/*.cs "$PROJ/Assets/FakeNull/Runtime/"
cp "$HERE"/src/Editor/*.cs "$PROJ/Assets/FakeNull/Editor/"
rm -rf "$OUT"; mkdir -p "$OUT"
build_once() {
  preflight || return 1
  run_with_timeout 2400 "$UNITY" -batchmode -nographics -releaseCodeOptimization -projectPath "$PROJ" \
    -executeMethod FakeNull.EditorTools.FakeNullEditor.BuildPlayer \
    -fnBackend "$BACKEND" -fnDev "$DEV" -fnBuildOut "$OUT/FakeNull.app" -fnReport "$OUT/report.json" \
    -logFile "$LOGS/build-$BACKEND-$CONFIG.log"
}
build_once || { echo "BUILD FAILED ($MAJOR $BACKEND $CONFIG), see $LOGS/build-$BACKEND-$CONFIG.log" >&2; exit 1; }
EXE="$OUT/FakeNull.app/Contents/MacOS/FakeNull"
ARCHS="$(lipo -archs "$EXE" 2>/dev/null || echo '?')"
if [ "$BACKEND" = il2cpp ]; then ARCHS="$ARCHS / GameAssembly: $(lipo -archs "$OUT/FakeNull.app/Contents/Frameworks/GameAssembly.dylib" 2>/dev/null || echo '?')"; fi
echo "archs: $ARCHS" | tee "$OUT/archs.txt"
cp "$OUT/report.json" "$RESULTS/build-$MAJOR-$BACKEND-$CONFIG.json"
echo "$ARCHS" > "$RESULTS/build-$MAJOR-$BACKEND-$CONFIG.archs.txt"
cat "$OUT/report.json"
