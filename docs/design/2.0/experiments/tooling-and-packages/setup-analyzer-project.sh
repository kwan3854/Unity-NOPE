#!/usr/bin/env bash
# Creates the analyzer/generator scope project (Part 1) plus the static-state probe (Part 3).
#   usage: setup-analyzer-project.sh <project-dir> [analyzer-dir]   (analyzer-dir defaults to work/analyzers; run build-analyzer.sh first)
# Use one project folder per Unity version (a Library must not be shared between Unity 6 and Unity 7).
#
# Layout (analyzer DLL tags in brackets; every DLL is labelled RoslynAnalyzer with all platforms off):
#   LocalPackages/com.probe.pkga       file: folder package, asmdef ProbePkgA (autoReferenced), [A] in Runtime/Analyzers/   case (a)
#   LocalPackages/com.probe.pkgt-1.0.0.tgz  tarball (immutable PackageCache copy), asmdef ProbePkgT (autoReferenced false), [T]
#   LocalPackages/com.probe.pkgb       file: folder package without any asmdef, [B] in Analyzers/                          case (b)
#   LocalPackages/com.probe.pkgplain   file: folder package, asmdef ProbePkgPlain, no analyzer; static-state probe
#   Assets/Analyzers                   [C] in Assets, outside any asmdef folder                                            case (c)
#   Assets/Analyzers/Versions          [V38 V43 V44 V48 V412 V414 V50 V56 V59] one per Microsoft.CodeAnalysis version
#   Assets/AppRef      asmdef AppRef -> ProbePkgA, ProbePkgT   (rootNamespace, own .ruleset, csc.rsp define)
#   Assets/AppNoRef    asmdef AppNoRef -> nothing
#   Assets/AppIndirect asmdef AppIndirect -> AppRef only
#   Assets/Scripts     Assembly-CSharp;  Assets/Editor  Assembly-CSharp-Editor
# Severity mechanisms, one marker rule each (tag C): M1 none (control), M2 Assets/Default.ruleset, M3 <project>/.editorconfig,
# M4 <project>/.globalconfig, M5 Assets/AppRef/AppRef.ruleset. Tag A: PAM3 in <pkga>/.editorconfig. #pragma: PragmaSample.cs.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
P="$1"; AN="${2:-$HERE/work/analyzers}"
mkdir -p "$P"; P="$(cd "$P" && pwd)"
[ -f "$AN/Probe.Analyzers.C.dll" ] || { echo "run build-analyzer.sh first" >&2; exit 1; }
mkdir -p "$P/Assets" "$P/Packages" "$P/LocalPackages"
guid() { uuidgen | tr -d '-' | tr 'A-Z' 'a-z'; }

analyzer_meta() { # dll path
cat > "$1.meta" <<YAML
fileFormatVersion: 2
guid: $(guid)
labels:
- RoslynAnalyzer
PluginImporter:
  externalObjects: {}
  serializedVersion: 2
  iconMap: {}
  executionOrder: {}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      Any:
    second:
      enabled: 0
      settings: {}
  - first:
      Editor: Editor
    second:
      enabled: 0
      settings:
        DefaultValueInitialized: true
  userData:
  assetBundleName:
  assetBundleVariant:
YAML
}
generic_meta() { # path ; an immutable (tarball) package needs a .meta for every file and folder
  if [ -d "$1" ]; then printf 'fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$(guid)" > "$1.meta"
  else
    case "$1" in
      *.cs) printf 'fileFormatVersion: 2\nguid: %s\nMonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$(guid)" > "$1.meta";;
      *.asmdef) printf 'fileFormatVersion: 2\nguid: %s\nAssemblyDefinitionImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$(guid)" > "$1.meta";;
      *package.json) printf 'fileFormatVersion: 2\nguid: %s\nPackageManifestImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$(guid)" > "$1.meta";;
      *) printf 'fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$(guid)" > "$1.meta";;
    esac
  fi
}

sample() { # dir namespace : discarded [MustUseResult] call, ?. on a UnityEngine.Object, SeverityMarker1..5
mkdir -p "$1"
cat > "$1/Sample.cs" <<CS
namespace $2
{
    [System.AttributeUsage(System.AttributeTargets.Method)]
    internal sealed class MustUseResultAttribute : System.Attribute { }

    public static class Sample
    {
        [MustUseResult] static int Make() { return 1; }

        public static string Run(UnityEngine.Object o)
        {
            Make();
            return o?.name;
        }
    }

    internal class SeverityMarker1 { }
    internal class SeverityMarker2 { }
    internal class SeverityMarker3 { }
    internal class SeverityMarker4 { }
    internal class SeverityMarker5 { }
}
CS
}
asmdef() { # path name references-json autoReferenced [rootNamespace]
  mkdir -p "$(dirname "$1")"
  printf '{\n  "name": "%s",\n  "rootNamespace": "%s",\n  "references": [%s],\n  "autoReferenced": %s\n}\n' "$2" "${5:-}" "$3" "$4" > "$1"
}

