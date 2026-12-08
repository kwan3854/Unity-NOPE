#!/usr/bin/env bash
# Quiet-machine timing run of the ALREADY-BUILT probe players. Never builds and never starts an Editor.
#   usage: time-players.sh [tag ...]
#   tags: u6-il2cpp-rel u6-il2cpp-dev u7-coreclr-rel u7-coreclr-dev u7-il2cpp-rel u7-il2cpp-dev (default: all built)
#   env:  MAX_LOAD (default 8), RUNS (default 3)
# Refuses to start (exit 3) when the 1-minute load average is above MAX_LOAD or any Unity Editor process is running,
# and stops (exit 4) if that becomes true before a later run. Runs are interleaved: run 1 of every player, then run 2...
# Output: results/timing-<YYYYMMDD-HHMM>/player-<tag>-run<N>.tsv (probe output + uptime before/after the run),
#         results/timing-<...>/uptime.txt, results/timing-<...>/player-cost-summary.md (summarize-players.py).
# Player.log files go to work*/timing-*.log (git-ignored).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
MAX_LOAD="${MAX_LOAD:-8}"; RUNS="${RUNS:-3}"
ALL=(u6-il2cpp-rel u6-il2cpp-dev u7-coreclr-rel u7-coreclr-dev u7-il2cpp-rel u7-il2cpp-dev)

app_of() { # tag -> path of the built player
  case "$1" in u7-*) echo "$HERE/work-u7/u7/Build/$1/ConsoleProbe.app" ;; *) echo "$HERE/work/u6/Build/$1/ConsoleProbe.app" ;; esac
}
load1() { sysctl -n vm.loadavg | awk '{print $2}'; }
quiet() { # prints the reason and returns 1 when the machine is not quiet
  local l; l="$(load1)"
  if awk -v l="$l" -v m="$MAX_LOAD" 'BEGIN { exit !(l > m) }'; then
    echo "not quiet: 1-minute load average $l > $MAX_LOAD ($(uptime))" >&2; return 1
  fi
  if pgrep -f 'Unity.app/Contents/MacOS/Unity' >/dev/null; then
    echo "not quiet: a Unity Editor process is running:" >&2
    pgrep -fl 'Unity.app/Contents/MacOS/Unity' | cut -c1-160 >&2; return 1
  fi
  if pgrep -f 'ConsoleProbe.app/Contents/MacOS/ConsoleProbe' >/dev/null; then
    echo "not quiet: another probe player is running" >&2; return 1
  fi
}

TAGS=("$@"); [ ${#TAGS[@]} -gt 0 ] || TAGS=("${ALL[@]}")
BUILT=()
for t in "${TAGS[@]}"; do
  if [ -x "$(app_of "$t")/Contents/MacOS/ConsoleProbe" ]; then BUILT+=("$t"); else echo "skip $t: not built ($(app_of "$t"))" >&2; fi
done
[ ${#BUILT[@]} -gt 0 ] || { echo "no built players; build them with build-players.sh first" >&2; exit 2; }
quiet || { echo "refusing to start" >&2; exit 3; }

OUT="$HERE/results/timing-$(date +%Y%m%d-%H%M)"; mkdir -p "$OUT"
{ echo "# time-players.sh $(date '+%F %T'), MAX_LOAD=$MAX_LOAD RUNS=$RUNS players: ${BUILT[*]}"
  echo "machine: $(sysctl -n machdep.cpu.brand_string), $(sysctl -n hw.ncpu) cpus, macOS $(sw_vers -productVersion)"
  echo "start: $(uptime)"; } > "$OUT/uptime.txt"

for N in $(seq 1 "$RUNS"); do
  for t in "${BUILT[@]}"; do
    quiet || { echo "stopping before $t run $N" | tee -a "$OUT/uptime.txt" >&2; exit 4; }
    case "$t" in u7-*) LOGDIR="$HERE/work-u7" ;; *) LOGDIR="$HERE/work" ;; esac
    TSV="$OUT/player-$t-run$N.tsv"; BEFORE="$(uptime)"
    echo "$(date +%H:%M:%S) run $t #$N"
    "$(app_of "$t")/Contents/MacOS/ConsoleProbe" -batchmode -nographics -logFile "$LOGDIR/timing-player-$t-run$N.log" \
      -probeOut "$TSV" > /dev/null 2>&1 & PID=$!
    ( sleep 900; if kill -0 "$PID" 2>/dev/null; then echo "watchdog: killing $PID" >&2; kill "$PID"; fi ) & WD=$!
    set +e; wait "$PID"; RC=$?; set -e
    kill "$WD" 2>/dev/null || true
    AFTER="$(uptime)"
    printf 'uptime.before\t%s\nuptime.after\t%s\nexit\t%s\n' "$BEFORE" "$AFTER" "$RC" >> "$TSV"
    printf '%s run %s: before %s | after %s | exit %s\n' "$t" "$N" "$BEFORE" "$AFTER" "$RC" >> "$OUT/uptime.txt"
  done
done
echo "end: $(uptime)" >> "$OUT/uptime.txt"
python3 -I "$HERE/summarize-players.py" "$OUT"
sed -i '' "s#$(cd "$HERE/../../../../.." && pwd)#<REPO>#g" "$OUT"/*.tsv "$OUT"/*.md
echo "done: $OUT"
