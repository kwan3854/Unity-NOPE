# Correctness run (not a timing): 6000.0.85f2-mono

Written by `smoke.sh`: one player process with tiny iteration counts. Every time is removed; what remains does not depend on machine load: the checksum verdict of every row, the bytes allocated per operation, and the probes. Player exit code: 0.

## Environment: Unity 6000.0.85f2 player, Mono

- Runtime: Mono 6.13.0 (explicit/31fc4219); scripting backend Mono; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend Mono2x; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)

### Exception.StackTrace in this player

| Shape | Exception | StackTrace length (chars) | Lines | First line | Last line |
|---|---|---:|---:|---|---|
| S5 d=1 | InvalidOperationException | 729 | 3 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x0000f] in ~/orca/workspaces...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S5 d=4 | InvalidOperationException | 1419 | 6 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x0000f] in ~/orca/workspaces...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S5 d=16 | InvalidOperationException | 4179 | 18 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x0000f] in ~/orca/workspaces...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S5 d=1, caught right away, 64 extra frames below the catching frame | InvalidOperationException | 451 | 2 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x0000f] in ~/orca/workspaces...` | `at ExceptionCost.Probes.DeepCatch (System.Int32 extra) [0x00003] in ~/orca/workspaces/Unity-...` |
| S6 d=4 (catch + throw; per level) | InvalidOperationException | 1419 | 6 | `at ExceptionCost.SyncRows.S6 (System.Int32 d, System.Int32 x) [0x0002e] in ~/orca/workspaces...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S7 d=16 (shared instance) | InvalidOperationException | 4195 | 18 | `at ExceptionCost.SyncRows.S7 (System.Int32 d, System.Int32 x) [0x0000a] in ~/orca/workspaces...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S7 d=1 (same instance again) | InvalidOperationException | 730 | 3 | `at ExceptionCost.SyncRows.S7 (System.Int32 d, System.Int32 x) [0x0000a] in ~/orca/workspaces...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| A3 UniTask n=3 | OperationCanceledException | 694 | 3 | `at Cysharp.Threading.Tasks.UniTask+CanceledResultSource'1[T].GetResult (System.Int16 token) [0x00000] in ./Lib...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| A6t UniTask n=3 | InvalidOperationException | 2008 | 8 | `at ExceptionCost.UniTaskRows.Level (System.Int32 level, System.Int32 x, ExceptionCost.Leaf leaf, System.Thread...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| A3 Task n=3 | OperationCanceledException | 1651 | 7 | `at System.Threading.CancellationToken.ThrowOperationCanceledException () [0x00010] in <9fbe473844f74f86a0ddf0a...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |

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
| sync | S5 | 1 | throw new, caught once at the top | 341 | 51330816 | ok (fail d=1) |
| sync | S5 | 4 | throw new, caught once at the top | 416 | 51330816 | ok (fail d=4) |
| sync | S5 | 16 | throw new, caught once at the top | 704 | 51330816 | ok (fail d=16) |
| sync | S6 | 1 | throw new, catch + throw; per level | 406 | 563330816 | first of fail+handlers d=1 |
| sync | S6 | 4 | throw new, catch + throw; per level | 828 | 2099330816 | first of fail+handlers d=4 |
| sync | S6 | 16 | throw new, catch + throw; per level | 4824 | 8243330816 | first of fail+handlers d=16 |
| sync | S7 | 1 | throw a pre-allocated instance, caught at the top | 93 | 51330816 | ok (fail d=1) |
| sync | S7 | 4 | throw a pre-allocated instance, caught at the top | 155 | 51330816 | ok (fail d=4) |
| sync | S7 | 16 | throw a pre-allocated instance, caught at the top | 452 | 51330816 | ok (fail d=16) |
| sync | S8 | 1 | throw new, try/finally per level | 348 | 563330816 | ok (fail+handlers d=1) |
| sync | S8 | 4 | throw new, try/finally per level | 410 | 2099330816 | ok (fail+handlers d=4) |
| sync | S8 | 16 | throw new, try/finally per level | 704 | 8243330816 | ok (fail+handlers d=16) |
| sync | S5b | 1 | S5 with 64 extra frames below the catching frame | 339 | 51330816 | ok (fail d=1) |
| sync | S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 700 | 51330816 | ok (fail d=16) |
| sync | X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 2304 | 51330816 | first of capture |
| sync | X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 7456 | 51330816 | ok (capture) |
| UniTask | A1 | 2 | success, completed synchronously | 0 | 131840 | first of async ok n=2 |
| UniTask | A1 | 3 | success, completed synchronously | 0 | 132352 | first of async ok n=3 |
| UniTask | A1 | 5 | success, completed synchronously | 0 | 133376 | first of async ok n=5 |
| UniTask | A2 | 2 | success, innermost suspends once (Gate) | 0 | 131840 | ok (async ok n=2) |
| UniTask | A2 | 3 | success, innermost suspends once (Gate) | 0 | 132352 | ok (async ok n=3) |
| UniTask | A2 | 5 | success, innermost suspends once (Gate) | 0 | 133376 | ok (async ok n=5) |
| UniTask | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 1108 | 102530816 | first of async cancel n=2 |
| UniTask | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 1476 | 102530816 | first of async cancel n=3 |
| UniTask | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 2192 | 102530816 | first of async cancel n=5 |
| UniTask | A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 496 | 102530816 | ok (async cancel n=2) |
| UniTask | A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 592 | 102530816 | ok (async cancel n=3) |
| UniTask | A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 792 | 102530816 | ok (async cancel n=5) |
| UniTask | A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=2) |
| UniTask | A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=3) |
| UniTask | A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=5) |
| UniTask | A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 256 | 102530816 | ok (async cancel n=2) |
| UniTask | A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 248 | 102530816 | ok (async cancel n=3) |
| UniTask | A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 249 | 102530816 | ok (async cancel n=5) |
| UniTask | A6v | 2 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=2 |
| UniTask | A6v | 3 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=3 |
| UniTask | A6v | 5 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=5 |
| UniTask | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 2324 | 51330816 | ok (async fail n=2) |
| UniTask | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 3556 | 51330816 | ok (async fail n=3) |
| UniTask | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 6036 | 51330816 | ok (async fail n=5) |
| Task | A1 | 2 | success, completed synchronously | 193 | 131840 | ok (async ok n=2) |
| Task | A1 | 3 | success, completed synchronously | 288 | 132352 | ok (async ok n=3) |
| Task | A1 | 5 | success, completed synchronously | 477 | 133376 | ok (async ok n=5) |
| Task | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 3232 | 102530816 | ok (async cancel n=2) |
| Task | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 4808 | 102530816 | ok (async cancel n=3) |
| Task | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 8004 | 102530816 | ok (async cancel n=5) |
| Task | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 3244 | 51330816 | ok (async fail n=2) |
| Task | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 4968 | 51330816 | ok (async fail n=3) |
| Task | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 8448 | 51330816 | ok (async fail n=5) |
| Awaitable | A1 | 2 | success, completed synchronously | 0 | 131840 | ok (async ok n=2) |
| Awaitable | A1 | 3 | success, completed synchronously | 0 | 132352 | ok (async ok n=3) |
| Awaitable | A1 | 5 | success, completed synchronously | 0 | 133376 | ok (async ok n=5) |
| Awaitable | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 3024 | 102530816 | ok (async cancel n=2) |
| Awaitable | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 4732 | 102530816 | ok (async cancel n=3) |
| Awaitable | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 8184 | 102530816 | ok (async cancel n=5) |
