# Sourced by setup.sh, build.sh and sizes.sh. Usage: . _common.sh [unity-version]
# Unity 6 and Unity 7 get separate throwaway projects, because the two editors must not share a Library folder.
UNITY_VERSION="${1:-6000.0.85f2}"
UNITY="/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity"
CFE_VERSION="3.7.0"
case "$UNITY_VERSION" in
  7000.*)
    WORK="$HERE/work-u7"
    UNITASK_VERSION="2.5.11"   # 2.5.10 does not compile on Unity 7 (obsolete TreeView API in its editor window)
    CFE_TFM="net8.0"           # what a .NET 10 project resolves from the NuGet package; includes the ValueTask API
    EXTRA_CFE_DEFINES=";BENCH_VALUETASK"
    ;;
  *)
    WORK="$HERE/work"
    UNITASK_VERSION="2.5.10"
    CFE_TFM="netstandard2.0"   # the only CFE asset Unity 6 (.NET Standard 2.1 profile) can load
    EXTRA_CFE_DEFINES=""
    ;;
esac
CFE_DLL="$HOME/.nuget/packages/csharpfunctionalextensions/$CFE_VERSION/lib/$CFE_TFM/CSharpFunctionalExtensions.dll"
