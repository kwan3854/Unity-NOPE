#!/usr/bin/env bash
# Usage: prove.sh [base] [head]   (defaults: the merge base of origin/develop and HEAD, and HEAD)
#
# The behaviour proof of #206: the web-request adapter generated into NopeWebRequest.cs compiles to what the two
# hand-written files compiled to. NOPE.Runtime.dll is built from each side's runtime, with head's build files, in the
# 15 define combinations of #101's prove.sh, each once more with Unity's modules on (NOPE_WEBREQUEST_SUPPORT and
# NOPE_JSONSERIALIZE_SUPPORT, against the module doubles) and off, whatever the combination says: 30 builds a side.
# A build without the modules also runs without analyzers, as #101's set 7 does: the API gate's files declare the
# adapter's methods, which need the modules. Analyzers do not change the IL. Per build:
#   - "equal byte for byte" when the DLLs are;
#   - otherwise "equal in every type and method body": ../issue203/ildump writes every type (attributes, base type,
#     interfaces, fields, method signatures) and every method body's IL with the tokens resolved to names, and the two
#     sorted lists of records are equal once the numbers the compiler gives its generated types and methods are
#     removed (<GetTextUniTask>d__6 and d__0 both read d__#). Moving three methods to another file changes the order
#     of the metadata rows and those numbers, and nothing else may change;
#   - otherwise "differs", with the records that differ. The exit code is then 1.
# Needs git, python3 and a .NET 9 SDK; several minutes.
set -euo pipefail
export DOTNET_CLI_UI_LANGUAGE=en DOTNET_NOLOGO=true DOTNET_CLI_TELEMETRY_OPTOUT=true
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(git -C "$HERE" rev-parse --show-toplevel)"
HEAD_SHA="$(git -C "$REPO" rev-parse "${2:-HEAD}^{commit}")"
BASE_SHA="$(git -C "$REPO" rev-parse "${1:-$(git -C "$REPO" merge-base origin/develop "$HEAD_SHA")}^{commit}")"
WORK="$(mktemp -d "${TMPDIR:-/tmp}/nope-issue206.XXXXXX")"
trap 'rm -rf "$WORK"' EXIT
# ildump's project file is written here: .gitignore keeps every *.csproj outside dotnet/ out of the repository.
mkdir -p "$WORK/ildump-src"
cp "$HERE/../issue203/ildump/Program.cs" "$WORK/ildump-src/"
cat > "$WORK/ildump-src/ildump.csproj" <<'CSPROJ'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <Nullable>annotations</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
CSPROJ
dotnet build "$WORK/ildump-src" -c Release -tl:off -v:q -nologo -o "$WORK/ildump" > "$WORK/ildump.log" 2>&1 || { cat "$WORK/ildump.log"; exit 1; }
ILDUMP="$WORK/ildump/ildump.dll"
echo "base $BASE_SHA"; echo "head $HEAD_SHA"
for side in base head; do
  sha=$BASE_SHA; [ "$side" = head ] && sha=$HEAD_SHA
  mkdir -p "$WORK/$side"
  git -C "$REPO" archive "$sha" .editorconfig Packages/Unity-NOPE/Runtime | tar -x -C "$WORK/$side"
