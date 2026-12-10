#!/usr/bin/env bash
# Interleaved series of local IL2CPP players for #82 (PR #199); README.md in this folder gives the four invocations.
# Usage: series.sh PLAYERS_DIR OUT ROUNDS PASSES FILTER PLAYER...
#   PLAYERS_DIR holds <PLAYER>.app (Bench.app copied from unity/work[-u7]/both/Build/il2cpp-minimal after build.sh).
#   Round r runs every player once, in an order rotated by r. Before each run: wait for >= 50% idle CPU (as
#   run-all.sh does, at most 60 tries), then record the load averages and the idle share in OUT/runs.txt.
set -uo pipefail
PLAYERS_DIR="$1"; OUT="$2"; ROUNDS="$3"; PASSES="$4"; FILTER="$5"; shift 5
players=("$@"); n=${#players[@]}
mkdir -p "$OUT"
idle_now() { top -l 2 -n 0 -s 3 | awk '/CPU usage/ {v=$7} END {sub("%","",v); print int(v)}'; }
for r in $(seq 1 "$ROUNDS"); do
  for k in $(seq 0 $((n - 1))); do
    p=${players[$(( (k + r - 1) % n ))]}
    idle=0; for i in $(seq 1 60); do idle=$(idle_now); [ "$idle" -ge 50 ] && break; sleep 2; done
    load=$(uptime | sed 's/.*load averages*: //')
    t0=$(date +%s)
    # Absolute paths: the player resolves relative ones against its own bundle.
    "$PLAYERS_DIR/$p.app/Contents/MacOS/Bench" -batchmode -nographics -benchPasses "$PASSES" -benchFilter "$FILTER" \
      -benchOut "$OUT/r$r-$p.md" -logFile "$OUT/r$r-$p.log" > /dev/null 2>&1 &
    pid=$!; ( sleep 1200; kill -9 "$pid" 2> /dev/null ) > /dev/null 2>&1 & wd=$!
    wait "$pid"; rc=$?; pkill -P "$wd" 2> /dev/null; kill "$wd" 2> /dev/null; wait "$wd" 2> /dev/null
    echo "r$r $p rc=$rc idle_before=${idle}% load=[$load] secs=$(( $(date +%s) - t0 ))" | tee -a "$OUT/runs.txt"
  done
done
