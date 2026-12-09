# Correctness run (not a timing): 6000.0.85f2-il2cpp-speed

Written by `smoke.sh`: one player process with tiny iteration counts. Every time is removed; what remains does not depend on machine load: the checksum verdict of every row, the bytes allocated per operation, and the probes. Player exit code: 0.

## Environment: Unity 6000.0.85f2 player, IL2CPP

- Runtime: Mono Unity IL2CPP (Dec  8 2026 22:38:49); scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)

### Exception.StackTrace in this player

| Shape | Exception | StackTrace length (chars) | Lines | First line | Last line |
|---|---|---:|---:|---|---|
| S5 d=1 | InvalidOperationException | 660 | 5 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x00000] in <00000000000000000000000000000000>:...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| S5 d=4 | InvalidOperationException | 1005 | 8 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x00000] in <00000000000000000000000000000000>:...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| S5 d=16 | InvalidOperationException | 2385 | 20 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x00000] in <00000000000000000000000000000000>:...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| S5 d=1, caught right away, 64 extra frames below the catching frame | InvalidOperationException | 7516 | 69 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x00000] in <00000000000000000000000000000000>:...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| S6 d=4 (catch + throw; per level) | InvalidOperationException | 1005 | 8 | `at ExceptionCost.SyncRows.S6 (System.Int32 d, System.Int32 x) [0x00000] in <00000000000000000000000000000000>:...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| S7 d=16 (shared instance) | InvalidOperationException | 2385 | 20 | `at ExceptionCost.SyncRows.S7 (System.Int32 d, System.Int32 x) [0x00000] in <00000000000000000000000000000000>:...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| S7 d=1 (same instance again) | InvalidOperationException | 660 | 5 | `at ExceptionCost.SyncRows.S7 (System.Int32 d, System.Int32 x) [0x00000] in <00000000000000000000000000000000>:...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| A3 UniTask n=3 | OperationCanceledException | 799 | 6 | `at Cysharp.Threading.Tasks.UniTask+CanceledResultSource'1[T].GetResult (System.Int16 token) [0x00000] in <0000...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| A6t UniTask n=3 | InvalidOperationException | 5559 | 38 | `at ExceptionCost.UniTaskRows.Level (System.Int32 level, System.Int32 x, ExceptionCost.Leaf leaf, System.Thread...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |
| A3 Task n=3 | OperationCanceledException | 6246 | 42 | `at System.Threading.CancellationToken.ThrowIfCancellationRequested () [0x00000] in <00000000000000000000000000...` | `at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnV...` |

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
| sync | S5 | 1 | throw new, caught once at the top | 376 | 51330816 | ok (fail d=1) |
| sync | S5 | 4 | throw new, caught once at the top | 408 | 51330816 | ok (fail d=4) |
| sync | S5 | 16 | throw new, caught once at the top | 608 | 51330816 | ok (fail d=16) |
| sync | S6 | 1 | throw new, catch + throw; per level | 376 | 563330816 | first of fail+handlers d=1 |
| sync | S6 | 4 | throw new, catch + throw; per level | 408 | 2099330816 | first of fail+handlers d=4 |
| sync | S6 | 16 | throw new, catch + throw; per level | 608 | 8243330816 | first of fail+handlers d=16 |
| sync | S7 | 1 | throw a pre-allocated instance, caught at the top | 152 | 51330816 | ok (fail d=1) |
| sync | S7 | 4 | throw a pre-allocated instance, caught at the top | 184 | 51330816 | ok (fail d=4) |
| sync | S7 | 16 | throw a pre-allocated instance, caught at the top | 384 | 51330816 | ok (fail d=16) |
| sync | S8 | 1 | throw new, try/finally per level | 376 | 563330816 | ok (fail+handlers d=1) |
| sync | S8 | 4 | throw new, try/finally per level | 408 | 2099330816 | ok (fail+handlers d=4) |
| sync | S8 | 16 | throw new, try/finally per level | 604 | 8243330816 | ok (fail+handlers d=16) |
| sync | S5b | 1 | S5 with 64 extra frames below the catching frame | 1856 | 51330816 | ok (fail d=1) |
| sync | S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 604 | 51330816 | ok (fail d=16) |
| sync | X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 900 | 51330816 | first of capture |
| sync | X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 1961 | 51330816 | ok (capture) |
| UniTask | A1 | 2 | success, completed synchronously | 0 | 131840 | first of async ok n=2 |
| UniTask | A1 | 3 | success, completed synchronously | 0 | 132352 | first of async ok n=3 |
| UniTask | A1 | 5 | success, completed synchronously | 0 | 133376 | first of async ok n=5 |
| UniTask | A2 | 2 | success, innermost suspends once (Gate) | 1 | 131840 | ok (async ok n=2) |
| UniTask | A2 | 3 | success, innermost suspends once (Gate) | 5 | 132352 | ok (async ok n=3) |
| UniTask | A2 | 5 | success, innermost suspends once (Gate) | 0 | 133376 | ok (async ok n=5) |
| UniTask | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 1312 | 102530816 | first of async cancel n=2 |
| UniTask | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 1828 | 102530816 | first of async cancel n=3 |
| UniTask | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 2964 | 102530816 | first of async cancel n=5 |
| UniTask | A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 780 | 102530816 | ok (async cancel n=2) |
| UniTask | A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 1036 | 102530816 | ok (async cancel n=3) |
| UniTask | A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 1652 | 102530816 | ok (async cancel n=5) |
| UniTask | A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=2) |
| UniTask | A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=3) |
| UniTask | A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 102530816 | ok (async cancel n=5) |
| UniTask | A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 268 | 102530816 | ok (async cancel n=2) |
| UniTask | A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 259 | 102530816 | ok (async cancel n=3) |
| UniTask | A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 258 | 102530816 | ok (async cancel n=5) |
| UniTask | A6v | 2 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=2 |
| UniTask | A6v | 3 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=3 |
| UniTask | A6v | 5 | failure as struct result, synchronous | 0 | 51330816 | first of async fail n=5 |
| UniTask | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 2576 | 51330816 | ok (async fail n=2) |
| UniTask | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 4120 | 51330816 | ok (async fail n=3) |
| UniTask | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 7864 | 51330816 | ok (async fail n=5) |
| Task | A1 | 2 | success, completed synchronously | 257 | 131840 | ok (async ok n=2) |
| Task | A1 | 3 | success, completed synchronously | 385 | 132352 | ok (async ok n=3) |
| Task | A1 | 5 | success, completed synchronously | 639 | 133376 | ok (async ok n=5) |
| Task | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 3544 | 102530816 | ok (async cancel n=2) |
| Task | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 5708 | 102530816 | ok (async cancel n=3) |
| Task | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 11012 | 102530816 | ok (async cancel n=5) |
| Task | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 3588 | 51330816 | ok (async fail n=2) |
| Task | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 5808 | 51330816 | ok (async fail n=3) |
| Task | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 11188 | 51330816 | ok (async fail n=5) |
| Awaitable | A1 | 2 | success, completed synchronously | 0 | 131840 | ok (async ok n=2) |
| Awaitable | A1 | 3 | success, completed synchronously | 0 | 132352 | ok (async ok n=3) |
| Awaitable | A1 | 5 | success, completed synchronously | 0 | 133376 | ok (async ok n=5) |
| Awaitable | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 2920 | 102530816 | ok (async cancel n=2) |
| Awaitable | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 4780 | 102530816 | ok (async cancel n=3) |
| Awaitable | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 9472 | 102530816 | ok (async cancel n=5) |
