#!/usr/bin/env bash
# Usage: symbol-sizes.sh <variant> <strip> [unity-version] > symbols.tsv
# #90: prints "<symbol>\t<bytes>" for every code symbol of an IL2CPP player that ../positioning/unity/build.sh made.
# A symbol's size is the distance to the next symbol by address, read from the player's dSYM. That is exact inside
# a section; the last symbol before a gap between sections also counts the gap, so compare two builds with
# symbol-diff.py, which reports such outliers on their own line. sizes.sh stays the measure of record.
set -euo pipefail
THIS="$(cd "$(dirname "$0")" && pwd)"
HERE="$THIS/../positioning/unity"
. "$HERE/_common.sh" "${3:-}"
DSYM="$WORK/$1/Build/il2cpp-$2/Bench_BackUpThisFolder_ButDontShipItWithYourGame/GameAssembly.dSYM/Contents/Resources/DWARF/GameAssembly.dylib"
# t/T: __text; s/S: other sections, among them the "il2cpp" section that holds most generated code on arm64 macOS.
nm -n "$DSYM" | python3 -c '
import sys
rows = [l.split() for l in sys.stdin]
rows = sorted((int(r[0], 16), r[2]) for r in rows if len(r) >= 3 and r[1] in "tTsS")
for (a, n), (b, _) in zip(rows, rows[1:]):
    print("%s\t%d" % (n, b - a))
'
