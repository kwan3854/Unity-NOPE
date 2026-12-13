#!/usr/bin/env bash
# Usage: prove.sh [base] [head]   (defaults: the merge base of origin/develop and HEAD, and HEAD)
#
# The equivalence proof of #101: the generated runtime is the hand-written one.
#   1. Text: every file of Packages/Unity-NOPE/Runtime is equal on both sides once the comments the generator
#      writes on directive lines are removed (the template marker on an #if line, "// NOPE_UNITASK" and
#      "// NOPE_AWAITABLE" after #endif, trailing white space on a directive line). Every other file is equal byte
#      for byte.
#   2. IL: NOPE.Runtime.dll, built from each side's runtime with the same build files (head's dotnet/), is equal byte
#      for byte in 15 define combinations (deterministic build, no PDB). Two control builds, with one condition
#      changed in each backend's block, show that the builds read the runtime they are given.
# Exit 0 when both hold, 1 otherwise. Needs git, python3 and the .NET SDK of dotnet/global.json; a few minutes.
set -euo pipefail
export DOTNET_CLI_UI_LANGUAGE=en DOTNET_NOLOGO=true DOTNET_CLI_TELEMETRY_OPTOUT=true
REPO="$(git -C "$(dirname "$0")" rev-parse --show-toplevel)"
HEAD_SHA="$(git -C "$REPO" rev-parse "${2:-HEAD}^{commit}")"
BASE_SHA="$(git -C "$REPO" rev-parse "${1:-$(git -C "$REPO" merge-base origin/develop "$HEAD_SHA")}^{commit}")"
WORK="$(mktemp -d "${TMPDIR:-/tmp}/nope-issue101.XXXXXX")"
trap 'rm -rf "$WORK"' EXIT

echo "base $BASE_SHA"
echo "head $HEAD_SHA"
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
if git -C "$REPO" diff --quiet "$BASE_SHA" "$HEAD_SHA" -- dotnet/src dotnet/build dotnet/api dotnet/Directory.Build.props dotnet/Directory.Packages.props dotnet/global.json; then
  echo "build files of the runtime (dotnet/src, build, api, Directory.*.props, global.json): equal on both sides"
else
  echo "build files of the runtime differ between the sides; the builds below use head's"
fi

echo
echo "== 1. Text"
text_ok=0
python3 -I - "$WORK/base/Packages/Unity-NOPE/Runtime" "$WORK/head/Packages/Unity-NOPE/Runtime" <<'PY' || text_ok=$?
import os, re, sys
base, head = sys.argv[1], sys.argv[2]
MARKER = re.compile(r"^(#if .*?) // generated from dotnet/tools/AsyncOverloads/Templates/[A-Za-z0-9_./]+\.template(#[A-Za-z_][A-Za-z0-9_]*)?$")
ENDIF = re.compile(r"^#endif // NOPE_(UNITASK|AWAITABLE)$")
KINDS = ("marker on an #if line", "comment after #endif", "trailing white space on a directive line")
counts = {"base": dict.fromkeys(KINDS, 0), "head": dict.fromkeys(KINDS, 0)}
def normalised(text, side):
    out = []
    for line in text.split("\n"):
        if line.lstrip().startswith("#"):
            stripped = line.rstrip(" \t") # not "\r": a line-end difference must stay visible
            if stripped != line: counts[side][KINDS[2]] += 1
            m = MARKER.match(stripped)
            if m:
                stripped = m.group(1).rstrip()
                counts[side][KINDS[0]] += 1
            if ENDIF.match(stripped):
                stripped = "#endif"
                counts[side][KINDS[1]] += 1
            line = stripped
        out.append(line)
    return "\n".join(out)
def files(root):
    return sorted(os.path.relpath(os.path.join(d, f), root) for d, _, fs in os.walk(root) for f in fs)
fb, fh = files(base), files(head)
ok = fb == fh
if not ok:
    print("file lists differ:", sorted(set(fb) ^ set(fh)))
cs = changed = 0
for rel in sorted(set(fb) & set(fh)):
    a = open(os.path.join(base, rel), "rb").read()
    b = open(os.path.join(head, rel), "rb").read()
    if not rel.endswith(".cs"):
        if a != b:
            ok = False; print("differs:", rel)
        continue
    cs += 1
    if a != b: changed += 1
    na, nb = normalised(a.decode("utf-8"), "base"), normalised(b.decode("utf-8"), "head")
    if na != nb:
        ok = False
        la, lb = na.split("\n"), nb.split("\n")
        i = next((k for k in range(min(len(la), len(lb))) if la[k] != lb[k]), min(len(la), len(lb)))
        print("differs after normalisation: %s(%d)\n  base: %s\n  head: %s" % (rel, i + 1, la[i] if i < len(la) else "(end)", lb[i] if i < len(lb) else "(end)"))
