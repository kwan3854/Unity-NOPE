#!/usr/bin/env bash
# Part 2 project: a UPM package with NuGet-shaped dependencies. Re-run with another scenario to switch; files of other
# scenarios are removed. Run build-dummy.sh first.
#   usage: setup-nuget-project.sh <project-dir> <scenario>
# Scenarios (every one includes "base"):
#   base              com.probe.usescfe (file:) depends on org.nuget.csharpfunctionalextensions 3.7.0 from OpenUPM (scoped
#                     registry in the project manifest); asmdef UsesCfe: overrideReferences + precompiledReferences, and
#                     versionDefines on the org.nuget package, on a plain DLL name (Dummy.Plugin, in Assets/Plugins) and on
#                     an assembly name (CSharpFunctionalExtensions)
#   dup-embed         + two UPM packages that both embed Dummy.Core.dll
#   dup-embed-diff    + the same, but the two embedded Dummy.Core.dll differ (origin upm-embed vs. the build packed in the feed)
#   identity          + a UPM package with a source asmdef named Dummy.Core, and Assets/Plugins/Dummy.Core.dll
#   Unity 7 only (MSBuild):
#   nuget-project     + UnityProject.Build.props: <PackageReference CSharpFunctionalExtensions 3.7.0>, NuGet.config sources;
#                       Assets/Scripts/UseNuget.cs uses it (CFE is then present from NuGet AND from OpenUPM)
#   nuget-only        nuget-project without com.probe.usescfe / OpenUPM
#   nuget-identity    nuget-only + PackageReference Dummy.Core 1.2.3 (local feed) + UPM source asmdef Dummy.Core
#   nuget-unity       nuget-only + PackageReference Dummy.UsesUnity 1.0.0 (its DLL references UnityEngine.CoreModule)
#   nuget-in-package  nuget-only + package com.probe.nudep whose NuDep.Build.props adds <PackageReference Dummy.Core>
#   nuget-bcl         nuget-only + PackageReference System.Runtime.CompilerServices.Unsafe 6.0.0 and
#                       Microsoft.Bcl.AsyncInterfaces 8.0.0, and a UPM package embedding Microsoft.Bcl.AsyncInterfaces.dll 9.0.0
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
P="$1"; S="$2"; mkdir -p "$P"; P="$(cd "$P" && pwd)"
DUMMY="$HERE/work/dummy"; FEED="$HERE/work/feed"
[ -f "$DUMMY/Dummy.Core.dll" ] || { echo "run build-dummy.sh first" >&2; exit 1; }
LP="$P/LocalPackages"; AS="$P/Assets"
rm -rf "$LP" "$AS/Plugins" "$AS/Scripts" "$AS/Editor" "$P/UnityProject.Build.props"
mkdir -p "$LP" "$AS/Plugins" "$AS/Scripts" "$AS/Editor" "$P/Packages"
cp "$HERE/unity/Nuget/NugetProbe.cs" "$AS/Editor/"
cp "$DUMMY/Dummy.Plugin.dll" "$AS/Plugins/"

with_openupm=1; deps=""
case "$S" in nuget-only|nuget-identity|nuget-unity|nuget-in-package|nuget-bcl) with_openupm=0;; esac

if [ $with_openupm = 1 ]; then
  U="$LP/com.probe.usescfe"; mkdir -p "$U/Runtime"
  printf '{ "name": "com.probe.usescfe", "version": "1.0.0", "displayName": "Probe uses CFE", "unity": "6000.0",\n  "dependencies": { "org.nuget.csharpfunctionalextensions": "3.7.0" } }\n' > "$U/package.json"
  cat > "$U/Runtime/UsesCfe.asmdef" <<'JSON'
{
  "name": "UsesCfe",
  "references": [],
  "overrideReferences": true,
  "precompiledReferences": ["CSharpFunctionalExtensions.dll"],
  "autoReferenced": true,
  "versionDefines": [
    { "name": "org.nuget.csharpfunctionalextensions", "expression": "3.0.0", "define": "HAS_CFE_PKG" },
    { "name": "Dummy.Plugin", "expression": "", "define": "HAS_DUMMY_PLUGIN" },
    { "name": "CSharpFunctionalExtensions", "expression": "", "define": "HAS_CFE_ASM" },
    { "name": "Unity", "expression": "7000.0", "define": "HAS_UNITY_7" }
  ]
}
JSON
  cat > "$U/Runtime/UsesCfe.cs" <<'CS'
