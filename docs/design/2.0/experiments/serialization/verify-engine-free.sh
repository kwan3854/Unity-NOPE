#!/usr/bin/env bash
# Proves that the "engine-free" shapes compile with no UnityEngine reference at all: plain .NET SDK compiler,
# .NET 9 reference assemblies only, no UNITY_* symbols.
#   usage: verify-engine-free.sh [out-file]
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
DOTNET_ROOT_DIR="$(dirname "$(readlink -f "$(command -v dotnet)")")"
SDK="$(ls "$DOTNET_ROOT_DIR/sdk" | sort -V | tail -1)"
REFV="$(ls "$DOTNET_ROOT_DIR/packs/Microsoft.NETCore.App.Ref" | sort -V | tail -1)"
REFDIR="$DOTNET_ROOT_DIR/packs/Microsoft.NETCore.App.Ref/$REFV/ref/net${REFV%.*}"
OUTDIR="$HERE/work/engine-free"; mkdir -p "$OUTDIR"
RESULT="${1:-$HERE/results/engine-free-compile.txt}"
refs=(); for f in "$REFDIR"/*.dll; do refs+=("-r:$f"); done
{
  echo "# dotnet sdk $SDK, reference pack Microsoft.NETCore.App.Ref $REFV, no UnityEngine reference, no UNITY_* define"
  for src in "$HERE/template/EngineFree/EngineFree.cs" "$HERE/template/Runtime/CondOpt.cs"; do
    set +e
    out="$(dotnet "$DOTNET_ROOT_DIR/sdk/$SDK/Roslyn/bincore/csc.dll" -nologo -nostdlib -noconfig -t:library "${refs[@]}" \
      -out:"$OUTDIR/$(basename "$src" .cs).dll" "$src" 2>&1)"
    rc=$?
    set -e
    echo "$(basename "$src"): exit $rc"
    if [ -n "$out" ]; then echo "$out" | sed "s|$HERE/||g"; fi
  done
} | tee "$RESULT"
