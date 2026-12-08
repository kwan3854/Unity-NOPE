#!/usr/bin/env bash
# Usage: fresh-defaults.sh <unity-version>
# Records the Enter Play Mode settings that a freshly created project gets:
#  1. every project template bundled with the Editor (ProjectData~/ProjectSettings/EditorSettings.asset in the .tgz)
#  2. a project created by "Unity -batchmode -createProject" (no template)
# Output: results/fresh-defaults-<version>.txt
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
OUT="$RESULTS/fresh-defaults-$UNITY_VERSION.txt"
preflight_unity || exit 2
TPL="$(dirname "$UNITY")/../Resources/PackageManager/ProjectTemplates"
TMP="$WORK/templates"; rm -rf "$TMP"; mkdir -p "$TMP"
{
  echo "# Unity $UNITY_VERSION: m_EnterPlayModeOptionsEnabled / m_EnterPlayModeOptions (1 = DisableDomainReload, 2 = DisableSceneReload)"
  for t in "$TPL"/*.tgz; do
    n="$(basename "$t" .tgz)"; mkdir -p "$TMP/$n"
    tar -xzf "$t" -C "$TMP/$n"
    f="$(find "$TMP/$n" -name EditorSettings.asset | head -1)"
    echo "template $n: $(grep -E 'm_EnterPlayModeOptions' "$f" | tr -d ' ' | tr '\n' ' ')"
  done
  F="$WORK/fresh-createProject"; rm -rf "$F"
  run_with_watchdog 1200 "$UNITY" -batchmode -nographics -quit -createProject "$F" -logFile "$WORK/fresh-createProject.log" > /dev/null 2>&1 || echo "createProject exit=$?"
  if [ -f "$F/ProjectSettings/EditorSettings.asset" ]; then
    echo "batch -createProject: $(grep -E 'm_EnterPlayModeOptions' "$F/ProjectSettings/EditorSettings.asset" | tr -d ' ' | tr '\n' ' ')"
  else
    echo "batch -createProject: no EditorSettings.asset written"
  fi
  rm -rf "$F" "$TMP"   # the disk is shared; only the text result is kept
} | tee "$OUT"
