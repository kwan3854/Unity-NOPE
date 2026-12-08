# Sourced by the other scripts. Usage: . _common.sh <unity-version>
# Unity 6 and Unity 7 get separate throwaway projects (they must not share a Library folder).
UNITY_VERSION="${1:?unity version, e.g. 6000.0.85f2 or 7000.0.0a23}"
UNITY="/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity"
case "$UNITY_VERSION" in
  7000.*) WORK="$HERE/work-u7"; MAJOR=u7 ;;
  *)      WORK="$HERE/work";    MAJOR=u6 ;;
esac
PROJ="$WORK/proj"
RESULTS="$HERE/results"        # small, committed outputs
RAW="$HERE/work/raw"           # per-target probe tables (about 400 kB each, git-ignored); summarize.py reads them
LOGS="$WORK/logs"
mkdir -p "$RESULTS" "$RAW" "$LOGS"
MIN_FREE_GB="${MIN_FREE_GB:-25}"

# preflight: called before every Unity start (Editor, build or player). Refuses to start when the disk has less than
# MIN_FREE_GB free or when an Editor of ours is still running on this project; waits (up to 60 min) while Editors of
# two or more other projects run, because the shared machine allows two agents to run Unity at a time.
preflight() {
  local free_gb waited=0 others
  while true; do
    free_gb="$(df -g "$HOME" | awk 'NR==2{print $4}')"
    if [ "$free_gb" -lt "$MIN_FREE_GB" ]; then
      echo "PREFLIGHT: only ${free_gb} GB free on the home volume (< ${MIN_FREE_GB}); not starting Unity" >&2; return 1
    fi
    if pgrep -f "Unity.app/Contents/MacOS/Unity.*-projectPath $PROJ( |\$)" > /dev/null; then
      echo "PREFLIGHT: an Editor on $PROJ is already running; not starting another" >&2; return 1
    fi
    # (|| true: with no Unity process at all, pgrep and grep exit 1, which set -e plus pipefail would turn into a silent exit)
    others="$( { pgrep -fl 'Unity.app/Contents/MacOS/Unity' || true; } | { grep -o -- '-[pP]rojectPath [^ ]*' || true; } | sort -u | wc -l | tr -d ' ')"
    if [ "$others" -lt 2 ]; then break; fi
    if [ "$waited" -ge 3600 ]; then echo "PREFLIGHT: $others other Unity projects still running after 60 min" >&2; return 1; fi
    echo "PREFLIGHT: $others other Unity projects running; waiting ($(date +%H:%M:%S))" >&2
    sleep 60; waited=$((waited + 60))
  done
  echo "PREFLIGHT ok: ${free_gb} GB free, other Unity projects running: $others, $(uptime | sed 's/.*load/load/')"
}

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
