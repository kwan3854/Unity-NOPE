#!/usr/bin/env bash
# Extracts the evidence that the IL2CPP build kept the measured work: the generated C++ of the sync rows and the
# arm64 machine code of S1 (it must still call itself, i.e. the recursion was not turned into a loop).
# Usage: inspect-il2cpp.sh <target, e.g. 6000.0.85f2-il2cpp-speed>   -> results/il2cpp-codegen-<target>.txt
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
T="${1:?target}"
VER="${T%%-*}"
case "$VER" in 7000.*) PROJ="$HERE/work-u7/u$VER" ;; *) PROJ="$HERE/work/u$VER" ;; esac
B="$PROJ/Build/$T/Bench_BackUpThisFolder_ButDontShipItWithYourGame"
CPP="$B/il2cppOutput/ExceptionCost.cpp"
[ -f "$CPP" ] || CPP="$B/il2cppOutput/cpp/ExceptionCost.cpp"
DWARF="$B/GameAssembly.dSYM/Contents/Resources/DWARF/GameAssembly.dylib"
DYLIB="$PROJ/Build/$T/Bench.app/Contents/Frameworks/GameAssembly.dylib"
OUT="$HERE/results/il2cpp-codegen-$T.txt"

{
  echo "Generated C++ and machine code of the synchronous rows, target $T."
  echo "Source: ${CPP#"$HERE"/} (il2cppOutput kept by Unity in Bench_BackUpThisFolder_ButDontShipItWithYourGame)."
  echo
  python3 - "$CPP" <<'PY'
import re, sys
src = open(sys.argv[1], encoding="utf-8", errors="replace").read()
for name in ("S1", "S3", "S5", "S6", "S7", "S8"):
    m = re.search(r"^IL2CPP_EXTERN_C[^\n]*SyncRows_%s_m[0-9A-F]+ \([^;\n]*\)\s*\n\{" % name, src, re.M)
    if not m:
        print("=== %s: not found" % name)
        continue
    i, depth = m.end() - 1, 0
    for j in range(i, len(src)):
        if src[j] == "{": depth += 1
        elif src[j] == "}":
            depth -= 1
            if depth == 0: break
    print("=== SyncRows.%s" % name)
    print(src[m.start():j + 1])
    print()
PY
  if [ -f "$DWARF" ]; then
    SYMS="$(nm -n "$DWARF" | grep -A1 ' _SyncRows_S1_m' || true)"   # the symbol and the next one
    START="0x$(printf '%s\n' "$SYMS" | sed -n 1p | cut -d' ' -f1)"
    NEXT="0x$(printf '%s\n' "$SYMS" | sed -n 2p | cut -d' ' -f1)"
    echo "=== arm64 machine code of SyncRows.S1 ($START..$NEXT, symbol from the dSYM); the 'bl' to its own start address is the recursive call"
    objdump --disassemble --no-show-raw-insn --start-address="$START" --stop-address="$NEXT" "$DYLIB" | tail -n +6
  else
    echo "(no dSYM at $DWARF: machine code not checked)"
  fi
} > "$OUT"
echo "wrote $OUT ($(wc -l < "$OUT") lines)"
