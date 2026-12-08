## Unity 6000.0.85f2 player, Mono

- Runtime: Mono 6.13.0 (explicit/31fc4219); scripting backend Mono; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend Mono2x; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 128900 ns, sample 2: 4300 ns, sample 3: 3100 ns, median of samples 11-40: 2700 ns (S5 shape at d = 4, caught by the calling frame; S5 and its caller were compiled with RuntimeHelpers.PrepareMethod before sample 1)

### Exception.StackTrace in this player

| Shape | Exception | StackTrace length (chars) | Lines | First line | Last line |
|---|---|---:|---:|---|---|
| S5 d=1 | InvalidOperationException | 387 | 3 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x00004] in <322f0954f4874bedb139ed02309409ae>:...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S5 d=4 | InvalidOperationException | 732 | 6 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x00004] in <322f0954f4874bedb139ed02309409ae>:...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S5 d=16 | InvalidOperationException | 2112 | 18 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x00004] in <322f0954f4874bedb139ed02309409ae>:...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S5 d=1, caught right away, 64 extra frames below the catching frame | InvalidOperationException | 222 | 2 | `at ExceptionCost.SyncRows.S5 (System.Int32 d, System.Int32 x) [0x00004] in <322f0954f4874bedb139ed02309409ae>:...` | `at ExceptionCost.Probes.DeepCatch (System.Int32 extra) [0x00003] in <322f0954f4874bedb139ed02309409ae>:0` |
| S6 d=4 (catch + throw; per level) | InvalidOperationException | 732 | 6 | `at ExceptionCost.SyncRows.S6 (System.Int32 d, System.Int32 x) [0x0002e] in <322f0954f4874bedb139ed02309409ae>:...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S7 d=16 (shared instance) | InvalidOperationException | 2112 | 18 | `at ExceptionCost.SyncRows.S7 (System.Int32 d, System.Int32 x) [0x00004] in <322f0954f4874bedb139ed02309409ae>:...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| S7 d=1 (same instance again) | InvalidOperationException | 387 | 3 | `at ExceptionCost.SyncRows.S7 (System.Int32 d, System.Int32 x) [0x00004] in <322f0954f4874bedb139ed02309409ae>:...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| A3 UniTask n=3 | OperationCanceledException | 417 | 3 | `at Cysharp.Threading.Tasks.UniTask+CanceledResultSource'1[T].GetResult (System.Int16 token) [0x0000b] in <89fd...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| A6t UniTask n=3 | InvalidOperationException | 1277 | 8 | `at ExceptionCost.UniTaskRows.Level (System.Int32 level, System.Int32 x, ExceptionCost.Leaf leaf, System.Thread...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |
| A3 Task n=3 | OperationCanceledException | 1079 | 7 | `at System.Threading.CancellationToken.ThrowOperationCanceledException () [0x00010] in <9fbe473844f74f86a0ddf0a...` | `at ExceptionCost.Probes.Trace (System.Text.StringBuilder sb, System.String shape, System.Func'1[TResult] body)...` |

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
