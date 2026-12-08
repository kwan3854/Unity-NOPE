#!/usr/bin/env bash
# Part 1.7: rough Editor compile cost of one near-empty assembly with and without the probe generator/analyzer DLL (tag G,
# built against Roslyn 4.3.1: one IIncrementalGenerator, one ISourceGenerator, four analyzers).
#   usage: run-cost.sh <unity-version> [rounds=3]     -> results/<ver>-compile-cost.tsv
# One project with a single local package (asmdef CostAsm, autoReferenced false, one 3-line file). Each launch edits that
# file so only CostAsm recompiles. Variants alternate (nogen, gen, nogen, gen, ...) to spread machine noise.
# Unity 6: the csc duration of CostAsm.dll comes from Bee's trace events. Unity 7: the compiler's own analyzer+generator time
# for CostAsm (analyzerExecutionTime in CostAsm.sarif). Both: "script compilation time" from the log.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; source "$HERE/_common.sh"
VER="$1"; ROUNDS="${2:-3}"
case "$VER" in 7*) W="$HERE/work-u7";; *) W="$HERE/work";; esac
P="$W/$VER-cost"; PK="$P/LocalPackages/com.probe.cost"; OUT="$RESULTS/$VER-compile-cost.tsv"
mkdir -p "$PK/Runtime" "$P/Packages" "$P/Assets"
printf '{ "name": "com.probe.cost", "version": "1.0.0", "displayName": "cost probe", "unity": "6000.0" }\n' > "$PK/package.json"
printf '{ "name": "CostAsm", "references": [], "autoReferenced": false }\n' > "$PK/Runtime/CostAsm.asmdef"
printf '{ "dependencies": { "com.probe.cost": "file:../LocalPackages/com.probe.cost" } }\n' > "$P/Packages/manifest.json"
GDLL="$HERE/work/analyzers/Probe.Analyzers.G.dll"
variant() { # nogen|gen
  if [ "$1" = gen ]; then
    mkdir -p "$PK/Runtime/Analyzers"; cp "$GDLL" "$PK/Runtime/Analyzers/"
    source /dev/stdin <<<"$(sed -n '/^analyzer_meta()/,/^}/p' "$HERE/setup-analyzer-project.sh")"
    guid() { uuidgen | tr -d '-' | tr 'A-Z' 'a-z'; }
    [ -f "$PK/Runtime/Analyzers/Probe.Analyzers.G.dll.meta" ] || analyzer_meta "$PK/Runtime/Analyzers/Probe.Analyzers.G.dll"
  else
    rm -rf "$PK/Runtime/Analyzers" "$PK/Runtime/Analyzers.meta"
  fi
}
echo -e "run\tvariant\tcscMs(Bee)\tanalyzerSeconds(sarif)\tscriptCompilationSeconds(log)\tunityExit" > "$OUT"
# warm-up launch: imports the project (not measured)
variant nogen; printf 'namespace Cost { public static class Empty { public const int Stamp = 0; } }\n' > "$PK/Runtime/Empty.cs"
unity_run "$VER" 1800 "$W/logs/$VER-cost-warmup.log" -batchmode -nographics -quit -projectPath "$P" > /dev/null
n=0
for r in $(seq 1 "$ROUNDS"); do
  for v in nogen gen; do
    n=$((n + 1))
    variant "$v"
    # first launch after a variant switch also re-imports the DLL; edit the source so CostAsm recompiles either way
    printf 'namespace Cost { public static class Empty { public const int Stamp = %d; } }\n' "$n" > "$PK/Runtime/Empty.cs"
    LOG="$W/logs/$VER-cost-$n-$v.log"
    rm -f "$P/Library/Bee/"*.traceevents 2> /dev/null || true
    ex="$(unity_run "$VER" 1800 "$LOG" -batchmode -nographics -quit -projectPath "$P")"
    csc="$(cat "$P/Library/Bee/"*.traceevents 2> /dev/null | grep -o '"dur":[0-9]*, "ph":"X", "name": "Csc",  "args": { "detail":"[^"]*/CostAsm.dll' | sed -E 's/"dur":([0-9]*).*/\1/' | awk '{s+=$1} END {if (NR) printf "%.0f", s/1000; else print "n/a"}' || true)"
    sarif="$(find "$P/Library/MSBuild/obj" -path '*/Debug/CostAsm.sarif' -newer "$PK/Runtime/Empty.cs" 2> /dev/null | head -1)"
    ana="n/a"; [ -n "$sarif" ] && ana="$(python3 -I -c 'import json,sys; print(json.load(open(sys.argv[1]))["runs"][0].get("properties",{}).get("analyzerExecutionTime","n/a"))' "$sarif")"
    sct="$(grep -a -o -E 'script compilation time: [0-9.]+s' "$LOG" | sed -E 's/.*: //' | tr '\n' '+' | sed 's/+$//' || true)"
    echo -e "$n\t$v\t$csc\t$ana\t${sct:-n/a}\t$ex" >> "$OUT"
  done
done
cat "$OUT"
