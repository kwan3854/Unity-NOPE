# NOPE.Benchmarks

BenchmarkDotNet harness for NOPE on CoreCLR (.NET 8 / 9), a stand-in for Unity 7's CoreCLR runtime. It compiles the package sources from `Packages/Unity-NOPE/Runtime` with `NOPE_UNITASK` (UniTask 2.5.10 from NuGet).

These are seed scenarios. The full methodology (scenario catalogue, Mono/IL2CPP runs, regression thresholds, no-overfitting rules) comes from the architecture audit (#41). The regression suite that implements it, the catalogue against the last release with its gates, is [`../Regression`](../Regression/README.md) (#97).

| Class | Scenario |
|---|---|
| `SyncPipelineBenchmarks` | `Ensure → Map → Bind → Tap → Match` on `Result<int,string>`, success (`Input=42`) and failure (`Input=-1`) paths |
| `AsyncPipelineBenchmarks.Completed` | The same railway over `UniTask` where every awaited task has already completed |
| `AsyncPipelineBenchmarks.Pending` | The same railway where the source really suspends (`UniTask.Yield`, thread-pool hop) |

## Running

From `dotnet/`:

```sh
# Full measurement (minutes); use this for numbers you quote in a PR.
dotnet run -c Release --project benchmarks/NOPE.Benchmarks -f net8.0 -- --filter '*'

# Quicker, noisier numbers.
dotnet run -c Release --project benchmarks/NOPE.Benchmarks -f net8.0 -- --filter '*' --job short

# CI smoke test: runs every benchmark once and checks that it works, without measuring.
dotnet run -c Release --project benchmarks/NOPE.Benchmarks -f net8.0 -- --filter '*' --job dry
```

Results go to `BenchmarkDotNet.Artifacts/` (git-ignored). When you quote numbers, include the BenchmarkDotNet environment header (OS, CPU, runtime) and use the same machine for before/after.

CI only runs the `--job dry` smoke test. Shared GitHub runners are too noisy to gate on timing. The program exits 1 if no benchmark matched the filter, a build or validation failed, or any benchmark threw or produced no result (BenchmarkDotNet itself exits 0 in those cases), so the smoke job fails on them.
