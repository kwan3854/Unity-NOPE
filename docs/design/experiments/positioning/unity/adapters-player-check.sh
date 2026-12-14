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
# The script copies the project and Packages/Unity-NOPE into unity/work[-u7]/adapters (git-ignored) and changes the
# copy only (nothing in the repository is written to or deleted, even on Unity 7):
# - NOPE from LocalPackages/Unity-NOPE inside the copy; VContainer and MessagePipe removed, with the coexistence files
#   that use them (their checks run in CI and are not about the adapters); no lock file and no ProjectVersion.txt, so
#   any Editor resolves it;
# - Tests/R3 gets an assembly definition of its own for every platform, so its tests run in the player;
# - Standalone: IL2CPP, Managed Stripping Level High, -optimize+ (as the CI jobs);
# - MemoryPack's NuGet binaries staged by .github/scripts/prepare_memorypack_unity.py from a locked restore;
# - Unity 7 only: R3's and MemoryPack's own Unity packages do not compile there as they are, and the copy works around
#   them (the `7000.*` case below says how); NOPE, the adapters and the tests stay as they are.
# Then Unity builds a development player (the test framework's default), runs it and writes results.xml next to the
# copy, and the script prints one line per test. Exit code: 0 only when Unity exits 0 and every test passes.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/_common.sh" "${1:-}"
REPO="$(cd "$HERE/../../../../.." && pwd)"
P="$WORK/adapters"
NUGET="$WORK/adapters-nuget"

rm -rf "$P"
mkdir -p "$P/LocalPackages"
cp -R "$REPO/dotnet/tests/NOPE.Coexistence/Unity/Assets" "$REPO/dotnet/tests/NOPE.Coexistence/Unity/Packages" \
  "$REPO/dotnet/tests/NOPE.Coexistence/Unity/ProjectSettings" "$P/"
cp -R "$REPO/Packages/Unity-NOPE" "$P/LocalPackages/Unity-NOPE"
find "$P/LocalPackages/Unity-NOPE" -type f \( -name "*.gen.csproj*" -o -name "*.Analyzers.gen.props*" \) -delete
rm -f "$P/Packages/packages-lock.json" "$P/ProjectSettings/ProjectVersion.txt"
for f in AllNamespaces.cs ForeignCallsWithoutNope.cs NOPE.Coexistence.asmdef Tests/CoexistenceTests.cs Tests/NOPE.Coexistence.Tests.asmdef; do
  rm -f "$P/Assets/Coexistence/$f" "$P/Assets/Coexistence/$f.meta"
done

python3 - "$P" <<'PY'
import json, os, sys
p = sys.argv[1]
path = os.path.join(p, "Packages", "manifest.json")
with open(path, encoding="utf-8") as f:
    m = json.load(f)
deps = m["dependencies"]
deps["com.kwanjoong.nope"] = "file:../LocalPackages/Unity-NOPE"
for name in ("jp.hadashikick.vcontainer", "com.cysharp.messagepipe", "com.cysharp.messagepipe.vcontainer"):
    deps.pop(name)
with open(path, "w", encoding="utf-8", newline="\n") as f:
    json.dump(m, f, indent=2)
asmdef = {
    "name": "NOPE.R3.PlayerTests", "rootNamespace": "Coexistence.Tests.R3",
    "references": ["NOPE.Runtime", "NOPE.R3", "UnityEngine.TestRunner"],
    "includePlatforms": [], "excludePlatforms": [], "allowUnsafeCode": False, "overrideReferences": True,
    "precompiledReferences": ["nunit.framework.dll", "R3.dll"], "autoReferenced": False,
    "defineConstraints": ["UNITY_INCLUDE_TESTS"], "versionDefines": [], "noEngineReferences": False,
}
with open(os.path.join(p, "Assets", "Coexistence", "Tests", "R3", "NOPE.R3.PlayerTests.asmdef"), "w", encoding="utf-8", newline="\n") as f:
    json.dump(asmdef, f, indent=2)
settings = os.path.join(p, "ProjectSettings", "ProjectSettings.asset")
with open(settings, encoding="utf-8") as f:
    text = f.read()
for old, new in (("  scriptingBackend: {}", "  scriptingBackend:\n    Standalone: 1"),
                 ("  managedStrippingLevel: {}", "  managedStrippingLevel:\n    Standalone: 3")):
    assert old in text, old
    text = text.replace(old, new, 1)
