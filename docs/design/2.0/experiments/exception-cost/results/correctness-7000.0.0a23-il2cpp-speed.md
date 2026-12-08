# Correctness run (not a timing): 7000.0.0a23-il2cpp-speed

Written by `smoke.sh`: one player process with tiny iteration counts. Every time is removed; what remains does not depend on machine load: the checksum verdict of every row, the bytes allocated per operation, and the probes. Player exit code: 0.

## Environment: Unity 7000.0.0a23 player, IL2CPP

- Runtime: .NET 10.0.10-dev; scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)

### Exception.StackTrace in this player

| Shape | Exception | StackTrace length (chars) | Lines | First line | Last line |
|---|---|---:|---:|---|---|
| S5 d=1 | InvalidOperationException | 297 | 5 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S5 d=4 | InvalidOperationException | 447 | 8 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S5 d=16 | InvalidOperationException | 1047 | 20 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S5 d=1, caught right away, 64 extra frames below the catching frame | InvalidOperationException | 3469 | 69 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S6 d=4 (catch + throw; per level) | InvalidOperationException | 447 | 8 | `at ExceptionCost.SyncRows.S6(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S7 d=16 (shared instance) | InvalidOperationException | 1047 | 20 | `at ExceptionCost.SyncRows.S7(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S7 d=1 (same instance again) | InvalidOperationException | 297 | 5 | `at ExceptionCost.SyncRows.S7(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| A3 UniTask n=3 | OperationCanceledException | 389 | 6 | `at Cysharp.Threading.Tasks.UniTask.CanceledResultSource'1.GetResult(Int16 token)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| A6t UniTask n=3 | InvalidOperationException | 2186 | 32 | `at ExceptionCost.UniTaskRows.Level(Int32 level, Int32 x, Leaf leaf, CancellationToken ct)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| A3 Task n=3 | OperationCanceledException | 3119 | 42 | `at System.Threading.CancellationToken.ThrowIfCancellationRequested()` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |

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
| sync | S5 | 1 | throw new, caught once at the top | 320 | 51330816 | ok (fail d=1) |
| sync | S5 | 4 | throw new, caught once at the top | 344 | 51330816 | ok (fail d=4) |
| sync | S5 | 16 | throw new, caught once at the top | 552 | 51330816 | ok (fail d=16) |
| sync | S6 | 1 | throw new, catch + throw; per level | 320 | 563330816 | first of fail+handlers d=1 |
| sync | S6 | 4 | throw new, catch + throw; per level | 344 | 2099330816 | first of fail+handlers d=4 |
| sync | S6 | 16 | throw new, catch + throw; per level | 552 | 8243330816 | first of fail+handlers d=16 |
| sync | S7 | 1 | throw a pre-allocated instance, caught at the top | 156 | 51330816 | ok (fail d=1) |
| sync | S7 | 4 | throw a pre-allocated instance, caught at the top | 180 | 51330816 | ok (fail d=4) |
| sync | S7 | 16 | throw a pre-allocated instance, caught at the top | 388 | 51330816 | ok (fail d=16) |
| sync | S8 | 1 | throw new, try/finally per level | 320 | 563330816 | ok (fail+handlers d=1) |
| sync | S8 | 4 | throw new, try/finally per level | 344 | 2099330816 | ok (fail+handlers d=4) |
| sync | S8 | 16 | throw new, try/finally per level | 548 | 8243330816 | ok (fail+handlers d=16) |
| sync | S5b | 1 | S5 with 64 extra frames below the catching frame | 1524 | 51330816 | ok (fail d=1) |
| sync | S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 548 | 51330816 | ok (fail d=16) |
| sync | X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 940 | 51330816 | first of capture |
| sync | X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 2212 | 51330816 | ok (capture) |
| UniTask | A1 | 2 | success, completed synchronously | 0 | 131840 | first of async ok n=2 |
| UniTask | A1 | 3 | success, completed synchronously | 0 | 132352 | first of async ok n=3 |
| UniTask | A1 | 5 | success, completed synchronously | 0 | 133376 | first of async ok n=5 |
| UniTask | A2 | 2 | success, innermost suspends once (Gate) | 20 | 131840 | ok (async ok n=2) |
| UniTask | A2 | 3 | success, innermost suspends once (Gate) | 2 | 132352 | ok (async ok n=3) |
| UniTask | A2 | 5 | success, innermost suspends once (Gate) | 0 | 133376 | ok (async ok n=5) |
| UniTask | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 1060 | 102530816 | first of async cancel n=2 |
| UniTask | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 1452 | 102530816 | first of async cancel n=3 |
| UniTask | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 2300 | 102530816 | first of async cancel n=5 |
| UniTask | A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 728 | 102530816 | ok (async cancel n=2) |
| UniTask | A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 980 | 102530816 | ok (async cancel n=3) |
| UniTask | A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 1604 | 102530816 | ok (async cancel n=5) |
| UniTask | A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=2) |
| UniTask | A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=3) |
| UniTask | A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=5) |
| UniTask | A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 196 | 102530816 | ok (async cancel n=2) |
| UniTask | A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 195 | 102530816 | ok (async cancel n=3) |
| UniTask | A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 196 | 102530816 | ok (async cancel n=5) |
| UniTask | A6v | 2 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=2 |
| UniTask | A6v | 3 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=3 |
| UniTask | A6v | 5 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=5 |
| UniTask | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 2352 | 51330816 | ok (async fail n=2) |
| UniTask | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 3852 | 51330816 | ok (async fail n=3) |
| UniTask | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 7520 | 51330816 | ok (async fail n=5) |
| Task | A1 | 2 | success, completed synchronously | 193 | 131840 | ok (async ok n=2) |
| Task | A1 | 3 | success, completed synchronously | 290 | 132352 | ok (async ok n=3) |
| Task | A1 | 5 | success, completed synchronously | 484 | 133376 | ok (async ok n=5) |
| Task | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 3992 | 102530816 | ok (async cancel n=2) |
| Task | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 6800 | 102530816 | ok (async cancel n=3) |
| Task | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 14452 | 102530816 | ok (async cancel n=5) |
| Task | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 3876 | 51330816 | ok (async fail n=2) |
| Task | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 6700 | 51330816 | ok (async fail n=3) |
| Task | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 14264 | 51330816 | ok (async fail n=5) |
| Awaitable | A1 | 2 | success, completed synchronously | 0 | 131840 | ok (async ok n=2) |
| Awaitable | A1 | 3 | success, completed synchronously | 0 | 132352 | ok (async ok n=3) |
| Awaitable | A1 | 5 | success, completed synchronously | 0 | 133376 | ok (async ok n=5) |
| Awaitable | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 2840 | 102530816 | ok (async cancel n=2) |
| Awaitable | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 4792 | 102530816 | ok (async cancel n=3) |
| Awaitable | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 9972 | 102530816 | ok (async cancel n=5) |
