#!/usr/bin/env bash
# Loads a ProbeSO asset saved by one Editor version in another Editor version (e.g. a Unity 6 asset opened by Unity 7).
#   usage: cross-version.sh <from-version> <to-version>
# Needs run-editor.sh for both versions first. Only the m_Script GUID is rewritten (each project has its own .meta).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
FROM="$1"; TO="$2"
case "$TO" in 7000.*) P="$HERE/work-u7/$TO"; W="$HERE/work-u7" ;; *) P="$HERE/work/$TO"; W="$HERE/work" ;; esac
UNITY="/Applications/Unity/Hub/Editor/$TO/Unity.app/Contents/MacOS/Unity"
OUT="$HERE/results/$TO/from-$FROM"; mkdir -p "$OUT"
"$HERE/setup.sh" "$TO" > /dev/null
GUID="$(awk '/^guid:/ {print $2}' "$P/Assets/Probe/Runtime/ProbeSO.cs.meta")"
# Object references (a_go, a_so, ...) keep the other project's GUIDs and therefore resolve to nothing here.
sed -E "s/(m_Script: \\{fileID: 11500000, guid: )[0-9a-f]+/\\1$GUID/" "$HERE/results/$FROM/yaml-ProbeSO.asset.txt" > "$P/Assets/Gen/FromOther.asset"
cp "$P/Assets/Gen/FromOther.asset" "$OUT/yaml-input.asset.txt"
# Same Unity 7 alpha workaround as in run-editor.sh: an empty build-service cache of this project breaks compilation.
C="$P/Library/MSBuild/ProjectCache/Debug.unity.restore.cache"
if [ -f "$C" ] && [ ! -s "$C" ]; then echo "NOTE: removed empty $(basename "$C")"; rm -f "$C"; fi
mkdir -p "$W/logs-$TO"
"$UNITY" -batchmode -nographics -quit -projectPath "$P" -executeMethod SerProbe.EditorProbe.Probe.ReadForeign \
  -serAsset Assets/Gen/FromOther.asset -serOut "$OUT" -serLabel "$TO-reads-$FROM" -logFile "$W/logs-$TO/foreign-$FROM.log" &
pid=$!
( sleep 900; if kill -0 "$pid" 2> /dev/null; then echo "WATCHDOG: killing $pid"; kill "$pid"; fi ) &
wd=$!
set +e; wait "$pid"; rc=$?; set -e
kill "$wd" 2> /dev/null || true
echo "exit $rc"
cp "$P/Assets/Gen/FromOther.asset" "$OUT/yaml-after-resave.asset.txt"
