## Unity 7000.0.0a23 player, CoreCLR

- Runtime: .NET 10.0.10-dev; scripting backend CoreCLR; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend CoreCLR; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: GC.GetAllocatedBytesForCurrentThread
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 651333 ns, sample 2: 7042 ns, sample 3: 4333 ns, median of samples 11-40: 3083 ns (S5 shape at d = 4, caught by the calling frame; S5 and its caller were compiled with RuntimeHelpers.PrepareMethod before sample 1)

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


### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| S1 | 1 | success, plain int return | 1048576 | 0.8 | 0.8 | 0 | 42000 | first of ok d=1 |
| S1 | 4 | success, plain int return | 361676 | 3.2 | 3.0 | 0 | 83 | first of ok d=4 |
| S1 | 16 | success, plain int return | 76779 | 13.5 | 12.9 | 0 | 125 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 1045892 | 1.0 | 1.0 | 0 | 226333 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 137385 | 7.7 | 7.3 | 0 | 209 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 24002 | 45.7 | 43.5 | 0 | 292 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 1041715 | 1.0 | 1.0 | 0 | 176625 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 289550 | 3.9 | 3.7 | 0 | 83 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 43972 | 25.4 | 23.2 | 0 | 250 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 512452 | 2.0 | 1.9 | 0 | 150250 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 145713 | 7.6 | 7.3 | 0 | 167 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 34891 | 31.3 | 27.7 | 0 | 250 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 393 | 2582.5 | 2389.9 | 296 | 178834 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 319 | 3226.8 | 2976.2 | 760 | 7208 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 207 | 5144.2 | 4945.2 | 2376 | 8375 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 218 | 4918.6 | 4740.3 | 296 | 196541 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 82 | 12578.6 | 12239.8 | 760 | 15875 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 23 | 44459.9 | 42526.0 | 2376 | 56084 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 427 | 2379.2 | 2250.2 | 176 | 165208 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 341 | 2938.0 | 2776.7 | 640 | 5417 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 219 | 4782.3 | 4557.1 | 2256 | 8666 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 428 | 2514.8 | 2437.2 | 296 | 215500 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 294 | 3206.9 | 3062.4 | 760 | 5292 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 176 | 5879.5 | 5559.0 | 2376 | 9083 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 401 | 2628.7 | 2397.1 | 296 | 135041 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 199 | 5102.9 | 4834.5 | 2376 | 24125 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 30273 | 43.2 | 42.6 | 352 | 80875 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 12440 | 86.3 | 83.6 | 1120 | 83 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 110793 | 9.0 | 8.8 | 0 | 353041 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 72224 | 13.8 | 13.5 | 0 | 125 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 42052 | 24.1 | 23.8 | 0 | 166 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 17555 | 55.7 | 52.7 | 0 | 250833 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 12614 | 83.0 | 78.9 | 0 | 417 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 7280 | 141.6 | 137.9 | 0 | 2000 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 125 | 7909.9 | 7294.8 | 960 | 167584 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 99 | 10465.1 | 9783.1 | 1288 | 12709 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 69 | 15553.9 | 14681.4 | 1944 | 19375 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 130 | 8173.6 | 7612.7 | 656 | 116875 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 97 | 10831.1 | 10134.2 | 832 | 18000 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 65 | 16228.5 | 15178.5 | 1184 | 18208 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 45131 | 26.2 | 25.5 | 48 | 2036958 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 33524 | 34.0 | 32.3 | 48 | 333 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 23449 | 50.5 | 48.1 | 48 | 83 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 9100 | 120.8 | 118.1 | 152 | 708875 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 7256 | 154.5 | 152.7 | 152 | 1833 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 4663 | 233.1 | 216.1 | 152 | 1917 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 65927 | 16.5 | 15.9 | 0 | 105000 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 41991 | 25.3 | 24.3 | 0 | 84 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 25016 | 44.0 | 40.9 | 0 | 166 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 125 | 8206.7 | 7426.8 | 1176 | 145709 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 99 | 10703.9 | 10320.5 | 2112 | 15917 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 63 | 16161.0 | 15597.0 | 3392 | 17541 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 67506 | 19.0 | 18.5 | 143 | 503875 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 48948 | 28.4 | 27.8 | 215 | 250 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 26689 | 48.0 | 47.1 | 358 | 208 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 126 | 8532.5 | 7866.2 | 1680 | 178041 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 94 | 11394.2 | 10709.0 | 2784 | 15583 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 62 | 17498.7 | 16092.7 | 5464 | 21958 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 121 | 8622.8 | 7865.1 | 1640 | 614291 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 92 | 11482.9 | 10464.4 | 2808 | 23750 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 62 | 17204.3 | 15993.4 | 4552 | 33250 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 1992 | 518.5 | 496.5 | 0 | 2658959 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 1281 | 794.3 | 776.2 | 0 | 4875 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 740 | 1345.7 | 1323.4 | 0 | 4583 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 114 | 9163.2 | 8668.1 | 1280 | 267083 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 86 | 12825.8 | 12052.3 | 2184 | 16291 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 55 | 19876.5 | 18063.9 | 4464 | 25250 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",1048576,0.78,0.75,0.0,42000,131328,"first of ok d=1",0.75;0.76;0.76;0.76;0.76;0.76;0.76;0.77;0.77;0.77;0.77;0.78;0.78;0.78;0.78;0.78;0.78;0.79;0.79;0.79;0.80;0.80;0.80;0.80
sync,S1,4,"success, plain int return",361676,3.17,2.99,0.0,83,132864,"first of ok d=4",2.99;3.01;3.02;3.04;3.04;3.07;3.10;3.13;3.13;3.13;3.15;3.15;3.17;3.23;3.25;3.27;3.29;3.31;3.31;3.37;3.44;3.48;3.53;3.55
sync,S1,16,"success, plain int return",76779,13.50,12.90,0.0,125,139008,"first of ok d=16",12.90;12.92;12.99;13.08;13.13;13.20;13.22;13.23;13.28;13.31;13.40;13.49;13.50;13.54;13.58;13.62;13.76;13.90;14.19;14.36;14.57;15.05;15.44;16.21
sync,S2,1,"success, struct result checked per level",1045892,1.03,1.00,0.0,226333,131328,"ok (ok d=1)",1.00;1.01;1.01;1.01;1.01;1.02;1.02;1.02;1.02;1.02;1.03;1.03;1.03;1.04;1.04;1.06;1.08;1.11;1.13;1.18;1.19;1.30;1.50;1.61
sync,S2,4,"success, struct result checked per level",137385,7.66,7.29,0.0,209,132864,"ok (ok d=4)",7.29;7.34;7.39;7.50;7.50;7.55;7.55;7.55;7.58;7.62;7.65;7.65;7.66;7.66;7.68;7.68;7.72;7.75;7.78;7.87;7.96;8.14;8.52;11.02
sync,S2,16,"success, struct result checked per level",24002,45.67,43.54,0.0,292,139008,"ok (ok d=16)",43.54;44.03;44.23;44.27;44.32;44.58;44.61;44.77;45.04;45.36;45.51;45.65;45.67;45.74;45.86;45.93;45.99;46.24;46.42;46.50;47.09;47.13;47.19;49.93
sync,S3,1,"success, try/catch per level, nothing thrown",1041715,1.04,1.00,0.0,176625,131328,"ok (ok d=1)",1.00;1.00;1.00;1.01;1.01;1.01;1.01;1.02;1.02;1.03;1.03;1.03;1.04;1.04;1.04;1.04;1.05;1.05;1.05;1.05;1.07;1.11;1.11;1.21
sync,S3,4,"success, try/catch per level, nothing thrown",289550,3.93,3.72,0.0,83,132864,"ok (ok d=4)",3.72;3.73;3.74;3.76;3.77;3.77;3.79;3.82;3.86;3.88;3.89;3.90;3.93;3.93;3.95;4.05;4.33;4.39;4.48;4.67;4.79;4.90;5.39;6.21
sync,S3,16,"success, try/catch per level, nothing thrown",43972,25.35,23.19,0.0,250,139008,"ok (ok d=16)",23.19;23.26;23.28;23.90;24.02;24.03;24.10;24.24;24.25;24.82;24.88;25.15;25.35;25.46;25.60;25.64;25.69;25.80;25.87;26.09;26.13;26.46;27.76;27.93
sync,S4,1,"failure as struct result, checked per level",512452,1.97,1.92,0.0,150250,51330816,"first of fail d=1",1.92;1.95;1.95;1.95;1.95;1.96;1.96;1.96;1.96;1.96;1.96;1.96;1.97;1.97;1.97;1.97;1.97;1.97;1.98;1.98;1.98;2.03;2.05;2.12
sync,S4,4,"failure as struct result, checked per level",145713,7.63,7.32,0.0,167,51330816,"first of fail d=4",7.32;7.38;7.40;7.50;7.52;7.53;7.56;7.56;7.58;7.61;7.61;7.62;7.63;7.63;7.66;7.71;7.73;7.76;7.79;8.07;8.19;8.85;9.37;9.78
sync,S4,16,"failure as struct result, checked per level",34891,31.27,27.71,0.0,250,51330816,"first of fail d=16",27.71;28.21;28.28;28.49;28.52;28.57;28.76;28.78;29.30;29.39;29.40;29.61;31.27;33.76;33.94;33.96;35.52;36.51;36.62;37.10;38.94;47.38;48.80;48.96
sync,S5,1,"throw new, caught once at the top",393,2582.46,2389.91,296.0,178834,51330816,"ok (fail d=1)",2389.91;2500.60;2506.06;2516.38;2521.58;2521.97;2524.65;2531.83;2537.17;2541.16;2542.02;2581.03;2582.46;2589.68;2600.75;2620.85;2634.82;2637.93;2672.88;2673.62;2674.10;2674.15;2696.31;3480.53
sync,S5,4,"throw new, caught once at the top",319,3226.85,2976.18,760.0,7208,51330816,"ok (fail d=4)",2976.18;2993.89;3017.60;3059.12;3061.50;3103.06;3110.32;3113.91;3122.73;3171.42;3190.77;3201.87;3226.85;3235.68;3359.88;3431.98;3718.55;4058.61;4260.78;4317.11;4491.66;4491.90;4593.11;4748.38
sync,S5,16,"throw new, caught once at the top",207,5144.20,4945.20,2376.0,8375,51330816,"ok (fail d=16)",4945.20;4961.65;4988.22;5001.96;5017.74;5024.30;5029.54;5030.14;5035.40;5051.13;5072.34;5105.35;5144.20;5176.38;5192.83;5204.61;5208.11;5230.83;5252.44;5269.25;5270.48;5271.56;5344.73;5510.11
sync,S6,1,"throw new, catch + throw; per level",218,4918.63,4740.35,296.0,196541,563330816,"first of fail+handlers d=1",4740.35;4776.04;4811.57;4844.35;4867.19;4868.00;4886.09;4895.43;4899.30;4899.99;4900.28;4917.22;4918.63;4933.94;4943.04;4963.11;5025.85;5038.56;5049.65;5081.83;5092.94;5107.51;5127.89;5305.21
sync,S6,4,"throw new, catch + throw; per level",82,12578.57,12239.78,760.0,15875,2099330816,"first of fail+handlers d=4",12239.78;12319.36;12332.38;12341.02;12369.98;12379.07;12381.29;12404.91;12461.26;12495.87;12509.97;12548.21;12578.57;12637.83;12683.75;12732.60;12786.59;12942.01;12994.73;13064.02;13210.81;13217.67;13483.61;13580.16
sync,S6,16,"throw new, catch + throw; per level",23,44459.93,42526.04,2376.0,56084,8243330816,"first of fail+handlers d=16",42526.04;42545.29;42656.47;42716.26;43217.85;43415.30;43499.33;43519.25;44031.70;44086.05;44166.45;44192.25;44459.93;44664.40;44942.48;44999.54;45103.03;45412.82;45771.73;46021.29;46214.45;46773.55;46800.96;47319.73
sync,S7,1,"throw a pre-allocated instance, caught at the top",427,2379.23,2250.22,176.0,165208,51330816,"ok (fail d=1)",2250.22;2260.03;2275.37;2284.70;2285.84;2287.39;2292.25;2298.88;2304.74;2312.67;2334.41;2344.29;2379.23;2385.59;2391.89;2398.71;2400.19;2402.46;2404.24;2414.52;2425.18;2461.69;2509.87;2562.05
sync,S7,4,"throw a pre-allocated instance, caught at the top",341,2937.96,2776.74,640.0,5417,51330816,"ok (fail d=4)",2776.74;2790.23;2792.61;2798.30;2804.33;2816.07;2821.95;2895.88;2922.58;2925.02;2936.20;2936.66;2937.96;2952.71;2956.58;2959.01;2969.30;2985.75;3010.77;3024.93;3039.12;3043.52;3133.55;3211.43
sync,S7,16,"throw a pre-allocated instance, caught at the top",219,4782.34,4557.08,2256.0,8666,51330816,"ok (fail d=16)",4557.08;4584.17;4615.03;4675.61;4676.13;4711.78;4714.97;4726.27;4750.43;4769.12;4774.42;4779.23;4782.34;4786.55;4799.35;4827.29;4830.65;4833.86;4849.41;4857.33;4927.84;4943.09;4963.54;4976.48
sync,S8,1,"throw new, try/finally per level",428,2514.76,2437.18,296.0,215500,563330816,"ok (fail+handlers d=1)",2437.18;2457.04;2458.97;2459.72;2460.78;2461.22;2466.66;2468.09;2478.25;2499.89;2502.87;2505.71;2514.76;2539.57;2555.84;2557.18;2560.07;2562.37;2588.42;2595.73;2615.16;2639.59;2657.78;2676.51
sync,S8,4,"throw new, try/finally per level",294,3206.93,3062.43,760.0,5292,2099330816,"ok (fail+handlers d=4)",3062.43;3097.42;3109.94;3112.69;3114.23;3122.56;3142.27;3169.66;3173.35;3175.79;3203.35;3205.00;3206.93;3215.84;3236.73;3240.84;3276.82;3294.38;3349.47;3354.56;3372.48;3429.17;3450.86;3492.06
sync,S8,16,"throw new, try/finally per level",176,5879.50,5559.01,2376.0,9083,8243330816,"ok (fail+handlers d=16)",5559.01;5638.44;5741.77;5749.00;5758.88;5759.47;5815.22;5822.33;5831.08;5843.04;5846.92;5864.64;5879.50;5883.17;5911.49;5945.05;5958.15;5964.78;5987.75;6014.29;6032.85;6067.12;6082.09;6093.99
sync,S5b,1,"S5 with 64 extra frames below the catching frame",401,2628.70,2397.08,296.0,135041,51330816,"ok (fail d=1)",2397.08;2450.62;2465.66;2482.39;2504.70;2516.18;2528.30;2582.22;2600.67;2604.23;2613.44;2620.73;2628.70;2645.55;2648.59;2650.26;2655.72;2680.95;2687.06;2697.06;2705.75;2733.71;2734.22;2782.94
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",199,5102.86,4834.46,2376.0,24125,51330816,"ok (fail d=16)",4834.46;4900.10;4933.13;4939.07;4961.39;4990.66;5008.98;5038.24;5044.05;5065.25;5093.49;5099.56;5102.86;5136.57;5159.94;5181.32;5182.34;5189.93;5197.18;5202.86;5220.98;5277.04;5283.16;5319.04
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",30273,43.21,42.65,352.0,80875,51330816,"first of capture",42.65;42.75;42.86;42.88;42.89;42.91;43.01;43.13;43.15;43.18;43.18;43.19;43.21;43.30;43.36;43.51;43.54;43.54;43.72;43.73;44.07;44.30;44.70;44.95
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",12440,86.30,83.59,1120.0,83,51330816,"ok (capture)",83.59;84.06;84.17;84.43;84.74;84.92;85.04;85.52;85.77;85.82;85.84;85.93;86.30;86.32;86.33;86.52;86.60;86.84;87.83;87.90;88.12;89.08;89.29;90.67
UniTask,A1,2,"success, completed synchronously",110793,9.00,8.81,0.0,353041,131840,"first of async ok n=2",8.81;8.92;8.94;8.94;8.95;8.96;8.97;8.97;8.98;8.98;8.98;8.99;9.00;9.01;9.04;9.04;9.05;9.06;9.09;9.10;9.12;9.17;9.22;9.31
UniTask,A1,3,"success, completed synchronously",72224,13.84,13.52,0.0,125,132352,"first of async ok n=3",13.52;13.64;13.67;13.69;13.72;13.73;13.77;13.77;13.77;13.79;13.82;13.84;13.84;13.87;13.94;13.95;13.97;13.97;14.01;14.01;14.05;14.07;14.14;14.16
UniTask,A1,5,"success, completed synchronously",42052,24.07,23.83,0.0,166,133376,"first of async ok n=5",23.83;23.84;23.93;23.95;23.95;23.98;23.99;23.99;24.03;24.06;24.06;24.07;24.07;24.08;24.12;24.13;24.29;24.33;24.33;24.33;24.35;24.54;24.60;24.65
UniTask,A2,2,"success, innermost suspends once (Gate)",17555,55.73,52.72,0.0,250833,131840,"ok (async ok n=2)",52.72;53.62;54.12;54.22;54.62;54.66;54.98;55.09;55.15;55.16;55.36;55.56;55.73;55.79;55.93;55.94;56.04;56.20;56.36;56.86;56.94;57.18;57.20;57.42
UniTask,A2,3,"success, innermost suspends once (Gate)",12614,82.98,78.87,0.0,417,132352,"ok (async ok n=3)",78.87;79.06;79.58;79.64;80.13;80.52;80.60;80.76;80.78;81.19;82.49;82.69;82.98;83.95;84.13;84.68;85.33;85.60;87.31;88.80;89.35;90.35;94.97;95.22
UniTask,A2,5,"success, innermost suspends once (Gate)",7280,141.64,137.95,0.0,2000,133376,"ok (async ok n=5)",137.95;138.28;138.44;138.90;139.17;139.19;139.53;139.56;139.79;140.12;140.23;140.74;141.64;141.72;142.49;142.56;143.04;145.44;147.12;148.80;148.95;149.80;151.10;155.27
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",125,7909.92,7294.79,960.0,167584,102530816,"first of async cancel n=2",7294.79;7352.42;7426.13;7529.63;7591.46;7611.92;7637.29;7639.08;7782.79;7787.50;7877.37;7906.67;7909.92;7913.46;7968.04;7974.79;7984.54;8002.46;8003.50;8026.37;8054.71;8056.12;8059.29;8511.13
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",99,10465.12,9783.15,1288.0,12709,102530816,"first of async cancel n=3",9783.15;9995.58;10050.98;10225.59;10248.68;10289.46;10331.02;10376.10;10403.83;10409.78;10411.15;10453.34;10465.12;10526.41;10575.23;10589.86;10591.80;10604.54;10674.14;10714.44;10719.01;10772.31;10828.96;11136.79
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",69,15553.90,14681.38,1944.0,19375,102530816,"first of async cancel n=5",14681.38;14693.39;14789.78;14972.90;15060.39;15062.50;15109.60;15193.99;15276.42;15382.40;15446.48;15506.04;15553.90;15633.07;15720.03;15729.32;15756.80;15758.68;15882.62;15940.75;16208.49;16414.86;16623.79;17687.28
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",130,8173.60,7612.66,656.0,116875,102530816,"ok (async cancel n=2)",7612.66;7812.10;7833.09;7917.31;7997.63;8023.48;8029.81;8108.73;8109.50;8142.35;8143.55;8146.96;8173.60;8184.29;8212.34;8241.38;8243.19;8243.51;8269.59;8277.65;8341.27;8527.64;8564.26;8588.50
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",97,10831.08,10134.18,832.0,18000,102530816,"ok (async cancel n=3)",10134.18;10196.85;10240.82;10276.31;10299.72;10606.90;10693.68;10719.39;10734.27;10765.14;10779.10;10802.84;10831.08;10832.05;10833.87;10842.03;10892.29;10907.59;10928.15;10949.31;10968.53;11035.28;11361.85;11459.73
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",65,16228.53,15178.52,1184.0,18208,102530816,"ok (async cancel n=5)",15178.52;15250.97;15280.61;15339.83;15501.84;15851.52;15855.69;15897.84;15927.40;15939.42;15948.48;16041.43;16228.53;16256.65;16292.55;16404.09;16552.25;16614.10;16619.95;16627.48;16684.77;16839.66;16920.03;17243.35
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",45131,26.22,25.49,48.0,2036958,102530816,"ok (async cancel n=2)",25.49;25.51;25.77;25.82;25.85;25.88;25.89;25.94;26.04;26.07;26.10;26.17;26.22;26.26;26.33;26.34;26.43;26.49;26.49;26.55;27.07;27.33;28.83;37.96
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",33524,33.97,32.32,48.0,333,102530816,"ok (async cancel n=3)",32.32;32.50;32.95;33.05;33.14;33.16;33.37;33.52;33.53;33.73;33.77;33.94;33.97;34.02;34.03;34.18;34.28;34.32;34.93;35.06;35.13;35.32;35.46;36.47
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",23449,50.52,48.07,48.0,83,102530816,"ok (async cancel n=5)",48.07;48.19;48.26;48.53;48.75;48.84;48.90;49.02;49.23;49.28;50.07;50.24;50.52;50.56;50.74;50.81;50.93;51.01;51.25;51.55;51.69;51.90;51.95;54.07
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",9100,120.76,118.09,152.0,708875,102530816,"ok (async cancel n=2)",118.09;118.34;118.75;118.83;118.91;118.98;119.15;119.83;120.04;120.23;120.57;120.72;120.76;121.04;121.45;122.99;123.24;123.64;123.73;124.38;124.51;125.31;125.62;126.60
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",7256,154.50,152.74,152.0,1833,102530816,"ok (async cancel n=3)",152.74;152.76;153.25;153.41;153.91;153.91;153.91;153.92;154.21;154.30;154.32;154.45;154.50;155.00;155.71;156.10;157.16;157.62;157.89;158.04;158.36;176.35;179.11;287.41
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",4663,233.09,216.11,152.0,1917,102530816,"ok (async cancel n=5)",216.11;220.96;223.43;225.03;225.82;227.02;227.40;227.87;228.03;228.28;230.68;231.82;233.09;233.31;233.83;235.22;235.79;235.86;236.32;236.62;237.97;238.73;239.90;240.47
UniTask,A6v,2,"failure as struct result, synchronous",65927,16.54,15.88,0.0,105000,51330816,"first of async fail n=2",15.88;15.94;16.02;16.09;16.13;16.15;16.17;16.18;16.23;16.28;16.31;16.38;16.54;16.58;16.59;16.59;16.60;16.62;16.68;16.68;16.77;16.78;16.79;16.80
UniTask,A6v,3,"failure as struct result, synchronous",41991,25.27,24.34,0.0,84,51330816,"first of async fail n=3",24.34;24.47;24.59;24.62;24.63;24.73;24.81;24.93;25.04;25.16;25.17;25.19;25.27;25.28;25.39;25.40;25.43;25.44;25.46;25.46;25.69;25.72;25.77;28.94
UniTask,A6v,5,"failure as struct result, synchronous",25016,44.04,40.87,0.0,166,51330816,"first of async fail n=5",40.87;42.31;42.44;42.52;42.56;42.85;42.90;43.09;43.19;43.52;43.68;43.71;44.04;44.09;44.16;44.30;44.31;44.41;44.42;44.44;44.45;44.47;48.87;71.27
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",125,8206.67,7426.79,1176.0,145709,51330816,"ok (async fail n=2)",7426.79;7641.46;7701.21;7736.50;7751.67;7759.46;7800.79;7848.21;7862.96;7944.08;7968.75;8178.54;8206.67;8264.13;8281.75;8293.88;8299.08;8311.25;8313.71;8333.17;8335.46;8335.75;8670.08;8962.92
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",99,10703.86,10320.50,2112.0,15917,51330816,"ok (async fail n=3)",10320.50;10345.64;10412.67;10431.40;10485.48;10494.63;10507.15;10566.08;10573.23;10595.70;10620.95;10645.36;10703.86;10737.74;10742.43;10797.88;11034.72;11087.65;11142.31;11183.71;11219.17;11288.88;11354.80;11571.97
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",63,16161.05,15596.97,3392.0,17541,51330816,"ok (async fail n=5)",15596.97;15803.24;15815.64;15815.72;15827.55;15858.96;15903.69;15938.58;15968.25;15972.47;16022.57;16079.28;16161.05;16176.50;16194.78;16228.34;16283.15;16681.30;16838.71;17167.83;17243.56;17274.80;17817.54;17875.58
Task,A1,2,"success, completed synchronously",67506,19.04,18.52,142.9,503875,131840,"ok (async ok n=2)",18.52;18.80;18.84;18.87;18.87;18.88;18.89;18.92;18.94;18.95;18.98;19.00;19.04;19.12;19.16;19.18;19.24;19.25;19.26;19.30;19.37;19.41;19.45;19.59
Task,A1,3,"success, completed synchronously",48948,28.40,27.79,214.5,250,132352,"ok (async ok n=3)",27.79;27.80;27.94;28.01;28.01;28.04;28.05;28.05;28.07;28.13;28.24;28.34;28.40;28.44;28.46;28.46;28.48;28.64;28.73;28.94;29.08;29.14;29.16;29.21
Task,A1,5,"success, completed synchronously",26689,48.01,47.11,357.9,208,133376,"ok (async ok n=5)",47.11;47.18;47.19;47.20;47.38;47.39;47.52;47.57;47.62;47.83;47.84;47.86;48.01;48.05;48.17;48.35;48.39;48.44;48.65;49.27;49.44;49.46;50.95;52.91
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",126,8532.53,7866.24,1680.0,178041,102530816,"ok (async cancel n=2)",7866.24;7890.38;7933.74;7962.51;7982.31;7989.09;8056.47;8125.66;8290.63;8405.67;8414.72;8422.41;8532.53;8584.86;8611.90;8636.53;8660.96;8667.95;8735.99;8769.84;8828.08;8854.95;9057.09;9133.97
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",94,11394.17,10709.00,2784.0,15583,102530816,"ok (async cancel n=3)",10709.00;10750.16;10801.86;10811.23;10821.86;10855.16;10956.23;10975.68;11066.27;11136.69;11175.48;11299.09;11394.17;11520.00;11541.06;11621.29;11660.57;11666.16;11675.37;11709.16;11712.38;11821.64;11975.01;12057.73
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",62,17498.74,16092.66,5464.0,21958,102530816,"ok (async cancel n=5)",16092.66;16171.12;16227.31;16229.92;16268.65;16292.18;16295.61;16679.85;17142.64;17165.58;17224.46;17225.81;17498.74;17507.73;17540.07;17581.48;17718.50;17776.38;17909.44;17999.66;18317.12;18388.78;18600.80;19147.85
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",121,8622.85,7865.06,1640.0,614291,51330816,"ok (async fail n=2)",7865.06;7951.40;8024.11;8073.22;8236.01;8287.02;8292.70;8413.44;8555.31;8566.59;8569.69;8581.31;8622.85;8633.74;8699.64;8752.54;8829.25;8914.51;8985.62;9007.66;9015.41;9480.03;9770.62;10094.74
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",92,11482.90,10464.39,2808.0,23750,51330816,"ok (async fail n=3)",10464.39;10613.85;10794.67;10834.64;11104.68;11117.19;11192.37;11316.24;11323.94;11347.83;11415.14;11449.73;11482.90;11521.17;11572.69;11627.26;11828.75;11902.85;11906.31;11965.52;12061.60;12251.14;12738.74;15094.15
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",62,17204.30,15993.45,4552.0,33250,51330816,"ok (async fail n=5)",15993.45;16008.57;16071.82;16133.66;16181.03;16186.91;16394.32;16744.79;16884.58;16983.96;17031.00;17156.33;17204.30;17840.98;18798.06;18934.89;19635.67;20379.96;21625.34;23624.83;27880.63;28430.70;33695.31;35534.95
Awaitable,A1,2,"success, completed synchronously",1992,518.55,496.55,0.0,2658959,131840,"ok (async ok n=2)",496.55;497.94;502.02;502.55;502.55;502.98;504.89;508.45;508.87;509.67;509.70;515.28;518.55;521.06;522.54;522.92;527.34;529.49;529.64;530.57;532.28;544.03;547.95;593.97
Awaitable,A1,3,"success, completed synchronously",1281,794.33,776.21,0.0,4875,132352,"ok (async ok n=3)",776.21;780.14;782.40;783.70;784.38;785.63;786.02;787.82;790.71;791.31;791.98;793.34;794.33;795.98;796.07;796.32;797.78;797.81;802.28;804.17;804.65;805.63;810.61;822.54
Awaitable,A1,5,"success, completed synchronously",740,1345.73,1323.44,0.0,4583,133376,"ok (async ok n=5)",1323.44;1326.17;1326.74;1326.77;1328.06;1328.46;1328.62;1330.00;1330.63;1330.78;1331.21;1334.00;1345.73;1346.03;1350.74;1351.79;1354.53;1358.46;1361.23;1362.32;1363.97;1364.81;1366.07;1369.78
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",114,9163.15,8668.08,1280.0,267083,102530816,"ok (async cancel n=2)",8668.08;8868.70;8875.09;8899.03;9007.54;9115.22;9126.87;9134.41;9138.39;9148.80;9154.24;9157.03;9163.15;9193.94;9206.32;9225.60;9300.90;9305.42;9341.38;9399.53;9447.55;9562.96;9721.12;9828.72
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",86,12825.82,12052.27,2184.0,16291,102530816,"ok (async cancel n=3)",12052.27;12147.35;12331.94;12407.16;12559.29;12696.28;12703.55;12732.50;12739.95;12751.03;12758.06;12760.54;12825.82;12850.05;12988.19;13022.95;13087.39;13422.06;14739.95;14892.08;16421.15;19628.57;20409.94;25936.59
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",55,19876.52,18063.92,4464.0,25250,102530816,"ok (async cancel n=5)",18063.92;18272.82;18381.53;18670.55;18741.00;18803.88;18900.38;18983.90;19113.63;19250.19;19774.62;19782.11;19876.52;20412.79;20760.32;21251.99;21412.59;21844.31;22083.62;22519.89;26149.43;26504.45;27780.68;35423.30
```

<!-- run.sh: pass 2 of 3; waited 0s for 1-min load < 8 (saw 5.66); uptime before: 2:59  up 239 days,  9:01, 2 users, load averages: 5.66 4.93 5.43; uptime after: 3:01  up 239 days,  9:02, 2 users, load averages: 5.73 5.05 5.43; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
