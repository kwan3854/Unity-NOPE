## Unity 7000.0.0a23 player, CoreCLR

- Runtime: .NET 10.0.10-dev; scripting backend CoreCLR; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend CoreCLR; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: GC.GetAllocatedBytesForCurrentThread
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 1017000 ns, sample 2: 13459 ns, sample 3: 5292 ns, median of samples 11-40: 4041 ns (S5 shape at d = 4, caught by the calling frame; S5 and its caller were compiled with RuntimeHelpers.PrepareMethod before sample 1)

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

(partial: measuring)
