#!/usr/bin/env bash
# Usage: bench.sh <run-number> [targets...]
# Cost bench on ALREADY BUILT release players (build-player.sh <version> <backend> release); never builds anything.
# Run it on an otherwise quiet machine, one run after the other (interleave targets within a run, repeat runs and
# take the minimum). Refuses to start a target when the 1-minute load average is above MAX_LOAD (default 8); set
# FORCE=1 to run anyway (the output is then marked "# WARNING: load above ..."). Writes
#   results/bench-<target>-run<N>.tsv      the bench, with `uptime` before and after as comment lines
#   work/raw/repeats/<target>-run<N>.tsv   the probe table of the same run (a free reproducibility check)
# Default targets: u6-mono-release u6-il2cpp-release u7-coreclr-release u7-il2cpp-release.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
N="${1:?run number}"; shift
TARGETS="${*:-u6-mono-release u6-il2cpp-release u7-coreclr-release u7-il2cpp-release}"
MAX_LOAD="${MAX_LOAD:-8}"
load1() { sysctl -n vm.loadavg | awk '{print $2}'; }
for t in $TARGETS; do
  case "$t" in u6-*) V=6000.0.85f2 ;; *) V=7000.0.0a23 ;; esac
  . "$HERE/_common.sh" "$V"
  mkdir -p "$RAW/repeats"
  rest="${t#*-}"; b="${rest%-*}"; c="${rest#*-}"
  EXE="$WORK/builds/$b-$c/FakeNull.app/Contents/MacOS/FakeNull"
  if [ ! -x "$EXE" ]; then echo "SKIP $t: no player at $EXE (build it first with build-player.sh $V $b $c)" >&2; continue; fi
  L="$(load1)"
  WARN=""
  if awk -v l="$L" -v m="$MAX_LOAD" 'BEGIN{exit !(l > m)}'; then
    if [ "${FORCE:-0}" != 1 ]; then echo "REFUSED $t: 1-minute load average $L > $MAX_LOAD (FORCE=1 to override)" >&2; continue; fi
    WARN="# WARNING: load above $MAX_LOAD at start ($L); numbers are not comparable"
  fi
  if pgrep -f 'Unity.app/Contents/MacOS/Unity' > /dev/null; then
    echo "note: Unity Editors are running on this machine:"; pgrep -fl 'Unity.app/Contents/MacOS/Unity' | cut -c1-160
  fi
  OUT="$RESULTS/bench-$t-run$N.tsv"
  BEFORE="$(uptime)"
  echo "=== $t run $N $(date +%H:%M:%S) $BEFORE"
  run_with_timeout 900 "$EXE" -batchmode -nographics -fnOut "$RAW/repeats/$t-run$N.tsv" -fnLabel "$t" \
    -fnBenchOut "$OUT.tmp" -logFile "$LOGS/player-$t-run$N.log" > /dev/null 2>&1 || echo "exit code $?"
  AFTER="$(uptime)"
  if [ -f "$OUT.tmp" ]; then
    { echo "# uptime before: $BEFORE"; [ -n "$WARN" ] && echo "$WARN"; cat "$OUT.tmp"; echo "# uptime after: $AFTER"; } > "$OUT"
    rm -f "$OUT.tmp"
    echo "wrote $OUT"
  else
    echo "FAILED $t run $N: no bench output (see $LOGS/player-$t-run$N.log)" >&2
  fi
done
