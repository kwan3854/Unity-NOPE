#!/usr/bin/env bash
# Part 3.1: Enter Play Mode settings of a project made with `Unity -batchmode -createProject` (no template).
#   usage: fresh-defaults.sh <unity-version>      -> results/<ver>-fresh-defaults.txt
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; source "$HERE/_common.sh"
VER="$1"; case "$VER" in 7*) W="$HERE/work-u7";; *) W="$HERE/work";; esac
P="$W/$VER-fresh"; OUT="$RESULTS/$VER-fresh-defaults.txt"; rm -rf "$P"
{ echo "# step 1: Unity -batchmode -nographics -quit -createProject $VER-fresh"
  unity_run "$VER" 1200 "$W/logs/$VER-fresh-create.log" -batchmode -nographics -quit -createProject "$P"
  echo "# ProjectSettings/EditorSettings.asset after -createProject:"
  grep -E 'serializedVersion|EnterPlayMode' "$P/ProjectSettings/EditorSettings.asset" || echo "(no EnterPlayMode keys)"
  echo "# Packages/manifest.json dependencies after -createProject: $(grep -c '"com\.' "$P/Packages/manifest.json" || true)"
  mkdir -p "$P/Assets/Editor"; cp "$HERE/unity/Fresh/FreshProbe.cs" "$P/Assets/Editor/"
  echo "# step 2: open again and read EditorSettings through the API"
  unity_run "$VER" 1200 "$W/logs/$VER-fresh-read.log" -batchmode -nographics -quit -projectPath "$P" -executeMethod FreshProbe.Report -probeOut "$P/fresh.txt"
  cat "$P/fresh.txt" 2>/dev/null || echo "(no API output)"
} > "$OUT" 2>&1
cat "$OUT"
