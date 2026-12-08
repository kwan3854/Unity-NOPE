# Prototype of the test architecture

Part of #52. These are the sources behind the numbers in [../audit.md](../audit.md), [../behavior-contract.md](../behavior-contract.md) and [../test-architecture.md](../test-architecture.md). They are evidence, not the final kit: #63 builds the kit under `Assets/Tests/TestKit`, the tools under `dotnet/tools`, and removes this folder.

| Path | What it is |
|---|---|
| `TestKit/` | The kit of test-architecture.md §5 as far as the prototype has it: `Outcome`, `Probe`, `Trace`, `Failures`, `AsyncMode`, `Rng` / `Gen` / `Property`, `AllocAssert`, `Expect`, `Describe`, and both flavor kits with the `Unary` driver. |
| `Tests/ContractProbeTests.cs` | The contract probes: 17 flavor-neutral, 13 for UniTask, 7 for `Awaitable`, 1 Unity-only. |
| `Tests/` (other files) | 15 law tests, the `Result.Map` pending test and matrix, the `Tap` tests, the allocation tests. |
| `dotnet/NOPE.Proto.Tests` | The tests with `NOPE_UNITASK` on .NET 9. |
| `dotnet/NOPE.Proto.Tests.Awaitable` | The tests with `NOPE_AWAITABLE` on .NET 9, against the double. |
| `dotnet/UnityEngine.AwaitableDouble` | The behavioral double of `UnityEngine.Awaitable` (§5.5). |
| `dotnet/NOPE.Runtime.AwaitableDouble` | The package sources with `NOPE_AWAITABLE`, compiled against the double. |
| `dotnet/ApiCoverage` | The API reference scan (§9). |
| `tools/behavior_mutants.py` | Runs the mutants of [../behavior-mutants.json](../behavior-mutants.json) against the legacy suite or the prototype. |

The projects import the settings of `dotnet/` (`Directory.Build.props`, package versions) and switch off lock files, analyzers and warnings-as-errors. They are not part of `dotnet/NOPE.sln` and no CI job builds them.

## Run on .NET

From `dotnet/`, so that its `global.json` selects the SDK:

```sh
dotnet test ../docs/testing/prototype/dotnet/NOPE.Proto.Tests -c Release             # 57 passed
dotnet test ../docs/testing/prototype/dotnet/NOPE.Proto.Tests.Awaitable -c Release   # 49 passed

# API reference scan of the legacy suite: 202 public members, 166 referenced, 36 never referenced
dotnet build tests/NOPE.Tests -c Release -f net9.0
dotnet run -c Release --project ../docs/testing/prototype/dotnet/ApiCoverage -- \
  src/NOPE.Runtime/bin/Release/netstandard2.1/NOPE.Runtime.dll tests/NOPE.Tests/bin/Release/net9.0/NOPE.Tests.dll

# behavior mutants; both commands work on a snapshot of HEAD and compare with the catalogue
python3 ../docs/testing/prototype/tools/behavior_mutants.py --tests legacy      # 38 of 72 killed, about 8 minutes
python3 ../docs/testing/prototype/tools/behavior_mutants.py --tests prototype   # 13 of 16 killed, about 2 minutes
```

## Run in Unity

1. Copy `TestKit/` and `Tests/` into `Assets/Tests/Proto/` of the project. `Assets/Tests/NOPE.Tests.asmdef` already references NUnit, the Unity Test Framework and UniTask.
2. For the `Awaitable` flavor the whole project must compile with `NOPE_AWAITABLE` alone. Until #55 is fixed, delete `Assets/Tests/ResultTests`, `Assets/Tests/MaybeTests` and `Assets/NOPE_Examples` in the copy you test with.
3. Editor: `Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults results.xml -releaseCodeOptimization`. Without `-releaseCodeOptimization` the asynchronous zero-allocation test fails (§8 of the architecture).
4. IL2CPP player: `scripts/test-il2cpp` and `scripts/test-il2cpp --awaitable`, with `-optimize+` in *Player Settings → Additional Compiler Arguments* for the same reason.

## Results

| Runtime | UniTask build | `Awaitable` build |
|---|---|---|
| .NET 9 (CoreCLR), `dotnet test` | 57 / 57 | 49 / 49 (double) |
| Unity 6000.0.85f2 Mono, editor PlayMode | 57 / 57 | 49 / 49 (`UnityEngine.Awaitable`) |
| Unity 6000.3.30f1 Mono, editor PlayMode | 57 / 57 | 49 / 49 |
| Unity 6000.0.85f2 IL2CPP, standalone player (macOS arm64) | 57 / 57 | 49 / 49 |
| Unity 7000.0.0a23 CoreCLR (.NET 10.0.10), editor PlayMode | 57 / 57 | 49 / 49 |

## Known limits of the prototype

These are fixed by #63, not here:

- `ManualUniTask` wraps `UniTaskCompletionSource`, which accepts any number of awaits. A double await of an input is therefore visible only in the `Awaitable` flavor.
- `Outcome` compares canceled outcomes by kind only, not by `CancellationToken`.
- Only the `Unary` driver exists.
- The allocation tests need optimized C# (steps 3 and 4 above).
