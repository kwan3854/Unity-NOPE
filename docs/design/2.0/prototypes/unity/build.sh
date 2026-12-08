#!/usr/bin/env bash
# Builds one macOS arm64 release player of the synthesis prototypes.
# Usage: build.sh <unity-version> <backend: il2cpp|coreclr|mono> <variant> [stripping: minimal|high]
#   variant bench      every prototype assembly + CFE + the benchmark and correctness runner (src/Bench)
#   variant plain      code-size baseline: the "boot the profile" feature with no library (src/Size/plain)
#   variant guard      + Nope.Core, Nope.Unity, Nope.UniTask; the feature in the Guard style
#   variant railway    guard + Nope.Railway; the feature as one fluent chain
#   variant companion  + CSharpFunctionalExtensions 3.7.0 (OpenUPM) + the NOPE bridge and Error struct; CFE style
# Examples:
#   build.sh 6000.0.85f2 il2cpp bench      -> work/6000.0.85f2-il2cpp-bench-minimal/Build/Bench.app (kept for run.sh)
#   build.sh 7000.0.0a23 il2cpp guard      -> results/size/7000.0.0a23-il2cpp-guard-minimal.txt (project deleted)
# One throwaway project (so one clean Library) per editor, backend, variant and stripping level.
# Size variants: after the build the section sizes are recorded, the player runs the feature once, and the whole
# project is deleted. Bench variant: the Library and the IL2CPP intermediates are deleted, the player is kept.
# Environment: BUILD_TIMEOUT (seconds, default 2400); KEEP_PROJECT=1 keeps everything (for debugging);
#              MIN_FREE_GB (default 25); MAX_UNITY (default 1: other Unity editors allowed to be running).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
PROTO="$(cd "$HERE/.." && pwd)"
VER="${1:?unity version}"; BACKEND="${2:?backend}"; VARIANT="${3:?variant}"; STRIP="${4:-minimal}"
UNITY="/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents/MacOS/Unity"
[ -x "$UNITY" ] || { echo "no editor at $UNITY" >&2; exit 2; }
case "$BACKEND" in il2cpp|mono|coreclr) ;; *) echo "backend must be il2cpp, mono or coreclr" >&2; exit 2 ;; esac
case "$VARIANT" in bench|plain|guard|railway|companion) ;; *) echo "unknown variant $VARIANT" >&2; exit 2 ;; esac
case "$STRIP" in minimal|low|medium|high) ;; *) echo "unknown stripping $STRIP" >&2; exit 2 ;; esac
case "$VER" in
  7000.*) UNITASK="2.5.11" ;;   # UniTask 2.5.10 does not compile on Unity 7
  *)      UNITASK="2.5.10" ;;
esac
TARGET="$VER-$BACKEND-$VARIANT-$STRIP"
PROJ="$HERE/work/$TARGET"
OUT="$PROJ/Build"
TIMEOUT="${BUILD_TIMEOUT:-2400}"
MIN_FREE_GB="${MIN_FREE_GB:-25}"; MAX_UNITY="${MAX_UNITY:-1}"

# ---- shared machine: disk and editor count ----
free_gb() { df -g "$HOME" | awk 'NR == 2 {print $4}'; }
editors() { { pgrep -fl '^/Applications/Unity/Hub/Editor/[^ ]*/Unity.app/Contents/MacOS/Unity' || true; } | grep -v AssetImportWorker | wc -l | tr -d ' '; }
[ "$(free_gb)" -ge "$MIN_FREE_GB" ] || { echo "less than ${MIN_FREE_GB} GB free on $HOME: not building" >&2; exit 5; }
if [ "$(editors)" -gt "$MAX_UNITY" ]; then
  echo "$(editors) Unity editors are running (allowed besides this build: $MAX_UNITY): not building" >&2; exit 6
fi

