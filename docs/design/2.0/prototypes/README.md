# NOPE 2.0 synthesis prototypes (#121, step 3)

Evidence for [`../synthesis.md`](../synthesis.md). These are prototypes, not products: each one is the smallest thing
that lets a claim be measured in a player. Nothing here is referenced by the shipped package.

Every statement in this folder is **measured** (a file under `results/`), **cited**, or marked **inference**.

## What is prototyped

| Direction | What carries its case | Source | Compiled and run where |
|---|---|---|---|
| **Guard** | `Result<T, E>`, `Error`, Unity-null-aware serializable `Maybe<T>` (C# 9, one source for Unity and for an engine-free .NET build) | [`src/Nope.Core/`](src/Nope.Core/) | .NET 10 (`netstandard2.1`, C# 9); Unity 6000.0 IL2CPP; Unity 7000.0 IL2CPP and CoreCLR |
| **Guard** | Unity operations that return values: `Http.GetText`, `Json.Parse`, `Assets.Load`, `SaveFiles`, `ErrorLog` (on `Awaitable`, no third-party dependency) | [`src/Nope.Unity/`](src/Nope.Unity/) | the three players |
| **Guard** | the UniTask boundary: `Try` that never catches cancellation, and the explicit opt-in `CancellationAsError` | [`src/Nope.UniTask/`](src/Nope.UniTask/) | the three players |
| **Guard** (and Companion) | analyzer rules NOPE001 (ignored result) and NOPE002 (catch swallows cancellation), built against Roslyn 4.3.1; the same rules fire on CFE's types | [`analyzer/`](analyzer/) | Roslyn 4.3.1 on .NET 10 (not loaded into a Unity Editor here) |
| **Railway** | a slice of the fluent async matrix: `Map`, `Bind`, `Ensure`, `Tap`, `Match` on UniTask, with state-passing forms (22 methods) | [`src/Nope.Railway/`](src/Nope.Railway/) | the three players |
| **Companion** | a layer over CSharpFunctionalExtensions 3.7.0 from OpenUPM: cancellation-safe `Try`, Unity-null helpers for CFE's `Maybe`, `SerializableMaybe<T>`, one adapter; `Error` reused | [`src/Nope.Cfe/`](src/Nope.Cfe/) | the three players |

## Layout

```
src/                 the prototype libraries (plain .cs files; build.sh copies them into throwaway Unity projects)
dotnet/              .NET-side checks: core semantics, CFE fact probes, name-collision compile probes,
                     research B's three tasks in the Guard style
analyzer/            the analyzer and a runner that checks its diagnostics against expectation comments
unity/               player harness: build.sh, run.sh, summarize.py, src/Bench (rows and correctness),
                     src/Size (one feature in four styles, for code size), src/Editor (batch build)
results/             everything measured: results/dotnet, results/players, results/builds, results/size, results/adoption
```

## How to reproduce

```sh
# .NET side (needs a .NET 10 SDK; the scripts default to the one bundled with Unity 7000.0.0a23)
dotnet/run-all.sh

# players (macOS arm64; each build creates and deletes its own project under unity/work/)
unity/build.sh 6000.0.85f2 il2cpp bench
unity/build.sh 7000.0.0a23 il2cpp bench
unity/build.sh 7000.0.0a23 coreclr bench
unity/run.sh 3                      # timing: 3 interleaved passes, waits for a quiet machine, records uptime

# code size: one clean project per variant
for v in plain guard railway companion; do
  unity/build.sh 6000.0.85f2 il2cpp $v
  unity/build.sh 7000.0.0a23 il2cpp $v
done
unity/size-report.sh                # writes results/size/summary.md
```

`build.sh` refuses to start with less than 25 GB free or when more Unity editors are running than `MAX_UNITY` allows;
`run.sh` waits until the 1-minute load average is below `LOAD_MAX` and records `uptime` before and after every
process.

## Results

| File | What it holds |
|---|---|
| [`results/players/summary.md`](results/players/summary.md) | timing and allocation of every row on the three benchmark players, with `uptime` per process |
| `results/players/<target>.md` | all columns for one player: environment, correctness block, per-row median, minimum, spread and checksum |
| `results/players/raw/<target>/pass-<k>.md` | the unprocessed report of each player process |
| [`results/size/summary.md`](results/size/summary.md) | code size of the size feature in four styles, Unity 6 and Unity 7 IL2CPP, Minimal and High stripping |
| `results/size/<target>.run.txt` | what each size player printed when it ran the feature |
| `results/builds/<target>.txt` | build report, `size -m` output, metadata size and `uptime` of every player build |
| [`results/dotnet/core-checks.txt`](results/dotnet/core-checks.txt) | semantics, sizes and allocation of the core on .NET 10 |
| [`results/dotnet/cfe-probes.txt`](results/dotnet/cfe-probes.txt) | CFE 3.7.0: `default`, `Try` and cancellation, global configuration, allocation, public surface |
| [`results/dotnet/name-collision.txt`](results/dotnet/name-collision.txt) | split ownership: what happens when both namespaces are imported |
| [`results/dotnet/analyzer.txt`](results/dotnet/analyzer.txt) | diagnostics of NOPE001 and NOPE002 on the prototype's types and on CFE's |
| [`results/dotnet/tasks-guard.txt`](results/dotnet/tasks-guard.txt) | research B's three tasks written in the Guard style |
| [`results/adoption/openupm-downloads.txt`](results/adoption/openupm-downloads.txt) | OpenUPM downloads of the last month, with the script that fetched them |

## What is not here

Not prototyped: Addressables, AssetBundle and scene adapters; lifetime helpers; the Inspector drawer for `Maybe<T>`;
a fluent layer over CFE; an accumulating error list; anything in C# 14. Not run: the analyzer inside a Unity Editor;
any mobile, console or WebGL player; IL2CPP "Faster (smaller) builds"; NOPE 1.5.0 on the same rows. The synthesis
lists these in its section 10.

## Method notes

- **Players.** macOS arm64 standalone, non-development, managed stripping Minimal, IL2CPP code generation
  `OptimizeSpeed`, C++ configuration Release, `-releaseCodeOptimization` (Unity 7000.0.0a23 otherwise compiles player
  scripts unoptimised in batch mode). UniTask 2.5.10 on Unity 6 and 2.5.11 on Unity 7 (2.5.10 does not compile there).
  CFE is `org.nuget.csharpfunctionalextensions` 3.7.0 from OpenUPM, which is the `netstandard2.0` asset.
- **Timing.** The harness is research A's ([`../experiments/exception-cost/`](../experiments/exception-cost/)): work
  sliced across frames, operations per frame calibrated per row, warm-up rounds with pauses, several passes inside a
  process and several interleaved processes, median and minimum over all samples, a checksum per row.
- **Allocation.** CoreCLR: `GC.GetAllocatedBytesForCurrentThread`. IL2CPP: growth of `GC.GetTotalMemory(false)` with
  the collector disabled, because the thread counter returns 0 on Unity 7 IL2CPP and is unusable on Boehm
  (research B, B4.3). Rows **K1** (`new object()`) and **K2** (`new long[4]`) are positive controls and **K0** is the
  negative control; a "0 B" in a report is only evidence because K1 and K2 are not 0 in the same process.
- **Code size.** One new project, so one clean `Library`, per variant (research B found a 5x difference between a
  clean and an incremental IL2CPP build). Exact section sizes from `size -m GameAssembly.dylib`; the feature is run once
  in every variant, so the code measured is code that works.
- **Machine paths.** Results are post-processed so that the home directory reads `~`.
