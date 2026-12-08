#!/usr/bin/env bash
# Builds and runs the .NET-side checks and writes ../results/dotnet/*.txt.
# Needs a .NET 10 SDK. DOTNET selects the host; the default is the SDK bundled with Unity 7000.0.0a23.
set -u
cd "$(dirname "$0")"
DOTNET="${DOTNET:-/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet}"
[ -x "$DOTNET" ] || DOTNET=dotnet
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_UI_LANGUAGE=en DOTNET_TieredPGO=0
OUT=../results/dotnet
mkdir -p "$OUT"
status=0
run() { # <project dir> <output name>
  echo "== $1"
  if ! "$DOTNET" build "$1" -c Release -v quiet --nologo > "$OUT/$2.build.log" 2>&1; then
    echo "   BUILD FAILED ($OUT/$2.build.log)"; status=1; return
  fi
  rm -f "$OUT/$2.build.log"
  if "$DOTNET" run --project "$1" -c Release --no-build > "$OUT/$2.txt" 2>&1; then tail -1 "$OUT/$2.txt" | sed 's/^/   /'; else echo "   RUN FAILED ($OUT/$2.txt)"; status=1; fi
}
run CoreChecks core-checks
run CfeProbes cfe-probes
run TasksGuard tasks-guard
run ../analyzer/Runner analyzer
bash NameCollision/probe.sh > /dev/null && echo "== NameCollision (see $OUT/name-collision.txt)"
exit $status
