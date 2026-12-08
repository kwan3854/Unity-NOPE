# Exception cost in shipped Unity players (research A, issue #121)

Status: **in progress** (sources and scripts done; builds and measurements running). Results below are filled in
as they arrive; anything not yet measured says so.

## Question

What does it cost, in shipped players, to signal a failure or a cancellation by **throwing** compared with
**returning a value**? Is "exceptions are too slow in Unity" true on each runtime, and by how much, per frame of
stack and per `await`?

## Targets

macOS arm64 standalone players, non-development, managed stripping Minimal, C# compiled with
`-releaseCodeOptimization` (Unity 7000.0.0a23 compiles player scripts unoptimised in batch mode without it).
Each project is a new Unity project with Unity's default package set for that editor (merged into the manifest
by the editor on first open) plus UniTask from OpenUPM.

| Target (directory name) | Editor | Scripting backend | IL2CPP code generation / C++ configuration | UniTask |
|---|---|---|---|---|
| `6000.0.85f2-il2cpp-speed` | 6000.0.85f2 | IL2CPP | Faster runtime (`OptimizeSpeed`) / Release | 2.5.10 |
| `6000.0.85f2-mono` | 6000.0.85f2 | Mono | n/a | 2.5.10 |
| `7000.0.0a23-il2cpp-speed` | 7000.0.0a23 | IL2CPP | Faster runtime (`OptimizeSpeed`) / Release | 2.5.11 |
| `7000.0.0a23-coreclr` | 7000.0.0a23 | CoreCLR | n/a | 2.5.11 |
| optional `6000.0.85f2-il2cpp-size` | 6000.0.85f2 | IL2CPP | Faster (smaller) builds (`OptimizeSize`) / Release | 2.5.10 |
| optional `6000.3.30f1-il2cpp-speed` | 6000.3.30f1 | IL2CPP | Faster runtime / Release | 2.5.10 |

Every report repeats what the player itself saw: `Application.unityVersion`,
`RuntimeInformation.FrameworkDescription`, the backend, `Debug.isDebugBuild`, the `DebuggableAttribute` of the
player's C# assembly, and the build settings read back from `PlayerSettings` by the build script.

Machine: Apple M4 Max, 16 cores, 64 GB, macOS 26.4.1.

## Rows

Synchronous rows run through d ∈ {1, 4, 16} frames of `[MethodImpl(NoInlining)]` recursion; every frame adds 1 to
the result of the frame below (`src/Bench/SyncRows.cs`). The catch, where there is one, is in the driver loop
("once at the top").

| Row | What |
|---|---|
| S1 | success, plain `int` return (baseline) |
| S2 | success, `struct R { bool ok; int value; int error; }` returned and checked at every level |
| S3 | success, a `try`/`catch` at every level, nothing thrown |
| S4 | failure returned as `R` from the innermost frame, propagated by the checks |
| S5 | `throw new InvalidOperationException("x")` from the innermost frame, caught once at the top |
| S6 | as S5, with `catch { throw; }` at every level |
| S7 | one pre-allocated exception instance thrown every time (no allocation of the exception object) |
| S8 | `try`/`finally` at every level, throw from the bottom |
| S9 | the first throws in the process (S5 shape at d = 4), measured at `SubsystemRegistration` before anything else of this project runs: samples 1, 2, 3 and the median of samples 11 to 40 |
| S5b | extra: S5 at d = 1, but the catching frame sits on top of 64 additional frames. Tests whether a throw pays for frames *below* the catch (a whole-stack walk) |
| S5n | extra: S5 at d = 16 with `Application.SetStackTraceLogType(type, StackTraceLogType.None)` for every log type |

Async rows: a chain of depth n ∈ {2, 3, 5} is n async methods, level k doing
`return await Level(k - 1, ...) + 1;` (`src/Bench/UniTaskRows.cs`). The innermost level decides the outcome. The
driver starts the chain, completes the gate if the row suspends, and reads the result with
`GetAwaiter().GetResult()` inside one `try`/`catch`; the same driver runs every row of a family.

