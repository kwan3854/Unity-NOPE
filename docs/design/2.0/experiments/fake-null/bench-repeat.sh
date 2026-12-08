#!/usr/bin/env bash
# Usage: bench-repeat.sh <run-number> [targets...]
# Re-runs the already built release players, one after the other (interleaved across targets), writing
#   results/bench-<target>-run<N>.tsv          the cost bench
#   results/repeats/<target>-run<N>.tsv        the probe table again (to check that every cell reproduces)
# Default targets: u6-mono-release u6-il2cpp-release u7-coreclr-release u7-il2cpp-release.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
N="$1"; shift
TARGETS="${*:-u6-mono-release u6-il2cpp-release u7-coreclr-release u7-il2cpp-release}"
mkdir -p "$HERE/results/repeats"
for t in $TARGETS; do
  case "$t" in u6-*) V=6000.0.85f2 ;; *) V=7000.0.0a23 ;; esac
  . "$HERE/_common.sh" "$V"
  rest="${t#*-}"; b="${rest%-*}"; c="${rest#*-}"
  EXE="$WORK/builds/$b-$c/FakeNull.app/Contents/MacOS/FakeNull"
  echo "=== $t run $N $(date +%H:%M:%S)"
  run_with_timeout 900 "$EXE" -batchmode -nographics -fnOut "$RESULTS/repeats/$t-run$N.tsv" -fnLabel "$t" \
    -fnBenchOut "$RESULTS/bench-$t-run$N.tsv" -logFile "$LOGS/player-$t-run$N.log" > /dev/null 2>&1 || echo "exit code $?"
done
