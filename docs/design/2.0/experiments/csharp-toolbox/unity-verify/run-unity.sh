#!/usr/bin/env bash
# Builds and runs the C# toolbox probes on Unity 6 (6000.0.85f2) and Unity 7 (7000.0.0a23)
# across IL2CPP OptimizeSpeed, IL2CPP OptimizeSize (Full Generic Sharing), and CoreCLR!
# Usage: ./run-unity.sh <u6|u7> <il2cpp|coreclr> <speed|size>
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"
PROFILE="$1"; BACKEND="$2"; CODEGEN="$3"

case "$PROFILE" in
  u6) UNITY_VERSION="6000.0.85f2" ;;
  u7) UNITY_VERSION="7000.0.0a23" ;;
  *) echo "Unknown profile: $PROFILE" >&2; exit 2 ;;
esac

UNITY="/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity"
FREE_GB=$(df -k ~ | awk 'NR==2 {print int($4/1024/1024)}')
if [ "$FREE_GB" -lt 25 ]; then
  echo "Refusing Unity build: only ${FREE_GB} GB free (< 25 GB minimum)" >&2; exit 1
fi
P="$HERE/work/proj-$PROFILE"
OUT="$P/Build/$BACKEND-$CODEGEN"
RESULTS="$ROOT/results"
mkdir -p "$RESULTS"

rm -rf "$P/Assets" "$P/Packages/manifest.json" "$P/Packages/packages-lock.json"
mkdir -p "$P/Assets/Editor" "$P/Assets/Probes" "$P/Assets/Runner" "$P/Packages"

cp "$HERE/template/Assets/Editor/BuildScript.cs" "$P/Assets/Editor/"
cp "$HERE/template/Assets/Runner/ProbePlayerRunner.cs" "$P/Assets/Runner/"
cp "$ROOT/probes/core/ProbeTypes.cs" "$P/Assets/Probes/"
cp "$ROOT/probes/positive/"*.cs "$P/Assets/Probes/"

# On Unity 7, stage the two separate extension assemblies (ExtCore & ExtAwaitable) + C# 14 probes!
if [ "$PROFILE" = "u7" ]; then
  mkdir -p "$P/Assets/ExtCore" "$P/Assets/ExtAwaitable" "$P/Assets/ProbesC14"
  cp "$ROOT/harness/ExtCore/NopeCore.cs" "$P/Assets/ExtCore/"
  cp "$ROOT/harness/ExtAwaitable/NopeAwaitables.cs" "$P/Assets/ExtAwaitable/"
  cp "$ROOT/probes/positive_c14/"*.cs "$P/Assets/ProbesC14/"
  cat > "$P/Assets/ExtCore/ExtCore.asmdef" <<'JSON'
{ "name": "ExtCore", "noEngineReferences": true, "autoReferenced": true }
JSON
  cat > "$P/Assets/ExtAwaitable/ExtAwaitable.asmdef" <<'JSON'
{ "name": "ExtAwaitable", "references": ["ExtCore"], "noEngineReferences": true, "autoReferenced": true }
JSON
fi

cat > "$P/Packages/manifest.json" <<'JSON'
{ "dependencies": {} }
JSON

rm -rf "$OUT"
mkdir -p "$P/Build"
echo "=== Building toolbox $PROFILE ($UNITY_VERSION $BACKEND codegen=$CODEGEN) ==="
"$UNITY" -batchmode -nographics -releaseCodeOptimization -projectPath "$P" \
  -executeMethod Probes.Editor.BuildScript.Build \
  -probeBackend "$BACKEND" -probeCodeGen "$CODEGEN" -probeStrip minimal \
  -probeOut "$OUT/Probes.app" -probeReport "$OUT/report.json" \
  -logFile "$OUT.build.log" || { echo "BUILD FAILED: see $OUT.build.log" >&2; exit 1; }

REPORT_OUT="$RESULTS/unity-$PROFILE-$BACKEND-$CODEGEN.tsv"
rm -f "$REPORT_OUT"
BIN="$OUT/Probes.app/Contents/MacOS/ToolboxProbes"
[ -x "$BIN" ] || BIN="$(find "$OUT/Probes.app/Contents/MacOS" -maxdepth 1 -type f -perm +111 | head -1)"

echo "=== Running $BIN ==="
"$BIN" -batchmode -nographics -probeOut "$REPORT_OUT" -logFile "$OUT.player.log" &
PID=$!
( sleep 60; kill -9 "$PID" 2>/dev/null || true ) >/dev/null 2>&1 &
WDOG=$!
set +e
wait "$PID"
RC=$?
set -e
kill "$WDOG" 2>/dev/null || true
pkill -P "$WDOG" 2>/dev/null || true

echo "META	load	$(uptime)" >> "$REPORT_OUT"
if [ "$BACKEND" = "il2cpp" ]; then
  DYLIB="$OUT/Probes.app/Contents/Frameworks/GameAssembly.dylib"
  if [ -f "$DYLIB" ]; then
    BYTES="$(stat -f %z "$DYLIB")"
    IL2CPP_SEC="$(size -m "$DYLIB" | grep -E 'Section il2cpp:|Section __text:' | tr '\n' '; ')"
    echo -e "SIZE\tdylib_bytes\tOK\t$BYTES; $IL2CPP_SEC" >> "$REPORT_OUT"
  fi
fi
cat "$OUT/report.json" > "$REPORT_OUT.meta.json"
rm -rf "$OUT"
echo "Exit code: $RC"
cat "$REPORT_OUT"
