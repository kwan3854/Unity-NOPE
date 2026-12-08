# Correctness run (not a timing): 7000.0.0a23-coreclr

Written by `smoke.sh`: one player process with tiny iteration counts. Every time is removed; what remains does not depend on machine load: the checksum verdict of every row, the bytes allocated per operation, and the probes. Player exit code: 0.

## Environment: Unity 7000.0.0a23 player, CoreCLR

- Runtime: .NET 10.0.10-dev; scripting backend CoreCLR; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend CoreCLR; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: GC.GetAllocatedBytesForCurrentThread

### Exception.StackTrace in this player

| Shape | Exception | StackTrace length (chars) | Lines | First line | Last line |
|---|---|---:|---:|---|---|
| S5 d=1 | InvalidOperationException | 185 | 3 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |
| S5 d=4 | InvalidOperationException | 335 | 6 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |
| S5 d=16 | InvalidOperationException | 935 | 18 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |
| S5 d=1, caught right away, 64 extra frames below the catching frame | InvalidOperationException | 99 | 2 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at ExceptionCost.Probes.DeepCatch(Int32 extra)` |
| S6 d=4 (catch + throw; per level) | InvalidOperationException | 335 | 6 | `at ExceptionCost.SyncRows.S6(Int32 d, Int32 x)` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |
| S7 d=16 (shared instance) | InvalidOperationException | 935 | 18 | `at ExceptionCost.SyncRows.S7(Int32 d, Int32 x)` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |
| S7 d=1 (same instance again) | InvalidOperationException | 185 | 3 | `at ExceptionCost.SyncRows.S7(Int32 d, Int32 x)` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |
| A3 UniTask n=3 | OperationCanceledException | 219 | 3 | `at Cysharp.Threading.Tasks.UniTask.CanceledResultSource'1.GetResult(Int16 token)` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |
| A6t UniTask n=3 | InvalidOperationException | 669 | 8 | `at ExceptionCost.UniTaskRows.Level(Int32 level, Int32 x, Leaf leaf, CancellationToken ct)` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |
| A3 Task n=3 | OperationCanceledException | 552 | 7 | `at System.Threading.CancellationToken.ThrowOperationCanceledException()` | `at ExceptionCost.Probes.Trace(StringBuilder sb, String shape, Func'1 body)` |

### UniTask chains started with .Forget()

| Chain started with .Forget() | PropagateOperationCanceledException | UnobservedTaskException handler | Exception/Error logs | Handler calls |
|---|---|---|---:|---:|
| A3 n=3 (OCE, synchronous) | False | none | 0 | 0 |
| A4 n=3 (OCE after suspension) | False | none | 0 | 0 |
| A6t n=3 (InvalidOperationException) | False | none | 1 (`Exception: InvalidOperationException: x`) | 0 |
| A3 n=3 (OCE, synchronous) | False | registered | 0 | 0 |
| A4 n=3 (OCE after suspension) | False | registered | 0 | 0 |
| A6t n=3 (InvalidOperationException) | False | registered | 0 | 1 |
| A3 n=3 (OCE, synchronous) | True | none | 1 (`Exception: OperationCanceledException: The operation was canceled.`) | 0 |
| A4 n=3 (OCE after suspension) | True | none | 1 (`Exception: OperationCanceledException: The operation was canceled.`) | 0 |
| A6t n=3 (InvalidOperationException) | True | none | 1 (`Exception: InvalidOperationException: x`) | 0 |
| A3 n=3 (OCE, synchronous) | True | registered | 0 | 1 |
| A4 n=3 (OCE after suspension) | True | registered | 0 | 1 |
| A6t n=3 (InvalidOperationException) | True | registered | 0 | 1 |

## Rows

