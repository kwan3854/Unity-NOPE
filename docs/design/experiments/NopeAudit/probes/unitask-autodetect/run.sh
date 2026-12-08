#!/usr/bin/env bash
# Prints what the compiler and the program say with the UniTask overloads off (1.4.x without NOPE_UNITASK) and on.
set -uo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_UI_LANGUAGE=en
for overloads in off on; do
  echo "== UniTask overloads $overloads: compile"
  dotnet build Probe.csproj -nologo -v q --no-incremental -p:Overloads=$overloads -p:Mode=compile 2>&1 \
    | grep -E 'Compile\.cs\([0-9]+,[0-9]+\): error' | sed -E 's/ \[[^]]*\]$//; s#^.*/(Compile\.cs)#\1#' | sort -u -t'(' -k2n
  echo "== UniTask overloads $overloads: run"
  dotnet run --project Probe.csproj -v q -p:Overloads=$overloads -p:Mode=run 2>&1 | grep -E '^result\.'
done
