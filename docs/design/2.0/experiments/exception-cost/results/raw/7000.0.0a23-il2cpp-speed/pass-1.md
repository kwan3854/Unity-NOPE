## Unity 7000.0.0a23 player, IL2CPP

- Runtime: .NET 10.0.10-dev; scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 120125 ns, sample 2: 6917 ns, sample 3: 5833 ns, median of samples 11-40: 5541 ns (S5 shape at d = 4, caught by the calling frame; ahead-of-time compiled)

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
| S1 | 1 | success, plain int return | 617875 | 3.6 | 1.9 | 0 | 1834 | first of ok d=1 |
| S1 | 4 | success, plain int return | 173127 | 26.4 | 7.7 | 0 | 208 | first of ok d=4 |
| S1 | 16 | success, plain int return | 42966 | 67.5 | 30.2 | 0 | 333 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 452147 | 5.0 | 2.5 | 0 | 3208 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 143242 | 36.4 | 10.3 | 0 | 250 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 39904 | 172.5 | 33.8 | 0 | 333 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 819352 | 5.5 | 1.4 | 0 | 2625 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 163215 | 17.6 | 6.4 | 0 | 750 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 37990 | 162.8 | 31.5 | 0 | 209 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 452003 | 2.6 | 1.7 | 0 | 292 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 115605 | 15.1 | 7.5 | 0 | 458 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 39695 | 56.9 | 28.8 | 0 | 458 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 230 | 8221.8 | 5073.8 | 323 | 176042 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 168 | 9953.7 | 5817.1 | 350 | 24792 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 48 | 20815.0 | 13466.1 | 548 | 88042 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 96 | 31531.2 | 9993.1 | 320 | 144667 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 25 | 85303.3 | 23984.8 | 340 | 24209 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 14 | 353927.8 | 94318.8 | 548 | 160917 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 184 | 8911.6 | 4504.8 | 159 | 9959 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 166 | 9771.3 | 6017.8 | 188 | 37166 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 78 | 27832.3 | 13925.0 | 387 | 15834 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 52 | 19044.8 | 8797.5 | 316 | 18542 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 52 | 53460.5 | 20147.3 | 340 | 50625 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 12 | 282940.1 | 73470.1 | 548 | 157583 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 124 | 20221.3 | 8507.0 | 1526 | 28000 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 40 | 25988.0 | 13274.7 | 548 | 18791 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 3521 | 1497.9 | 391.2 | 940 | 45458 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 358 | 1689.3 | 768.8 | 2210 | 3000 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 47488 | 42.2 | 21.1 | 0 | 26708 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 33061 | 74.8 | 32.6 | 0 | 541 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 19209 | 103.2 | 56.0 | 0 | 250 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 6979 | 235.2 | 149.8 | 0 | 60958 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 4408 | 590.0 | 286.1 | 0 | 3167 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 2087 | 744.9 | 370.0 | 0 | 3125 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 42 | 19905.9 | 14697.2 | 1048 | 24473750 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 28 | 70987.9 | 24689.7 | 1444 | 27792 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 18 | 112727.4 | 29028.4 | 2288 | 51708 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 25 | 42425.0 | 23032.7 | 720 | 79208 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 28 | 76581.3 | 33991.5 | 972 | 59708 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 20 | 147334.4 | 54682.6 | 1572 | 69958 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 18349 | 104.0 | 62.6 | 64 | 8471084 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 14270 | 236.1 | 74.6 | 64 | 1833 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 8625 | 196.4 | 103.7 | 64 | 4084 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 2938 | 878.2 | 347.7 | 196 | 2134083 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 2187 | 1151.6 | 435.4 | 196 | 11750 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 1110 | 1224.4 | 517.5 | 196 | 17750 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 12564 | 36.7 | 29.2 | 0 | 959 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 23939 | 68.3 | 47.2 | 0 | 500 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 12777 | 242.6 | 81.5 | 0 | 750 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 55 | 24828.0 | 16268.1 | 2316 | 4621375 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 47 | 113068.8 | 24299.6 | 3816 | 46208 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 29 | 47659.5 | 33072.0 | 7484 | 72084 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 8496 | 132.0 | 78.4 | 193 | 108125 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 7930 | 441.1 | 162.2 | 290 | 1333 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 4676 | 381.4 | 200.3 | 484 | 666 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 53 | 47729.5 | 20156.9 | 3948 | 276542 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 19 | 68726.4 | 30477.5 | 6732 | 49792 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 18 | 175167.5 | 55090.3 | 14388 | 53250 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 56 | 68693.1 | 20153.0 | 3828 | 2873000 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 17 | 52442.7 | 30160.2 | 6636 | 83167 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 17 | 107412.1 | 42896.1 | 14216 | 56459 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 3114 | 732.5 | 312.2 | 0 | 2601875 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 2026 | 2865.9 | 505.8 | 0 | 5875 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1252 | 2235.1 | 836.7 | 0 | 11917 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 16 | 111988.9 | 35538.7 | 2836 | 217709 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 13 | 210515.2 | 55991.2 | 4788 | 139459 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 11 | 335037.9 | 105717.8 | 9952 | 99708 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",617875,3.61,1.92,0.0,1834,131328,"first of ok d=1",1.92;1.99;2.01;2.07;2.12;2.15;2.20;2.54;2.66;2.70;2.98;3.23;3.61;3.80;4.41;4.98;5.76;7.93;9.90;15.63;16.61;19.77;20.62;21.76
sync,S1,4,"success, plain int return",173127,26.36,7.65,0.0,208,132864,"first of ok d=4",7.65;9.13;10.20;12.29;14.31;15.66;15.81;16.29;16.61;17.49;20.71;23.62;26.36;28.26;28.44;31.64;32.00;33.21;33.93;49.39;51.97;57.29;59.26;92.36
sync,S1,16,"success, plain int return",42966,67.50,30.15,0.0,333,139008,"first of ok d=16",30.15;32.85;37.56;38.30;39.66;40.06;41.27;42.72;45.39;49.33;53.29;55.94;67.50;68.79;75.84;82.97;117.76;143.18;176.66;192.74;234.18;269.07;322.45;551.77
sync,S2,1,"success, struct result checked per level",452147,5.02,2.50,0.0,3208,131328,"ok (ok d=1)",2.50;2.55;3.01;3.03;3.44;3.82;3.89;4.06;4.29;4.31;4.47;4.91;5.02;5.55;5.83;7.38;9.11;12.46;14.87;16.02;17.83;24.16;29.13;69.72
sync,S2,4,"success, struct result checked per level",143242,36.37,10.25,0.0,250,132864,"ok (ok d=4)",10.25;10.28;10.69;12.17;12.62;13.19;14.03;19.36;23.18;25.11;25.65;26.37;36.37;36.42;43.27;44.66;53.48;67.43;84.42;95.98;130.78;138.58;208.72;525.43
sync,S2,16,"success, struct result checked per level",39904,172.48,33.78,0.0,333,139008,"ok (ok d=16)",33.78;38.18;57.16;59.02;62.79;66.28;74.27;76.66;78.61;116.77;120.02;167.74;172.48;188.39;195.09;233.08;266.70;332.65;378.52;402.80;445.03;605.10;638.51;1165.15
sync,S3,1,"success, try/catch per level, nothing thrown",819352,5.52,1.45,0.0,2625,131328,"ok (ok d=1)",1.45;1.58;1.68;1.72;2.01;2.15;2.37;2.77;2.83;3.65;3.67;5.05;5.52;6.05;10.79;12.43;13.67;14.56;19.49;20.82;22.10;25.94;28.58;44.27
sync,S3,4,"success, try/catch per level, nothing thrown",163215,17.62,6.42,0.0,750,132864,"ok (ok d=4)",6.42;6.98;8.66;9.58;9.80;9.87;10.19;10.28;10.54;11.99;12.32;15.10;17.62;23.72;26.35;30.09;34.23;35.59;41.01;50.44;63.34;84.14;102.03;187.28
sync,S3,16,"success, try/catch per level, nothing thrown",37990,162.75,31.49,0.0,209,139008,"ok (ok d=16)",31.49;33.90;35.64;36.97;41.76;49.72;53.88;70.44;87.99;114.61;119.33;150.61;162.75;182.60;205.26;206.49;227.49;247.22;306.33;428.77;439.64;483.68;578.72;639.16
sync,S4,1,"failure as struct result, checked per level",452003,2.56,1.73,0.0,292,51330816,"first of fail d=1",1.73;1.86;1.86;1.88;2.02;2.03;2.14;2.18;2.23;2.44;2.46;2.47;2.56;2.72;3.45;3.64;3.80;5.20;8.24;8.32;9.44;13.66;26.59;37.08
sync,S4,4,"failure as struct result, checked per level",115605,15.11,7.50,0.0,458,51330816,"first of fail d=4",7.50;7.89;8.05;8.97;9.94;10.21;10.64;10.96;11.71;11.98;12.85;15.09;15.11;15.83;16.05;16.06;20.45;21.39;31.07;34.85;95.50;103.19;124.51;164.77
sync,S4,16,"failure as struct result, checked per level",39695,56.85,28.77,0.0,458,51330816,"first of fail d=16",28.77;30.98;32.61;36.06;37.31;39.21;39.88;43.65;45.34;46.44;47.59;54.31;56.85;57.71;63.46;70.58;71.42;75.95;141.39;208.32;240.18;260.09;304.92;539.10
sync,S5,1,"throw new, caught once at the top",230,8221.83,5073.82,322.8,176042,51330816,"ok (fail d=1)",5073.82;5148.69;5333.18;5372.55;5796.90;5809.42;6065.74;6386.89;6660.73;6893.32;7222.83;7626.99;8221.83;8236.53;8764.18;10084.83;10165.58;12136.62;13636.57;32538.63;36917.53;79060.71;88963.02;100197.76
sync,S5,4,"throw new, caught once at the top",168,9953.71,5817.09,350.5,24792,51330816,"ok (fail d=4)",5817.09;5965.65;6013.30;7185.51;7568.92;7856.96;7896.45;8445.56;8494.89;8663.26;8783.64;9383.87;9953.71;9995.44;10422.31;12456.41;13805.52;14628.04;16187.07;19165.70;20870.26;75679.91;90641.62;117719.18
sync,S5,16,"throw new, caught once at the top",48,20814.99,13466.15,548.0,88042,51330816,"ok (fail d=16)",13466.15;13567.06;15097.01;15435.98;15604.93;15845.38;17430.01;17499.57;17517.68;19045.47;19727.10;20504.88;20814.99;21456.06;25452.90;36957.14;41905.49;42621.21;44919.28;51534.61;56934.57;78746.42;357869.15;375757.70
sync,S6,1,"throw new, catch + throw; per level",96,31531.25,9993.11,320.0,144667,563330816,"first of fail+handlers d=1",9993.11;10056.75;10362.90;12182.45;15307.62;17367.51;17587.78;17842.45;18985.73;22073.35;23512.75;28553.01;31531.25;31701.12;46272.89;49328.18;70839.63;71535.81;126917.64;156319.07;190823.84;234923.50;283801.59;318725.32
sync,S6,4,"throw new, catch + throw; per level",25,85303.34,23984.79,340.0,24209,2099330816,"first of fail+handlers d=4",23984.79;25862.28;26096.67;27882.72;28529.15;33083.94;36389.58;36521.88;36662.29;46532.08;59775.21;85272.49;85303.34;91738.96;107533.96;112657.92;123598.34;159145.01;194554.58;244243.96;279997.09;557543.12;634722.92;742669.80
sync,S6,16,"throw new, catch + throw; per level",14,353927.84,94318.81,548.0,160917,8243330816,"first of fail+handlers d=16",94318.81;100016.73;106938.97;108838.18;116678.95;131317.71;131978.05;161581.85;171901.43;219922.62;252975.45;301688.60;353927.84;385187.88;458177.47;458784.25;774658.12;829218.38;894661.83;903653.64;1217216.89;1348978.79;1608845.62;2276128.71
sync,S7,1,"throw a pre-allocated instance, caught at the top",184,8911.57,4504.78,158.6,9959,51330816,"ok (fail d=1)",4504.78;4797.04;4802.65;4872.06;4988.59;5018.26;5176.43;5346.98;6111.72;6164.03;6409.62;7658.71;8911.57;15710.83;20698.76;20834.38;26987.94;28673.29;34852.33;35525.48;40216.26;42518.82;87698.28;96657.58
sync,S7,4,"throw a pre-allocated instance, caught at the top",166,9771.27,6017.82,188.1,37166,51330816,"ok (fail d=4)",6017.82;6113.30;6388.74;6461.57;6616.75;7096.10;7110.44;7164.00;7600.15;7737.89;7979.35;9437.12;9771.27;9857.68;14076.43;14360.82;16857.49;25105.89;33736.26;51292.95;59927.90;64240.81;106093.91;159477.66
sync,S7,16,"throw a pre-allocated instance, caught at the top",78,27832.27,13925.01,387.3,15834,51330816,"ok (fail d=16)",13925.01;14832.47;15775.71;16042.27;16286.46;16568.84;18418.20;18738.05;24316.31;25209.00;26880.94;26978.03;27832.27;29488.32;30347.89;65395.63;92346.08;124929.15;136460.34;160008.28;194504.74;211448.32;213175.62;469138.09
sync,S8,1,"throw new, try/finally per level",52,19044.78,8797.48,316.0,18542,563330816,"ok (fail+handlers d=1)",8797.48;9011.92;9909.25;11523.23;11606.36;11915.67;12288.16;14336.64;15202.72;16014.62;17696.51;18734.58;19044.78;20336.24;22490.28;45498.50;50993.59;55912.25;57460.44;60199.93;76183.59;79261.62;113529.85;203537.26
sync,S8,4,"throw new, try/finally per level",52,53460.54,20147.33,340.0,50625,2099330816,"ok (fail+handlers d=4)",20147.33;21550.68;25848.46;26551.38;28011.42;30025.04;31275.95;44743.29;47088.04;47701.42;49883.01;53370.50;53460.54;55497.00;57378.70;59640.73;71034.75;94470.05;166272.44;167553.99;286939.20;311756.01;382928.69;494509.91
sync,S8,16,"throw new, try/finally per level",12,282940.09,73470.05,548.0,157583,8243330816,"ok (fail+handlers d=16)",73470.05;76938.80;85820.74;105326.82;114869.36;118814.24;122750.02;146374.56;165286.04;197539.92;219809.04;234413.65;282940.09;283634.54;363953.12;385809.03;392681.44;405555.56;405618.92;507175.33;531312.07;792839.40;992412.74;2335310.76
sync,S5b,1,"S5 with 64 extra frames below the catching frame",124,20221.27,8507.01,1525.7,28000,51330816,"ok (fail d=1)",8507.01;9456.82;11433.64;11705.35;13056.33;14213.37;14991.01;15944.35;16870.09;17196.70;17898.94;18801.07;20221.27;22264.03;22700.14;23145.83;24924.48;25545.49;27293.52;27847.91;29173.22;81515.79;99212.07;122955.98
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",40,25988.02,13274.74,548.0,18791,51330816,"ok (fail d=16)",13274.74;14136.85;14498.44;16706.12;16717.45;20202.22;20328.91;20444.14;20629.95;20948.70;21025.65;24090.10;25988.02;27342.44;39056.25;44615.49;53666.27;64083.73;65962.77;76152.34;76234.24;102957.29;130588.02;151944.92
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",3521,1497.92,391.18,940.2,45458,51330816,"first of capture",391.18;410.18;415.50;588.33;638.89;739.23;785.23;798.57;936.51;943.40;955.52;1002.68;1497.92;1691.90;2600.79;2648.30;2673.19;3058.15;3137.15;4163.96;6808.11;7023.36;8138.65;10465.06
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",358,1689.35,768.83,2209.6,3000,51330816,"ok (capture)",768.83;969.46;1013.84;1018.00;1165.98;1181.87;1403.66;1404.37;1442.58;1550.76;1652.47;1652.48;1689.35;1909.48;3228.11;3771.30;4719.01;7235.39;8631.49;10813.02;23515.15;27726.08;31827.15;32046.10
UniTask,A1,2,"success, completed synchronously",47488,42.22,21.09,0.0,26708,131840,"first of async ok n=2",21.09;21.73;22.53;23.62;23.99;25.62;26.05;26.35;28.09;32.38;35.26;36.25;42.22;43.62;46.35;51.64;54.77;67.79;74.72;84.41;84.87;89.57;125.00;234.82
UniTask,A1,3,"success, completed synchronously",33061,74.79,32.56,0.0,541,132352,"first of async ok n=3",32.56;34.94;39.55;40.28;40.90;42.08;44.64;46.94;46.98;52.18;56.15;62.81;74.79;93.61;94.54;126.12;128.11;130.32;172.02;178.70;214.85;230.22;263.36;380.37
UniTask,A1,5,"success, completed synchronously",19209,103.15,56.02,0.0,250,133376,"first of async ok n=5",56.02;59.39;62.76;67.11;69.52;85.35;86.35;88.03;90.88;91.88;96.30;98.09;103.15;106.20;111.86;119.95;144.77;153.27;158.80;183.51;268.53;553.87;596.85;961.81
UniTask,A2,2,"success, innermost suspends once (Gate)",6979,235.16,149.80,0.0,60958,131840,"ok (async ok n=2)",149.80;157.95;164.36;167.06;170.33;170.77;171.70;172.04;183.85;184.91;193.23;221.56;235.16;245.07;291.05;306.35;349.61;406.31;613.64;691.42;895.91;1584.37;1657.70;3450.74
UniTask,A2,3,"success, innermost suspends once (Gate)",4408,589.99,286.10,0.0,3167,132352,"ok (async ok n=3)",286.10;295.25;298.37;305.82;312.53;360.15;372.20;373.19;375.30;482.84;552.93;558.49;589.99;652.76;722.55;778.16;818.90;839.54;864.31;926.84;942.77;1338.52;1739.95;3176.70
UniTask,A2,5,"success, innermost suspends once (Gate)",2087,744.95,370.04,0.0,3125,133376,"ok (async ok n=5)",370.04;383.39;407.10;428.98;460.68;485.20;520.21;531.40;572.96;619.42;626.62;720.92;744.95;856.98;872.48;919.71;1239.87;1455.97;2211.26;2214.39;2374.92;2880.33;3057.11;4735.97
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",42,19905.88,14697.17,1048.0,24473750,102530816,"first of async cancel n=2",14697.17;15035.71;15402.78;15551.84;16071.67;16980.16;17576.76;17812.74;18094.00;18124.01;18199.41;18953.75;19905.88;22087.92;27105.03;27332.59;28343.38;31718.38;35007.07;60178.94;70327.63;116064.61;321108.01;338048.49
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",28,70987.90,24689.74,1444.0,27792,102530816,"first of async cancel n=3",24689.74;25722.46;29744.79;38440.85;41641.55;41803.21;43110.49;44275.85;48855.66;49822.17;61231.40;62785.53;70987.90;78385.42;85551.90;99087.98;177370.35;220438.06;243207.59;272208.14;287562.50;330575.33;357960.19;679283.50
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",18,112727.44,29028.35,2288.0,51708,102530816,"first of async cancel n=5",29028.35;30298.59;35003.48;35532.71;39467.58;39565.39;45322.89;47737.27;49356.19;49381.08;62195.60;87835.36;112727.44;114794.56;134878.19;144564.23;148986.97;175842.88;207359.96;248813.08;471428.25;753339.71;801078.70;842292.83
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",25,42425.00,23032.71,720.0,79208,102530816,"ok (async cancel n=2)",23032.71;23958.54;24999.38;25087.51;26309.38;27502.08;29229.58;30126.46;34878.54;38799.38;38997.92;39346.46;42425.00;45313.75;50335.42;68076.88;74886.46;82090.21;166494.17;220347.50;244286.66;245861.88;247810.42;569171.26
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",28,76581.29,33991.46,972.0,59708,102530816,"ok (async cancel n=3)",33991.46;34970.42;39672.25;41219.86;43808.23;49428.20;49739.03;50256.50;55040.92;65300.23;67112.73;67150.86;76581.29;85390.07;90139.33;104742.93;122775.29;147327.19;283035.34;520952.38;595731.95;635470.05;680255.76;823560.46
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",20,147334.38,54682.55,1572.0,69958,102530816,"ok (async cancel n=5)",54682.55;57098.97;58639.58;73268.24;79732.54;81460.93;85093.22;90060.68;102944.79;104345.82;105646.36;134064.08;147334.38;176144.28;176185.94;254737.51;264709.12;306211.46;435840.11;567821.08;706795.83;708008.60;964032.83;1390769.02
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",18349,104.01,62.59,64.0,8471084,102530816,"ok (async cancel n=2)",62.59;64.75;67.72;74.44;76.15;76.55;79.79;85.00;91.32;99.75;100.79;101.80;104.01;112.92;126.95;143.43;166.10;232.72;246.88;261.56;269.11;1050.66;1185.94;1520.25
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",14270,236.11,74.60,64.0,1833,102530816,"ok (async cancel n=3)",74.60;92.37;95.07;97.11;108.70;111.32;128.96;137.66;142.96;150.30;188.58;192.85;236.11;256.42;259.38;410.91;427.60;498.38;841.79;1223.22;1303.53;1353.56;1544.59;2666.56
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",8625,196.36,103.72,64.0,4084,102530816,"ok (async cancel n=5)",103.72;116.57;124.09;124.68;124.83;136.53;138.26;152.43;158.28;179.64;185.82;195.94;196.36;207.88;208.07;230.30;321.03;912.61;927.72;1334.28;1745.13;2286.42;2406.65;2787.60
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",2938,878.19,347.72,195.5,2134083,102530816,"ok (async cancel n=2)",347.72;368.50;442.75;452.37;457.85;536.61;538.31;560.13;598.12;618.66;697.76;875.70;878.19;1083.18;1220.75;1576.03;1717.29;2058.91;2115.91;2812.81;3068.94;5556.93;5861.93;6043.54
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",2187,1151.59,435.44,195.5,11750,102530816,"ok (async cancel n=3)",435.44;482.17;504.25;507.27;603.29;731.73;755.18;854.43;922.08;929.01;982.19;997.36;1151.59;1588.46;2344.39;2723.63;2872.86;4077.14;4524.54;5052.52;5325.32;5674.89;6464.68;17406.71
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",1110,1224.41,517.53,195.5,17750,102530816,"ok (async cancel n=5)",517.53;576.12;597.83;614.94;615.79;628.64;673.90;819.40;834.87;964.91;979.01;985.91;1224.41;1536.10;1547.12;1571.55;1808.71;1964.64;3777.69;4499.03;6420.79;6896.73;8950.30;14693.12
UniTask,A6v,2,"failure as struct result, synchronous",12564,36.72,29.16,0.0,959,51330816,"first of async fail n=2",29.16;30.24;31.42;31.46;31.73;31.76;32.70;32.71;33.21;33.81;34.96;35.96;36.72;37.40;40.07;44.42;48.76;51.23;65.00;81.65;98.91;104.92;114.17;153.85
UniTask,A6v,3,"failure as struct result, synchronous",23939,68.30,47.18,0.0,500,51330816,"first of async fail n=3",47.18;48.54;50.38;51.43;53.76;55.62;58.13;58.95;59.28;63.16;63.41;63.85;68.30;81.02;86.36;99.15;99.99;110.22;120.47;195.59;206.37;363.42;396.00;850.73
UniTask,A6v,5,"failure as struct result, synchronous",12777,242.57,81.45,0.0,750,51330816,"first of async fail n=5",81.45;90.92;93.53;106.77;133.48;144.95;148.84;152.89;164.19;168.82;190.06;232.85;242.57;249.87;310.48;312.60;362.27;415.85;422.62;445.29;902.51;929.55;1051.33;1244.24
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",55,24828.03,16268.09,2316.0,4621375,51330816,"ok (async fail n=2)",16268.09;17312.03;18412.22;18755.02;20178.13;20946.49;21377.27;21591.29;21617.05;21914.20;24481.15;24729.55;24828.03;25204.46;26325.47;26417.33;26715.43;30370.08;106460.61;113829.83;171254.26;179875.28;221504.64;312037.78
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",47,113068.82,24299.65,3816.0,46208,51330816,"ok (async fail n=3)",24299.65;26763.97;29699.80;34436.17;35045.21;43641.96;50815.16;52989.80;54727.06;57549.76;68181.52;79716.87;113068.82;135919.21;138918.55;150405.25;158128.55;171746.23;191799.20;242561.73;298873.56;342637.08;372289.12;921997.12
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",29,47659.48,33072.02,7484.0,72084,51330816,"ok (async fail n=5)",33072.02;35552.44;35651.05;35856.32;35944.68;37896.56;40252.52;40486.71;42681.03;45954.02;46055.50;47440.19;47659.48;50449.17;53131.47;53176.72;62782.69;66840.88;73322.73;343747.13;379778.38;433616.38;1100331.53;1350578.84
Task,A1,2,"success, completed synchronously",8496,132.04,78.44,192.8,108125,131840,"ok (async ok n=2)",78.44;85.87;90.95;101.17;102.92;108.96;109.11;117.81;118.38;122.57;123.61;124.92;132.04;166.38;180.61;217.63;270.87;271.14;624.87;626.70;685.03;896.12;2041.34;3295.95
Task,A1,3,"success, completed synchronously",7930,441.09,162.25,289.8,1333,132352,"ok (async ok n=3)",162.25;162.47;164.26;170.22;172.71;179.22;194.27;218.43;222.12;228.05;268.22;283.48;441.09;445.85;446.52;495.70;542.82;657.16;755.14;799.45;1391.86;1781.76;2032.63;3932.73
Task,A1,5,"success, completed synchronously",4676,381.42,200.30,484.0,666,133376,"ok (async ok n=5)",200.30;205.43;217.34;222.03;229.58;231.38;260.72;291.04;293.19;307.50;357.34;362.06;381.42;427.30;528.86;723.51;750.98;1697.44;1848.52;2165.63;2195.89;2941.81;2999.05;4036.73
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",53,47729.46,20156.94,3948.0,276542,102530816,"ok (async cancel n=2)",20156.94;22790.09;24914.31;26939.07;27772.90;29404.38;29778.60;34025.36;34859.77;37493.32;43846.21;44323.31;47729.46;50926.40;71457.45;97867.33;125313.09;129386.01;229232.12;230860.36;303985.46;337109.38;350333.43;350615.96
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",19,68726.42,30477.53,6732.0,49792,102530816,"ok (async cancel n=3)",30477.53;30870.34;34523.29;34620.62;38856.62;38976.15;42561.12;55108.27;62201.76;65390.90;65739.32;68034.27;68726.42;68774.40;73516.19;102928.19;112240.67;133822.36;177555.10;304406.80;385120.61;465718.22;672550.43;759293.30
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",18,175167.54,55090.28,14388.0,53250,102530816,"ok (async cancel n=5)",55090.28;55820.90;58616.90;66226.56;75118.64;85297.74;86863.14;92689.24;109999.13;115153.93;132746.25;172030.39;175167.54;179885.42;195422.44;197814.81;288255.80;313272.57;327608.79;333294.56;397378.48;455468.75;931897.28;1382667.54
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",56,68693.08,20153.00,3828.0,2873000,51330816,"ok (async fail n=2)",20153.00;23809.06;25698.38;25940.66;29532.55;30201.17;33999.54;34814.82;35053.20;35399.65;47102.22;57255.39;68693.08;130148.99;157320.96;166960.56;171165.83;184953.03;199152.62;235931.27;272921.78;456963.17;490745.25;1089521.76
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",17,52442.70,30160.23,6636.0,83167,51330816,"ok (async fail n=3)",30160.23;30288.29;32061.26;32472.74;34772.38;35555.76;36954.35;38354.78;40095.28;40307.29;42193.93;44267.15;52442.70;52892.48;55471.20;58496.32;66841.29;67950.38;70906.24;160863.37;375620.10;503347.12;633144.61;833139.39
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",17,107412.09,42896.13,14216.0,56459,51330816,"ok (async fail n=5)",42896.13;52985.30;53182.29;59318.33;60535.55;62964.77;65215.99;66592.83;70423.71;74018.68;95801.76;100333.03;107412.09;121090.69;147848.96;151111.51;154887.57;216910.84;249642.17;385442.70;420212.62;433363.04;732545.95;1527577.21
Awaitable,A1,2,"success, completed synchronously",3114,732.47,312.25,0.0,2601875,131840,"ok (async ok n=2)",312.25;322.68;380.07;393.91;414.92;476.12;476.31;495.17;510.25;554.37;605.39;682.48;732.47;761.77;914.16;1510.03;1698.68;1744.13;1926.96;2065.74;2192.93;2458.08;5691.23;7838.67
Awaitable,A1,3,"success, completed synchronously",2026,2865.91,505.80,0.0,5875,132352,"ok (async ok n=3)",505.80;568.80;645.25;657.32;750.96;812.71;850.33;880.92;888.60;1596.03;1922.61;2175.74;2865.91;3289.63;3662.75;4112.15;4242.31;4875.61;4896.60;5433.84;5936.62;6202.30;8839.00;10121.62
Awaitable,A1,5,"success, completed synchronously",1252,2235.07,836.67,0.0,11917,133376,"ok (async ok n=5)",836.67;859.00;898.42;954.92;978.67;994.86;1076.49;1281.45;1326.74;1441.80;1459.65;1479.89;2235.07;2984.23;3830.31;6198.44;9625.51;10311.14;10791.19;11498.06;13307.76;13318.84;21717.75;21763.76
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",16,111988.93,35538.74,2836.0,217709,102530816,"ok (async cancel n=2)",35538.74;38677.09;39845.70;44027.67;47687.49;54249.67;61097.34;68592.77;73749.02;78565.74;84237.62;91661.79;111988.93;112873.04;116529.62;131822.61;137668.61;175956.70;239439.77;311341.16;374640.29;714642.90;1425026.04;1642339.84
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",13,210515.22,55991.18,4788.0,139459,102530816,"ok (async cancel n=3)",55991.18;66730.78;72142.23;72781.26;73298.05;84364.19;89153.85;91437.11;122648.23;132573.31;133568.51;149149.84;210515.22;234941.51;236119.80;238122.99;240694.30;346610.17;395981.97;447078.92;488460.34;744781.25;746647.45;906631.00
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",11,335037.88,105717.80,9952.0,99708,102530816,"ok (async cancel n=5)",105717.80;122954.56;127613.16;137939.88;154640.62;173419.02;175076.72;177523.20;178391.11;183751.88;197090.91;282043.56;335037.88;341057.76;389479.62;673362.69;688454.53;751431.81;796136.83;960455.03;1062474.89;1167220.16;1438533.14;1441125.94
```

<!-- run.sh: pass 1 of 2; started 2026-12-08 23:50:36; 1-min load 391.55 before (after waiting 30s, LOAD_MAX 4), 227.36 after; exit code 0 -->
