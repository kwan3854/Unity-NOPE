## Unity 7000.0.0a23 player, CoreCLR

- Runtime: .NET 10.0.10-dev; scripting backend CoreCLR; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend CoreCLR; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: GC.GetAllocatedBytesForCurrentThread
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 662125 ns, sample 2: 7292 ns, sample 3: 3666 ns, median of samples 11-40: 2791 ns (S5 shape at d = 4, caught by the calling frame; S5 and its caller were compiled with RuntimeHelpers.PrepareMethod before sample 1)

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
| S1 | 1 | success, plain int return | 1048576 | 0.8 | 0.8 | 0 | 38958 | first of ok d=1 |
| S1 | 4 | success, plain int return | 372508 | 3.0 | 2.8 | 0 | 125 | first of ok d=4 |
| S1 | 16 | success, plain int return | 84056 | 13.0 | 11.9 | 0 | 125 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 1048576 | 1.0 | 1.0 | 0 | 206083 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 150225 | 7.2 | 7.1 | 0 | 125 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 24479 | 45.9 | 42.9 | 0 | 125 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 1048576 | 1.0 | 1.0 | 0 | 177708 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 289698 | 3.8 | 3.5 | 0 | 0 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 45665 | 25.0 | 23.5 | 0 | 125 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 453810 | 2.4 | 2.3 | 0 | 129542 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 151727 | 7.6 | 6.9 | 0 | 42 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 37013 | 29.7 | 26.6 | 0 | 166 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 425 | 2457.4 | 2336.4 | 296 | 180625 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 321 | 3025.2 | 2823.1 | 760 | 6416 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 219 | 4912.8 | 4565.7 | 2376 | 6917 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 230 | 4626.8 | 4437.8 | 296 | 171625 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 83 | 12216.0 | 11786.6 | 760 | 15917 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 24 | 43242.6 | 41442.3 | 2376 | 55375 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 439 | 2351.1 | 2224.3 | 176 | 165000 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 403 | 2817.0 | 2589.7 | 640 | 6875 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 209 | 4618.8 | 4376.7 | 2256 | 7208 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 436 | 2527.0 | 2377.4 | 296 | 223000 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 341 | 3213.4 | 2969.8 | 760 | 6667 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 193 | 5837.4 | 5377.4 | 2376 | 7458 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 436 | 2468.5 | 2351.8 | 296 | 133083 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 215 | 5066.4 | 4701.1 | 2376 | 24000 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 27916 | 47.5 | 43.4 | 352 | 91000 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 10974 | 91.5 | 83.3 | 1120 | 250 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 111985 | 9.0 | 8.9 | 0 | 438958 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 84067 | 13.7 | 13.3 | 0 | 42 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 41324 | 24.2 | 23.8 | 0 | 125 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 19048 | 55.1 | 52.5 | 0 | 331958 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 12204 | 81.6 | 79.7 | 0 | 416 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 6562 | 139.9 | 133.4 | 0 | 1917 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 137 | 7724.8 | 7399.3 | 960 | 213083 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 96 | 10490.5 | 9654.4 | 1288 | 18959 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 62 | 15460.1 | 14591.0 | 1944 | 20042 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 136 | 7689.9 | 7224.2 | 656 | 131041 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 97 | 10863.9 | 9574.2 | 832 | 14042 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 60 | 16345.9 | 14891.1 | 1184 | 48292 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 37949 | 26.4 | 25.1 | 48 | 2229541 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 31197 | 34.5 | 32.8 | 48 | 209 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 22762 | 49.7 | 47.3 | 48 | 208 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 9367 | 114.5 | 110.9 | 152 | 681417 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 7458 | 148.1 | 145.9 | 152 | 1708 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 5109 | 221.0 | 214.6 | 152 | 2250 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 67194 | 16.3 | 15.6 | 0 | 103917 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 43405 | 25.2 | 23.8 | 0 | 125 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 25039 | 43.6 | 41.9 | 0 | 167 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 131 | 7830.0 | 7360.8 | 1176 | 157458 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 105 | 10428.7 | 9943.4 | 2112 | 14375 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 69 | 16120.8 | 15406.1 | 3392 | 19500 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 75123 | 18.3 | 17.5 | 143 | 566833 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 50030 | 27.3 | 26.3 | 215 | 292 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 26742 | 46.4 | 45.2 | 358 | 209 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 130 | 8310.5 | 7655.6 | 1680 | 162000 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 99 | 11065.2 | 10239.3 | 2784 | 13792 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 64 | 16370.0 | 15465.4 | 5464 | 18333 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 126 | 8328.0 | 7645.6 | 1640 | 742833 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 96 | 10718.9 | 10108.5 | 2808 | 18292 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 64 | 16479.7 | 15198.9 | 4552 | 21833 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 2279 | 440.1 | 423.8 | 0 | 3060208 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 1383 | 693.5 | 645.2 | 0 | 3625 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 880 | 1158.3 | 1139.3 | 0 | 4250 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 120 | 9014.2 | 8387.4 | 1280 | 327375 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 89 | 12091.3 | 11394.5 | 2184 | 18750 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 58 | 18801.9 | 17341.1 | 4464 | 22708 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",1048576,0.77,0.76,0.0,38958,131328,"first of ok d=1",0.76;0.76;0.76;0.76;0.76;0.76;0.76;0.76;0.76;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77
sync,S1,4,"success, plain int return",372508,3.02,2.84,0.0,125,132864,"first of ok d=4",2.84;2.91;2.94;2.94;2.95;2.97;2.98;2.98;2.99;3.01;3.01;3.01;3.02;3.02;3.03;3.03;3.03;3.03;3.04;3.04;3.06;3.06;3.07;3.08
sync,S1,16,"success, plain int return",84056,12.96,11.87,0.0,125,139008,"first of ok d=16",11.87;12.03;12.13;12.13;12.29;12.31;12.48;12.57;12.62;12.71;12.77;12.77;12.96;13.02;13.13;13.18;13.26;13.28;13.37;13.38;13.45;13.46;13.53;13.75
sync,S2,1,"success, struct result checked per level",1048576,1.01,0.98,0.0,206083,131328,"ok (ok d=1)",0.98;0.99;0.99;0.99;1.00;1.00;1.00;1.00;1.00;1.01;1.01;1.01;1.01;1.01;1.01;1.01;1.02;1.02;1.02;1.02;1.02;1.02;1.03;1.03
sync,S2,4,"success, struct result checked per level",150225,7.15,7.06,0.0,125,132864,"ok (ok d=4)",7.06;7.09;7.10;7.10;7.10;7.11;7.12;7.12;7.12;7.13;7.14;7.14;7.15;7.15;7.16;7.16;7.16;7.18;7.20;7.40;7.62;7.84;10.93;12.64
sync,S2,16,"success, struct result checked per level",24479,45.88,42.90,0.0,125,139008,"ok (ok d=16)",42.90;43.90;44.00;44.95;44.97;45.31;45.60;45.67;45.67;45.77;45.81;45.85;45.88;45.94;45.94;45.97;46.20;46.47;46.60;46.82;47.04;49.14;53.52;56.09
sync,S3,1,"success, try/catch per level, nothing thrown",1048576,1.03,0.98,0.0,177708,131328,"ok (ok d=1)",0.98;0.98;0.99;1.00;1.00;1.01;1.01;1.01;1.02;1.02;1.02;1.03;1.03;1.03;1.03;1.03;1.03;1.03;1.03;1.04;1.04;1.04;1.04;1.05
sync,S3,4,"success, try/catch per level, nothing thrown",289698,3.75,3.54,0.0,0,132864,"ok (ok d=4)",3.54;3.57;3.61;3.64;3.64;3.64;3.66;3.66;3.67;3.68;3.70;3.72;3.75;3.79;3.79;3.80;3.80;3.80;3.80;3.81;3.82;3.83;3.84;3.88
sync,S3,16,"success, try/catch per level, nothing thrown",45665,24.97,23.49,0.0,125,139008,"ok (ok d=16)",23.49;23.52;23.69;23.78;23.94;24.33;24.44;24.49;24.77;24.85;24.94;24.95;24.97;25.03;25.06;25.16;25.16;25.27;25.27;25.31;25.45;25.59;25.63;25.71
sync,S4,1,"failure as struct result, checked per level",453810,2.41,2.29,0.0,129542,51330816,"first of fail d=1",2.29;2.32;2.32;2.33;2.34;2.37;2.39;2.39;2.39;2.40;2.41;2.41;2.41;2.42;2.42;2.43;2.43;2.43;2.44;2.44;2.44;2.45;2.45;2.55
sync,S4,4,"failure as struct result, checked per level",151727,7.58,6.95,0.0,42,51330816,"first of fail d=4",6.95;6.95;7.05;7.12;7.27;7.27;7.28;7.28;7.51;7.53;7.54;7.55;7.58;7.60;7.60;7.61;7.61;7.64;7.74;7.76;7.77;7.82;7.86;8.27
sync,S4,16,"failure as struct result, checked per level",37013,29.66,26.61,0.0,166,51330816,"first of fail d=16",26.61;27.05;27.56;27.68;28.18;28.23;28.40;28.61;28.62;29.43;29.52;29.53;29.66;29.74;29.84;30.01;30.08;30.14;30.43;30.68;30.68;30.81;31.45;31.54
sync,S5,1,"throw new, caught once at the top",425,2457.35,2336.43,296.0,180625,51330816,"ok (fail d=1)",2336.43;2353.85;2365.45;2384.51;2396.42;2402.32;2403.95;2416.04;2428.10;2433.13;2448.11;2454.22;2457.35;2459.78;2465.32;2469.99;2481.81;2488.74;2510.32;2514.63;2528.73;2552.46;2613.42;3043.51
sync,S5,4,"throw new, caught once at the top",321,3025.20,2823.14,760.0,6416,51330816,"ok (fail d=4)",2823.14;2887.71;2927.25;2947.35;2962.15;2993.70;2997.45;3002.04;3004.62;3024.14;3024.47;3024.63;3025.20;3050.64;3092.11;3114.45;3118.93;3138.77;3177.25;3186.56;3209.84;3221.52;3248.07;3316.12
sync,S5,16,"throw new, caught once at the top",219,4912.77,4565.66,2376.0,6917,51330816,"ok (fail d=16)",4565.66;4580.19;4644.26;4652.40;4707.91;4717.99;4725.17;4739.46;4753.85;4771.62;4826.32;4848.91;4912.77;4913.34;4937.05;4939.90;4993.08;4999.14;5072.89;5075.70;5101.41;5103.05;5194.52;5240.80
sync,S6,1,"throw new, catch + throw; per level",230,4626.77,4437.84,296.0,171625,563330816,"first of fail+handlers d=1",4437.84;4493.95;4523.64;4563.23;4576.18;4586.37;4588.18;4604.10;4605.59;4608.40;4613.43;4616.49;4626.77;4660.82;4705.18;4719.86;4742.98;4743.50;4745.13;4755.48;4764.54;4792.32;4810.21;4834.47
sync,S6,4,"throw new, catch + throw; per level",83,12215.99,11786.59,760.0,15917,2099330816,"first of fail+handlers d=4",11786.59;11799.32;11840.74;11881.09;12053.71;12054.66;12092.68;12133.60;12159.95;12188.69;12213.23;12215.05;12215.99;12282.57;12333.96;12458.96;12530.56;12604.92;12621.86;12745.36;12828.38;12962.10;13010.23;13093.43
sync,S6,16,"throw new, catch + throw; per level",24,43242.62,41442.28,2376.0,55375,8243330816,"first of fail+handlers d=16",41442.28;41651.70;41659.08;41821.82;41827.47;41956.82;42145.82;42258.90;42320.74;42378.04;42387.38;43027.56;43242.62;43710.51;43749.35;44099.17;44105.26;44182.94;44326.17;44327.48;44395.61;45044.27;45671.65;47389.97
sync,S7,1,"throw a pre-allocated instance, caught at the top",439,2351.11,2224.25,176.0,165000,51330816,"ok (fail d=1)",2224.25;2225.18;2230.52;2248.45;2250.77;2261.31;2268.57;2269.02;2270.42;2280.12;2299.95;2311.71;2351.11;2364.74;2366.22;2369.35;2369.39;2374.05;2383.91;2394.10;2447.50;2452.57;2457.63;2471.34
sync,S7,4,"throw a pre-allocated instance, caught at the top",403,2817.02,2589.71,640.0,6875,51330816,"ok (fail d=4)",2589.71;2644.40;2649.10;2690.91;2704.68;2742.22;2750.28;2763.88;2766.17;2769.57;2774.05;2805.31;2817.02;2832.08;2870.49;2882.61;2907.39;2948.25;2950.40;2964.39;2975.10;2978.89;2981.13;3084.10
sync,S7,16,"throw a pre-allocated instance, caught at the top",209,4618.77,4376.72,2256.0,7208,51330816,"ok (fail d=16)",4376.72;4456.41;4471.77;4485.37;4500.27;4529.21;4533.42;4552.06;4566.44;4584.11;4599.88;4614.83;4618.77;4623.68;4671.23;4696.32;4715.51;4720.77;4725.13;4731.33;4819.88;4934.19;4935.06;4957.79
sync,S8,1,"throw new, try/finally per level",436,2526.98,2377.40,296.0,223000,563330816,"ok (fail+handlers d=1)",2377.40;2402.51;2403.54;2424.28;2431.07;2439.39;2452.83;2453.38;2464.47;2481.21;2505.03;2522.59;2526.98;2534.42;2544.80;2558.47;2565.57;2568.50;2598.98;2611.31;2611.60;2622.87;2623.42;2654.16
sync,S8,4,"throw new, try/finally per level",341,3213.42,2969.82,760.0,6667,2099330816,"ok (fail+handlers d=4)",2969.82;3003.09;3074.31;3079.79;3091.46;3093.29;3106.66;3155.29;3166.48;3183.24;3195.81;3208.03;3213.42;3213.94;3214.29;3223.94;3224.71;3233.14;3238.03;3244.01;3244.04;3292.66;3313.14;3397.74
sync,S8,16,"throw new, try/finally per level",193,5837.38,5377.37,2376.0,7458,8243330816,"ok (fail+handlers d=16)",5377.37;5438.42;5490.07;5492.74;5534.38;5591.54;5628.00;5666.96;5742.52;5745.60;5785.86;5797.77;5837.38;5863.61;5865.69;5883.82;5927.33;5952.56;5962.81;5968.07;5995.03;6044.31;6048.28;6104.76
sync,S5b,1,"S5 with 64 extra frames below the catching frame",436,2468.53,2351.80,296.0,133083,51330816,"ok (fail d=1)",2351.80;2358.69;2370.69;2376.09;2405.88;2409.93;2428.88;2438.05;2445.74;2446.07;2446.64;2458.25;2468.53;2470.47;2473.11;2474.91;2477.21;2501.27;2508.19;2515.98;2527.53;2532.35;2553.61;2832.26
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",215,5066.35,4701.14,2376.0,24000,51330816,"ok (fail d=16)",4701.14;4708.41;4867.81;4880.52;4880.60;4911.90;4916.01;4925.29;4944.62;4985.97;5001.38;5003.49;5066.35;5107.92;5139.95;5155.79;5175.27;5184.54;5211.31;5229.99;5231.32;5275.31;5281.44;6768.63
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",27916,47.47,43.45,352.0,91000,51330816,"first of capture",43.45;43.49;43.53;43.61;44.86;44.89;45.31;46.00;46.71;46.88;47.35;47.38;47.47;47.54;47.62;47.93;48.30;49.04;49.16;49.48;52.91;55.63;61.40;76.03
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",10974,91.50,83.29,1120.0,250,51330816,"ok (capture)",83.29;85.69;86.65;87.39;87.94;87.97;88.14;88.31;89.01;89.47;89.65;91.41;91.50;92.75;94.04;94.12;99.37;101.19;109.89;113.34;124.07;128.68;129.00;140.40
UniTask,A1,2,"success, completed synchronously",111985,8.99,8.91,0.0,438958,131840,"first of async ok n=2",8.91;8.92;8.93;8.93;8.94;8.95;8.96;8.97;8.97;8.97;8.98;8.99;8.99;9.00;9.01;9.02;9.02;9.02;9.03;9.03;9.05;9.06;9.21;11.64
UniTask,A1,3,"success, completed synchronously",84067,13.66,13.34,0.0,42,132352,"first of async ok n=3",13.34;13.36;13.43;13.52;13.56;13.58;13.59;13.60;13.62;13.65;13.66;13.66;13.66;13.70;13.71;13.71;13.72;13.73;13.73;13.77;13.82;13.84;13.89;13.93
UniTask,A1,5,"success, completed synchronously",41324,24.15,23.84,0.0,125,133376,"first of async ok n=5",23.84;23.84;23.86;23.90;23.94;23.97;24.01;24.03;24.10;24.12;24.13;24.14;24.15;24.16;24.20;24.23;24.25;24.28;24.30;24.31;24.33;24.39;24.41;24.42
UniTask,A2,2,"success, innermost suspends once (Gate)",19048,55.12,52.54,0.0,331958,131840,"ok (async ok n=2)",52.54;53.37;53.42;53.70;53.76;53.77;54.08;54.39;54.44;54.63;54.80;54.84;55.12;55.22;55.97;56.17;56.44;56.55;57.16;57.57;57.81;66.16;76.35;93.31
UniTask,A2,3,"success, innermost suspends once (Gate)",12204,81.62,79.67,0.0,416,132352,"ok (async ok n=3)",79.67;79.79;80.32;80.72;80.75;80.81;81.08;81.11;81.12;81.17;81.22;81.29;81.62;81.67;81.72;81.83;82.10;82.65;82.66;82.70;82.77;83.08;83.66;84.57
UniTask,A2,5,"success, innermost suspends once (Gate)",6562,139.94,133.37,0.0,1917,133376,"ok (async ok n=5)",133.37;134.51;134.66;134.80;136.28;136.29;136.74;136.90;137.99;138.55;138.78;139.15;139.94;141.31;142.01;144.15;148.16;148.49;148.93;151.10;151.60;157.03;157.71;158.25
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",137,7724.83,7399.33,960.0,213083,102530816,"first of async cancel n=2",7399.33;7413.06;7415.64;7470.99;7473.54;7507.23;7528.59;7564.63;7607.59;7661.46;7675.86;7706.24;7724.83;7764.06;7764.60;7789.73;7796.08;7825.39;7901.50;7904.12;7976.70;8095.58;8162.87;8512.47
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",96,10490.45,9654.35,1288.0,18959,102530816,"first of async cancel n=3",9654.35;9671.06;9770.40;10077.20;10231.39;10247.61;10325.09;10409.94;10432.73;10433.65;10468.15;10468.96;10490.45;10504.02;10525.93;10545.79;10571.45;10575.52;10579.70;10619.25;10689.29;10745.93;10809.84;11026.91
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",62,15460.10,14590.98,1944.0,20042,102530816,"first of async cancel n=5",14590.98;14647.18;14674.64;14770.16;14935.49;15032.17;15047.97;15236.56;15239.16;15281.92;15321.32;15420.61;15460.10;15496.06;15583.00;15681.20;15702.03;15929.52;15953.38;15999.16;16087.78;16090.14;16163.14;16412.64
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",136,7689.91,7224.19,656.0,131041,102530816,"ok (async cancel n=2)",7224.19;7252.80;7254.21;7258.16;7358.99;7363.51;7404.95;7405.29;7496.44;7539.64;7636.60;7658.47;7689.91;7691.67;7715.57;7723.57;7730.47;7753.79;7776.50;7826.67;8018.27;8042.24;8157.63;8498.58
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",97,10863.89,9574.21,832.0,14042,102530816,"ok (async cancel n=3)",9574.21;9587.79;9623.34;10061.53;10169.83;10172.31;10287.37;10443.62;10581.51;10666.72;10666.99;10740.98;10863.89;10930.36;11014.71;11067.65;11095.31;11105.72;11255.91;11257.36;11263.00;11266.11;11293.01;12070.82
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",60,16345.92,14891.06,1184.0,48292,102530816,"ok (async cancel n=5)",14891.06;14911.80;14934.99;15155.56;15346.87;15457.03;15485.76;15732.29;15759.29;15845.14;16026.21;16161.55;16345.92;16360.59;16450.95;16679.42;16873.96;16976.04;17026.30;17053.56;17071.96;17293.75;17352.34;17722.74
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",37949,26.36,25.10,48.0,2229541,102530816,"ok (async cancel n=2)",25.10;25.35;25.50;25.62;25.79;25.85;25.96;26.05;26.12;26.23;26.26;26.35;26.36;26.59;27.27;27.33;27.39;27.56;27.64;27.65;27.67;27.74;27.88;33.11
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",31197,34.46,32.84,48.0,209,102530816,"ok (async cancel n=3)",32.84;33.60;33.82;33.88;33.89;33.90;33.93;34.11;34.17;34.23;34.28;34.43;34.46;34.64;35.00;35.10;35.13;35.13;35.17;35.28;35.34;35.57;35.78;38.02
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",22762,49.72,47.28,48.0,208,102530816,"ok (async cancel n=5)",47.28;47.29;47.40;47.47;47.83;47.87;47.95;48.58;48.61;48.66;49.31;49.38;49.72;49.74;49.82;50.01;50.04;50.16;50.20;50.29;50.34;50.41;51.22;51.58
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",9367,114.47,110.85,152.0,681417,102530816,"ok (async cancel n=2)",110.85;110.94;111.54;111.67;112.00;112.67;112.71;112.92;113.21;113.54;113.60;114.46;114.47;114.78;115.00;115.59;116.78;116.89;117.15;117.49;118.38;119.40;120.31;147.04
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",7458,148.13,145.93,152.0,1708,102530816,"ok (async cancel n=3)",145.93;146.41;146.59;146.71;146.75;147.26;147.47;147.58;147.60;147.78;147.90;148.04;148.13;148.17;149.17;149.18;149.42;150.48;151.11;151.24;151.66;151.67;151.75;160.63
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",5109,221.04,214.58,152.0,2250,102530816,"ok (async cancel n=5)",214.58;214.67;216.66;217.02;217.78;218.07;218.29;219.18;219.25;219.37;219.38;220.09;221.04;225.11;226.48;226.85;227.16;229.23;230.16;230.96;231.16;233.65;246.00;248.71
UniTask,A6v,2,"failure as struct result, synchronous",67194,16.33,15.65,0.0,103917,51330816,"first of async fail n=2",15.65;15.76;15.81;15.81;15.85;16.05;16.06;16.17;16.19;16.27;16.30;16.32;16.33;16.38;16.39;16.40;16.45;16.50;16.55;16.61;16.64;16.85;16.86;16.94
UniTask,A6v,3,"failure as struct result, synchronous",43405,25.16,23.80,0.0,125,51330816,"first of async fail n=3",23.80;23.87;24.06;24.26;24.30;24.30;24.34;24.37;24.43;24.59;24.61;24.68;25.16;25.25;25.25;25.31;25.31;25.33;25.34;25.42;25.42;25.67;25.82;25.94
UniTask,A6v,5,"failure as struct result, synchronous",25039,43.64,41.86,0.0,167,51330816,"first of async fail n=5",41.86;42.14;42.18;42.67;42.73;42.94;43.01;43.28;43.35;43.42;43.47;43.60;43.64;43.98;44.07;44.22;44.28;44.29;44.34;44.38;44.42;44.44;44.50;44.92
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",131,7830.03,7360.84,1176.0,157458,51330816,"ok (async fail n=2)",7360.84;7374.52;7382.59;7446.41;7472.01;7522.54;7606.39;7627.03;7669.69;7777.55;7822.99;7829.32;7830.03;7842.00;7856.67;7887.72;7895.16;7978.57;8000.60;8021.75;8177.40;8267.69;8323.11;8422.55
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",105,10428.67,9943.35,2112.0,14375,51330816,"ok (async fail n=3)",9943.35;9948.16;9956.35;9974.30;9976.14;9993.70;10013.84;10061.16;10064.63;10258.13;10270.73;10298.56;10428.67;10438.15;10452.48;10527.48;10530.31;10591.42;10702.78;10829.02;11015.38;11038.69;11273.66;11754.12
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",69,16120.85,15406.09,3392.0,19500,51330816,"ok (async fail n=5)",15406.09;15418.33;15529.74;15547.55;15590.66;15621.46;15680.25;15682.14;15705.31;15760.79;15975.24;15998.87;16120.85;16181.01;16593.75;16647.57;16676.78;16700.79;16721.47;16846.77;16917.80;17084.54;17337.41;17445.95
Task,A1,2,"success, completed synchronously",75123,18.27,17.48,142.9,566833,131840,"ok (async ok n=2)",17.48;17.66;17.74;17.78;17.87;17.90;17.90;17.93;17.96;18.02;18.04;18.16;18.27;18.41;18.48;18.63;18.71;18.90;18.91;18.99;19.30;19.31;19.99;20.15
Task,A1,3,"success, completed synchronously",50030,27.30,26.29,214.5,292,132352,"ok (async ok n=3)",26.29;26.40;26.45;26.59;26.62;26.67;26.71;26.75;26.77;26.95;27.03;27.17;27.30;27.31;27.40;27.41;27.54;27.57;27.89;27.92;28.59;28.69;29.18;39.75
Task,A1,5,"success, completed synchronously",26742,46.41,45.25,357.9,209,133376,"ok (async ok n=5)",45.25;45.41;45.45;45.57;45.81;45.88;45.92;45.97;46.01;46.12;46.12;46.28;46.41;46.42;46.44;46.44;46.68;46.68;46.93;47.53;47.63;47.66;47.83;48.21
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",130,8310.54,7655.65,1680.0,162000,102530816,"ok (async cancel n=2)",7655.65;7726.68;7778.37;7794.95;7797.56;7845.23;7875.48;8005.81;8007.41;8022.68;8062.58;8221.07;8310.54;8357.61;8366.87;8385.34;8392.75;8400.80;8465.95;8515.75;8599.84;8623.04;8819.95;8954.33
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",99,11065.23,10239.32,2784.0,13792,102530816,"ok (async cancel n=3)",10239.32;10308.87;10340.23;10408.51;10535.72;10684.50;10729.85;10833.28;10855.27;10890.57;11036.20;11036.83;11065.23;11149.68;11177.08;11295.72;11312.60;11313.66;11333.23;11357.32;11398.52;11561.34;11772.57;11913.40
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",64,16369.95,15465.41,5464.0,18333,102530816,"ok (async cancel n=5)",15465.41;15466.55;15635.66;15642.42;15712.40;15771.40;15843.34;15903.00;15926.59;16078.86;16205.65;16224.45;16369.95;16560.79;16586.35;16673.18;16880.86;16885.50;16899.98;16955.00;17091.47;17215.58;17248.13;17369.96
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",126,8328.00,7645.63,1640.0,742833,51330816,"ok (async fail n=2)",7645.63;7696.84;7715.90;7717.14;7745.04;7766.91;7791.62;7815.27;7851.64;8132.98;8251.08;8271.99;8328.00;8362.14;8394.34;8647.07;8991.94;9106.36;9888.72;9914.14;10186.10;11077.92;12334.37;12793.61
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",96,10718.86,10108.45,2808.0,18292,51330816,"ok (async fail n=3)",10108.45;10163.74;10167.64;10178.44;10293.40;10311.90;10376.46;10483.07;10486.49;10527.40;10701.93;10714.19;10718.86;10719.45;10795.03;10866.75;10923.77;10951.71;11012.70;11282.66;11470.98;11482.96;12007.60;12019.69
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",64,16479.66,15198.89,4552.0,21833,51330816,"ok (async fail n=5)",15198.89;15216.15;15227.29;15288.90;15341.15;15466.55;15797.36;15945.80;15970.05;16117.35;16329.75;16335.86;16479.66;16509.20;16538.49;16550.78;16576.58;16658.69;16858.15;17034.43;17275.79;17649.49;17713.87;19272.79
Awaitable,A1,2,"success, completed synchronously",2279,440.09,423.85,0.0,3060208,131840,"ok (async ok n=2)",423.85;426.87;431.86;436.24;437.35;437.98;438.60;438.70;438.88;439.52;439.55;439.68;440.09;441.18;442.40;443.28;443.31;445.85;448.04;448.57;448.80;451.78;454.35;455.10
Awaitable,A1,3,"success, completed synchronously",1383,693.51,645.20,0.0,3625,132352,"ok (async ok n=3)",645.20;656.05;660.55;662.76;672.19;673.83;677.98;678.18;680.74;684.08;686.19;686.64;693.51;695.19;696.59;698.84;702.58;704.67;704.71;706.31;708.77;713.88;714.20;721.74
Awaitable,A1,5,"success, completed synchronously",880,1158.32,1139.29,0.0,4250,133376,"ok (async ok n=5)",1139.29;1142.13;1143.60;1148.68;1149.29;1149.87;1151.35;1152.44;1154.69;1154.82;1155.82;1157.51;1158.32;1160.72;1162.09;1163.03;1166.66;1167.35;1167.46;1168.32;1169.11;1172.41;1174.24;1182.66
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",120,9014.19,8387.37,1280.0,327375,102530816,"ok (async cancel n=2)",8387.37;8410.72;8415.80;8433.07;8481.64;8797.22;8830.82;8880.82;8893.58;8899.26;8908.20;8911.02;9014.19;9032.94;9035.33;9045.66;9141.10;9148.09;9151.26;9194.96;9205.21;9268.79;9290.84;9578.51
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",89,12091.29,11394.55,2184.0,18750,102530816,"ok (async cancel n=3)",11394.55;11443.00;11730.22;11738.82;11764.81;11822.80;11893.20;11958.86;11963.95;11978.99;11982.74;12025.34;12091.29;12108.50;12119.79;12226.53;12254.97;12255.97;12276.68;12522.36;12575.14;12641.62;12670.12;12741.46
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",58,18801.91,17341.15,4464.0,22708,102530816,"ok (async cancel n=5)",17341.15;17425.56;17576.78;18012.75;18024.96;18104.35;18152.48;18258.98;18407.15;18421.52;18460.76;18745.51;18801.91;18819.41;18951.95;18988.96;19307.02;19590.43;19624.82;19839.17;19948.10;20095.91;20133.98;20379.76
```

<!-- run.sh: pass 3 of 3; waited 0s for 1-min load < 8 (saw 5.97); uptime before: 3:07  up 239 days,  9:08, 2 users, load averages: 5.97 8.03 7.09; uptime after: 3:08  up 239 days,  9:09, 2 users, load averages: 6.60 7.66 7.02; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
