# NOPE 2.0 Research B — Reproducible Experiments

All experiment harnesses behind [`../research-b-design-space.md`](../research-b-design-space.md) live here, outside `Assets/`, `Packages/`, and `dotnet/NOPE.sln`. No third-party source code or binary DLLs are committed; every package is restored on demand from NuGet.

| Directory | Purpose | How to Run | Outputs |
|---|---|---|---|
| [`prior-art-tasks/`](prior-art-tasks/) | 14 `.NET 10` Release projects implementing the same 3 tasks across 13 libraries + hand-written `Baseline` (correctness checks + `GC.GetAllocatedBytesForCurrentThread`), including CFE's imperative `TryGetValue` variant (`CFE/Tasks.cs`) and `CfeValueTaskAmbiguityProbe.cs` (`-p:DefineConstants=CFE_VALUETASK_AMBIGUITY_PROBE`) | `cd prior-art-tasks && ./run-all.sh` | `prior-art-tasks/results/*.txt` |
| [`unity-library-smoke/`](unity-library-smoke/) | TFM resolution (`fetch.py`) and standalone player smoke tests on Unity `6000.0.85f2` (Mono/IL2CPP, Minimal/High) and Unity `7000.0.0a23` (CoreCLR/IL2CPP, Minimal/High) | `cd unity-library-smoke && python3 fetch.py && ./run-smoke.sh <u6\|u7\|u7-langext4> <mono\|il2cpp\|coreclr> <minimal\|high> [libs...]` | `unity-library-smoke/results/tfm.md`, `*.tsv`, `u6-DotNext3-il2cpp-minimal-crash.txt` |
| [`early-return/TryAwait/`](early-return/TryAwait/) | C# 9 `await`-as-`?` prototype (`Result<T>`, pooled `ResultTask<T>`, sentinel-exception `SafeResult<T>`), arity probes (`CS1983`/`CS8940`), `using`/`finally` & misuse crash probes, Release microbenchmarks (default tiering + `DOTNET_TieredCompilation=0`) | `cd early-return/TryAwait && DOTNET_TieredCompilation=0 /Applications/Unity/Hub/Editor/7000.0.0a23/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet run -c Release` (and `-p:DefineConstants=ARITY_PROBE` / `NESTED_PROBE` / `METHOD_BUILDER_PROBE`) | `early-return/results/TryAwait.txt`, `early-return/results/TryAwait-tc0.txt` |
| [`csharp-toolbox/`](csharp-toolbox/) | C# 9 & C# 14 positive/negative probes, two-assembly C# 14 extension-member proof, Unity 7 Burst interceptor probe, and Unity 6/7 CoreCLR + IL2CPP (`OptimizeSpeed` vs `OptimizeSize` / FGS) players | `cd csharp-toolbox && ./run-probes.sh` and `cd csharp-toolbox/unity-verify && ./run-unity.sh <u6\|u7> <il2cpp\|coreclr> <speed\|size>` | `csharp-toolbox/results/probes.txt`, `results/unity-*.tsv` |

## Third-Party Packages Restored by the Harnesses (Licenses)

- **MIT:** `CSharpFunctionalExtensions` (`3.7.0`), `LanguageExt.Core` (`4.4.9`, `5.0.0-beta-78`), `OneOf` (`3.0.271`), `OneOf.SourceGenerator` (`3.0.271`), `ErrorOr` (`2.1.1`), `FluentResults` (`4.0.0`), `Ardalis.Result` (`10.1.0`), `DotNext` (`3.3.1`, `6.16.0`), `Optional` (`4.0.0`), `Dunet` (`1.16.2`), `UniTask` (`2.5.11`), `R3` (`1.3.1`), and transitive Microsoft BCL / `System.*` packages.
- **Apache-2.0:** `Vogen` (`8.0.7`).