| Family | Row | d or n | What | B/op | Checksum | Check |
|---|---|---:|---|---:|---:|---|
| sync | S1 | 1 | success, plain int return | 0 | 131328 | first of ok d=1 |
| sync | S1 | 4 | success, plain int return | 0 | 132864 | first of ok d=4 |
| sync | S1 | 16 | success, plain int return | 0 | 139008 | first of ok d=16 |
| sync | S2 | 1 | success, struct result checked per level | 0 | 131328 | ok (ok d=1) |
| sync | S2 | 4 | success, struct result checked per level | 0 | 132864 | ok (ok d=4) |
| sync | S2 | 16 | success, struct result checked per level | 0 | 139008 | ok (ok d=16) |
| sync | S3 | 1 | success, try/catch per level, nothing thrown | 0 | 131328 | ok (ok d=1) |
| sync | S3 | 4 | success, try/catch per level, nothing thrown | 0 | 132864 | ok (ok d=4) |
| sync | S3 | 16 | success, try/catch per level, nothing thrown | 0 | 139008 | ok (ok d=16) |
| sync | S4 | 1 | failure as struct result, checked per level | 0 | 51330816 | first of fail d=1 |
| sync | S4 | 4 | failure as struct result, checked per level | 0 | 51330816 | first of fail d=4 |
| sync | S4 | 16 | failure as struct result, checked per level | 0 | 51330816 | first of fail d=16 |
| sync | S5 | 1 | throw new, caught once at the top | 296 | 51330816 | ok (fail d=1) |
| sync | S5 | 4 | throw new, caught once at the top | 760 | 51330816 | ok (fail d=4) |
| sync | S5 | 16 | throw new, caught once at the top | 2376 | 51330816 | ok (fail d=16) |
| sync | S6 | 1 | throw new, catch + throw; per level | 296 | 563330816 | first of fail+handlers d=1 |
| sync | S6 | 4 | throw new, catch + throw; per level | 760 | 2099330816 | first of fail+handlers d=4 |
| sync | S6 | 16 | throw new, catch + throw; per level | 2376 | 8243330816 | first of fail+handlers d=16 |
| sync | S7 | 1 | throw a pre-allocated instance, caught at the top | 176 | 51330816 | ok (fail d=1) |
| sync | S7 | 4 | throw a pre-allocated instance, caught at the top | 640 | 51330816 | ok (fail d=4) |
| sync | S7 | 16 | throw a pre-allocated instance, caught at the top | 2256 | 51330816 | ok (fail d=16) |
| sync | S8 | 1 | throw new, try/finally per level | 296 | 563330816 | ok (fail+handlers d=1) |
| sync | S8 | 4 | throw new, try/finally per level | 760 | 2099330816 | ok (fail+handlers d=4) |
| sync | S8 | 16 | throw new, try/finally per level | 2376 | 8243330816 | ok (fail+handlers d=16) |
| sync | S5b | 1 | S5 with 64 extra frames below the catching frame | 296 | 51330816 | ok (fail d=1) |
| sync | S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 2376 | 51330816 | ok (fail d=16) |
| sync | X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 352 | 51330816 | first of capture |
| sync | X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 1120 | 51330816 | ok (capture) |
| UniTask | A1 | 2 | success, completed synchronously | 0 | 131840 | first of async ok n=2 |
| UniTask | A1 | 3 | success, completed synchronously | 0 | 132352 | first of async ok n=3 |
| UniTask | A1 | 5 | success, completed synchronously | 0 | 133376 | first of async ok n=5 |
| UniTask | A2 | 2 | success, innermost suspends once (Gate) | 0 | 131840 | ok (async ok n=2) |
| UniTask | A2 | 3 | success, innermost suspends once (Gate) | 0 | 132352 | ok (async ok n=3) |
| UniTask | A2 | 5 | success, innermost suspends once (Gate) | 0 | 133376 | ok (async ok n=5) |
| UniTask | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 960 | 102530816 | first of async cancel n=2 |
| UniTask | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 1288 | 102530816 | first of async cancel n=3 |
| UniTask | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 1944 | 102530816 | first of async cancel n=5 |
| UniTask | A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 656 | 102530816 | ok (async cancel n=2) |
| UniTask | A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 832 | 102530816 | ok (async cancel n=3) |
| UniTask | A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 1184 | 102530816 | ok (async cancel n=5) |
| UniTask | A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 48 | 102530816 | ok (async cancel n=2) |
| UniTask | A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 48 | 102530816 | ok (async cancel n=3) |
| UniTask | A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 48 | 102530816 | ok (async cancel n=5) |
| UniTask | A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 152 | 102530816 | ok (async cancel n=2) |
| UniTask | A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 152 | 102530816 | ok (async cancel n=3) |
| UniTask | A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 152 | 102530816 | ok (async cancel n=5) |
| UniTask | A6v | 2 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=2 |
| UniTask | A6v | 3 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=3 |
| UniTask | A6v | 5 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=5 |
| UniTask | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 1176 | 51330816 | ok (async fail n=2) |
| UniTask | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 2112 | 51330816 | ok (async fail n=3) |
| UniTask | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 3392 | 51330816 | ok (async fail n=5) |
| Task | A1 | 2 | success, completed synchronously | 143 | 131840 | ok (async ok n=2) |
| Task | A1 | 3 | success, completed synchronously | 214 | 132352 | ok (async ok n=3) |
| Task | A1 | 5 | success, completed synchronously | 358 | 133376 | ok (async ok n=5) |
| Task | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 1680 | 102530816 | ok (async cancel n=2) |
| Task | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 2784 | 102530816 | ok (async cancel n=3) |
| Task | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 5464 | 102530816 | ok (async cancel n=5) |
| Task | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 1640 | 51330816 | ok (async fail n=2) |
| Task | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 2808 | 51330816 | ok (async fail n=3) |
| Task | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 4552 | 51330816 | ok (async fail n=5) |
| Awaitable | A1 | 2 | success, completed synchronously | 0 | 131840 | ok (async ok n=2) |
| Awaitable | A1 | 3 | success, completed synchronously | 0 | 132352 | ok (async ok n=3) |
| Awaitable | A1 | 5 | success, completed synchronously | 0 | 133376 | ok (async ok n=5) |
| Awaitable | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 1280 | 102530816 | ok (async cancel n=2) |
| Awaitable | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 2184 | 102530816 | ok (async cancel n=3) |
| Awaitable | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 4464 | 102530816 | ok (async cancel n=5) |
