#!/usr/bin/env bash
# TIMING run. Runs the bench players that build.sh produced (it never builds) and writes
# ../results/players/raw/<target>/pass-<k>.md, ../results/players/<target>.md and ../results/players/summary.md.
# Adapted from ../../experiments/exception-cost/run.sh (research A).
# Usage: run.sh [passes] [target ...]
#   passes  number of interleaved passes (default 3): every pass runs each target once, so the samples of one
#           target are spread over the whole run and a burst of load costs a few samples of several targets
#   target  a directory name under work/, e.g. 6000.0.85f2-il2cpp-bench-minimal (default: every built bench player)
# Environment:
#   LOAD_MAX=8        before each player, wait until the 1-minute load average is below this ...
#   WAIT_MAX=900      ... for at most this many seconds; if it is still higher, stop (exit 4) unless FORCE=1
#   FORCE=0           1: run anyway after WAIT_MAX (the report records the load it ran under)
#   MIN_FREE_GB=25    refuse to start a player when less disk than this is free
#   INPROC_PASSES=2   passes over the row list inside one player process
#   PLAYER_TIMEOUT=1800  seconds before a hanging player (started by this script) is killed
#   BENCH_ARGS=""     extra player arguments, e.g. "-benchFilter sync/G1 -benchIters 4"
# Every raw report ends with a comment that records `uptime` before and after the process, the waited time, and
# any Unity editor that was running when it started.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
PROTO="$(cd "$HERE/.." && pwd)"
PASSES="${1:-3}"; [ $# -gt 0 ] && shift
LOAD_MAX="${LOAD_MAX:-8}"; WAIT_MAX="${WAIT_MAX:-900}"; FORCE="${FORCE:-0}"; MIN_FREE_GB="${MIN_FREE_GB:-25}"
INPROC_PASSES="${INPROC_PASSES:-2}"; PLAYER_TIMEOUT="${PLAYER_TIMEOUT:-1800}"; BENCH_ARGS="${BENCH_ARGS:-}"
RAW="$PROTO/results/players/raw"

declare -a TARGETS=() PATHS=()
while IFS= read -r app; do
  t="$(basename "$(dirname "$(dirname "$app")")")"
  if [ $# -gt 0 ]; then
    keep=0; for want in "$@"; do [ "$want" = "$t" ] && keep=1; done
    [ "$keep" = 1 ] || continue
  fi
  TARGETS+=("$t"); PATHS+=("$app")
done < <(find "$HERE/work" -maxdepth 3 -type d -name Bench.app -path '*-bench-*/Build/*' 2> /dev/null | sort)
[ "${#TARGETS[@]}" -gt 0 ] || { echo "no built bench players found (run build.sh <version> <backend> bench first)" >&2; exit 1; }
echo "targets: ${TARGETS[*]}; passes: $PASSES; in-process passes: $INPROC_PASSES; uptime: $(uptime)"

load1() { sysctl -n vm.loadavg | awk '{print $2}'; }
free_gb() { df -g "$HOME" | awk 'NR == 2 {print $4}'; }
others() { # Unity editors running at this moment (none of them started by this script)
  { pgrep -fl '^/Applications/Unity/Hub/Editor/[^ ]*/Unity.app/Contents/MacOS/Unity' || true; } \
    | grep -v AssetImportWorker | awk '{print $1 ":" $2}' | sed -e 's#/Applications/Unity/Hub/Editor/##' -e 's#/Unity.app/Contents/MacOS/Unity##' | tr '\n' ' '
}

wait_quiet() {
  local waited=0 load
  while :; do
    load=$(load1)
    if awk -v l="$load" -v m="$LOAD_MAX" 'BEGIN { exit !(l < m) }'; then break; fi
    if [ "$waited" -ge "$WAIT_MAX" ]; then
      if [ "$FORCE" = 1 ]; then echo "WARNING: load $load >= $LOAD_MAX after ${WAIT_MAX}s; running anyway (FORCE=1)"; break; fi
      echo "load $load >= $LOAD_MAX after ${WAIT_MAX}s: not a quiet machine, stopping (FORCE=1 runs anyway)" >&2
      exit 4
    fi
    sleep 10; waited=$((waited + 10))
  done
  LAST_LOAD="$load"; LAST_WAIT="$waited"
}

run_player() { # <app> <report> <log>
  local app="$1" report="$2" log="$3" pid rc waited
  rm -f "$report"
  set +e
  # shellcheck disable=SC2086
  "$app/Contents/MacOS/Bench" -batchmode -nographics -benchPasses "$INPROC_PASSES" -benchOut "$report" -logFile "$log" $BENCH_ARGS > /dev/null 2>&1 &
  pid=$!
  ( waited=0
    while kill -0 "$pid" 2> /dev/null; do
      sleep 2; waited=$((waited + 2))
      if [ "$waited" -ge "$PLAYER_TIMEOUT" ]; then kill -9 "$pid" 2> /dev/null; fi
    done ) &
  local wd=$!
  wait "$pid"; rc=$?
  wait "$wd" 2> /dev/null
  set -e
  LAST_RC="$rc"
}

for t in "${TARGETS[@]}"; do rm -rf "${RAW:?}/$t"; mkdir -p "$RAW/$t"; done
for pass in $(seq 1 "$PASSES"); do
  for i in "${!TARGETS[@]}"; do
    t="${TARGETS[$i]}"; app="${PATHS[$i]}"
    [ "$(free_gb)" -ge "$MIN_FREE_GB" ] || { echo "less than ${MIN_FREE_GB} GB free on $HOME: stopping" >&2; exit 5; }
    wait_quiet
    up_before="$(uptime | sed 's/^ *//')"; other="$(others)"
    report="$RAW/$t/pass-$pass.md"
    run_player "$app" "$report" "$HERE/work/$t/run-$pass.log"
    up_after="$(uptime | sed 's/^ *//')"
    [ -f "$report" ] || echo "## FAILED: the player wrote no report (exit code $LAST_RC)" > "$report"
    printf '\n<!-- run.sh: pass %s of %s; waited %ss for 1-min load < %s (saw %s); uptime before: %s; uptime after: %s; Unity editors running at start: %s; exit code %s -->\n' \
      "$pass" "$PASSES" "$LAST_WAIT" "$LOAD_MAX" "$LAST_LOAD" "$up_before" "$up_after" "${other:-none}" "$LAST_RC" >> "$report"
    echo "pass $pass $t: exit $LAST_RC; before: $up_before; after: $up_after"
  done
done

# Absolute paths of this machine do not belong in committed results.
find "$RAW" -name 'pass-*.md' -exec sed -i '' -e "s#$HERE/##g" -e "s#/Users/[^/ ]*/#~/#g" {} +
python3 -I "$HERE/summarize.py" "$PROTO/results/players"
echo "wrote $PROTO/results/players/summary.md; uptime: $(uptime)"
