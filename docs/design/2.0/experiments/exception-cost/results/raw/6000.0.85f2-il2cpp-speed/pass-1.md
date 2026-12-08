## Unity 6000.0.85f2 player, IL2CPP

- Runtime: Mono Unity IL2CPP (Dec  8 2026 22:38:49); scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 6000.0.85f2; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 1448200 ns, sample 2: 45100 ns, sample 3: 37000 ns, median of samples 11-40: 19900 ns (S5 shape at d = 4, caught by the calling frame; ahead-of-time compiled)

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
| S1 | 1 | success, plain int return | 619895 | 5.3 | 1.8 | 0 | 400 | first of ok d=1 |
| S1 | 4 | success, plain int return | 164060 | 25.2 | 8.3 | 0 | 100 | first of ok d=4 |
| S1 | 16 | success, plain int return | 39025 | 61.8 | 23.4 | 0 | 200 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 549828 | 4.1 | 1.9 | 0 | 2000 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 129010 | 18.9 | 7.6 | 0 | 200 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 32358 | 87.7 | 37.0 | 0 | 300 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 187929 | 3.1 | 1.8 | 0 | 400 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 132500 | 18.1 | 5.7 | 0 | 500 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 42852 | 72.0 | 28.7 | 0 | 600 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 758343 | 2.7 | 1.3 | 0 | 400 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 142622 | 32.1 | 6.9 | 0 | 400 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 38189 | 46.0 | 27.7 | 0 | 300 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 44 | 87494.0 | 15104.0 | 364 | 30761600 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 27 | 32753.2 | 18271.8 | 400 | 71300 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 24 | 68492.7 | 42355.7 | 592 | 77600 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 41 | 61878.0 | 24599.4 | 364 | 37000 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 12 | 110287.5 | 67312.5 | 400 | 127700 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 5 | 526907.5 | 236915.0 | 592 | 415900 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 75 | 27022.3 | 12823.2 | 154 | 38900 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 39 | 30228.5 | 18751.0 | 188 | 23200 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 20 | 118668.1 | 45942.5 | 384 | 68800 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 34 | 54144.9 | 23039.0 | 364 | 108000 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 17 | 108511.0 | 62155.9 | 400 | 97200 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 4 | 289128.1 | 177959.4 | 592 | 221200 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 58 | 30158.0 | 17063.8 | 1844 | 38100 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 21 | 104657.1 | 56748.2 | 592 | 48900 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 1186 | 1034.1 | 398.2 | 899 | 50500 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 583 | 2756.6 | 736.1 | 1962 | 6100 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 20185 | 127.6 | 25.3 | 0 | 5724600 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 23020 | 74.8 | 51.8 | 0 | 300 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 14284 | 108.5 | 69.6 | 0 | 600 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 5000 | 420.5 | 181.6 | 0 | 105500 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 3833 | 942.7 | 323.3 | 0 | 5600 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 826 | 894.5 | 521.8 | 0 | 8000 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 27 | 66158.3 | 41452.3 | 1308 | 325600 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 9 | 81718.1 | 49165.3 | 1824 | 537000 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 3 | 147545.8 | 81275.0 | 2932 | 94800 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 17 | 220547.1 | 61577.9 | 776 | 223800 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 11 | 384876.1 | 92920.5 | 1032 | 178300 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 7 | 347650.0 | 196194.6 | 1620 | 1575300 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 15627 | 157.0 | 82.4 | 64 | 701100 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 11302 | 166.4 | 90.8 | 64 | 1000 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 2298 | 231.4 | 112.2 | 64 | 600 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 3420 | 847.4 | 430.6 | 259 | 473200 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 2555 | 1191.9 | 447.2 | 259 | 2600 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 1845 | 1354.0 | 616.8 | 259 | 31600 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 35881 | 45.4 | 28.0 | 0 | 26600 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 25786 | 67.6 | 42.1 | 0 | 1200 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 15125 | 130.7 | 69.0 | 0 | 1200 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 17 | 73159.6 | 42127.2 | 2552 | 14055500 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 19 | 141305.3 | 53711.8 | 4096 | 84900 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 10 | 158283.8 | 94385.0 | 7808 | 272400 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 3765 | 461.8 | 297.6 | 257 | 382400 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 2384 | 723.6 | 486.2 | 386 | 7100 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1308 | 1123.1 | 796.3 | 644 | 7500 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 13 | 106559.6 | 50096.2 | 3516 | 1775200 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 8 | 160607.8 | 91159.4 | 5656 | 133000 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 4 | 213106.3 | 124709.4 | 10964 | 70242600 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 23 | 89466.3 | 57474.5 | 3560 | 1420700 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 18 | 108779.2 | 71279.9 | 5756 | 73400 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 9 | 263251.4 | 117520.8 | 11152 | 220400 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 863 | 940.8 | 752.6 | 0 | 2901200 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 928 | 1598.4 | 1127.5 | 0 | 14200 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 464 | 3149.9 | 2008.2 | 0 | 15400 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 8 | 179134.4 | 103798.4 | 2900 | 1859100 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 6 | 326733.3 | 219025.0 | 4748 | 176700 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 4 | 528434.4 | 249693.8 | 9436 | 332100 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",619895,5.30,1.77,0.0,400,131328,"first of ok d=1",1.77;2.04;2.18;2.32;2.53;2.81;2.87;3.07;3.31;3.75;4.23;4.35;5.30;5.36;7.26;7.44;11.03;11.65;12.39;13.24;17.99;18.68;19.76;23.34
sync,S1,4,"success, plain int return",164060,25.20,8.29,0.0,100,132864,"first of ok d=4",8.29;8.63;8.89;9.08;9.09;9.15;10.31;10.93;12.74;21.43;22.96;24.20;25.20;28.14;38.04;42.97;56.39;69.92;70.60;70.68;76.76;96.64;204.89;237.49
sync,S1,16,"success, plain int return",39025,61.82,23.37,0.0,200,139008,"first of ok d=16",23.37;26.97;27.14;27.15;28.80;28.81;29.97;31.17;34.18;37.73;41.34;47.00;61.82;79.05;121.44;123.48;132.22;147.77;152.73;163.80;238.79;331.22;370.76;394.53
sync,S2,1,"success, struct result checked per level",549828,4.07,1.89,0.0,2000,131328,"ok (ok d=1)",1.89;1.89;1.92;2.26;2.28;2.34;2.63;2.76;3.09;3.25;3.30;3.79;4.07;4.15;4.39;4.58;4.72;6.33;8.68;8.93;10.36;17.81;17.98;24.51
sync,S2,4,"success, struct result checked per level",129010,18.93,7.64,0.0,200,132864,"ok (ok d=4)",7.64;8.22;10.10;10.38;10.54;10.79;10.79;10.87;12.03;12.74;15.20;16.20;18.93;21.14;22.22;28.04;60.24;60.46;63.91;71.22;108.51;120.48;138.28;254.12
sync,S2,16,"success, struct result checked per level",32358,87.65,37.03,0.0,300,139008,"ok (ok d=16)",37.03;38.14;38.62;42.00;46.51;47.86;53.58;56.67;59.90;70.18;76.86;81.91;87.65;103.27;162.11;188.71;190.84;224.86;388.95;404.19;423.14;447.32;486.70;653.30
sync,S3,1,"success, try/catch per level, nothing thrown",187929,3.06,1.76,0.0,400,131328,"ok (ok d=1)",1.76;1.78;1.88;1.98;2.15;2.17;2.18;2.56;2.59;2.67;2.74;2.99;3.06;3.38;3.51;3.83;5.26;6.31;18.78;20.95;25.17;30.42;32.03;42.69
sync,S3,4,"success, try/catch per level, nothing thrown",132500,18.07,5.66,0.0,500,132864,"ok (ok d=4)",5.66;5.80;9.63;9.76;11.37;12.09;12.20;12.77;12.92;13.69;14.39;15.31;18.07;19.44;21.45;23.03;23.16;30.14;63.61;75.07;82.35;111.95;117.03;153.48
sync,S3,16,"success, try/catch per level, nothing thrown",42852,71.99,28.75,0.0,600,139008,"ok (ok d=16)",28.75;31.57;34.59;38.65;39.45;39.58;41.21;42.71;55.52;60.50;67.59;70.51;71.99;81.68;94.16;95.05;133.39;147.73;163.79;218.19;254.74;269.65;331.29;422.74
sync,S4,1,"failure as struct result, checked per level",758343,2.72,1.32,0.0,400,51330816,"first of fail d=1",1.32;1.33;1.33;1.34;1.41;1.43;1.50;1.51;1.84;1.90;2.45;2.57;2.72;3.36;3.44;3.75;4.05;4.11;4.24;5.18;5.39;6.23;20.61;30.94
sync,S4,4,"failure as struct result, checked per level",142622,32.07,6.93,0.0,400,51330816,"first of fail d=4",6.93;7.97;9.05;10.03;10.18;11.01;11.08;13.17;15.04;18.38;18.80;19.06;32.07;32.37;33.71;45.43;48.11;63.65;73.17;120.74;143.41;144.96;183.37;208.92
sync,S4,16,"failure as struct result, checked per level",38189,46.01,27.69,0.0,300,51330816,"first of fail d=16",27.69;28.02;31.41;32.16;33.16;33.37;34.88;36.79;37.07;37.55;40.23;45.29;46.01;51.41;52.58;54.35;70.89;85.12;116.89;153.74;159.66;183.06;375.90;649.76
sync,S5,1,"throw new, caught once at the top",44,87494.03,15103.98,364.0,30761600,51330816,"ok (fail d=1)",15103.98;16212.78;18787.78;25976.99;28146.59;30892.33;33134.94;35162.22;47629.83;61965.06;62000.28;86730.11;87494.03;93296.88;111915.34;135489.77;137352.56;173413.07;174211.36;193073.86;207076.99;285804.55;295198.30;357690.06
sync,S5,4,"throw new, caught once at the top",27,32753.24,18271.76,400.0,71300,51330816,"ok (fail d=4)",18271.76;20130.09;21256.02;24011.11;24056.94;24082.41;24329.63;24976.39;26821.30;28031.48;30317.59;31937.96;32753.24;33928.70;37062.96;41490.74;48777.78;50600.46;52203.24;52394.44;63683.80;107809.72;135981.02;209442.59
sync,S5,16,"throw new, caught once at the top",24,68492.71,42355.73,592.0,77600,51330816,"ok (fail d=16)",42355.73;50402.08;50818.75;51268.75;55740.63;58388.54;59095.83;60925.52;61180.21;66164.06;66866.67;68339.58;68492.71;116256.25;121173.96;135207.81;223059.38;259752.60;334962.50;405893.75;418729.69;499071.88;515407.81;598017.19
sync,S6,1,"throw new, catch + throw; per level",41,61878.05,24599.39,364.0,37000,563330816,"first of fail+handlers d=1",24599.39;25732.32;26776.22;27371.95;30760.06;31304.27;32057.32;32675.30;38806.10;41190.24;43293.60;49207.93;61878.05;77270.73;84235.06;101734.15;122103.66;143198.48;164959.76;195171.34;250074.70;288714.02;419136.59;434100.30
sync,S6,4,"throw new, catch + throw; per level",12,110287.50,67312.50,400.0,127700,2099330816,"first of fail+handlers d=4",67312.50;68476.04;71633.33;71804.17;73081.25;77777.08;78164.58;81066.67;81726.04;94815.63;103919.79;106469.79;110287.50;111257.29;120392.71;124392.71;198445.83;331473.96;410044.79;483120.83;517561.46;2145702.08;2196635.42;4144977.08
sync,S6,16,"throw new, catch + throw; per level",5,526907.50,236915.00,592.0,415900,8243330816,"first of fail+handlers d=16",236915.00;289222.50;298000.00;339080.00;353115.00;353897.50;391587.50;404150.00;434805.00;456580.00;465520.00;497947.50;526907.50;554055.00;581465.00;638620.00;676797.50;1222362.50;1421950.00;2142867.50;2728262.50;2803870.00;2824720.00;3157572.50
sync,S7,1,"throw a pre-allocated instance, caught at the top",75,27022.33,12823.17,153.6,38900,51330816,"ok (fail d=1)",12823.17;21989.67;22224.67;22833.83;23724.00;24066.17;24742.33;24923.17;25139.83;25501.83;26808.33;26891.00;27022.33;27891.83;32411.17;40954.17;44045.17;53515.83;60145.67;64785.83;157570.67;162439.50;231897.67;245073.67
sync,S7,4,"throw a pre-allocated instance, caught at the top",39,30228.53,18750.96,188.0,23200,51330816,"ok (fail d=4)",18750.96;18872.76;19045.19;21530.13;21680.13;21749.36;22753.53;23370.51;25085.90;25256.09;25733.33;29696.79;30228.53;30918.27;31300.32;33234.62;40309.94;40421.15;43399.36;48776.60;118015.38;244560.58;257222.76;481991.35
sync,S7,16,"throw a pre-allocated instance, caught at the top",20,118668.13,45942.50,384.0,68800,51330816,"ok (fail d=16)",45942.50;47910.00;49879.38;53346.88;55116.88;61091.25;70498.75;71913.13;76201.25;77765.63;105363.75;117443.75;118668.13;118888.75;125143.13;131951.88;138633.75;139734.38;142817.50;213273.75;346959.38;503198.75;840888.75;1027025.63
sync,S8,1,"throw new, try/finally per level",34,54144.85,23038.97,364.0,108000,563330816,"ok (fail+handlers d=1)",23038.97;23384.19;24611.76;24885.66;30672.06;32196.32;33964.71;35465.81;35795.22;40086.40;41459.93;46331.99;54144.85;57131.25;58156.99;61585.66;69774.26;88818.01;106129.41;118173.16;141187.13;378422.79;383694.85;414092.28
sync,S8,4,"throw new, try/finally per level",17,108511.03,62155.88,400.0,97200,2099330816,"ok (fail+handlers d=4)",62155.88;66029.41;66109.56;68650.74;70241.18;78710.29;83269.12;84216.18;86741.18;95622.79;98576.47;102233.09;108511.03;113559.56;126536.76;166122.79;190688.97;255144.85;260807.35;303474.26;576224.26;900823.53;1105268.38;1138811.03
sync,S8,16,"throw new, try/finally per level",4,289128.13,177959.38,592.0,221200,8243330816,"ok (fail+handlers d=16)",177959.38;179834.38;184584.38;186403.13;187681.25;190168.75;199221.88;210603.13;210684.38;226971.88;256218.75;258071.88;289128.13;303821.88;310668.75;327834.38;341246.88;369093.75;442140.63;877937.50;1206340.63;3086681.25;3919650.00;6727181.25
sync,S5b,1,"S5 with 64 extra frames below the catching frame",58,30157.97,17063.79,1844.0,38100,51330816,"ok (fail d=1)",17063.79;18545.26;19879.96;19967.67;21437.07;24733.41;25195.91;25230.17;25499.14;26106.47;28384.05;28788.58;30157.97;31955.82;33539.87;36379.96;48245.47;105394.40;138617.24;147315.52;205348.49;245413.58;246177.37;720531.90
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",21,104657.14,56748.21,592.0,48900,51330816,"ok (fail d=16)",56748.21;62131.55;67251.19;69207.14;71386.90;73465.48;75916.67;80965.48;84856.55;95277.98;95583.93;101407.74;104657.14;105137.50;115604.76;131152.38;155107.74;163989.88;190069.05;224291.07;244932.14;335052.38;613595.83;636620.24
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",1186,1034.10,398.21,898.5,50500,51330816,"first of capture",398.21;437.57;444.46;484.10;490.95;491.68;536.10;550.48;786.12;810.35;901.23;940.96;1034.10;1145.22;1474.18;1970.67;2215.81;2236.11;2380.71;2434.74;2797.73;5738.78;7569.73;11243.61
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",583,2756.58,736.11,1961.9,6100,51330816,"ok (capture)",736.11;795.75;819.96;866.49;1166.34;1333.60;1401.99;1491.30;1959.80;2162.82;2278.80;2360.42;2756.58;2809.48;3411.79;4184.71;4338.31;4390.84;5526.05;8095.05;11629.16;12425.09;15008.92;17673.01
UniTask,A1,2,"success, completed synchronously",20185,127.57,25.28,0.0,5724600,131840,"first of async ok n=2",25.28;26.99;36.03;40.78;50.67;54.92;58.96;67.10;83.54;87.63;103.97;123.64;127.57;132.61;172.39;207.99;218.32;249.76;259.11;271.63;303.06;381.57;389.31;473.34
UniTask,A1,3,"success, completed synchronously",23020,74.78,51.75,0.0,300,132352,"first of async ok n=3",51.75;51.93;53.08;57.67;62.25;62.73;63.71;64.70;67.83;69.18;70.82;71.95;74.78;106.31;106.68;109.40;142.38;143.72;144.26;203.56;212.69;346.87;416.16;616.57
UniTask,A1,5,"success, completed synchronously",14284,108.52,69.63,0.0,600,133376,"first of async ok n=5",69.63;73.05;75.52;80.76;80.92;82.09;90.47;91.20;92.75;102.08;105.47;105.80;108.52;109.25;117.49;124.56;131.09;140.48;150.47;568.76;798.12;1371.56;3510.52;5366.41
UniTask,A2,2,"success, innermost suspends once (Gate)",5000,420.51,181.60,0.0,105500,131840,"ok (async ok n=2)",181.60;213.99;222.83;237.08;270.70;283.52;327.56;332.74;366.87;371.14;374.32;417.87;420.51;449.06;453.56;457.68;651.84;1001.41;1089.75;1170.05;1176.37;4160.78;9142.40;10185.10
UniTask,A2,3,"success, innermost suspends once (Gate)",3833,942.68,323.30,0.0,5600,132352,"ok (async ok n=3)",323.30;335.97;434.18;461.47;531.82;690.62;717.30;718.93;776.82;826.61;891.06;913.39;942.68;972.93;1019.80;1044.14;1067.85;1246.16;1264.58;2060.52;2152.43;3253.37;3704.50;6637.27
UniTask,A2,5,"success, innermost suspends once (Gate)",826,894.54,521.81,0.0,8000,133376,"ok (async ok n=5)",521.81;551.94;595.05;629.25;674.12;681.45;692.45;732.23;765.71;788.18;821.41;889.42;894.54;909.87;917.68;1375.36;2395.90;2433.57;2502.57;2731.27;3366.95;3588.29;4137.67;9293.92
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",27,66158.33,41452.31,1308.0,325600,102530816,"first of async cancel n=2",41452.31;42783.33;44161.57;44321.30;44940.74;46626.39;48086.11;49511.57;51182.41;56875.93;61418.06;64082.87;66158.33;75760.19;142505.56;215658.33;409232.87;410186.11;436388.43;452914.81;602938.89;620322.22;628800.00;681828.70
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",9,81718.06,49165.28,1824.0,537000,102530816,"first of async cancel n=3",49165.28;53758.33;54629.17;59502.78;59777.78;68673.61;71552.78;71929.17;74613.89;78237.50;78294.44;80805.56;81718.06;87836.11;92141.67;96822.22;98475.00;105987.50;143761.11;163801.39;891398.61;968002.78;1050069.44;1878073.61
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",3,147545.83,81275.00,2932.0,94800,102530816,"first of async cancel n=5",81275.00;84325.00;84791.67;93570.83;99341.67;105083.33;121829.17;122987.50;134558.33;137712.50;142962.50;146516.67;147545.83;148583.33;156425.00;187316.67;225329.17;235233.33;255266.67;266341.67;538062.50;866012.50;1099666.67;3357325.00
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",17,220547.06,61577.94,776.0,223800,102530816,"ok (async cancel n=2)",61577.94;72588.97;79633.82;81529.41;87069.85;87375.74;91955.15;101306.62;112642.65;139522.06;175797.79;175886.76;220547.06;237621.32;239744.85;280230.15;282561.03;300687.50;355494.12;495910.29;720455.15;870437.50;928267.65;1128370.59
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",11,384876.14,92920.45,1032.0,178300,102530816,"ok (async cancel n=3)",92920.45;92931.82;103456.82;116519.32;163585.23;171296.59;185320.45;219093.18;219854.55;240415.91;254912.50;332556.82;384876.14;392800.00;453713.64;487631.82;603717.05;955631.82;958669.32;1010785.23;1033429.55;1194269.32;1318569.32;2256410.23
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",7,347650.00,196194.64,1620.0,1575300,102530816,"ok (async cancel n=5)",196194.64;200480.36;203371.43;227866.07;228535.71;243432.14;250958.93;252283.93;296364.29;301375.00;317510.71;324516.07;347650.00;353323.21;368350.00;375071.43;446098.21;469201.79;565635.71;1036632.14;1088364.29;1908714.29;2812321.43;2846453.57
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",15627,156.95,82.35,64.0,701100,102530816,"ok (async cancel n=2)",82.35;90.10;90.82;94.85;110.39;110.99;117.11;122.03;124.77;137.81;139.42;156.17;156.95;192.75;193.19;217.85;256.64;759.37;784.26;856.67;887.53;1069.15;1107.31;1121.24
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",11302,166.40,90.84,64.0,1000,102530816,"ok (async cancel n=3)",90.84;94.99;96.47;99.81;103.35;112.32;120.55;129.87;139.41;145.14;160.77;161.64;166.40;176.62;179.44;255.26;306.73;330.47;703.98;846.95;1017.51;1445.43;2161.92;2382.87
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",2298,231.41,112.21,64.0,600,102530816,"ok (async cancel n=5)",112.21;120.82;151.43;153.35;172.00;174.81;180.08;182.86;193.96;200.96;202.55;202.61;231.41;247.63;254.59;264.75;279.20;298.10;310.76;451.90;548.42;993.02;2596.54;3492.66
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",3420,847.38,430.59,258.5,473200,102530816,"ok (async cancel n=2)",430.59;444.80;456.36;483.16;488.87;490.01;523.32;593.09;683.80;729.83;753.67;792.57;847.38;850.80;851.32;1218.75;1271.62;1507.86;1859.89;2365.13;2484.62;4078.76;4079.99;4500.71
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",2555,1191.87,447.23,258.5,2600,102530816,"ok (async cancel n=3)",447.23;468.22;558.15;604.28;728.94;799.58;814.01;886.12;896.65;899.34;908.11;991.44;1191.87;1502.51;1656.08;2263.93;2657.79;2701.42;3430.93;6299.09;6464.74;6846.43;7054.72;7261.93
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",1845,1354.00,616.78,258.5,31600,102530816,"ok (async cancel n=5)",616.78;632.09;649.75;765.83;797.72;802.94;851.20;859.47;893.18;988.91;1162.97;1298.07;1354.00;1360.65;1563.91;1624.61;1869.12;2814.15;4603.03;5761.18;7056.86;10632.50;10996.26;11488.69
UniTask,A6v,2,"failure as struct result, synchronous",35881,45.37,28.00,0.0,26600,51330816,"first of async fail n=2",28.00;31.61;32.38;33.94;38.03;39.72;39.87;40.28;41.70;42.80;43.68;45.16;45.37;45.48;49.83;51.19;61.60;61.96;65.82;68.21;72.59;146.93;171.61;254.69
UniTask,A6v,3,"failure as struct result, synchronous",25786,67.62,42.12,0.0,1200,51330816,"first of async fail n=3",42.12;42.94;43.37;49.46;49.85;53.47;57.96;61.25;63.90;65.01;65.58;66.10;67.62;77.83;83.71;86.55;102.97;107.05;113.80;119.76;120.51;198.63;722.16;940.59
UniTask,A6v,5,"failure as struct result, synchronous",15125,130.68,69.00,0.0,1200,51330816,"first of async fail n=5",69.00;82.93;92.43;102.08;104.48;105.85;106.07;106.59;112.99;115.86;117.91;124.05;130.68;144.84;145.67;150.42;155.10;266.92;787.52;969.48;1513.35;1690.19;1897.19;4483.45
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",17,73159.56,42127.21,2552.0,14055500,51330816,"ok (async fail n=2)",42127.21;50170.59;50894.12;52216.18;53930.15;60377.21;65187.50;65822.79;67917.65;70922.79;72380.88;72604.41;73159.56;73170.59;74094.12;78616.18;78969.12;82684.56;170738.24;352197.06;354801.47;862029.41;864867.65;1524235.29
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",19,141305.26,53711.84,4096.0,84900,51330816,"ok (async fail n=3)",53711.84;62921.71;77156.58;80182.89;81280.26;83426.32;100404.61;103821.71;111076.32;111574.34;132650.00;135196.05;141305.26;168397.37;185184.87;241255.92;474213.16;642240.13;661578.29;728784.87;752069.08;899345.39;1552839.47;1617934.21
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",10,158283.75,94385.00,7808.0,272400,51330816,"ok (async fail n=5)",94385.00;118818.75;120578.75;123878.75;125592.50;130773.75;131256.25;135987.50;147601.25;153321.25;154923.75;155252.50;158283.75;165551.25;166105.00;227208.75;253483.75;319638.75;376796.25;427795.00;2123147.50;2726323.75;3161766.25;3310193.75
Task,A1,2,"success, completed synchronously",3765,461.81,297.55,257.0,382400,131840,"ok (async ok n=2)",297.55;306.61;319.88;327.15;335.63;347.87;355.25;362.90;413.71;422.21;447.70;458.66;461.81;465.93;493.20;520.06;638.16;653.35;707.57;1743.57;1836.15;3359.48;4796.70;6334.15
Task,A1,3,"success, completed synchronously",2384,723.58,486.23,386.0,7100,132352,"ok (async ok n=3)",486.23;501.01;504.71;526.61;542.42;571.62;602.62;624.37;624.74;655.52;657.38;701.54;723.58;1055.99;1092.94;1134.12;1148.96;1615.66;2246.32;3742.87;4828.43;5267.50;6002.23;6510.14
Task,A1,5,"success, completed synchronously",1308,1123.05,796.28,644.3,7500,133376,"ok (async ok n=5)",796.28;817.79;830.31;884.45;905.95;915.30;930.50;982.52;1048.34;1058.95;1072.38;1089.31;1123.05;1202.45;1363.48;1366.44;1405.54;1679.24;2574.10;4158.08;7306.33;8710.98;11098.21;13349.69
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",13,106559.62,50096.15,3516.0,1775200,102530816,"ok (async cancel n=2)",50096.15;51358.65;54199.04;65029.81;68102.88;69491.35;76343.27;85313.46;86511.54;89736.54;92511.54;99875.96;106559.62;110540.38;111889.42;140060.58;162023.08;221359.62;296557.69;344120.19;446836.54;624166.35;959975.96;1399725.96
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",8,160607.81,91159.38,5656.0,133000,102530816,"ok (async cancel n=3)",91159.38;92343.75;93543.75;103260.94;104137.50;111282.81;113146.88;118065.63;119953.13;120301.56;121481.25;155929.69;160607.81;165115.63;170321.88;187329.69;201520.31;213175.00;231612.50;347309.38;420801.56;1390246.88;1928732.81;3837256.25
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",4,213106.25,124709.38,10964.0,70242600,102530816,"ok (async cancel n=5)",124709.38;136996.88;145337.50;150584.38;155818.75;156084.38;171621.88;177153.13;177537.50;197490.63;204684.38;208131.25;213106.25;213481.25;219440.63;222209.38;236168.75;243706.25;247712.50;292325.00;296862.50;611693.75;1662650.00;6328290.63
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",23,89466.30,57474.46,3560.0,1420700,51330816,"ok (async fail n=2)",57474.46;59504.89;63190.76;65871.74;66953.26;71213.59;74364.13;83644.57;84110.33;84384.78;87707.61;88408.70;89466.30;94695.65;100661.41;103338.59;125583.15;164020.11;170331.52;326141.85;475946.74;478545.65;533419.57;765258.70
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",18,108779.17,71279.86,5756.0,73400,51330816,"ok (async fail n=3)",71279.86;71975.00;72000.00;73645.14;76084.03;79066.67;79865.97;92374.31;92514.58;93620.14;98694.44;101415.97;108779.17;110372.92;115333.33;120572.22;128077.78;140413.19;151281.94;314706.94;641416.67;706966.67;1584578.47;1926919.44
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",9,263251.39,117520.83,11152.0,220400,51330816,"ok (async fail n=5)",117520.83;117804.17;123080.56;128519.44;128566.67;137238.89;144215.28;148734.72;176845.83;193912.50;223633.33;229336.11;263251.39;345090.28;393152.78;410112.50;417705.56;427918.06;728516.67;804841.67;841086.11;1343544.44;2511718.06;3039533.33
Awaitable,A1,2,"success, completed synchronously",863,940.83,752.64,0.0,2901200,131840,"ok (async ok n=2)",752.64;813.98;829.63;832.08;844.55;850.80;873.07;878.40;904.90;916.40;925.13;940.54;940.83;946.77;952.69;1049.09;1075.87;1164.28;1164.93;1197.91;1237.76;1459.04;1746.61;24673.52
Awaitable,A1,3,"success, completed synchronously",928,1598.41,1127.49,0.0,14200,132352,"ok (async ok n=3)",1127.49;1156.32;1219.06;1253.66;1253.92;1352.46;1405.00;1488.59;1488.77;1523.72;1528.66;1554.01;1598.41;1609.09;1628.33;1641.14;1864.40;2014.22;2247.70;2418.00;2642.01;8954.84;10756.55;12572.93
Awaitable,A1,5,"success, completed synchronously",464,3149.87,2008.16,0.0,15400,133376,"ok (async ok n=5)",2008.16;2190.73;2338.09;2412.42;2495.55;2699.78;2862.96;2890.11;2892.62;2984.75;2988.09;3100.30;3149.87;3683.54;3718.59;6705.28;8019.29;11880.55;13405.79;15927.53;23901.16;30437.90;31807.49;48052.67
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",8,179134.38,103798.44,2900.0,1859100,102530816,"ok (async cancel n=2)",103798.44;115810.94;119576.56;120200.00;121029.69;130276.56;140471.88;147509.38;148659.38;157623.44;169146.88;169290.63;179134.38;189009.38;194262.50;194642.19;215446.88;222203.13;245217.19;268081.25;290412.50;771431.25;807485.94;1705487.50
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",6,326733.33,219025.00,4748.0,176700,102530816,"ok (async cancel n=3)",219025.00;219556.25;222197.92;224070.83;230150.00;231156.25;237289.58;246222.92;255447.92;279058.33;294531.25;303756.25;326733.33;351002.08;360527.08;372958.33;383920.83;406272.92;593808.33;609804.17;640531.25;681593.75;2563266.67;3348412.50
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",4,528434.38,249693.75,9436.0,332100,102530816,"ok (async cancel n=5)",249693.75;325153.13;341631.25;373203.13;387928.13;393143.75;395443.75;396140.63;413121.88;415434.38;418468.75;484025.00;528434.38;585728.13;870387.50;961012.50;1016359.38;1266253.13;1451687.50;1477396.88;2702921.88;4231275.00;4260471.88;4443321.88
```

<!-- run.sh: pass 1 of 2; started 2026-12-08 23:54:46; 1-min load 201.19 before (after waiting 30s, LOAD_MAX 4), 209.65 after; exit code 0 -->
