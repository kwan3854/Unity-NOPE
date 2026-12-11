#!/usr/bin/env bash
# Usage: burst-check.sh [unity-version]
# Compiles seven small methods with Burst (function pointers, in the Editor) and writes which ones Burst accepts
# to results/burst-check-<unity-version>.md. Generates a throwaway project in unity/work/burst.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
REPO="$(cd "$HERE/../../../../.." && pwd)"
P="$WORK/burst"
OUT="$HERE/../results/burst-check-$UNITY_VERSION.md"
BURST_VERSION="1.8.30"   # the version Unity 6000.0.85f2 lists for com.unity.burst

mkdir -p "$P/Packages" "$HERE/../results/logs"
rm -rf "$P/Assets"; cp -R "$HERE/burst/Assets" "$P/Assets"
cat > "$P/manifest.expected.json" <<JSON
{
  "dependencies": {
    "com.kwanjoong.nope": "file:$REPO/Packages/Unity-NOPE",
    "com.unity.burst": "$BURST_VERSION"
  }
}
JSON

run() {
  cp "$P/manifest.expected.json" "$P/Packages/manifest.json"; rm -f "$P/Packages/packages-lock.json" "$OUT"
  "$UNITY" -batchmode -nographics -projectPath "$P" \
    -executeMethod PositioningBench.BurstCheckRunner.Run -burstOut "$OUT" \
    -logFile "$HERE/../results/logs/burst-check.log" || true
}
run
# First open of a new folder merges Unity's default packages into the manifest (see setup.sh); run again clean.
cmp -s "$P/manifest.expected.json" "$P/Packages/manifest.json" || run
# Burst reports compile errors in the Editor log only; add them to the report (without the local path).
{
  echo
  echo "Burst diagnostics in the Editor log:"
  echo
  echo '```'
  grep -o 'Burst error BC[0-9]*: .*' "$HERE/../results/logs/burst-check.log" | sort -u | cut -c1-400 || echo "(none)"
  echo '```'
} >> "$OUT"
cat "$OUT"
