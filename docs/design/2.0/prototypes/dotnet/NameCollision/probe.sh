#!/usr/bin/env bash
# Runs the three compile probes of Probe.cs and writes ../../results/dotnet/name-collision.txt.
set -u
cd "$(dirname "$0")"
DOTNET="${DOTNET:-/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet}"
[ -x "$DOTNET" ] || DOTNET=dotnet
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_UI_LANGUAGE=en
OUT=../../results/dotnet/name-collision.txt
mkdir -p "$(dirname "$OUT")"
: > "$OUT"
for probe in BOTH_USINGS ALIAS NESTED_NAMESPACE; do
  echo "=== -p:Probe=$probe" >> "$OUT"
  "$DOTNET" build NameCollision.csproj -c Release --nologo -v quiet -p:Probe=$probe 2>&1 \
    | grep -E 'error|Build succeeded|Warning\(s\)|Error\(s\)' | sed -e 's#/[^ ]*/NameCollision/##g' -e 's# \[.*$##' | sort -u >> "$OUT"
  echo "exit code: ${PIPESTATUS[0]}" >> "$OUT"
done
# What the NESTED_NAMESPACE build binds to: load the built assembly and ask.
cat >> "$OUT" <<TXT
=== NESTED_NAMESPACE: which assembly do the simple names bind to (read from the built IL)
TXT
"$DOTNET" build NameCollision.csproj -c Release --nologo -v quiet -p:Probe=NESTED_NAMESPACE > /dev/null 2>&1
strings -a bin/Release/net10.0/NameCollision.dll | grep -E '^(Nope\.Core|CSharpFunctionalExtensions)$' | sort -u | sed 's/^/assembly reference present in the output: /' >> "$OUT"
cat "$OUT"