| Row | What |
|---|---|
| A1 | success; the innermost level returns without awaiting, so every `await` above it sees a completed task |
| A2 | success; the innermost level awaits `Gate.Wait()` and really suspends; the driver completes the gate, which resumes every level inline |
| A3 | `ct.ThrowIfCancellationRequested()` on a cancelled token in the innermost level, synchronously; the `OperationCanceledException` (OCE) propagates through all n levels |
| A4 | the innermost level awaits the gate; the driver cancels it (`TrySetCanceled`), so the OCE is raised after one real suspension |
| A5s | cancellation as a value, synchronous: the innermost level awaits `UniTask.FromCanceled<int>(ct).SuppressCancellationThrow()` (what UniTask's own factories return for a cancelled token) and every level returns `R`, checked by its caller |
| A5p | as A5s, after one suspension: `await Gate.Wait().SuppressCancellationThrow()` and the gate is cancelled |
| A6v | failure as `R` from the innermost level through the same chain |
| A6t | `throw new InvalidOperationException("x")` in the innermost level through the same chain |
| A7 | `Task` chains of the same shape (A1, A3, A6t), with the `UnitySynchronizationContext` removed while the driver runs (as `AsyncCfeTask.Drive` in the positioning experiment does; every chain here completes synchronously, so no continuation is scheduled anyway), and `UnityEngine.Awaitable` chains (A1, A3) |

Why a gate and not `UniTask.Yield()`: `Gate` (`src/Bench/UniTaskRows.cs`) is a reusable `IUniTaskSource<int>`
built on `UniTaskCompletionSourceCore<int>`, the same core as UniTask's own pooled sources. Completing it runs the
continuations inline, so one operation is "start the chain, suspend at the bottom, resume every level" and
thousands of operations fit in one frame. `UniTask.Yield()` would resume only at the next player-loop tick, so the
time would be dominated by frame scheduling, not by the await chain. Cancelling the gate with `TrySetCanceled` is
what UniTask's sources do when their token fires while pending (inference from `UniTaskCompletionSourceCore`,
which every UniTask promise uses).

## Method

- `src/Bench/PlayerRunner.cs` reuses the approach of the positioning experiment's player runner (branch
  `kwan3854/nope-positioning`, `unity/template/Assets/Bench/PlayerRunner.cs`): work is sliced across frames
  (`yield return null` between slices, so UniTask's IL2CPP runners return to their pool at `LastPostLateUpdate`);
  the first pass warms each row up in 5 rounds of 24 frames separated by 120 ms pauses (CoreCLR tiering); several
  passes over the whole list; median **and** minimum over all samples of a row; allocation measured with
  `GC.GetAllocatedBytesForCurrentThread` on CoreCLR and as heap growth with the GC disabled on Mono and IL2CPP
  (where that API is unusable).
- **Iteration counts are scaled per row.** Throwing rows are thousands of times slower than value rows, so the
  number of operations per frame is calibrated per row (after the warm-up, from the fastest of five frames) to
  about 1 ms of work. A sample is the mean over 8 such frames; every sample of every row therefore lasts about
  8 ms. The calibrated operations per frame are printed in every table (`Ops/frame`).
- **Checksums** prove the work: success rows return x + d per operation, failure rows add x + 100000 at the top
  (from the propagated error code for value rows, from the catch for throwing rows), and S6 / S8 add 1,000,000
  per handler execution (d per operation). Rows that must agree share a check key and are compared in every
  report; the merged reports also flag a checksum that differs between processes.
- **No folding:** every frame adds `SyncRows.Step`, a static field read after the recursive call, instead of the
  constant 1, so that clang cannot turn the recursion into a loop (accumulator tail-recursion elimination); the
  generated C++ and the machine code are checked below.
- `run.sh` runs only already-built players: N interleaved passes, each pass runs every target once after a
  `wait_quiet` step (wait until the 1-minute load average is below `LOAD_MAX`, default 4, for at most `WAIT_MAX`,
  default 600 s; the load seen is recorded in every raw report). Inside a process the list is run twice
  (`INPROC_PASSES`). `summarize.py` pools the samples of all processes per row.

## How to reproduce

```sh
cd docs/design/2.0/experiments/exception-cost
./build.sh 6000.0.85f2 il2cpp          # speed (Faster runtime) is the default codegen
./build.sh 6000.0.85f2 mono
./build.sh 7000.0.0a23 il2cpp
./build.sh 7000.0.0a23 coreclr
./build.sh 6000.0.85f2 il2cpp size     # optional
./build.sh 6000.3.30f1 il2cpp          # optional
./run.sh 3                             # 3 interleaved passes over every built player, then summarize.py
```

`build.sh` creates `work/u<version>` (Unity 6.x) or `work-u7/u<version>` (Unity 7), copies `src/`, builds with a
30-minute watchdog and writes `results/builds/<target>.txt`. Builds of one editor version must run one after
the other. Third-party code is restored at build time, never vendored: UniTask (MIT licence) from OpenUPM.

## Results

Not yet measured.
