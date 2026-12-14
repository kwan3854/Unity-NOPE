#!/usr/bin/env bash
# Usage: adapters-player-check.sh [unity-version]
# Runs the tests of NOPE's R3 and MemoryPack adapters (#88) in a macOS IL2CPP player at Managed Stripping Level High,
# with any Unity version, including one that CI does not have (Unity 7: #134).
#
# The tests are those of the coexistence project (dotnet/tests/NOPE.Coexistence/Unity): Tests/R3 (behaviour, and 0 B
# per element after subscription: R3AllocationTests, measured with a GC.Alloc ProfilerRecorder and a positive canary)
# and Tests/MemoryPack (round trips, payload plus at most one byte, .NET golden bytes, layouts). CI runs the MemoryPack
# tests in a Unity 6 IL2CPP player at High (unity-tests.yml, memorypack-il2cpp) and the R3 tests in the Editor only,
# because the R3 tests share an Editor-only assembly with the coexistence checks.
#
# The script copies the project to unity/work[-u7]/adapters (git-ignored) and changes the copy only:
# - NOPE by absolute path; VContainer and MessagePipe removed, with the coexistence files that use them (their checks
#   run in CI and are not about the adapters); no lock file and no ProjectVersion.txt, so any Editor resolves it;
# - Tests/R3 gets an assembly definition of its own for every platform, so its tests run in the player;
# - Standalone: IL2CPP, Managed Stripping Level High, -optimize+ (as the CI jobs);
# - MemoryPack's NuGet binaries staged by .github/scripts/prepare_memorypack_unity.py from a locked restore;
# - Unity 7 only: R3's and MemoryPack's own Unity packages do not compile there as they are, and the copy works around
#   them (the `7000.*` case below says how); NOPE, the adapters and the tests stay as they are.
# Then Unity builds a development player (the test framework's default), runs it and writes results.xml next to the
# copy, and the script prints one line per test. Exit code: 0 when every test passed.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
REPO="$(cd "$HERE/../../../../.." && pwd)"
P="$WORK/adapters"
NUGET="$WORK/adapters-nuget"

rm -rf "$P"
mkdir -p "$P"
cp -R "$REPO/dotnet/tests/NOPE.Coexistence/Unity/Assets" "$REPO/dotnet/tests/NOPE.Coexistence/Unity/Packages" \
  "$REPO/dotnet/tests/NOPE.Coexistence/Unity/ProjectSettings" "$P/"
rm -f "$P/Packages/packages-lock.json" "$P/ProjectSettings/ProjectVersion.txt"
for f in AllNamespaces.cs ForeignCallsWithoutNope.cs NOPE.Coexistence.asmdef Tests/CoexistenceTests.cs Tests/NOPE.Coexistence.Tests.asmdef; do
  rm -f "$P/Assets/Coexistence/$f" "$P/Assets/Coexistence/$f.meta"
done

python3 - "$P" "$REPO" <<'PY'
import json, os, sys
p, repo = sys.argv[1], sys.argv[2]
path = os.path.join(p, "Packages", "manifest.json")
m = json.load(open(path))
deps = m["dependencies"]
deps["com.kwanjoong.nope"] = "file:" + os.path.join(repo, "Packages", "Unity-NOPE")
for name in ("jp.hadashikick.vcontainer", "com.cysharp.messagepipe", "com.cysharp.messagepipe.vcontainer"):
    deps.pop(name)
json.dump(m, open(path, "w"), indent=2)
asmdef = {
    "name": "NOPE.R3.PlayerTests", "rootNamespace": "Coexistence.Tests.R3",
    "references": ["NOPE.Runtime", "NOPE.R3", "UnityEngine.TestRunner"],
    "includePlatforms": [], "excludePlatforms": [], "allowUnsafeCode": False, "overrideReferences": True,
    "precompiledReferences": ["nunit.framework.dll", "R3.dll"], "autoReferenced": False,
    "defineConstraints": ["UNITY_INCLUDE_TESTS"], "versionDefines": [], "noEngineReferences": False,
}
json.dump(asmdef, open(os.path.join(p, "Assets", "Coexistence", "Tests", "R3", "NOPE.R3.PlayerTests.asmdef"), "w"), indent=2)
settings = os.path.join(p, "ProjectSettings", "ProjectSettings.asset")
text = open(settings, encoding="utf-8").read()
for old, new in (("  scriptingBackend: {}", "  scriptingBackend:\n    Standalone: 1"),
                 ("  managedStrippingLevel: {}", "  managedStrippingLevel:\n    Standalone: 3")):
    assert old in text, old
    text = text.replace(old, new, 1)
open(settings, "w", encoding="utf-8", newline="\n").write(text)
PY
python3 -B "$REPO/.github/scripts/unity_compiler_arguments.py" \
  --project-settings "$P/ProjectSettings/ProjectSettings.asset" --target Standalone --add=-optimize+
NUGET_PACKAGES="$NUGET" dotnet restore "$REPO/dotnet/src/NOPE.MemoryPack.Plain/NOPE.MemoryPack.Plain.csproj" --locked-mode > /dev/null
python3 -B "$REPO/.github/scripts/prepare_memorypack_unity.py" --root "$REPO" --packages "$NUGET" --project "$P"

