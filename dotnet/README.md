# NOPE outside Unity (.NET build, tests, quality gates)

This folder builds and tests the Unity package sources (`Packages/Unity-NOPE/Runtime`) with the plain .NET SDK. Unity only imports `Assets/` and `Packages/`, so nothing here ends up in the package or the Unity project.

CI (`.github/workflows/dotnet-ci.yml`) runs these commands on every PR into `develop` / `main`. Run them locally before you push (you need .NET SDK 9.x, Python 3 on `PATH` for `.github/scripts/cs_source.py` used by `NOPE.Tools.Tests` and `BehaviorMutants`, and the .NET 8 runtime for the `net8.0` tests):

```sh
cd dotnet
dotnet build NOPE.sln -c Release           # analyzers as errors + public API gate, all define variants
dotnet test  NOPE.sln -c Release           # every test project: the suite in three builds, the legacy tests, the kit's self-tests
dotnet format NOPE.sln --verify-no-changes # style gate (.editorconfig); drop the flag to fix
dotnet run -c Release --project benchmarks/NOPE.Benchmarks -f net8.0 -- --filter '*' --job dry
# executed-test gate, as in CI (old results are deleted first):
rm -rf TestResults && dotnet test NOPE.sln -c Release --logger trx --results-directory TestResults \
  && python3 ../.github/scripts/check_test_counts.py --floors tests/test-floors.json --solution NOPE.sln TestResults/*.trx
```

## Layout

