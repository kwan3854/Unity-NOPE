#!/usr/bin/env bash
# Part 2: one scenario of setup-nuget-project.sh on one Editor version.
#   usage: run-nuget.sh <unity-version> <scenario>       -> results/<ver>-nuget-<scenario>.txt
#          RERUN=1 run-nuget.sh ...   launch again without re-creating the scenario -> results/<ver>-nuget-<scenario>-rerun.txt
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; source "$HERE/_common.sh"
VER="$1"; S="$2"
case "$VER" in 7*) W="$HERE/work-u7";; *) W="$HERE/work";; esac
SUF=""; [ "${RERUN:-0}" = 1 ] && SUF="-rerun"
P="$W/$VER-nuget"; LOG="$W/logs/$VER-nuget-$S$SUF.log"; OUT="$RESULTS/$VER-nuget-$S$SUF.txt"
[ -z "$SUF" ] && "$HERE/setup-nuget-project.sh" "$P" "$S" > /dev/null
rm -f "$P/probe.txt"
{
  echo "# scenario $S on $VER${SUF:+ (second launch, project unchanged)}"
  unity_run "$VER" 1800 "$LOG" -batchmode -nographics -quit -projectPath "$P" -executeMethod NugetProbe.Report -probeOut "$P/probe.txt"
  echo "# NugetProbe.Report output:"; cat "$P/probe.txt" 2>/dev/null || echo "(no report: the Editor did not reach the method)"
  echo "# relevant log lines:"
  grep -a -E 'MSBU[0-9]|CS0433|CS0436|CS1704|CS8032|NU1[0-9]{3}|NETSDK|Multiple precompiled|already exists|several locations|duplicate|Duplicate|unrecognized|publisher|isn.t verified|signed|Assembly with name|Unable to resolve|Scripts have compiler errors|error CS|error MSB|Plugin .* is used from|Could not load|FileNotFound|Assembly .* will not be loaded|Ignoring|PrecompiledAssemblyException|has been ignored|scoped registr|org\.nuget|Package Manager.*(error|warning)' "$LOG" \
    | grep -a -v -E 'Importing|Imported|Refreshing native plugins|^Start importing|ImportResultOutputID|^ *Arguments: |Type: Assigned' | cut -c1-600 \
    | sed -E "s#$HERE/#<topic>/#g; s#/Users/[^ ]*/Library/#<home>/Library/#g" | sort | uniq -c | sort -rn | head -60
  if [ -f "$P/NuGet.config" ]; then echo "# NuGet.config after the run:"; cat "$P/NuGet.config"; fi
} > "$OUT" 2>&1
cat "$OUT"
