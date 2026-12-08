#!/usr/bin/env bash
# Builds the dummy libraries used by the NuGet/identity probes (Part 2) into work/dummy (DLLs) and work/feed (nupkgs).
#   Dummy.Core.dll    origin=upm-embed    a precompiled DLL to embed in UPM packages / Assets/Plugins
#   Dummy.Plugin.dll  origin=plugin       a plain DLL in Assets/Plugins (versionDefines test)
#   Dummy.Core.1.2.3.nupkg  origin=nuget  the same assembly identity shipped as a NuGet package
#   Dummy.UsesUnity.1.0.0.nupkg           a NuGet package whose DLL references UnityEngine.CoreModule (MSBU0006 test)
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
B="$HERE/work/dummy-build"; OUT="$HERE/work/dummy"; FEED="$HERE/work/feed"
rm -rf "$B"; mkdir -p "$B" "$OUT" "$FEED"
build() { # name origin assemblyName
  rm -rf "$B/$1"; cp -R "$HERE/dummy/Dummy.Core" "$B/$1"
  dotnet build "$B/$1/Dummy.Core.csproj" -c Release -nologo -v q -p:Origin="$2" -p:AssemblyName="$3" > "$B/$1.log" 2>&1 || { cat "$B/$1.log"; exit 1; }
}
build core-embed upm-embed Dummy.Core; cp "$B/core-embed/bin/Release/netstandard2.0/Dummy.Core.dll" "$OUT/"
build plugin plugin Dummy.Plugin; cp "$B/plugin/bin/Release/netstandard2.0/Dummy.Plugin.dll" "$OUT/"
rm -rf "$B/core-nuget"; cp -R "$HERE/dummy/Dummy.Core" "$B/core-nuget"
dotnet pack "$B/core-nuget/Dummy.Core.csproj" -c Release -nologo -v q -p:Origin=nuget -o "$FEED" > "$B/core-nuget.log" 2>&1 || { cat "$B/core-nuget.log"; exit 1; }
rm -rf "$B/usesunity"; cp -R "$HERE/dummy/Dummy.UsesUnity" "$B/usesunity"
dotnet pack "$B/usesunity/Dummy.UsesUnity.csproj" -c Release -nologo -v q -o "$FEED" \
  -p:UnityManaged=/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/Managed > "$B/usesunity.log" 2>&1 || { cat "$B/usesunity.log"; exit 1; }
ls -l "$OUT" "$FEED"
