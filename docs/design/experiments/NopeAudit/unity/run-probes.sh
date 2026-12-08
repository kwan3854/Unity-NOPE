#!/usr/bin/env bash
# Runs unity/Probes.cs in the Editor (Debug and Release code optimization) and in a Mono and an IL2CPP player.
#   usage: run-probes.sh <unity-project-dir> <Unity-binary> <out-dir>
# The project must contain all variants (setup-unity-project.sh <dir> <UniTask> all, the default).
set -uo pipefail
PROJ="$1"; UNITY="$2"; OUT="$3"; mkdir -p "$OUT"
editor() { # label, extra Unity argument
  "$UNITY" -batchmode -quit -nographics $2 -projectPath "$PROJ" -executeMethod NopeAudit.BuildScript.RunProbesInEditor \
     -auditOut "$OUT/probes-$1.tsv" -auditLabel "$1" -logFile "$OUT/unity-probes-$1.log"
  echo "$1 exit=$?"
}
player() { # build method, label
  rm -rf "$PROJ/Build/Probe.app" "$PROJ/Build/Probe_BackUpThisFolder_ButDontShipItWithYourGame"
  "$UNITY" -batchmode -quit -nographics -projectPath "$PROJ" -executeMethod "NopeAudit.BuildScript.$1" \
     -auditBuildOut Build/Probe.app -logFile "$OUT/unity-probes-$2.log"
  "$PROJ/Build/Probe.app/Contents/MacOS/NopeAudit" -batchmode -nographics -auditProbeOnly \
     -auditOut "$OUT/probes-$2.tsv" -auditLabel "$2" -logFile "$OUT/player-probes-$2.log"
  echo "$2 exit=$?"
}
editor editor-debug   -debugCodeOptimization
editor editor-release -releaseCodeOptimization
player BuildMono        mono-player
player BuildIl2CppSpeed il2cpp-faster-runtime
