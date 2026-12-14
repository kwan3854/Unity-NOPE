#!/usr/bin/env bash
# Usage: build.sh <variant: base|nope|cfe|both> <backend: il2cpp|mono|coreclr> <strip: disabled|minimal|high> [unity-version]
# Builds a macOS arm64 player. mono exists up to Unity 6.x, coreclr from Unity 7.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VARIANT="$1"; BACKEND="$2"; STRIP="$3"
. "$HERE/_common.sh" "${4:-}"
P="$WORK/$VARIANT"
OUT="$P/Build/$BACKEND-$STRIP"

# The throwaway projects reference the NOPE package by path. Unity 7 writes "<name>.gen.csproj" and
# "<name>.Analyzers.gen.props" next to the assembly definition of such a package, and a Unity 6 editor that sees
# those files later adds a .meta for each. None belongs in Packages/Unity-NOPE: remove them whenever this script ends.
REPO="$(cd "$HERE/../../../../.." && pwd)"
trap 'find "$REPO/Packages/Unity-NOPE" -type f \( -name "*.gen.csproj*" -o -name "*.Analyzers.gen.props*" \) -delete 2> /dev/null || true' EXIT

case "$VARIANT" in
  base) DEFINES="NOPE_UNITASK" ;;
  nope) DEFINES="NOPE_UNITASK;BENCH_NOPE" ;;
  cfe)  DEFINES="NOPE_UNITASK;BENCH_CFE$EXTRA_CFE_DEFINES" ;;
  # "both" also compiles NOPE's second backend (NOPE_AWAITABLE) and the Awaitable rows. The size comparison
  # uses base / nope / cfe, where NOPE is compiled with the UniTask backend only.
  both) DEFINES="NOPE_UNITASK;NOPE_AWAITABLE;BENCH_NOPE;BENCH_CFE;BENCH_PROTO;BENCH_STATE;BENCH_AWAITABLE$EXTRA_CFE_DEFINES" ;;
esac

build_once() {
  rm -rf "$OUT"; mkdir -p "$P/Build"
  # -releaseCodeOptimization: Unity 7.0.0a23 otherwise compiles the player's scripts unoptimized (see README).
  "$UNITY" -batchmode -nographics -releaseCodeOptimization -projectPath "$P" \
    -executeMethod PositioningBench.BuildScript.Build \
    -benchBackend "$BACKEND" -benchStrip "$STRIP" -benchDefines "$DEFINES" \
    -benchOut "$OUT/Bench.app" -benchReport "$OUT/report.json" \
    -logFile "$OUT.log" || { echo "BUILD FAILED, see $OUT.log" >&2; exit 1; }
}

DYLIB="$OUT/Bench.app/Contents/Frameworks/GameAssembly.dylib"
build_once
# A folder that Unity opens for the first time becomes a new project: default packages are merged into the
# manifest and the first player can come out universal (x64 + arm64). Restore the lean manifest and build again.
REBUILD=0
if ! cmp -s "$P/manifest.expected.json" "$P/Packages/manifest.json"; then
  cp "$P/manifest.expected.json" "$P/Packages/manifest.json"; rm -f "$P/Packages/packages-lock.json"; REBUILD=1
fi
if [ "$BACKEND" = il2cpp ] && [ "$(lipo -archs "$DYLIB")" != "arm64" ]; then REBUILD=1; fi
if [ "$REBUILD" = 1 ]; then build_once; fi
cmp -s "$P/manifest.expected.json" "$P/Packages/manifest.json" || { echo "manifest changed again: $P/Packages/manifest.json" >&2; exit 1; }

cat "$OUT/report.json"
if [ "$BACKEND" = il2cpp ]; then
  echo "GameAssembly.dylib bytes: $(stat -f %z "$DYLIB") ($(lipo -archs "$DYLIB"))"
else
  du -sk "$OUT/Bench.app" | awk '{print "Bench.app KB: " $1}'
fi
