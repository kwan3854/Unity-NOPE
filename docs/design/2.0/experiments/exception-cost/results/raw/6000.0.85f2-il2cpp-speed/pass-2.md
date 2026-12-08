## Unity 6000.0.85f2 player, IL2CPP

- Runtime: Mono Unity IL2CPP (Dec  8 2026 22:38:49); scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 1349900 ns, sample 2: 21600 ns, sample 3: 17800 ns, median of samples 11-40: 16800 ns (S5 shape at d = 4, caught by the calling frame; ahead-of-time compiled)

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
| S1 | 1 | success, plain int return | 771703 | 1.3 | 1.3 | 0 | 200 | first of ok d=1 |
| S1 | 4 | success, plain int return | 228460 | 5.7 | 4.7 | 0 | 200 | first of ok d=4 |
| S1 | 16 | success, plain int return | 55103 | 27.1 | 19.0 | 0 | 500 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 557560 | 1.6 | 1.6 | 0 | 400 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 160537 | 8.0 | 6.2 | 0 | 200 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 38242 | 26.0 | 25.4 | 0 | 100 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 874284 | 1.2 | 1.1 | 0 | 300 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 242791 | 4.4 | 4.1 | 0 | 100 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 57147 | 18.1 | 17.3 | 0 | 100 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 905766 | 1.1 | 1.1 | 0 | 400 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 203022 | 5.0 | 4.8 | 0 | 100 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 47615 | 21.3 | 20.7 | 0 | 100 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 113 | 9923.3 | 9025.3 | 374 | 34300 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 74 | 14563.5 | 13738.9 | 398 | 22400 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 25 | 39502.0 | 32921.0 | 588 | 42100 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 50 | 18736.5 | 16230.3 | 360 | 22200 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 23 | 47209.8 | 43152.2 | 392 | 60600 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 7 | 188980.4 | 153471.4 | 588 | 179100 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 107 | 10073.5 | 8936.8 | 156 | 40600 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 45 | 24390.6 | 13827.8 | 184 | 21400 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 30 | 35762.1 | 32608.8 | 384 | 45700 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 61 | 17939.8 | 16963.3 | 360 | 25700 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 23 | 45539.1 | 42476.6 | 392 | 51000 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 6 | 152595.8 | 147854.2 | 588 | 181600 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 92 | 12451.2 | 10935.1 | 1848 | 17800 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 23 | 34812.5 | 32759.2 | 588 | 111900 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 2021 | 529.5 | 278.3 | 899 | 23600 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 969 | 1178.0 | 549.6 | 1965 | 1100 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 49713 | 20.0 | 19.3 | 0 | 43600 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 34122 | 29.8 | 27.9 | 0 | 100 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 20547 | 48.0 | 46.1 | 0 | 300 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 6983 | 157.9 | 145.2 | 0 | 25100 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 4757 | 223.2 | 206.7 | 0 | 1200 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 2872 | 354.5 | 336.8 | 0 | 1600 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 30 | 32032.5 | 28472.9 | 1300 | 100800 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 24 | 41630.2 | 37487.0 | 1816 | 42700 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 17 | 87763.2 | 55933.1 | 2920 | 61700 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 18 | 54463.2 | 47050.0 | 768 | 363700 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 16 | 86102.3 | 65103.1 | 1024 | 69100 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 10 | 117627.5 | 99365.0 | 1616 | 186500 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 19085 | 90.6 | 55.3 | 64 | 1592600 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 15241 | 75.9 | 67.3 | 64 | 600 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 11752 | 104.3 | 88.6 | 64 | 400 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 4877 | 441.5 | 234.6 | 258 | 626900 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 3737 | 362.1 | 289.1 | 258 | 1500 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 2386 | 546.3 | 460.6 | 258 | 1000 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 45562 | 22.2 | 21.2 | 0 | 700 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 31285 | 32.9 | 32.2 | 0 | 500 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 17537 | 57.0 | 55.8 | 0 | 200 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 23 | 34671.7 | 29822.3 | 2552 | 117300 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 19 | 49061.8 | 40296.1 | 4096 | 51900 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 15 | 71684.2 | 66910.0 | 7804 | 75300 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 4302 | 257.7 | 220.6 | 257 | 285800 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 3169 | 352.3 | 340.5 | 386 | 700 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1789 | 609.1 | 579.4 | 644 | 800 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 28 | 45057.1 | 36794.6 | 3512 | 110300 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 20 | 58506.9 | 52445.0 | 5656 | 53900 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 13 | 108329.8 | 82601.0 | 10964 | 85300 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 32 | 68701.2 | 38645.3 | 3568 | 1690300 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 18 | 77780.6 | 45697.9 | 5760 | 183700 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 8 | 219917.2 | 103235.9 | 11156 | 349300 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 1817 | 625.9 | 568.2 | 0 | 77578200 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 1191 | 1025.9 | 857.2 | 0 | 5200 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 653 | 1580.9 | 1465.7 | 0 | 5600 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 15 | 77521.7 | 66803.3 | 2896 | 1018500 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 10 | 106067.5 | 97606.3 | 4744 | 123800 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 7 | 167067.9 | 156121.4 | 9432 | 160200 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",771703,1.29,1.28,0.0,200,131328,"first of ok d=1",1.28;1.28;1.28;1.28;1.28;1.28;1.28;1.28;1.28;1.29;1.29;1.29;1.29;1.29;1.29;1.30;1.31;1.31;1.31;1.32;1.32;1.33;1.33;1.34
sync,S1,4,"success, plain int return",228460,5.67,4.66,0.0,200,132864,"first of ok d=4",4.66;4.78;5.07;5.15;5.20;5.22;5.34;5.42;5.47;5.49;5.50;5.63;5.67;5.74;5.76;5.76;6.03;6.40;6.45;6.51;6.54;6.57;6.64;6.77
sync,S1,16,"success, plain int return",55103,27.09,18.98,0.0,500,139008,"first of ok d=16",18.98;20.55;20.75;20.86;20.88;21.38;21.53;21.85;21.89;21.91;21.92;22.11;27.09;32.76;32.90;33.18;33.26;34.57;35.59;37.06;39.81;47.42;105.91;133.04
sync,S2,1,"success, struct result checked per level",557560,1.61,1.55,0.0,400,131328,"ok (ok d=1)",1.55;1.57;1.57;1.57;1.57;1.58;1.58;1.59;1.59;1.60;1.60;1.61;1.61;1.61;1.62;1.64;1.64;1.64;1.65;1.66;1.68;1.68;1.71;1.72
sync,S2,4,"success, struct result checked per level",160537,7.97,6.15,0.0,200,132864,"ok (ok d=4)",6.15;6.27;6.31;6.33;6.35;6.41;6.42;6.42;6.43;6.53;6.58;6.59;7.97;8.34;8.51;8.71;9.47;9.48;10.98;11.10;11.20;12.26;13.26;20.86
sync,S2,16,"success, struct result checked per level",38242,25.97,25.37,0.0,100,139008,"ok (ok d=16)",25.37;25.60;25.64;25.68;25.71;25.72;25.74;25.77;25.85;25.92;25.95;25.96;25.97;25.99;25.99;26.00;26.05;26.23;26.55;26.87;26.89;27.04;27.50;28.40
sync,S3,1,"success, try/catch per level, nothing thrown",874284,1.18,1.06,0.0,300,131328,"ok (ok d=1)",1.06;1.09;1.09;1.09;1.10;1.10;1.11;1.11;1.11;1.15;1.16;1.16;1.18;1.19;1.19;1.19;1.19;1.19;1.19;1.23;1.23;1.26;1.27;1.28
sync,S3,4,"success, try/catch per level, nothing thrown",242791,4.43,4.10,0.0,100,132864,"ok (ok d=4)",4.10;4.11;4.11;4.12;4.12;4.14;4.20;4.24;4.24;4.31;4.34;4.36;4.43;4.43;4.51;4.52;4.52;4.54;4.56;4.62;4.65;4.69;4.70;4.74
sync,S3,16,"success, try/catch per level, nothing thrown",57147,18.14,17.35,0.0,100,139008,"ok (ok d=16)",17.35;17.52;17.56;17.78;17.79;17.85;17.93;17.93;17.95;18.10;18.12;18.13;18.14;18.15;18.25;18.37;18.46;19.01;19.55;19.59;21.72;23.81;27.03;42.02
sync,S4,1,"failure as struct result, checked per level",905766,1.13,1.11,0.0,400,51330816,"first of fail d=1",1.11;1.11;1.12;1.12;1.12;1.12;1.12;1.12;1.12;1.12;1.13;1.13;1.13;1.13;1.13;1.13;1.13;1.13;1.13;1.13;1.13;1.14;1.16;1.17
sync,S4,4,"failure as struct result, checked per level",203022,5.00,4.83,0.0,100,51330816,"first of fail d=4",4.83;4.85;4.86;4.86;4.91;4.93;4.95;4.97;4.98;4.98;4.99;5.00;5.00;5.00;5.02;5.02;5.02;5.02;5.03;5.04;5.06;5.06;5.06;5.16
sync,S4,16,"failure as struct result, checked per level",47615,21.31,20.73,0.0,100,51330816,"first of fail d=16",20.73;20.86;20.87;20.89;20.94;20.96;21.07;21.09;21.20;21.22;21.22;21.27;21.31;21.31;21.32;21.35;21.41;21.42;21.50;21.52;21.59;21.59;21.60;22.11
sync,S5,1,"throw new, caught once at the top",113,9923.34,9025.33,373.8,34300,51330816,"ok (fail d=1)",9025.33;9077.99;9078.87;9083.08;9126.77;9147.68;9162.72;9201.44;9208.52;9300.22;9311.06;9328.87;9923.34;10040.71;10199.78;10546.46;10552.77;10569.69;10734.07;10810.51;10934.40;10945.80;11049.78;11331.64
sync,S5,4,"throw new, caught once at the top",74,14563.51,13738.85,397.8,22400,51330816,"ok (fail d=4)",13738.85;13755.07;13893.41;13947.47;14009.46;14070.95;14192.74;14318.58;14442.57;14480.91;14520.10;14525.34;14563.51;14621.11;14645.95;14655.07;14688.85;14747.64;14952.70;15771.28;15896.28;15971.28;16081.59;16263.85
sync,S5,16,"throw new, caught once at the top",25,39502.00,32921.00,588.0,42100,51330816,"ok (fail d=16)",32921.00;32988.00;33033.50;33867.00;34149.50;34905.00;35150.50;36170.00;36653.00;37697.00;37994.50;38452.50;39502.00;39562.50;39606.00;39908.00;39973.00;40583.00;40664.00;40871.50;41508.00;41641.50;41891.00;42151.00
sync,S6,1,"throw new, catch + throw; per level",50,18736.50,16230.25,360.0,22200,563330816,"first of fail+handlers d=1",16230.25;16286.75;16370.00;16767.50;16894.50;17048.00;17418.50;17712.50;17932.75;18023.75;18266.25;18570.50;18736.50;19053.25;19116.75;19139.25;19380.00;19440.75;19460.25;19568.25;19954.50;22244.50;23295.75;23789.75
sync,S6,4,"throw new, catch + throw; per level",23,47209.78,43152.17,392.0,60600,2099330816,"first of fail+handlers d=4",43152.17;43158.15;43635.87;43775.00;44051.63;44308.15;44677.17;44686.96;46005.43;46236.41;46308.70;46582.07;47209.78;48939.13;49282.07;50221.74;50306.52;50561.41;51159.24;51239.67;52071.20;58341.30;58722.83;65989.13
sync,S6,16,"throw new, catch + throw; per level",7,188980.36,153471.43,588.0,179100,8243330816,"first of fail+handlers d=16",153471.43;154976.79;156682.14;157139.29;160217.86;169014.29;172648.21;173537.50;181416.07;182625.00;183528.57;187826.79;188980.36;197007.14;207082.14;215510.71;216430.36;233182.14;235819.64;268364.29;288810.71;291180.36;342821.43;365671.43
sync,S7,1,"throw a pre-allocated instance, caught at the top",107,10073.48,8936.80,155.5,40600,51330816,"ok (fail d=1)",8936.80;9043.11;9056.78;9071.03;9073.01;9221.96;9335.75;9409.11;9536.10;9560.40;9586.68;9969.04;10073.48;10230.96;10312.38;10523.36;10527.22;10570.79;10893.81;10980.72;11136.57;11141.00;12060.86;14737.03
sync,S7,4,"throw a pre-allocated instance, caught at the top",45,24390.56,13827.78,184.0,21400,51330816,"ok (fail d=4)",13827.78;13925.28;14136.67;14193.61;14216.94;14247.50;14429.44;14702.50;15005.28;15302.22;16866.94;19071.94;24390.56;24438.33;24845.56;25305.28;25662.50;27482.78;28131.39;28308.61;32085.28;34485.28;37741.67;44710.83
sync,S7,16,"throw a pre-allocated instance, caught at the top",30,35762.08,32608.75,384.0,45700,51330816,"ok (fail d=16)",32608.75;33094.17;33115.00;33294.58;34153.33;34305.83;34439.58;34582.92;34700.42;34731.67;34917.08;34987.50;35762.08;35848.75;36059.58;36075.00;36108.75;36335.83;36620.83;36918.75;37468.33;38662.08;38746.25;39733.75
sync,S8,1,"throw new, try/finally per level",61,17939.75,16963.32,360.0,25700,563330816,"ok (fail+handlers d=1)",16963.32;17074.18;17125.41;17145.70;17251.43;17601.84;17712.09;17750.20;17777.87;17790.78;17893.85;17896.93;17939.75;18140.16;18422.34;18747.13;19210.04;19320.90;19337.70;19342.83;19391.80;19409.63;19513.93;19741.80
sync,S8,4,"throw new, try/finally per level",23,45539.13,42476.63,392.0,51000,2099330816,"ok (fail+handlers d=4)",42476.63;42588.04;42617.39;43413.04;43507.61;43758.70;44035.87;44160.87;44319.57;44346.20;44610.87;44923.37;45539.13;45557.07;45744.02;45776.63;45833.70;45969.02;46935.33;47018.48;47654.89;47688.04;49125.54;50352.17
sync,S8,16,"throw new, try/finally per level",6,152595.83,147854.17,588.0,181600,8243330816,"ok (fail+handlers d=16)",147854.17;147895.83;148477.08;149308.33;150120.83;150472.92;150587.50;151202.08;151237.50;151458.33;151929.17;152016.67;152595.83;153462.50;153522.92;153600.00;155360.42;158666.67;163797.92;164156.25;172735.42;175522.92;179314.58;179481.25
sync,S5b,1,"S5 with 64 extra frames below the catching frame",92,12451.22,10935.05,1847.7,17800,51330816,"ok (fail d=1)",10935.05;10979.62;11362.36;11433.42;11819.57;11966.17;12048.91;12138.86;12317.93;12377.31;12383.15;12430.30;12451.22;12588.72;12617.80;12625.95;12667.26;12675.54;12683.83;12743.07;12837.23;12897.01;12996.33;26476.63
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",23,34812.50,32759.24,588.0,111900,51330816,"ok (fail d=16)",32759.24;32766.85;32800.00;33048.91;33363.04;33922.28;34005.98;34012.50;34149.46;34350.00;34436.96;34531.52;34812.50;34934.24;35115.76;35467.39;36214.67;36260.33;36607.07;36734.24;37142.39;37794.02;38476.09;42376.09
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",2021,529.47,278.32,899.0,23600,51330816,"first of capture",278.32;278.62;280.21;281.38;287.63;288.98;290.39;291.84;293.04;295.81;395.18;402.40;529.47;535.91;537.64;540.54;542.10;546.80;548.35;550.54;550.73;551.16;559.38;586.64
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",969,1177.98,549.61,1964.5,1100,51330816,"ok (capture)",549.61;563.52;564.53;569.84;574.60;574.86;584.43;587.71;614.15;639.63;809.74;839.93;1177.98;1188.82;1197.94;1199.26;1201.75;1203.28;1205.88;1207.89;1223.32;1224.02;1241.69;1326.60
UniTask,A1,2,"success, completed synchronously",49713,19.96,19.34,0.0,43600,131840,"first of async ok n=2",19.34;19.35;19.40;19.66;19.74;19.87;19.87;19.88;19.90;19.92;19.92;19.94;19.96;19.98;19.99;20.01;20.03;20.08;20.08;20.10;20.16;20.45;20.47;20.77
UniTask,A1,3,"success, completed synchronously",34122,29.77,27.88,0.0,100,132352,"first of async ok n=3",27.88;27.91;28.64;28.72;28.96;29.13;29.16;29.27;29.28;29.34;29.43;29.65;29.77;29.98;30.05;30.08;30.11;30.14;30.18;30.23;30.40;30.59;30.77;32.15
UniTask,A1,5,"success, completed synchronously",20547,47.96,46.13,0.0,300,133376,"first of async ok n=5",46.13;46.39;46.45;46.86;46.88;47.28;47.56;47.58;47.59;47.61;47.81;47.83;47.96;48.26;48.29;48.36;48.37;48.39;48.42;49.04;49.13;49.15;49.65;49.66
UniTask,A2,2,"success, innermost suspends once (Gate)",6983,157.91,145.23,0.0,25100,131840,"ok (async ok n=2)",145.23;146.97;146.97;147.04;147.56;147.84;148.29;148.69;148.83;149.24;150.40;155.12;157.91;159.20;159.94;160.58;160.82;161.06;162.26;163.47;166.03;171.26;171.95;196.10
UniTask,A2,3,"success, innermost suspends once (Gate)",4757,223.21,206.68,0.0,1200,132352,"ok (async ok n=3)",206.68;207.17;209.39;210.58;211.75;211.82;212.37;212.92;214.44;215.50;219.48;222.78;223.21;224.19;226.97;228.95;229.62;230.95;233.57;237.49;237.91;243.84;247.38;247.86
UniTask,A2,5,"success, innermost suspends once (Gate)",2872,354.53,336.78,0.0,1600,133376,"ok (async ok n=5)",336.78;337.30;339.42;339.65;344.00;344.11;345.80;346.69;350.22;353.39;353.99;354.24;354.53;357.37;360.76;361.59;361.98;364.54;367.91;380.45;384.02;387.77;394.28;397.40
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",30,32032.50,28472.92,1300.0,100800,102530816,"first of async cancel n=2",28472.92;29218.75;29225.00;29230.42;29421.67;29528.75;29650.00;30112.50;30149.17;30483.75;30829.58;31469.58;32032.50;32513.33;32741.25;33107.92;33316.25;33952.92;34018.75;34067.08;34408.33;34972.92;37607.08;40248.75
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",24,41630.21,37486.98,1816.0,42700,102530816,"first of async cancel n=3",37486.98;37596.35;37651.56;37977.08;38393.75;38528.65;38693.23;38907.29;38927.08;39415.63;40617.71;40683.33;41630.21;41654.17;42093.23;42445.83;42835.94;43558.85;43654.69;44288.54;44869.27;47989.58;50132.29;194553.13
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",17,87763.24,55933.09,2920.0,61700,102530816,"first of async cancel n=5",55933.09;55968.38;56001.47;56411.76;56502.21;56591.91;57550.00;57629.41;57640.44;58072.79;58631.62;65250.00;87763.24;88708.09;91505.15;97484.56;98727.94;101173.53;102131.62;111362.50;112163.24;120482.35;248845.59;907528.68
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",18,54463.19,47050.00,768.0,363700,102530816,"ok (async cancel n=2)",47050.00;47225.69;48003.47;48608.33;48848.61;49049.31;49909.03;50622.22;51060.42;51635.42;53218.75;54241.67;54463.19;54872.92;57122.92;58620.83;58687.50;60232.64;65104.17;66017.36;72935.42;74564.58;96530.56;139875.69
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",16,86102.34,65103.13,1024.0,69100,102530816,"ok (async cancel n=3)",65103.13;65395.31;67784.38;67989.06;67995.31;69345.31;69902.34;70283.59;70583.59;71679.69;73778.91;76230.47;86102.34;88141.41;94262.50;104390.63;107520.31;110663.28;115412.50;133114.84;133668.75;142326.56;146701.56;211618.75
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",10,117627.50,99365.00,1616.0,186500,102530816,"ok (async cancel n=5)",99365.00;99550.00;99956.25;100347.50;100465.00;101020.00;104242.50;107168.75;107471.25;110916.25;114265.00;115095.00;117627.50;119636.25;120565.00;121143.75;122142.50;145768.75;174128.75;187418.75;189717.50;193845.00;238628.75;240421.25
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",19085,90.63,55.30,64.0,1592600,102530816,"ok (async cancel n=2)",55.30;55.90;55.95;56.13;56.18;56.53;56.57;56.63;56.88;57.36;62.39;64.06;90.63;102.76;105.04;125.41;131.69;131.77;134.68;134.83;144.09;147.70;151.33;280.07
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",15241,75.90,67.32,64.0,600,102530816,"ok (async cancel n=3)",67.32;67.48;67.90;68.02;68.30;68.72;69.09;69.11;70.54;71.75;72.85;73.88;75.90;77.50;80.89;83.98;111.80;116.10;116.20;124.18;130.01;148.74;151.43;159.00
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",11752,104.25,88.61,64.0,400,102530816,"ok (async cancel n=5)",88.61;89.75;90.32;90.67;91.06;91.46;92.12;94.79;95.32;98.37;98.39;100.42;104.25;109.15;111.05;111.91;112.59;113.93;114.43;117.44;118.59;123.06;126.36;126.95
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",4877,441.49,234.56,258.3,626900,102530816,"ok (async cancel n=2)",234.56;238.81;239.60;245.79;245.87;256.02;257.49;262.01;270.00;282.52;282.64;289.12;441.49;441.57;450.41;457.68;514.63;519.58;524.35;566.74;646.99;659.63;660.17;685.64
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",3737,362.14,289.09,258.3,1500,102530816,"ok (async cancel n=3)",289.09;291.72;295.04;304.81;307.37;307.99;308.42;309.67;311.17;312.47;324.67;350.52;362.14;367.97;380.67;382.32;391.71;393.01;407.82;414.52;426.79;453.73;501.69;539.45
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",2386,546.32,460.58,258.3,1000,102530816,"ok (async cancel n=5)",460.58;461.03;465.08;466.79;472.30;477.31;480.45;496.11;502.58;507.32;509.07;540.92;546.32;572.97;588.85;591.66;610.27;615.28;621.30;636.09;667.71;860.08;1004.12;1068.81
UniTask,A6v,2,"failure as struct result, synchronous",45562,22.23,21.23,0.0,700,51330816,"first of async fail n=2",21.23;21.43;21.44;21.44;21.58;21.61;21.67;21.68;21.72;21.78;21.78;21.88;22.23;22.25;22.32;22.62;22.72;22.90;23.05;23.16;23.55;23.92;24.07;25.80
UniTask,A6v,3,"failure as struct result, synchronous",31285,32.92,32.19,0.0,500,51330816,"first of async fail n=3",32.19;32.43;32.50;32.60;32.62;32.72;32.75;32.83;32.85;32.88;32.90;32.91;32.92;32.96;33.00;33.02;33.03;33.06;33.12;33.24;34.05;35.58;38.08;38.84
UniTask,A6v,5,"failure as struct result, synchronous",17537,57.03,55.79,0.0,200,51330816,"first of async fail n=5",55.79;56.15;56.29;56.29;56.32;56.35;56.36;56.58;56.68;56.70;56.93;56.99;57.03;57.15;57.37;58.00;58.36;58.43;59.20;61.22;61.95;63.76;64.86;102.50
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",23,34671.74,29822.28,2552.0,117300,51330816,"ok (async fail n=2)",29822.28;30160.87;30166.85;30172.83;30215.76;30386.96;30401.63;30613.04;31452.72;31530.98;34294.57;34629.89;34671.74;35093.48;35622.28;37255.98;37655.43;37826.63;41688.59;42085.87;42865.22;44575.54;44717.39;67301.09
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",19,49061.84,40296.05,4096.0,51900,51330816,"ok (async fail n=3)",40296.05;40743.42;40985.53;41170.39;41328.95;41347.37;41590.13;41781.58;41830.26;42683.55;43417.11;44086.18;49061.84;49751.32;55993.42;58234.21;58305.26;58488.82;59710.53;59846.71;64169.74;75207.89;78862.50;93464.47
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",15,71684.17,66910.00,7804.0,75300,51330816,"ok (async fail n=5)",66910.00;67042.50;67624.17;67899.17;67920.00;68122.50;69137.50;70000.83;70777.50;70820.83;70915.83;71010.00;71684.17;72042.50;72412.50;73589.17;76265.83;76325.83;76586.67;76620.00;77819.17;78416.67;88071.67;91805.83
Task,A1,2,"success, completed synchronously",4302,257.71,220.60,257.0,285800,131840,"ok (async ok n=2)",220.60;223.71;225.55;230.20;231.67;235.88;245.53;245.65;253.29;253.88;255.00;256.67;257.71;262.10;263.69;265.18;268.22;278.45;313.84;318.67;334.31;349.06;361.71;397.79
Task,A1,3,"success, completed synchronously",3169,352.26,340.51,386.0,700,132352,"ok (async ok n=3)",340.51;340.75;343.02;345.57;347.23;347.99;348.23;349.35;349.43;349.87;351.09;351.60;352.26;352.44;352.61;352.72;353.68;353.95;359.88;364.57;371.47;419.46;419.69;457.56
Task,A1,5,"success, completed synchronously",1789,609.11,579.44,644.3,800,133376,"ok (async ok n=5)",579.44;580.91;583.30;588.33;590.84;591.21;592.34;595.12;597.25;597.70;603.10;605.62;609.11;610.56;610.95;611.63;615.63;618.39;637.70;648.28;664.27;718.84;732.85;840.58
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",28,45057.14,36794.64,3512.0,110300,102530816,"ok (async cancel n=2)",36794.64;37167.86;38399.11;38399.55;38791.96;39609.38;40662.05;40899.55;42180.36;42251.79;42517.41;44262.95;45057.14;45933.48;47902.68;51887.05;54039.29;54754.46;55492.86;55674.55;55764.73;58517.41;61858.93;72845.09
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",20,58506.88,52445.00,5656.0,53900,102530816,"ok (async cancel n=3)",52445.00;53633.75;54978.75;56071.25;56378.13;56579.38;56696.25;57012.50;57028.13;57186.88;57271.88;57773.13;58506.88;58563.75;58609.38;59017.50;59760.00;59780.63;60926.25;65752.50;83084.38;87117.50;107000.63;108571.25
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",13,108329.81,82600.96,10964.0,85300,102530816,"ok (async cancel n=5)",82600.96;87395.19;87779.81;88010.58;89142.31;90164.42;91108.65;91481.73;91861.54;94474.04;95300.00;95425.00;108329.81;109003.85;123560.58;125158.65;127716.35;128427.88;140965.38;152450.96;168431.73;204326.92;206802.88;215752.88
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",32,68701.17,38645.31,3568.0,1690300,51330816,"ok (async fail n=2)",38645.31;43889.06;46753.13;46952.73;51219.53;51736.33;53126.56;53953.52;55783.20;58146.09;67897.66;68346.09;68701.17;70430.47;74468.36;74756.64;78521.48;89061.33;90452.73;102442.58;115130.47;150497.66;152486.72;178245.70
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",18,77780.56,45697.92,5760.0,183700,51330816,"ok (async fail n=3)",45697.92;46427.78;47540.97;47975.69;50294.44;50455.56;51241.67;51774.31;51806.94;52391.67;57348.61;60585.42;77780.56;85872.22;88242.36;97530.56;105394.44;106642.36;106813.89;147843.75;227656.25;262482.64;345112.50;493026.39
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",8,219917.19,103235.94,11156.0,349300,51330816,"ok (async fail n=5)",103235.94;121826.56;128990.63;140492.19;155182.81;159467.19;166017.19;179334.38;184720.31;185781.25;197620.31;215985.94;219917.19;220329.69;225353.13;240759.38;265151.56;272390.63;301209.38;306135.94;314228.13;346603.13;351743.75;424498.44
Awaitable,A1,2,"success, completed synchronously",1817,625.93,568.18,0.0,77578200,131840,"ok (async ok n=2)",568.18;573.98;575.05;575.81;577.48;577.63;577.86;580.98;582.13;582.72;584.38;584.94;625.93;660.27;695.48;711.69;736.55;755.67;785.85;802.12;803.70;1001.47;1145.56;1225.57
Awaitable,A1,3,"success, completed synchronously",1191,1025.92,857.16,0.0,5200,132352,"ok (async ok n=3)",857.16;863.41;864.24;865.18;871.22;871.55;874.09;875.29;876.87;880.04;881.49;891.39;1025.92;1049.71;1136.24;1200.26;1212.24;1267.96;1278.83;1402.62;1537.62;1598.82;1686.20;1898.72
Awaitable,A1,5,"success, completed synchronously",653,1580.92,1465.68,0.0,5600,133376,"ok (async ok n=5)",1465.68;1467.42;1470.52;1477.76;1488.40;1489.85;1494.22;1496.48;1500.80;1512.63;1515.28;1517.76;1580.92;1609.07;1648.93;1719.35;1734.19;1761.93;1771.46;1812.92;1860.53;1862.54;1869.35;1895.81
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",15,77521.67,66803.33,2896.0,1018500,102530816,"ok (async cancel n=2)",66803.33;66986.67;70827.50;71774.17;72027.50;72941.67;74407.50;74503.33;74760.83;75450.83;75493.33;76252.50;77521.67;77849.17;80156.67;80540.00;80669.17;80810.00;81886.67;82125.00;83910.00;85730.83;86515.00;93890.00
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",10,106067.50,97606.25,4744.0,123800,102530816,"ok (async cancel n=3)",97606.25;100901.25;100935.00;101211.25;102652.50;102768.75;102965.00;102971.25;103721.25;104998.75;105018.75;105675.00;106067.50;106860.00;107227.50;108208.75;111517.50;113826.25;114425.00;114545.00;118121.25;118550.00;119350.00;121590.00
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",7,167067.86,156121.43,9432.0,160200,102530816,"ok (async cancel n=5)",156121.43;157935.71;159514.29;160930.36;161537.50;161789.29;162278.57;163048.21;163355.36;163578.57;163696.43;166887.50;167067.86;168269.64;169094.64;173167.86;176864.29;179048.21;181114.29;182201.79;184791.07;190085.71;198076.79;203657.14
```

<!-- run.sh: pass 2 of 3; waited 0s for 1-min load < 8 (saw 7.01); uptime before: 3:02  up 239 days,  9:03, 2 users, load averages: 7.01 5.92 5.76; uptime after: 3:03  up 239 days,  9:05, 2 users, load averages: 20.25 9.90 7.25; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