with open(settings, "w", encoding="utf-8", newline="\n") as f:
    f.write(text)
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
    python3 - "$REPO" "$NUGET" "$P" <<'PY'
import json, os, shutil, sys
repo, nuget, p = sys.argv[1], sys.argv[2], sys.argv[3]
specs = (
    ("dotnet/tests/NOPE.R3.Tests/packages.lock.json", "net8.0", "R3",
     "lib/net8.0/R3.dll", os.path.join(p, "Assets", "Plugins", "R3", "R3.dll")),
    ("dotnet/src/NOPE.MemoryPack.Plain/packages.lock.json", ".NETStandard,Version=v2.1", "MemoryPack.Core",
     "lib/net8.0/MemoryPack.Core.dll", os.path.join(p, "Assets", "Plugins", "MemoryPack", "MemoryPack.Core.dll")),
)
for lock_rel, tfm, pkg, asset_rel, dst in specs:
    with open(os.path.join(repo, lock_rel), encoding="utf-8") as f:
        entry = json.load(f)["dependencies"][tfm][pkg]
    ver, expected_hash = entry["resolved"], entry["contentHash"]
    folder = os.path.join(nuget, pkg.lower(), ver.lower())
    with open(os.path.join(folder, ".nupkg.metadata"), encoding="utf-8") as f:
        actual_hash = json.load(f).get("contentHash")
    assert actual_hash == expected_hash, "{} {}: contentHash mismatch".format(pkg, ver)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copyfile(os.path.join(folder, *asset_rel.split("/")), dst)
PY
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
with open(path, encoding="utf-8") as f:
    m = json.load(f)
for name in ("org.nuget.r3", "com.cysharp.memorypack"):  # R3's core is a plugin now; MemoryPack's package is embedded
    m["dependencies"].pop(name)
with open(path, "w", encoding="utf-8", newline="\n") as f:
    json.dump(m, f, indent=2)
src = os.path.join(p, "Packages", "com.cysharp.memorypack", "Runtime", "UnityFormatters.cs")
with open(src, encoding="utf-8-sig") as f:
    text = f.read()
text, n = re.subn(r"(public override void (?:Serialize<TBufferWriter>\(ref MemoryPackWriter<TBufferWriter> writer"
                  r"|Deserialize\(ref MemoryPackReader reader)), ref ", r"\1, scoped ref ", text)
assert n == 6, n
with open(src, "w", encoding="utf-8", newline="\n") as f:
    f.write(text)
PY
    ;;
esac

rc=0
"$UNITY" -batchmode -releaseCodeOptimization -projectPath "$P" -runTests -testPlatform StandaloneOSX \
  -testResults "$P/results.xml" -logFile "$P/editor.log" || rc=$?
echo "Unity $UNITY_VERSION, IL2CPP player, Managed Stripping Level High: test run exit code $rc"
if [ ! -f "$P/results.xml" ]; then echo "no results.xml, see $P/editor.log" >&2; exit 1; fi

python3 - "$P/results.xml" "$rc" <<'PY'
import sys
import xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
unity_rc = int(sys.argv[2])
total = int(root.get("total") or 0)
passed = int(root.get("passed") or 0)
failed = int(root.get("failed") or 0)
skipped = int(root.get("skipped") or 0)
inconclusive = int(root.get("inconclusive") or 0)
result = root.get("result")
print("total={} passed={} failed={} skipped={} inconclusive={}".format(
    total, passed, failed, skipped, inconclusive))
cases = 0
for case in root.iter("test-case"):
    cases += 1
    print("  {:8} {}".format(case.get("result"), case.get("fullname")))
    out = case.find("output")
    if out is not None and out.text and out.text.strip():
        for line in out.text.strip().splitlines():
            print("           | " + line)
    if case.get("result") != "Passed":
        msg = case.find("failure/message")
        if msg is not None and msg.text and msg.text.strip():
            print("           ! " + msg.text.strip().splitlines()[0])
tcc_raw = root.get("testcasecount")
tcc_ok = tcc_raw is None or int(tcc_raw) == total
ok = (
    unity_rc == 0
    and root.tag == "test-run"
    and result == "Passed"
    and total > 0
    and cases == total
    and tcc_ok
    and passed == total
    and failed == 0
    and skipped == 0
    and inconclusive == 0
)
sys.exit(0 if ok else 1)
PY
