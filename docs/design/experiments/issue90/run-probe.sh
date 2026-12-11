#!/usr/bin/env bash
# Usage: run-probe.sh <output folder> [unity-version] [backends]
# #90: builds the "nope" project of ../positioning/unity with Issue90Probe.cs at Managed Stripping Level High, runs
# each player with -issue90Out and prints its report. Backends default to "mono il2cpp" (Unity 6); Unity 7 has
# "coreclr il2cpp". The probe file is removed from the project when the script ends, so a size build made later
# does not contain it.
set -euo pipefail
THIS="$(cd "$(dirname "$0")" && pwd)"
OUT="$(mkdir -p "$1" && cd "$1" && pwd)"
HERE="$THIS/../positioning/unity"
. "$HERE/_common.sh" "${2:-}"
BACKENDS="${3:-mono il2cpp}"
P="$WORK/nope"
[ -d "$P/Assets" ] || bash "$HERE/setup.sh" "${2:-}"

cp "$THIS/Issue90Probe.cs" "$P/Assets/Bench/"
trap 'rm -f "$P/Assets/Bench/Issue90Probe.cs" "$P/Assets/Bench/Issue90Probe.cs.meta"' EXIT

status=0
for backend in $BACKENDS; do
  bash "$HERE/build.sh" nope "$backend" high "${2:-}" > "$OUT/build-$backend-high.txt"
  app="$P/Build/$backend-high/Bench.app"
  report="$OUT/issue90-$UNITY_VERSION-$backend-high.txt"
  rm -f "$report"
  # The player log goes to -logFile; stdout only repeats the memory set-up banner.
  "$app/Contents/MacOS/Bench" -batchmode -nographics -issue90Out "$report" -logFile "$OUT/player-$UNITY_VERSION-$backend-high.log" > /dev/null
  echo "## $backend, Managed Stripping Level High"
  cat "$report"
  if grep -q '^FAIL' "$report"; then status=1; fi
done
exit $status