done
mkdir -p "$WORK/build"
git -C "$REPO" archive "$HEAD_SHA" .editorconfig dotnet | tar -x -C "$WORK/build"
# The combinations below change a project's package references, so its lock file would not match: this copy restores
# without lock files (the versions come from Directory.Packages.props either way).
find "$WORK/build/dotnet" -name packages.lock.json -delete
COMBOS=(
  "no defines, no modules|NOPE.Runtime.Plain||"
  "modules only|NOPE.Runtime.Plain||-p:NopeModules=true"
  "UNITASK|NOPE.Runtime|NOPE_UNITASK|"
  "UNITASK + SYNC_FAST_PATH|NOPE.Runtime|NOPE_UNITASK%3BNOPE_SYNC_FAST_PATH|"
  "UNITASK + ENABLE_MONO|NOPE.Runtime|NOPE_UNITASK%3BENABLE_MONO|"
  "UNITASK + ENABLE_IL2CPP|NOPE.Runtime|NOPE_UNITASK%3BENABLE_IL2CPP|"
  "UNITASK + SYNC_FAST_PATH, no modules|NOPE.Runtime|NOPE_UNITASK%3BNOPE_SYNC_FAST_PATH|-p:NopeModules=false -p:RunAnalyzers=false"
  "AWAITABLE (stub)|NOPE.Runtime.Awaitable|NOPE_AWAITABLE|"
  "AWAITABLE (stub) + ENABLE_MONO|NOPE.Runtime.Awaitable|NOPE_AWAITABLE%3BENABLE_MONO|"
  "AWAITABLE (stub) + ENABLE_IL2CPP|NOPE.Runtime.Awaitable|NOPE_AWAITABLE%3BENABLE_IL2CPP|"
  "AWAITABLE (double)|NOPE.Runtime.AwaitableDouble|NOPE_AWAITABLE|"
  "AWAITABLE (double) + SYNC_FAST_PATH|NOPE.Runtime.AwaitableDouble|NOPE_AWAITABLE%3BNOPE_SYNC_FAST_PATH|"
  "UNITASK + AWAITABLE|NOPE.Runtime.BothDefines|NOPE_UNITASK%3BNOPE_AWAITABLE|"
  "UNITASK + AWAITABLE + SYNC_FAST_PATH|NOPE.Runtime.BothDefines|NOPE_UNITASK%3BNOPE_AWAITABLE%3BNOPE_SYNC_FAST_PATH|"
  "UNITASK + AWAITABLE + ENABLE_IL2CPP|NOPE.Runtime.BothDefines|NOPE_UNITASK%3BNOPE_AWAITABLE%3BENABLE_IL2CPP|"
)
build() { # <runtime dir> <project> <defines> <extra> <output dll>
  local project="$WORK/build/dotnet/src/$2/$2.csproj" extra=()
  [ -n "$4" ] && read -r -a extra <<< "$4"
  if ! dotnet build "$project" -c Release --no-incremental -tl:off -v:q -nologo \
      "-p:NopeRuntimeDir=$1/" "-p:NopeDefines=$3" ${extra[@]+"${extra[@]}"} \
      -p:DebugType=none -p:RestorePackagesWithLockFile=false -p:RestoreLockedMode=false > "$WORK/build.log" 2>&1; then
    cat "$WORK/build.log"; echo "build failed: $2 $3 $4"; exit 1
  fi
  cp "$WORK/build/dotnet/src/$2/bin/Release/netstandard2.1/NOPE.Runtime.dll" "$5"
}
n=0; equal=0; same=0; differ=0
for combo in "${COMBOS[@]}"; do
  for modules in true false; do
    IFS='|' read -r name project defines extra <<< "$combo"
    n=$((n + 1))
    extra="$extra -p:NopeModules=$modules"
    # Without the modules, the API gate would miss the adapter's declared API; analyzers do not change the IL (set 7).
    if [ "$modules" = false ]; then extra="$extra -p:RunAnalyzers=false"; fi
    label="#$n [$name] with modules $([ "$modules" = true ] && echo on || echo off)"
    build "$WORK/base/Packages/Unity-NOPE/Runtime" "$project" "$defines" "$extra" "$WORK/$n-base.dll"
    build "$WORK/head/Packages/Unity-NOPE/Runtime" "$project" "$defines" "$extra" "$WORK/$n-head.dll"
    if cmp -s "$WORK/$n-base.dll" "$WORK/$n-head.dll"; then equal=$((equal + 1)); echo "$label: equal byte for byte"; continue; fi
    dotnet "$ILDUMP" "$WORK/$n-base.dll" "$WORK/$n-base.txt" members
    dotnet "$ILDUMP" "$WORK/$n-head.dll" "$WORK/$n-head.txt" members
    if python3 -I - "$WORK/$n-base.txt" "$WORK/$n-head.txt" "$label" <<'PY'
import collections, re, sys
# The numbers of the compiler's generated names: <M>d__6 (state machine), <>c__DisplayClass6_0, <M>b__6_0 (lambda),
# <>9__6_0 (cached delegate). They count the members of the declaring type, so they move with any member.
NUMBER = re.compile(r"(d__|__DisplayClass|b__|<>9__)\d+(_\d+)?")
def records(path):
    out, current = [], None
    for line in open(path):
        if line.startswith("== "):
            current = [line]; out.append(current)
        else:
            current.append(line)
    return collections.Counter(NUMBER.sub(r"\1#", "".join(r)) for r in out)
base, head = records(sys.argv[1]), records(sys.argv[2])
if base == head:
    print("%s: DLLs differ; equal in every type and method body (%d records) once the compiler's numbers are removed" % (sys.argv[3], sum(base.values())))
    sys.exit(0)
print("%s: DLLs differ in content" % sys.argv[3])
for text, count in sorted((base - head).items()): print("  only in base (%d): %s" % (count, text.splitlines()[0]))
for text, count in sorted((head - base).items()): print("  only in head (%d): %s" % (count, text.splitlines()[0]))
sys.exit(1)
PY
    then same=$((same + 1)); else differ=$((differ + 1)); fi
  done
done
echo "$n builds: $equal equal byte for byte, $same equal in every type and method body, $differ differ"
[ "$differ" -eq 0 ]
