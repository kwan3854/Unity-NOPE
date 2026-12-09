#!/usr/bin/env bash
# Builds one macOS arm64 release player of the exception-cost benchmark.
# Usage: build.sh <unity-version> <backend: il2cpp|mono|coreclr> [codegen: speed|size]   (codegen: IL2CPP only)
#   build.sh 6000.0.85f2 il2cpp          -> work/u6000.0.85f2/Build/6000.0.85f2-il2cpp-speed/Bench.app
#   build.sh 6000.0.85f2 mono            -> work/u6000.0.85f2/Build/6000.0.85f2-mono/Bench.app
#   build.sh 7000.0.0a23 il2cpp          -> work-u7/u7000.0.0a23/Build/7000.0.0a23-il2cpp-speed/Bench.app
#   build.sh 7000.0.0a23 coreclr         -> work-u7/u7000.0.0a23/Build/7000.0.0a23-coreclr/Bench.app
# One throwaway project per editor version (Unity 6 and 7 must not share a Library folder); builds of the same
# editor version must run one after the other. Mono exists up to Unity 6.x, CoreCLR from Unity 7.
# Environment: BUILD_TIMEOUT (seconds, default 1800) kills the editor this script started when exceeded.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VER="${1:?unity version}"; BACKEND="${2:?backend}"; CODEGEN="${3:-speed}"
UNITY="/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents/MacOS/Unity"
[ -x "$UNITY" ] || { echo "no editor at $UNITY" >&2; exit 2; }
case "$BACKEND" in il2cpp|mono|coreclr) ;; *) echo "backend must be il2cpp, mono or coreclr" >&2; exit 2 ;; esac
case "$CODEGEN" in speed|size) ;; *) echo "codegen must be speed or size" >&2; exit 2 ;; esac
case "$VER" in
  7000.*) WORKROOT="$HERE/work-u7"; UNITASK="2.5.11" ;;   # UniTask 2.5.10 does not compile on Unity 7
  *)      WORKROOT="$HERE/work";    UNITASK="2.5.10" ;;
esac
TARGET="$VER-$BACKEND"; [ "$BACKEND" = il2cpp ] && TARGET="$TARGET-$CODEGEN"
PROJ="$WORKROOT/u$VER"
OUT="$PROJ/Build/$TARGET"
TIMEOUT="${BUILD_TIMEOUT:-1800}"

# ---- project ----
mkdir -p "$PROJ/Assets/Bench" "$PROJ/Assets/Editor" "$PROJ/Packages" "$PROJ/Build"
rsync -a --delete --exclude '*.meta' --exclude '*.asmdef' "$HERE/src/Bench/" "$PROJ/Assets/Bench/"
rsync -a --delete --exclude '*.meta' --exclude '*.asmdef' "$HERE/src/Editor/" "$PROJ/Assets/Editor/"
write_if_changed() { # <file> <content>
  if [ ! -f "$1" ] || [ "$(cat "$1")" != "$2" ]; then printf '%s\n' "$2" > "$1"; fi
}
write_if_changed "$PROJ/Assets/Bench/ExceptionCost.asmdef" '{
  "name": "ExceptionCost",
  "rootNamespace": "ExceptionCost",
  "references": [ "UniTask" ],
  "autoReferenced": true
}'
write_if_changed "$PROJ/Assets/Editor/ExceptionCost.Editor.asmdef" '{
  "name": "ExceptionCost.Editor",
  "references": [],
  "includePlatforms": [ "Editor" ]
}'
# Written once: Unity merges its default package set into the manifest the first time it opens the folder.
if [ ! -f "$PROJ/Packages/manifest.json" ]; then
  cat > "$PROJ/Packages/manifest.json" <<JSON
{
  "dependencies": {
    "com.cysharp.unitask": "$UNITASK"
  },
  "scopedRegistries": [
    {
      "name": "package.openupm.com",
      "url": "https://package.openupm.com",
      "scopes": [ "com.cysharp.unitask" ]
    }
  ]
}
JSON
fi

# ---- build, with a watchdog on the editor this script starts ----
LOCK="$PROJ.build-lock"
mkdir "$LOCK" 2> /dev/null || { echo "another build of $PROJ is running (remove $LOCK if not)" >&2; exit 3; }
trap 'rmdir "$LOCK" 2> /dev/null || true' EXIT
rm -rf "$OUT"; mkdir -p "$OUT"
# -releaseCodeOptimization: Unity 7000.0.0a23 batch builds otherwise compile the player's C# unoptimized.
FLAGS="-batchmode -nographics -releaseCodeOptimization"
echo "$(date +%H:%M:%S) building $TARGET (log: $OUT.log)"
set +e
# shellcheck disable=SC2086
"$UNITY" $FLAGS -projectPath "$PROJ" -executeMethod ExceptionCost.BuildScript.Build \
  -benchBackend "$BACKEND" -benchCodegen "$CODEGEN" -benchUniTask "$UNITASK" -benchFlags "$FLAGS" \
  -benchOut "$OUT/Bench.app" -benchReport "$OUT/report.json" -logFile "$OUT.log" > /dev/null 2>&1 &
PID=$!
(
  waited=0
  while kill -0 "$PID" 2> /dev/null; do
    sleep 5; waited=$((waited + 5))
    if [ "$waited" -ge "$TIMEOUT" ]; then echo "watchdog: killing editor $PID after ${TIMEOUT}s" >&2; kill -9 "$PID" 2> /dev/null; fi
  done
) &
WD=$!
wait "$PID"; RC=$?
wait "$WD" 2> /dev/null
set -e
echo "$(date +%H:%M:%S) editor exit code $RC"
if [ "$RC" != 0 ] || [ ! -d "$OUT/Bench.app" ]; then
  echo "BUILD FAILED: $TARGET, see $OUT.log" >&2
  grep -E 'error CS|Error|BUILD FAILED|Exception' "$OUT.log" | head -20 >&2 || true
  exit 1
fi

# ---- record what was built (small text, committed) ----
mkdir -p "$HERE/results/builds"
{
  cat "$OUT/report.json"
  if [ "$BACKEND" = il2cpp ]; then
    echo "GameAssembly.dylib: $(stat -f %z "$OUT/Bench.app/Contents/Frameworks/GameAssembly.dylib") bytes, $(lipo -archs "$OUT/Bench.app/Contents/Frameworks/GameAssembly.dylib")"
  fi
  echo "Bench executable: $(lipo -archs "$OUT/Bench.app/Contents/MacOS/Bench")"
  echo "UniTask resolved: $(grep -o '"com.cysharp.unitask": *"[^"]*"' "$PROJ/Packages/manifest.json")"
} > "$HERE/results/builds/$TARGET.txt"
cat "$HERE/results/builds/$TARGET.txt"

# IL2CPP: write the evidence (generated C++ of the rows, machine code of S1, results/il2cpp-codegen-<target>.txt),
# then drop the roughly 1 GB that Unity keeps next to the player (all generated C++ and the dSYM; set
# KEEP_IL2CPP_OUTPUT=1 to keep them): the disk of the build machine is shared.
if [ "$BACKEND" = il2cpp ]; then
  "$HERE/inspect-il2cpp.sh" "$TARGET"
  if [ "${KEEP_IL2CPP_OUTPUT:-0}" != 1 ]; then
    find "$OUT/Bench_BackUpThisFolder_ButDontShipItWithYourGame/il2cppOutput" -type f ! -name 'ExceptionCost.cpp' -delete 2> /dev/null || true
    rm -rf "$OUT/Bench_BackUpThisFolder_ButDontShipItWithYourGame/GameAssembly.dSYM"
  fi
fi
