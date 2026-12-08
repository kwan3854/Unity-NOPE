#!/usr/bin/env bash
# Runs the Editor probes for one Unity version and collects the results.
#   usage: run-editor.sh <unity-version> [--excerpt-only]   e.g. 6000.0.85f2 | 6000.3.30f1 | 7000.0.0a23
#   --excerpt-only rebuilds results/<version>/editor-log-excerpt.txt from the existing logs without starting Unity.
# Phase 1 (Probe.Write) saves assets, dumps properties/YAML/JSON/prefab/drawer results, then waits editor frames
# for the UI Toolkit test and exits by itself. Phase 2 (Probe.Read) is a fresh Editor process that loads the saved
# assets. Every Unity process gets a watchdog; only the PID started here is ever killed.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VER="$1"
case "$VER" in 7000.*) P="$HERE/work-u7/$VER"; W="$HERE/work-u7" ;; *) P="$HERE/work/$VER"; W="$HERE/work" ;; esac
UNITY="/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents/MacOS/Unity"
OUT="$HERE/results/$VER"; LOGS="$W/logs-$VER"
mkdir -p "$OUT" "$LOGS"
MODE="${2:-}"
if [ "$MODE" != "--excerpt-only" ]; then
"$HERE/setup.sh" "$VER" > /dev/null

run_unity() { # timeout-seconds, log file, Unity arguments...
  local to="$1" log="$2"; shift 2
  "$UNITY" "$@" -logFile "$log" &
  local pid=$!
  ( sleep "$to"; if kill -0 "$pid" 2> /dev/null; then echo "WATCHDOG: killing $pid after $to s"; kill "$pid"; fi ) &
  local wd=$!
  set +e; wait "$pid"; local rc=$?; set -e
  kill "$wd" 2> /dev/null || true
  echo "$(basename "$log"): exit $rc"
}

# Unity 7000.0.0a23 sometimes leaves an empty Library/MSBuild/ProjectCache/Debug.unity.restore.cache when the Editor
# exits; the next start then fails with "System.Text.Json.JsonException: The input does not contain any JSON tokens"
# and "Scripts have compiler errors". The file belongs to this generated project, so an empty one is removed.
fix_u7_cache() {
  local c="$P/Library/MSBuild/ProjectCache/Debug.unity.restore.cache"
  if [ -f "$c" ] && [ ! -s "$c" ]; then echo "NOTE: removed empty $(basename "$c") (Unity 7 build-service cache)"; rm -f "$c"; fi
}
fix_u7_cache
# Phase 1 runs without -nographics so that an EditorWindow panel can exist for the UI Toolkit test.
run_unity 1800 "$LOGS/phase1-write.log" -batchmode -projectPath "$P" \
  -executeMethod SerProbe.EditorProbe.Probe.Write -serOut "$OUT" -serLabel "$VER"
fix_u7_cache
run_unity 900 "$LOGS/phase2-read.log" -batchmode -nographics -quit -projectPath "$P" \
  -executeMethod SerProbe.EditorProbe.Probe.Read -serOut "$OUT" -serLabel "$VER"
fi

# Console lines that matter: compiler diagnostics for the probe sources and serializer messages. The generated
# project's path prefix is removed (Unity 7 prints absolute paths in compiler messages) and the experiment's own path,
# which contains "serialization", is replaced by <EXP> before matching.
{
  echo "# grep of phase1-write.log and phase2-read.log (Unity $VER)"
  for f in "$LOGS/phase1-write.log" "$LOGS/phase2-read.log"; do
    echo "## $(basename "$f")"
    sed -E "s|$HERE/work[^/]*/[^/]*/||g; s|$HERE|<EXP>|g" "$f" | grep -n -i -E "warning CS|error CS|depth limit|serializ|SerializeReference|managed ref|missing type|not supported|ProbeSO|ProbeMB" \
      | grep -v -E "Start importing|Library/Bee|PackageCache|Unloading .* Unused Serialized|Deserialize:|^[0-9]+:<EXP>|TypeCache.Refresh|Serialization( during|: )|Importing 'GUID|UDMSerializedFileBridge|Serialized file version|Main Object Name|GenerateScriptTypeSerializationHashes|##utp:" | cut -c1-400 | head -200 || true
  done
} > "$OUT/editor-log-excerpt.txt"
ls -1 "$OUT"
