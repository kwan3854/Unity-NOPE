#!/usr/bin/env bash
# Plain .NET check of the engine-free guards L1-L3 (src/Runtime/FakeNullProbe.cs, class Lib) for non-Unity objects
# whose Equals(null) throws or returns true, held as T=object. The Unity runs tested those types only as their own
# concrete T (FakeNullSubjects.cs). The guards do not touch the engine for non-Unity objects, so no Unity is needed.
# Writes work/l2check (git-ignored) and results/l2-check.txt. Needs a .NET SDK (9 or newer).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; W="$HERE/work/l2check"
rm -rf "$W"; mkdir -p "$W"
cat > "$W/l2check.csproj" << 'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net9.0</TargetFramework><Nullable>disable</Nullable></PropertyGroup>
</Project>
EOF
python3 - "$HERE/src/Runtime/FakeNullProbe.cs" > "$W/Program.cs" << 'EOF'
import sys
src = open(sys.argv[1], encoding='utf-8').read()
# ThrowingEquals, TrueEquals and Lib (L1-L3, the runtime-type cache, Flag<T>) verbatim, without the Unity-only parts after them.
body = src[src.index('    public sealed class ThrowingEquals'):src.index('        public static void Semantics<T>')]
print('using System; using System.Collections.Generic; using System.Runtime.CompilerServices;\n' + body + '    }\n' + r'''
public static class P {
  static string R(Func<bool> f) { try { return f() ? "None" : "Some"; } catch (Exception e) { return "throws " + e.GetType().Name; } }
  public static void Main() {
    object te = new ThrowingEquals(), tr = new TrueEquals();
    Console.WriteLine("subject | T | L1 | L2 | L3");
    Console.WriteLine($"ThrowingEquals | object | {R(() => Lib.IsNoneL1<object>(te))} | {R(() => Lib.IsNoneL2<object>(te))} | {R(() => Lib.IsNoneL3<object>(te))}");
    Console.WriteLine($"TrueEquals | object | {R(() => Lib.IsNoneL1<object>(tr))} | {R(() => Lib.IsNoneL2<object>(tr))} | {R(() => Lib.IsNoneL3<object>(tr))}");
    Console.WriteLine($"ThrowingEquals | ThrowingEquals | {R(() => Lib.IsNoneL1((ThrowingEquals)te))} | {R(() => Lib.IsNoneL2((ThrowingEquals)te))} | {R(() => Lib.IsNoneL3((ThrowingEquals)te))}");
    Console.WriteLine($"TrueEquals | TrueEquals | {R(() => Lib.IsNoneL1((TrueEquals)tr))} | {R(() => Lib.IsNoneL2((TrueEquals)tr))} | {R(() => Lib.IsNoneL3((TrueEquals)tr))}");
  }
}''')
EOF
mkdir -p "$HERE/results"
{ echo "# l2-check.sh, $(date -u +%Y-%m-%dT%H:%MZ), dotnet $(dotnet --version), $(uname -sm). Expected for a non-Unity object: Some."
  dotnet run --project "$W" -c Release 2>&1; } | tee "$HERE/results/l2-check.txt"
