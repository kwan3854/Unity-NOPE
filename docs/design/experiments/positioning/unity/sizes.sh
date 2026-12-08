#!/usr/bin/env bash
# Usage: sizes.sh <variant> <strip> [unity-version]   Prints code-size facts for an IL2CPP build made by build.sh.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${3:-}"
OUT="$WORK/$1/Build/il2cpp-$2"
DYLIB="$OUT/Bench.app/Contents/Frameworks/GameAssembly.dylib"
CPP="$OUT/Bench_BackUpThisFolder_ButDontShipItWithYourGame/il2cppOutput"
META="$OUT/Bench.app/Contents/Resources/Data/il2cpp_data/Metadata/global-metadata.dat"
# The file size and the segment sizes move in steps of one 16 kB page (arm64 macOS), so a difference between
# two builds can jump by 16,384 B when a segment crosses a page boundary. The section sizes are exact to the
# byte: "sections" is the sum of every section with content (code, read-only data, initialised data; zerofill
# sections are not in the file), "code" is the sum of the two sections that hold machine code.
read -r SECTIONS CODE <<EOF
$(size -m "$DYLIB" | awk '
  /^\tSection / && !/zerofill/ { n = $3 + 0; all += n; if ($2 == "__text:" || $2 == "il2cpp:") code += n }
  END { print all, code }')
EOF
echo "variant=$1 strip=$2 unity=$UNITY_VERSION archs=$(lipo -archs "$DYLIB") sections=$SECTIONS code=$CODE GameAssembly.dylib=$(stat -f %z "$DYLIB") global-metadata.dat=$(stat -f %z "$META")"
python3 - "$CPP" <<'PY'
import os,sys,re,collections
d=sys.argv[1]
groups=collections.OrderedDict([
  ("CSharpFunctionalExtensions", r"^CSharpFunctionalExtensions"),
  ("NOPE.Runtime", r"^NOPE\.Runtime"),
  ("UniTask", r"^UniTask"),
  ("PositioningBench (scenario code)", r"^PositioningBench"),
  ("System.Transactions + System.Configuration + System.Xml", r"^System\.(Transactions|Configuration|Xml)"),
  ("Generics (shared + instantiated generic code, all assemblies)", r"^Generic"),
])
tot=collections.Counter(); files=collections.Counter(); allb=0
for f in os.listdir(d):
    if not f.endswith(".cpp"): continue
    n=os.path.getsize(os.path.join(d,f)); allb+=n
    for g,rx in groups.items():
        if re.match(rx,f): tot[g]+=n; files[g]+=1; break
print("  generated C++ total bytes: %d" % allb)
for g in groups: print("  %-62s %10d bytes in %d files" % (g, tot[g], files[g]))
PY