print("%d files (%d .cs, %d other); %d .cs files differ as text; all equal after normalisation, the others byte for byte: %s" % (len(fb), cs, len(fb) - cs, changed, "yes" if ok else "NO"))
for side in ("base", "head"):
    print("%s, directive comments removed: %s" % (side, ", ".join("%s %d" % (k, v) for k, v in counts[side].items())))
sys.exit(0 if ok else 1)
PY

echo
echo "== 2. NOPE.Runtime.dll in 15 define combinations"
# name | project under dotnet/src | NopeDefines | other properties (space-separated)
# #7 is a Unity project with UniTask but without the web-request module. The API files of dotnet/api have no set for
# it (the unitask set lists the UniTask adapters of that module), so that build runs without analyzers, which do not
# change the IL.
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
sha() { if command -v shasum > /dev/null; then shasum -a 256 "$1"; else sha256sum "$1"; fi | cut -c1-16; }
mkdir -p "$WORK/out"
equal=0; n=0
printf '%-3s %-40s %-16s %-16s %s\n' "#" "defines" "base sha256" "head sha256" "equal"
for combo in "${COMBOS[@]}"; do
  IFS='|' read -r name project defines extra <<< "$combo"
  n=$((n + 1))
  build "$WORK/base/Packages/Unity-NOPE/Runtime" "$project" "$defines" "$extra" "$WORK/out/$n-base.dll"
  build "$WORK/head/Packages/Unity-NOPE/Runtime" "$project" "$defines" "$extra" "$WORK/out/$n-head.dll"
  hb=$(sha "$WORK/out/$n-base.dll"); hh=$(sha "$WORK/out/$n-head.dll")
  same=no; cmp -s "$WORK/out/$n-base.dll" "$WORK/out/$n-head.dll" && { same=yes; equal=$((equal + 1)); }
  printf '%-3s %-40s %-16s %-16s %s\n' "$n" "$name" "$hb" "$hh" "$same"
done
distinct=$(for f in "$WORK"/out/*-head.dll; do sha "$f"; done | sort -u | wc -l | tr -d ' ')
echo "$equal of $n combinations equal byte for byte; $distinct distinct DLLs among the $n combinations"

echo
echo "== Control: head's runtime with one condition changed per backend must give other DLLs"
cp -R "$WORK/head" "$WORK/control"
python3 -I - "$WORK/control/Packages/Unity-NOPE/Runtime/Core/Result/ResultExtensions.Tap.cs" <<'PY'
import sys
p = sys.argv[1]
s = open(p, encoding="utf-8").read()
for backend in ("NOPE_UNITASK", "NOPE_AWAITABLE"):
    start = s.index("#if " + backend + " // generated from", s.index("namespace "))
    i = s.index("if (result.IsSuccess)", start)
    s = s[:i] + "if (!result.IsFailure)" + s[i + len("if (result.IsSuccess)"):]
open(p, "w", encoding="utf-8").write(s)
PY
control=differs
build "$WORK/control/Packages/Unity-NOPE/Runtime" NOPE.Runtime "NOPE_UNITASK%3BNOPE_SYNC_FAST_PATH" "" "$WORK/out/control-unitask.dll"
cmp -s "$WORK/out/control-unitask.dll" "$WORK/out/4-head.dll" && control=EQUAL
echo "UNITASK + SYNC_FAST_PATH, 'if (result.IsSuccess)' -> 'if (!result.IsFailure)' in one Tap overload: $(sha "$WORK/out/control-unitask.dll") ($(cmp -s "$WORK/out/control-unitask.dll" "$WORK/out/4-head.dll" && echo EQUAL || echo differs) from #4)"
build "$WORK/control/Packages/Unity-NOPE/Runtime" NOPE.Runtime.Awaitable "NOPE_AWAITABLE" "" "$WORK/out/control-awaitable.dll"
cmp -s "$WORK/out/control-awaitable.dll" "$WORK/out/8-head.dll" && control=EQUAL
echo "AWAITABLE (stub), the same change in the Awaitable block: $(sha "$WORK/out/control-awaitable.dll") ($(cmp -s "$WORK/out/control-awaitable.dll" "$WORK/out/8-head.dll" && echo EQUAL || echo differs) from #8)"

echo
if [ "$text_ok" = 0 ] && [ "$equal" = "$n" ] && [ "$control" = differs ]; then
  echo "PROVED: the text is equal up to directive comments, and all $n DLLs are equal byte for byte."
else
  echo "NOT PROVED"; exit 1
fi
