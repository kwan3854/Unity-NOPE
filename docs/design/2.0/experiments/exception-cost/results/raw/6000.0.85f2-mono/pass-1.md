## Unity 6000.0.85f2 player, Mono

- Runtime: Mono 6.13.0 (explicit/31fc4219); scripting backend Mono; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend Mono2x; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 114300 ns, sample 2: 3500 ns, sample 3: 2400 ns, median of samples 11-40: 2000 ns (S5 shape at d = 4, caught by the calling frame; S5 and its caller were compiled with RuntimeHelpers.PrepareMethod before sample 1)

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
| S1 | 1 | success, plain int return | 711969 | 1.5 | 1.4 | 0 | 28600 | first of ok d=1 |
| S1 | 4 | success, plain int return | 216010 | 5.0 | 4.9 | 0 | 1900 | first of ok d=4 |
| S1 | 16 | success, plain int return | 60232 | 18.5 | 17.6 | 0 | 400 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 239930 | 4.4 | 4.3 | 0 | 160900 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 48410 | 21.1 | 20.4 | 0 | 3200 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 9557 | 111.4 | 109.0 | 0 | 500 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 638002 | 1.6 | 1.6 | 0 | 129600 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 178827 | 6.0 | 5.8 | 0 | 400 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 33726 | 31.1 | 30.3 | 0 | 3100 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 240915 | 4.4 | 4.3 | 0 | 74300 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 84398 | 12.7 | 12.1 | 0 | 1500 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 18574 | 57.7 | 55.5 | 0 | 400 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 852 | 1334.4 | 1266.7 | 356 | 95100 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 452 | 2660.5 | 2495.9 | 421 | 4700 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 136 | 7483.8 | 7131.6 | 700 | 13900 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 527 | 2044.0 | 1920.8 | 418 | 100200 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 190 | 6033.2 | 5815.3 | 834 | 10800 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 31 | 34408.1 | 32828.2 | 4792 | 39000 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 1026 | 1050.9 | 1017.8 | 97 | 88000 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 451 | 2353.0 | 2165.1 | 163 | 4400 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 156 | 7233.3 | 6903.2 | 451 | 10600 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 974 | 1379.4 | 1301.1 | 356 | 124800 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 469 | 2846.3 | 2387.9 | 421 | 4900 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 152 | 8335.8 | 7043.4 | 704 | 11100 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 813 | 1331.1 | 1256.3 | 356 | 100000 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 142 | 7651.0 | 7343.3 | 705 | 21000 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 252 | 4543.5 | 4392.5 | 2325 | 67100 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 76 | 14831.9 | 14272.4 | 7468 | 13900 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 27999 | 38.2 | 37.8 | 0 | 325000 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 19555 | 57.0 | 54.6 | 0 | 500 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 10952 | 93.9 | 90.8 | 0 | 600 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 3513 | 284.4 | 275.2 | 0 | 172400 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 2568 | 403.8 | 395.7 | 0 | 1400 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 1711 | 670.4 | 640.0 | 0 | 2000 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 215 | 4941.0 | 4350.3 | 1132 | 72800 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 168 | 6391.1 | 5645.8 | 1487 | 23800 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 117 | 8739.2 | 8164.7 | 2192 | 11300 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 274 | 4111.9 | 3771.6 | 511 | 54500 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 190 | 5386.0 | 5101.2 | 606 | 6200 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 129 | 8459.7 | 7557.1 | 802 | 9000 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 6258 | 167.9 | 163.8 | 64 | 1119200 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 5459 | 204.4 | 192.2 | 64 | 700 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 3975 | 259.8 | 246.5 | 64 | 800 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 1640 | 605.6 | 559.9 | 258 | 704400 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 1305 | 803.3 | 730.0 | 258 | 4000 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 1022 | 1107.0 | 1060.0 | 259 | 4700 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 15417 | 66.7 | 65.3 | 0 | 48100 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 10436 | 96.1 | 92.9 | 0 | 600 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 6699 | 153.7 | 150.9 | 0 | 700 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 113 | 9252.8 | 8884.1 | 2354 | 96900 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 77 | 14082.8 | 13371.4 | 3567 | 15800 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 46 | 23468.8 | 22759.0 | 6028 | 23000 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 3725 | 291.6 | 279.2 | 193 | 329700 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 2316 | 449.1 | 436.9 | 290 | 700 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1420 | 754.7 | 717.9 | 484 | 900 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 65 | 14944.6 | 14171.0 | 3218 | 98600 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 49 | 22457.9 | 21205.4 | 4796 | 21600 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 29 | 36969.4 | 35230.2 | 7988 | 31300 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 76 | 14001.2 | 13490.6 | 3244 | 697500 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 52 | 22199.3 | 21245.4 | 4948 | 27700 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 33 | 36529.9 | 35141.7 | 8424 | 32700 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 1182 | 876.1 | 851.6 | 0 | 3171900 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 793 | 1397.2 | 1365.9 | 0 | 5400 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 444 | 2351.0 | 2290.9 | 0 | 5900 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 67 | 15391.8 | 14787.5 | 3026 | 216000 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 44 | 23859.9 | 22296.6 | 4736 | 23600 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 24 | 36108.9 | 34202.1 | 8196 | 36500 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",711969,1.52,1.43,0.0,28600,131328,"first of ok d=1",1.43;1.45;1.46;1.46;1.46;1.48;1.48;1.49;1.49;1.50;1.51;1.51;1.52;1.52;1.52;1.53;1.53;1.54;1.55;1.55;1.55;1.56;1.56;1.56
sync,S1,4,"success, plain int return",216010,4.97,4.86,0.0,1900,132864,"first of ok d=4",4.86;4.87;4.89;4.92;4.93;4.94;4.95;4.95;4.95;4.96;4.97;4.97;4.97;4.98;4.98;4.99;5.00;5.00;5.00;5.01;5.04;5.05;5.10;5.19
sync,S1,16,"success, plain int return",60232,18.45,17.63,0.0,400,139008,"first of ok d=16",17.63;17.64;17.89;18.10;18.13;18.14;18.16;18.26;18.33;18.33;18.44;18.44;18.45;18.46;18.47;18.50;18.52;18.54;18.61;18.62;18.65;18.66;18.67;18.86
sync,S2,1,"success, struct result checked per level",239930,4.41,4.30,0.0,160900,131328,"ok (ok d=1)",4.30;4.31;4.31;4.32;4.34;4.36;4.37;4.38;4.38;4.39;4.39;4.40;4.41;4.41;4.41;4.43;4.43;4.43;4.44;4.44;4.44;4.48;4.48;4.55
sync,S2,4,"success, struct result checked per level",48410,21.06,20.43,0.0,3200,132864,"ok (ok d=4)",20.43;20.45;20.50;20.56;20.60;20.61;20.74;20.75;20.84;20.99;21.01;21.06;21.06;21.14;21.14;21.25;21.27;21.30;21.34;21.40;21.42;21.70;22.06;22.06
sync,S2,16,"success, struct result checked per level",9557,111.40,108.97,0.0,500,139008,"ok (ok d=16)",108.97;109.33;109.60;109.61;109.91;110.07;110.41;110.78;110.80;110.83;110.84;111.17;111.40;111.55;112.35;112.78;112.91;113.70;114.00;114.59;115.03;115.34;116.86;117.28
sync,S3,1,"success, try/catch per level, nothing thrown",638002,1.64,1.63,0.0,129600,131328,"ok (ok d=1)",1.63;1.63;1.63;1.63;1.63;1.63;1.63;1.63;1.64;1.64;1.64;1.64;1.64;1.64;1.64;1.64;1.66;1.66;1.66;1.67;1.67;1.68;1.70;1.71
sync,S3,4,"success, try/catch per level, nothing thrown",178827,6.02,5.79,0.0,400,132864,"ok (ok d=4)",5.79;5.83;5.86;5.86;5.87;5.92;5.93;5.95;5.96;5.97;5.99;6.00;6.02;6.04;6.06;6.07;6.09;6.10;6.11;6.14;6.14;6.14;6.15;6.15
sync,S3,16,"success, try/catch per level, nothing thrown",33726,31.08,30.32,0.0,3100,139008,"ok (ok d=16)",30.32;30.42;30.42;30.50;30.53;30.61;30.63;30.68;30.71;30.96;31.05;31.07;31.08;31.19;31.85;31.94;32.07;32.15;32.20;32.27;32.33;32.44;32.59;32.62
sync,S4,1,"failure as struct result, checked per level",240915,4.41,4.27,0.0,74300,51330816,"first of fail d=1",4.27;4.29;4.33;4.34;4.35;4.38;4.38;4.39;4.40;4.40;4.40;4.40;4.41;4.41;4.41;4.41;4.42;4.44;4.44;4.46;4.46;4.47;4.48;4.51
sync,S4,4,"failure as struct result, checked per level",84398,12.74,12.05,0.0,1500,51330816,"first of fail d=4",12.05;12.20;12.34;12.47;12.49;12.51;12.55;12.58;12.61;12.61;12.67;12.71;12.74;12.74;12.78;12.79;12.81;12.82;12.82;12.84;12.88;12.89;12.91;12.92
sync,S4,16,"failure as struct result, checked per level",18574,57.75,55.47,0.0,400,51330816,"first of fail d=16",55.47;56.41;56.52;56.70;56.75;56.76;56.80;56.97;57.08;57.27;57.30;57.42;57.75;58.01;58.24;58.35;58.63;58.77;59.32;59.91;61.04;62.25;64.75;110.39
sync,S5,1,"throw new, caught once at the top",852,1334.38,1266.71,355.8,95100,51330816,"ok (fail d=1)",1266.71;1273.50;1296.42;1308.29;1310.52;1314.47;1316.21;1320.67;1324.49;1324.62;1328.10;1331.22;1334.38;1337.63;1340.08;1345.14;1345.72;1397.95;1418.38;1441.78;1459.14;1479.40;1498.61;1552.07
sync,S5,4,"throw new, caught once at the top",452,2660.48,2495.88,420.8,4700,51330816,"ok (fail d=4)",2495.88;2500.91;2522.93;2581.86;2585.12;2592.26;2605.75;2615.02;2624.45;2641.73;2642.92;2659.87;2660.48;2671.29;2679.31;2694.00;2698.64;2710.18;2733.60;2735.23;2735.62;2738.22;2762.58;2777.24
sync,S5,16,"throw new, caught once at the top",136,7483.82,7131.62,700.2,13900,51330816,"ok (fail d=16)",7131.62;7203.31;7242.92;7290.07;7295.77;7346.05;7384.56;7415.53;7424.45;7437.41;7460.48;7471.14;7483.82;7501.38;7622.79;7627.21;7635.48;7648.25;7682.08;7736.03;7745.40;7794.49;7801.56;7814.52
sync,S6,1,"throw new, catch + throw; per level",527,2044.02,1920.78,417.8,100200,563330816,"first of fail+handlers d=1",1920.78;1931.31;1955.43;1957.95;1960.53;1973.74;1978.32;1981.67;1987.03;2009.80;2012.12;2034.75;2044.02;2054.44;2063.24;2065.42;2100.14;2101.57;2111.98;2113.38;2114.35;2116.63;2175.21;2180.62
sync,S6,4,"throw new, catch + throw; per level",190,6033.22,5815.33,834.0,10800,2099330816,"first of fail+handlers d=4",5815.33;5821.12;5873.68;5873.82;5874.08;5899.01;5912.50;5912.96;5967.37;5974.61;5985.07;5989.47;6033.22;6039.87;6041.18;6067.76;6105.20;6113.68;6139.93;6141.05;6184.80;6226.71;6245.39;6372.63
sync,S6,16,"throw new, catch + throw; per level",31,34408.06,32828.23,4792.0,39000,8243330816,"first of fail+handlers d=16",32828.23;32847.98;32884.27;33395.16;33628.23;34055.65;34064.92;34067.34;34095.56;34144.35;34375.81;34385.08;34408.06;34429.03;34500.00;34516.94;34529.03;34732.26;34996.37;35002.02;35899.60;35973.39;36443.95;36704.03
sync,S7,1,"throw a pre-allocated instance, caught at the top",1026,1050.87,1017.84,97.0,88000,51330816,"ok (fail d=1)",1017.84;1026.35;1030.29;1030.81;1035.17;1037.07;1038.56;1042.43;1042.64;1044.08;1044.10;1048.27;1050.87;1053.63;1057.27;1058.14;1065.25;1071.11;1073.76;1074.15;1075.54;1077.88;1083.04;1087.96
sync,S7,4,"throw a pre-allocated instance, caught at the top",451,2352.97,2165.11,162.9,4400,51330816,"ok (fail d=4)",2165.11;2168.71;2238.91;2249.83;2283.43;2285.86;2312.58;2317.68;2339.02;2341.93;2344.29;2344.60;2352.97;2356.90;2368.32;2371.40;2371.78;2373.75;2379.41;2381.82;2391.02;2405.65;2410.81;2421.45
sync,S7,16,"throw a pre-allocated instance, caught at the top",156,7233.25,6903.21,451.3,10600,51330816,"ok (fail d=16)",6903.21;6959.05;6969.71;7010.26;7050.56;7092.31;7115.46;7127.80;7169.31;7176.84;7195.51;7218.27;7233.25;7273.32;7299.44;7313.46;7331.09;7338.62;7359.29;7454.97;7512.66;7522.20;7569.23;7660.74
sync,S8,1,"throw new, try/finally per level",974,1379.44,1301.13,355.9,124800,563330816,"ok (fail+handlers d=1)",1301.13;1301.16;1309.21;1312.53;1314.07;1316.30;1316.99;1322.86;1335.87;1342.94;1347.25;1354.15;1379.44;1390.37;1392.62;1400.14;1404.68;1406.61;1410.16;1424.31;1436.15;1445.91;1453.08;1508.78
sync,S8,4,"throw new, try/finally per level",469,2846.35,2387.93,420.8,4900,2099330816,"ok (fail+handlers d=4)",2387.93;2406.50;2414.74;2420.71;2437.77;2443.39;2494.78;2513.35;2513.70;2521.91;2561.35;2579.69;2846.35;2851.44;2858.77;2863.22;2865.91;2874.81;2877.40;2881.42;2907.46;2918.52;2937.82;2955.89
sync,S8,16,"throw new, try/finally per level",152,8335.77,7043.42,704.0,11100,8243330816,"ok (fail+handlers d=16)",7043.42;7066.94;7115.46;7137.91;7184.87;7226.07;7248.03;7288.32;7288.49;7291.04;7348.68;7494.82;8335.77;8412.42;8457.32;8461.10;8464.64;8505.92;8537.75;8541.69;8570.48;8681.25;8725.82;8775.08
sync,S5b,1,"S5 with 64 extra frames below the catching frame",813,1331.13,1256.33,355.8,100000,51330816,"ok (fail d=1)",1256.33;1288.12;1291.68;1294.34;1299.12;1305.78;1309.36;1316.73;1319.68;1321.40;1326.94;1328.09;1331.13;1342.71;1345.00;1347.56;1348.49;1349.65;1351.89;1353.06;1373.02;1373.48;1394.80;1548.34
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",142,7650.97,7343.31,704.9,21000,51330816,"ok (fail d=16)",7343.31;7412.68;7461.27;7464.26;7476.67;7514.08;7518.05;7525.70;7618.66;7624.74;7626.94;7630.37;7650.97;7674.03;7675.97;7685.21;7732.13;7743.93;7805.37;7817.17;7819.45;7829.05;7871.74;8130.99
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",252,4543.45,4392.46,2325.3,67100,51330816,"first of capture",4392.46;4437.35;4438.64;4469.25;4471.88;4478.42;4497.92;4506.00;4507.64;4515.43;4515.67;4523.02;4543.45;4545.34;4547.57;4559.77;4562.55;4568.80;4575.69;4674.65;4733.88;4756.99;4818.80;4831.55
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",76,14831.91,14272.37,7467.8,13900,51330816,"ok (capture)",14272.37;14407.57;14429.77;14437.34;14462.01;14593.91;14604.61;14636.68;14672.37;14698.36;14705.26;14776.32;14831.91;14959.54;14967.27;15088.16;15112.34;15129.61;15177.30;15286.35;15455.76;15511.35;15543.91;16158.22
UniTask,A1,2,"success, completed synchronously",27999,38.22,37.76,0.0,325000,131840,"first of async ok n=2",37.76;37.81;37.84;37.97;37.97;38.00;38.04;38.04;38.11;38.15;38.21;38.21;38.22;38.26;38.28;38.40;38.43;38.46;38.48;38.55;38.57;38.64;38.67;38.93
UniTask,A1,3,"success, completed synchronously",19555,57.00,54.62,0.0,500,132352,"first of async ok n=3",54.62;54.70;54.95;54.97;55.09;55.34;55.47;55.50;55.66;55.86;56.28;56.45;57.00;57.18;57.55;58.00;58.10;58.57;60.06;61.03;61.77;61.78;64.38;74.12
UniTask,A1,5,"success, completed synchronously",10952,93.88,90.84,0.0,600,133376,"first of async ok n=5",90.84;92.14;92.50;92.50;92.56;92.75;92.87;92.88;92.93;93.37;93.48;93.65;93.88;94.11;94.12;94.32;94.55;94.74;95.11;95.17;95.68;97.01;100.38;120.00
UniTask,A2,2,"success, innermost suspends once (Gate)",3513,284.38,275.25,0.0,172400,131840,"ok (async ok n=2)",275.25;275.73;275.78;276.25;277.15;277.32;277.36;277.85;279.99;281.83;282.79;284.31;284.38;284.56;285.66;285.93;286.53;287.72;289.94;290.49;292.59;292.62;295.18;295.43
UniTask,A2,3,"success, innermost suspends once (Gate)",2568,403.77,395.70,0.0,1400,132352,"ok (async ok n=3)",395.70;396.70;396.84;396.85;398.39;399.10;399.26;401.46;402.44;402.53;403.37;403.37;403.77;404.64;404.78;405.23;407.16;407.27;408.08;408.88;410.62;410.99;412.61;413.21
UniTask,A2,5,"success, innermost suspends once (Gate)",1711,670.38,639.98,0.0,2000,133376,"ok (async ok n=5)",639.98;641.50;642.23;643.46;643.61;644.27;644.30;645.09;645.68;648.55;648.60;656.01;670.38;673.86;678.84;698.39;709.96;743.49;747.49;750.91;784.39;787.71;803.86;825.23
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",215,4941.05,4350.29,1132.4,72800,102530816,"first of async cancel n=2",4350.29;4398.02;4430.41;4471.10;4502.27;4531.57;4535.12;4556.92;4602.56;4619.07;4636.16;4824.88;4941.05;4967.73;4973.66;5083.08;5132.50;5148.08;5213.84;5272.67;5305.17;5415.52;5565.29;5782.09
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",168,6391.07,5645.83,1487.2,23800,102530816,"first of async cancel n=3",5645.83;5650.07;5711.61;5786.68;5833.33;5853.35;5882.14;5892.63;5971.80;5972.32;5984.82;5986.90;6391.07;6406.70;6497.47;6511.09;6546.13;6579.99;6588.76;6655.73;6686.16;6699.63;6716.29;6764.36
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",117,8739.21,8164.74,2192.4,11300,102530816,"first of async cancel n=5",8164.74;8303.74;8334.08;8475.85;8478.85;8536.22;8546.15;8589.42;8654.70;8670.94;8706.84;8733.33;8739.21;8764.85;8768.91;8832.37;8852.35;8862.07;8863.14;9004.70;9028.63;9121.15;9312.93;9346.69
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",274,4111.86,3771.62,511.1,54500,102530816,"ok (async cancel n=2)",3771.62;3782.07;3797.40;3853.74;3872.72;3892.43;3896.17;3904.01;3958.26;3999.54;4000.59;4083.39;4111.86;4117.20;4119.11;4154.38;4172.54;4177.19;4201.28;4235.22;4277.10;4279.11;4309.53;4372.35
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",190,5385.99,5101.18,606.3,6200,102530816,"ok (async cancel n=3)",5101.18;5147.89;5155.59;5157.43;5188.75;5268.49;5285.53;5311.12;5322.57;5338.22;5339.28;5365.39;5385.99;5538.82;5589.08;5604.08;5642.50;5643.62;5646.58;5658.82;5703.29;5810.00;5898.03;6051.45
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",129,8459.69,7557.07,801.7,9000,102530816,"ok (async cancel n=5)",7557.07;7561.24;7565.12;7612.89;7640.41;7709.11;7720.74;7741.38;7780.62;7912.79;7915.60;7938.76;8459.69;8498.55;8505.23;8560.08;8609.79;8666.09;8686.72;8792.25;8830.72;9524.90;9658.82;10089.83
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",6258,167.87,163.82,63.8,1119200,102530816,"ok (async cancel n=2)",163.82;164.43;164.47;165.39;165.66;165.69;166.01;166.73;166.88;167.12;167.18;167.52;167.87;168.16;168.68;169.18;169.33;169.36;169.43;169.50;170.44;172.70;173.99;174.38
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",5459,204.36,192.16,63.8,700,102530816,"ok (async cancel n=3)",192.16;198.89;199.38;199.54;199.67;200.56;201.12;201.92;203.24;203.45;203.54;203.84;204.36;204.73;205.79;206.09;206.39;206.46;209.72;210.81;211.11;212.07;213.77;213.86
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",3975,259.80,246.53,63.8,800,102530816,"ok (async cancel n=5)",246.53;246.58;247.17;247.59;247.69;251.42;252.48;253.30;256.64;256.99;257.93;259.77;259.80;261.19;270.58;271.57;275.76;276.87;277.32;277.81;278.59;285.94;286.86;330.33
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",1640,605.58,559.94,258.3,704400,102530816,"ok (async cancel n=2)",559.94;564.02;565.79;570.90;571.48;571.67;571.86;572.15;573.16;573.45;578.16;580.13;605.58;618.32;618.54;619.10;619.48;626.15;631.30;637.24;639.15;644.56;671.97;675.21
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",1305,803.30,730.00,258.3,4000,102530816,"ok (async cancel n=3)",730.00;740.73;741.41;742.99;743.07;746.13;747.48;748.05;750.18;760.10;763.94;767.04;803.30;824.72;826.89;830.54;837.61;840.60;849.93;852.21;852.86;861.50;871.67;948.56
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",1022,1106.98,1060.00,258.5,4700,102530816,"ok (async cancel n=5)",1060.00;1065.06;1066.57;1072.00;1073.74;1076.21;1083.65;1085.37;1086.57;1086.79;1086.82;1106.12;1106.98;1107.24;1110.86;1112.65;1114.29;1116.48;1118.21;1123.23;1132.74;1134.64;1148.61;1164.13
UniTask,A6v,2,"failure as struct result, synchronous",15417,66.68,65.26,0.0,48100,51330816,"first of async fail n=2",65.26;65.94;65.95;66.05;66.29;66.42;66.47;66.49;66.51;66.59;66.60;66.64;66.68;66.86;66.86;67.00;67.02;67.18;67.61;67.69;67.70;67.99;68.99;69.79
UniTask,A6v,3,"failure as struct result, synchronous",10436,96.13,92.90,0.0,600,51330816,"first of async fail n=3",92.90;93.13;93.52;93.73;94.15;94.19;94.29;94.31;94.44;94.67;94.80;95.82;96.13;96.15;96.32;97.01;97.17;97.97;98.01;98.17;98.23;98.39;98.43;98.62
UniTask,A6v,5,"failure as struct result, synchronous",6699,153.70,150.89,0.0,700,51330816,"first of async fail n=5",150.89;151.27;151.45;151.63;152.02;152.16;152.24;152.58;152.84;152.96;153.14;153.24;153.70;153.75;154.43;154.94;156.47;157.08;157.33;157.82;158.39;159.33;160.08;160.31
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",113,9252.77,8884.07,2353.8,96900,51330816,"ok (async fail n=2)",8884.07;8935.40;8968.81;9065.93;9074.00;9144.91;9149.00;9167.04;9208.19;9210.18;9239.38;9243.03;9252.77;9274.45;9313.83;9322.23;9337.06;9435.29;9444.47;9465.82;9497.01;9497.68;9547.57;9607.96
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",77,14082.79,13371.43,3567.4,15800,51330816,"ok (async fail n=3)",13371.43;13391.40;13474.68;13491.23;13635.71;13710.88;13750.49;13764.77;13811.04;13916.23;13962.82;14016.56;14082.79;14135.39;14172.89;14184.58;14206.66;14251.30;14295.78;14350.97;14357.14;14443.51;14500.16;14660.71
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",46,23468.75,22758.97,6028.0,23000,51330816,"ok (async fail n=5)",22758.97;23039.67;23133.15;23190.49;23251.90;23283.15;23323.37;23329.89;23356.25;23400.82;23404.08;23427.72;23468.75;23511.41;23572.01;23615.76;23657.07;23776.63;23881.25;23888.32;23900.54;23926.36;24247.83;24301.63
Task,A1,2,"success, completed synchronously",3725,291.58,279.17,193.0,329700,131840,"ok (async ok n=2)",279.17;285.16;285.54;285.75;285.92;286.43;286.59;287.31;288.00;288.29;289.60;291.13;291.58;293.10;293.27;293.91;294.15;294.98;295.18;295.93;296.34;298.02;300.50;300.85
Task,A1,3,"success, completed synchronously",2316,449.14,436.95,289.8,700,132352,"ok (async ok n=3)",436.95;441.14;443.08;444.06;444.13;446.03;446.28;446.68;446.89;447.04;447.16;448.74;449.14;451.81;453.02;453.62;453.97;455.40;456.53;459.64;460.22;461.72;462.85;466.20
Task,A1,5,"success, completed synchronously",1420,754.74,717.91,484.0,900,133376,"ok (async ok n=5)",717.91;723.30;726.12;727.70;732.48;732.85;735.43;736.65;737.24;738.22;753.82;753.83;754.74;756.06;756.22;756.50;766.46;767.55;776.78;778.37;784.91;805.05;807.66;853.68
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",65,14944.62,14170.96,3217.7,98600,102530816,"ok (async cancel n=2)",14170.96;14398.08;14398.46;14550.96;14601.54;14612.31;14673.27;14724.42;14795.77;14835.38;14853.85;14878.46;14944.62;15006.92;15008.65;15110.19;15514.04;15552.12;15687.88;15735.38;16151.73;16208.46;16424.62;16952.69
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",49,22457.91,21205.36,4796.0,21600,102530816,"ok (async cancel n=3)",21205.36;21501.28;21647.96;21813.52;21814.29;21945.15;21950.51;21963.27;22117.86;22166.07;22277.55;22306.12;22457.91;22471.68;22621.94;22674.49;22685.97;22779.85;22974.23;23054.08;23059.18;23071.17;23369.39;23389.54
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",29,36969.40,35230.17,7988.0,31300,102530816,"ok (async cancel n=5)",35230.17;35842.67;36196.12;36299.14;36541.81;36558.19;36565.09;36648.71;36696.12;36776.72;36887.50;36918.53;36969.40;37093.53;37139.66;37217.24;37328.88;37429.74;37444.83;37599.14;37806.90;38359.48;38446.55;38516.81
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",76,14001.15,13490.63,3243.8,697500,51330816,"ok (async fail n=2)",13490.63;13580.59;13603.45;13638.16;13654.93;13690.13;13725.82;13732.73;13895.72;13949.18;13953.29;13980.59;14001.15;14015.63;14019.90;14049.84;14101.32;14131.41;14167.76;14270.72;14607.07;14769.41;14837.17;14887.50
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",52,22199.28,21245.43,4948.0,27700,51330816,"ok (async fail n=3)",21245.43;21305.29;21342.55;21740.14;21754.81;21802.64;21880.77;22005.77;22062.50;22136.54;22166.59;22171.88;22199.28;22209.62;22215.38;22359.13;22452.16;22516.59;22663.94;22699.04;23006.01;24007.93;24361.54;31657.45
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",33,36529.92,35141.67,8424.0,32700,51330816,"ok (async fail n=5)",35141.67;35565.53;35690.15;35843.18;35904.55;35977.65;35998.11;36400.38;36420.08;36472.73;36481.44;36482.58;36529.92;36639.39;36783.33;36796.21;37000.38;37071.97;37231.82;37484.47;37831.82;38321.21;38689.77;39258.33
Awaitable,A1,2,"success, completed synchronously",1182,876.14,851.58,0.0,3171900,131840,"ok (async ok n=2)",851.58;856.15;856.96;864.02;864.39;865.97;867.38;869.13;869.23;871.49;875.10;875.77;876.14;876.17;879.45;880.40;880.87;886.41;894.29;894.40;895.78;898.32;899.78;905.87
Awaitable,A1,3,"success, completed synchronously",793,1397.23,1365.86,0.0,5400,132352,"ok (async ok n=3)",1365.86;1367.50;1372.26;1379.87;1381.27;1386.87;1386.89;1387.20;1389.23;1390.01;1390.61;1393.11;1397.23;1397.48;1397.90;1400.09;1400.58;1409.95;1410.88;1414.36;1414.56;1418.81;1419.20;1435.40
Awaitable,A1,5,"success, completed synchronously",444,2350.99,2290.85,0.0,5900,133376,"ok (async ok n=5)",2290.85;2292.71;2310.44;2316.02;2316.64;2322.44;2329.90;2332.91;2333.16;2337.61;2347.13;2350.08;2350.99;2352.87;2353.10;2354.87;2362.58;2370.07;2378.80;2385.56;2386.15;2387.30;2436.15;2465.88
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",67,15391.79,14787.50,3026.1,216000,102530816,"ok (async cancel n=2)",14787.50;14920.90;14952.05;15010.26;15108.21;15131.34;15176.87;15249.63;15260.07;15264.55;15314.93;15368.47;15391.79;15395.34;15396.27;15402.05;15410.63;15414.93;15458.21;15566.04;15579.85;15700.19;15813.62;15897.95
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",44,23859.94,22296.59,4736.0,23600,102530816,"ok (async cancel n=3)",22296.59;23099.15;23192.90;23318.75;23330.11;23410.23;23482.39;23513.35;23540.06;23760.80;23765.63;23797.44;23859.94;23886.36;23897.73;23910.51;23919.89;23922.73;24029.83;24103.13;24703.13;24952.27;25258.52;26543.75
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",24,36108.85,34202.08,8196.0,36500,102530816,"ok (async cancel n=5)",34202.08;34365.10;34475.00;34503.65;34827.08;34862.50;35050.52;35058.33;35556.77;35644.79;35644.79;35670.83;36108.85;36204.69;36267.71;36289.58;36348.44;36901.04;37173.44;37210.94;37485.42;37532.81;38137.50;38476.04
```

<!-- run.sh: pass 1 of 3; waited 0s for 1-min load < 8 (saw 4.83); uptime before: 2:58  up 239 days, 9 hrs, 2 users, load averages: 4.83 4.66 5.39; uptime after: 2:59  up 239 days,  9:01, 2 users, load averages: 5.66 4.93 5.43; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
