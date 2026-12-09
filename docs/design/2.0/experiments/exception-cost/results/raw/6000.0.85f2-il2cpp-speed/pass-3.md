## Unity 6000.0.85f2 player, IL2CPP

- Runtime: Mono Unity IL2CPP (Dec  8 2026 22:38:49); scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 851400 ns, sample 2: 15600 ns, sample 3: 14200 ns, median of samples 11-40: 13800 ns (S5 shape at d = 4, caught by the calling frame; ahead-of-time compiled)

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


### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| S1 | 1 | success, plain int return | 782075 | 1.3 | 1.3 | 0 | 400 | first of ok d=1 |
| S1 | 4 | success, plain int return | 190793 | 5.7 | 4.9 | 0 | 300 | first of ok d=4 |
| S1 | 16 | success, plain int return | 47370 | 20.4 | 18.1 | 0 | 100 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 605095 | 1.6 | 1.5 | 0 | 400 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 160782 | 6.5 | 6.1 | 0 | 200 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 39195 | 25.8 | 25.4 | 0 | 400 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 790003 | 1.1 | 1.0 | 0 | 400 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 231383 | 4.2 | 4.1 | 0 | 100 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 57297 | 19.2 | 17.2 | 0 | 200 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 922909 | 1.1 | 1.1 | 0 | 100 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 211042 | 4.9 | 4.8 | 0 | 300 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 48061 | 21.5 | 20.8 | 0 | 200 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 114 | 9695.5 | 8939.7 | 375 | 42800 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 60 | 16342.7 | 13633.5 | 400 | 18700 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 31 | 36488.7 | 32434.7 | 596 | 42300 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 61 | 18305.1 | 15839.5 | 368 | 32200 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 20 | 50349.4 | 42521.9 | 400 | 56300 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 7 | 175655.4 | 162980.4 | 596 | 189200 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 112 | 10331.5 | 9176.3 | 155 | 13300 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 75 | 16502.0 | 13648.3 | 184 | 15800 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 31 | 34374.6 | 32589.1 | 384 | 35500 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 61 | 18579.9 | 16202.5 | 368 | 20900 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 25 | 46519.0 | 42765.0 | 400 | 51900 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 7 | 162135.7 | 146966.1 | 596 | 147600 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 94 | 11388.8 | 10915.8 | 1852 | 17100 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 31 | 35363.3 | 32588.7 | 596 | 33500 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 2071 | 513.0 | 260.9 | 899 | 31000 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 937 | 1158.5 | 565.9 | 1964 | 1100 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 53071 | 19.8 | 18.9 | 0 | 30700 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 37300 | 28.9 | 27.2 | 0 | 200 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 22031 | 47.1 | 45.7 | 0 | 800 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 6982 | 154.3 | 141.5 | 0 | 34800 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 5129 | 236.4 | 201.7 | 0 | 1300 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 3093 | 348.9 | 326.8 | 0 | 1100 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 31 | 32758.5 | 28156.9 | 1308 | 79200 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 28 | 38804.0 | 37001.3 | 1820 | 51300 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 16 | 62248.4 | 55679.7 | 2928 | 66600 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 23 | 45913.6 | 44721.7 | 776 | 63700 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 16 | 72431.3 | 63302.3 | 1032 | 78300 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 8 | 113518.8 | 100325.0 | 1624 | 103800 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 19362 | 57.7 | 55.0 | 64 | 1285500 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 15905 | 67.0 | 65.1 | 64 | 300 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 12125 | 90.3 | 87.5 | 64 | 400 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 4988 | 257.7 | 234.9 | 259 | 1009900 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 3867 | 356.9 | 299.4 | 259 | 1000 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 2494 | 487.6 | 432.7 | 259 | 1900 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 47558 | 21.3 | 20.9 | 0 | 900 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 31627 | 32.6 | 32.0 | 0 | 200 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 18427 | 55.9 | 55.0 | 0 | 100 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 34 | 33207.0 | 29264.0 | 2552 | 105400 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 25 | 51233.0 | 43275.5 | 4096 | 51900 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 14 | 75852.7 | 64481.3 | 7816 | 78700 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 4909 | 238.0 | 227.4 | 257 | 221900 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 3274 | 345.9 | 328.9 | 386 | 600 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1926 | 578.1 | 553.6 | 644 | 800 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 29 | 37549.1 | 34543.1 | 3520 | 108400 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 18 | 53808.3 | 48838.2 | 5664 | 51000 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 13 | 84438.5 | 74389.4 | 10972 | 81800 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 33 | 32145.8 | 30505.7 | 3572 | 2031000 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 23 | 57340.8 | 43078.3 | 5768 | 46100 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 15 | 73690.8 | 67348.3 | 11164 | 74100 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 1786 | 577.5 | 566.4 | 0 | 4378000 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 1170 | 881.0 | 861.5 | 0 | 4900 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 690 | 1522.0 | 1464.2 | 0 | 5100 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 14 | 79524.1 | 69967.9 | 2904 | 1145900 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 8 | 131764.1 | 98162.5 | 4748 | 109800 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 6 | 174441.7 | 155650.0 | 9436 | 218200 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",782075,1.29,1.27,0.0,400,131328,"first of ok d=1",1.27;1.27;1.28;1.28;1.28;1.28;1.28;1.28;1.28;1.29;1.29;1.29;1.29;1.29;1.29;1.29;1.29;1.29;1.29;1.30;1.35;1.97;2.09;2.11
sync,S1,4,"success, plain int return",190793,5.75,4.87,0.0,300,132864,"first of ok d=4",4.87;4.97;5.00;5.15;5.26;5.40;5.44;5.48;5.50;5.59;5.65;5.66;5.75;5.78;5.80;5.82;5.82;5.88;6.02;6.40;6.55;6.77;7.79;8.34
sync,S1,16,"success, plain int return",47370,20.39,18.07,0.0,100,139008,"first of ok d=16",18.07;18.68;18.68;18.70;18.76;19.10;19.17;19.32;19.34;19.71;20.25;20.30;20.39;20.97;21.65;22.31;23.12;23.21;23.99;26.11;26.28;26.37;28.88;47.18
sync,S2,1,"success, struct result checked per level",605095,1.58,1.54,0.0,400,131328,"ok (ok d=1)",1.54;1.54;1.54;1.54;1.55;1.55;1.55;1.56;1.56;1.57;1.58;1.58;1.58;1.59;1.59;1.60;1.61;1.61;1.62;1.62;1.63;1.67;1.67;1.69
sync,S2,4,"success, struct result checked per level",160782,6.54,6.13,0.0,200,132864,"ok (ok d=4)",6.13;6.16;6.17;6.17;6.22;6.28;6.33;6.35;6.40;6.45;6.46;6.46;6.54;6.63;6.68;6.74;6.78;6.98;7.10;7.98;8.49;10.04;11.63;16.30
sync,S2,16,"success, struct result checked per level",39195,25.81,25.39,0.0,400,139008,"ok (ok d=16)",25.39;25.40;25.57;25.60;25.61;25.63;25.67;25.69;25.70;25.75;25.80;25.81;25.81;25.97;26.03;26.04;26.26;26.33;28.08;28.99;29.30;30.03;30.73;39.28
sync,S3,1,"success, try/catch per level, nothing thrown",790003,1.11,1.03,0.0,400,131328,"ok (ok d=1)",1.03;1.03;1.03;1.03;1.03;1.04;1.04;1.06;1.06;1.07;1.07;1.08;1.11;1.16;1.24;1.26;1.26;1.27;1.27;1.27;1.27;1.27;1.28;1.29
sync,S3,4,"success, try/catch per level, nothing thrown",231383,4.18,4.05,0.0,100,132864,"ok (ok d=4)",4.05;4.06;4.08;4.08;4.08;4.09;4.09;4.09;4.10;4.15;4.15;4.17;4.18;4.20;4.27;4.33;4.40;4.41;4.43;4.56;4.57;4.59;4.59;4.75
sync,S3,16,"success, try/catch per level, nothing thrown",57297,19.20,17.18,0.0,200,139008,"ok (ok d=16)",17.18;17.19;17.21;17.22;17.25;17.34;17.64;17.68;17.90;17.90;18.04;18.33;19.20;20.61;21.22;21.24;21.46;21.65;21.69;21.71;21.72;21.84;21.88;23.17
sync,S4,1,"failure as struct result, checked per level",922909,1.11,1.10,0.0,100,51330816,"first of fail d=1",1.10;1.10;1.10;1.10;1.10;1.10;1.10;1.10;1.11;1.11;1.11;1.11;1.11;1.11;1.11;1.11;1.11;1.12;1.12;1.12;1.12;1.13;1.14;1.17
sync,S4,4,"failure as struct result, checked per level",211042,4.88,4.78,0.0,300,51330816,"first of fail d=4",4.78;4.81;4.83;4.83;4.85;4.85;4.86;4.86;4.86;4.87;4.87;4.87;4.88;4.89;4.89;4.90;4.91;4.92;4.92;4.92;4.93;4.98;4.98;4.99
sync,S4,16,"failure as struct result, checked per level",48061,21.50,20.82,0.0,200,51330816,"first of fail d=16",20.82;20.84;20.87;20.89;20.90;21.08;21.11;21.14;21.15;21.26;21.32;21.38;21.50;21.52;21.52;21.52;21.79;21.88;21.94;22.03;22.19;22.21;22.21;22.29
sync,S5,1,"throw new, caught once at the top",114,9695.50,8939.69,375.0,42800,51330816,"ok (fail d=1)",8939.69;8944.63;8954.17;8981.36;8992.32;9008.66;9186.40;9186.62;9216.45;9280.04;9591.45;9642.32;9695.50;9708.44;9726.86;9817.98;9932.79;9986.95;9994.63;10051.86;10647.15;10807.89;10868.31;11075.44
sync,S5,4,"throw new, caught once at the top",60,16342.71,13633.54,400.0,18700,51330816,"ok (fail d=4)",13633.54;13661.88;14418.54;15105.83;15314.58;15474.58;15696.04;15980.21;16043.33;16114.58;16222.08;16255.00;16342.71;16704.79;16757.92;16793.75;16796.88;16815.63;16824.79;16933.96;17002.92;17102.08;17129.79;17147.29
sync,S5,16,"throw new, caught once at the top",31,36488.71,32434.68,596.0,42300,51330816,"ok (fail d=16)",32434.68;32560.89;32831.05;33197.18;33608.06;33643.15;33736.69;34316.94;34389.52;34723.39;34882.66;35891.94;36488.71;36691.13;37175.81;38102.82;38118.55;38185.89;38477.42;39279.03;39340.32;40223.39;40358.47;41304.44
sync,S6,1,"throw new, catch + throw; per level",61,18305.12,15839.55,368.0,32200,563330816,"first of fail+handlers d=1",15839.55;15901.84;16859.02;16881.56;17053.28;17164.55;17542.83;17636.48;17930.94;17953.07;17991.39;18285.66;18305.12;18769.88;19137.50;19200.00;19215.57;19218.24;19218.44;19237.91;19249.39;19405.74;19597.13;20100.82
sync,S6,4,"throw new, catch + throw; per level",20,50349.38,42521.88,400.0,56300,2099330816,"first of fail+handlers d=4",42521.88;42771.25;43981.25;45610.63;47188.75;47248.75;47250.00;47383.75;47536.88;48075.00;48994.38;50161.25;50349.38;50475.00;50670.00;50711.88;50740.00;50902.50;51252.50;51536.25;51550.63;51610.63;51865.00;51866.88
sync,S6,16,"throw new, catch + throw; per level",7,175655.36,162980.36,596.0,189200,8243330816,"first of fail+handlers d=16",162980.36;163778.57;168108.93;169051.79;174025.00;174385.71;174405.36;174541.07;174923.21;175192.86;175432.14;175557.14;175655.36;175794.64;175982.14;176028.57;176283.93;176285.71;176560.71;176582.14;177310.71;177744.64;178169.64;179466.07
sync,S7,1,"throw a pre-allocated instance, caught at the top",112,10331.47,9176.34,155.4,13300,51330816,"ok (fail d=1)",9176.34;9221.21;9230.02;9284.71;9621.65;9636.94;9664.73;9711.94;9764.51;9841.74;9871.54;10293.64;10331.47;10651.79;10750.67;10755.47;10766.18;10777.23;10814.73;10838.17;10893.75;10902.79;10982.14;10992.86
sync,S7,4,"throw a pre-allocated instance, caught at the top",75,16502.00,13648.33,184.3,15800,51330816,"ok (fail d=4)",13648.33;14257.67;14569.67;15014.33;15096.50;15100.67;15174.33;15179.50;15365.67;16099.50;16373.67;16400.17;16502.00;16784.00;16830.33;16844.83;16855.00;16876.67;17014.50;17027.33;17070.17;17136.33;17566.50;20992.33
sync,S7,16,"throw a pre-allocated instance, caught at the top",31,34374.60,32589.11,384.0,35500,51330816,"ok (fail d=16)",32589.11;32823.39;32890.73;32917.74;33030.65;33620.97;33874.60;33921.37;33951.21;33964.92;34242.74;34349.19;34374.60;34756.85;35310.48;35491.94;37355.24;37894.76;38814.52;38972.98;40665.73;40806.05;40823.79;41522.98
sync,S8,1,"throw new, try/finally per level",61,18579.92,16202.46,368.0,20900,563330816,"ok (fail+handlers d=1)",16202.46;16548.36;16684.43;16885.04;17131.76;17159.02;17285.04;17359.63;17803.48;17818.03;18005.12;18401.23;18579.92;19017.01;19365.57;19432.38;19442.62;19472.13;19491.39;19511.89;19592.42;19593.03;19624.80;19647.95
sync,S8,4,"throw new, try/finally per level",25,46519.00,42765.00,400.0,51900,2099330816,"ok (fail+handlers d=4)",42765.00;42782.00;42786.00;43051.00;43079.00;43113.00;43243.50;43402.50;43530.00;43957.50;44662.00;46394.00;46519.00;46989.50;47129.00;48525.00;48596.50;49113.00;49961.50;50662.50;51210.00;51316.00;51679.50;53141.00
sync,S8,16,"throw new, try/finally per level",7,162135.71,146966.07,596.0,147600,8243330816,"ok (fail+handlers d=16)",146966.07;151260.71;153737.50;155005.36;155941.07;156982.14;158898.21;159462.50;161567.86;161766.07;161864.29;162108.93;162135.71;162796.43;163103.57;165164.29;166687.50;167737.50;170039.29;176662.50;177546.43;178173.21;189869.64;198730.36
sync,S5b,1,"S5 with 64 extra frames below the catching frame",94,11388.83,10915.82,1851.9,17100,51330816,"ok (fail d=1)",10915.82;10918.22;10993.35;11098.67;11105.45;11105.72;11142.55;11182.85;11211.57;11259.84;11274.07;11306.25;11388.83;11450.27;11563.30;11858.64;11873.54;11939.63;11979.79;12003.32;12101.86;12388.16;12412.10;13050.93
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",31,35363.31,32588.71,596.0,33500,51330816,"ok (fail d=16)",32588.71;32842.74;32932.26;33044.76;33158.06;33203.23;33633.47;34123.39;34863.71;35010.08;35116.13;35119.35;35363.31;35397.58;36733.87;37836.69;37947.98;38685.89;38984.68;39132.26;39244.35;41407.66;42543.55;55572.58
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",2071,513.01,260.86,899.0,31000,51330816,"first of capture",260.86;270.88;272.77;275.57;278.39;281.05;281.99;283.12;292.88;305.11;415.49;417.65;513.01;513.83;514.01;515.87;518.33;519.07;519.88;522.13;522.21;526.48;534.08;551.44
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",937,1158.52,565.90,1964.4,1100,51330816,"ok (capture)",565.90;568.93;574.77;576.53;578.22;583.16;584.11;585.35;588.91;646.92;865.62;893.24;1158.52;1162.66;1174.88;1185.62;1186.73;1188.85;1199.05;1208.82;1217.61;1258.43;1260.59;1291.65
UniTask,A1,2,"success, completed synchronously",53071,19.81,18.91,0.0,30700,131840,"first of async ok n=2",18.91;19.09;19.14;19.18;19.21;19.31;19.32;19.36;19.37;19.45;19.47;19.69;19.81;19.85;19.85;19.86;19.93;19.93;20.27;20.32;20.35;20.52;20.64;20.94
UniTask,A1,3,"success, completed synchronously",37300,28.93,27.24,0.0,200,132352,"first of async ok n=3",27.24;27.25;27.32;27.85;27.96;28.19;28.22;28.27;28.43;28.52;28.63;28.87;28.93;28.97;28.99;29.01;29.15;29.21;29.22;29.22;29.33;29.46;29.49;29.63
UniTask,A1,5,"success, completed synchronously",22031,47.13,45.68,0.0,800,133376,"first of async ok n=5",45.68;45.76;45.76;45.81;45.81;46.10;46.45;46.54;46.58;46.78;46.78;47.00;47.13;47.17;47.19;47.34;47.36;47.55;47.59;47.61;47.82;48.26;48.49;48.75
UniTask,A2,2,"success, innermost suspends once (Gate)",6982,154.33,141.47,0.0,34800,131840,"ok (async ok n=2)",141.47;145.43;148.03;148.35;149.11;149.53;150.40;151.65;151.78;151.92;153.73;153.96;154.33;156.10;158.76;159.29;160.36;161.09;162.30;163.65;182.41;183.91;199.98;248.15
UniTask,A2,3,"success, innermost suspends once (Gate)",5129,236.36,201.66,0.0,1300,132352,"ok (async ok n=3)",201.66;204.18;212.55;217.35;227.96;228.37;229.89;229.95;231.33;233.45;235.04;235.53;236.36;237.39;240.86;241.47;241.97;243.50;244.22;245.07;246.39;248.03;248.57;250.54
UniTask,A2,5,"success, innermost suspends once (Gate)",3093,348.94,326.83,0.0,1100,133376,"ok (async ok n=5)",326.83;327.91;328.90;329.77;330.90;331.20;331.98;332.01;333.03;334.15;337.08;341.26;348.94;358.43;365.22;380.67;384.89;386.20;386.53;389.59;391.76;392.88;395.02;396.91
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",31,32758.47,28156.85,1308.0,79200,102530816,"first of async cancel n=2",28156.85;28257.66;28547.18;28670.56;29053.63;29358.87;29427.02;30793.95;31177.42;31566.53;32351.21;32450.00;32758.47;32851.61;32900.40;32901.21;33004.84;33008.47;33106.85;33174.19;33175.81;33394.76;33799.60;34057.26
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",28,38804.02,37001.34,1820.0,51300,102530816,"first of async cancel n=3",37001.34;37149.55;37160.71;37226.79;37233.48;37432.14;37539.29;37617.41;37643.75;37941.07;38174.11;38231.25;38804.02;39453.57;39773.66;40142.86;42510.71;42816.07;43195.09;43843.75;44159.38;44455.80;44551.79;45595.09
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",16,62248.44,55679.69,2928.0,66600,102530816,"first of async cancel n=5",55679.69;56276.56;56412.50;56596.09;56974.22;57392.19;59551.56;60094.53;60161.72;60697.66;61996.88;62107.81;62248.44;62582.81;63711.72;64621.09;66301.56;66348.44;66518.75;66646.09;67213.28;67946.09;68075.78;68564.84
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",23,45913.59,44721.74,776.0,63700,102530816,"ok (async cancel n=2)",44721.74;44996.74;45012.50;45163.59;45247.83;45275.00;45289.67;45316.85;45488.04;45525.00;45695.11;45834.24;45913.59;46208.15;46959.78;47181.52;47697.83;49434.78;50038.59;50339.13;50944.02;51688.59;52366.85;52987.50
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",16,72431.25,63302.34,1032.0,78300,102530816,"ok (async cancel n=3)",63302.34;63348.44;63514.06;64532.81;67590.63;67590.63;68439.84;68803.13;69835.94;70242.19;70437.50;70655.47;72431.25;72843.75;72935.16;75021.88;75817.19;76433.59;76917.19;76962.50;77026.56;77158.59;77665.63;77917.97
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",8,113518.75,100325.00,1624.0,103800,102530816,"ok (async cancel n=5)",100325.00;101425.00;102031.25;105676.56;106589.06;106875.00;108623.44;108782.81;109984.38;110651.56;110790.63;112932.81;113518.75;115648.44;116812.50;117023.44;118800.00;120045.31;120459.38;120907.81;120996.88;121429.69;121671.88;121925.00
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",19362,57.73,55.03,64.0,1285500,102530816,"ok (async cancel n=2)",55.03;55.53;56.10;56.15;56.32;56.34;56.61;56.75;57.24;57.40;57.42;57.53;57.73;57.88;57.93;57.94;58.05;58.29;58.40;59.63;63.29;65.77;70.69;74.66
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",15905,66.98,65.06,64.0,300,102530816,"ok (async cancel n=3)",65.06;65.24;65.39;65.65;65.84;66.02;66.12;66.15;66.29;66.60;66.80;66.89;66.98;67.30;67.83;67.92;68.28;68.33;69.25;69.55;70.02;75.72;76.65;87.89
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",12125,90.33,87.52,64.0,400,102530816,"ok (async cancel n=5)",87.52;87.57;88.04;88.20;88.71;88.89;89.19;89.57;89.69;89.88;89.97;90.11;90.33;90.43;90.64;90.70;90.70;91.09;91.15;91.72;92.05;95.72;102.16;119.47
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",4988,257.71,234.91,258.8,1009900,102530816,"ok (async cancel n=2)",234.91;234.94;235.07;235.17;235.76;237.86;237.99;237.99;251.75;253.10;253.53;255.63;257.71;262.37;265.10;266.41;269.21;273.41;277.61;286.13;289.19;294.73;309.10;330.80
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",3867,356.86,299.41,258.8,1000,102530816,"ok (async cancel n=3)",299.41;322.73;324.47;329.67;331.73;338.22;338.57;344.44;344.70;344.70;348.07;353.67;356.86;357.41;361.53;365.78;366.81;367.06;370.08;377.25;378.57;383.92;392.01;431.75
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",2494,487.57,432.73,258.8,1900,102530816,"ok (async cancel n=5)",432.73;433.99;435.90;436.14;437.54;438.51;443.49;444.55;445.23;446.04;475.48;482.26;487.57;518.48;530.58;531.03;531.90;534.05;535.45;542.61;542.96;543.10;552.53;559.80
UniTask,A6v,2,"failure as struct result, synchronous",47558,21.34,20.90,0.0,900,51330816,"first of async fail n=2",20.90;20.92;20.97;20.99;21.02;21.02;21.02;21.12;21.17;21.17;21.24;21.27;21.34;21.38;21.43;21.46;21.49;21.50;21.52;21.54;21.55;21.63;21.74;22.04
UniTask,A6v,3,"failure as struct result, synchronous",31627,32.62,31.98,0.0,200,51330816,"first of async fail n=3",31.98;32.04;32.05;32.17;32.23;32.25;32.26;32.32;32.45;32.48;32.57;32.59;32.62;32.66;32.77;32.91;33.00;33.01;33.25;33.34;33.54;33.60;33.65;33.79
UniTask,A6v,5,"failure as struct result, synchronous",18427,55.90,55.00,0.0,100,51330816,"first of async fail n=5",55.00;55.06;55.12;55.13;55.14;55.29;55.52;55.69;55.76;55.77;55.83;55.85;55.90;56.04;56.19;56.22;56.33;56.39;56.70;56.74;57.04;57.82;57.90;60.28
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",34,33206.99,29263.97,2552.0,105400,51330816,"ok (async fail n=2)",29263.97;29313.60;29459.93;29733.82;30268.75;30932.72;31207.72;31593.38;32466.18;32498.90;32805.15;33068.01;33206.99;33433.46;33893.38;33925.00;34357.72;36623.16;37333.46;38019.85;38600.37;51980.88;58778.31;61722.43
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",25,51233.00,43275.50,4096.0,51900,51330816,"ok (async fail n=3)",43275.50;44728.50;44862.00;44961.50;45066.00;45395.00;45552.50;45917.50;47112.00;47865.50;48184.00;49359.00;51233.00;51425.00;54593.50;55023.00;64592.00;68829.50;71331.50;97630.50;130268.50;218080.00;262096.00;330032.50
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",14,75852.68,64481.25,7816.0,78700,51330816,"ok (async fail n=5)",64481.25;65498.21;69241.07;69441.07;69858.93;70642.86;71083.93;73527.68;74138.39;74597.32;75064.29;75372.32;75852.68;76188.39;76636.61;77605.36;77739.29;78271.43;78733.93;79699.11;79767.86;80871.43;82057.14;86243.75
Task,A1,2,"success, completed synchronously",4909,238.02,227.44,257.0,221900,131840,"ok (async ok n=2)",227.44;228.02;228.96;232.55;232.81;233.38;233.50;235.11;235.43;236.72;237.03;237.83;238.02;239.17;239.39;239.76;240.56;242.69;242.77;243.64;243.85;290.10;309.73;312.31
Task,A1,3,"success, completed synchronously",3274,345.93,328.88,386.0,600,132352,"ok (async ok n=3)",328.88;330.95;331.54;331.81;334.06;334.33;334.77;334.83;336.03;339.25;340.49;340.67;345.93;349.63;350.78;350.92;352.65;352.76;356.27;356.88;362.65;424.72;437.30;449.23
Task,A1,5,"success, completed synchronously",1926,578.06,553.62,644.3,800,133376,"ok (async ok n=5)",553.62;557.94;559.00;564.17;566.63;568.55;571.92;573.38;574.20;575.40;576.15;576.43;578.06;579.65;582.39;584.92;585.66;585.73;585.74;601.01;608.90;688.33;704.98;748.12
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",29,37549.14,34543.10,3520.0,108400,102530816,"ok (async cancel n=2)",34543.10;34623.71;34717.67;34764.66;34986.64;35513.36;35781.03;35845.26;35975.86;36108.19;36170.69;36535.78;37549.14;37809.05;37999.57;38075.86;39006.90;39010.34;39105.60;39189.66;39737.93;40597.41;42214.22;44053.45
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",18,53808.33,48838.19,5664.0,51000,102530816,"ok (async cancel n=3)",48838.19;49198.61;49646.53;49784.03;49828.47;50210.42;50445.14;51204.17;51668.06;52252.78;52442.36;53274.31;53808.33;54421.53;54782.64;54957.64;55361.11;56544.44;57011.81;57259.03;58481.94;58925.00;58930.56;60272.22
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",13,84438.46,74389.42,10972.0,81800,102530816,"ok (async cancel n=5)",74389.42;74855.77;74983.65;75129.81;75347.12;75406.73;75513.46;78397.12;78429.81;79268.27;80905.77;81470.19;84438.46;85257.69;85351.92;85906.73;88614.42;91014.42;91287.50;92104.81;93088.46;93261.54;96801.92;98134.62
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",33,32145.83,30505.68,3572.0,2031000,51330816,"ok (async fail n=2)",30505.68;30533.33;30649.62;30667.80;30754.92;31010.98;31307.58;31373.48;31494.70;31814.77;32067.80;32145.08;32145.83;32355.68;32474.62;32528.79;33084.47;33254.17;33493.94;33798.86;34252.27;34634.47;41148.11;42335.98
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",23,57340.76,43078.26,5768.0,46100,51330816,"ok (async fail n=3)",43078.26;49028.26;49097.28;49175.00;49734.24;50379.35;51038.04;51113.04;51165.22;52241.30;54920.11;55831.52;57340.76;62438.59;62777.17;63285.33;73180.98;74429.89;75868.48;81024.46;85584.78;90189.67;91166.30;113993.48
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",15,73690.83,67348.33,11164.0,74100,51330816,"ok (async fail n=5)",67348.33;69563.33;70383.33;70730.83;70854.17;70946.67;71139.17;71498.33;72872.50;72900.83;73516.67;73589.17;73690.83;74719.17;76237.50;76701.67;77820.00;78299.17;78409.17;78590.83;78752.50;78865.00;79535.00;79948.33
Awaitable,A1,2,"success, completed synchronously",1786,577.54,566.41,0.0,4378000,131840,"ok (async ok n=2)",566.41;569.11;570.64;571.02;572.68;572.97;573.82;574.17;574.43;575.15;575.94;576.53;577.54;581.11;581.61;581.73;582.19;585.08;586.53;588.24;589.21;590.33;592.32;597.31
Awaitable,A1,3,"success, completed synchronously",1170,880.99,861.52,0.0,4900,132352,"ok (async ok n=3)",861.52;862.37;863.25;863.56;865.51;869.55;870.16;872.17;874.65;878.08;879.80;880.95;880.99;884.86;886.12;888.35;889.18;890.35;890.71;892.35;904.73;911.01;915.51;915.54
Awaitable,A1,5,"success, completed synchronously",690,1522.01,1464.18,0.0,5100,133376,"ok (async ok n=5)",1464.18;1470.22;1490.54;1491.23;1494.91;1496.11;1503.84;1504.95;1508.30;1510.14;1517.43;1520.54;1522.01;1525.69;1529.98;1537.92;1545.53;1550.09;1559.82;1564.66;1565.42;1567.41;1592.14;1594.95
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",14,79524.11,69967.86,2904.0,1145900,102530816,"ok (async cancel n=2)",69967.86;70705.36;70924.11;71645.54;73660.71;73690.18;73696.43;73913.39;75158.93;77159.82;77411.61;78277.68;79524.11;80433.04;81537.50;81868.75;82525.00;93200.00;95802.68;104455.36;124481.25;190914.29;251891.07;455984.82
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",8,131764.06,98162.50,4748.0,109800,102530816,"ok (async cancel n=3)",98162.50;100793.75;102570.31;104796.88;105406.25;106225.00;109923.44;110659.38;114653.13;114689.06;126384.38;129848.44;131764.06;135382.81;137365.63;138157.81;145614.06;156034.38;164404.69;168832.81;176667.19;181462.50;492737.50;542579.69
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",6,174441.67,155650.00,9436.0,218200,102530816,"ok (async cancel n=5)",155650.00;160147.92;161047.92;161422.92;161675.00;161827.08;162904.17;164143.75;169937.50;171300.00;173868.75;174397.92;174441.67;175195.83;175195.83;180385.42;181070.83;181739.58;182581.25;182972.92;183856.25;186912.50;190289.58;261797.92
```

<!-- run.sh: pass 3 of 3; waited 0s for 1-min load < 8 (saw 6.19); uptime before: 3:09  up 239 days,  9:11, 2 users, load averages: 6.19 7.41 6.98; uptime after: 3:11  up 239 days,  9:12, 2 users, load averages: 9.52 7.93 7.20; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
