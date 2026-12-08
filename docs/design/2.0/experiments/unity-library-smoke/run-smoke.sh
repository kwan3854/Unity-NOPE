#!/usr/bin/env bash
# Builds and runs Unity 6 (6000.0.85f2) and Unity 7 (7000.0.0a23) smoke players for .NET result/option libraries.
# Usage:
#   ./run-smoke.sh <profile: u6|u7|u7-langext4> <backend: mono|il2cpp|coreclr> <strip: minimal|high> [lib1 lib2 ...]
# Examples:
#   ./run-smoke.sh u6 mono minimal
#   ./run-smoke.sh u6 il2cpp high
#   ./run-smoke.sh u7 coreclr minimal
#   ./run-smoke.sh u7 il2cpp high
#   ./run-smoke.sh u7-langext4 il2cpp minimal
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
PROFILE="$1"; BACKEND="$2"; STRIP="$3"
shift 3

case "$PROFILE" in
  u6)
    UNITY_VERSION="6000.0.85f2"
    LIBS_PROFILE="unity6"
    DEFAULT_LIBS=(CFE LangExt4 OneOf ErrorOr FluentResults Ardalis DotNext3 Optional)
    ;;
  u7)
    UNITY_VERSION="7000.0.0a23"
    LIBS_PROFILE="unity7"
    DEFAULT_LIBS=(CFE LangExt5 OneOf ErrorOr FluentResults Ardalis DotNext Optional)
    ;;
  u7-langext4)
    UNITY_VERSION="7000.0.0a23"
    LIBS_PROFILE="unity7"
    DEFAULT_LIBS=(LangExt4)
    ;;
  *)
    echo "Unknown profile: $PROFILE (expected u6, u7, u7-langext4)" >&2; exit 2 ;;
esac

if [ $# -gt 0 ]; then
  LIBS=("$@")
  TAG="$PROFILE-$(IFS=-; echo "${LIBS[*]}")"
else
  LIBS=("${DEFAULT_LIBS[@]}")
  TAG="$PROFILE"
fi

UNITY="/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity"
if [ ! -x "$UNITY" ]; then
  echo "Unity not found: $UNITY" >&2; exit 1
fi

FREE_GB=$(df -k ~ | awk 'NR==2 {print int($4/1024/1024)}')
if [ "$FREE_GB" -lt 25 ]; then
  echo "Refusing Unity build: only ${FREE_GB} GB free (< 25 GB minimum)" >&2; exit 1
fi

P="$HERE/work/proj-$TAG"
OUT="$P/Build/$BACKEND-$STRIP"
RESULTS="$HERE/results"
mkdir -p "$RESULTS"

# Stage fresh Assets and lean manifest
rm -rf "$P/Assets" "$P/Packages/manifest.json" "$P/Packages/packages-lock.json"
mkdir -p "$P/Assets/Editor" "$P/Assets/SmokeCore" "$P/Assets/SmokeRunner" "$P/Assets/Plugins" "$P/Assets/Libs" "$P/Packages"

cp "$HERE/template/Assets/Editor/"* "$P/Assets/Editor/"
cp "$HERE/template/Assets/SmokeCore/"* "$P/Assets/SmokeCore/"
cp "$HERE/template/Assets/SmokeRunner/"* "$P/Assets/SmokeRunner/"

# Copy shared _deps only for the libraries being tested, omitting Microsoft.CSharp.dll which Unity 6 already ships
# in unity-4.8-api and NetStandard/EditorExtensions (including it causes CS1703 duplicate assembly identity).
for dep in "$HERE/work/libs/$LIBS_PROFILE/_deps/"*.dll; do
  [ -f "$dep" ] || continue
  [ "$(basename "$dep")" = "Microsoft.CSharp.dll" ] && continue
  cp "$dep" "$P/Assets/Plugins/"
done

for lib in "${LIBS[@]}"; do
  cp "$HERE/work/libs/$LIBS_PROFILE/$lib/"*.dll "$P/Assets/Plugins/"
  mkdir -p "$P/Assets/Libs/$lib"
  cp "$HERE/template/Assets/Libs/$lib/"*.cs "$P/Assets/Libs/$lib/"
done

cat > "$P/manifest.expected.json" <<'JSON'
{
  "dependencies": {}
}
JSON
cp "$P/manifest.expected.json" "$P/Packages/manifest.json"

build_once() {
  rm -rf "$OUT"
  mkdir -p "$P/Build"
  "$UNITY" -batchmode -nographics -releaseCodeOptimization -projectPath "$P" \
    -executeMethod Smoke.BuildScript.Build \
    -smokeBackend "$BACKEND" -smokeStrip "$STRIP" \
    -smokeOut "$OUT/Smoke.app" -smokeReport "$OUT/report.json" \
    -logFile "$OUT.build.log"
}

echo "=== Building $TAG ($UNITY_VERSION $BACKEND strip=$STRIP) ==="
if ! build_once; then
  echo "BUILD FAILED: see $OUT.build.log" >&2
  cp "$OUT.build.log" "$RESULTS/$TAG-$BACKEND-$STRIP.build.log"
  exit 1
fi

# Unity merges default packages on first project open; restore lean manifest if changed
if ! cmp -s "$P/manifest.expected.json" "$P/Packages/manifest.json"; then
  cp "$P/manifest.expected.json" "$P/Packages/manifest.json"
  rm -f "$P/Packages/packages-lock.json"
fi

REPORT_OUT="$RESULTS/$TAG-$BACKEND-$STRIP.tsv"
rm -f "$REPORT_OUT"
BIN="$OUT/Smoke.app/Contents/MacOS/LibrarySmoke"
if [ ! -x "$BIN" ]; then
  BIN="$(find "$OUT/Smoke.app/Contents/MacOS" -maxdepth 1 -type f -perm +111 | head -1)"
fi

echo "=== Running $BIN ==="
"$BIN" -batchmode -nographics -smokeOut "$REPORT_OUT" -smokeStepTimeout 10 -logFile "$OUT.player.log" &
PID=$!
( sleep 90; kill -9 "$PID" 2>/dev/null || true ) >/dev/null 2>&1 &
WDOG=$!
set +e
wait "$PID"
RC=$?
set -e
kill "$WDOG" 2>/dev/null || true
# Kill child sleep of watchdog if still alive
pkill -P "$WDOG" 2>/dev/null || true

echo "Exit code: $RC"
if [ -f "$REPORT_OUT" ]; then
  cat "$REPORT_OUT"
  rm -rf "$OUT"
else
  echo "NO OUTPUT FILE ($REPORT_OUT); tail of player log:" >&2
  tail -n 40 "$OUT.player.log" >&2 || true
  exit 1
fi
