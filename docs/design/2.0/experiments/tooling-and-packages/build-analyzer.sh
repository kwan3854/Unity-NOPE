#!/usr/bin/env bash
# Builds the probe analyzer/generator DLL once per (tag, Microsoft.CodeAnalysis.CSharp version).
#   usage: build-analyzer.sh [out-dir]          (default: work/analyzers)
# Output: <out-dir>/Probe.Analyzers.<tag>.dll for every line of the table below. The DLLs are not committed.
# Each build runs in its own copy of analyzer/ under work/, so the source folder stays clean.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="${1:-$HERE/work/analyzers}"
BUILD="$HERE/work/analyzer-build"
mkdir -p "$OUT" "$BUILD"

# tag  Roslyn package version
TABLE='
A    4.3.1
B    4.3.1
C    4.3.1
T    4.3.1
G    4.3.1
V38  3.8.0
V43  4.3.1
V44  4.4.0
V48  4.8.0
V412 4.12.0
V414 4.14.0
V50  5.0.0
V56  5.6.0
V59  5.9.0
'
echo "$TABLE" | while read -r tag ver; do
  [ -z "$tag" ] && continue
  dir="$BUILD/$tag"
  rm -rf "$dir"; mkdir -p "$dir"
  cp "$HERE/analyzer/"*.cs "$HERE/analyzer/Probe.Analyzers.csproj" "$dir/"
  echo "== $tag (Microsoft.CodeAnalysis.CSharp $ver)"
  dotnet build "$dir/Probe.Analyzers.csproj" -c Release -nologo -v q -p:ProbeTag="$tag" -p:RoslynVersion="$ver" > "$dir/build.log" 2>&1 \
    || { cat "$dir/build.log"; exit 1; }
  cp "$dir/bin/Release/netstandard2.0/Probe.Analyzers.$tag.dll" "$OUT/"
done
ls -l "$OUT"
