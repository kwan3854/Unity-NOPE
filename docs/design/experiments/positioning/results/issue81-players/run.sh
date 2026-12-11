#!/usr/bin/env bash
# #81 acceptance: the purchase rows of the positioning harness (group 1, mixed 70/30; BENCH_STATE runs the real
# state-passing overloads) on four local players, in interleaved rounds. Usage: run.sh <out-dir> [rounds]
# SKIP_BUILD=1 reuses the players; START=<n> numbers the first round <n>. At most one Unity instance of this script at
# a time; it waits while two NOPE editors are running. Before every timed run it records the load and the busiest
# processes in <out-dir>/load.txt.
set -uo pipefail
H="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$1"; mkdir -p "$OUT"
ROUNDS="${2:-3}"
U6=6000.0.85f2; U7=7000.0.0a23
FILTER="1. Sync purchase pipeline, enum error / mixed 70/30"
P="$OUT/progress.txt"

nope_unity_count() {
  ps -axo command | grep "Unity.app/Contents/MacOS/Unity " | grep -v -e AssetImportWorker -e "grep " \
    | grep -i -c -e "Unity-NOPE" -e "nope" || true
}
wait_for_slot() {
  while [ "$(nope_unity_count)" -ge 2 ]; do echo "$(date +%T) two NOPE Unity instances running; waiting" >> "$P"; sleep 60; done
}
snapshot() {
  {
    echo "== $(date '+%F %T') before $1"
    uptime
    echo "NOPE Unity editors: $(nope_unity_count)"
    ps -Ao pcpu,comm -r | head -9 | sed 's#^\(.\{0,110\}\).*#\1#'
    ps -axo command | grep -e "regression.x86_64" -e "Bench.app" -e "dotnet exec" -e "Stryker" -e "bee_backend" | grep -v grep | cut -c1-140 || true
  } | sed "s#$HOME/#~/#g" >> "$OUT/load.txt"
}
build() { # <label> <unity> <backend> <strip>
  wait_for_slot
  echo "$(date +%T) start build $1" >> "$P"
  if (cd "$H" && unity/build.sh both "$3" "$4" "$2" > "$OUT/build-$1.txt" 2>&1); then
    echo "$(date +%T) done build $1" >> "$P"
  else
    echo "$(date +%T) FAILED build $1" >> "$P"
  fi
}
run_player() { # <label> <app> <round>
  local app="$2/Contents/MacOS/Bench" rep="$OUT/$1-r$3.md"
  [ -x "$app" ] || { echo "$(date +%T) no player for $1" >> "$P"; return; }
  snapshot "$1 round $3"
  echo "$(date +%T) start run $1 round $3" >> "$P"
  "$app" -batchmode -nographics -benchPasses 5 -benchFilter "$FILTER" -benchOut "$rep" -logFile "$OUT/$1-r$3.log" > /dev/null 2>&1 &
  local pid=$! t=0
  while kill -0 $pid 2> /dev/null; do sleep 5; t=$((t + 5)); if [ $t -ge 1200 ]; then kill -9 $pid; echo "$(date +%T) KILLED $1 round $3" >> "$P"; fi; done
  wait $pid; echo "$(date +%T) end run $1 round $3 rc=$?" >> "$P"
}

if [ "${SKIP_BUILD:-0}" != 1 ]; then
  (cd "$H" && unity/setup.sh "$U6" > "$OUT/setup-u6.txt" 2>&1 && unity/setup.sh "$U7" > "$OUT/setup-u7.txt" 2>&1) || { echo "setup failed" >> "$P"; exit 1; }
  build u6-il2cpp "$U6" il2cpp minimal
  build u6-mono "$U6" mono disabled
  build u7-coreclr "$U7" coreclr minimal
  build u7-il2cpp "$U7" il2cpp minimal
fi

A6I="$H/unity/work/both/Build/il2cpp-minimal/Bench.app"
A6M="$H/unity/work/both/Build/mono-disabled/Bench.app"
A7C="$H/unity/work-u7/both/Build/coreclr-minimal/Bench.app"
A7I="$H/unity/work-u7/both/Build/il2cpp-minimal/Bench.app"
for r in $(seq "${START:-1}" "$ROUNDS"); do
  if [ $((r % 2)) = 1 ]; then
    run_player u6-il2cpp "$A6I" $r; run_player u6-mono "$A6M" $r; run_player u7-coreclr "$A7C" $r; run_player u7-il2cpp "$A7I" $r
  else
    run_player u7-il2cpp "$A7I" $r; run_player u7-coreclr "$A7C" $r; run_player u6-mono "$A6M" $r; run_player u6-il2cpp "$A6I" $r
  fi
done
echo "$(date +%T) all done" >> "$P"
