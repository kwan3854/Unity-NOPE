#!/usr/bin/env bash
# Usage: run-editor.sh <unity-version> [tag]
# Lays out the probe project (gen-project.py), lets the Editor compile it, runs every probe inside the Editor and
# writes results/editor-<version>[-tag].tsv, results/env-<version>[-tag].txt and the compiler diagnostics of the probe
# assemblies (results/compile-<version>[-tag].txt). Extra gen-project.py arguments: GEN_ARGS="--exclude a,b".
set -euo pipefail
. "$(cd "$(dirname "$0")" && pwd)/_common.sh" "$1"
TAG="${2:+-$2}"
python3 "$HERE/gen-project.py" "$UNITY_VERSION" "$PROJ" ${GEN_ARGS:-}
LOG="$PROJ/Logs/editor-run$TAG.log"
rm -f "$TOPIC/results/editor-$UNITY_VERSION$TAG.tsv"
EXTRA=""; case "$UNITY_VERSION" in 7000.*) EXTRA="-releaseCodeOptimization";; esac
rc=0
run_unity 1800 "$LOG" $EXTRA -executeMethod LangProbe.EditorHost.LangProbeEditor.RunInEditor \
  -langprobeOut "$TOPIC/results/editor-$UNITY_VERSION$TAG.tsv" -langprobeEnvOut "$TOPIC/results/env-$UNITY_VERSION$TAG.txt" || rc=$?
grep -E '(LangProbe|langprobe)[^ ]*\.cs\([0-9]+,[0-9]+\): (error|warning)' "$LOG" | sed -E "s|$PROJ/||" | sort -u > "$TOPIC/results/compile-$UNITY_VERSION$TAG.txt" || true
grep -E 'Scripts have compiler errors|error CS[0-9]+' "$LOG" | grep -v -E 'PackageCache' | sed -E "s|$PROJ/||" | sort -u | head -40 >> "$TOPIC/results/compile-$UNITY_VERSION$TAG.txt" || true
echo "editor run $UNITY_VERSION exit=$rc; $(wc -l < "$TOPIC/results/compile-$UNITY_VERSION$TAG.txt") diagnostic lines"
