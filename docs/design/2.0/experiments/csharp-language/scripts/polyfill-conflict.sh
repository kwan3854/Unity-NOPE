#!/usr/bin/env bash
# Usage: polyfill-conflict.sh <unity-version> <base.rsp> <out.txt>
# Two "packages" declare the same polyfill type (System.Runtime.CompilerServices.IsExternalInit), public or internal;
# a third assembly references both and uses records. Compiled with the bundled csc and Unity's arguments.
set -euo pipefail
VER="$1"; BASE="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"; OUT="$(cd "$(dirname "$3")" && pwd)/$(basename "$3")"
HERE="$(cd "$(dirname "$0")" && pwd)"; SRC="$HERE/../features-polyfill-conflict"
APP=/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents
case "$VER" in
  6000.0.*) DOTNET=$APP/NetCoreRuntime/dotnet; CSC=$APP/DotNetSdkRoslyn/csc.dll ;;
  6000.*)   DOTNET=$APP/Resources/Scripting/NetCoreRuntime/dotnet; CSC=$APP/Resources/Scripting/DotNetSdkRoslyn/csc.dll ;;
  *)        DOTNET=$APP/Resources/Scripting/DotNetSdk/dotnet; CSC=$APP/Resources/Scripting/DotNetSdk/sdk/10.0.303/Roslyn/bincore/csc.dll ;;
esac
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
c() { # name, extra args...
  local name="$1"; shift
  local log; log="$("$DOTNET" exec "$CSC" /nostdlib /noconfig -nologo "@$BASE" -langversion:9.0 -out:"$T/$name.dll" "$@" 2>&1 | grep -v USG0001 || true)"
  if [ -f "$T/$name.dll" ]; then echo "$name: compiles"; else echo "$name: ERROR"; fi
  echo "$log" | grep -E 'error|warning' | sed -E 's|^.*/features-polyfill-conflict/||; s/^/    /' | head -4 || true
}
cd "$SRC"
{
echo "# Unity $VER, csc $("$DOTNET" exec "$CSC" -version), -langversion:9.0, Unity's references ($(basename "$BASE"))"
c PolyA PolyPublic.cs; c PolyB PolyPublic.cs; c PolyAi PolyInternal.cs; c PolyBi PolyInternal.cs
echo "## consumer references two packages that both declare a PUBLIC IsExternalInit"
c C1_public_noown Consumer.cs -r:"$T/PolyA.dll" -r:"$T/PolyB.dll"
c C2_public_own   Consumer.cs OwnPolyfill.cs -r:"$T/PolyA.dll" -r:"$T/PolyB.dll"
echo "## consumer references one package with a PUBLIC IsExternalInit"
c C5_onepublic_noown Consumer.cs -r:"$T/PolyA.dll"
echo "## consumer references two packages that both declare an INTERNAL IsExternalInit"
c C3_internal_noown Consumer.cs -r:"$T/PolyAi.dll" -r:"$T/PolyBi.dll"
c C4_internal_own   Consumer.cs OwnPolyfill.cs -r:"$T/PolyAi.dll" -r:"$T/PolyBi.dll"
} > "$OUT"
cat "$OUT"