| Path | What it is |
|---|---|
| `src/NOPE.Runtime` | Package sources with `NOPE_UNITASK` (UniTask from NuGet, same version as `Packages/manifest.json`) and `NOPE_SYNC_FAST_PATH`, an internal symbol that compiles the synchronous fast path of #82 as Unity's Mono and IL2CPP do (`ENABLE_MONO`, `ENABLE_IL2CPP`). This variant is tested, and coverage and mutation testing measure it. |
| `src/NOPE.Runtime.NoFastPath` | The same sources with `NOPE_UNITASK` only: the UniTask overloads as CoreCLR compiles them, the `async` methods as they were before #82 (develop 8b42bcd, with 1.6.0's behaviour). Tested, and what `benchmarks/NOPE.Benchmarks` measures; the regression suite compiles the sources the same way. |
| `src/NOPE.Runtime.Awaitable` | The same sources with `NOPE_AWAITABLE`, compiled against `src/UnityEngine.Stubs`. This variant carries the public API gate of the Awaitable flavor. |
| `src/NOPE.Runtime.AwaitableDouble` | The same sources with `NOPE_AWAITABLE`, compiled against `src/UnityEngine.AwaitableDouble`. This variant is tested. It has no API files: the gate runs once, on the stub variant. |
| `src/NOPE.Runtime.BothDefines` | The same sources with `NOPE_UNITASK` and `NOPE_AWAITABLE` together (#46, #159), against the Awaitable double; the API gate applies with both flavors' files. What `tests/NOPE.BothDefines` compiles against. |
| `src/NOPE.Runtime.Plain` | The same sources with no defines, also without Unity's built-in modules (`NopeModules=false`): of the Unity adapters only `NopeError` compiles. Tested. |
| `src/NOPE.MemoryPack`, `.Plain`, `.Awaitable`, `.Floor` | Optional MemoryPack adapter (`Packages/Unity-NOPE/Integrations/MemoryPack`, #88) multi-targeted on `netstandard2.1;net8.0`, carrying `api/memorypack/PublicAPI.*.txt`; `.Floor` pins the minimum supported MemoryPack version (`1.21.0`). |
| `tests/NOPE.MemoryPack.Tests` | Shared MemoryPack adapter, layout-probe, and golden-byte tests (`net8.0;net9.0`), compiling the same sources that `NOPE.Coexistence/Unity` runs in Unity Mono PlayMode and IL2CPP Standalone. |
| `src/UnityEngine.Stubs` | Compile-only `UnityEngine.Awaitable` / `Awaitable<T>` shape. It does **not** model Unity's behavior; never test against it. |
| `src/UnityEngine.AwaitableDouble` | A behavioral double of `UnityEngine.Awaitable`: completion sources, inline continuations, one await per instance, `async Awaitable` methods. `Assets/Tests/Suite/Kit/AwaitableConformanceTests.cs` runs the same list against the double here and against the real type in Unity. |
| `src/UnityEngine.ModuleDoubles` | Behavioral doubles of the built-in modules the Unity adapters use (#147): `AsyncOperation`, `UnityWebRequest` with its operation and download handlers, `JsonUtility`; plus `NOPE.ModuleDoubles.WebRequestDouble` / `JsonDouble`, through which a test ends each request (no network) or replaces `JsonUtility`'s result. Every variant except Plain compiles against it with `NOPE_WEBREQUEST_SUPPORT` and `NOPE_JSONSERIALIZE_SUPPORT` (the defines Unity sets through the `versionDefines` of `NOPE.Runtime.asmdef`). The adapters (`Runtime/Core/Unity`) are part of `NOPE.Runtime`, in Unity and here. |
| `src/NOPE.Analyzers` | The Roslyn analyzers that ship in the package (`NOPE001` to `NOPE008`). netstandard2.0, built against Microsoft.CodeAnalysis 3.8.0. Its build output is committed as `Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.dll` (see below) |
| `src/NOPE.R3`, `.Plain`, `.Awaitable`, `.Floor` | The optional R3 adapter assembly (`Packages/Unity-NOPE/Integrations/R3`, #88), netstandard2.1 / C# 9 against each runtime variant (`NOPE.Runtime`, `NOPE.Runtime.Plain`, `NOPE.Runtime.Awaitable`) at R3 1.3.1 plus `.Floor` pinned to R3 1.0.4 (matching `NOPE.R3.asmdef`'s `versionDefines` floor), gated by `api/r3/PublicAPI.*.txt` |
| `src/NOPE.Analyzers.CodeFixes` | The code fixes of `NOPE003`, `NOPE004` and `NOPE005` (#305), an assembly of their own because a fix needs Microsoft.CodeAnalysis.Workspaces, which no compiler has. netstandard2.0, Workspaces 3.8.0; it reads the analyzers' internals. Its build output is committed as `Packages/Unity-NOPE/Runtime/Analyzers/NOPE.Analyzers.CodeFixes.dll` |
| `build/NOPE.Runtime.targets` | Shared settings for the variants: netstandard2.1, C# 9 (Unity's language level), linked sources, analyzers, API files |
| `build/NOPE.Runtime.globalconfig` | Analyzer rule exceptions for the runtime, each with a reason |
| `api/{core,modules,unitask,awaitable,r3}/PublicAPI.*.txt` | Public API baseline (see below); `modules` holds the members that need a built-in module and no flavor define (`NopeJson`, `ToResult`), `r3` holds `NOPE.R3` |
| `build/NOPE.Suite.targets` | Links `Assets/Tests/TestKit` and `Assets/Tests/Suite` into a test project, as they are |
| `tests/NOPE.Tests` | The suite with `NOPE_UNITASK`, plus the legacy tests `Assets/Tests/MaybeTests`; net8.0 / net9.0 |
| `tests/NOPE.Tests.NoFastPath` | The suite with `NOPE_UNITASK` against `src/NOPE.Runtime.NoFastPath`, plus `Assets/Tests/Regression/Issue82_ConsumedReceiverTests.cs`: both shapes of #82 pass the same contract; net8.0 / net9.0 |
| `tests/NOPE.Tests.Awaitable` | The suite with `NOPE_AWAITABLE`, against the Awaitable double; net8.0 / net9.0 |
| `tests/NOPE.Tests.Plain` | The suite with no defines; net8.0 / net9.0 |
| `tests/NOPE.BothDefines` | Compile-only, not a test project (no floor): what Unity compiles into its test assemblies with both defines (`TestKit` and `Suite` — including `Suite/UnitySmoke` and every other `#if UNITY_5_3_OR_NEWER` region — compiled through `#line` copies with `UNITY_5_3_OR_NEWER` defined against compile-only Unity stand-ins, #159/#168; `-p:NopeUnitySuite=false` also compiles the `.NET`-only test regions outside `UnitySmoke`), plus the user-like call sites of `Assets/Tests/BothDefines`. `-p:NopeAmbiguityProbe=true` adds the calls marked `// expect CS0121` and, since #81, those marked `// expect CS0619` (a task-returning callback with a state binds an overload reserved for #105); that build must fail with exactly those (`.github/scripts/check_expected_errors.py`). Job *Compile with NOPE_UNITASK + NOPE_AWAITABLE* |
| `tests/NOPE.Coexistence`, `tests/NOPE.Coexistence.Awaitable` | Compile-only, not test projects (no floor): the coexistence smoke test of #109, NOPE with every namespace of UniTask, R3 and MessagePipe (NuGet) in one file, per flavor. `tools/ApiCoverage --coexistence` checks that it uses every public type and extension family and that the other libraries' calls bind alike with and without NOPE; `-p:NopeCoexistenceProbe=true` adds the known collisions with R3, which must fail as pinned. Its `Unity/` folder is the Unity project with VContainer. See [its README](tests/NOPE.Coexistence/README.md). Job *Coexistence* |
| `migration` | The checks of the CSharpFunctionalExtensions migration guide and interop sample (#87), against their own CFE pin (`migration/Directory.Packages.props`): `Sample` and `Sample.Plain` compile the sample with and without `NOPE_UNITASK`, and `Tests` checks the guide and the conversions. `Unity` is the Unity project in which `.github/workflows/unity-samples.yml` compiles the sample's asmdef (#216, [its README](migration/Unity/README.md)) |
| `tests/NOPE.TestKit`, `tests/NOPE.TestKit.Tests` | The kit as an assembly of its own and its self-tests (`Assets/Tests/Suite/Kit`), so that mutation testing can mutate the kit; net9.0 |
| `build/NOPE.AnalyzerTests.targets` | Shared settings of the analyzer test projects: the test sources, the reference assemblies the analyzed code compiles against, the Unity probe sources |
| `tests/NOPE.Analyzers.Tests`, `.Roslyn43`, `.Roslyn56` | The analyzer tests. The same sources and the same analyzer DLL on Roslyn 3.8.0 (the API the analyzer is built against), 4.3.1 (the compiler of Unity 2022.3 and 6000.0) and 5.6.0 (Unity 7); net9.0 |
| `tests/NOPE.R3.Tests` | Behavioral and zero-allocation tests for `NOPE.R3` (#88), compiling the same sources that `NOPE.Coexistence/Unity` runs in Unity EditMode; net8.0 / net9.0 |
| `tests/test-floors.json` | Minimum number of passed tests per test project and target framework (see below) |
| `tools/FlavorTwins` | Writes the Awaitable twin of a UniTask test source and checks that the two have not drifted apart (`dotnet run -c Release --project tools/FlavorTwins -- check`) |
| `tools/AsyncOverloads` | Writes the `NOPE_UNITASK` and `NOPE_AWAITABLE` blocks of `Packages/Unity-NOPE/Runtime` from one template per file (`tools/AsyncOverloads/Templates`), with #82's fast path where a template asks for it (#101). `generate` writes them, `check` fails on a stale or hand-edited block (a step of the build job), `list` prints every overload with its shape (see its README and CONTRIBUTING.md, "Adding or changing an async overload") |
| `benchmarks/NOPE.Benchmarks` | BenchmarkDotNet seed scenarios (see its README) |
| `benchmarks/Regression` | The regression suite of #97: the scenario catalogue compiled once per variant (the last release from its tag, and the working tree), checksum and exact-allocation gates, mixed (B-4) and isolated timing; workflow *Benchmark regression* (see its README) |

Package versions are pinned centrally in `Directory.Packages.props`. Lock files (`packages.lock.json`) are committed, and CI restores in locked mode. After changing a package version, run `dotnet restore NOPE.sln --force-evaluate` and commit the updated lock files.

## The analyzers of the package

`src/NOPE.Analyzers` and `src/NOPE.Analyzers.CodeFixes` are the only projects here whose output ships: Unity cannot build an analyzer or a code fix, so the two DLLs are committed. CI builds them again on Linux and on Windows and fails when a byte differs (`.github/scripts/check_analyzer_binary.py`, a step of the build job), so each committed file is always the build of the committed sources.

```sh
python3 .github/scripts/check_analyzer_binary.py           # build, then compare with the DLLs in the package
python3 .github/scripts/check_analyzer_binary.py --write   # build, then copy the DLLs into the package
```

After any change to either project, run it with `--write` and commit the DLLs with the sources (a change to the analyzers rebuilds the fixes too: they reference the analyzers' version). The same check reads each DLL's `.meta`: the label `RoslynAnalyzer`, no platform enabled, not preloaded, references not validated. It also walks the whole package and fails on every other binary (by extension and by the first bytes of the file) and on every other `.meta` that imports a plugin or carries the `RoslynAnalyzer` label: the two DLLs above are the only compiled code the package may ship, because they are the only ones CI rebuilds and compares. `release.py package-check` runs the same walk, so the release workflows refuse such a package too.

What keeps the bytes the same on every machine (all in the two project files and `Directory.Packages.props`):

- **The compiler is pinned** (`Microsoft.Net.Compilers.Toolset`), because `global.json` admits every 9.0.x SDK and two compilers need not emit the same IL. The pin may not be older than the compiler of the newest SDK band: that SDK's code-style analyzers would not load (CS9057).
- **No generated assembly attributes** (the SDK would write the commit id into the informational version), **no PDB**, and a path map for the source directory. Each assembly has its own version, written by hand in its `AssemblyInfo.cs` and raised when a rule or a fix changes; the package version is not in the DLLs. The fixes reference the analyzers by that version, and both DLLs are always shipped together.
- **Microsoft.CodeAnalysis 3.8.0** is the API the analyzers are built against. A compiler loads an analyzer built for an older Microsoft.CodeAnalysis and refuses one built for a newer (CS9057, and the analyzer is skipped). The Unity manual asks for 3.8 (for source generators); the editors bring newer compilers: Roslyn 4.3.1 in Unity 2022.3.62f2 and 6000.0, 4.10.0 in 6000.6, 5.6.0 in Unity 7 (the compiler probe of the CI jobs prints them, [ci-unity.md](../docs/ci-unity.md#compiler-probe)). Do not raise it while Unity 2022.3 is supported.

The tests do not use `Microsoft.CodeAnalysis.Testing`: that package fixes the compiler version, and the point of these tests is to run one DLL on three. `tests/NOPE.Analyzers.Tests/Kit` is the equivalent: it compiles a source text against the real `NOPE.Runtime`, UniTask and the Awaitable stub, loads the analyzers the way the compiler does (an analyzer reference on the file), and compares what they report with `// expect NOPE001` comments in the source. The Unity probe sources in `Assets/Tests/AnalyzerProbe` carry the same comments and are compiled by these tests too, so the .NET tests and the Unity compile log are held to one expectation ([docs/ci-unity.md](../docs/ci-unity.md), "Analyzer probe").

**The code fixes** (#305) carry the label `RoslynAnalyzer` too, although they are no analyzer: the label is what makes Unity name a DLL in the project files an IDE reads, and it also puts the DLL on the compiler's command line. That does no harm: a compiler reads the metadata, finds no analyzer and no generator, and never loads the assembly (`CodeFixHostTests`). The fixes are tested by applying them as an IDE does, in a workspace, on the same three hosts (`Kit/FixCase.cs`): the file after a fix must be the expected text, compile, and report what its `// expect` comments say. The design note with the measurements in Unity is on #305.

The analyzer tests are not part of `Assets/Tests/Suite` and do not run in Unity: they drive the compiler API (`Microsoft.CodeAnalysis.CSharp`), which a Unity test assembly cannot reference. What only Unity can say (the import settings of the DLL, the assemblies it is handed to, the compile log) is checked by the probe.

## Public API gate (backward compatibility)

`Microsoft.CodeAnalysis.PublicApiAnalyzers` checks every public symbol of the runtime against the API files:

- `api/core/`: API that exists with no defines
- `api/modules/`: API added by the built-in modules `com.unity.modules.unitywebrequest` and `.jsonserialize` (`NOPE_WEBREQUEST_SUPPORT`, `NOPE_JSONSERIALIZE_SUPPORT`) without a flavor define
- `api/unitask/`: API added by `NOPE_UNITASK`
- `api/awaitable/`: API added by `NOPE_AWAITABLE`
- `api/r3/`: API of the optional `NOPE.R3` adapter assembly (#88)

`PublicAPI.Shipped.txt` is the released surface (1.7.0). `PublicAPI.Unshipped.txt` holds changes waiting for the next release.

- **Adding** public API fails the build with `RS0016`. Add the symbol to the matching `PublicAPI.Unshipped.txt`; the IDE code fix or `dotnet format analyzers --diagnostics RS0016` writes the line for you. Reviewers then see the API change as a diff.
- **Removing or changing** public API fails with `RS0017`. This is a breaking change. Do not edit `PublicAPI.Shipped.txt` to get around it: open a `breaking-change` + `needs-approval` issue instead (see CONTRIBUTING.md).
- At release time, Unshipped entries move into Shipped.

## How the Unity tests run on CoreCLR

The test sources stay in `Assets/Tests` and are shared with Unity.

The suite (`Assets/Tests/TestKit`, `Assets/Tests/Suite`; see `docs/testing/README.md`) is compiled as it is, once per define combination: its tests are synchronous `[Test]` methods that complete their inputs by hand, so they need no PlayerLoop and no rewriting. Tests that need Unity are in the category `UnityOnly` and inside `#if UNITY_5_3_OR_NEWER`; tests that only the .NET builds can run are in the category `DotnetOnly`.

The legacy tests (`Assets/Tests/MaybeTests`; `ResultTests` was deleted by #65) use Unity-only pieces, which are bridged:

- `[UnityTest]` (`tests/NOPE.Tests/Shims/UnityTestAttribute.cs`): an NUnit attribute that runs the returned `IEnumerator` to completion.
- `UniTask.ToCoroutine/Delay/DelayFrame/WaitForSeconds/Run`: these depend on Unity's PlayerLoop or have Unity-only overloads, so the NuGet UniTask does not provide them. At build time `build/UnityTestSources.targets` copies the test files into `obj/` and redirects only those calls to `UniTaskCompat`. A `#line` directive keeps errors and stack traces pointing at the original file.

The folders that are compiled are listed as `UnityTestFolder` items in `tests/NOPE.Tests/NOPE.Tests.csproj` (today `MaybeTests` and `Regression`, every subfolder included). The build fails if the list is empty, a listed folder has no `*.cs` file, a folder under `Assets/Tests` with `*.cs` files is in neither `UnityTestFolder` nor `UnityTestFolderExcluded` (today `Runner` and `PerformanceBenchmarks`, and `TestKit` and `Suite`, which `build/NOPE.Suite.targets` links instead), or a `*.cs` file sits directly in `Assets/Tests`. CI empties `TestResults`, runs `dotnet test NOPE.sln` and then `.github/scripts/check_test_counts.py --solution NOPE.sln` on the TRX files:

- each project in `tests/test-floors.json` needs one result per target framework, with at least `minPassed` passed and at least `minPassed` executed tests (one number or one per framework; skipped or not-run tests do not count) and at most `maxAboveFloor` (10) more, so a run where the tests were compiled out or filtered away fails even though `dotnet test` passed, and a floor that is no longer raised is noticed. A PR that adds tests raises the floor to the new count;
- a result for a project or framework that is not listed fails;
- every project file (`*.csproj`, `*.fsproj`, `*.vbproj`) under `dotnet/` must be in `NOPE.sln`, every entry of `test-floors.json` must name a project of `NOPE.sln`, every test project there needs an entry, and each entry lists exactly the project's `TargetFrameworks`.

So the legacy async tests still await truly pending work here (thread-pool continuations), but this run does not cover PlayerLoop/main-thread behavior. The Unity runs (Mono / IL2CPP) cover that.
