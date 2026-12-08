#!/usr/bin/env bash
# Usage: setup.sh <unity-version>
# Creates the throwaway project (work/proj or work-u7/proj, git-ignored), copies src/ into Assets/FakeNull and runs
# FakeNullEditor.Setup, which builds the scene, the prefab and the deleted/dangling references from scratch.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "$1"

mkdir -p "$PROJ/Assets/FakeNull/Runtime" "$PROJ/Assets/FakeNull/Editor" "$PROJ/Packages"
rm -rf "$PROJ/Assets/FakeNull/Generated" "$PROJ/Assets/FakeNull/Generated.meta" "$PROJ/Assets/Resources"
cp "$HERE"/src/Runtime/*.cs "$PROJ/Assets/FakeNull/Runtime/"
cp "$HERE"/src/Editor/*.cs "$PROJ/Assets/FakeNull/Editor/"
# The measured projects had the package set of Unity's default new project, recorded in results/manifest-u6|u7.json.
if [ ! -f "$PROJ/Packages/manifest.json" ]; then cp "$RESULTS/manifest-$MAJOR.json" "$PROJ/Packages/manifest.json"; fi
preflight

run_with_timeout 1800 "$UNITY" -batchmode -nographics -projectPath "$PROJ" \
  -executeMethod FakeNull.EditorTools.FakeNullEditor.Setup -logFile "$LOGS/setup.log" \
  || { echo "SETUP FAILED, see $LOGS/setup.log" >&2; exit 1; }

# Record what the saved files contain for the reference fields (the "missing" mechanism).
{
  echo "# Unity $UNITY_VERSION: serialized reference fields as saved by FakeNullEditor.Setup"
  for f in "$PROJ/Assets/FakeNull/Generated/FakeNullMain.unity" "$PROJ/Assets/Resources/FakeNullHolder.prefab"; do
    echo "## ${f#$PROJ/}"
    awk '/MonoBehaviour:/{m=1} m && /(unassigned|missing|dangling|liveGo|goList|goArray|  - \{fileID)/{print}' "$f"
  done
  echo "## object headers in FakeNullMain.unity"
  grep -E '^--- !u!' "$PROJ/Assets/FakeNull/Generated/FakeNullMain.unity"
} > "$RESULTS/setup-yaml-$MAJOR.txt"
echo "setup ok: $PROJ"
