#!/usr/bin/env bash
# Builds the three audit players (Mono, IL2CPP "Faster runtime", IL2CPP "Faster (smaller) builds"), runs each one
# and collects its result table.   usage: build-players.sh <unity-project-dir> <Unity-binary> <out-dir>
set -uo pipefail
PROJ="$1"; UNITY="$2"; OUT="$3"; mkdir -p "$OUT"
SETTINGS="$PROJ/ProjectSettings/ProjectSettings.asset"

# Unity regenerates ProjectSettings.asset on first import and drops hand-written scripting defines, so the first
# launch only materialises the file; NOPE_UNITASK is patched in afterwards.
if ! grep -q "Standalone: NOPE_UNITASK" "$SETTINGS" 2>/dev/null || [ "$(wc -l < "$SETTINGS")" -lt 50 ]; then
  "$UNITY" -batchmode -quit -nographics -projectPath "$PROJ" -logFile "$OUT/unity-import.log" || true
  perl -0pi -e 's/scriptingDefineSymbols: \{\}/scriptingDefineSymbols:\n    Standalone: NOPE_UNITASK/' "$SETTINGS"
fi

for m in BuildMono BuildIl2CppSpeed BuildIl2CppSize; do
  echo "=== $m $(date +%H:%M:%S)"
  "$UNITY" -batchmode -quit -nographics -projectPath "$PROJ" -executeMethod NopeAudit.BuildScript.$m -logFile "$OUT/unity-$m.log"
  echo "exit=$? $(date +%H:%M:%S)"
  if [ "$m" != BuildMono ]; then # keep the generated C++ of each IL2CPP flavour for inspection
    rm -rf "$OUT/cpp-$m"; cp -R "$PROJ/Library/Bee/artifacts/MacStandalonePlayerBuildProgram/il2cppOutput/cpp" "$OUT/cpp-$m" 2>/dev/null || true
  fi
done

run() { # app name, label
  "$PROJ/Build/$1.app/Contents/MacOS/NopeAudit" -batchmode -nographics -auditOut "$OUT/result-$2.tsv" -auditLabel "$2" -logFile "$OUT/player-$2.log"
  echo "ran $1 -> $OUT/result-$2.tsv"
}
run AuditMono mono-player
run AuditIl2CppSpeed il2cpp-speed
run AuditIl2CppSize il2cpp-size