# ---------------------------------------------------------------- packages
LP="$P/LocalPackages"; rm -rf "$LP"; mkdir -p "$LP"

A="$LP/com.probe.pkga"; mkdir -p "$A/Runtime/Analyzers"
printf '{ "name": "com.probe.pkga", "version": "1.0.0", "displayName": "Probe Pkg A", "unity": "6000.0" }\n' > "$A/package.json"
asmdef "$A/Runtime/ProbePkgA.asmdef" ProbePkgA '' true
sample "$A/Runtime" ProbePkgA.Code
cp "$AN/Probe.Analyzers.A.dll" "$A/Runtime/Analyzers/"; analyzer_meta "$A/Runtime/Analyzers/Probe.Analyzers.A.dll"
printf 'from package A\n' > "$A/Runtime/PkgSettings.Probe.Analyzers.A.additionalfile"
printf -- '-define:PROBE_ASMDEF_DEFINE\n-features:InterceptorsNamespaces=ProbePkgA.FromCscRsp\n' > "$A/Runtime/csc.rsp"
printf 'root = true\n[*.cs]\ndotnet_diagnostic.PAM3.severity = none\n' > "$A/.editorconfig"
# Unity 7 (MSBuild): {AssemblyName}.Build.props next to the asmdef, imported by projects that reference ProbePkgA.
cat > "$A/Runtime/ProbePkgA.Build.props" <<'XML'
<Project>
  <PropertyGroup>
    <ProbeSettingPkgA>FromProbePkgA.Build.props</ProbeSettingPkgA>
    <InterceptorsNamespaces>$(InterceptorsNamespaces);ProbePkgA.FromBuildProps</InterceptorsNamespaces>
  </PropertyGroup>
  <ItemGroup>
    <CompilerVisibleProperty Include="ProbeSettingPkgA" />
  </ItemGroup>
</Project>
XML

T="$LP/build-pkgt/package"; rm -rf "$LP/build-pkgt"; mkdir -p "$T/Runtime/Analyzers"
printf '{ "name": "com.probe.pkgt", "version": "1.0.0", "displayName": "Probe Pkg T (tarball)", "unity": "6000.0" }\n' > "$T/package.json"
asmdef "$T/Runtime/ProbePkgT.asmdef" ProbePkgT '' false
sample "$T/Runtime" ProbePkgT.Code
cp "$AN/Probe.Analyzers.T.dll" "$T/Runtime/Analyzers/"
analyzer_meta "$T/Runtime/Analyzers/Probe.Analyzers.T.dll"
for f in "$T/package.json" "$T/Runtime" "$T/Runtime/ProbePkgT.asmdef" "$T/Runtime/Sample.cs" "$T/Runtime/Analyzers"; do generic_meta "$f"; done
(cd "$LP/build-pkgt" && COPYFILE_DISABLE=1 tar -czf "$LP/com.probe.pkgt-1.0.0.tgz" package)
rm -rf "$LP/build-pkgt"

B="$LP/com.probe.pkgb"; mkdir -p "$B/Analyzers"
printf '{ "name": "com.probe.pkgb", "version": "1.0.0", "displayName": "Probe Pkg B (no asmdef)", "unity": "6000.0" }\n' > "$B/package.json"
cp "$AN/Probe.Analyzers.B.dll" "$B/Analyzers/"; analyzer_meta "$B/Analyzers/Probe.Analyzers.B.dll"

PL="$LP/com.probe.pkgplain"; mkdir -p "$PL/Runtime"
printf '{ "name": "com.probe.pkgplain", "version": "1.0.0", "displayName": "Probe Pkg Plain", "unity": "6000.0" }\n' > "$PL/package.json"
asmdef "$PL/Runtime/ProbePkgPlain.asmdef" ProbePkgPlain '' true
sample "$PL/Runtime" ProbePkgPlain.Code
cp "$HERE/unity/PkgPlain/PkgStatics.cs" "$PL/Runtime/"

