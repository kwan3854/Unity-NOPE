#!/usr/bin/env bash
# Usage: upm-bridge-check.sh [unity-version]
# Can a UPM package depend on CSharpFunctionalExtensions and use Unity APIs? Generates a throwaway project whose
# only dependency is the local package unity/upm-bridge/package. That package lists
# "org.nuget.csharpfunctionalextensions": "3.7.0" in its package.json (the UnityNuGet build on OpenUPM) and
# contains code that uses both CFE and UnityEngine. Opens the project in batch mode and runs a method that
# uses the package. Prints a Markdown report.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
P="$WORK/upm-bridge"
rm -rf "$P/Assets" "$P/LocalPackages" "$P/Packages"
mkdir -p "$P/Assets/Editor" "$P/LocalPackages" "$P/Packages"
cp -R "$HERE/upm-bridge/package" "$P/LocalPackages/com.example.cfe-unity-bridge"
cp "$HERE"/upm-bridge/Assets/Editor/*.cs "$P/Assets/Editor/"
cat > "$P/Packages/manifest.json" <<JSON
{
  "dependencies": {
    "com.example.cfe-unity-bridge": "file:../LocalPackages/com.example.cfe-unity-bridge"
  },
  "scopedRegistries": [
    {
      "name": "package.openupm.com",
      "url": "https://package.openupm.com",
      "scopes": [ "org.nuget" ]
    }
  ]
}
JSON
LOG="$P/check.log"; OUT="$P/check.md"
rm -f "$OUT"
"$UNITY" -batchmode -nographics -projectPath "$P" -executeMethod UpmBridgeCheck.Run -checkOut "$OUT" -logFile "$LOG" > /dev/null 2>&1
rc=$?
echo "## UPM package that depends on CSharpFunctionalExtensions, Unity $UNITY_VERSION"
echo
echo "A local UPM package (\`unity/upm-bridge/package\`) lists \`\"org.nuget.csharpfunctionalextensions\": \"$CFE_VERSION\"\` as a"
echo "dependency and contains code that uses CFE and \`UnityEngine\`. The project's only dependency is that package;"
echo "the scoped registry is \`https://package.openupm.com\` with the scope \`org.nuget\`."
echo
if [ "$rc" = 0 ] && [ -f "$OUT" ]; then
  echo "- Result: **resolved, compiled and ran** (editor exit code 0)"
  cat "$OUT"
else
  echo "- Result: **FAILED** (editor exit code $rc)"
  grep -m5 -E 'error CS|error MSB|Cannot perform upm operation|Unable to add package|An error occurred while resolving packages' "$LOG" | sed 's/^/    /'
fi
echo "- Resolved packages: $(python3 - "$P/Packages/packages-lock.json" <<'PY'
import json, sys
try:
    deps = json.load(open(sys.argv[1]))["dependencies"]
    # Unity adds its default package set to a manifest it opens for the first time; only the rest is of interest.
    print(", ".join("`%s` %s (%s)" % (k, v.get("version", ""), v.get("source", "")) for k, v in sorted(deps.items()) if not k.startswith("com.unity.")))
except Exception as e:
    print("no packages-lock.json (%s)" % e)
PY
)"
echo "- Diagnostics \`MSBU0006\` / \`MSBU0007\` (NuGet policy) in the editor log: $(grep -c -E 'MSBU000[67]' "$LOG" 2> /dev/null || true) lines"
echo "- Editor log lines that mention the package's publisher or signature:"
grep -i -E "csharpfunctionalextensions.*(publisher|signature|unsigned|security)|(publisher|signature|unsigned|security).*csharpfunctionalextensions" "$LOG" 2> /dev/null | sort -u | head -5 | sed -e "s#$HOME#~#g" -e 's/^/    /'
exit 0
