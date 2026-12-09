## Unity 7000.0.0a23 player, IL2CPP

- Runtime: .NET 10.0.10-dev; scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 292125 ns, sample 2: 6625 ns, sample 3: 5041 ns, median of samples 11-40: 4792 ns (S5 shape at d = 4, caught by the calling frame; ahead-of-time compiled)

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
| S1 | 1 | success, plain int return | 790919 | 1.3 | 1.2 | 0 | 416 | first of ok d=1 |
| S1 | 4 | success, plain int return | 203970 | 5.2 | 4.8 | 0 | 83 | first of ok d=4 |
| S1 | 16 | success, plain int return | 55851 | 19.1 | 17.9 | 0 | 83 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 506134 | 2.0 | 1.7 | 0 | 459 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 170456 | 6.2 | 5.9 | 0 | 83 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 45544 | 22.1 | 21.4 | 0 | 208 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 990262 | 1.3 | 1.1 | 0 | 291 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 196771 | 5.4 | 4.9 | 0 | 208 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 47032 | 21.6 | 17.2 | 0 | 208 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 767829 | 1.3 | 1.2 | 0 | 416 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 199149 | 5.5 | 5.1 | 0 | 250 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 47436 | 21.4 | 20.6 | 0 | 167 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 280 | 3583.4 | 3415.9 | 323 | 31875 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 207 | 4866.4 | 4575.7 | 350 | 6667 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 104 | 9799.9 | 9425.3 | 549 | 11917 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 154 | 6512.8 | 6281.4 | 321 | 10750 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 63 | 16399.0 | 15913.9 | 340 | 19667 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 18 | 55933.2 | 54289.9 | 548 | 54959 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 294 | 3539.7 | 3394.8 | 159 | 7542 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 215 | 4710.1 | 4565.5 | 189 | 6083 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 104 | 9729.8 | 9240.4 | 389 | 12042 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 159 | 6553.0 | 6175.0 | 320 | 11542 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 61 | 16313.5 | 15864.3 | 340 | 19542 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 18 | 56631.9 | 52760.1 | 548 | 58500 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 185 | 5496.6 | 5231.1 | 1526 | 10458 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 101 | 9899.9 | 9475.5 | 547 | 11709 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 3478 | 321.6 | 213.8 | 940 | 15500 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 1582 | 778.0 | 473.0 | 2213 | 750 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 64376 | 16.0 | 15.5 | 0 | 3250 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 42242 | 23.9 | 23.2 | 0 | 125 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 25462 | 40.2 | 39.4 | 0 | 292 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 10842 | 96.8 | 94.7 | 0 | 9125 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 7248 | 142.1 | 137.3 | 0 | 875 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 4369 | 233.2 | 228.4 | 0 | 791 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 91 | 11217.0 | 10858.7 | 1058 | 44000 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 67 | 15011.0 | 14520.2 | 1440 | 21875 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 46 | 22566.2 | 22089.0 | 2288 | 27042 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 58 | 17761.3 | 17317.5 | 720 | 30083 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 41 | 24994.9 | 24337.8 | 972 | 27042 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 25 | 39498.1 | 38410.8 | 1572 | 43292 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 24213 | 43.7 | 40.9 | 64 | 572791 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 19641 | 55.3 | 52.8 | 64 | 375 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 12887 | 78.7 | 75.8 | 64 | 291 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 4655 | 239.9 | 224.2 | 196 | 151041 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 3993 | 280.4 | 257.1 | 196 | 1125 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 2773 | 388.3 | 350.2 | 196 | 2375 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 49742 | 20.8 | 20.4 | 0 | 541 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 29614 | 34.9 | 34.1 | 0 | 292 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 16954 | 61.0 | 59.8 | 0 | 292 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 88 | 12177.0 | 11636.0 | 2333 | 44041 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 62 | 16282.8 | 16119.6 | 3812 | 20083 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 41 | 25549.5 | 24396.5 | 7480 | 30292 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 19433 | 61.3 | 58.4 | 193 | 318166 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 13899 | 91.7 | 88.3 | 290 | 250 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 7413 | 152.4 | 147.5 | 484 | 417 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 72 | 14727.8 | 14341.5 | 3964 | 52375 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 50 | 20731.1 | 19827.9 | 6736 | 25958 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 31 | 33568.6 | 31697.2 | 14388 | 38000 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 79 | 13265.2 | 12826.7 | 3846 | 185417 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 52 | 19285.7 | 18352.9 | 6652 | 23292 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 35 | 30357.7 | 28762.5 | 14200 | 38834 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 4247 | 244.4 | 239.8 | 0 | 3001500 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 2590 | 394.9 | 390.8 | 0 | 3875 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1537 | 669.3 | 648.6 | 0 | 4917 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 38 | 26502.5 | 25574.7 | 2836 | 1488875 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 27 | 38414.0 | 37560.4 | 4788 | 43583 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 17 | 62801.5 | 60663.6 | 9952 | 68417 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",790919,1.28,1.24,0.0,416,131328,"first of ok d=1",1.24;1.25;1.25;1.25;1.25;1.25;1.26;1.27;1.27;1.27;1.27;1.28;1.28;1.28;1.28;1.28;1.28;1.28;1.28;1.29;1.29;1.29;1.29;1.29
sync,S1,4,"success, plain int return",203970,5.21,4.84,0.0,83,132864,"first of ok d=4",4.84;4.96;4.96;4.99;4.99;5.02;5.06;5.12;5.13;5.17;5.19;5.20;5.21;5.26;5.32;5.36;5.41;5.42;5.71;5.72;5.78;5.79;5.79;5.81
sync,S1,16,"success, plain int return",55851,19.10,17.86,0.0,83,139008,"first of ok d=16",17.86;17.93;17.98;18.09;18.09;18.09;18.15;18.16;18.29;18.31;18.36;18.39;19.10;19.16;19.25;19.46;19.54;19.99;20.18;20.47;20.86;21.44;21.55;21.57
sync,S2,1,"success, struct result checked per level",506134,1.99,1.75,0.0,459,131328,"ok (ok d=1)",1.75;1.76;1.79;1.80;1.87;1.91;1.93;1.93;1.94;1.98;1.98;1.98;1.99;1.99;1.99;2.00;2.00;2.00;2.00;2.01;2.01;2.02;2.03;2.04
sync,S2,4,"success, struct result checked per level",170456,6.20,5.86,0.0,83,132864,"ok (ok d=4)",5.86;5.96;6.00;6.05;6.06;6.07;6.09;6.10;6.16;6.18;6.18;6.20;6.20;6.22;6.23;6.29;6.30;6.33;6.35;6.43;6.44;6.45;6.46;6.59
sync,S2,16,"success, struct result checked per level",45544,22.12,21.44,0.0,208,139008,"ok (ok d=16)",21.44;21.61;21.61;21.64;21.72;21.75;21.76;21.82;21.85;21.86;21.89;21.98;22.12;22.12;22.16;22.21;22.22;22.23;22.25;22.29;22.30;22.32;22.33;22.35
sync,S3,1,"success, try/catch per level, nothing thrown",990262,1.26,1.12,0.0,291,131328,"ok (ok d=1)",1.12;1.14;1.15;1.19;1.19;1.21;1.22;1.24;1.25;1.25;1.25;1.25;1.26;1.26;1.26;1.26;1.27;1.28;1.28;1.28;1.28;1.28;1.29;1.29
sync,S3,4,"success, try/catch per level, nothing thrown",196771,5.40,4.87,0.0,208,132864,"ok (ok d=4)",4.87;4.92;5.00;5.00;5.12;5.13;5.16;5.16;5.17;5.28;5.30;5.30;5.40;5.42;5.46;5.52;5.53;5.61;5.65;5.67;5.77;5.83;5.84;5.91
sync,S3,16,"success, try/catch per level, nothing thrown",47032,21.63,17.21,0.0,208,139008,"ok (ok d=16)",17.21;17.29;20.37;20.69;20.76;20.86;20.94;20.95;21.03;21.11;21.14;21.60;21.63;21.66;21.66;21.67;21.67;21.72;21.79;21.83;21.96;22.23;22.76;22.94
sync,S4,1,"failure as struct result, checked per level",767829,1.30,1.24,0.0,416,51330816,"first of fail d=1",1.24;1.24;1.24;1.25;1.25;1.25;1.25;1.25;1.26;1.26;1.27;1.29;1.30;1.31;1.31;1.31;1.31;1.31;1.31;1.31;1.31;1.32;1.32;1.33
sync,S4,4,"failure as struct result, checked per level",199149,5.47,5.10,0.0,250,51330816,"first of fail d=4",5.10;5.11;5.23;5.27;5.28;5.28;5.31;5.37;5.37;5.41;5.41;5.46;5.47;5.49;5.50;5.55;5.58;5.61;5.62;5.68;5.68;5.68;5.87;5.95
sync,S4,16,"failure as struct result, checked per level",47436,21.43,20.58,0.0,167,51330816,"first of fail d=16",20.58;20.70;20.82;20.85;20.87;20.89;21.03;21.04;21.06;21.07;21.08;21.15;21.43;21.43;21.44;21.48;21.55;21.56;21.57;21.57;21.58;21.65;21.65;21.70
sync,S5,1,"throw new, caught once at the top",280,3583.41,3415.89,322.7,31875,51330816,"ok (fail d=1)",3415.89;3422.14;3427.18;3435.64;3436.01;3436.46;3466.95;3474.96;3480.04;3492.22;3507.07;3558.85;3583.41;3606.16;3606.77;3622.15;3622.58;3632.20;3642.24;3656.19;3658.22;3664.73;3676.88;3694.64
sync,S5,4,"throw new, caught once at the top",207,4866.37,4575.68,350.0,6667,51330816,"ok (fail d=4)",4575.68;4614.66;4658.21;4668.38;4675.72;4700.81;4723.88;4737.04;4760.24;4769.07;4769.65;4787.36;4866.37;4878.30;4890.27;4894.58;4894.88;4933.63;4960.93;4975.24;4975.49;4983.52;4994.94;5178.67
sync,S5,16,"throw new, caught once at the top",104,9799.93,9425.28,548.9,11917,51330816,"ok (fail d=16)",9425.28;9432.14;9444.46;9452.27;9453.78;9516.88;9521.99;9634.72;9667.07;9744.19;9752.66;9773.79;9799.93;9811.30;9825.87;9831.13;9878.16;9900.74;9922.58;10002.50;10156.80;10162.61;10176.78;10219.15
sync,S6,1,"throw new, catch + throw; per level",154,6512.82,6281.35,320.8,10750,563330816,"first of fail+handlers d=1",6281.35;6282.67;6315.00;6328.46;6329.85;6345.98;6350.07;6352.98;6360.08;6422.55;6443.55;6503.99;6512.82;6516.67;6546.13;6572.75;6608.36;6609.92;6629.97;6649.65;6667.21;6715.30;6747.74;6829.14
sync,S6,4,"throw new, catch + throw; per level",63,16398.97,15913.94,340.0,19667,2099330816,"first of fail+handlers d=4",15913.94;15932.21;15947.18;16030.34;16059.36;16063.24;16067.13;16115.25;16123.60;16137.57;16165.10;16177.99;16398.97;16403.93;16412.79;16454.12;16473.96;16498.35;16502.40;16619.63;16705.03;16810.19;16872.93;16913.11
sync,S6,16,"throw new, catch + throw; per level",18,55933.16,54289.94,548.0,54959,8243330816,"first of fail+handlers d=16",54289.94;54489.31;54772.86;55099.54;55129.06;55223.97;55250.87;55263.90;55370.10;55478.88;55600.98;55640.33;55933.16;56025.74;56085.35;56435.76;56552.95;56896.40;56964.69;57159.15;57244.78;57418.12;57624.43;57813.94
sync,S7,1,"throw a pre-allocated instance, caught at the top",294,3539.72,3394.75,159.3,7542,51330816,"ok (fail d=1)",3394.75;3469.97;3471.62;3474.30;3482.28;3489.16;3511.80;3514.07;3520.96;3521.60;3535.24;3535.71;3539.72;3542.07;3544.84;3549.51;3554.07;3555.70;3561.33;3587.34;3587.85;3593.64;3612.05;3616.43
sync,S7,4,"throw a pre-allocated instance, caught at the top",215,4710.08,4565.53,189.3,6083,51330816,"ok (fail d=4)",4565.53;4576.36;4598.06;4600.53;4638.64;4646.17;4657.17;4664.07;4669.72;4676.28;4692.73;4700.87;4710.08;4710.12;4733.67;4735.49;4758.92;4762.35;4773.45;4777.03;4806.23;4836.63;4838.93;4877.76
sync,S7,16,"throw a pre-allocated instance, caught at the top",104,9729.82,9240.44,388.9,12042,51330816,"ok (fail d=16)",9240.44;9323.92;9367.54;9375.80;9386.67;9406.55;9493.79;9530.40;9537.31;9592.50;9644.23;9680.99;9729.82;9779.95;9855.87;9903.40;9904.70;9924.13;9932.64;9933.44;9982.82;10115.63;10175.13;10195.97
sync,S8,1,"throw new, try/finally per level",159,6553.00,6175.02,320.4,11542,563330816,"ok (fail+handlers d=1)",6175.02;6232.97;6264.81;6278.43;6284.85;6296.74;6312.07;6365.86;6366.58;6382.34;6402.16;6504.72;6553.00;6586.41;6598.11;6606.75;6611.80;6616.88;6650.71;6720.19;6750.16;6762.15;6783.48;6882.21
sync,S8,4,"throw new, try/finally per level",61,16313.52,15864.33,340.0,19542,2099330816,"ok (fail+handlers d=4)",15864.33;15873.64;15913.17;15939.98;16013.32;16034.58;16035.86;16041.49;16071.47;16077.61;16200.91;16203.72;16313.52;16429.13;16501.96;16522.45;16533.98;16569.59;16594.60;16635.68;16792.26;17036.54;17061.48;17257.35
sync,S8,16,"throw new, try/finally per level",18,56631.94,52760.13,548.0,58500,8243330816,"ok (fail+handlers d=16)",52760.13;52900.17;52934.33;53041.38;53073.78;53298.62;53647.27;53700.51;53824.65;53845.19;54350.10;54736.11;56631.94;56721.37;56730.33;56779.80;56841.43;56899.89;56962.69;56986.10;57048.91;57059.32;57147.28;57410.88
sync,S5b,1,"S5 with 64 extra frames below the catching frame",185,5496.57,5231.05,1526.3,10458,51330816,"ok (fail d=1)",5231.05;5233.30;5262.72;5285.45;5291.02;5318.19;5329.70;5355.35;5378.27;5428.97;5441.19;5483.59;5496.57;5508.70;5560.53;5566.67;5585.81;5613.01;5629.28;5725.82;5743.78;5772.58;5786.32;5813.96
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",101,9899.91,9475.50,547.5,11709,51330816,"ok (fail d=16)",9475.50;9485.97;9507.22;9507.58;9509.49;9528.41;9538.73;9582.30;9594.57;9670.74;9752.22;9846.28;9899.91;9925.02;9970.14;9977.77;9988.29;10047.34;10147.48;10149.24;10159.03;10205.55;10262.38;10315.23
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",3478,321.57,213.84,940.2,15500,51330816,"first of capture",213.84;214.37;214.51;215.23;217.45;218.04;219.39;225.05;226.23;234.48;303.54;316.46;321.57;322.78;327.13;327.16;328.08;329.19;329.58;330.66;331.37;335.88;347.14;348.95
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",1582,777.98,472.98,2212.8,750,51330816,"ok (capture)",472.98;475.32;482.38;482.53;493.66;501.35;504.64;507.73;515.36;673.05;689.86;748.77;777.98;780.96;781.02;782.85;784.29;789.23;791.50;793.04;793.91;796.28;799.02;847.61
UniTask,A1,2,"success, completed synchronously",64376,16.02,15.52,0.0,3250,131840,"first of async ok n=2",15.52;15.56;15.70;15.77;15.79;15.86;15.87;15.90;15.91;15.94;15.96;15.98;16.02;16.05;16.10;16.11;16.12;16.28;16.31;16.32;16.37;16.44;16.47;16.49
UniTask,A1,3,"success, completed synchronously",42242,23.93,23.18,0.0,125,132352,"first of async ok n=3",23.18;23.52;23.58;23.69;23.69;23.70;23.79;23.82;23.85;23.87;23.89;23.90;23.93;23.94;23.94;23.94;23.95;23.95;23.96;24.10;24.14;24.22;24.27;24.40
UniTask,A1,5,"success, completed synchronously",25462,40.21,39.44,0.0,292,133376,"first of async ok n=5",39.44;39.44;39.46;39.68;39.76;39.82;39.92;39.95;40.04;40.11;40.15;40.18;40.21;40.30;40.41;40.44;40.47;40.47;40.48;40.50;40.62;40.71;40.76;40.92
UniTask,A2,2,"success, innermost suspends once (Gate)",10842,96.85,94.68,0.0,9125,131840,"ok (async ok n=2)",94.68;95.31;95.51;95.72;95.79;95.84;95.91;96.18;96.41;96.58;96.59;96.66;96.85;97.01;97.06;97.75;97.85;98.06;98.14;98.20;98.38;98.48;98.51;127.63
UniTask,A2,3,"success, innermost suspends once (Gate)",7248,142.07,137.34,0.0,875,132352,"ok (async ok n=3)",137.34;137.88;137.97;138.98;138.98;139.34;139.66;140.74;141.08;141.59;141.87;141.92;142.07;142.93;143.34;143.57;144.70;145.02;147.07;148.05;148.69;149.32;149.35;152.69
UniTask,A2,5,"success, innermost suspends once (Gate)",4369,233.22,228.37,0.0,791,133376,"ok (async ok n=5)",228.37;228.59;229.44;229.51;230.31;230.45;230.52;231.55;231.61;232.10;232.56;233.15;233.22;234.58;234.64;235.61;236.29;236.41;236.64;241.44;241.58;245.54;245.87;265.45
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",91,11217.04,10858.69,1057.8,44000,102530816,"first of async cancel n=2",10858.69;10887.08;10972.53;11019.00;11021.86;11036.29;11042.47;11087.23;11144.86;11189.62;11192.42;11216.40;11217.04;11220.81;11229.62;11232.66;11254.23;11266.83;11273.52;11372.59;11425.66;11525.07;11547.62;11642.91
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",67,15011.04,14520.21,1440.5,21875,102530816,"first of async cancel n=3",14520.21;14553.01;14626.63;14627.80;14636.82;14776.66;14840.49;14843.91;14957.40;14959.19;14983.21;14983.44;15011.04;15089.24;15249.15;15250.85;15269.43;15273.79;15374.77;15429.42;15588.15;15649.80;15696.05;15853.31
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",46,22566.23,22088.99,2288.0,27042,102530816,"first of async cancel n=5",22088.99;22206.63;22223.95;22226.23;22321.45;22346.35;22347.15;22364.70;22428.44;22433.65;22485.05;22540.08;22566.23;22589.57;22622.40;22777.06;22936.93;22994.23;23059.22;23072.35;23297.44;23555.48;23574.73;27267.77
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",58,17761.32,17317.53,720.0,30083,102530816,"ok (async cancel n=2)",17317.53;17326.24;17378.32;17435.70;17438.67;17441.99;17467.85;17505.74;17598.06;17685.71;17692.80;17721.89;17761.32;17900.68;17981.50;18006.02;18020.47;18029.09;18060.97;18149.79;18163.08;18304.24;18365.48;18514.64
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",41,24994.92,24337.78,972.0,27042,102530816,"ok (async cancel n=3)",24337.78;24417.81;24440.03;24515.11;24528.96;24568.72;24592.99;24644.43;24677.47;24793.06;24831.05;24871.70;24994.92;25032.14;25040.91;25069.36;25121.31;25179.76;25252.54;25274.65;25285.95;25289.00;25317.20;25914.25
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",25,39498.12,38410.83,1572.0,43292,102530816,"ok (async cancel n=5)",38410.83;38528.33;38543.75;38670.83;38766.46;38807.09;38923.33;38938.12;39208.75;39268.76;39363.12;39462.08;39498.12;39562.50;39581.87;39699.79;39782.08;39810.00;39825.42;39855.41;39948.54;40046.04;40167.50;40890.00
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",24213,43.68,40.94,64.0,572791,102530816,"ok (async cancel n=2)",40.94;42.18;42.55;42.67;42.87;42.96;43.11;43.12;43.29;43.31;43.63;43.63;43.68;43.84;44.04;44.09;44.15;44.18;44.39;45.38;50.11;52.46;55.68;56.05
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",19641,55.33,52.84,64.0,375,102530816,"ok (async cancel n=3)",52.84;52.96;53.12;53.24;53.43;54.84;54.85;54.99;55.12;55.13;55.18;55.24;55.33;55.39;55.42;55.43;55.48;55.50;55.59;55.79;56.26;65.67;65.94;70.24
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",12887,78.74,75.81,64.0,291,102530816,"ok (async cancel n=5)",75.81;77.04;77.40;77.48;77.51;77.61;77.64;77.80;77.91;78.19;78.51;78.52;78.74;79.17;79.60;79.67;80.41;80.79;80.87;81.03;81.23;81.74;81.95;97.92
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",4655,239.91,224.19,195.5,151041,102530816,"ok (async cancel n=2)",224.19;224.34;224.57;224.67;226.15;227.28;227.78;227.86;230.40;231.64;232.44;237.75;239.91;242.30;244.32;244.95;246.21;248.42;253.85;256.44;259.44;265.25;301.12;309.34
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",3993,280.36,257.06,195.5,1125,102530816,"ok (async cancel n=3)",257.06;271.82;272.38;275.17;276.08;276.73;277.22;277.49;277.99;278.05;279.77;279.83;280.36;280.58;281.51;281.91;281.95;287.99;290.21;290.22;293.60;298.96;334.14;347.33
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",2773,388.32,350.21,195.5,2375,102530816,"ok (async cancel n=5)",350.21;353.73;356.64;359.76;361.93;364.05;364.62;366.56;367.57;371.96;387.66;387.73;388.32;389.36;389.74;390.33;393.39;396.57;397.66;398.97;401.05;405.18;406.76;480.26
UniTask,A6v,2,"failure as struct result, synchronous",49742,20.81,20.42,0.0,541,51330816,"first of async fail n=2",20.42;20.47;20.49;20.50;20.55;20.56;20.67;20.67;20.69;20.69;20.71;20.77;20.81;20.91;21.02;21.02;21.02;21.06;21.09;21.14;21.18;21.22;21.33;21.47
UniTask,A6v,3,"failure as struct result, synchronous",29614,34.87,34.12,0.0,292,51330816,"first of async fail n=3",34.12;34.15;34.17;34.19;34.22;34.23;34.39;34.53;34.59;34.78;34.83;34.83;34.87;34.94;34.98;35.04;35.07;35.08;35.15;35.18;35.22;35.30;35.40;35.56
UniTask,A6v,5,"failure as struct result, synchronous",16954,61.05,59.84,0.0,292,51330816,"first of async fail n=5",59.84;59.94;60.00;60.02;60.09;60.13;60.17;60.32;60.46;60.79;60.84;60.94;61.05;61.09;61.18;61.27;61.32;61.50;61.61;61.76;62.30;64.23;65.26;67.39
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",88,12177.02,11635.95,2333.1,44041,51330816,"ok (async fail n=2)",11635.95;11677.20;11721.59;11754.38;11808.54;11938.39;11952.65;11959.58;12017.58;12019.06;12020.01;12168.14;12177.02;12179.51;12228.46;12324.63;12363.52;12380.80;12524.38;12598.13;12610.21;12742.13;12836.94;13236.09
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",62,16282.76,16119.62,3812.0,20083,51330816,"ok (async fail n=3)",16119.62;16150.54;16168.34;16182.79;16204.05;16211.36;16233.79;16237.90;16256.13;16260.33;16263.27;16263.94;16282.76;16312.92;16383.06;16484.29;16637.69;16755.21;16771.43;16805.11;16963.04;16963.96;17023.18;17054.02
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",41,25549.54,24396.47,7480.0,30292,51330816,"ok (async fail n=5)",24396.47;24575.20;24611.66;24650.66;24720.91;24731.32;25048.40;25095.91;25212.02;25215.45;25442.84;25530.23;25549.54;25574.95;25580.28;25626.90;25699.44;25772.23;25903.71;26090.20;26358.62;26495.30;26771.72;27084.99
Task,A1,2,"success, completed synchronously",19433,61.27,58.36,192.8,318166,131840,"ok (async ok n=2)",58.36;58.98;59.04;59.63;59.72;59.76;59.86;59.94;60.18;60.53;60.76;61.22;61.27;61.38;61.48;61.76;61.79;61.91;62.18;62.41;75.25;77.63;78.39;78.95
Task,A1,3,"success, completed synchronously",13899,91.73,88.33,289.8,250,132352,"ok (async ok n=3)",88.33;88.34;89.23;89.23;89.50;90.24;90.24;90.61;90.63;90.71;90.94;91.28;91.73;91.79;91.84;92.11;92.11;93.42;113.18;114.06;114.14;114.74;114.75;116.21
Task,A1,5,"success, completed synchronously",7413,152.38,147.47,484.0,417,133376,"ok (async ok n=5)",147.47;147.56;148.80;149.35;149.43;149.67;150.24;150.60;151.28;151.38;152.05;152.07;152.38;153.48;153.56;154.42;154.43;154.86;194.01;196.72;196.80;197.68;198.18;199.42
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",72,14727.80,14341.51,3964.4,52375,102530816,"ok (async cancel n=2)",14341.51;14410.37;14467.09;14509.77;14522.71;14524.02;14591.80;14608.72;14662.11;14665.44;14690.97;14714.84;14727.80;14741.25;14810.76;15107.21;15119.43;15176.72;15191.19;15248.26;15328.34;15365.74;15381.58;15407.77
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",50,20731.14,19827.92,6736.0,25958,102530816,"ok (async cancel n=3)",19827.92;19926.56;20053.65;20065.52;20128.85;20208.23;20286.46;20382.50;20465.52;20475.52;20540.84;20584.16;20731.14;20771.88;20782.61;21044.17;21125.42;21242.19;21340.21;21392.71;21488.96;21533.96;21581.35;21603.65
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",31,33568.55,31697.24,14388.0,38000,102530816,"ok (async cancel n=5)",31697.24;32141.12;32164.48;32248.16;32280.91;32341.06;32621.81;32824.77;33251.01;33259.41;33353.33;33445.39;33568.55;33662.31;33804.94;33867.60;33882.40;34171.21;34196.90;34357.36;34734.38;34807.29;43660.45;45244.96
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",79,13265.16,12826.68,3846.5,185417,51330816,"ok (async fail n=2)",12826.68;12859.44;12883.24;12901.70;12926.62;12940.47;13007.19;13019.71;13143.92;13168.32;13221.12;13256.39;13265.16;13348.56;13355.42;13363.39;13429.65;13476.59;13565.00;13579.64;13669.56;13677.15;13852.78;13912.78
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",52,19285.66,18352.87,6652.0,23292,51330816,"ok (async fail n=3)",18352.87;18463.54;18583.54;18591.05;18680.29;18802.88;18815.41;18912.96;19010.12;19045.27;19132.92;19200.12;19285.66;19335.44;19369.09;19381.51;19649.64;19817.61;19899.74;19972.26;19982.47;19985.78;20134.72;20203.53
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",35,30357.74,28762.50,14200.0,38834,51330816,"ok (async fail n=5)",28762.50;28951.64;28959.22;29585.12;29914.88;29941.52;29993.31;30044.49;30125.15;30193.45;30204.16;30316.97;30357.74;30422.47;30576.64;30901.64;30967.86;31079.61;31178.26;31209.08;31499.55;31554.02;31613.84;31743.46
Awaitable,A1,2,"success, completed synchronously",4247,244.38,239.75,0.0,3001500,131840,"ok (async ok n=2)",239.75;239.89;240.33;240.66;240.68;240.85;241.20;241.91;242.40;242.81;243.32;243.70;244.38;244.97;246.13;246.42;247.01;247.25;247.63;247.91;248.15;248.59;248.91;250.05
Awaitable,A1,3,"success, completed synchronously",2590,394.86,390.84,0.0,3875,132352,"ok (async ok n=3)",390.84;391.37;391.41;391.63;392.19;392.41;393.03;393.13;393.97;394.22;394.56;394.75;394.86;396.10;397.19;397.92;398.47;398.97;399.15;401.19;401.46;402.55;404.61;410.60
Awaitable,A1,5,"success, completed synchronously",1537,669.28,648.58,0.0,4917,133376,"ok (async ok n=5)",648.58;649.12;649.56;649.72;650.77;650.95;651.12;654.43;656.24;656.68;657.29;663.58;669.28;669.82;672.34;673.88;674.72;675.49;676.44;678.31;678.64;681.47;689.75;691.95
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",38,26502.46,25574.70,2836.0,1488875,102530816,"ok (async cancel n=2)",25574.70;25610.61;25715.05;25747.26;25753.98;25836.35;25968.07;26067.03;26110.47;26350.74;26379.80;26428.18;26502.46;26535.64;26587.71;26668.04;26697.09;26724.37;26731.09;26734.65;27100.88;27188.05;27558.53;27848.55
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",27,38413.97,37560.37,4788.0,43583,102530816,"ok (async cancel n=3)",37560.37;37590.28;37601.86;37701.39;38022.38;38053.43;38061.34;38070.60;38186.54;38217.59;38270.05;38379.82;38413.97;38420.14;38467.02;38520.26;38760.61;38958.52;39062.31;39201.98;39361.31;39362.65;39518.33;40476.28
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",17,62801.46,60663.62,9952.0,68417,102530816,"ok (async cancel n=5)",60663.62;61034.62;61080.27;61144.31;61355.10;61661.46;61870.40;62017.79;62075.97;62221.82;62533.40;62679.84;62801.46;63151.04;63218.45;63218.75;63273.29;63371.63;64121.64;64175.54;64601.12;64913.91;65543.20;66539.82
```

<!-- run.sh: pass 2 of 3; waited 0s for 1-min load < 8 (saw 5.73); uptime before: 3:01  up 239 days,  9:02, 2 users, load averages: 5.73 5.05 5.43; uptime after: 3:02  up 239 days,  9:03, 2 users, load averages: 7.01 5.92 5.76; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