if [ ! -f "$P/Packages/manifest.json" ]; then
cat > "$P/Packages/manifest.json" <<'JSON'
{
  "dependencies": {
    "com.probe.pkga": "file:../LocalPackages/com.probe.pkga",
    "com.probe.pkgb": "file:../LocalPackages/com.probe.pkgb",
    "com.probe.pkgplain": "file:../LocalPackages/com.probe.pkgplain",
    "com.probe.pkgt": "file:../LocalPackages/com.probe.pkgt-1.0.0.tgz"
  }
}
JSON
fi

# ---------------------------------------------------------------- Assets
AS="$P/Assets"
rm -rf "$AS/Analyzers" "$AS/AppRef" "$AS/AppNoRef" "$AS/AppIndirect" "$AS/Scripts" "$AS/Editor" "$AS/AdditionalFiles"
mkdir -p "$AS/Analyzers/Versions" "$AS/Scripts" "$AS/Editor" "$AS/AdditionalFiles"
cp "$AN/Probe.Analyzers.C.dll" "$AS/Analyzers/"; analyzer_meta "$AS/Analyzers/Probe.Analyzers.C.dll"
for v in V38 V43 V44 V48 V412 V414 V50 V56 V59; do
  cp "$AN/Probe.Analyzers.$v.dll" "$AS/Analyzers/Versions/"; analyzer_meta "$AS/Analyzers/Versions/Probe.Analyzers.$v.dll"
done
printf 'for C\n' > "$AS/AdditionalFiles/Settings.Probe.Analyzers.C.additionalfile"
printf 'for A\n' > "$AS/AdditionalFiles/ForA.Probe.Analyzers.A.additionalfile"
printf 'no analyzer name\n' > "$AS/AdditionalFiles/NoName.additionalfile"

sample "$AS/Scripts" ProbeApp.Main
cp "$HERE/unity/Runtime/"*.cs "$AS/Scripts/"
cat > "$AS/Scripts/PragmaSample.cs" <<'CS'
namespace ProbeApp.Pragma
{
    [System.AttributeUsage(System.AttributeTargets.Method)]
    internal sealed class MustUseResultAttribute : System.Attribute { }

    public static class PragmaSample
    {
        [MustUseResult] static int Make() { return 1; }

        public static void Run()
        {
#pragma warning disable PCW1
            Make(); // PCW1 must not be reported here; PV43W1 etc. still are
#pragma warning restore PCW1
        }
    }
}
CS
cp "$HERE/unity/Editor/"*.cs "$AS/Editor/"

asmdef "$AS/AppRef/AppRef.asmdef" AppRef '"ProbePkgA","ProbePkgT"' true Probe.AppRootNs
sample "$AS/AppRef" ProbeApp.AppRef
printf -- '-define:PROBE_ASMDEF_DEFINE\n' > "$AS/AppRef/csc.rsp"
asmdef "$AS/AppNoRef/AppNoRef.asmdef" AppNoRef '' true
sample "$AS/AppNoRef" ProbeApp.AppNoRef
asmdef "$AS/AppIndirect/AppIndirect.asmdef" AppIndirect '"AppRef"' true
sample "$AS/AppIndirect" ProbeApp.AppIndirect

ruleset() { # path rule-id
cat > "$1" <<XML
<?xml version="1.0" encoding="utf-8"?>
<RuleSet Name="Probe" Description="probe" ToolsVersion="10.0">
  <Rules AnalyzerId="Probe.Analyzers.C" RuleNamespace="Probe.Analyzers.C">
    <Rule Id="$2" Action="None" />
  </Rules>
</RuleSet>
XML
}
ruleset "$AS/Default.ruleset" PCM2
ruleset "$AS/AppRef/AppRef.ruleset" PCM5
printf 'root = true\n\n[*.cs]\ndotnet_diagnostic.PCM3.severity = none\n' > "$P/.editorconfig"
printf 'is_global = true\ndotnet_diagnostic.PCM4.severity = none\n' > "$P/.globalconfig"
# Unity 7 (MSBuild): project-wide props for non-package projects.
cat > "$P/UnityProject.Build.props" <<'XML'
<Project>
  <PropertyGroup>
    <ProbeSettingRoot>FromUnityProject.Build.props</ProbeSettingRoot>
  </PropertyGroup>
  <ItemGroup>
    <CompilerVisibleProperty Include="ProbeSettingRoot" />
  </ItemGroup>
</Project>
XML
echo "project ready: $P"
