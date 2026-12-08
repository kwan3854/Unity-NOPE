#!/usr/bin/env bash
# Usage: u7-csc-args.sh <unity-7-project> <path/to/X.gen.csproj> <out.json> [Configuration]
# Asks Unity 7's bundled MSBuild for the exact csc arguments of one generated project without compiling it
# (design-time: ProvideCommandLineArgs + SkipCompilerExecution), plus the properties that decide the language.
set -euo pipefail
PROJ="$1"; CSPROJ="$2"; OUT="$3"; CONF="${4:-Debug}"
D=/Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/DotNetSdk
export DOTNET_CLI_UI_LANGUAGE=en DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
T="$(mktemp -d)"
cd "$PROJ"
perl -e 'alarm shift; exec @ARGV' 600 "$D/dotnet" msbuild "$CSPROJ" -nologo -nodeReuse:false \
  "-t:ResolveReferences;CoreCompile" -p:Configuration="$CONF" -p:BuildProjectReferences=false \
  -p:ProvideCommandLineArgs=true -p:SkipCompilerExecution=true -p:UseSharedCompilation=false \
  -p:IntermediateOutputPath="$T/" \
  -getItem:CscCommandLineArgs -getProperty:LangVersion -getProperty:TargetFramework -getProperty:Nullable \
  -getProperty:TreatWarningsAsErrors -getProperty:WarningsAsErrors -getProperty:NoWarn -getProperty:WarningLevel \
  -getProperty:InterceptorsNamespaces -getProperty:Features -getProperty:AllowUnsafeBlocks -getProperty:CurrentPackageName \
  -getProperty:ImportDirectoryBuildProps -getProperty:DefineConstants > "$OUT"
rm -rf "$T"
