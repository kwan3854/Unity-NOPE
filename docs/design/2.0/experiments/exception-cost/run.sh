#!/usr/bin/env bash
# Runs the players that build.sh produced (it never builds) and writes results/<target>.md and results/summary.md.
# Usage: run.sh [passes] [target ...]
#   passes  number of interleaved passes (default 3): every pass runs each target once, so the samples of one
#           target are spread over the whole run and a burst of load costs a few samples of several targets
#   target  a directory name under work*/u*/Build/, e.g. 6000.0.85f2-il2cpp-speed (default: every built player)
# Environment:
#   LOAD_MAX=4        wait before each player until the 1-minute load average is below this
#   WAIT_MAX=600      ... but at most this many seconds, then run anyway (the wait is recorded in the report)
#   INPROC_PASSES=2   passes over the row list inside one player process
#   PLAYER_TIMEOUT=1800  seconds before a hanging player (started by this script) is killed
#   BENCH_ARGS=""     extra player arguments, e.g. "-benchFilter sync/S5 -benchIters 4"
# Idempotent: results/raw/<target>/ is cleared for the targets being run; nothing is rebuilt.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
PASSES="${1:-3}"; [ $# -gt 0 ] && shift
LOAD_MAX="${LOAD_MAX:-4}"; WAIT_MAX="${WAIT_MAX:-600}"; INPROC_PASSES="${INPROC_PASSES:-2}"
PLAYER_TIMEOUT="${PLAYER_TIMEOUT:-1800}"; BENCH_ARGS="${BENCH_ARGS:-}"
RAW="$HERE/results/raw"

APPS=()
while IFS= read -r app; do APPS+=("$app"); done < <(find "$HERE/work" "$HERE/work-u7" -maxdepth 4 -type d -name Bench.app -path '*/Build/*' 2> /dev/null | sort)
declare -a TARGETS=() PATHS=()
for app in "${APPS[@]+"${APPS[@]}"}"; do
  t="$(basename "$(dirname "$app")")"
  if [ $# -gt 0 ]; then
    keep=0; for want in "$@"; do [ "$want" = "$t" ] && keep=1; done
    [ "$keep" = 1 ] || continue
  fi
  TARGETS+=("$t"); PATHS+=("$app")
done
[ "${#TARGETS[@]}" -gt 0 ] || { echo "no built players found (run build.sh first)" >&2; exit 1; }
echo "targets: ${TARGETS[*]}; passes: $PASSES; in-process passes: $INPROC_PASSES"

wait_quiet() {
  local waited=0 load
  while :; do
    load=$(sysctl -n vm.loadavg | awk '{print $2}')
    if awk -v l="$load" -v m="$LOAD_MAX" 'BEGIN { exit !(l < m) }'; then break; fi
    if [ "$waited" -ge "$WAIT_MAX" ]; then break; fi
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
    wait_quiet
    start="$(date '+%Y-%m-%d %H:%M:%S')"
    report="$RAW/$t/pass-$pass.md"
    run_player "$app" "$report" "$(dirname "$app")-run-$pass.log"
    end_load=$(sysctl -n vm.loadavg | awk '{print $2}')
    printf '\n<!-- run.sh: pass %s of %s; started %s; 1-min load %s before (after waiting %ss, LOAD_MAX %s), %s after; exit code %s -->\n' \
      "$pass" "$PASSES" "$start" "$LAST_LOAD" "$LAST_WAIT" "$LOAD_MAX" "$end_load" "$LAST_RC" >> "$report"
    echo "pass $pass $t: exit $LAST_RC, load before $LAST_LOAD (waited ${LAST_WAIT}s), after $end_load"
  done
done

# Absolute paths of this machine do not belong in committed results.
find "$RAW" -name 'pass-*.md' -exec sed -i '' -e "s#$HERE/##g" -e "s#/Users/[^/ ]*/#~/#g" {} +
python3 "$HERE/summarize.py" "$HERE/results"
echo "wrote $HERE/results/summary.md"