#if HAS_CFE_PKG
using CSharpFunctionalExtensions; // Map is an extension method
#endif
namespace UsesCfe
{
    public static class Api
    {
        public static string Run()
        {
#if HAS_CFE_PKG
            var r = CSharpFunctionalExtensions.Result.Success(41).Map(x => x + 1);
            return "CFE call ok: value=" + r.Value + " from " + typeof(CSharpFunctionalExtensions.Result).Assembly.GetName().FullName;
#else
            return "HAS_CFE_PKG not defined";
#endif
        }
    }
}
CS
  deps="$deps\"com.probe.usescfe\": \"file:../LocalPackages/com.probe.usescfe\","
fi

embed_pkg() { # name dll
  local d="$LP/$1"; mkdir -p "$d/Plugins"
  printf '{ "name": "%s", "version": "1.0.0", "displayName": "%s", "unity": "6000.0" }\n' "$1" "$1" > "$d/package.json"
  cp "$2" "$d/Plugins/"
  deps="$deps\"$1\": \"file:../LocalPackages/$1\","
}
src_core_pkg() { # UPM package with a source asmdef named Dummy.Core
  local d="$LP/com.probe.dummycore-src"; mkdir -p "$d/Runtime"
  printf '{ "name": "com.probe.dummycore-src", "version": "1.0.0", "displayName": "Dummy.Core source", "unity": "6000.0" }\n' > "$d/package.json"
  printf '{ "name": "Dummy.Core", "references": [], "autoReferenced": true, "noEngineReferences": true }\n' > "$d/Runtime/Dummy.Core.asmdef"
  cp "$HERE/dummy/Dummy.Core/Info.cs" "$d/Runtime/"
  printf 'namespace Dummy.Core { public static class Origin { public const string Value = "upm-source"; } }\n' > "$d/Runtime/Origin.cs"
  deps="$deps\"com.probe.dummycore-src\": \"file:../LocalPackages/com.probe.dummycore-src\","
}
nuget_props() { # PackageReference items... -> UnityProject.Build.props + NuGet.config sources
  { echo '<Project>'
    echo '  <PropertyGroup><DefineConstants>$(DefineConstants);PROBE_USE_CFE</DefineConstants></PropertyGroup>'
    echo '  <ItemGroup>'
    for item in "$@"; do echo "    $item"; done
    echo '  </ItemGroup>'
    echo '</Project>'; } > "$P/UnityProject.Build.props"
  cat > "$AS/Scripts/UseNuget.cs" <<'CS'
#if PROBE_USE_CFE
using CSharpFunctionalExtensions;
#endif
namespace ProbeApp
{
    public static class UseNuget
    {
        public static string Run()
        {
#if PROBE_USE_CFE
            var r = CSharpFunctionalExtensions.Result.Success(1).Map(x => x + 1);
            return "Assembly-CSharp CFE via PackageReference ok: " + r.Value + " from " + typeof(CSharpFunctionalExtensions.Result).Assembly.Location;
#else
            return "PROBE_USE_CFE not defined";
#endif
        }
    }
}
CS
  # Unity rewrites the "Unity Source" entry; whether it keeps other sources is part of the test.
  if [ -f "$P/NuGet.config" ] && ! grep -q 'probe-feed' "$P/NuGet.config"; then
    python3 -I - "$P/NuGet.config" "$FEED" <<'PY'
import sys
p, feed = sys.argv[1], sys.argv[2]
s = open(p, encoding='utf-8-sig').read()
s = s.replace('</packageSources>', '        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />\n        <add key="probe-feed" value="%s" />\n    </packageSources>' % feed)
open(p, 'w', encoding='utf-8').write(s)
PY
  fi
}

