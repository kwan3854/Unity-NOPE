# Sourced by the other scripts. Usage: . _common.sh <unity-version>
# Unity 6 and Unity 7 get separate throwaway projects (they must not share a Library folder).
UNITY_VERSION="${1:-6000.0.85f2}"
UNITY="/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity"
case "$UNITY_VERSION" in
  7000.*) WORK="$HERE/work-u7"; UNITASK_VERSION="2.5.11" ;;  # 2.5.10 does not compile on Unity 7
  *)      WORK="$HERE/work";    UNITASK_VERSION="2.5.10" ;;
esac
P="$WORK/proj"
RESULTS="$HERE/results"
RAW="$HERE/work/raw"   # full Editor logs (over 200 kB, git-ignored); summarize.py --compact derives results/*.compact.tsv

# preflight_unity: shared-machine rules (2026-12-09) before starting an Editor or a build: at least 25 GB free and no
# other Unity Editor of this experiment running. Prints the Unity processes it sees.
preflight_unity() {
  local free_kb
  free_kb=$(df -k "$HERE" | awk 'NR==2 {print $4}')
  if [ "$free_kb" -lt 26214400 ]; then echo "refusing: $((free_kb / 1048576)) GB free, need 25 GB" >&2; return 2; fi
  pgrep -fl 'Unity.app/Contents/MacOS/Unity' >&2 || true
  if pgrep -f "Unity.app/Contents/MacOS/Unity.*$HERE" > /dev/null; then echo "refusing: a Unity process of this experiment is running" >&2; return 2; fi
}

# run_with_watchdog <seconds> <command...>: runs the command, kills it (by PID, only this one) after <seconds>.
run_with_watchdog() {
  local secs="$1"; shift
  "$@" &
  local pid=$!
  ( sleep "$secs"; if kill -0 "$pid" 2> /dev/null; then echo "watchdog: killing $pid after $secs s" >&2; kill "$pid"; sleep 15; kill -9 "$pid" 2> /dev/null; fi ) &
  local wd=$!
  local rc=0
  wait "$pid" || rc=$?
  pkill -P "$wd" 2> /dev/null || true
  kill "$wd" 2> /dev/null || true
  return "$rc"
}
