#!/bin/bash
# Builds and runs every sample project, and writes results/<Project>.txt.
# Usage: ./run-all.sh [Project ...]      (default: every directory with a .csproj except Common)
# Needs a .NET 10 SDK. DOTNET selects the host; the default is the SDK bundled with Unity 7000.0.0a23,
# because the machine these results were produced on has only the .NET 9 SDK installed system-wide.
set -u
cd "$(dirname "$0")"
DOTNET="${DOTNET:-/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet}"
[ -x "$DOTNET" ] || DOTNET=dotnet
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_TieredPGO=0

projects=("$@")
if [ ${#projects[@]} -eq 0 ]; then
  for f in */*.csproj; do
    d="$(dirname "$f")"
    [ "$d" = "Common" ] || projects+=("$d")
  done
fi

mkdir -p results
status=0
for p in "${projects[@]}"; do
  echo "== $p"
  if ! "$DOTNET" build "$p" -c Release -v quiet --nologo > "results/$p.build.log" 2>&1; then
    echo "   BUILD FAILED (results/$p.build.log)"; status=1; continue
  fi
  rm -f "results/$p.build.log"
  if "$DOTNET" run --project "$p" -c Release --no-build > "results/$p.txt" 2>&1; then
    tail -1 "results/$p.txt" | sed 's/^/   /'
  else
    echo "   RUN FAILED (results/$p.txt)"; status=1
  fi
done
exit $status