# ---- project ----
if [ "${REUSE:-0}" = 1 ]; then rm -rf "$PROJ/Assets" "$PROJ/Build"; else rm -rf "$PROJ"; fi   # REUSE=1: keep the Library while fixing compile errors
mkdir -p "$PROJ/Assets/Editor" "$PROJ/Assets/Resources" "$PROJ/Assets/StreamingAssets" "$PROJ/Packages" "$OUT"
asm() { # <dir under Assets> <asmdef json> <source dir or file>...
  local dir="$PROJ/Assets/$1" json="$2"; shift 2
  mkdir -p "$dir"
  for src in "$@"; do
    if [ -d "$src" ]; then cp "$src"/*.cs "$dir/"; else cp "$src" "$dir/"; fi
  done
  printf '%s\n' "$json" > "$dir/$(basename "$dir").asmdef"
}
CFE_DLL='"overrideReferences": true, "precompiledReferences": [ "CSharpFunctionalExtensions.dll" ],'
with_core=0; with_railway=0; with_cfe=0
case "$VARIANT" in
  bench)     with_core=1; with_railway=1; with_cfe=1 ;;
  guard)     with_core=1 ;;
  railway)   with_core=1; with_railway=1 ;;
  companion) with_cfe=1 ;;
esac
if [ $with_core = 1 ]; then
  asm Nope.Core    '{ "name": "Nope.Core", "references": [], "autoReferenced": false }' "$PROTO/src/Nope.Core"
  asm Nope.Unity   '{ "name": "Nope.Unity", "references": [ "Nope.Core" ], "autoReferenced": false }' "$PROTO/src/Nope.Unity"
  asm Nope.UniTask '{ "name": "Nope.UniTask", "references": [ "Nope.Core", "UniTask" ], "autoReferenced": false }' "$PROTO/src/Nope.UniTask"
fi
if [ $with_railway = 1 ]; then
  asm Nope.Railway '{ "name": "Nope.Railway", "references": [ "Nope.Core", "UniTask" ], "autoReferenced": false }' "$PROTO/src/Nope.Railway"
fi
if [ $with_cfe = 1 ]; then
  if [ $with_core = 1 ]; then
    asm Nope.Cfe "{ \"name\": \"Nope.Cfe\", \"references\": [ \"Nope.Core\", \"UniTask\" ], $CFE_DLL \"autoReferenced\": false }" "$PROTO/src/Nope.Cfe"
  else
    # The Companion package owns no Result and no Maybe: it ships the Error struct and the bridge only.
    asm Nope.Cfe "{ \"name\": \"Nope.Cfe\", \"references\": [ \"UniTask\" ], $CFE_DLL \"autoReferenced\": false }" "$PROTO/src/Nope.Cfe" "$PROTO/src/Nope.Core/Error.cs"
  fi
fi
case "$VARIANT" in
  bench)
    asm Bench "{ \"name\": \"Bench\", \"references\": [ \"Nope.Core\", \"Nope.Unity\", \"Nope.UniTask\", \"Nope.Railway\", \"Nope.Cfe\", \"UniTask\" ], $CFE_DLL \"autoReferenced\": false }" "$HERE/src/Bench" ;;
  plain)
    asm Game '{ "name": "Game", "references": [ "UniTask" ], "autoReferenced": false }' "$HERE/src/Size/common" "$HERE/src/Size/plain" ;;
  guard)
    asm Game '{ "name": "Game", "references": [ "Nope.Core", "Nope.Unity", "Nope.UniTask", "UniTask" ], "autoReferenced": false }' "$HERE/src/Size/common" "$HERE/src/Size/guard" ;;
  railway)
    asm Game '{ "name": "Game", "references": [ "Nope.Core", "Nope.Unity", "Nope.UniTask", "Nope.Railway", "UniTask" ], "autoReferenced": false }' "$HERE/src/Size/common" "$HERE/src/Size/railway" ;;
  companion)
    asm Game "{ \"name\": \"Game\", \"references\": [ \"Nope.Cfe\", \"UniTask\" ], $CFE_DLL \"autoReferenced\": false }" "$HERE/src/Size/common" "$HERE/src/Size/companion" ;;
esac
cp "$HERE/src/Editor/BuildScript.cs" "$PROJ/Assets/Editor/"
printf '%s\n' '{ "name": "ProtoBench.Editor", "references": [], "includePlatforms": [ "Editor" ] }' > "$PROJ/Assets/Editor/ProtoBench.Editor.asmdef"
printf 'hello from a Resources asset\n' > "$PROJ/Assets/Resources/proto_hello.txt"
printf '{"name":"Newcomer","level":1,"gold":0}\n' > "$PROJ/Assets/StreamingAssets/defaults.json"

deps="\"com.cysharp.unitask\": \"$UNITASK\""
scopes='"com.cysharp.unitask"'
if [ $with_cfe = 1 ]; then
  deps="$deps, \"org.nuget.csharpfunctionalextensions\": \"3.7.0\""
  scopes="$scopes, \"org.nuget\""
fi
cat > "$PROJ/Packages/manifest.json" <<JSON
{
  "dependencies": { $deps },
  "scopedRegistries": [
    { "name": "package.openupm.com", "url": "https://package.openupm.com", "scopes": [ $scopes ] }
  ]
}
JSON

# ---- build, with a watchdog on the editor this script starts ----
FLAGS="-batchmode -nographics -releaseCodeOptimization"   # Unity 7000.0.0a23 batch builds otherwise compile C# unoptimized
echo "$(date +%H:%M:%S) building $TARGET (log: $PROJ/build.log); free $(free_gb) GB; $(uptime | sed 's/^ *//')"
set +e
# shellcheck disable=SC2086
"$UNITY" $FLAGS -projectPath "$PROJ" -executeMethod ProtoBench.Editor.BuildScript.Build \
  -benchBackend "$BACKEND" -benchCodegen speed -benchStripping "$STRIP" -benchVariant "$VARIANT" -benchUniTask "$UNITASK" \
  -benchFlags "$FLAGS" -benchOut "$OUT/Bench.app" -benchReport "$OUT/report.json" -logFile "$PROJ/build.log" > /dev/null 2>&1 &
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
  echo "BUILD FAILED: $TARGET, see $PROJ/build.log" >&2
  grep -E 'error CS|error:|BUILD FAILED|Exception:' "$PROJ/build.log" | sort -u | head -30 >&2 || true
  mkdir -p "$HERE/work/failed"; cp "$PROJ/build.log" "$HERE/work/failed/$TARGET.log" 2> /dev/null || true
  [ "${KEEP_PROJECT:-0}" = 1 ] || rm -rf "$PROJ/Library" "$PROJ/Temp"
  exit 1
fi

# ---- record what was built (small text, committed) ----
mkdir -p "$PROTO/results/builds" "$PROTO/results/size"
APP="$OUT/Bench.app"
{
  cat "$OUT/report.json"
  if [ "$BACKEND" = il2cpp ]; then
    GA="$APP/Contents/Frameworks/GameAssembly.dylib"
    echo "GameAssembly.dylib: $(stat -f %z "$GA") bytes, $(lipo -archs "$GA")"
    echo "--- size -m GameAssembly.dylib"
    size -m "$GA" | sed -e "s#$HERE/##g"
    META="$(find "$APP" -name global-metadata.dat | head -1)"
    [ -n "$META" ] && echo "global-metadata.dat: $(stat -f %z "$META") bytes"
  else
    echo "--- managed assemblies"
    find "$APP" -name '*.dll' \( -name 'Nope*' -o -name 'Bench*' -o -name 'Game*' -o -name 'CSharpFunctionalExtensions*' -o -name 'UniTask*' \) -exec stat -f '%z %N' {} + | sed -e "s#$APP/##" | sort -k2
  fi
  echo "app bundle: $(du -sk "$APP" | awk '{print $1}') KiB"
  echo "packages: $(grep -E '"(com.cysharp.unitask|org.nuget.csharpfunctionalextensions)"' "$PROJ/Packages/manifest.json" | tr -d ' \n')"
  echo "built: $(date -u +%Y-%m-%dT%H:%MZ); $(uptime | sed 's/^ *//')"
} > "$PROTO/results/builds/$TARGET.txt"
cat "$PROTO/results/builds/$TARGET.txt"

if [ "$VARIANT" != bench ]; then
  # Run the feature once: proves that the code measured is code that works.
  RUNOUT="$PROTO/results/size/$TARGET.run.txt"
  rm -f "$RUNOUT"
  "$APP/Contents/MacOS/Bench" -batchmode -nographics -sizeOut "$RUNOUT" -logFile "$PROJ/run.log" > /dev/null 2>&1 &
  RPID=$!
  ( w=0; while kill -0 "$RPID" 2> /dev/null; do sleep 2; w=$((w + 2)); [ "$w" -ge 120 ] && kill -9 "$RPID" 2> /dev/null; done ) &
  wait "$RPID" || true
  [ -f "$RUNOUT" ] && { sed -i '' -e "s#/Users/[^/ ]*/#~/#g" "$RUNOUT"; cat "$RUNOUT"; } || echo "RUN PRODUCED NO OUTPUT" | tee "$RUNOUT"
fi

# ---- free the disk ----
if [ "${KEEP_PROJECT:-0}" != 1 ]; then
  if [ "$VARIANT" = bench ]; then
    rm -rf "$PROJ/Library" "$PROJ/Temp" "$PROJ/Logs" "$OUT"/*_BackUpThisFolder_ButDontShipItWithYourGame "$OUT"/*_BurstDebugInformation_DoNotShip
  else
    rm -rf "$PROJ"
  fi
fi
echo "$(date +%H:%M:%S) done $TARGET; free $(free_gb) GB"
