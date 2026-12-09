#!/usr/bin/env bash
# Usage: negative.sh <unity-version>
# Adds two throwaway asmdefs to the probe project, lets the Editor compile once (-quit) and records the compiler
# diagnostics, then removes them again: results/negative-<version>.txt
#   NoRsp      no csc.rsp: file-scoped namespace (C# 10) + collection expression arguments (C# 15 preview)
#   RspStrict  csc.rsp with -nullable:enable -warnaserror+ and one nullable warning
set -euo pipefail
. "$(cd "$(dirname "$0")" && pwd)/_common.sh" "$1"
N="$PROJ/Assets/LangProbeNegative"
rm -rf "$N" "$N.meta"; cp -R "$HERE/../harness/Negative" "$N"
rc=0; run_unity 1500 "$PROJ/Logs/negative.log" -quit || rc=$?
{
  echo "# Unity $UNITY_VERSION, Editor exit code $rc"
  grep -E 'LangProbeNegative/.*\.cs\([0-9]+,[0-9]+\): (error|warning)' "$PROJ/Logs/negative.log" | sed -E "s|^.*Assets/|Assets/|" | sort -u
  grep -E 'Scripts have compiler errors' "$PROJ/Logs/negative.log" | head -1
  find "$PROJ/Library" -path '*ResponseFiles*' -name 'LangProbe.Neg*' -exec sh -c 'echo "## $1"; cat "$1"' _ {} \; 2>/dev/null || true
} > "$TOPIC/results/negative-$UNITY_VERSION.txt"
rm -rf "$N" "$N.meta"
cat "$TOPIC/results/negative-$UNITY_VERSION.txt"
