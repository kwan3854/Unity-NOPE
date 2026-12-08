#!/usr/bin/env bash
# Creates (or refreshes) a throwaway Unity project that compiles the audit scenarios against the package in this
# repository.
#   usage: setup-unity-project.sh <target-dir> <path-to-UniTask-package-folder> [variant]
# The UniTask folder is the one that contains its package.json (src/UniTask/Assets/Plugins/UniTask in the UniTask repo).
# The optional third argument is used by code-size.sh to build one player per configuration:
#   all (default)               every API variant, all scenarios
#   current | next | nextinl    one API variant, without the semantics probes; add "-sync" (for example
#                               current-sync) to leave the async scenarios out as well
#   none                        no scenarios, no probes: neither NOPE nor UniTask is referenced
#   root-unitask                like none, but the UniTask assembly is kept in the player
#   root-nope                   like root-unitask, and NOPE.Runtime is kept too (nothing in it is called)
# Re-running the script replaces Assets/Audit and leaves the rest of the project alone.
set -euo pipefail
TARGET="$1"; UNITASK="$2"; VARIANTS="${3:-all}"; NOASYNC=""; ROOTS=""
case "$VARIANTS" in
  *-sync)       VARIANTS="${VARIANTS%-sync}"; NOASYNC=";AUDIT_NO_ASYNC";;
  root-unitask) VARIANTS=none; ROOTS="AUDIT_ROOT_UNITASK";;
  root-nope)    VARIANTS=none; ROOTS="AUDIT_ROOT_UNITASK;AUDIT_ROOT_NOPE";;
esac
HERE="$(cd "$(dirname "$0")" && pwd)"; SRC="$HERE/../src"; REPO="$(cd "$HERE/../../../../.." && pwd)"

rm -rf "$TARGET/Assets/Audit" "$TARGET/Assets/Audit.meta"
mkdir -p "$TARGET/Assets/Audit" "$TARGET/Assets/Editor" "$TARGET/Packages" "$TARGET/ProjectSettings"

# Refresh the local package copy on every run so runtime edits are always built, while preventing Unity 7 from
# writing NOPE.Runtime.gen.csproj into the repository's Packages/Unity-NOPE/Runtime folder.
mkdir -p "$TARGET/LocalPackages/Unity-NOPE"
rsync -a --delete --exclude='*.gen.csproj' --exclude='*.gen.csproj.meta' \
  "$REPO/Packages/Unity-NOPE/" "$TARGET/LocalPackages/Unity-NOPE/"
find "$TARGET/LocalPackages/Unity-NOPE" \( -name '*.gen.csproj' -o -name '*.gen.csproj.meta' \) -delete

# Written once: Unity adds its default packages to this file on first import, and they must stay the same for
# every build that is compared.
if [ ! -f "$TARGET/Packages/manifest.json" ]; then
cat > "$TARGET/Packages/manifest.json" <<JSON
{
  "dependencies": {
    "com.kwanjoong.nope": "file:../LocalPackages/Unity-NOPE",
    "com.cysharp.unitask": "file:$UNITASK"
  }
}
JSON
fi

# NOPE_UNITASK must be a project-wide define today (that is one of the audit findings). Unity rewrites this file on
# first import and drops the define again; build-players.sh patches it back.
if [ ! -f "$TARGET/ProjectSettings/ProjectSettings.asset" ]; then
cat > "$TARGET/ProjectSettings/ProjectSettings.asset" <<YAML
%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!129 &1
PlayerSettings:
  productName: NopeAudit
  companyName: NopeAudit
  scriptingDefineSymbols:
    Standalone: NOPE_UNITASK
YAML
fi

asm() { # folder, name, defines, references(json list), sources...
  local dir="$TARGET/Assets/Audit/$1"; mkdir -p "$dir"
  local name="$2" defines="$3" refs="$4"; shift 4
  cp "$@" "$dir/"
  printf '{ "name": "%s", "references": [%s], "autoReferenced": false }\n' "$name" "$refs" > "$dir/$name.asmdef"
  if [ -n "$defines" ]; then printf -- '-define:%s\n' "$defines" > "$dir/csc.rsp"; fi
}
want() { [ "$VARIANTS" = all ] || [ "$VARIANTS" = "$1" ]; }

HOST_REFS='"NopeAudit.Common","NOPE.Runtime"'; HOST_DEFS=""
asm Common NopeAudit.Common "" '' "$SRC"/Common/*.cs
if want current; then
  asm ScenariosCurrent Scenarios.Current "NOPE_UNITASK;VARIANT_CURRENT$NOASYNC" '"NOPE.Runtime","UniTask","NopeAudit.Common"' "$SRC"/Scenarios/*.cs
  HOST_REFS="$HOST_REFS,\"Scenarios.Current\""
else HOST_DEFS="${HOST_DEFS}AUDIT_NO_CURRENT;"; fi
if want next; then
  asm NopeNext      Nope.Next      "NOPE_UNITASK"              '"UniTask"'                                 "$SRC"/Prototype/*.cs
  asm ScenariosNext Scenarios.Next "NOPE_UNITASK;VARIANT_NEXT$NOASYNC" '"Nope.Next","UniTask","NopeAudit.Common"'  "$SRC"/Scenarios/*.cs
  HOST_REFS="$HOST_REFS,\"Scenarios.Next\""
else HOST_DEFS="${HOST_DEFS}AUDIT_NO_NEXT;"; fi
if want nextinl; then
  asm NopeNextInl      Nope.NextInl      "NOPE_UNITASK;NEXT_INLINE"     '"UniTask"'                                    "$SRC"/Prototype/*.cs
  asm ScenariosNextInl Scenarios.NextInl "NOPE_UNITASK;VARIANT_NEXTINL$NOASYNC" '"Nope.NextInl","UniTask","NopeAudit.Common"'  "$SRC"/Scenarios/*.cs
  HOST_REFS="$HOST_REFS,\"Scenarios.NextInl\""
else HOST_DEFS="${HOST_DEFS}AUDIT_NO_NEXTINL;"; fi

if [ -n "$ROOTS" ]; then HOST_DEFS="$HOST_DEFS$ROOTS;"; HOST_REFS="$HOST_REFS,\"UniTask\""; fi
# The probes call the shipping API themselves. A code-size build must not count that as scenario code.
if [ "$VARIANTS" != all ]; then HOST_DEFS="${HOST_DEFS}AUDIT_NO_PROBES;"; fi
asm Host NopeAudit.Host "${HOST_DEFS%;}" "$HOST_REFS" "$SRC"/Hosts/AllCases.cs "$HERE"/PlayerRunner.cs "$HERE"/Probes.cs
sed -i.bak 's/"autoReferenced": false/"autoReferenced": true/' "$TARGET/Assets/Audit/Host/NopeAudit.Host.asmdef" && rm "$TARGET/Assets/Audit/Host/NopeAudit.Host.asmdef.bak"
cp "$HERE/BuildScript.cs" "$TARGET/Assets/Editor/"
echo "created $TARGET (variants: $VARIANTS${NOASYNC:+, sync scenarios only}${ROOTS:+, roots: $ROOTS})"
