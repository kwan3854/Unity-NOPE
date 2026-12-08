#!/usr/bin/env bash
# Reads ../results/builds/<version>-il2cpp-<variant>-<stripping>.txt (written by build.sh) and writes
# ../results/size/summary.md: exact sizes per variant and the difference to the `plain` variant of the same editor.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
python3 -I "$HERE/size_report.py" "$HERE/../results"
