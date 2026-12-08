## Unity 6000.0.85f2 player, IL2CPP

- Runtime: Mono Unity IL2CPP (Dec  8 2026 22:38:49); scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 919300 ns, sample 2: 21800 ns, sample 3: 20300 ns, median of samples 11-40: 19600 ns (S5 shape at d = 4, caught by the calling frame; ahead-of-time compiled)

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
| S1 | 1 | success, plain int return | 807351 | 1.3 | 1.2 | 0 | 100 | first of ok d=1 |
| S1 | 4 | success, plain int return | 199867 | 5.0 | 4.9 | 0 | 100 | first of ok d=4 |
| S1 | 16 | success, plain int return | 60952 | 17.6 | 17.2 | 0 | 100 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 724686 | 1.5 | 1.5 | 0 | 300 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 170568 | 6.0 | 5.9 | 0 | 100 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 41295 | 24.7 | 24.2 | 0 | 100 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 1048576 | 1.0 | 1.0 | 0 | 200 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 264241 | 4.0 | 3.9 | 0 | 300 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 57452 | 17.8 | 16.8 | 0 | 200 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 994029 | 1.1 | 1.1 | 0 | 200 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 236527 | 4.8 | 4.6 | 0 | 200 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 53513 | 20.4 | 19.7 | 0 | 100 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 100 | 9648.0 | 8529.9 | 376 | 38600 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 63 | 16429.4 | 13748.2 | 396 | 20200 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 31 | 38582.7 | 32016.9 | 592 | 39300 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 61 | 16040.0 | 15294.5 | 364 | 21800 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 23 | 42351.1 | 40416.3 | 396 | 46400 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 7 | 150058.9 | 139200.0 | 592 | 175300 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 93 | 9797.8 | 8521.8 | 151 | 12600 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 61 | 14416.2 | 13123.2 | 184 | 18700 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 30 | 33902.9 | 31517.5 | 384 | 42000 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 60 | 16225.8 | 15457.9 | 364 | 25000 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 21 | 43741.1 | 40375.0 | 396 | 43000 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 7 | 145276.8 | 140496.4 | 592 | 179500 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 78 | 11243.6 | 10629.2 | 1851 | 16000 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 33 | 33170.5 | 31845.1 | 592 | 41100 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 2224 | 478.8 | 261.0 | 899 | 12400 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 1119 | 1073.1 | 523.7 | 1965 | 1000 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 53286 | 18.9 | 18.3 | 0 | 24500 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 38335 | 27.7 | 26.5 | 0 | 300 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 23504 | 44.9 | 43.2 | 0 | 0 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 7409 | 140.0 | 135.8 | 0 | 12700 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 5177 | 201.7 | 194.7 | 0 | 700 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 3169 | 323.9 | 317.6 | 0 | 1000 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 39 | 30243.6 | 26592.0 | 1304 | 83700 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 25 | 39556.5 | 36157.5 | 1820 | 48900 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 17 | 56352.9 | 53909.6 | 2928 | 62200 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 22 | 44335.2 | 43179.0 | 772 | 53400 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 15 | 71815.0 | 61140.8 | 1028 | 65200 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 9 | 101690.3 | 94025.0 | 1620 | 112700 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 20057 | 54.0 | 52.2 | 64 | 635700 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 16370 | 64.4 | 62.2 | 64 | 700 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 12262 | 86.4 | 84.5 | 64 | 400 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 4982 | 231.6 | 214.9 | 259 | 276300 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 3797 | 301.9 | 279.6 | 259 | 900 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 2596 | 423.6 | 414.6 | 259 | 800 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 50725 | 20.8 | 20.4 | 0 | 600 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 32422 | 32.1 | 31.4 | 0 | 300 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 20428 | 54.6 | 53.8 | 0 | 300 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 37 | 30000.7 | 28817.6 | 2552 | 74500 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 22 | 42913.1 | 39583.5 | 4096 | 47700 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 15 | 65612.5 | 61757.5 | 7808 | 72500 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 5162 | 219.1 | 213.4 | 257 | 38500 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 3455 | 327.2 | 320.5 | 386 | 800 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 2083 | 554.1 | 535.6 | 644 | 1000 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 25 | 40391.0 | 33793.5 | 3516 | 85200 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 23 | 49895.1 | 46903.8 | 5656 | 68200 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 12 | 82607.3 | 72927.1 | 10964 | 75400 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 29 | 35070.3 | 28909.5 | 3568 | 1158100 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 22 | 45648.3 | 40317.6 | 5764 | 46200 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 16 | 74798.4 | 65092.2 | 11160 | 83700 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 1949 | 574.9 | 553.4 | 0 | 2721000 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 1218 | 882.3 | 855.8 | 0 | 4900 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 730 | 1493.7 | 1469.5 | 0 | 5300 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 16 | 76436.7 | 67553.9 | 2904 | 1013100 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 12 | 105479.2 | 93791.7 | 4748 | 111100 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 7 | 157589.3 | 150226.8 | 9436 | 177700 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",807351,1.26,1.24,0.0,100,131328,"first of ok d=1",1.24;1.24;1.25;1.25;1.25;1.25;1.25;1.26;1.26;1.26;1.26;1.26;1.26;1.26;1.27;1.27;1.27;1.27;1.27;1.28;1.28;1.28;1.33;1.34
sync,S1,4,"success, plain int return",199867,5.05,4.92,0.0,100,132864,"first of ok d=4",4.92;4.99;4.99;5.00;5.00;5.01;5.02;5.02;5.03;5.03;5.03;5.04;5.05;5.06;5.07;5.09;5.10;5.10;5.11;5.19;5.25;5.29;5.29;5.34
sync,S1,16,"success, plain int return",60952,17.62,17.22,0.0,100,139008,"first of ok d=16",17.22;17.33;17.40;17.46;17.47;17.48;17.52;17.55;17.55;17.59;17.60;17.62;17.62;17.66;17.73;17.81;17.82;17.84;17.91;17.99;18.05;18.89;18.93;19.42
sync,S2,1,"success, struct result checked per level",724686,1.54,1.48,0.0,300,131328,"ok (ok d=1)",1.48;1.49;1.49;1.49;1.49;1.49;1.50;1.50;1.51;1.51;1.51;1.54;1.54;1.58;1.58;1.58;1.60;1.65;1.67;1.70;1.71;1.73;1.74;1.75
sync,S2,4,"success, struct result checked per level",170568,6.03,5.89,0.0,100,132864,"ok (ok d=4)",5.89;5.95;5.95;5.96;5.96;6.00;6.01;6.01;6.03;6.03;6.03;6.03;6.03;6.04;6.04;6.05;6.15;6.16;6.25;6.30;6.33;6.34;6.38;6.48
sync,S2,16,"success, struct result checked per level",41295,24.75,24.16,0.0,100,139008,"ok (ok d=16)",24.16;24.30;24.32;24.36;24.37;24.46;24.50;24.52;24.63;24.64;24.71;24.73;24.75;24.79;24.79;24.79;24.84;24.85;24.86;24.87;24.89;24.97;25.24;25.47
sync,S3,1,"success, try/catch per level, nothing thrown",1048576,1.03,0.99,0.0,200,131328,"ok (ok d=1)",0.99;0.99;1.00;1.00;1.00;1.00;1.00;1.01;1.01;1.01;1.01;1.03;1.03;1.03;1.05;1.07;1.10;1.13;1.14;1.14;1.15;1.19;1.19;1.19
sync,S3,4,"success, try/catch per level, nothing thrown",264241,4.01,3.93,0.0,300,132864,"ok (ok d=4)",3.93;3.97;3.97;3.99;4.00;4.00;4.00;4.01;4.01;4.01;4.01;4.01;4.01;4.02;4.02;4.02;4.04;4.05;4.05;4.06;4.11;4.20;4.25;4.39
sync,S3,16,"success, try/catch per level, nothing thrown",57452,17.76,16.79,0.0,200,139008,"ok (ok d=16)",16.79;17.02;17.02;17.04;17.04;17.06;17.07;17.14;17.19;17.42;17.43;17.72;17.76;17.79;17.81;18.50;18.82;19.05;19.26;19.54;19.61;19.65;20.75;21.10
sync,S4,1,"failure as struct result, checked per level",994029,1.09,1.07,0.0,200,51330816,"first of fail d=1",1.07;1.07;1.08;1.08;1.08;1.08;1.09;1.09;1.09;1.09;1.09;1.09;1.09;1.09;1.09;1.09;1.09;1.10;1.10;1.10;1.10;1.11;1.11;1.11
sync,S4,4,"failure as struct result, checked per level",236527,4.77,4.62,0.0,200,51330816,"first of fail d=4",4.62;4.66;4.67;4.67;4.72;4.73;4.73;4.74;4.75;4.75;4.76;4.76;4.77;4.77;4.78;4.78;4.78;4.79;4.79;4.79;4.82;4.85;4.99;5.16
sync,S4,16,"failure as struct result, checked per level",53513,20.39,19.68,0.0,100,51330816,"first of fail d=16",19.68;19.73;19.96;19.97;20.01;20.02;20.03;20.08;20.21;20.29;20.33;20.34;20.39;20.40;20.44;20.47;20.52;20.56;20.56;20.59;20.61;20.62;20.62;20.64
sync,S5,1,"throw new, caught once at the top",100,9648.00,8529.88,376.3,38600,51330816,"ok (fail d=1)",8529.88;8622.75;8654.50;8700.50;8716.50;8735.38;8743.13;8745.00;8751.25;8753.75;8762.25;8779.00;9648.00;10341.00;10429.13;10474.63;10501.00;10529.50;10554.00;10630.13;10654.13;10664.38;10694.88;10913.63
sync,S5,4,"throw new, caught once at the top",63,16429.37,13748.21,396.0,20200,51330816,"ok (fail d=4)",13748.21;13786.31;14748.81;15283.93;15946.43;16095.44;16117.06;16123.61;16189.48;16207.34;16424.80;16428.17;16429.37;16454.37;16457.34;16473.81;16490.67;16528.57;16533.13;16603.37;16630.95;16636.11;16700.40;16797.02
sync,S5,16,"throw new, caught once at the top",31,38582.66,32016.94,592.0,39300,51330816,"ok (fail d=16)",32016.94;32224.60;32992.74;33646.37;33835.08;34350.40;34581.05;34737.10;35351.21;35642.34;36703.23;38000.81;38582.66;38602.82;38617.34;38681.85;39537.10;39556.45;39612.10;39721.37;39764.11;39835.48;39906.45;40177.02
sync,S6,1,"throw new, catch + throw; per level",61,16039.96,15294.47,364.0,21800,563330816,"first of fail+handlers d=1",15294.47;15527.46;15573.57;15622.75;15623.98;15702.66;15704.30;15717.83;15785.04;15832.38;15850.00;15877.25;16039.96;16094.88;16304.51;16350.20;16383.61;16468.44;16848.16;16920.29;17006.76;17103.69;17469.06;19440.16
sync,S6,4,"throw new, catch + throw; per level",23,42351.09,40416.30,396.0,46400,2099330816,"first of fail+handlers d=4",40416.30;40507.61;40630.98;40690.76;40691.85;40707.61;40757.61;40794.57;40808.15;40967.39;41033.70;41090.76;42351.09;42753.80;42801.63;43154.89;44083.70;44695.11;44954.89;45202.17;45239.67;46081.52;46580.98;49802.72
sync,S6,16,"throw new, catch + throw; per level",7,150058.93,139200.00,592.0,175300,8243330816,"first of fail+handlers d=16",139200.00;139917.86;141089.29;141175.00;141344.64;141460.71;141675.00;141730.36;141776.79;142280.36;142394.64;144475.00;150058.93;150080.36;155157.14;156794.64;158808.93;158900.00;159089.29;160848.21;162628.57;166812.50;167008.93;171376.79
sync,S7,1,"throw a pre-allocated instance, caught at the top",93,9797.85,8521.77,151.4,12600,51330816,"ok (fail d=1)",8521.77;8558.47;8584.95;8640.99;8649.06;8658.60;8664.11;8674.87;8691.26;8692.34;8697.72;8706.05;9797.85;9851.08;10228.63;10272.18;10350.67;10378.90;10608.33;10940.32;10942.20;11043.95;11064.92;11103.90
sync,S7,4,"throw a pre-allocated instance, caught at the top",61,14416.19,13123.16,184.0,18700,51330816,"ok (fail d=4)",13123.16;13262.50;13266.19;13283.40;13316.19;13345.08;13361.89;13379.10;13379.10;13435.25;13445.08;13467.21;14416.19;14767.83;14786.27;15176.23;15458.20;15520.08;15960.86;16221.52;16257.79;16386.68;16657.38;16743.24
sync,S7,16,"throw a pre-allocated instance, caught at the top",30,33902.92,31517.50,384.0,42000,51330816,"ok (fail d=16)",31517.50;31672.50;31672.92;31727.92;31738.75;31765.42;31902.92;32008.75;32012.50;32029.17;32274.17;32346.67;33902.92;35254.58;35485.83;36270.83;36765.83;36944.58;37580.83;37677.08;38775.00;38980.83;40307.08;41288.75
sync,S8,1,"throw new, try/finally per level",60,16225.83,15457.92,364.0,25000,563330816,"ok (fail+handlers d=1)",15457.92;15461.88;15465.83;15476.25;15551.88;15553.54;15626.25;15641.04;15648.13;15648.96;15689.17;15697.29;16225.83;16277.92;16304.79;16456.46;17709.58;17820.83;18110.42;18517.29;18520.42;19082.71;19313.13;19510.42
sync,S8,4,"throw new, try/finally per level",21,43741.07,40375.00,396.0,43000,2099330816,"ok (fail+handlers d=4)",40375.00;40497.02;40558.93;40689.29;40690.48;40723.81;40735.12;40779.17;40894.64;40989.88;41072.62;41214.29;43741.07;44598.21;44731.55;46011.31;48281.55;48451.79;49043.45;49077.38;49187.50;49597.02;49808.93;51076.19
sync,S8,16,"throw new, try/finally per level",7,145276.79,140496.43,592.0,179500,8243330816,"ok (fail+handlers d=16)",140496.43;140626.79;140794.64;141510.71;141587.50;141778.57;141976.79;142028.57;142092.86;143492.86;144087.50;144530.36;145276.79;145873.21;150348.21;151078.57;152662.50;158850.00;163678.57;170650.00;171587.50;172512.50;172601.79;173491.07
sync,S5b,1,"S5 with 64 extra frames below the catching frame",78,11243.59,10629.17,1851.1,16000,51330816,"ok (fail d=1)",10629.17;10648.56;10649.20;10666.35;10707.85;10798.56;10870.19;10906.41;10944.71;11044.55;11108.01;11222.28;11243.59;11334.46;11360.74;11509.46;11989.74;12414.26;12503.53;12591.03;12596.31;12605.61;12652.72;12740.87
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",33,33170.45,31845.08,592.0,41100,51330816,"ok (fail d=16)",31845.08;32035.98;32096.97;32140.91;32149.24;32542.42;32585.61;32715.15;32921.59;33003.03;33028.03;33049.62;33170.45;33831.44;35034.85;36528.41;36584.47;36866.67;36940.15;37912.12;38258.71;38432.95;38822.73;40627.65
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",2224,478.75,260.96,899.0,12400,51330816,"first of capture",260.96;261.97;262.67;263.43;265.27;265.91;268.54;270.54;275.31;276.76;361.68;364.69;478.75;481.53;482.54;484.82;485.24;486.45;488.31;490.05;490.71;493.03;499.26;512.31
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",1119,1073.10,523.68,1964.5,1000,51330816,"ok (capture)",523.68;525.92;535.36;539.02;550.49;554.61;559.71;560.98;562.54;586.45;743.96;772.04;1073.10;1073.20;1075.35;1085.82;1088.55;1093.78;1094.36;1098.67;1101.23;1105.59;1116.82;1141.87
UniTask,A1,2,"success, completed synchronously",53286,18.85,18.28,0.0,24500,131840,"first of async ok n=2",18.28;18.32;18.37;18.54;18.59;18.63;18.65;18.76;18.79;18.82;18.83;18.83;18.85;18.90;18.94;18.95;18.97;18.98;18.98;19.02;19.14;19.24;19.42;19.46
UniTask,A1,3,"success, completed synchronously",38335,27.73,26.53,0.0,300,132352,"first of async ok n=3",26.53;26.54;26.98;26.98;26.99;27.15;27.37;27.56;27.56;27.65;27.71;27.71;27.73;27.89;27.90;27.95;28.37;28.56;28.66;28.68;28.72;28.89;28.97;29.38
UniTask,A1,5,"success, completed synchronously",23504,44.90,43.22,0.0,0,133376,"first of async ok n=5",43.22;43.89;44.11;44.23;44.25;44.25;44.27;44.31;44.39;44.44;44.45;44.56;44.90;45.00;46.13;46.14;46.21;46.26;46.37;46.44;46.58;47.29;47.51;48.40
UniTask,A2,2,"success, innermost suspends once (Gate)",7409,140.03,135.76,0.0,12700,131840,"ok (async ok n=2)",135.76;135.77;136.10;136.21;136.38;136.64;137.30;138.14;138.38;138.58;139.05;139.89;140.03;140.57;140.61;140.91;142.11;142.72;143.03;143.07;143.29;143.74;145.93;192.31
UniTask,A2,3,"success, innermost suspends once (Gate)",5177,201.75,194.68,0.0,700,132352,"ok (async ok n=3)",194.68;195.80;196.53;196.87;197.15;197.34;198.28;198.37;199.61;199.64;200.19;200.32;201.75;201.80;202.11;202.38;204.00;204.19;208.55;210.68;212.22;213.98;215.51;217.18
UniTask,A2,5,"success, innermost suspends once (Gate)",3169,323.91,317.64,0.0,1000,133376,"ok (async ok n=5)",317.64;318.09;318.31;318.42;318.69;319.05;319.75;321.54;322.33;322.62;323.05;323.83;323.91;324.96;325.24;325.27;325.72;325.90;328.45;330.18;330.46;331.20;334.14;338.60
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",39,30243.59,26591.99,1304.0,83700,102530816,"first of async cancel n=2",26591.99;26759.94;27242.63;27354.81;27643.27;27822.12;28410.26;29039.42;29306.41;29379.81;29556.73;30177.88;30243.59;30370.83;30408.01;30516.99;31080.13;31859.29;32269.55;32324.04;32353.53;32401.60;32559.29;33422.44
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",25,39556.50,36157.50,1820.0,48900,102530816,"first of async cancel n=3",36157.50;36174.50;36361.00;36491.00;36655.50;36900.50;36943.00;37028.00;37196.50;37703.00;38516.00;38708.00;39556.50;39834.50;39896.50;40171.50;40332.00;40348.00;41541.00;42114.50;42313.00;42470.00;42723.00;43311.50
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",17,56352.94,53909.56,2928.0,62200,102530816,"first of async cancel n=5",53909.56;54376.47;54439.71;54448.53;54552.94;54593.38;54800.00;54833.82;54988.97;55222.06;55510.29;55858.09;56352.94;56876.47;57514.71;59800.74;60032.35;60102.94;60825.00;60963.97;63393.38;63574.26;64238.24;64830.88
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",22,44335.23,43178.98,772.0,53400,102530816,"ok (async cancel n=2)",43178.98;43287.50;43356.25;43368.75;43627.84;43644.32;43682.95;43713.64;43723.30;43779.55;43864.20;44107.39;44335.23;44417.05;44763.64;45211.93;45777.27;46051.14;46702.84;46939.77;47043.75;48040.34;50189.20;53576.70
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",15,71815.00,61140.83,1028.0,65200,102530816,"ok (async cancel n=3)",61140.83;61960.83;64669.17;65529.17;65675.00;66164.17;66716.67;66833.33;67717.50;68910.83;70834.17;71713.33;71815.00;72002.50;72046.67;72670.00;73670.83;74330.83;74560.83;74622.50;74756.67;74863.33;75077.50;75760.00
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",9,101690.28,94025.00,1620.0,112700,102530816,"ok (async cancel n=5)",94025.00;96726.39;96826.39;96995.83;97476.39;97572.22;97847.22;99308.33;99673.61;100426.39;101000.00;101179.17;101690.28;109215.28;109222.22;110497.22;116443.06;116625.00;116808.33;116923.61;117393.06;117502.78;117863.89;117881.94
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",20057,54.04,52.16,64.0,635700,102530816,"ok (async cancel n=2)",52.16;52.92;53.22;53.30;53.33;53.40;53.54;53.71;53.72;53.83;53.85;54.01;54.04;54.04;54.06;54.45;54.63;54.86;54.88;55.02;59.15;60.57;60.79;66.41
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",16370,64.38,62.21,64.0,700,102530816,"ok (async cancel n=3)",62.21;62.25;62.27;62.56;63.56;63.69;63.85;63.88;63.95;64.03;64.08;64.19;64.38;64.54;64.69;64.69;64.74;64.75;64.84;65.41;66.93;72.72;75.38;79.29
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",12262,86.42,84.54,64.0,400,102530816,"ok (async cancel n=5)",84.54;84.71;84.76;85.01;85.03;85.07;85.18;85.63;85.96;86.01;86.28;86.41;86.42;86.82;86.92;87.07;87.12;87.58;87.65;87.71;90.07;91.39;97.41;105.35
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",4982,231.60,214.86,258.5,276300,102530816,"ok (async cancel n=2)",214.86;225.69;225.82;226.23;226.73;227.47;228.02;228.06;228.84;229.85;230.23;231.47;231.60;232.55;233.07;233.15;233.26;242.29;244.16;244.69;246.67;248.39;262.92;272.49
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",3797,301.85,279.61,258.5,900,102530816,"ok (async cancel n=3)",279.61;279.86;281.07;281.31;283.20;283.52;287.45;287.91;293.09;297.29;299.84;300.44;301.85;303.04;303.05;303.66;304.23;304.96;307.88;308.28;310.87;311.22;312.78;350.17
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",2596,423.56,414.63,258.5,800,102530816,"ok (async cancel n=5)",414.63;417.11;418.43;419.09;419.36;419.55;419.61;420.44;420.52;420.73;420.97;422.92;423.56;426.06;428.92;429.72;434.71;435.87;436.80;438.26;442.78;447.11;454.36;476.26
UniTask,A6v,2,"failure as struct result, synchronous",50725,20.78,20.44,0.0,600,51330816,"first of async fail n=2",20.44;20.56;20.59;20.62;20.67;20.68;20.71;20.72;20.73;20.75;20.76;20.76;20.78;20.79;20.85;21.03;21.06;21.06;21.10;21.12;21.17;21.24;21.28;21.70
UniTask,A6v,3,"failure as struct result, synchronous",32422,32.15,31.41,0.0,300,51330816,"first of async fail n=3",31.41;31.56;31.62;31.71;31.72;31.73;31.75;31.75;31.82;31.86;31.98;32.01;32.15;32.23;32.34;32.68;32.69;32.76;32.81;32.95;32.95;33.14;33.38;34.60
UniTask,A6v,5,"failure as struct result, synchronous",20428,54.56,53.84,0.0,300,51330816,"first of async fail n=5",53.84;54.13;54.23;54.31;54.35;54.36;54.37;54.39;54.47;54.53;54.55;54.55;54.56;54.57;54.65;54.65;54.67;54.73;54.75;54.78;54.82;55.33;55.47;55.58
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",37,30000.68,28817.57,2552.0,74500,51330816,"ok (async fail n=2)",28817.57;28821.62;28829.73;28892.23;28954.39;29032.43;29208.11;29370.27;29382.43;29672.97;29818.92;29917.57;30000.68;30304.39;31310.14;31462.50;31596.96;31627.03;32190.54;33670.27;34569.93;34704.39;35727.03;36707.43
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",22,42913.07,39583.52,4096.0,47700,51330816,"ok (async fail n=3)",39583.52;39647.16;39694.32;39726.70;39930.11;39964.20;40025.00;40166.48;40475.57;40905.68;41300.57;41822.73;42913.07;43196.59;43964.77;44332.39;44333.52;44630.68;45009.09;45548.30;46926.14;46984.66;47402.84;47487.50
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",15,65612.50,61757.50,7808.0,72500,51330816,"ok (async fail n=5)",61757.50;61922.50;61992.50;62040.00;62179.17;62200.83;62470.83;62775.00;62857.50;64005.83;64138.33;64814.17;65612.50;66418.33;67238.33;67821.67;67984.17;69698.33;70993.33;71300.00;73087.50;75572.50;79634.17;87189.17
Task,A1,2,"success, completed synchronously",5162,219.09,213.41,257.0,38500,131840,"ok (async ok n=2)",213.41;213.60;213.74;214.26;214.98;216.33;216.34;217.26;217.55;218.48;218.84;219.07;219.09;219.26;219.69;219.70;220.79;221.36;221.87;222.63;227.59;228.26;259.66;269.60
Task,A1,3,"success, completed synchronously",3455,327.16,320.48,386.0,800,132352,"ok (async ok n=3)",320.48;320.70;321.57;321.70;322.73;325.68;326.40;326.45;326.49;326.61;326.82;326.96;327.16;328.18;328.58;328.75;330.71;332.08;332.18;332.87;333.57;334.26;398.84;409.22
Task,A1,5,"success, completed synchronously",2083,554.07,535.64,644.3,1000,133376,"ok (async ok n=5)",535.64;539.26;542.21;543.44;544.65;545.25;545.41;547.92;548.67;549.17;552.36;553.20;554.07;555.03;555.22;556.34;557.36;558.26;558.68;565.45;566.29;573.78;654.55;672.13
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",25,40391.00,33793.50,3516.0,85200,102530816,"ok (async cancel n=2)",33793.50;33960.00;33968.50;34094.50;34131.50;34137.50;34365.00;34542.00;34694.00;35343.00;36274.50;37724.50;40391.00;40512.50;40591.50;40659.50;40663.00;40789.50;41203.00;41224.00;41369.00;41411.00;41989.00;42054.00
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",23,49895.11,46903.80,5656.0,68200,102530816,"ok (async cancel n=3)",46903.80;47003.80;47202.72;47308.15;47372.28;47495.65;47738.59;48888.04;48917.93;49024.46;49567.39;49777.72;49895.11;50555.43;50945.11;51021.74;51051.63;51957.61;52313.59;52913.04;53334.78;55625.54;56767.93;57060.33
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",12,82607.29,72927.08,10964.0,75400,102530816,"ok (async cancel n=5)",72927.08;73123.96;73384.38;73603.13;73737.50;74314.58;75507.29;77112.50;77962.50;80375.00;82186.46;82341.67;82607.29;82860.42;83664.58;86390.63;86903.13;87075.00;87218.75;89033.33;89508.33;91541.67;91845.83;92458.33
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",29,35070.26,28909.48,3568.0,1158100,51330816,"ok (async fail n=2)",28909.48;29606.03;29626.29;29719.83;29936.64;29988.79;30146.55;34343.10;34398.28;34493.97;34861.64;34919.40;35070.26;35073.28;35196.98;35277.16;35353.45;35453.45;35520.26;35521.98;35707.76;36098.28;36296.55;40594.83
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",22,45648.30,40317.61,5764.0,46200,51330816,"ok (async fail n=3)",40317.61;41226.14;41236.36;41240.91;41463.07;41833.52;42842.05;44614.20;44855.68;45015.91;45538.07;45558.52;45648.30;46238.07;46404.55;46862.50;47272.73;48013.64;48192.05;48667.61;48678.41;48735.23;49752.27;49844.89
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",16,74798.44,65092.19,11160.0,83700,51330816,"ok (async fail n=5)",65092.19;65795.31;66557.03;68186.72;70347.66;70684.38;71123.44;71342.97;72110.94;72116.41;73246.88;74687.50;74798.44;75529.69;75539.06;76407.81;76645.31;76749.22;77136.72;77176.56;77535.94;77707.81;79495.31;80210.16
Awaitable,A1,2,"success, completed synchronously",1949,574.91,553.39,0.0,2721000,131840,"ok (async ok n=2)",553.39;553.83;555.25;561.47;561.69;562.75;565.18;565.45;567.21;570.42;571.08;574.14;574.91;577.51;580.99;581.47;581.85;583.36;583.79;587.65;587.78;589.38;594.86;610.29
Awaitable,A1,3,"success, completed synchronously",1218,882.31,855.82,0.0,4900,132352,"ok (async ok n=3)",855.82;859.11;861.28;863.95;867.43;868.04;869.96;874.29;877.39;878.52;878.75;881.64;882.31;882.38;883.34;883.45;883.48;883.68;885.26;887.43;887.48;887.88;890.19;906.37
Awaitable,A1,5,"success, completed synchronously",730,1493.70,1469.49,0.0,5300,133376,"ok (async ok n=5)",1469.49;1474.88;1475.50;1478.13;1482.07;1485.99;1486.11;1487.55;1488.58;1489.25;1492.23;1493.36;1493.70;1497.60;1505.91;1507.16;1508.22;1513.53;1514.14;1515.36;1516.63;1525.21;1526.95;1533.41
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",16,76436.72,67553.91,2904.0,1013100,102530816,"ok (async cancel n=2)",67553.91;68138.28;68176.56;69365.63;70163.28;70514.06;70696.88;71518.75;73235.16;73757.03;74282.81;74805.47;76436.72;76852.34;77111.72;77320.31;77441.41;77733.59;78664.06;79517.97;79864.06;79866.41;80664.06;83515.63
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",12,105479.17,93791.67,4748.0,111100,102530816,"ok (async cancel n=3)",93791.67;94043.75;94761.46;94991.67;95078.13;95145.83;95640.63;98734.38;101410.42;103090.63;103378.13;104296.88;105479.17;106456.25;106890.63;107095.83;108038.54;109240.63;113058.33;113161.46;113200.00;114904.17;115211.46;116390.63
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",7,157589.29,150226.79,9436.0,177700,102530816,"ok (async cancel n=5)",150226.79;151180.36;151341.07;151932.14;152166.07;152357.14;152833.93;152869.64;152973.21;153316.07;156751.79;157380.36;157589.29;157707.14;159098.21;159273.21;160142.86;161539.29;162214.29;162675.00;167019.64;169548.21;171491.07;190164.29
```

<!-- run.sh: pass 1 of 3; waited 0s for 1-min load < 8 (saw 4.65); uptime before: 2:57  up 239 days,  8:58, 2 users, load averages: 4.65 4.67 5.47; uptime after: 2:58  up 239 days, 9 hrs, 2 users, load averages: 4.83 4.66 5.39; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
