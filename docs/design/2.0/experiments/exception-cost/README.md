# Exception cost in shipped Unity players (research A, issue #121)

Status (2026-12-09): **measured.** All six players are built from the final sources and pass a correctness run
(every checksum agrees). Allocation, stack-trace contents, generated code, the IL2CPP throw path and UniTask's
cancellation and `.Forget()` behaviour are answered below without a clock. Timings of the four required players were
taken on 2026-12-09 on a quiet machine (section [Timing](#timing-measured-2026-12-09)); the two optional players
(`il2cpp-size`, `mono-nopdb`) were not timed.

Timing runs were made on 2026-12-08 while the 1-minute load average was between 200 and 400, with up to 15 agents
running Unity. Those runs are **invalid: taken under load average > 200**. They are not reported here; the raw files
were moved out of `results/` to `work/invalid-under-load-2026-12-08/` (git-ignored). The script that made them,
`run.sh`, has been kept and now refuses to start under load.

Every statement below is labelled **measured** (in these players), **cited** (file and line, or URL with access
date), or **inference**.

## Question

What does it cost, in shipped players, to signal a failure or a cancellation by **throwing** compared with
**returning a value**? Is "exceptions are too slow in Unity" true on each runtime, and by how much, per frame of
stack and per `await`?

## Targets

macOS arm64 standalone players, non-development, managed stripping Minimal, C# compiled with
`-releaseCodeOptimization` (Unity 7000.0.0a23 compiles player scripts unoptimised in batch mode without it).
Each project is a new Unity project with Unity's default package set for that editor (merged into the manifest
by the editor on first open) plus UniTask from OpenUPM.

| Target (directory name) | Editor | Scripting backend | IL2CPP code generation / C++ configuration | UniTask | Status |
|---|---|---|---|---|---|
| `6000.0.85f2-il2cpp-speed` | 6000.0.85f2 | IL2CPP | Faster runtime (`OptimizeSpeed`) / Release | 2.5.10 | built, correct |
| `6000.0.85f2-mono` | 6000.0.85f2 | Mono | n/a | 2.5.10 | built, correct |
| `7000.0.0a23-il2cpp-speed` | 7000.0.0a23 | IL2CPP | Faster runtime (`OptimizeSpeed`) / Release | 2.5.11 | built, correct |
| `7000.0.0a23-coreclr` | 7000.0.0a23 | CoreCLR | n/a | 2.5.11 | built, correct |
| optional `6000.0.85f2-il2cpp-size` | 6000.0.85f2 | IL2CPP | Faster (smaller) builds (`OptimizeSize`) / Release | 2.5.10 | built, correct |
| extra `6000.0.85f2-mono-nopdb` | 6000.0.85f2 | Mono | n/a | 2.5.10 | the Mono player with its `.pdb` files deleted (`make-mono-nopdb.sh`), correct |
| optional `6000.3.30f1-il2cpp-speed` | 6000.3.30f1 | IL2CPP | Faster runtime / Release | 2.5.10 | **dropped**: the build failed with "No space left on device" on 2026-12-08 and the project was deleted to free disk |

Every report repeats what the player itself saw: `Application.unityVersion`,
`RuntimeInformation.FrameworkDescription`, the backend, `Debug.isDebugBuild`, the `DebuggableAttribute` of the
player's C# assembly, and the build settings read back from `PlayerSettings` by the build script
(`results/builds/<target>.txt`). In every player `Debug.isDebugBuild` is False and the assembly has
`IsJITOptimizerDisabled = False` (measured).

Machine: Apple M4 Max, 16 logical processors, 64 GB, macOS 26.4.1 (reported by the players).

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
| X1 | extra: `ExceptionDispatchInfo.Capture(e)` of an exception that was thrown through d ∈ {4, 16} frames (no throw in the measured loop). This is what UniTask's `ExceptionResultSource` and the `Task` / `Awaitable` builders do once per faulted level |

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
- **Two run scripts, both for already-built players only (they never build):**
  - `smoke.sh` is the **correctness** run: each player once, one at a time, with 1 sample and 0.2 ms frames. It
    writes `results/correctness-<target>.md` with every time removed (checksum verdicts, bytes per operation,
    the stack-trace and `.Forget()` probes) and `results/allocation.md` (bytes per operation, all targets).
  - `run.sh` is the **timing** run: N interleaved passes; each pass runs every target once, one process at a
    time. Before each player it refuses to start if less than `MIN_FREE_GB` (25) is free, and waits until the
    1-minute load average is below `LOAD_MAX` (default **8**) for at most `WAIT_MAX` (900 s); if the load is still
    higher it **stops with exit code 4** (`FORCE=1` runs anyway and says so). Every raw report ends with a comment
    that records `uptime` **before and after** the process, the waited time, the load seen, and any other Unity
    editor or player that was running when it started. Inside a process the list is run twice (`INPROC_PASSES`).
    A hanging player is killed by PID after `PLAYER_TIMEOUT` (1800 s). `summarize.py` then pools the samples of
    all processes per row into `results/<target>.md` and `results/summary.md`.

## How to reproduce

```sh
cd docs/design/2.0/experiments/exception-cost
./build.sh 6000.0.85f2 il2cpp          # speed (Faster runtime) is the default codegen
./build.sh 6000.0.85f2 mono
./build.sh 7000.0.0a23 il2cpp
./build.sh 7000.0.0a23 coreclr
./build.sh 6000.0.85f2 il2cpp size     # optional
./make-mono-nopdb.sh                   # copies the Mono player, deletes its .pdb files, re-signs ad hoc
./smoke.sh                             # correctness run of every built player (no timing)
./run.sh 3                             # timing: quiet machine only; 3 interleaved passes, then summarize.py
```

`build.sh` creates `work/u<version>` (Unity 6.x) or `work-u7/u<version>` (Unity 7), copies `src/`, builds with a
30-minute watchdog and writes `results/builds/<target>.txt`; for IL2CPP it then runs `inspect-il2cpp.sh` and
deletes the generated C++ (except `ExceptionCost.cpp`) and the dSYM to save disk. Run one Unity process at a time.
Third-party code is restored at build time, never vendored: UniTask (MIT licence) from OpenUPM.

## Results

### Correctness (measured, all targets)

All six players exit 0, and in each of them all 67 rows agree with their check key (no `MISMATCH`):
`results/correctness-<target>.md`. Runs: 2026-12-09 00:05 to 00:14, one player at a time, 1-minute load average
5 to 80 (other agents' work). This is not a timing; nothing below depends on the load.

### The compiler kept the work (measured, generated code)

`results/il2cpp-codegen-<target>.txt` holds the generated C++ of S1, S3, S5, S6, S7 and S8 for the three IL2CPP
players, plus the arm64 disassembly of S1 located with the dSYM. In all three, S1 contains a `bl` to its own start
address (`0x383ca4` in `6000.0.85f2-il2cpp-speed`, `0x1b0ba4` in `-size`, `0x483730` in `7000.0.0a23-il2cpp-speed`):
the recursion is a real call, not a loop. The checksums prove the same for Mono and CoreCLR.

### How IL2CPP throws (cited, generated code and libil2cpp of the installed editors)

- **Throw:** `throw new X()` becomes `IL2CPP_RAISE_MANAGED_EXCEPTION(ex, method)` (every throwing row in
  `results/il2cpp-codegen-*.txt`) → `il2cpp_codegen_raise_exception`, which first clears `trace_ips` and
  `stack_trace` (`libil2cpp/codegen/il2cpp-codegen.h:383-387`, `codegen/il2cpp-codegen.cpp:438-444`, 6000.0.85f2)
  → `vm::Exception::Raise` → `PrepareExceptionForThrow`, then **`throw Il2CppExceptionWrapper(ex)`, a C++
  exception** (`vm/Exception.cpp:109-113`; 7000.0.0a23: `vm/Exception.cpp:128-134`).
- **Stack capture at every throw:** `PrepareExceptionForThrow` (`vm/Exception.cpp:31-107`; 7000.0.0a23 `:37`)
  calls `StackTrace::GetStackFrames()` (`:44`), which on macOS is `NativeMethodStack::GetStackFrames`
  (`vm/StackTrace.cpp:207`, `:256-266`): `os::StackTrace::WalkStack` → `backtrace(callstack, 128)` over the
  **whole native stack** of the thread (`os/Posix/StackTrace.cpp:14-37`; 7000.0.0a23 `:23`), and for every
  native frame `NativeSymbol::GetMethodFromNativeSymbol` (`vm/StackTrace.cpp:211`) to find the managed method.
  It then allocates two arrays of one pointer per managed frame (`trace_ips`, `native_trace_ips`,
  `vm/Exception.cpp:75-78`). Native stack traces are on for Darwin, iOS, Android, Windows and Linux
  (`il2cpp-config.h:141`; 7000.0.0a23 `:128`).
- **Catch:** a C++ `catch(Il2CppExceptionWrapper& e)` at every managed `try`, then a class check; a handler of
  the wrong type does `throw e;` (S5, S6 in the codegen files).
- **`throw;` and `finally` do not capture again:** `throw;` becomes `IL2CPP_RETHROW_MANAGED_EXCEPTION`
  (`codegen/il2cpp-codegen.h:389`) → `vm::Exception::Rethrow`, which only throws the C++ wrapper
  (`vm/Exception.cpp:115-118`; 7000.0.0a23 `:136-141`). `try`/`finally` is a `FinallyHelper` whose destructor runs
  the finally block and calls `RethrowException` (`vm-utils/Finally.h:35-51`, `vm-utils/Finally.cpp:5-8`).
- Unity's manual says IL2CPP's managed stack traces can include file and line ("Method Name, File Name, and Line
  Number" setting) and that script debugging "comes at the expense of a larger program size and decreased
  performance" (cited: https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/scripting-backends/il2cpp/il2cpp-managed-stack-traces,
  accessed 2026-12-08). These players use the default, `MethodOnly` (measured, build report).

### Does a release player capture a stack trace on throw? (measured, with the cited mechanism)

Yes, on every runtime: `Exception.StackTrace` is non-empty in every non-development player. Lines of
`Exception.StackTrace` (from the probe in `correctness-<target>.md`; the catch is in `Probes.Trace`):

| Shape | Mono 6000.0.85f2 | IL2CPP 6000.0.85f2 (speed and size) | IL2CPP 7000.0.0a23 | CoreCLR 7000.0.0a23 |
|---|---:|---:|---:|---:|
| S5, d = 1 | 3 | 5 | 5 | 3 |
| S5, d = 16 | 18 | 20 | 20 | 18 |
| S5 d = 1, catch on top of 64 more frames (S5b) | **2** | **69** | **69** | **2** |
| S7 (shared instance), d = 16 | 18 | 20 | 20 | 18 |
| UniTask A3, n = 3 (OCE) | 3 | 6 (speed), 7 (size) | 6 | 3 |
| UniTask A6t, n = 3 | 8 | 38 (speed), 47 (size) | 32 | 8 |
| Task A3, n = 3 | 7 | 42 | 42 | 7 |

- **IL2CPP records the whole stack, including every frame below the catch** (measured: S5b has 69 lines, ending
  at `UnityEngine.SetupCoroutine.InvokeMoveNext`; cited: the `backtrace` walk above). Mono and CoreCLR record
  only the frames between the throw and the catch (S5b: 2 lines).
- **Mono release players resolve source paths**, because Unity ships the `.pdb` files in
  `Contents/Resources/Data/Managed`. Measured: the first trace line reads `in ~/orca/workspaces...` (a source
  path; the probe truncates the line before the line number) in `6000.0.85f2-mono`, and a module id `<322f...>`
  instead in `-mono-nopdb`. The shipped app holds 52 `.pdb` files.
- **Bytes allocated per throw** (measured, `results/allocation.md`; CoreCLR exact, Mono and IL2CPP heap growth):

| Row | Mono | Mono, no pdb | IL2CPP 6 speed | IL2CPP 6 size | IL2CPP 7 | CoreCLR 7 |
|---|---:|---:|---:|---:|---:|---:|
| S4 value, any d | 0 | 0 | 0 | 0 | 0 | 0 |
| S5, d = 1 / 4 / 16 | 341 / 416 / 704 | 344 / 407 / 696 | 376 / 408 / 608 | 380 / 412 / 612 | 320 / 344 / 552 | 296 / 760 / 2376 |
| S7 shared, d = 1 / 4 / 16 | 93 / 155 / 452 | 92 / 159 / 444 | 152 / 184 / 384 | 152 / 184 / 384 | 156 / 180 / 388 | 176 / 640 / 2256 |
| S6 `throw;` per level, d = 16 | 4824 | 4816 | 608 | 612 | 552 | 2376 |
| S8 `finally` per level, d = 16 | 704 | 696 | 604 | 608 | 548 | 2376 |
| S5b (64 frames below the catch) | 339 | 346 | 1856 | 1860 | 1524 | 296 |
| S5n (`SetStackTraceLogType` None), d = 16 | 700 | 692 | 604 | 608 | 548 | 2376 |
| X1 `ExceptionDispatchInfo.Capture`, d = 4 / 16 | **2304 / 7456** | 620 / 1652 | 900 / 1961 | 899 / 1956 | 940 / 2212 | 352 / 1120 |

  Reading (measured numbers, inference where said):
  - A throw allocates on every runtime even when the exception object is reused (S7), because the trace is
    captured again at each throw. On IL2CPP that matches the cited `il2cpp_codegen_raise_exception`, which clears
    the old trace first.
  - Per frame between throw and catch, a throw costs about 16 B on IL2CPP (two pointer arrays, as cited), about
    24 B on Mono, and about 135 to 155 B on CoreCLR.
  - On IL2CPP, a throw also pays for frames *below* the catch: 1.2 to 1.5 kB more for 64 frames.
  - `throw;` adds nothing on IL2CPP or CoreCLR. On Mono it appends to the trace at every level (4.8 kB at
    d = 16).
  - `SetStackTraceLogType(None)` does not change what a throw allocates on any runtime.
- **Is the stack trace the dominant cost?** Not answered yet: it needs the S5 vs S7 vs S5b vs S5n times, which
  measured in [Timing](#timing-measured-2026-12-09): reusing the exception (S7) costs the same as allocating it (S5)
  on every runtime (ratio 0.8 to 1.0), so the exception object is not the cost; frames *below* the catch add 31 to
  35 ns each on IL2CPP (S5b) and nothing on Mono and CoreCLR, which matches the whole-stack `backtrace`.

### UniTask: cancellation through an await chain, and `.Forget()` (cited and measured)

Cited from the installed package `com.cysharp.unitask` 2.5.10 (Unity 6 project) and 2.5.11 (Unity 7 project),
restored by `build.sh` into `Library/PackageCache/com.cysharp.unitask@<hash>`. The six files below are
byte-identical in both versions (measured with `cmp`), so the line numbers hold for both:

- **An OCE is rethrown as a new OCE at every await level.** The level that throws stores the exception in its
  builder (`Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:182`). Its task is
  `UniTask.FromException<T>(ex)` (`:166`), which turns any OCE into `FromCanceled<T>(oce.CancellationToken)`
  (`Runtime/UniTask.Factory.cs:40-47`), a new `CanceledResultSource<T>` (`:67-77`, class at `:438`). The
  awaiting level's `GetResult` then does `throw new OperationCanceledException(cancellationToken)` (`:449`). So
  a cancelled chain of n levels throws n times. Measured, consistent with this: the A3 trace starts at
  `CanceledResultSource'1.GetResult` and holds only the last hop, and A3 allocation grows per level. For example
  CoreCLR goes 960 / 1288 / 1944 B at n = 2 / 3 / 5, about 330 B per level, and IL2CPP 6 goes
  1312 / 1828 / 2964 B.
- **A non-OCE failure is captured and rethrown with `ExceptionDispatchInfo` at every level.** The source is
  `ExceptionResultSource<T>`, which calls `ExceptionDispatchInfo.Capture` in its constructor
  (`UniTask.Factory.cs:360`) and `exception.Throw()` in `GetResult` (`:370`). It has a finalizer that reports
  the exception if nobody read it (`:399-405`). Measured: A6t allocates 1176 / 2112 / 3392 B on CoreCLR at
  n = 2 / 3 / 5, and 2576 / 4120 / 7864 B on IL2CPP 6.
- **Cancellation as a value allocates a small constant amount, whatever the depth** (measured):
  - A5s allocates 64 B on Mono and IL2CPP, 48 B on CoreCLR. That is one `CanceledResultSource<T>` from
    `FromCanceled(ct)` with a non-default token (`UniTask.Factory.cs:75`); inference.
    `SuppressCancellationThrow` on a source returns an `IsCanceledSource` that checks the status and never calls
    the throwing `GetResult` (`Runtime/UniTask.cs:475`, `:499`).
  - A5p allocates about 150 to 270 B. A6v and the success rows A1 and A2 allocate 0 B.
  - For comparison, `Task` A1 (success) allocates 143 to 639 B, and `Awaitable` A1 0 B.
- **`.Forget()`** is `Runtime/UniTaskExtensions.cs:552` (`UniTask`) and `:622` (`UniTask<T>`). A synchronously
  faulted task is published at `:563` / `:633`; one that completes later is published at `:578` / `:648`.
  Publishing goes through `UniTaskScheduler.PublishUnobservedTaskException` (`Runtime/UniTaskScheduler.cs:41`).
  That method **returns early for an OCE unless `PropagateOperationCanceledException` is true**
  (`UniTaskScheduler.cs:45`). The field defaults to `false` (`UniTaskScheduler.cs:18`). Otherwise the exception
  goes to the `UnobservedTaskException` handler if one is registered, else to `Debug.LogException` (`:90`).
  Measured, identical in all six players (`correctness-<target>.md`, "UniTask chains started with .Forget()"):

| Chain started with `.Forget()` | `PropagateOperationCanceledException` false | true |
|---|---|---|
| A3, OCE thrown synchronously | **nothing**: 0 logs, 0 handler calls | 1 `LogException`, or 1 handler call if a handler is registered |
| A4, OCE after one suspension | **nothing**: 0 logs, 0 handler calls | 1 `LogException`, or 1 handler call |
| A6t, `InvalidOperationException` | 1 `LogException`, or 1 handler call | 1 `LogException`, or 1 handler call |

  So by default a cancelled `.Forget()` chain is silent, and a failed one is always reported.

### `Application.SetStackTraceLogType` and "Script debugging" (cited, measured, inference)

- **`SetStackTraceLogType`** "Set stack trace logging options… Useful when you want more debugging information
  when a log message is printed to the log" (cited:
  https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/application/setstacktracelogtype,
  accessed 2026-12-08). It controls the stack trace attached to **log messages**.
  - Measured: S5n (all log types set to `None`) allocates the same as S5 at d = 16 on every runtime (table
    above). So it does not stop the capture on throw.
  - Measured (timing run): S5n takes the same time as S5 at d = 16 on every runtime (ratio 0.9 to 1.0,
    `results/<target>.md`). For an exception that is thrown and caught but never logged, it changes nothing.
- **Script debugging** was not built (no measurement). On IL2CPP, a player built with script debugging compiles
  `IL2CPP_MONO_DEBUGGER`, and then every throw first calls `Debugger::HandleException` (cited:
  `vm/Exception.cpp:33-35`; 7000.0.0a23 `:39-41`). The IL2CPP stack-trace setting "Method Name, File Name, and Line
  Number" makes `DebugSymbolsAvailable()` true. In that case each throw allocates one `StackFrame` object, plus
  the file name string, per frame, instead of one pointer (cited: `vm/Exception.cpp:69-92`). Inference: both make
  every throw more expensive, and neither matters for code that does not throw.
- **Mono `.pdb` files** (shipped in release players, measured): with them, `ExceptionDispatchInfo.Capture`
  allocates 3.7 to 4.5 times more (X1: 2304 vs 620 B at d = 4, 7456 vs 1652 B at d = 16).
  - Cited: Unity's Mono builds `new System.Diagnostics.StackTrace(exception, 0, true)` (with file information)
    in the `ExceptionDispatchInfo` constructor
    (https://github.com/Unity-Technologies/mono/blob/unity-main/mcs/class/referencesource/mscorlib/system/runtime/exceptionservices/exceptionservicescommon.cs,
    lines 45-57, accessed 2026-12-08; branch head, not necessarily the shipped revision).
  - The same pdb effect shows wherever an async builder captures: UniTask A6t 2324 vs 1456 B, `Awaitable` A3
    3024 vs 1784 B, `Task` A3 3232 vs 2552 B, all at n = 2 (measured).
  - The time cost is not measured: the no-pdb player was not part of the timing run.

### Timing (measured 2026-12-09)

Command: `./run.sh 3 6000.0.85f2-il2cpp-speed 6000.0.85f2-mono 7000.0.0a23-il2cpp-speed 7000.0.0a23-coreclr`, one
player process at a time, interleaved passes, 2 in-process passes each. Every number is in `results/summary.md` and
`results/<target>.md` (median and minimum over the pooled samples); the raw reports are `results/raw/<target>/pass-<k>.md`,
each ending with the `uptime` before and after its process.

Load (`uptime`, 1-minute / 5-minute / 15-minute averages): 4.65 to 7.63 at the start of every process (before:
4.86 4.80 5.67 at 02:55; last: 6.19 7.41 6.98 at 03:09). One process ended at 20.25 (6000.0.85f2 IL2CPP pass 2: a burst
of file-system indexing); its samples are pooled with the two others and the minimum is reported next to the median.
`run.sh` then waited 15 minutes for the load to fall below 8 before the third Mono pass, and stopped (exit 4): **the
Mono player has two passes, the other three players three.** `summarize.py` was run by hand afterwards. An idle Unity
6000.3.30f1 Editor of an unrelated project was open during the whole run (listed in every report).

| ns per operation, median (minimum) | IL2CPP 6000.0 | Mono 6000.0 | IL2CPP 7000.0 | CoreCLR 7000.0 |
|---|---:|---:|---:|---:|
| S4 failure returned as a struct, d = 1 | 1.1 (1.1) | 4.4 (4.2) | 1.3 (1.2) | 2.0 (1.8) |
| S5 throw, caught one frame up, d = 1 | 9,648 (8,530) | 1,306 (1,206) | 3,612 (3,416) | 2,470 (2,196) |
| S4 failure as a struct, d = 16 | 21.1 (19.7) | 56.6 (53.9) | 21.6 (20.6) | 29.7 (26.6) |
| S5 throw, d = 16 | 37,994 (32,017) | 7,443 (7,132) | 9,943 (9,425) | 4,988 (4,566) |
| S8 throw through `try`/`finally` at every level, d = 16 | 155,005 (140,496) | 7,482 (6,914) | 57,147 (52,760) | 5,765 (5,299) |
| UniTask, cancellation as value (`SuppressCancellationThrow`), n = 5 | 90.3 (84.5) | 250.4 (235.7) | 80.4 (75.8) | 49.7 (47.2) |
| UniTask, OCE through 5 awaits (A3) | 60,103 (53,910) | 8,458 (7,898) | 22,937 (22,089) | 15,194 (13,797) |
| UniTask, failure as value, n = 5 (A6v) | 55.9 (53.8) | 151.4 (143.2) | 61.3 (58.8) | 43.5 (40.1) |
| UniTask, failure thrown, n = 5 (A6t) | 71,010 (61,758) | 22,916 (21,404) | 25,644 (24,396) | 15,904 (13,806) |
| First throw in the process (S9, sample 1, range over processes) | 851,400 to 1,349,900 | 85,900 to 114,300 | 292,125 to 603,750 | 651,333 to 662,125 |

Reading (measured unless marked):
- A throw caught one frame up costs 1.3 µs (Mono) to 9.6 µs (IL2CPP 6000.0); returning the failure costs 1 to 4 ns:
  a ratio of about 300x (Mono), 1,250x (CoreCLR), 2,800x (IL2CPP 7000.0) and 8,700x (IL2CPP 6000.0).
- Each extra frame between throw and catch costs 160 ns (CoreCLR) to 1.9 µs (IL2CPP 6000.0). With a `finally` or a
  `catch { throw; }` at every level, a frame costs 3.3 µs (IL2CPP 7000.0) to 10 µs (IL2CPP 6000.0) on IL2CPP, because
  each one is a C++ rethrow (cited above), and 0.2 to 2.6 µs on Mono and CoreCLR (S6 and S8 slopes).
- Cancellation through UniTask costs 1.3 µs (Mono) to 9.6 µs (IL2CPP 6000.0) **per await level** (A3 slope), against
  8 to 28 ns per level as a value: 34x (Mono) to 665x (IL2CPP 6000.0) for a 5-level chain.
- `Task` and `Awaitable` chains are slower than UniTask in every row; a cancelled 5-level `Awaitable` chain costs
  164 µs on IL2CPP 6000.0.
- Unity 7's IL2CPP throws 2.7 to 3.8 times faster than Unity 6's (S5 at d = 1 and d = 16) and 1.5 to 2 times slower
  than Unity 7's CoreCLR.
- Inference: at 60 fps a frame is 16.7 ms; 100 failures per frame thrown through 16 frames cost 3.8 ms on IL2CPP
  6000.0 and 1.0 ms on IL2CPP 7000.0, as values about 2 µs.

## Files

- `src/Bench/*.cs`: the rows, harness, probes and player runner. `src/Editor/BuildScript.cs`: the batch build.
- `build.sh`, `inspect-il2cpp.sh`, `make-mono-nopdb.sh`, `smoke.sh` (correctness), `run.sh` (timing), `summarize.py`.
- `results/builds/<target>.txt`: build settings, size and build time as reported by Unity.
- `results/il2cpp-codegen-<target>.txt`: generated C++ and S1 machine code.
- `results/correctness-<target>.md`: checksum verdicts, allocation, stack-trace and `.Forget()` probes per target.
- `results/allocation.md`: bytes per operation of every row on every target.
- `results/<target>.md`, `results/summary.md`, `results/raw/<target>/pass-<k>.md`: the timing run (written by `run.sh` and `summarize.py`).
