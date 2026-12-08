#!/usr/bin/env bash
# Builds the audit player with Unity 7's CoreCLR scripting backend, runs it and collects its result tables.
#   usage: build-coreclr-player.sh <unity-project-dir> <Unity-7-binary> <out-dir>
# The project is one created by setup-unity-project.sh. Use a directory of its own: a project opened with Unity 7
# cannot go back to Unity 6. UniTask must be 2.5.11 or newer (2.5.10 does not compile in Unity 7).
#
# Two players are built. Unity 7000.0.0a23 compiles a player's C# the way the Editor that builds it compiles its
# own scripts, and a batch-mode Editor defaults to Debug. So the measured player is built with
# -releaseCodeOptimization, and a second one without the flag shows what the default costs.
set -uo pipefail
PROJ="$1"; UNITY="$2"; OUT="$3"; mkdir -p "$OUT"
SETTINGS="$PROJ/ProjectSettings/ProjectSettings.asset"

# Same two-step start as build-players.sh: the first launch materialises ProjectSettings.asset, then the
# NOPE_UNITASK define is patched in.
if ! grep -q "Standalone: NOPE_UNITASK" "$SETTINGS" 2>/dev/null || [ "$(wc -l < "$SETTINGS")" -lt 50 ]; then
  "$UNITY" -batchmode -quit -nographics -projectPath "$PROJ" -logFile "$OUT/unity7-import.log" || true
  perl -0pi -e 's/scriptingDefineSymbols: \{\}/scriptingDefineSymbols:\n    Standalone: NOPE_UNITASK/' "$SETTINGS"
fi

build() { # app name, log name, extra Unity arguments...
  local app="$1" log="$2"; shift 2
  echo "=== $app $(date +%H:%M:%S)"
  rm -rf "$PROJ/Build/$app.app"
  "$UNITY" -batchmode -quit -nographics "$@" -projectPath "$PROJ" -executeMethod NopeAudit.BuildScript.BuildCoreClr \
     -auditBuildOut "Build/$app.app" -logFile "$OUT/$log.log"
  echo "exit=$? $(date +%H:%M:%S)"
}
run() { # app name, output name, label, extra player arguments...
  local app="$1" name="$2" label="$3"; shift 3
  "$PROJ/Build/$app.app/Contents/MacOS/NopeAudit" -batchmode -nographics "$@" -auditOut "$OUT/$name.tsv" \
     -auditLabel "$label" -logFile "$OUT/player-$name.log" > /dev/null 2>&1
  echo "ran $app -> $OUT/$name.tsv (exit=$?)"
}

build AuditCoreClr unity7-BuildCoreClr -releaseCodeOptimization
# All scenarios run in one process (mixed call sites), so the run is repeated like the CoreCLR console runs.
run AuditCoreClr result-coreclr-player         coreclr-player
run AuditCoreClr result-coreclr-player-repeat2 coreclr-player
run AuditCoreClr result-coreclr-player-repeat3 coreclr-player
run AuditCoreClr probes-unity7-coreclr-player  unity7-coreclr-player -auditProbeOnly

build AuditCoreClrDebug unity7-BuildCoreClr-default
run AuditCoreClrDebug result-coreclr-player-debug-csharp coreclr-player
