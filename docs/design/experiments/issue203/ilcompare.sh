#!/usr/bin/env bash
# Usage: ilcompare.sh [base] [head] [dump folder]   (defaults: the merge base of origin/develop and HEAD, and HEAD)
#
# The IL check of #203. Builds NOPE.Runtime.dll from each side's runtime, with head's build files, in the 15 define
# combinations of #101's prove.sh, and says per combination whether the two DLLs are equal byte for byte. Where they
# differ, it lists every method body whose IL differs, with its IL size on both sides: ildump/ writes each body with
# its metadata tokens resolved to names, so a row number that moves elsewhere in the file does not count as a change.
# With a dump folder, the dumps of the combinations that differ are kept there (<n>-base.txt, <n>-head.txt).
# Needs git, python3 and a .NET 9 SDK; a few minutes. Exit 0 unless a build fails.
set -euo pipefail
export DOTNET_CLI_UI_LANGUAGE=en DOTNET_NOLOGO=true DOTNET_CLI_TELEMETRY_OPTOUT=true
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(git -C "$HERE" rev-parse --show-toplevel)"
HEAD_SHA="$(git -C "$REPO" rev-parse "${2:-HEAD}^{commit}")"
BASE_SHA="$(git -C "$REPO" rev-parse "${1:-$(git -C "$REPO" merge-base origin/develop "$HEAD_SHA")}^{commit}")"
KEEP="${3:-}"
WORK="$(mktemp -d "${TMPDIR:-/tmp}/nope-issue203.XXXXXX")"
trap 'rm -rf "$WORK"' EXIT
if [ -n "$KEEP" ]; then mkdir -p "$KEEP"; fi
# ildump's project file is written here: .gitignore keeps every *.csproj outside dotnet/ out of the repository.
mkdir -p "$WORK/ildump-src"
cp "$HERE/ildump/Program.cs" "$WORK/ildump-src/"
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
n=0; equal=0
for combo in "${COMBOS[@]}"; do
  IFS='|' read -r name project defines extra <<< "$combo"
  n=$((n + 1))
  build "$WORK/base/Packages/Unity-NOPE/Runtime" "$project" "$defines" "$extra" "$WORK/$n-base.dll"
  build "$WORK/head/Packages/Unity-NOPE/Runtime" "$project" "$defines" "$extra" "$WORK/$n-head.dll"
  if cmp -s "$WORK/$n-base.dll" "$WORK/$n-head.dll"; then equal=$((equal + 1)); echo "#$n $name: equal byte for byte"; continue; fi
  dotnet "$ILDUMP" "$WORK/$n-base.dll" "$WORK/$n-base.txt"; dotnet "$ILDUMP" "$WORK/$n-head.dll" "$WORK/$n-head.txt"
  if [ -n "$KEEP" ]; then cp "$WORK/$n-base.txt" "$WORK/$n-head.txt" "$KEEP/"; fi
  python3 -I - "$WORK/$n-base.txt" "$WORK/$n-head.txt" "#$n $name" <<'PY2'
import sys
def recs(p):
    out = {}; key = None
    for line in open(p):
        if line.startswith("== "):
            key = line[3:].rsplit(" size=", 1)[0]; out[key] = [line]
        else: out[key].append(line)
    return out
b, h = recs(sys.argv[1]), recs(sys.argv[2])
diff = []
for k in sorted(set(b) | set(h)):
    if b.get(k) != h.get(k):
        sb = b[k][0].split(" size=")[1].split()[0] if k in b else "-"
        sh = h[k][0].split(" size=")[1].split()[0] if k in h else "-"
        diff.append((k, sb, sh))
tb = sum(int(r[0].split(" size=")[1].split()[0]) for r in b.values()); th = sum(int(r[0].split(" size=")[1].split()[0]) for r in h.values())
print("%s: DLLs differ; %d method bodies differ; IL bytes in all bodies %d -> %d (%+d)" % (sys.argv[3], len(diff), tb, th, th - tb))
for k, sb, sh in diff: print("   %s  %s -> %s" % (k, sb, sh))
PY2
done
echo "$equal of $n sets equal byte for byte"