case "$UNITY_VERSION" in
  7000.*)
    # Unity 7 (7000.0.0a23, .NET 10 class libraries) does not compile two of the libraries' Unity packages as they are:
    # - org.nuget.r3 brings Microsoft.Bcl.TimeProvider, whose TimeProvider is also .NET 10's: CS0433 in R3.Unity's
    #   UnityTimeProvider.cs. R3's core goes in as a .NET 10 project resolves it, the net8.0 asset, which needs no
    #   polyfill (R3.Unity's other precompiled references are then absent, which Unity ignores).
    # - MemoryPack's source generator sees .NET 10 and writes .NET 7+ code (static abstract interface members,
    #   IFixedSizeMemoryPackable), which the netstandard2.1 MemoryPack.Core staged for Unity 6 lacks (CS0539, CS0234).
    #   MemoryPack.Core goes in as a .NET 10 project resolves it, the net8.0 asset (same .meta), which needs no
    #   System.Collections.Immutable.
    # - com.cysharp.memorypack 1.22.0 overrides MemoryPack.Core's `scoped ref` parameters without `scoped`: CS8987 in
    #   its UnityFormatters.cs. The package is embedded with `scoped` added to those six overrides.
    # None of these changes touches NOPE, the adapters or the tests.
    NUGET_PACKAGES="$NUGET" dotnet restore "$REPO/dotnet/tests/NOPE.R3.Tests/NOPE.R3.Tests.csproj" --locked-mode > /dev/null
    r3_dll=$(ls "$NUGET"/r3/*/lib/net8.0/R3.dll)
    mkdir -p "$P/Assets/Plugins/R3"
    cp "$r3_dll" "$P/Assets/Plugins/R3/R3.dll"
    cp "$(ls "$NUGET"/memorypack.core/*/lib/net8.0/MemoryPack.Core.dll)" "$P/Assets/Plugins/MemoryPack/MemoryPack.Core.dll"
    rm -f "$P/Assets/Plugins/MemoryPack/System.Collections.Immutable.dll" "$P/Assets/Plugins/MemoryPack/System.Collections.Immutable.dll.meta"
    tgz_dir="$WORK/adapters-memorypack-tgz"
    rm -rf "$tgz_dir"; mkdir -p "$tgz_dir"
    curl -fsSL -o "$tgz_dir/package.tgz" https://package.openupm.com/com.cysharp.memorypack/-/com.cysharp.memorypack-1.22.0.tgz
    [ "$(shasum -a 1 "$tgz_dir/package.tgz" | cut -d' ' -f1)" = 39ac56182771bba84b3b3354f59f3ff23e242f4a ] \
      || { echo "com.cysharp.memorypack-1.22.0.tgz: unexpected SHA-1" >&2; exit 1; }
    tar -xzf "$tgz_dir/package.tgz" -C "$tgz_dir"
    mv "$tgz_dir/package" "$P/Packages/com.cysharp.memorypack"
    rm -rf "$tgz_dir"
    python3 - "$P" <<'PY'
import json, os, re, sys
p = sys.argv[1]
path = os.path.join(p, "Packages", "manifest.json")
m = json.load(open(path))
for name in ("org.nuget.r3", "com.cysharp.memorypack"):  # R3's core is a plugin now; MemoryPack's package is embedded
    m["dependencies"].pop(name)
json.dump(m, open(path, "w"), indent=2)
src = os.path.join(p, "Packages", "com.cysharp.memorypack", "Runtime", "UnityFormatters.cs")
text = open(src, encoding="utf-8-sig").read()
text, n = re.subn(r"(public override void (?:Serialize<TBufferWriter>\(ref MemoryPackWriter<TBufferWriter> writer"
                  r"|Deserialize\(ref MemoryPackReader reader)), ref ", r"\1, scoped ref ", text)
assert n == 6, n
open(src, "w", encoding="utf-8").write(text)
PY
    ;;
esac

# Unity 7 (7000.0.0a23) writes "<name>.gen.csproj" and "<name>.Analyzers.gen.props" next to the assembly definitions
# of a package referenced by path, and Unity 6 then imports the props file (a .meta that .gitignore does not cover).
trap 'find "$REPO/Packages/Unity-NOPE" \( -name "*.gen.csproj*" -o -name "*.Analyzers.gen.props*" \) -delete 2> /dev/null || true' EXIT

rc=0
"$UNITY" -batchmode -releaseCodeOptimization -projectPath "$P" -runTests -testPlatform StandaloneOSX \
  -testResults "$P/results.xml" -logFile "$P/editor.log" || rc=$?
echo "Unity $UNITY_VERSION, IL2CPP player, Managed Stripping Level High: test run exit code $rc"
if [ ! -f "$P/results.xml" ]; then echo "no results.xml, see $P/editor.log" >&2; exit 1; fi

python3 - "$P/results.xml" <<'PY'
import sys
import xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
print("total={} passed={} failed={} skipped={}".format(
    root.get("total"), root.get("passed"), root.get("failed"), root.get("skipped")))
for case in root.iter("test-case"):
    print("  {:8} {}".format(case.get("result"), case.get("fullname")))
    out = case.find("output")
    if out is not None and out.text and out.text.strip():
        for line in out.text.strip().splitlines():
            print("           | " + line)
    if case.get("result") != "Passed":
        msg = case.find("failure/message")
        if msg is not None and msg.text:
            print("           ! " + msg.text.strip().splitlines()[0])
sys.exit(0 if root.get("failed") == "0" and int(root.get("passed") or 0) > 0 else 1)
PY
