## Unity 7000.0.0a23 player, IL2CPP

- Runtime: .NET 10.0.10-dev; scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 547416 ns, sample 2: 6375 ns, sample 3: 4958 ns, median of samples 11-40: 4667 ns (S5 shape at d = 4, caught by the calling frame; ahead-of-time compiled)

### Exception.StackTrace in this player

| Shape | Exception | StackTrace length (chars) | Lines | First line | Last line |
|---|---|---:|---:|---|---|
| S5 d=1 | InvalidOperationException | 297 | 5 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S5 d=4 | InvalidOperationException | 447 | 8 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S5 d=16 | InvalidOperationException | 1047 | 20 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S5 d=1, caught right away, 64 extra frames below the catching frame | InvalidOperationException | 3469 | 69 | `at ExceptionCost.SyncRows.S5(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S6 d=4 (catch + throw; per level) | InvalidOperationException | 447 | 8 | `at ExceptionCost.SyncRows.S6(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S7 d=16 (shared instance) | InvalidOperationException | 1047 | 20 | `at ExceptionCost.SyncRows.S7(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| S7 d=1 (same instance again) | InvalidOperationException | 297 | 5 | `at ExceptionCost.SyncRows.S7(Int32 d, Int32 x)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| A3 UniTask n=3 | OperationCanceledException | 389 | 6 | `at Cysharp.Threading.Tasks.UniTask.CanceledResultSource'1.GetResult(Int16 token)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| A6t UniTask n=3 | InvalidOperationException | 2186 | 32 | `at ExceptionCost.UniTaskRows.Level(Int32 level, Int32 x, Leaf leaf, CancellationToken ct)` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |
| A3 Task n=3 | OperationCanceledException | 3119 | 42 | `at System.Threading.CancellationToken.ThrowIfCancellationRequested()` | `at UnityEngine.SetupCoroutine.InvokeMoveNext(IEnumerator , IntPtr )` |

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
| S1 | 1 | success, plain int return | 776620 | 1.3 | 1.2 | 0 | 417 | first of ok d=1 |
| S1 | 4 | success, plain int return | 211486 | 5.1 | 5.0 | 0 | 167 | first of ok d=4 |
| S1 | 16 | success, plain int return | 61656 | 18.1 | 17.7 | 0 | 209 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 557777 | 1.9 | 1.7 | 0 | 375 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 189909 | 5.8 | 5.6 | 0 | 167 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 47158 | 22.2 | 21.5 | 0 | 209 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 795265 | 1.3 | 1.1 | 0 | 166 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 195321 | 4.8 | 4.4 | 0 | 0 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 57060 | 18.7 | 17.1 | 0 | 125 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 784555 | 1.3 | 1.2 | 0 | 375 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 168452 | 5.5 | 5.1 | 0 | 167 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 47006 | 21.9 | 20.7 | 0 | 209 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 286 | 3591.4 | 3441.5 | 323 | 24625 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 219 | 4809.5 | 4595.8 | 352 | 7667 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 108 | 9859.1 | 9466.1 | 548 | 14584 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 164 | 6515.2 | 6356.6 | 322 | 11500 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 64 | 16150.2 | 15749.8 | 340 | 22000 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 19 | 55257.4 | 53809.5 | 544 | 58417 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 290 | 3517.2 | 3419.5 | 159 | 7500 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 228 | 4732.2 | 4606.9 | 190 | 5833 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 106 | 9868.4 | 9318.6 | 389 | 13292 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 157 | 6495.9 | 6375.9 | 323 | 10875 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 60 | 16559.9 | 15887.7 | 340 | 17917 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 18 | 56699.4 | 54248.0 | 544 | 60958 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 180 | 5719.9 | 5120.5 | 1527 | 11500 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 102 | 10095.3 | 9352.6 | 547 | 12083 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 3063 | 362.7 | 215.1 | 940 | 10083 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 1321 | 855.5 | 478.1 | 2212 | 875 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 60731 | 16.4 | 15.9 | 0 | 3209 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 41875 | 24.9 | 23.8 | 0 | 125 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 24407 | 41.5 | 40.4 | 0 | 208 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 11708 | 99.2 | 95.3 | 0 | 8833 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 7156 | 141.3 | 137.2 | 0 | 625 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 4503 | 230.2 | 219.4 | 0 | 1375 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 96 | 11188.2 | 10854.2 | 1053 | 42500 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 72 | 15169.1 | 14622.5 | 1436 | 18750 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 47 | 22852.7 | 22390.0 | 2280 | 25834 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 59 | 17616.4 | 17307.9 | 724 | 29917 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 41 | 25560.7 | 24510.4 | 976 | 26584 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 27 | 40633.3 | 38739.8 | 1576 | 44583 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 25255 | 45.5 | 43.9 | 64 | 1280917 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 20181 | 56.7 | 54.1 | 64 | 250 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 13371 | 83.6 | 77.2 | 64 | 417 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 4813 | 237.1 | 228.0 | 195 | 121833 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 3958 | 282.0 | 260.7 | 195 | 833 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 2706 | 396.4 | 353.8 | 195 | 1458 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 51838 | 20.8 | 20.0 | 0 | 417 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 31909 | 34.8 | 33.8 | 0 | 250 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 17545 | 60.7 | 58.7 | 0 | 166 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 94 | 11685.7 | 11358.2 | 2331 | 45875 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 65 | 16319.6 | 15929.1 | 3801 | 20916 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 41 | 25565.8 | 24764.4 | 7476 | 30917 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 20350 | 62.2 | 59.8 | 193 | 1017084 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 13397 | 94.5 | 90.3 | 290 | 375 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 8108 | 156.9 | 151.0 | 484 | 459 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 72 | 14885.5 | 14424.1 | 3964 | 51709 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 52 | 21088.4 | 20157.4 | 6736 | 24417 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 31 | 33720.8 | 31945.6 | 14392 | 38292 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 84 | 13406.9 | 12971.3 | 3846 | 165833 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 58 | 18880.7 | 18035.0 | 6628 | 27292 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 35 | 31421.4 | 29726.2 | 14196 | 34208 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 4234 | 241.8 | 235.7 | 0 | 1798042 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 2657 | 395.5 | 391.5 | 0 | 5000 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1614 | 667.3 | 645.3 | 0 | 4166 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 40 | 27097.9 | 26061.7 | 2832 | 1525333 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 26 | 38301.9 | 36278.4 | 4784 | 51417 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 17 | 62174.3 | 60070.8 | 9948 | 68042 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",776620,1.29,1.24,0.0,417,131328,"first of ok d=1",1.24;1.25;1.27;1.27;1.28;1.28;1.28;1.29;1.29;1.29;1.29;1.29;1.29;1.29;1.29;1.30;1.30;1.30;1.30;1.30;1.32;1.32;1.32;1.41
sync,S1,4,"success, plain int return",211486,5.12,5.02,0.0,167,132864,"first of ok d=4",5.02;5.03;5.06;5.06;5.06;5.07;5.08;5.10;5.11;5.12;5.12;5.12;5.12;5.13;5.13;5.14;5.17;5.18;5.19;5.21;5.23;5.24;5.24;5.25
sync,S1,16,"success, plain int return",61656,18.10,17.71,0.0,209,139008,"first of ok d=16",17.71;17.71;17.72;17.73;17.83;17.89;17.89;17.94;18.01;18.06;18.07;18.10;18.10;18.13;18.17;18.26;18.29;18.38;18.38;18.46;18.53;18.56;20.24;21.72
sync,S2,1,"success, struct result checked per level",557777,1.89,1.71,0.0,375,131328,"ok (ok d=1)",1.71;1.73;1.74;1.75;1.75;1.75;1.76;1.76;1.79;1.80;1.81;1.88;1.89;1.90;1.90;1.93;1.94;1.94;1.94;1.96;1.96;2.00;2.02;2.02
sync,S2,4,"success, struct result checked per level",189909,5.85,5.55,0.0,167,132864,"ok (ok d=4)",5.55;5.57;5.60;5.62;5.64;5.65;5.66;5.70;5.70;5.76;5.79;5.81;5.85;5.85;5.86;5.86;5.88;5.88;5.96;5.98;5.99;6.00;6.05;6.12
sync,S2,16,"success, struct result checked per level",47158,22.23,21.45,0.0,209,139008,"ok (ok d=16)",21.45;21.60;21.70;21.76;21.80;21.82;21.82;21.82;21.90;21.90;21.91;22.03;22.23;22.26;22.35;22.38;22.41;22.47;22.52;22.56;22.60;22.67;22.75;22.79
sync,S3,1,"success, try/catch per level, nothing thrown",795265,1.27,1.09,0.0,166,131328,"ok (ok d=1)",1.09;1.13;1.14;1.16;1.17;1.18;1.18;1.19;1.21;1.24;1.25;1.25;1.27;1.27;1.28;1.29;1.29;1.29;1.29;1.29;1.29;1.30;1.31;1.31
sync,S3,4,"success, try/catch per level, nothing thrown",195321,4.84,4.38,0.0,0,132864,"ok (ok d=4)",4.38;4.42;4.49;4.51;4.54;4.56;4.59;4.65;4.73;4.78;4.79;4.80;4.84;4.90;4.90;5.15;5.15;5.25;5.32;5.32;5.37;5.39;5.40;5.52
sync,S3,16,"success, try/catch per level, nothing thrown",57060,18.65,17.12,0.0,125,139008,"ok (ok d=16)",17.12;17.23;17.23;17.25;17.28;17.35;17.47;17.57;17.62;17.76;17.78;18.19;18.65;19.06;20.34;20.72;21.00;21.10;21.47;21.65;21.92;21.99;22.68;23.06
sync,S4,1,"failure as struct result, checked per level",784555,1.31,1.21,0.0,375,51330816,"first of fail d=1",1.21;1.23;1.24;1.24;1.25;1.25;1.25;1.25;1.25;1.26;1.26;1.26;1.31;1.31;1.31;1.31;1.31;1.32;1.32;1.32;1.32;1.32;1.32;1.32
sync,S4,4,"failure as struct result, checked per level",168452,5.51,5.15,0.0,167,51330816,"first of fail d=4",5.15;5.18;5.19;5.20;5.22;5.27;5.28;5.32;5.33;5.40;5.43;5.47;5.51;5.56;5.57;5.60;5.66;5.66;5.71;5.78;5.82;5.84;5.93;5.99
sync,S4,16,"failure as struct result, checked per level",47006,21.94,20.72,0.0,209,51330816,"first of fail d=16",20.72;21.05;21.09;21.11;21.14;21.49;21.51;21.51;21.55;21.58;21.85;21.86;21.94;21.96;21.98;21.99;22.00;22.03;22.04;22.04;22.04;22.06;22.08;22.19
sync,S5,1,"throw new, caught once at the top",286,3591.40,3441.49,323.1,24625,51330816,"ok (fail d=1)",3441.49;3457.51;3457.90;3458.32;3468.73;3490.42;3492.77;3503.37;3503.90;3523.27;3523.84;3566.74;3591.40;3594.46;3603.40;3612.05;3616.13;3627.88;3632.96;3643.54;3674.35;3717.73;3726.34;3747.41
sync,S5,4,"throw new, caught once at the top",219,4809.48,4595.77,351.9,7667,51330816,"ok (fail d=4)",4595.77;4613.56;4624.79;4638.70;4645.00;4661.24;4665.95;4674.70;4681.56;4723.74;4742.63;4805.79;4809.48;4828.05;4860.61;4866.94;4879.28;4898.83;4938.57;4955.03;4956.24;4988.70;5012.01;5052.87
sync,S5,16,"throw new, caught once at the top",108,9859.14,9466.10,547.6,14584,51330816,"ok (fail d=16)",9466.10;9496.48;9536.41;9559.61;9568.96;9616.80;9645.25;9676.55;9739.58;9759.36;9835.02;9848.19;9859.14;9898.48;9918.36;9994.36;10005.64;10036.07;10051.70;10091.34;10114.20;10140.43;10190.64;10359.42
sync,S6,1,"throw new, catch + throw; per level",164,6515.18,6356.64,321.6,11500,563330816,"first of fail+handlers d=1",6356.64;6376.40;6382.43;6399.26;6423.18;6428.42;6460.97;6461.35;6477.93;6481.74;6483.87;6508.38;6515.18;6534.49;6539.22;6549.73;6555.67;6559.99;6594.99;6631.73;6642.50;6668.73;6783.98;6804.37
sync,S6,4,"throw new, catch + throw; per level",64,16150.22,15749.84,340.0,22000,2099330816,"first of fail+handlers d=4",15749.84;15817.06;15828.12;15936.20;15965.65;16001.47;16005.53;16021.89;16072.84;16106.85;16111.00;16134.20;16150.22;16155.36;16167.40;16248.13;16276.94;16308.76;16397.46;16419.92;16471.11;16627.20;16628.66;16715.82
sync,S6,16,"throw new, catch + throw; per level",19,55257.40,53809.49,544.0,58417,8243330816,"first of fail+handlers d=16",53809.49;54003.29;54013.16;54095.94;54485.48;54516.99;54552.62;54648.58;54706.68;54955.87;55044.68;55228.63;55257.40;55375.27;55414.19;55550.17;55765.61;55959.70;56052.36;56112.93;56151.31;56694.63;56767.54;56836.90
sync,S7,1,"throw a pre-allocated instance, caught at the top",290,3517.15,3419.45,158.9,7500,51330816,"ok (fail d=1)",3419.45;3437.09;3443.75;3446.44;3456.66;3460.02;3467.21;3467.24;3476.06;3477.32;3493.66;3500.65;3517.15;3517.64;3519.79;3527.14;3529.35;3551.22;3556.39;3562.02;3566.25;3568.46;3571.01;3581.56
sync,S7,4,"throw a pre-allocated instance, caught at the top",228,4732.23,4606.93,189.8,5833,51330816,"ok (fail d=4)",4606.93;4635.07;4640.81;4674.78;4675.16;4679.78;4693.17;4697.25;4699.61;4715.87;4719.37;4726.77;4732.23;4732.75;4738.60;4746.62;4757.13;4780.04;4787.49;4790.43;4795.09;4808.14;4814.21;4932.89
sync,S7,16,"throw a pre-allocated instance, caught at the top",106,9868.41,9318.59,388.8,13292,51330816,"ok (fail d=16)",9318.59;9336.09;9384.24;9420.60;9477.15;9479.31;9494.01;9538.22;9641.85;9681.70;9699.34;9780.22;9868.41;9942.12;9955.88;9973.02;9981.38;9988.60;10068.10;10072.18;10081.66;10180.77;10209.51;10239.24
sync,S8,1,"throw new, try/finally per level",157,6495.85,6375.93,322.9,10875,563330816,"ok (fail+handlers d=1)",6375.93;6394.97;6398.16;6411.26;6413.68;6418.32;6428.61;6432.39;6433.52;6453.16;6467.69;6495.12;6495.85;6524.55;6532.74;6540.57;6546.44;6591.13;6608.74;6623.08;6640.76;6650.28;6785.46;6793.36
sync,S8,4,"throw new, try/finally per level",60,16559.90,15887.67,340.0,17917,2099330816,"ok (fail+handlers d=4)",15887.67;15930.82;15948.00;15984.64;16047.14;16048.44;16061.72;16086.80;16160.51;16272.57;16508.59;16513.63;16559.90;16594.44;16786.11;16830.99;16857.29;16938.97;16987.94;17178.82;17237.07;17268.14;17404.43;17782.90
sync,S8,16,"throw new, try/finally per level",18,56699.36,54247.98,544.0,60958,8243330816,"ok (fail+handlers d=16)",54247.98;54251.17;54401.05;54422.17;54501.47;55131.65;55295.42;55626.74;55715.85;55893.81;56121.83;56129.62;56699.36;57066.27;57156.26;57471.94;57893.81;57951.69;58078.99;58232.65;58334.49;58588.24;58602.12;59491.89
sync,S5b,1,"S5 with 64 extra frames below the catching frame",180,5719.94,5120.51,1527.5,11500,51330816,"ok (fail d=1)",5120.51;5195.14;5243.20;5269.16;5281.80;5285.53;5304.83;5335.82;5437.99;5446.41;5476.77;5525.00;5719.94;5738.83;5751.91;5773.96;5827.03;5885.30;5909.58;5934.78;5969.50;6034.81;6063.14;6087.50
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",102,10095.28,9352.58,547.1,12083,51330816,"ok (fail d=16)",9352.58;9396.91;9476.20;9535.54;9579.81;9593.44;9601.10;9648.13;9685.20;9705.57;9721.30;9742.44;10095.28;10141.44;10192.04;10230.70;10264.04;10299.99;10335.94;10466.81;10488.41;10541.26;10572.30;10670.03
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",3063,362.70,215.12,940.0,10083,51330816,"first of capture",215.12;217.36;217.37;225.94;226.26;226.90;228.79;229.41;237.63;315.36;315.37;319.70;362.70;363.34;365.57;371.33;374.66;375.23;378.32;379.78;380.30;382.05;382.28;397.59
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",1321,855.53,478.15,2212.5,875,51330816,"ok (capture)",478.15;480.47;503.35;507.50;508.64;509.75;509.95;513.63;524.94;566.34;717.10;728.63;855.53;859.61;861.90;866.12;882.91;893.46;896.08;896.36;918.30;922.17;922.75;1042.04
UniTask,A1,2,"success, completed synchronously",60731,16.39,15.91,0.0,3209,131840,"first of async ok n=2",15.91;15.95;15.98;16.19;16.23;16.24;16.27;16.30;16.31;16.32;16.37;16.38;16.39;16.39;16.42;16.43;16.45;16.49;16.50;16.57;16.67;16.86;16.89;16.92
UniTask,A1,3,"success, completed synchronously",41875,24.93,23.82,0.0,125,132352,"first of async ok n=3",23.82;24.11;24.19;24.22;24.34;24.51;24.53;24.68;24.69;24.69;24.70;24.72;24.93;24.99;24.99;25.20;25.23;25.25;25.33;25.37;25.40;25.43;25.47;25.70
UniTask,A1,5,"success, completed synchronously",24407,41.47,40.36,0.0,208,133376,"first of async ok n=5",40.36;40.60;40.60;40.88;41.06;41.07;41.12;41.16;41.19;41.19;41.37;41.42;41.47;41.49;41.52;41.69;41.70;41.94;42.10;44.45;44.76;44.95;45.57;46.12
UniTask,A2,2,"success, innermost suspends once (Gate)",11708,99.22,95.26,0.0,8833,131840,"ok (async ok n=2)",95.26;96.36;96.37;96.41;96.46;96.73;97.39;97.48;97.67;98.02;98.13;98.94;99.22;99.52;100.24;100.52;100.95;101.03;101.16;101.24;101.38;102.36;109.43;145.70
UniTask,A2,3,"success, innermost suspends once (Gate)",7156,141.31,137.21,0.0,625,132352,"ok (async ok n=3)",137.21;137.44;137.67;138.47;138.79;139.29;139.75;140.08;140.08;140.26;140.81;141.22;141.31;141.80;142.02;142.74;142.94;142.99;143.23;143.96;144.18;145.43;148.50;157.97
UniTask,A2,5,"success, innermost suspends once (Gate)",4503,230.25,219.39,0.0,1375,133376,"ok (async ok n=5)",219.39;220.43;220.46;221.74;222.19;222.22;222.67;223.33;223.52;228.48;228.91;229.69;230.25;230.66;232.46;232.50;233.99;234.50;235.30;236.56;236.77;237.56;240.91;245.03
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",96,11188.15,10854.22,1053.3,42500,102530816,"first of async cancel n=2",10854.22;10902.45;10928.93;10973.90;10992.84;11080.13;11082.63;11089.41;11109.43;11113.23;11129.99;11138.13;11188.15;11192.71;11205.51;11236.87;11257.98;11361.38;11415.26;11423.99;11454.43;11455.62;11556.75;11933.10
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",72,15169.05,14622.54,1436.4,18750,102530816,"first of async cancel n=3",14622.54;14782.62;14791.74;14809.97;14831.16;14902.27;14916.31;14941.98;14988.06;15074.00;15130.14;15167.68;15169.05;15218.32;15237.99;15246.89;15311.55;15381.73;15414.78;15474.32;15491.97;15535.01;15715.49;16176.86
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",47,22852.73,22389.96,2280.0,25834,102530816,"first of async cancel n=5",22389.96;22453.57;22457.33;22556.62;22560.95;22569.26;22588.10;22637.19;22703.79;22763.29;22800.86;22840.21;22852.73;22893.73;22907.47;22943.15;23022.61;23098.07;23098.85;23108.49;23456.23;23580.78;23715.65;30932.85
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",59,17616.44,17307.91,724.0,29917,102530816,"ok (async cancel n=2)",17307.91;17435.38;17473.60;17474.85;17514.74;17537.61;17552.44;17559.68;17562.68;17574.06;17591.36;17607.17;17616.44;17656.60;17659.08;17706.75;17789.81;17804.20;17848.16;17881.00;17914.99;18354.17;18382.59;18407.66
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",41,25560.72,24510.42,976.0,26584,102530816,"ok (async cancel n=3)",24510.42;24808.69;24969.38;25041.80;25084.86;25128.81;25129.32;25182.68;25264.48;25290.91;25419.71;25498.85;25560.72;25595.66;25724.72;25728.79;25801.57;25975.61;25991.74;26046.49;26051.57;26077.10;26780.36;26911.46
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",27,40633.29,38739.78,1576.0,44583,102530816,"ok (async cancel n=5)",38739.78;38877.88;39043.21;39558.07;40003.09;40201.58;40240.55;40298.42;40494.79;40501.35;40524.31;40623.26;40633.29;40643.90;40680.17;41038.97;41049.00;41101.08;41189.24;41316.17;41580.25;41755.98;41877.51;42403.55
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",25255,45.55,43.89,63.8,1280917,102530816,"ok (async cancel n=2)",43.89;44.66;44.74;44.80;44.84;45.05;45.09;45.11;45.28;45.34;45.40;45.51;45.55;45.61;45.73;45.74;45.80;45.94;46.06;46.48;46.55;52.69;53.09;60.26
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",20181,56.71,54.15,63.8,250,102530816,"ok (async cancel n=3)",54.15;54.73;54.85;54.98;55.16;55.18;55.39;55.46;55.86;56.01;56.30;56.49;56.71;57.03;57.10;57.96;57.99;58.01;58.09;58.18;58.41;58.92;65.55;73.37
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",13371,83.59,77.18,63.8,417,102530816,"ok (async cancel n=5)",77.18;78.22;78.75;79.04;79.34;79.43;79.66;79.71;79.96;81.56;82.15;82.65;83.59;83.78;84.17;84.61;85.10;87.52;88.67;89.28;89.96;90.06;94.78;102.23
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",4813,237.09,228.01,195.2,121833,102530816,"ok (async cancel n=2)",228.01;229.15;230.53;230.93;232.32;232.72;233.66;233.92;235.36;236.40;236.86;236.93;237.09;237.17;237.25;237.48;238.31;241.21;246.96;248.71;263.00;265.65;301.44;305.67
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",3958,282.00,260.71,195.2,833,102530816,"ok (async cancel n=3)",260.71;273.23;273.41;274.10;275.78;276.78;277.26;279.35;279.98;281.23;281.53;281.55;282.00;282.41;284.00;284.06;284.24;284.29;284.42;289.84;294.82;295.75;305.03;323.61
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",2706,396.39,353.85,195.2,1458,102530816,"ok (async cancel n=5)",353.85;361.51;362.42;363.56;365.31;368.05;368.38;376.01;376.65;390.65;394.64;395.77;396.39;398.27;402.00;402.62;402.96;403.43;404.69;414.39;415.99;417.23;419.47;419.95
UniTask,A6v,2,"failure as struct result, synchronous",51838,20.81,20.04,0.0,417,51330816,"first of async fail n=2",20.04;20.44;20.50;20.55;20.63;20.65;20.70;20.75;20.75;20.76;20.76;20.78;20.81;20.84;20.84;20.85;20.92;20.96;21.02;21.03;21.05;21.08;21.09;21.19
UniTask,A6v,3,"failure as struct result, synchronous",31909,34.80,33.82,0.0,250,51330816,"first of async fail n=3",33.82;33.99;34.04;34.07;34.16;34.21;34.52;34.54;34.56;34.56;34.62;34.78;34.80;34.91;34.96;34.98;35.28;35.28;35.38;35.39;35.41;35.42;35.44;35.67
UniTask,A6v,5,"failure as struct result, synchronous",17545,60.73,58.75,0.0,166,51330816,"first of async fail n=5",58.75;59.50;59.88;59.91;60.08;60.29;60.33;60.53;60.59;60.68;60.70;60.70;60.73;60.73;60.78;60.79;61.04;61.14;61.18;61.28;61.45;61.82;62.68;62.93
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",94,11685.67,11358.21,2331.2,45875,51330816,"ok (async fail n=2)",11358.21;11399.60;11401.87;11469.08;11469.19;11469.47;11527.93;11552.14;11576.63;11605.33;11612.26;11662.96;11685.67;11728.17;11781.97;11796.49;11805.85;11815.05;11828.79;11976.67;12019.28;12044.94;12226.67;12286.57
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",65,16319.63,15929.09,3800.6,20916,51330816,"ok (async fail n=3)",15929.09;15929.81;16039.98;16044.55;16081.65;16115.46;16122.04;16135.49;16153.12;16155.05;16230.69;16280.69;16319.63;16331.49;16331.57;16516.27;16602.48;16698.08;16738.14;16757.61;16830.13;16914.83;16971.79;16986.62
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",41,25565.80,24764.36,7476.0,30917,51330816,"ok (async fail n=5)",24764.36;24857.98;25161.08;25176.57;25203.25;25203.51;25257.00;25306.02;25355.06;25356.58;25479.93;25537.34;25565.80;25660.70;25833.97;25929.88;26204.01;26383.25;26408.92;26460.49;26681.28;26800.43;26859.75;34848.32
Task,A1,2,"success, completed synchronously",20350,62.21,59.79,193.0,1017084,131840,"ok (async ok n=2)",59.79;60.10;60.16;60.43;60.91;61.27;61.33;61.37;61.42;61.52;62.10;62.15;62.21;62.27;62.28;62.87;64.15;64.99;76.32;76.39;76.95;78.10;80.21;80.41
Task,A1,3,"success, completed synchronously",13397,94.49,90.33,289.8,375,132352,"ok (async ok n=3)",90.33;90.95;90.96;91.65;92.41;92.42;92.47;92.66;93.08;93.47;93.48;94.09;94.49;94.88;95.12;95.15;96.15;97.35;97.45;116.50;117.29;117.49;119.67;120.42
Task,A1,5,"success, completed synchronously",8108,156.89,151.00,484.0,459,133376,"ok (async ok n=5)",151.00;151.73;152.32;152.54;152.73;152.83;153.74;154.23;154.30;154.81;155.02;156.78;156.89;158.14;158.21;159.18;160.45;161.39;194.23;196.10;198.78;198.95;202.93;203.12
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",72,14885.49,14424.12,3964.4,51709,102530816,"ok (async cancel n=2)",14424.12;14429.76;14438.51;14512.95;14541.02;14545.79;14557.36;14570.24;14604.09;14613.86;14720.12;14867.05;14885.49;14885.71;14974.61;15001.81;15066.41;15133.32;15149.74;15156.03;15185.47;15227.21;15279.44;15328.92
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",52,21088.44,20157.36,6736.0,24417,102530816,"ok (async cancel n=3)",20157.36;20179.59;20287.16;20336.14;20372.90;20407.65;20484.97;20521.04;20642.93;20780.25;20897.13;21013.52;21088.44;21151.84;21234.98;21481.77;21599.95;21651.34;21673.88;21765.12;21874.70;21979.67;22006.61;27257.72
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",31,33720.77,31945.56,14392.0,38292,102530816,"ok (async cancel n=5)",31945.56;31950.10;32037.97;32082.32;32114.25;32161.29;32335.18;32427.25;32587.37;32643.48;33374.50;33673.06;33720.77;33732.19;33830.81;33933.13;33969.26;34005.71;34037.97;34150.36;34453.97;34626.85;34917.67;44823.76
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",84,13406.93,12971.30,3846.1,165833,51330816,"ok (async fail n=2)",12971.30;12989.83;13023.93;13096.67;13126.18;13154.39;13192.21;13234.13;13291.73;13356.71;13371.59;13372.64;13406.93;13409.85;13455.36;13743.06;13827.26;13847.35;13877.48;13950.52;14099.27;14118.24;14974.20;15437.25
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",58,18880.75,18035.02,6628.0,27292,51330816,"ok (async fail n=3)",18035.02;18081.62;18152.48;18167.38;18325.70;18517.06;18649.24;18694.86;18743.35;18755.12;18788.17;18814.39;18880.75;18904.91;18936.42;18977.46;19331.63;19368.44;19428.97;19443.42;19597.43;19630.12;19794.36;24646.55
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",35,31421.43,29726.19,14196.0,34208,51330816,"ok (async fail n=5)",29726.19;29834.08;29912.95;30009.54;30146.28;30272.92;30300.90;30676.93;30695.83;30775.89;31319.79;31418.31;31421.43;31423.51;31500.00;31528.12;31642.71;31811.76;32152.38;32190.33;32432.58;32827.24;41242.42;41356.40
Awaitable,A1,2,"success, completed synchronously",4234,241.78,235.66,0.0,1798042,131840,"ok (async ok n=2)",235.66;237.80;238.03;238.08;238.27;238.45;238.97;239.04;239.33;240.93;241.15;241.64;241.78;242.09;242.31;242.80;242.81;243.32;243.52;243.77;244.56;245.40;247.39;247.89
Awaitable,A1,3,"success, completed synchronously",2657,395.48,391.46,0.0,5000,132352,"ok (async ok n=3)",391.46;391.59;392.04;392.38;392.56;392.58;393.72;394.90;395.06;395.23;395.26;395.42;395.48;395.98;396.74;397.75;398.00;399.16;399.43;399.87;400.23;400.57;403.35;408.61
Awaitable,A1,5,"success, completed synchronously",1614,667.31,645.31,0.0,4166,133376,"ok (async ok n=5)",645.31;645.99;650.86;654.88;655.00;657.08;657.90;658.23;662.50;664.25;665.83;667.11;667.31;667.61;667.76;668.25;668.31;669.04;669.28;671.07;673.30;673.66;676.80;677.48
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",40,27097.92,26061.72,2832.0,1525333,102530816,"ok (async cancel n=2)",26061.72;26125.40;26132.81;26222.00;26268.88;26407.30;26428.38;26507.81;26580.60;26638.80;26647.53;27083.47;27097.92;27180.60;27192.06;27237.50;27405.08;27412.49;27565.36;27569.01;27757.29;27767.97;28192.58;28765.23
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",26,38301.88,36278.44,4784.0,51417,102530816,"ok (async cancel n=3)",36278.44;37631.00;37882.82;37988.39;38028.24;38118.18;38126.00;38130.82;38164.27;38195.51;38211.54;38255.01;38301.88;38314.91;38553.29;38588.15;38622.81;38632.01;38736.18;39096.96;39969.15;40046.07;40346.75;40367.58
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",17,62174.34,60070.76,9948.0,68042,102530816,"ok (async cancel n=5)",60070.76;60254.60;60264.71;60338.54;60727.02;60962.01;61060.66;61392.77;61472.13;61552.10;62031.24;62072.00;62174.34;62240.81;62491.12;62707.71;62725.81;62787.68;63242.35;64470.29;64657.47;64694.23;64995.42;66032.18
```

<!-- run.sh: pass 1 of 3; waited 0s for 1-min load < 8 (saw 4.90); uptime before: 2:56  up 239 days,  8:57, 2 users, load averages: 4.90 4.75 5.58; uptime after: 2:57  up 239 days,  8:58, 2 users, load averages: 4.65 4.67 5.47; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
