## Unity 6000.0.85f2 player, Mono

- Runtime: Mono 6.13.0 (explicit/31fc4219); scripting backend Mono; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend Mono2x; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 85900 ns, sample 2: 3200 ns, sample 3: 2100 ns, median of samples 11-40: 1800 ns (S5 shape at d = 4, caught by the calling frame; S5 and its caller were compiled with RuntimeHelpers.PrepareMethod before sample 1)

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


### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| S1 | 1 | success, plain int return | 668485 | 1.6 | 1.4 | 0 | 36400 | first of ok d=1 |
| S1 | 4 | success, plain int return | 220231 | 4.8 | 4.6 | 0 | 2000 | first of ok d=4 |
| S1 | 16 | success, plain int return | 61027 | 17.8 | 16.9 | 0 | 400 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 220902 | 4.5 | 4.2 | 0 | 171900 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 52961 | 21.0 | 19.7 | 0 | 3600 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 9097 | 111.6 | 106.7 | 0 | 500 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 662534 | 1.6 | 1.6 | 0 | 132900 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 180658 | 5.9 | 5.6 | 0 | 400 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 34252 | 30.8 | 29.4 | 0 | 400 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 224274 | 4.4 | 4.2 | 0 | 70300 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 89468 | 12.2 | 11.6 | 0 | 300 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 18766 | 56.1 | 53.9 | 0 | 300 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 863 | 1283.9 | 1205.9 | 356 | 120300 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 416 | 2539.6 | 2462.2 | 420 | 4500 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 147 | 7407.9 | 7135.0 | 704 | 19600 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 531 | 1954.8 | 1868.1 | 418 | 120900 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 176 | 6055.3 | 5762.9 | 829 | 12500 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 32 | 34302.7 | 31730.9 | 4792 | 37100 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 1089 | 1043.2 | 974.6 | 97 | 95200 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 442 | 2416.9 | 2086.7 | 163 | 4200 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 133 | 7422.9 | 6655.6 | 450 | 9200 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 817 | 1336.0 | 1237.3 | 355 | 168100 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 433 | 2562.7 | 2408.0 | 420 | 4200 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 148 | 7469.1 | 6914.4 | 706 | 9200 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 787 | 1285.1 | 1227.6 | 355 | 73800 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 134 | 7339.2 | 6852.9 | 703 | 21300 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 227 | 4303.4 | 4164.6 | 2323 | 94300 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 77 | 15003.4 | 14334.9 | 7464 | 13000 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 29187 | 38.3 | 36.6 | 0 | 323500 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 18453 | 55.0 | 53.3 | 0 | 700 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 11545 | 91.4 | 87.3 | 0 | 1700 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 3606 | 283.0 | 270.9 | 0 | 294400 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 2142 | 401.2 | 379.8 | 0 | 1200 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 1476 | 650.3 | 621.8 | 0 | 3700 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 220 | 4433.6 | 4291.1 | 1130 | 85900 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 169 | 5882.3 | 5261.9 | 1488 | 6800 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 135 | 8324.1 | 7898.2 | 2194 | 9900 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 291 | 3831.4 | 3583.6 | 514 | 64500 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 197 | 5137.2 | 4879.6 | 608 | 7200 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 141 | 7859.1 | 7542.1 | 799 | 9200 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 6674 | 164.8 | 158.6 | 64 | 1130500 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 6039 | 193.7 | 184.8 | 64 | 700 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 4195 | 245.8 | 235.7 | 64 | 800 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 1616 | 580.1 | 532.6 | 258 | 678000 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 1364 | 744.5 | 704.9 | 258 | 2500 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 1005 | 1064.5 | 988.1 | 257 | 2400 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 16893 | 65.2 | 62.5 | 0 | 47300 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 11917 | 93.7 | 88.4 | 0 | 600 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 7272 | 148.4 | 143.2 | 0 | 2300 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 100 | 9295.1 | 8694.5 | 2342 | 116200 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 79 | 13561.9 | 12782.4 | 3561 | 14500 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 51 | 22226.5 | 21404.4 | 6024 | 22700 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 3996 | 284.5 | 274.4 | 193 | 437800 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 2558 | 435.0 | 415.6 | 290 | 800 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1550 | 711.0 | 675.3 | 484 | 1100 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 71 | 14363.2 | 13896.0 | 3234 | 97300 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 51 | 21322.5 | 20408.8 | 4808 | 21700 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 31 | 35311.7 | 33609.3 | 8000 | 30400 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 72 | 13180.9 | 12458.5 | 3225 | 864500 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 53 | 20436.8 | 19327.6 | 4940 | 20800 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 33 | 34338.3 | 33070.8 | 8444 | 39400 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 1210 | 874.2 | 826.7 | 0 | 3390100 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 803 | 1351.4 | 1296.1 | 0 | 5800 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 462 | 2283.9 | 2204.6 | 0 | 5500 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 74 | 14447.6 | 13812.8 | 2989 | 229800 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 53 | 22284.4 | 21455.0 | 4736 | 22800 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 28 | 38338.8 | 36774.6 | 8200 | 32800 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",668485,1.58,1.40,0.0,36400,131328,"first of ok d=1",1.40;1.40;1.40;1.41;1.42;1.43;1.44;1.44;1.45;1.46;1.47;1.56;1.58;1.59;1.61;1.61;1.62;1.67;1.67;1.68;1.69;1.71;1.75;1.78
sync,S1,4,"success, plain int return",220231,4.83,4.59,0.0,2000,132864,"first of ok d=4",4.59;4.66;4.67;4.69;4.69;4.70;4.72;4.73;4.74;4.78;4.79;4.79;4.83;4.83;4.86;4.91;4.92;4.92;4.92;4.94;4.96;4.96;4.98;4.99
sync,S1,16,"success, plain int return",61027,17.76,16.90,0.0,400,139008,"first of ok d=16",16.90;17.20;17.24;17.28;17.28;17.31;17.35;17.45;17.63;17.65;17.65;17.66;17.76;17.77;17.80;17.85;17.88;17.94;18.02;18.02;18.03;18.05;18.30;19.28
sync,S2,1,"success, struct result checked per level",220902,4.48,4.21,0.0,171900,131328,"ok (ok d=1)",4.21;4.27;4.27;4.33;4.33;4.35;4.35;4.36;4.36;4.41;4.42;4.48;4.48;4.60;4.62;4.65;4.67;4.75;4.76;4.79;4.79;4.80;4.83;4.95
sync,S2,4,"success, struct result checked per level",52961,21.00,19.66,0.0,3600,132864,"ok (ok d=4)",19.66;19.77;20.02;20.04;20.08;20.32;20.62;20.70;20.90;20.99;21.00;21.00;21.00;21.05;21.15;21.27;21.30;21.41;21.43;21.48;21.96;22.66;22.80;26.10
sync,S2,16,"success, struct result checked per level",9097,111.65,106.66,0.0,500,139008,"ok (ok d=16)",106.66;107.02;108.59;109.00;109.46;110.08;110.36;110.92;111.46;111.47;111.54;111.60;111.65;111.70;111.72;111.89;113.03;113.76;113.92;114.85;115.21;118.23;119.97;120.42
sync,S3,1,"success, try/catch per level, nothing thrown",662534,1.62,1.56,0.0,132900,131328,"ok (ok d=1)",1.56;1.56;1.59;1.60;1.60;1.61;1.61;1.61;1.61;1.62;1.62;1.62;1.62;1.62;1.63;1.63;1.64;1.64;1.64;1.64;1.66;1.67;1.68;1.69
sync,S3,4,"success, try/catch per level, nothing thrown",180658,5.88,5.60,0.0,400,132864,"ok (ok d=4)",5.60;5.61;5.65;5.69;5.70;5.71;5.76;5.79;5.80;5.80;5.82;5.83;5.88;5.91;5.91;5.94;5.96;5.97;6.00;6.00;6.02;6.02;6.02;6.07
sync,S3,16,"success, try/catch per level, nothing thrown",34252,30.76,29.40,0.0,400,139008,"ok (ok d=16)",29.40;29.48;29.84;29.93;29.93;29.95;30.03;30.14;30.47;30.48;30.55;30.58;30.76;30.82;30.82;30.94;30.95;30.95;30.95;31.09;31.30;31.52;31.53;32.31
sync,S4,1,"failure as struct result, checked per level",224274,4.37,4.24,0.0,70300,51330816,"first of fail d=1",4.24;4.26;4.28;4.29;4.31;4.33;4.33;4.34;4.34;4.36;4.36;4.36;4.37;4.38;4.46;4.47;4.49;4.52;4.52;4.53;4.64;4.72;4.87;4.96
sync,S4,4,"failure as struct result, checked per level",89468,12.20,11.58,0.0,300,51330816,"first of fail d=4",11.58;11.76;11.77;11.83;11.84;11.85;11.90;11.93;11.94;11.96;11.98;12.09;12.20;12.21;12.31;12.40;12.46;12.47;12.48;12.48;12.48;12.49;12.50;12.51
sync,S4,16,"failure as struct result, checked per level",18766,56.09,53.93,0.0,300,51330816,"first of fail d=16",53.93;54.16;54.36;54.39;54.49;54.71;54.77;54.85;54.93;55.07;55.32;55.67;56.09;56.16;56.19;56.20;56.23;56.32;56.48;56.50;56.58;56.60;57.83;58.96
sync,S5,1,"throw new, caught once at the top",863,1283.94,1205.90,355.7,120300,51330816,"ok (fail d=1)",1205.90;1227.85;1239.28;1244.79;1251.38;1253.09;1254.55;1259.04;1259.83;1264.35;1273.78;1282.13;1283.94;1287.04;1287.18;1290.47;1294.35;1294.66;1299.72;1300.42;1304.97;1306.27;1306.98;1324.67
sync,S5,4,"throw new, caught once at the top",416,2539.60,2462.23,419.7,4500,51330816,"ok (fail d=4)",2462.23;2466.83;2489.39;2504.03;2515.05;2516.53;2518.84;2522.99;2524.25;2526.26;2529.30;2533.26;2539.60;2540.47;2545.70;2546.57;2552.04;2556.28;2561.15;2566.14;2566.77;2570.04;2626.89;2627.67
sync,S5,16,"throw new, caught once at the top",147,7407.91,7135.03,703.6,19600,51330816,"ok (fail d=16)",7135.03;7152.04;7160.29;7216.41;7272.02;7274.32;7316.24;7333.67;7344.64;7363.52;7377.98;7401.36;7407.91;7439.71;7443.45;7451.45;7452.38;7454.00;7522.36;7531.12;7533.25;7548.98;7614.37;7686.56
sync,S6,1,"throw new, catch + throw; per level",531,1954.80,1868.13,418.0,120900,563330816,"first of fail+handlers d=1",1868.13;1886.98;1887.15;1900.24;1920.03;1922.32;1926.15;1943.13;1943.13;1946.23;1950.61;1954.05;1954.80;1956.24;1963.37;1969.35;1988.63;1990.87;1992.68;1992.70;1993.57;2008.15;2009.04;2060.03
sync,S6,4,"throw new, catch + throw; per level",176,6055.33,5762.93,829.1,12500,2099330816,"first of fail+handlers d=4",5762.93;5840.70;5877.84;5883.38;5884.66;5930.40;5945.10;5945.38;5979.62;6013.49;6035.87;6048.30;6055.33;6063.64;6067.33;6076.35;6081.25;6084.45;6091.19;6120.31;6156.96;6158.03;6206.82;6578.20
sync,S6,16,"throw new, catch + throw; per level",32,34302.73,31730.86,4792.0,37100,8243330816,"first of fail+handlers d=16",31730.86;32322.66;32504.69;32596.48;32732.81;32745.70;33357.81;33358.20;33482.81;33548.44;33780.08;33943.75;34302.73;34330.47;34371.48;34501.56;34824.61;34862.50;35448.83;36508.20;36718.75;36847.66;37121.09;37458.59
sync,S7,1,"throw a pre-allocated instance, caught at the top",1089,1043.24,974.62,96.8,95200,51330816,"ok (fail d=1)",974.62;1001.96;1003.74;1005.38;1006.38;1007.74;1007.90;1009.07;1010.37;1010.74;1030.04;1033.61;1043.24;1046.38;1050.24;1050.80;1052.41;1056.74;1057.20;1062.41;1069.02;1070.64;1099.38;1128.93
sync,S7,4,"throw a pre-allocated instance, caught at the top",442,2416.94,2086.74,162.8,4200,51330816,"ok (fail d=4)",2086.74;2101.92;2109.11;2127.46;2144.26;2149.94;2171.41;2174.35;2175.59;2176.44;2188.74;2211.31;2416.94;2427.69;2438.40;2448.50;2449.58;2476.07;2490.95;2509.87;2514.14;2525.42;2536.40;2650.17
sync,S7,16,"throw a pre-allocated instance, caught at the top",133,7422.93,6655.64,450.4,9200,51330816,"ok (fail d=16)",6655.64;6765.60;6905.55;6920.21;6925.94;6934.87;6936.65;6963.35;6978.10;6996.80;7037.12;7090.41;7422.93;7457.42;7459.87;7509.12;7510.06;7590.32;7731.58;7918.80;8044.27;8204.42;8326.50;8446.90
sync,S8,1,"throw new, try/finally per level",817,1335.95,1237.30,355.0,168100,563330816,"ok (fail+handlers d=1)",1237.30;1263.26;1269.42;1271.51;1271.89;1275.08;1313.11;1315.74;1316.57;1318.68;1332.59;1335.82;1335.95;1338.48;1340.87;1343.90;1343.93;1345.90;1353.84;1354.02;1354.16;1360.51;1367.99;1398.23
sync,S8,4,"throw new, try/finally per level",433,2562.73,2407.97,420.4,4200,2099330816,"ok (fail+handlers d=4)",2407.97;2415.50;2448.07;2461.03;2472.89;2492.78;2504.82;2505.43;2509.84;2521.97;2523.35;2529.82;2562.73;2565.53;2579.79;2612.30;2614.87;2623.59;2624.34;2624.51;2636.61;2669.37;2683.17;2686.14
sync,S8,16,"throw new, try/finally per level",148,7469.09,6914.44,705.7,9200,8243330816,"ok (fail+handlers d=16)",6914.44;7223.31;7256.42;7287.58;7330.49;7348.14;7360.73;7380.07;7412.92;7441.72;7448.99;7454.39;7469.09;7481.50;7484.63;7518.16;7557.26;7575.42;7575.59;7635.81;7649.41;7654.31;7769.17;8067.15
sync,S5b,1,"S5 with 64 extra frames below the catching frame",787,1285.07,1227.60,354.6,73800,51330816,"ok (fail d=1)",1227.60;1237.56;1244.09;1249.63;1250.76;1251.08;1260.04;1266.15;1269.47;1273.84;1275.86;1279.11;1285.07;1285.67;1287.53;1287.90;1300.59;1300.95;1303.03;1304.89;1316.57;1330.45;1340.31;1386.88
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",134,7339.18,6852.89,703.0,21300,51330816,"ok (fail d=16)",6852.89;6858.68;7020.15;7113.15;7225.65;7233.12;7241.14;7266.70;7274.35;7287.59;7289.74;7316.79;7339.18;7377.33;7385.07;7405.32;7408.68;7556.81;7577.15;7825.75;7908.21;7992.54;8051.49;8073.60
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",227,4303.41,4164.59,2323.2,94300,51330816,"first of capture",4164.59;4173.68;4181.33;4189.48;4203.30;4207.27;4218.50;4241.57;4247.69;4283.09;4289.15;4299.12;4303.41;4313.99;4319.88;4330.73;4330.89;4335.52;4396.20;4575.72;4593.06;4601.54;4605.40;4648.84
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",77,15003.41,14334.90,7463.9,13000,51330816,"ok (capture)",14334.90;14440.26;14447.08;14459.09;14487.99;14566.07;14605.03;14625.65;14641.07;14672.08;14777.76;14997.08;15003.41;15048.05;15220.62;15312.99;15369.64;15421.43;15820.62;15964.12;16152.76;16193.99;16220.62;16280.03
UniTask,A1,2,"success, completed synchronously",29187,38.25,36.55,0.0,323500,131840,"first of async ok n=2",36.55;36.68;36.95;37.19;37.27;37.57;37.73;37.86;38.02;38.12;38.14;38.23;38.25;38.44;38.48;38.71;38.72;38.77;38.90;39.11;39.30;39.34;41.06;41.23
UniTask,A1,3,"success, completed synchronously",18453,55.04,53.28,0.0,700,132352,"first of async ok n=3",53.28;53.46;54.56;54.56;54.60;54.64;54.64;54.65;54.68;54.73;55.01;55.02;55.04;55.17;55.19;55.44;55.49;55.62;55.70;55.70;55.79;55.86;56.48;57.33
UniTask,A1,5,"success, completed synchronously",11545,91.39,87.27,0.0,1700,133376,"first of async ok n=5",87.27;87.94;90.32;90.34;90.48;90.70;90.70;90.81;90.82;90.88;90.96;91.06;91.39;92.45;92.77;93.87;93.88;93.99;94.99;95.12;95.60;95.72;95.91;101.07
UniTask,A2,2,"success, innermost suspends once (Gate)",3606,282.96,270.92,0.0,294400,131840,"ok (async ok n=2)",270.92;271.11;274.47;275.75;277.44;277.51;278.14;279.65;279.81;280.86;281.61;282.72;282.96;283.37;284.76;284.83;284.96;285.09;286.19;286.56;286.62;286.95;287.54;288.54
UniTask,A2,3,"success, innermost suspends once (Gate)",2142,401.24,379.84,0.0,1200,132352,"ok (async ok n=3)",379.84;386.26;390.82;392.86;392.99;393.15;393.17;394.09;396.35;396.63;396.70;399.02;401.24;402.64;413.36;415.31;415.81;418.86;421.17;422.50;422.57;430.34;435.04;440.25
UniTask,A2,5,"success, innermost suspends once (Gate)",1476,650.30,621.85,0.0,3700,133376,"ok (async ok n=5)",621.85;624.14;627.91;636.75;637.27;637.71;638.55;638.66;640.62;640.90;641.01;643.89;650.30;651.36;652.70;658.10;659.14;665.17;665.35;665.37;667.05;673.81;674.69;685.92
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",220,4433.58,4291.08,1129.9,85900,102530816,"first of async cancel n=2",4291.08;4300.34;4330.17;4333.07;4353.86;4364.89;4381.88;4382.10;4396.59;4405.74;4413.35;4416.53;4433.58;4440.00;4506.14;4518.47;4527.56;4557.61;4600.74;4604.03;4656.31;4698.86;4750.74;4852.50
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",169,5882.32,5261.91,1487.5,6800,102530816,"first of async cancel n=3",5261.91;5463.17;5514.57;5519.67;5567.90;5586.83;5607.03;5615.83;5619.30;5621.15;5636.39;5754.96;5882.32;5935.21;6007.54;6046.15;6067.01;6098.30;6179.88;6191.86;6210.50;6212.57;6251.85;8047.12
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",135,8324.07,7898.24,2194.0,9900,102530816,"first of async cancel n=5",7898.24;7945.28;7950.37;7982.59;8119.35;8128.52;8144.54;8171.39;8229.91;8274.26;8298.33;8304.44;8324.07;8324.72;8346.94;8358.89;8360.09;8366.11;8394.07;8406.76;8424.54;8458.24;8526.48;8588.70
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",291,3831.44,3583.59,513.8,64500,102530816,"ok (async cancel n=2)",3583.59;3705.84;3731.79;3737.11;3754.94;3758.98;3786.08;3798.93;3805.46;3812.03;3812.07;3818.56;3831.44;3849.31;3855.67;3868.56;3882.30;3885.57;3936.38;3966.62;3970.92;4002.02;4006.06;4032.99
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",197,5137.25,4879.57,608.2,7200,102530816,"ok (async cancel n=3)",4879.57;4946.07;4972.46;4988.77;4995.94;5046.19;5049.49;5066.24;5068.46;5074.87;5116.37;5117.77;5137.25;5149.11;5206.47;5223.73;5266.94;5277.66;5282.61;5292.32;5314.02;5316.81;5421.89;5555.33
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",141,7859.13,7542.11,798.9,9200,102530816,"ok (async cancel n=5)",7542.11;7574.38;7628.10;7649.11;7650.35;7667.91;7680.05;7689.01;7717.02;7758.78;7789.54;7849.73;7859.13;7864.01;7871.63;7871.72;7872.96;7890.25;7938.65;7957.09;8044.15;8114.63;8221.81;8406.91
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",6674,164.84,158.57,63.8,1130500,102530816,"ok (async cancel n=2)",158.57;158.89;159.03;159.98;160.24;161.47;161.77;162.35;162.39;163.90;164.32;164.39;164.84;165.17;165.92;166.09;166.25;166.66;167.71;167.77;168.21;168.23;168.55;168.66
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",6039,193.65,184.85,63.8,700,102530816,"ok (async cancel n=3)",184.85;185.76;186.68;186.91;186.99;189.99;190.66;191.37;191.64;191.91;192.73;193.29;193.65;195.27;195.63;195.90;195.96;196.06;196.81;201.24;201.94;202.09;203.24;203.26
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",4195,245.77,235.73,63.8,800,102530816,"ok (async cancel n=5)",235.73;236.64;238.38;238.87;239.27;239.92;243.39;243.93;244.16;245.23;245.25;245.42;245.77;245.94;247.06;248.22;248.63;248.83;250.30;250.45;251.30;252.30;254.57;259.06
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",1616,580.10,532.60,258.3,678000,102530816,"ok (async cancel n=2)",532.60;543.71;548.94;553.82;556.70;556.87;557.13;557.68;562.59;566.99;568.16;571.81;580.10;581.13;583.30;584.24;585.59;590.11;591.55;593.12;594.63;599.57;600.27;602.36
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",1364,744.49,704.92,258.0,2500,102530816,"ok (async cancel n=3)",704.92;711.01;711.32;712.59;717.82;718.97;722.64;729.99;734.79;736.96;740.39;742.31;744.49;759.87;766.10;774.48;775.28;777.53;781.08;798.80;838.45;885.03;1014.89;1025.90
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",1005,1064.50,988.06,257.3,2400,102530816,"ok (async cancel n=5)",988.06;1013.89;1029.33;1034.28;1041.38;1043.68;1052.61;1053.62;1059.94;1061.72;1063.97;1064.18;1064.50;1065.52;1065.53;1072.45;1081.14;1082.57;1086.52;1088.07;1096.42;1099.07;1100.57;1106.39
UniTask,A6v,2,"failure as struct result, synchronous",16893,65.25,62.48,0.0,47300,51330816,"first of async fail n=2",62.48;62.77;63.01;63.54;64.25;64.65;64.86;64.94;64.95;65.06;65.11;65.21;65.25;65.31;65.33;65.43;65.49;65.83;66.13;66.35;66.45;66.51;66.66;68.11
UniTask,A6v,3,"failure as struct result, synchronous",11917,93.69,88.40,0.0,600,51330816,"first of async fail n=3",88.40;89.14;89.19;89.70;90.07;90.40;90.81;91.07;91.58;91.99;92.15;92.17;93.69;93.90;94.00;94.16;94.24;94.50;94.74;94.83;94.96;94.97;95.09;95.39
UniTask,A6v,5,"failure as struct result, synchronous",7272,148.43,143.16,0.0,2300,51330816,"first of async fail n=5",143.16;143.45;143.70;144.40;144.55;144.57;146.00;146.00;146.75;146.84;147.04;147.10;148.43;148.78;148.95;149.13;149.16;149.31;150.51;150.64;150.69;150.81;152.11;152.26
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",100,9295.13,8694.50,2342.4,116200,51330816,"ok (async fail n=2)",8694.50;8837.88;8918.63;8927.88;8931.13;9024.50;9123.88;9158.63;9169.38;9171.50;9193.88;9276.88;9295.13;9474.75;9680.25;9774.50;9886.88;9905.88;9984.38;10065.75;10072.00;10201.13;10259.00;10530.13
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",79,13561.87,12782.44,3561.3,14500,51330816,"ok (async fail n=3)",12782.44;12857.91;13141.61;13155.85;13160.13;13278.01;13340.66;13413.13;13439.40;13441.30;13442.56;13516.30;13561.87;13571.04;13583.39;13604.91;13671.68;13747.94;13810.76;13942.88;13981.65;14060.28;14367.25;14476.58
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",51,22226.47,21404.41,6024.0,22700,51330816,"ok (async fail n=5)",21404.41;21645.59;21653.92;21669.61;21800.00;21893.87;21937.50;21961.03;22037.01;22049.26;22169.85;22173.04;22226.47;22342.40;22383.09;22407.11;22409.07;22601.23;22661.52;22667.16;22686.76;22848.77;22868.38;22916.42
Task,A1,2,"success, completed synchronously",3996,284.50,274.36,193.0,437800,131840,"ok (async ok n=2)",274.36;277.63;278.20;281.12;281.21;281.30;281.85;282.81;282.86;283.24;283.29;283.66;284.50;284.57;284.57;284.69;285.67;286.73;286.76;287.16;289.20;292.30;296.90;307.80
Task,A1,3,"success, completed synchronously",2558,435.05,415.65,290.0,800,132352,"ok (async ok n=3)",415.65;422.01;423.64;424.32;425.59;427.61;429.38;431.20;432.16;433.01;433.69;434.47;435.05;435.71;437.03;437.11;438.09;438.92;447.55;449.03;449.20;453.48;454.17;457.19
Task,A1,5,"success, completed synchronously",1550,711.05,675.27,484.3,1100,133376,"ok (async ok n=5)",675.27;676.81;686.59;691.39;698.49;698.65;698.65;700.27;703.07;703.32;704.20;708.19;711.05;712.23;714.04;714.44;714.93;715.66;717.02;719.76;720.11;723.26;724.22;733.60
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",71,14363.20,13895.95,3234.3,97300,102530816,"ok (async cancel n=2)",13895.95;13929.75;13996.13;14034.51;14155.99;14158.10;14160.92;14239.44;14287.32;14339.79;14358.80;14361.62;14363.20;14367.43;14372.54;14477.46;14502.64;14561.44;14584.33;14589.44;14632.57;14661.27;14848.06;14909.33
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",51,21322.55,20408.82,4808.0,21700,102530816,"ok (async cancel n=3)",20408.82;20548.28;20742.40;20778.92;20841.91;20844.12;20860.05;20962.01;21003.68;21290.20;21312.01;21316.18;21322.55;21385.54;21553.68;21569.36;21757.35;22014.22;22136.76;22548.04;22694.61;23766.42;24582.84;31859.80
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",31,35311.69,33609.27,8000.0,30400,102530816,"ok (async cancel n=5)",33609.27;33678.23;34021.77;34064.11;34246.77;34476.21;34527.02;34559.27;34631.45;34910.48;34974.60;35029.44;35311.69;35366.94;35485.48;35539.52;35554.03;35584.27;35836.29;36039.11;36055.24;36088.71;36333.87;36936.69
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",72,13180.90,12458.51,3224.9,864500,51330816,"ok (async fail n=2)",12458.51;12481.08;12664.41;12693.92;12766.84;12845.66;12876.56;12882.81;12921.01;12981.25;13022.40;13091.32;13180.90;13229.86;13252.78;13253.82;13276.22;13368.75;13434.72;13583.85;13597.74;13872.40;13922.74;13940.63
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",53,20436.79,19327.59,4940.0,20800,51330816,"ok (async fail n=3)",19327.59;19654.72;19790.09;19953.54;19954.01;20014.62;20026.89;20124.53;20161.08;20188.44;20204.72;20225.94;20436.79;20587.26;20617.92;20649.06;20703.07;20710.38;20860.61;20888.68;20986.79;21452.12;21479.72;21509.67
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",33,34338.26,33070.83,8444.0,39400,51330816,"ok (async fail n=5)",33070.83;33195.83;33362.12;33388.26;33573.86;33627.65;33959.85;34085.98;34125.76;34143.94;34203.79;34235.23;34338.26;34553.79;34821.21;34834.09;35022.73;35146.59;35332.20;35503.79;35547.73;35672.73;36880.68;38138.26
Awaitable,A1,2,"success, completed synchronously",1210,874.18,826.68,0.0,3390100,131840,"ok (async ok n=2)",826.68;830.44;835.13;842.86;845.97;851.58;853.62;861.88;867.26;870.92;872.13;872.35;874.18;874.63;877.11;877.75;879.16;881.35;883.07;884.02;895.72;905.69;908.53;909.60
Awaitable,A1,3,"success, completed synchronously",803,1351.39,1296.11,0.0,5800,132352,"ok (async ok n=3)",1296.11;1301.39;1326.70;1327.93;1331.93;1335.35;1340.60;1343.35;1344.05;1344.08;1344.83;1346.34;1351.39;1355.56;1362.36;1365.27;1367.92;1372.76;1373.54;1374.70;1382.95;1387.90;1392.37;1428.83
Awaitable,A1,5,"success, completed synchronously",462,2283.87,2204.63,0.0,5500,133376,"ok (async ok n=5)",2204.63;2227.79;2230.01;2236.93;2252.38;2253.87;2258.50;2259.36;2269.07;2269.26;2280.41;2281.87;2283.87;2298.11;2300.38;2302.30;2302.60;2310.04;2314.75;2323.67;2324.19;2330.71;2341.48;2376.22
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",74,14447.64,13812.84,2989.0,229800,102530816,"ok (async cancel n=2)",13812.84;13975.68;14038.34;14107.60;14135.30;14236.49;14320.61;14405.41;14423.31;14435.30;14442.91;14445.95;14447.64;14484.63;14501.52;14552.70;14581.76;14673.48;14717.40;14836.66;14969.59;14982.60;15112.33;15479.05
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",53,22284.43,21454.95,4736.0,22800,102530816,"ok (async cancel n=3)",21454.95;21671.23;21695.99;21719.34;21795.75;22016.27;22100.71;22155.19;22192.92;22248.82;22253.07;22270.99;22284.43;22291.04;22335.14;22348.35;22354.01;22555.19;22817.22;23009.20;23070.75;23270.52;23701.89;24054.01
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",28,38338.84,36774.55,8200.0,32800,102530816,"ok (async cancel n=5)",36774.55;36862.50;37180.36;37544.64;37556.25;37729.91;37851.34;38112.05;38116.52;38284.38;38294.20;38330.36;38338.84;38391.52;38394.64;38492.41;38502.68;38568.30;38647.32;38988.84;39059.38;39629.02;39677.68;41644.64
```

<!-- run.sh: pass 2 of 3; waited 150s for 1-min load < 8 (saw 7.63); uptime before: 3:06  up 239 days,  9:07, 2 users, load averages: 7.63 8.82 7.27; uptime after: 3:07  up 239 days,  9:08, 2 users, load averages: 5.97 8.03 7.09; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
