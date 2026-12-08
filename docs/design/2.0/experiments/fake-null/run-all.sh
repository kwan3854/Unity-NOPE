#!/usr/bin/env bash
# Usage: run-all.sh <unity-version> [steps...]
# Runs the Editor (edit, play, playnodr) and builds and runs every player configuration of one Unity version, in
# sequence (one Unity process at a time; each step checks disk space and other Unity processes first). No timing.
# Default steps: edit play playnodr <backends x release dev>. A failed build is retried once after a pause (the
# shared machine ran out of disk space during one IL2CPP build), then skipped.
# No -e on purpose: a failed step is reported and the next step still runs.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
V="$1"; shift
case "$V" in 7000.*) BACKENDS="coreclr il2cpp" ;; *) BACKENDS="mono il2cpp" ;; esac
STEPS="$*"
if [ -z "$STEPS" ]; then
  STEPS="edit play playnodr"
  for c in release dev; do for b in $BACKENDS; do STEPS="$STEPS $b-$c"; done; done
fi
for s in $STEPS; do
  echo "=== $V $s start $(date +%H:%M:%S)"
  case "$s" in
    edit|play|playnodr) "$HERE/run-editor.sh" "$V" "$s" ;;
    *-*)
      b="${s%-*}"; c="${s#*-}"
      ok=0
      if "$HERE/build-player.sh" "$V" "$b" "$c"; then ok=1
      else echo "retrying the build in 120 s ($(df -h / | tail -1))"; sleep 120
           if "$HERE/build-player.sh" "$V" "$b" "$c"; then ok=1; fi
      fi
      if [ "$ok" = 1 ]; then
        "$HERE/run-player.sh" "$V" "$b" "$c"
      fi ;;
  esac
  echo "=== $V $s end $(date +%H:%M:%S)"
done
