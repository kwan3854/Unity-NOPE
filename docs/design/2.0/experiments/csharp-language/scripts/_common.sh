# Sourced by the scripts in this folder. Usage: . _common.sh <unity-version>
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TOPIC="$(cd "$HERE/.." && pwd)"
UNITY_VERSION="${1:?unity version}"
UNITY="/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity"
case "$UNITY_VERSION" in
  6000.0.*) PROJ="$TOPIC/work/u6000.0" ;;
  6000.3.*) PROJ="$TOPIC/work/u6000.3" ;;
  7000.*)   PROJ="$TOPIC/work-u7/u7000.0" ;;
  *) echo "unknown version $UNITY_VERSION" >&2; exit 2 ;;
esac
# run_unity <timeout-seconds> <log> args...: runs the editor with a watchdog; kills only its own PID.
run_unity() {
  local timeout="$1" log="$2"; shift 2
  "$UNITY" -batchmode -nographics -projectPath "$PROJ" -logFile "$log" "$@" &
  local pid=$!
  ( sleep "$timeout"; if kill -0 "$pid" 2>/dev/null; then echo "WATCHDOG: killing Unity pid $pid after ${timeout}s" >&2; kill "$pid"; fi ) &
  local wd=$!
  local rc=0
  wait "$pid" || rc=$?
  kill "$wd" 2>/dev/null || true
  wait "$wd" 2>/dev/null || true
  return $rc
}
