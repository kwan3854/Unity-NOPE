#!/usr/bin/env bash
# Usage: setup.sh [unity-version]
# Generates throwaway Unity projects under unity/work/<variant> (Unity 7: unity/work-u7/<variant>); git-ignored.
#   base : UniTask only                         (what a UniTask project already pays)
#   nope : UniTask + NOPE (this repository)     -> defines BENCH_NOPE
#   cfe  : UniTask + CSharpFunctionalExtensions -> defines BENCH_CFE
#   both : everything, plus the prototypes      -> used for the speed runs
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
REPO="$(cd "$HERE/../../../../.." && pwd)"

if [ ! -f "$CFE_DLL" ]; then
  echo "CFE $CFE_VERSION is not in the NuGet cache. Build the console project once: dotnet build ../Console -c Release" >&2
  exit 1
fi

for variant in base nope cfe both; do
  P="$WORK/$variant"
  mkdir -p "$P/Assets/Bench" "$P/Assets/Editor" "$P/Packages"
  cp "$HERE"/../Scenarios/*.cs "$P/Assets/Bench/"
  cp "$HERE"/template/Assets/Bench/*.cs "$P/Assets/Bench/"
  cp "$HERE"/template/Assets/Editor/*.cs "$P/Assets/Editor/"

  refs='"UniTask"'
  nope_dep=''
  if [ "$variant" = nope ] || [ "$variant" = both ]; then
    refs='"UniTask", "NOPE.Runtime"'
    nope_dep="\"com.kwanjoong.nope\": \"file:$REPO/Packages/Unity-NOPE\","
    # The SerializableMaybe round trip of #85 (types that the Editor must compile to write the prefab and assets).
    cp "$HERE"/template/NopeUnity/Bench/*.cs "$P/Assets/Bench/"
    cp "$HERE"/template/NopeUnity/Editor/*.cs "$P/Assets/Editor/"
  fi
  if [ "$variant" = cfe ] || [ "$variant" = both ]; then
    mkdir -p "$P/Assets/Plugins"
    cp "$CFE_DLL" "$P/Assets/Plugins/CSharpFunctionalExtensions.dll"
  fi

  cat > "$P/Assets/Bench/PositioningBench.asmdef" <<JSON
{
  "name": "PositioningBench",
  "rootNamespace": "PositioningBench",
  "references": [ $refs ],
  "autoReferenced": true
}
JSON
  cat > "$P/Assets/Editor/PositioningBench.Editor.asmdef" <<JSON
{
  "name": "PositioningBench.Editor",
  "references": [ "PositioningBench" ],
  "includePlatforms": [ "Editor" ]
}
JSON
  # The manifest lists nothing but the libraries under test. Unity adds its default package set
  # (uGUI, Newtonsoft.Json, Analytics, ...) the first time it opens a folder that is not yet a project,
  # which would hide the size of the libraries; build.sh compares against manifest.expected.json and
  # rebuilds when that happened.
  cat > "$P/manifest.expected.json" <<JSON
{
  "dependencies": {
    $nope_dep
    "com.cysharp.unitask": "$UNITASK_VERSION"
  },
  "scopedRegistries": [
    {
      "name": "package.openupm.com",
      "url": "https://package.openupm.com",
      "scopes": [ "com.cysharp.unitask" ]
    }
  ]
}
JSON
  if ! cmp -s "$P/manifest.expected.json" "$P/Packages/manifest.json"; then
    cp "$P/manifest.expected.json" "$P/Packages/manifest.json"
    rm -f "$P/Packages/packages-lock.json"
  fi
done
echo "Projects generated in $WORK"
