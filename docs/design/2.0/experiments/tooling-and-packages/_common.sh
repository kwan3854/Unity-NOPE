#!/usr/bin/env bash
# Shared helpers. Source it; do not run it.
HERE="${HERE:-$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)}"
RESULTS="$HERE/results"
unity_bin() { echo "/Applications/Unity/Hub/Editor/$1/Unity.app/Contents/MacOS/Unity"; }

# unity_run <version> <timeout-seconds> <log-file> <unity args...>
# Runs Unity with a watchdog. Only the PID started here is ever killed. Prints "exit=<code> seconds=<n>".
unity_run() {
  local ver="$1" limit="$2" log="$3"; shift 3
  local bin; bin="$(unity_bin "$ver")"
  mkdir -p "$(dirname "$log")"
  local t0; t0=$(date +%s)
  "$bin" "$@" -logFile "$log" > /dev/null 2>&1 &
  local pid=$!
  local waited=0
  while kill -0 "$pid" 2> /dev/null; do
    sleep 2; waited=$((waited + 2))
    if [ "$waited" -ge "$limit" ]; then
      echo "WATCHDOG: killing Unity pid $pid after ${limit}s" | tee -a "$log"
      kill "$pid" 2> /dev/null || true; sleep 5; kill -9 "$pid" 2> /dev/null || true
      break
    fi
  done
  local code=0
  wait "$pid" || code=$?
  echo "exit=$code seconds=$(( $(date +%s) - t0 ))"
  return 0
}
