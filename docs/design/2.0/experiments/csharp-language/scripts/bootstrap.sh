#!/usr/bin/env bash
# Usage: bootstrap.sh <unity-version>. Opens the throwaway project once (creates Library, ProjectSettings) and quits.
set -euo pipefail
. "$(cd "$(dirname "$0")" && pwd)/_common.sh" "$1"
mkdir -p "$PROJ/Logs"
run_unity 1500 "$PROJ/Logs/bootstrap.log" -quit && echo "bootstrap $UNITY_VERSION ok" || echo "bootstrap $UNITY_VERSION exit=$?"
