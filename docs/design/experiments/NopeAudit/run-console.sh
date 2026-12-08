#!/usr/bin/env bash
# Runs the console host on CoreCLR (and on Unity's Mono when its binary is given) and stores the raw tables.
#   usage: run-console.sh <out-dir> [path-to-unity-mono-binary]
# "mixed"    = every scenario and variant in one process, the way a game uses a library: generic code is shared by
#              many call sites and the JIT's profile of a shared method is a blend of all of them.
# "isolated" = one process per scenario, the way a micro-benchmark is usually written.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; OUT="$1"; MONO="${2:-}"; mkdir -p "$OUT"
dotnet build -c Release "$HERE/proj/NopeAudit.Console" -v q --nologo
DLL="$HERE/proj/NopeAudit.Console/bin/Release/net9.0/NopeAudit.Console.dll"
EXE="$HERE/proj/NopeAudit.Console/bin/Release/net48/NopeAudit.Console.exe"
SCENARIOS=(
  "S1 small-struct pipeline, 100% ok" "S1 small-struct pipeline, 90% ok" "S1 small-struct pipeline, 50% ok"
  "S2 reference payload + string error" "S3 48-byte struct payload"
  "S4 captured state (closures)" "S4 captured state (TState)" "S5 MapSafe, no exception thrown"
  "S6 CombineValues (3-tuple)" "S6 CombineValues (params)" "S7 Maybe: dictionary lookup pipeline"
  "A1 async pipeline, source already completed" "A2 async pipeline, source pending"
  "A3 async pipeline, one real await mid-chain" "A4 async MapSafe, completed"
)
# Every process goes through tools/clean_run.py. It waits for an idle CPU, repeats a run that other load on the
# machine slowed down or disturbed (judged by a fixed calibration loop that the harness measures next to the
# scenarios, and by the spread of the rounds), and never looks at the scenario timings to decide. AUDIT_DEADLINE
# bounds the whole batch: after it, runs are taken as they come. If some runs did not pass the checks, run the
# script again with AUDIT_RESUME=1 and the same <out-dir>: it keeps the runs that passed and redoes the others.
export AUDIT_DEADLINE="${AUDIT_DEADLINE:-$(( $(date +%s) + 2700 ))}"
CLEAN="$HERE/tools/clean_run.py"
RESUME="${AUDIT_RESUME:-}"; [ "$RESUME" = 0 ] && RESUME=""
calibrate() { # command...: learn how fast the calibration loop runs on this runtime (no scenario matches the filter)
  [ -n "$RESUME" ] && return 0  # the reference speed is already in <out-dir>/calibration-reference.json
  python3 "$CLEAN" "$OUT/calibration" --calibrate 6 -- "$@" "calibration only"
}
isolated() { # label, file, [VAR=value ...]
  local label="$1" file="$2"; shift 2
  [ -n "$RESUME" ] || : > "$file"
  for s in "${SCENARIOS[@]}"; do
    python3 "$CLEAN" "$file" --append --no-sizes --block "$s" -- env "$@" dotnet "$DLL" "$label" "$s/"
  done
}

# Most important tables first, so that a batch cut short by AUDIT_DEADLINE still has them at full quality.
calibrate dotnet "$DLL" coreclr-isolated
isolated coreclr-isolated            "$OUT/coreclr-net9-isolated.tsv"
python3 "$CLEAN" "$OUT/coreclr-net9-mixed.tsv" -- dotnet "$DLL" coreclr-mixed
# The JIT's profile of shared code depends on timing, so the mixed numbers are not identical from one process to
# the next. Two repeats show how much they move.
python3 "$CLEAN" "$OUT/coreclr-net9-mixed-repeat2.tsv" -- dotnet "$DLL" coreclr-mixed
python3 "$CLEAN" "$OUT/coreclr-net9-mixed-repeat3.tsv" -- dotnet "$DLL" coreclr-mixed
python3 "$CLEAN" "$OUT/coreclr-net9-mixed-pgo-off.tsv" -- env DOTNET_TieredPGO=0 dotnet "$DLL" coreclr-mixed-nopgo
isolated coreclr-isolated-nopgo      "$OUT/coreclr-net9-isolated-pgo-off.tsv"     DOTNET_TieredPGO=0
if [ -n "$MONO" ]; then
  calibrate "$MONO" "$EXE" mono-standalone
  python3 "$CLEAN" "$OUT/unity-mono-standalone-mixed.tsv" -- "$MONO" "$EXE" mono-standalone
fi
isolated coreclr-isolated-notiering  "$OUT/coreclr-net9-isolated-tiering-off.tsv" DOTNET_TieredCompilation=0
ls -la "$OUT"
