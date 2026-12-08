## Unity 7000.0.0a23 player, CoreCLR

- Runtime: .NET 10.0.10-dev; scripting backend CoreCLR; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend CoreCLR; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: GC.GetAllocatedBytesForCurrentThread
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 657583 ns, sample 2: 7042 ns, sample 3: 3666 ns, median of samples 11-40: 2709 ns (S5 shape at d = 4, caught by the calling frame; S5 and its caller were compiled with RuntimeHelpers.PrepareMethod before sample 1)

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
| S1 | 1 | success, plain int return | 1048576 | 0.8 | 0.7 | 0 | 39417 | first of ok d=1 |
| S1 | 4 | success, plain int return | 374601 | 3.1 | 2.8 | 0 | 166 | first of ok d=4 |
| S1 | 16 | success, plain int return | 84232 | 13.1 | 12.0 | 0 | 209 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 1048576 | 1.0 | 1.0 | 0 | 215250 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 154403 | 6.8 | 6.4 | 0 | 125 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 25458 | 45.4 | 41.5 | 0 | 291 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 879306 | 1.3 | 1.1 | 0 | 172542 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 289532 | 3.8 | 3.4 | 0 | 83 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 43299 | 25.1 | 22.5 | 0 | 125 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 581860 | 1.9 | 1.8 | 0 | 114000 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 150191 | 7.5 | 6.7 | 0 | 125 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 37941 | 29.7 | 26.8 | 0 | 84 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 428 | 2371.4 | 2196.0 | 296 | 190375 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 374 | 2947.5 | 2845.4 | 760 | 7709 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 222 | 4886.5 | 4583.5 | 2376 | 7500 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 231 | 4607.6 | 4332.5 | 296 | 287208 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 89 | 12357.7 | 11480.6 | 760 | 14167 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 27 | 43018.1 | 40107.3 | 2376 | 56792 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 466 | 2213.9 | 2121.3 | 176 | 171000 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 418 | 2822.6 | 2607.4 | 640 | 5875 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 238 | 4628.9 | 4300.4 | 2256 | 7916 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 434 | 2435.2 | 2275.6 | 296 | 195334 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 354 | 3127.9 | 2867.6 | 760 | 5875 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 196 | 5593.2 | 5299.3 | 2376 | 8042 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 489 | 2356.6 | 2236.2 | 296 | 130792 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 220 | 4805.1 | 4567.9 | 2376 | 17458 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 31906 | 42.3 | 40.3 | 352 | 71417 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 14350 | 81.2 | 77.6 | 1120 | 41 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 126033 | 8.5 | 8.2 | 0 | 316541 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 83890 | 13.1 | 12.7 | 0 | 125 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 47259 | 22.4 | 21.6 | 0 | 292 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 20697 | 52.8 | 51.4 | 0 | 247500 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 14238 | 81.6 | 74.4 | 0 | 292 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 8075 | 135.7 | 128.7 | 0 | 1833 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 145 | 7340.2 | 6871.5 | 960 | 187417 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 103 | 9773.7 | 9022.9 | 1288 | 16000 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 69 | 14669.1 | 13797.2 | 1944 | 18875 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 139 | 7337.0 | 6968.9 | 656 | 119417 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 113 | 10249.7 | 9164.0 | 832 | 13500 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 71 | 14513.5 | 13889.2 | 1184 | 21375 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 48143 | 24.7 | 23.9 | 48 | 1778000 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 31663 | 34.0 | 32.4 | 48 | 209 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 21375 | 49.5 | 47.2 | 48 | 209 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 8956 | 117.3 | 111.0 | 152 | 709750 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 7787 | 149.2 | 143.5 | 152 | 1917 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 5043 | 217.2 | 211.0 | 152 | 1916 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 67934 | 15.5 | 15.0 | 0 | 94917 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 42120 | 24.7 | 23.1 | 0 | 83 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 24425 | 42.5 | 40.1 | 0 | 84 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 138 | 7564.4 | 7117.7 | 1176 | 138792 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 111 | 10303.2 | 9279.0 | 2112 | 15417 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 66 | 15405.0 | 13806.3 | 3392 | 17125 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 77577 | 18.1 | 17.2 | 143 | 465750 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 50694 | 27.4 | 26.4 | 215 | 334 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 28874 | 45.5 | 44.3 | 358 | 166 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 136 | 7865.4 | 7440.7 | 1680 | 149625 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 103 | 10615.8 | 9926.5 | 2784 | 16375 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 71 | 16069.1 | 14683.2 | 5464 | 19125 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 136 | 7772.9 | 7111.4 | 1640 | 558667 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 91 | 10644.3 | 10034.2 | 2808 | 15541 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 64 | 16462.0 | 15759.8 | 4552 | 24417 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 2242 | 453.0 | 444.9 | 0 | 2501375 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 1408 | 707.0 | 679.0 | 0 | 3167 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 856 | 1193.5 | 1153.6 | 0 | 10333 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 123 | 8711.6 | 8188.4 | 1280 | 275334 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 86 | 12123.2 | 11630.0 | 2184 | 14000 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 56 | 18261.1 | 16982.7 | 4464 | 21791 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",1048576,0.76,0.71,0.0,39417,131328,"first of ok d=1",0.71;0.71;0.72;0.72;0.73;0.73;0.73;0.74;0.75;0.75;0.75;0.75;0.76;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.77;0.78;0.78
sync,S1,4,"success, plain int return",374601,3.08,2.79,0.0,166,132864,"first of ok d=4",2.79;2.83;2.84;2.85;2.85;2.85;2.87;2.87;2.88;2.88;2.94;2.97;3.08;3.08;3.08;3.08;3.08;3.09;3.09;3.09;3.09;3.11;3.11;3.13
sync,S1,16,"success, plain int return",84232,13.13,11.97,0.0,209,139008,"first of ok d=16",11.97;12.05;12.06;12.19;12.22;12.24;12.26;12.26;12.27;12.33;12.45;12.51;13.13;13.14;13.29;13.30;13.33;13.34;13.39;13.39;13.41;13.41;13.41;13.44
sync,S2,1,"success, struct result checked per level",1048576,1.02,0.96,0.0,215250,131328,"ok (ok d=1)",0.96;0.96;0.98;0.98;0.98;0.99;0.99;1.00;1.01;1.01;1.01;1.01;1.02;1.02;1.02;1.02;1.03;1.03;1.03;1.03;1.03;1.03;1.03;1.04
sync,S2,4,"success, struct result checked per level",154403,6.84,6.38,0.0,125,132864,"ok (ok d=4)",6.38;6.41;6.53;6.55;6.58;6.62;6.64;6.67;6.68;6.69;6.76;6.84;6.84;6.84;6.84;6.85;6.87;6.87;6.88;6.88;6.91;6.95;7.09;7.28
sync,S2,16,"success, struct result checked per level",25458,45.36,41.47,0.0,291,139008,"ok (ok d=16)",41.47;41.69;41.93;42.97;43.09;43.37;43.86;44.09;44.35;44.76;45.02;45.29;45.36;45.36;45.38;45.38;45.40;45.45;45.46;45.46;45.49;45.52;45.95;45.97
sync,S3,1,"success, try/catch per level, nothing thrown",879306,1.26,1.14,0.0,172542,131328,"ok (ok d=1)",1.14;1.16;1.17;1.17;1.18;1.18;1.18;1.18;1.18;1.18;1.19;1.20;1.26;1.26;1.27;1.28;1.28;1.29;1.29;1.29;1.29;1.29;1.29;1.30
sync,S3,4,"success, try/catch per level, nothing thrown",289532,3.78,3.44,0.0,83,132864,"ok (ok d=4)",3.44;3.45;3.46;3.51;3.51;3.51;3.53;3.53;3.54;3.57;3.63;3.74;3.78;3.79;3.80;3.80;3.81;3.81;3.81;3.81;3.82;3.83;3.83;3.84
sync,S3,16,"success, try/catch per level, nothing thrown",43299,25.09,22.49,0.0,125,139008,"ok (ok d=16)",22.49;22.56;22.94;22.98;23.06;23.07;23.11;23.30;23.58;23.75;23.86;23.87;25.09;25.18;25.24;25.31;25.32;25.33;25.34;25.38;25.40;25.41;25.43;25.51
sync,S4,1,"failure as struct result, checked per level",581860,1.94,1.80,0.0,114000,51330816,"first of fail d=1",1.80;1.81;1.81;1.81;1.82;1.82;1.83;1.84;1.84;1.85;1.90;1.90;1.94;1.94;1.94;1.94;1.94;1.94;1.95;1.95;1.96;1.96;1.96;1.97
sync,S4,4,"failure as struct result, checked per level",150191,7.51,6.73,0.0,125,51330816,"first of fail d=4",6.73;6.80;6.82;6.83;6.83;6.87;6.89;6.91;6.91;6.93;6.96;7.07;7.51;7.51;7.51;7.52;7.52;7.52;7.57;7.57;7.58;7.59;7.59;7.59
sync,S4,16,"failure as struct result, checked per level",37941,29.66,26.77,0.0,84,51330816,"first of fail d=16",26.77;27.01;27.12;27.20;27.61;27.63;27.87;27.90;28.06;28.26;28.65;28.75;29.66;29.69;29.69;29.80;29.92;29.92;29.98;30.06;30.06;30.07;30.17;30.25
sync,S5,1,"throw new, caught once at the top",428,2371.40,2196.04,296.0,190375,51330816,"ok (fail d=1)",2196.04;2251.36;2261.82;2284.82;2290.38;2298.82;2314.74;2337.73;2349.24;2357.79;2363.31;2368.47;2371.40;2385.33;2385.99;2406.38;2410.68;2426.67;2427.92;2436.02;2485.48;2564.39;2569.81;2960.69
sync,S5,4,"throw new, caught once at the top",374,2947.51,2845.36,760.0,7709,51330816,"ok (fail d=4)",2845.36;2848.43;2856.48;2863.75;2866.31;2869.19;2874.28;2876.14;2890.03;2901.67;2919.38;2934.39;2947.51;2960.53;2995.53;3001.99;3044.29;3083.56;3088.72;3091.48;3120.59;3129.69;3135.28;3204.46
sync,S5,16,"throw new, caught once at the top",222,4886.52,4583.47,2376.0,7500,51330816,"ok (fail d=16)",4583.47;4665.52;4709.41;4720.70;4723.25;4784.93;4809.68;4811.00;4822.87;4829.65;4877.04;4878.14;4886.52;4908.20;4911.81;4928.21;4931.96;4956.43;5000.94;5035.59;5044.48;5070.97;5079.02;5150.06
sync,S6,1,"throw new, catch + throw; per level",231,4607.59,4332.54,296.0,287208,563330816,"first of fail+handlers d=1",4332.54;4371.55;4409.32;4433.40;4443.00;4446.34;4451.43;4451.50;4467.31;4491.72;4551.18;4605.97;4607.59;4632.06;4649.69;4657.02;4695.08;4749.17;4774.22;4799.92;4806.37;4828.91;4834.75;4989.67
sync,S6,4,"throw new, catch + throw; per level",89,12357.68,11480.63,760.0,14167,2099330816,"first of fail+handlers d=4",11480.63;11518.26;11605.86;11620.49;11674.04;11686.56;11782.83;11957.51;12040.03;12137.82;12209.80;12234.96;12357.68;12432.88;12436.15;12452.01;12465.82;12468.57;12485.84;12535.40;12565.60;12585.85;12691.54;12946.98
sync,S6,16,"throw new, catch + throw; per level",27,43018.14,40107.25,2376.0,56792,8243330816,"first of fail+handlers d=16",40107.25;40208.14;40480.70;40841.63;40910.69;41450.23;41557.49;41802.85;42165.31;42674.00;42704.87;42760.42;43018.14;43027.97;43242.09;43263.88;43271.03;43349.35;43434.80;43523.74;43713.54;43721.06;44123.85;44643.71
sync,S7,1,"throw a pre-allocated instance, caught at the top",466,2213.94,2121.32,176.0,171000,51330816,"ok (fail d=1)",2121.32;2128.50;2137.67;2149.81;2153.45;2173.41;2189.97;2197.17;2197.34;2197.84;2205.49;2212.77;2213.94;2225.18;2237.72;2239.90;2306.77;2355.74;2376.42;2392.63;2398.75;2410.34;2424.77;2425.65
sync,S7,4,"throw a pre-allocated instance, caught at the top",418,2822.56,2607.38,640.0,5875,51330816,"ok (fail d=4)",2607.38;2615.94;2623.17;2714.61;2714.87;2735.92;2764.90;2769.54;2771.74;2801.11;2801.37;2812.67;2822.56;2824.42;2824.84;2824.92;2834.70;2839.09;2857.88;2860.93;2870.80;2871.75;2941.28;2958.79
sync,S7,16,"throw a pre-allocated instance, caught at the top",238,4628.92,4300.42,2256.0,7916,51330816,"ok (fail d=16)",4300.42;4352.66;4380.93;4408.11;4436.45;4464.35;4484.90;4489.17;4502.43;4513.66;4564.12;4570.18;4628.92;4640.27;4642.46;4660.76;4678.40;4678.64;4692.64;4698.73;4708.40;4711.86;4764.57;4806.96
sync,S8,1,"throw new, try/finally per level",434,2435.24,2275.65,296.0,195334,563330816,"ok (fail+handlers d=1)",2275.65;2280.75;2328.35;2343.39;2349.87;2371.65;2381.12;2387.55;2395.11;2415.02;2421.66;2424.92;2435.24;2440.80;2445.47;2445.96;2450.33;2461.53;2475.25;2503.42;2513.27;2518.32;2534.31;2538.57
sync,S8,4,"throw new, try/finally per level",354,3127.94,2867.64,760.0,5875,2099330816,"ok (fail+handlers d=4)",2867.64;2921.14;2972.25;2984.16;2997.00;3051.33;3067.72;3069.59;3094.74;3096.03;3098.43;3117.06;3127.94;3154.63;3157.56;3182.13;3192.49;3192.59;3208.11;3217.15;3225.90;3233.40;3272.33;3311.25
sync,S8,16,"throw new, try/finally per level",196,5593.25,5299.35,2376.0,8042,8243330816,"ok (fail+handlers d=16)",5299.35;5302.43;5307.42;5309.55;5393.76;5402.66;5432.00;5471.06;5508.02;5511.59;5524.05;5562.45;5593.25;5598.72;5603.58;5671.34;5693.51;5711.58;5712.35;5736.21;5764.85;5769.18;5842.82;5846.86
sync,S5b,1,"S5 with 64 extra frames below the catching frame",489,2356.63,2236.24,296.0,130792,51330816,"ok (fail d=1)",2236.24;2239.93;2240.57;2241.47;2244.37;2251.26;2272.30;2287.34;2299.68;2303.05;2303.05;2349.60;2356.63;2368.56;2377.29;2403.14;2437.92;2449.22;2450.89;2460.47;2461.27;2470.50;2476.82;2482.48
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",220,4805.09,4567.87,2376.0,17458,51330816,"ok (fail d=16)",4567.87;4631.27;4678.81;4690.91;4700.40;4703.57;4727.01;4740.27;4754.21;4783.86;4795.76;4801.70;4805.09;4825.31;4829.28;4830.26;4849.10;4889.13;4920.03;4927.82;4933.62;4934.02;4941.36;4981.13
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",31906,42.25,40.31,352.0,71417,51330816,"first of capture",40.31;40.54;40.69;41.11;41.24;41.25;41.43;41.47;41.47;41.56;41.90;42.07;42.25;42.36;42.53;42.60;42.81;43.18;43.74;43.82;44.61;45.67;45.76;49.12
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",14350,81.19,77.62,1120.0,41,51330816,"ok (capture)",77.62;77.67;78.46;78.97;79.64;79.75;79.75;80.36;80.46;80.59;80.82;80.94;81.19;81.25;81.77;81.79;81.98;82.83;83.19;83.68;83.86;84.20;84.24;84.66
UniTask,A1,2,"success, completed synchronously",126033,8.54,8.25,0.0,316541,131840,"first of async ok n=2",8.25;8.30;8.34;8.35;8.39;8.40;8.41;8.46;8.50;8.50;8.51;8.52;8.54;8.63;8.68;8.70;8.74;8.76;8.76;8.77;8.78;8.78;8.83;8.87
UniTask,A1,3,"success, completed synchronously",83890,13.12,12.67,0.0,125,132352,"first of async ok n=3",12.67;12.72;12.74;12.75;12.77;12.83;12.87;12.87;12.88;12.93;12.98;13.08;13.12;13.21;13.25;13.26;13.26;13.38;13.39;13.39;13.40;13.42;13.43;13.47
UniTask,A1,5,"success, completed synchronously",47259,22.37,21.60,0.0,292,133376,"first of async ok n=5",21.60;21.66;21.76;21.88;21.98;22.01;22.08;22.08;22.09;22.22;22.26;22.30;22.37;22.38;22.76;22.88;22.96;23.04;23.07;23.10;23.13;23.20;23.28;23.40
UniTask,A2,2,"success, innermost suspends once (Gate)",20697,52.83,51.36,0.0,247500,131840,"ok (async ok n=2)",51.36;51.84;51.94;51.94;52.12;52.47;52.47;52.55;52.56;52.66;52.69;52.72;52.83;52.86;52.93;53.03;53.12;53.12;53.26;53.37;53.71;53.91;53.92;54.19
UniTask,A2,3,"success, innermost suspends once (Gate)",14238,81.60,74.36,0.0,292,132352,"ok (async ok n=3)",74.36;74.96;75.07;75.30;75.83;75.99;76.01;76.04;76.51;76.70;77.18;77.86;81.60;83.24;88.53;89.08;89.61;89.76;89.79;90.07;90.59;91.38;91.50;92.16
UniTask,A2,5,"success, innermost suspends once (Gate)",8075,135.68,128.75,0.0,1833,133376,"ok (async ok n=5)",128.75;129.06;129.49;130.02;131.77;132.95;133.72;133.87;134.13;134.26;134.51;134.97;135.68;135.82;136.50;140.00;148.73;148.86;148.98;149.53;150.04;151.13;151.58;152.67
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",145,7340.23,6871.52,960.0,187417,102530816,"first of async cancel n=2",6871.52;6920.55;7000.79;7033.33;7160.42;7163.76;7183.48;7293.07;7296.23;7297.38;7304.99;7319.68;7340.23;7354.96;7373.81;7411.24;7419.61;7456.11;7468.36;7476.51;7562.03;7649.71;7722.95;7897.13
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",103,9773.71,9022.91,1288.0,16000,102530816,"first of async cancel n=3",9022.91;9127.68;9174.15;9175.16;9184.52;9229.72;9272.20;9421.37;9644.57;9671.73;9698.77;9738.12;9773.71;9775.89;9844.96;9855.02;9899.57;9945.29;9960.61;9988.47;9992.87;10061.44;10224.92;10353.51
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",69,14669.08,13797.18,1944.0,18875,102530816,"first of async cancel n=5",13797.18;13975.24;13986.95;13990.94;14088.54;14146.81;14191.72;14483.92;14517.59;14542.42;14648.10;14658.06;14669.08;14706.15;14730.90;14756.26;14834.32;14841.56;14875.22;14929.35;15014.42;15103.26;15496.83;15550.57
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",139,7336.97,6968.94,656.0,119417,102530816,"ok (async cancel n=2)",6968.94;7068.04;7121.29;7126.80;7166.59;7278.78;7299.31;7311.86;7317.60;7330.19;7333.56;7333.93;7336.97;7377.51;7405.99;7487.79;7508.84;7606.71;7629.83;7632.49;7665.13;7710.62;7775.22;7838.35
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",113,10249.72,9163.99,832.0,13500,102530816,"ok (async cancel n=3)",9163.99;9369.42;9377.17;9458.20;9632.38;9702.57;9711.65;9839.56;9905.33;10039.18;10147.03;10211.05;10249.72;10290.56;10391.87;10393.94;10403.07;10420.54;10435.70;10559.23;10576.88;10763.69;10880.35;11071.67
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",71,14513.50,13889.16,1184.0,21375,102530816,"ok (async cancel n=5)",13889.16;13941.98;13977.77;14107.10;14118.99;14137.18;14174.00;14256.16;14258.95;14260.27;14389.96;14439.63;14513.50;14525.08;14551.50;14819.62;14865.90;14950.70;15023.99;15106.51;15396.35;15412.12;15662.05;16081.20
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",48143,24.71,23.85,48.0,1778000,102530816,"ok (async cancel n=2)",23.85;24.08;24.12;24.22;24.26;24.29;24.30;24.52;24.55;24.56;24.59;24.70;24.71;24.79;24.87;24.88;25.01;25.12;25.21;25.37;25.38;25.42;25.64;25.71
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",31663,34.03,32.38,48.0,209,102530816,"ok (async cancel n=3)",32.38;33.38;33.42;33.51;33.67;33.70;33.81;33.85;33.94;33.96;34.00;34.01;34.03;34.12;34.14;34.44;34.69;34.71;34.72;34.96;35.50;35.71;35.97;37.25
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",21375,49.55,47.16,48.0,209,102530816,"ok (async cancel n=5)",47.16;48.14;48.33;48.40;48.41;48.45;48.92;49.03;49.06;49.11;49.30;49.50;49.55;49.80;50.12;50.64;50.66;50.78;51.36;51.90;54.17;56.14;58.96;64.67
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",8956,117.28,111.00,152.0,709750,102530816,"ok (async cancel n=2)",111.00;113.08;113.69;113.81;113.86;114.04;114.76;115.02;115.05;115.09;115.15;117.24;117.28;117.34;117.63;117.81;118.31;119.25;119.28;120.01;120.35;121.04;121.67;125.73
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",7787,149.19,143.51,152.0,1917,102530816,"ok (async cancel n=3)",143.51;145.13;145.54;146.10;146.60;146.63;147.26;147.43;148.34;148.42;148.93;149.05;149.19;149.54;149.74;149.76;150.07;150.18;150.95;152.01;152.46;153.11;154.95;155.50
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",5043,217.17,211.00,152.0,1916,102530816,"ok (async cancel n=5)",211.00;211.38;211.40;212.68;213.12;213.34;213.41;214.98;215.06;215.26;215.53;216.86;217.17;217.37;217.95;218.17;218.37;218.80;218.89;219.22;220.70;220.76;221.90;226.63
UniTask,A6v,2,"failure as struct result, synchronous",67934,15.55,15.02,0.0,94917,51330816,"first of async fail n=2",15.02;15.09;15.19;15.22;15.23;15.29;15.39;15.46;15.48;15.50;15.51;15.52;15.55;15.56;15.58;15.62;15.65;15.66;15.74;15.83;15.83;15.90;15.96;16.04
UniTask,A6v,3,"failure as struct result, synchronous",42120,24.73,23.11,0.0,83,51330816,"first of async fail n=3",23.11;23.68;24.07;24.20;24.26;24.30;24.44;24.48;24.62;24.64;24.69;24.71;24.73;24.74;24.83;24.87;24.90;24.92;24.95;25.12;25.43;25.49;25.66;25.94
UniTask,A6v,5,"failure as struct result, synchronous",24425,42.54,40.13,0.0,84,51330816,"first of async fail n=5",40.13;41.15;41.38;41.51;41.54;41.61;41.62;41.81;42.09;42.18;42.43;42.49;42.54;42.95;43.02;43.10;43.11;43.57;43.63;43.72;43.73;44.03;44.35;44.65
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",138,7564.39,7117.72,1176.0,138792,51330816,"ok (async fail n=2)",7117.72;7139.64;7140.29;7193.73;7258.79;7271.33;7275.85;7294.23;7309.71;7316.69;7445.65;7458.94;7564.39;7596.85;7601.75;7615.87;7670.71;7760.38;7791.86;7795.97;7962.94;7982.07;7982.56;8070.69
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",111,10303.16,9278.95,2112.0,15417,51330816,"ok (async fail n=3)",9278.95;9714.29;9791.29;9866.51;9997.84;10012.39;10066.16;10159.58;10173.19;10189.47;10228.27;10273.32;10303.16;10313.91;10323.62;10326.30;10339.81;10384.06;10414.51;10456.08;10689.80;10909.49;10949.04;10951.86
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",66,15404.99,13806.27,3392.0,17125,51330816,"ok (async fail n=5)",13806.27;14003.24;14213.46;14315.90;14322.37;14341.38;14412.56;14652.85;14995.74;14997.79;15294.19;15403.49;15404.99;15520.44;15542.93;15545.62;15564.63;15634.63;15650.96;15868.92;16000.39;16148.04;16212.99;16824.33
Task,A1,2,"success, completed synchronously",77577,18.06,17.20,142.9,465750,131840,"ok (async ok n=2)",17.20;17.44;17.54;17.63;17.70;17.74;17.80;17.85;17.87;17.88;17.92;17.92;18.06;18.06;18.07;18.09;18.11;18.14;18.20;18.28;18.34;18.36;18.44;18.64
Task,A1,3,"success, completed synchronously",50694,27.40,26.40,214.5,334,132352,"ok (async ok n=3)",26.40;26.55;26.60;26.65;26.84;26.93;27.02;27.12;27.15;27.17;27.28;27.31;27.40;27.45;27.53;27.56;27.59;27.62;27.62;27.91;28.47;28.56;28.66;29.44
Task,A1,5,"success, completed synchronously",28874,45.52,44.32,357.9,166,133376,"ok (async ok n=5)",44.32;44.54;44.60;44.63;44.63;44.94;44.95;45.18;45.36;45.40;45.44;45.51;45.52;45.76;45.77;45.81;45.82;45.84;45.95;46.29;46.65;47.08;47.20;47.63
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",136,7865.39,7440.68,1680.0,149625,102530816,"ok (async cancel n=2)",7440.68;7658.66;7695.39;7713.43;7716.99;7742.80;7748.66;7766.28;7795.57;7811.35;7850.07;7863.51;7865.39;7868.64;7886.99;7890.93;7894.22;7922.83;7927.69;7969.94;7979.90;8256.43;8404.83;10677.05
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",103,10615.84,9926.48,2784.0,16375,102530816,"ok (async cancel n=3)",9926.48;10059.82;10101.54;10306.38;10352.95;10495.80;10532.16;10539.90;10557.70;10573.32;10589.00;10613.12;10615.84;10635.17;10660.75;10665.00;10683.05;10723.96;10744.03;10880.56;10923.79;11095.06;11204.03;11317.51
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",71,16069.10,14683.24,5464.0,19125,102530816,"ok (async cancel n=5)",14683.24;14938.82;15556.78;15598.74;15663.80;15669.97;15675.10;15678.48;15776.78;15888.93;15896.20;15924.29;16069.10;16161.75;16167.99;16241.27;16388.64;16644.58;16751.32;16796.29;16809.27;16882.55;16951.07;16965.45
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",136,7772.94,7111.37,1640.0,558667,51330816,"ok (async fail n=2)",7111.37;7177.81;7264.36;7311.35;7314.57;7420.88;7586.36;7606.43;7644.72;7680.53;7757.51;7758.46;7772.94;7812.69;7859.49;7879.98;7918.50;7925.82;8023.09;8196.61;8216.57;8231.08;8273.48;8306.95
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",91,10644.34,10034.17,2808.0,15541,51330816,"ok (async fail n=3)",10034.17;10107.20;10180.00;10399.27;10486.09;10495.25;10513.45;10535.43;10570.86;10603.71;10614.18;10616.24;10644.34;10647.95;10855.14;10874.60;10977.05;11248.68;11270.66;11372.25;11534.11;11625.63;11679.03;11924.28
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",64,16461.99,15759.85,4552.0,24417,51330816,"ok (async fail n=5)",15759.85;15760.25;15783.45;15881.35;15971.52;16055.99;16089.52;16098.96;16252.85;16287.43;16313.07;16427.33;16461.99;16472.82;16485.92;16687.91;16711.91;17045.33;17092.86;17345.30;17415.04;17527.67;17573.97;17703.21
Awaitable,A1,2,"success, completed synchronously",2242,453.04,444.86,0.0,2501375,131840,"ok (async ok n=2)",444.86;446.98;447.42;449.93;450.43;450.74;451.11;451.67;452.02;452.68;452.74;452.81;453.04;453.45;454.10;455.00;455.32;455.62;455.73;457.83;458.53;459.10;460.31;463.77
Awaitable,A1,3,"success, completed synchronously",1408,706.97,678.97,0.0,3167,132352,"ok (async ok n=3)",678.97;680.62;681.24;682.75;684.16;684.58;687.28;688.05;688.61;689.83;690.31;692.01;706.97;707.50;712.21;712.22;713.92;715.53;716.24;716.87;717.46;721.34;722.62;764.02
Awaitable,A1,5,"success, completed synchronously",856,1193.49,1153.57,0.0,10333,133376,"ok (async ok n=5)",1153.57;1178.39;1178.78;1178.82;1178.89;1179.55;1179.65;1182.57;1189.06;1189.08;1190.83;1192.33;1193.49;1193.60;1196.51;1197.62;1198.94;1200.36;1200.96;1204.13;1204.64;1205.01;1216.85;1217.72
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",123,8711.64,8188.39,1280.0,275334,102530816,"ok (async cancel n=2)",8188.39;8260.59;8295.10;8308.35;8310.51;8343.58;8457.53;8570.54;8590.62;8666.71;8683.69;8688.30;8711.64;8758.26;8781.55;8790.27;8803.99;8807.08;8815.59;8896.13;8898.21;8904.47;9059.24;9146.94
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",86,12123.18,11629.97,2184.0,14000,102530816,"ok (async cancel n=3)",11629.97;11813.71;11835.33;11950.64;11996.97;12009.99;12066.80;12075.82;12089.27;12090.24;12091.69;12120.82;12123.18;12146.44;12151.47;12253.39;12276.53;12362.52;12398.19;12466.39;12467.30;12558.56;12696.89;13434.23
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",56,18261.07,16982.71,4464.0,21791,102530816,"ok (async cancel n=5)",16982.71;17196.61;17283.29;17300.87;17397.51;17464.75;17650.58;17654.49;17829.98;17894.53;17987.82;18142.30;18261.07;18281.15;18311.20;18327.66;18403.65;18435.36;18443.17;18532.65;18686.29;18777.62;19148.71;19355.93
```

<!-- run.sh: pass 1 of 3; waited 0s for 1-min load < 8 (saw 4.86); uptime before: 2:55  up 239 days,  8:56, 2 users, load averages: 4.86 4.80 5.67; uptime after: 2:56  up 239 days,  8:57, 2 users, load averages: 4.90 4.75 5.58; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
