# Sourced by the other scripts. Usage: . _common.sh <unity-version>
# Unity 6 and Unity 7 get separate throwaway projects (they must not share a Library folder).
UNITY_VERSION="${1:?unity version, e.g. 6000.0.85f2 or 7000.0.0a23}"
UNITY="/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity"
case "$UNITY_VERSION" in
  7000.*) WORK="$HERE/work-u7"; MAJOR=u7 ;;
  *)      WORK="$HERE/work";    MAJOR=u6 ;;
esac
PROJ="$WORK/proj"
RESULTS="$HERE/results"
LOGS="$WORK/logs"
mkdir -p "$RESULTS" "$LOGS"

# run_with_timeout <seconds> <command...>: runs the command, kills it (by PID, only it) when it overruns.
run_with_timeout() {
  local secs="$1"; shift
  "$@" &
  local pid=$!
  (
    sleep "$secs" & sp=$!
    trap 'kill "$sp" 2>/dev/null; exit 0' TERM
    wait "$sp"
    echo "WATCHDOG: killing $pid after ${secs}s" >&2
    kill -TERM "$pid" 2>/dev/null; sleep 15; kill -KILL "$pid" 2>/dev/null
  ) &
  local wd=$!
  local rc=0
  wait "$pid" || rc=$?
  kill -TERM "$wd" 2>/dev/null || true
  wait "$wd" 2>/dev/null || true
  return "$rc"
}
