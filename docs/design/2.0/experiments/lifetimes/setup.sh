#!/usr/bin/env bash
# Usage: setup.sh <unity-version>
# Generates the throwaway project work/proj (Unity 7: work-u7/proj) from src/. Git-ignored.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
mkdir -p "$P/Assets/Lifetimes" "$P/Assets/Editor" "$P/Packages"
cp "$HERE"/src/Runtime/*.cs "$P/Assets/Lifetimes/"
cp "$HERE"/src/Editor/*.cs "$P/Assets/Editor/"
cat > "$P/Assets/Lifetimes/Lifetimes.asmdef" <<JSON
{ "name": "Lifetimes", "references": [ "UniTask" ], "autoReferenced": true }
JSON
cat > "$P/Assets/Editor/Lifetimes.Editor.asmdef" <<JSON
{ "name": "Lifetimes.Editor", "references": [ "Lifetimes", "UniTask" ], "includePlatforms": [ "Editor" ] }
JSON
# Only what the probes need: UniTask (OpenUPM) and the built-in modules they call.
cat > "$WORK/manifest.expected.json" <<JSON
{
  "dependencies": {
    "com.cysharp.unitask": "$UNITASK_VERSION",
    "com.unity.modules.imgui": "1.0.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.physics": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0"
  },
  "scopedRegistries": [
    { "name": "package.openupm.com", "url": "https://package.openupm.com", "scopes": [ "com.cysharp.unitask" ] }
  ]
}
JSON
if [ ! -f "$P/Packages/manifest.json" ]; then cp "$WORK/manifest.expected.json" "$P/Packages/manifest.json"; fi
echo "project: $P (UniTask $UNITASK_VERSION)"