case "$S" in
base) ;;
dup-embed) embed_pkg com.probe.embed1 "$DUMMY/Dummy.Core.dll"; embed_pkg com.probe.embed2 "$DUMMY/Dummy.Core.dll";;
dup-embed-diff)
  mkdir -p "$DUMMY/nuget-origin"; (cd "$DUMMY/nuget-origin" && unzip -oq "$FEED/Dummy.Core.1.2.3.nupkg" 'lib/netstandard2.0/Dummy.Core.dll')
  embed_pkg com.probe.embed1 "$DUMMY/Dummy.Core.dll"; embed_pkg com.probe.embed2 "$DUMMY/nuget-origin/lib/netstandard2.0/Dummy.Core.dll";;
identity) src_core_pkg; cp "$DUMMY/Dummy.Core.dll" "$AS/Plugins/";;
nuget-project|nuget-only) nuget_props '<PackageReference Include="CSharpFunctionalExtensions" Version="3.7.0" />';;
nuget-identity) nuget_props '<PackageReference Include="CSharpFunctionalExtensions" Version="3.7.0" />' '<PackageReference Include="Dummy.Core" Version="1.2.3" />'; src_core_pkg;;
nuget-unity) nuget_props '<PackageReference Include="CSharpFunctionalExtensions" Version="3.7.0" />' '<PackageReference Include="Dummy.UsesUnity" Version="1.0.0" />';;
nuget-in-package)
  nuget_props '<PackageReference Include="CSharpFunctionalExtensions" Version="3.7.0" />'
  d="$LP/com.probe.nudep"; mkdir -p "$d/Runtime"
  printf '{ "name": "com.probe.nudep", "version": "1.0.0", "displayName": "NuGet dep via Build.props", "unity": "6000.0" }\n' > "$d/package.json"
  printf '{ "name": "NuDep", "references": [], "autoReferenced": true }\n' > "$d/Runtime/NuDep.asmdef"
  printf 'namespace NuDep { public static class Api { public static string Run() { return "NuDep compiled"; } } }\n' > "$d/Runtime/NuDep.cs"
  printf '<Project>\n  <ItemGroup>\n    <PackageReference Include="Dummy.Core" Version="1.2.3" />\n  </ItemGroup>\n</Project>\n' > "$d/Runtime/NuDep.Build.props"
  deps="$deps\"com.probe.nudep\": \"file:../LocalPackages/com.probe.nudep\",";;
nuget-bcl)
  nuget_props '<PackageReference Include="CSharpFunctionalExtensions" Version="3.7.0" />' '<PackageReference Include="System.Runtime.CompilerServices.Unsafe" Version="6.0.0" />' '<PackageReference Include="Microsoft.Bcl.AsyncInterfaces" Version="8.0.0" />'
  mkdir -p "$HERE/work-u7/downloads/mbai"
  [ -f "$HERE/work-u7/downloads/mbai/pkg.nupkg" ] || curl -sL -o "$HERE/work-u7/downloads/mbai/pkg.nupkg" https://api.nuget.org/v3-flatcontainer/microsoft.bcl.asyncinterfaces/9.0.0/microsoft.bcl.asyncinterfaces.9.0.0.nupkg
  (cd "$HERE/work-u7/downloads/mbai" && unzip -oq pkg.nupkg 'lib/netstandard2.1/Microsoft.Bcl.AsyncInterfaces.dll')
  embed_pkg com.probe.embedmbai "$HERE/work-u7/downloads/mbai/lib/netstandard2.1/Microsoft.Bcl.AsyncInterfaces.dll";;
*) echo "unknown scenario $S" >&2; exit 2;;
esac

deps="${deps%,}"
scoped=""
[ $with_openupm = 1 ] && scoped='"scopedRegistries": [ { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["org.nuget"] } ],'
printf '{\n  %s\n  "dependencies": { %s }\n}\n' "$scoped" "$deps" > "$P/Packages/manifest.json"
echo "scenario $S ready in $P"
