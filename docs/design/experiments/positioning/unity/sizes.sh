#!/usr/bin/env bash
# Usage: sizes.sh <variant> <strip> [unity-version]   Prints code-size facts for an IL2CPP build made by build.sh.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${3:-}"
OUT="$WORK/$1/Build/il2cpp-$2"
DYLIB="$OUT/Bench.app/Contents/Frameworks/GameAssembly.dylib"
CPP="$OUT/Bench_BackUpThisFolder_ButDontShipItWithYourGame/il2cppOutput"
META="$OUT/Bench.app/Contents/Resources/Data/il2cpp_data/Metadata/global-metadata.dat"
TEXT=$(size -m "$DYLIB" | awk '/Segment __TEXT:/ {print $3}')
echo "variant=$1 strip=$2 archs=$(lipo -archs "$DYLIB") GameAssembly.dylib=$(stat -f %z "$DYLIB") __TEXT=$TEXT global-metadata.dat=$(stat -f %z "$META")"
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
