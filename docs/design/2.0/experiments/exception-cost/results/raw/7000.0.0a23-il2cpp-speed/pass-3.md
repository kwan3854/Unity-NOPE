## Unity 7000.0.0a23 player, IL2CPP

- Runtime: .NET 10.0.10-dev; scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: Unity 7000.0.0a23; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### S9: first throws in the process

sample 1: 603750 ns, sample 2: 7291 ns, sample 3: 5209 ns, median of samples 11-40: 4875 ns (S5 shape at d = 4, caught by the calling frame; ahead-of-time compiled)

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
| S1 | 1 | success, plain int return | 791369 | 1.3 | 1.3 | 0 | 250 | first of ok d=1 |
| S1 | 4 | success, plain int return | 196433 | 5.1 | 4.6 | 0 | 167 | first of ok d=4 |
| S1 | 16 | success, plain int return | 55868 | 19.6 | 18.4 | 0 | 375 | first of ok d=16 |
| S2 | 1 | success, struct result checked per level | 524949 | 2.1 | 1.8 | 0 | 292 | ok (ok d=1) |
| S2 | 4 | success, struct result checked per level | 163600 | 6.1 | 5.9 | 0 | 125 | ok (ok d=4) |
| S2 | 16 | success, struct result checked per level | 45398 | 22.3 | 21.9 | 0 | 208 | ok (ok d=16) |
| S3 | 1 | success, try/catch per level, nothing thrown | 976555 | 1.2 | 1.1 | 0 | 333 | ok (ok d=1) |
| S3 | 4 | success, try/catch per level, nothing thrown | 208712 | 5.2 | 4.3 | 0 | 84 | ok (ok d=4) |
| S3 | 16 | success, try/catch per level, nothing thrown | 56641 | 21.3 | 19.3 | 0 | 208 | ok (ok d=16) |
| S4 | 1 | failure as struct result, checked per level | 772800 | 1.3 | 1.3 | 0 | 458 | first of fail d=1 |
| S4 | 4 | failure as struct result, checked per level | 193948 | 5.8 | 5.3 | 0 | 250 | first of fail d=4 |
| S4 | 16 | failure as struct result, checked per level | 46395 | 21.9 | 21.5 | 0 | 375 | first of fail d=16 |
| S5 | 1 | throw new, caught once at the top | 284 | 3663.8 | 3550.9 | 324 | 44958 | ok (fail d=1) |
| S5 | 4 | throw new, caught once at the top | 219 | 4954.5 | 4790.2 | 351 | 6791 | ok (fail d=4) |
| S5 | 16 | throw new, caught once at the top | 96 | 10510.3 | 9928.9 | 552 | 20041 | ok (fail d=16) |
| S6 | 1 | throw new, catch + throw; per level | 146 | 7943.5 | 6520.4 | 321 | 56750 | first of fail+handlers d=1 |
| S6 | 4 | throw new, catch + throw; per level | 54 | 17384.7 | 16853.1 | 340 | 52792 | first of fail+handlers d=4 |
| S6 | 16 | throw new, catch + throw; per level | 17 | 60911.8 | 56395.2 | 548 | 59375 | first of fail+handlers d=16 |
| S7 | 1 | throw a pre-allocated instance, caught at the top | 287 | 3682.8 | 3528.1 | 159 | 26292 | ok (fail d=1) |
| S7 | 4 | throw a pre-allocated instance, caught at the top | 215 | 4913.1 | 4814.0 | 189 | 10792 | ok (fail d=4) |
| S7 | 16 | throw a pre-allocated instance, caught at the top | 104 | 9995.0 | 9837.7 | 389 | 15208 | ok (fail d=16) |
| S8 | 1 | throw new, try/finally per level | 153 | 6758.6 | 6576.6 | 321 | 13584 | ok (fail+handlers d=1) |
| S8 | 4 | throw new, try/finally per level | 59 | 17148.6 | 16740.3 | 340 | 19125 | ok (fail+handlers d=4) |
| S8 | 16 | throw new, try/finally per level | 17 | 58225.8 | 57695.1 | 548 | 60959 | ok (fail+handlers d=16) |
| S5b | 1 | S5 with 64 extra frames below the catching frame | 170 | 5874.9 | 5473.5 | 1527 | 14959 | ok (fail d=1) |
| S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 99 | 10127.3 | 9821.4 | 548 | 13916 | ok (fail d=16) |
| X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 2735 | 394.0 | 234.6 | 940 | 72250 | first of capture |
| X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 1118 | 1020.4 | 512.8 | 2212 | 1167 | ok (capture) |

### UniTask

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 61234 | 16.5 | 16.1 | 0 | 11750 | first of async ok n=2 |
| A1 | 3 | success, completed synchronously | 41007 | 24.9 | 24.2 | 0 | 417 | first of async ok n=3 |
| A1 | 5 | success, completed synchronously | 23632 | 41.8 | 40.4 | 0 | 417 | first of async ok n=5 |
| A2 | 2 | success, innermost suspends once (Gate) | 10005 | 115.5 | 101.1 | 0 | 74708 | ok (async ok n=2) |
| A2 | 3 | success, innermost suspends once (Gate) | 6861 | 154.5 | 143.0 | 0 | 1291 | ok (async ok n=3) |
| A2 | 5 | success, innermost suspends once (Gate) | 4197 | 257.2 | 232.2 | 0 | 1417 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 91 | 11595.4 | 11165.2 | 1052 | 166166 | first of async cancel n=2 |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 67 | 15308.1 | 14812.1 | 1433 | 16209 | first of async cancel n=3 |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 45 | 23230.9 | 22798.4 | 2280 | 32833 | first of async cancel n=5 |
| A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 56 | 18259.7 | 17845.3 | 724 | 64208 | ok (async cancel n=2) |
| A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 39 | 25973.7 | 24494.3 | 976 | 30833 | ok (async cancel n=3) |
| A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 24 | 40457.7 | 38514.3 | 1576 | 45834 | ok (async cancel n=5) |
| A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 23774 | 45.4 | 44.4 | 64 | 3098750 | ok (async cancel n=2) |
| A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 17234 | 58.0 | 54.8 | 64 | 500 | ok (async cancel n=3) |
| A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 12886 | 80.7 | 78.9 | 64 | 2708 | ok (async cancel n=5) |
| A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 4498 | 257.6 | 234.7 | 195 | 579750 | ok (async cancel n=2) |
| A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 3006 | 317.2 | 273.4 | 195 | 1375 | ok (async cancel n=3) |
| A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 2740 | 406.7 | 366.4 | 195 | 2083 | ok (async cancel n=5) |
| A6v | 2 | failure as struct result, synchronous | 47536 | 21.2 | 21.0 | 0 | 459 | first of async fail n=2 |
| A6v | 3 | failure as struct result, synchronous | 29519 | 35.9 | 35.0 | 0 | 166 | first of async fail n=3 |
| A6v | 5 | failure as struct result, synchronous | 16112 | 62.1 | 61.4 | 0 | 208 | first of async fail n=5 |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 82 | 12308.4 | 11917.7 | 2326 | 85000 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 61 | 16817.1 | 16530.8 | 3816 | 26834 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 41 | 26048.1 | 24758.8 | 7480 | 31833 | ok (async fail n=5) |

### Task

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 17641 | 64.2 | 61.0 | 193 | 931166 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 12264 | 100.3 | 90.1 | 290 | 250 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 7367 | 166.6 | 152.5 | 484 | 416 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 70 | 15472.7 | 14813.1 | 3964 | 86542 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 48 | 21674.6 | 20799.5 | 6744 | 30416 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 29 | 35508.8 | 33361.5 | 14400 | 42792 | ok (async cancel n=5) |
| A6t | 2 | failure thrown (InvalidOperationException), synchronous | 73 | 14375.6 | 13500.8 | 3851 | 3046583 | ok (async fail n=2) |
| A6t | 3 | failure thrown (InvalidOperationException), synchronous | 52 | 20500.8 | 19120.8 | 6644 | 27583 | ok (async fail n=3) |
| A6t | 5 | failure thrown (InvalidOperationException), synchronous | 32 | 32708.0 | 30908.7 | 14212 | 48042 | ok (async fail n=5) |

### Awaitable

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| A1 | 2 | success, completed synchronously | 3979 | 251.0 | 244.6 | 0 | 3765792 | ok (async ok n=2) |
| A1 | 3 | success, completed synchronously | 2518 | 407.7 | 400.8 | 0 | 4541 | ok (async ok n=3) |
| A1 | 5 | success, completed synchronously | 1477 | 680.0 | 669.9 | 0 | 5792 | ok (async ok n=5) |
| A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 36 | 28032.6 | 26755.1 | 2836 | 1944709 | ok (async cancel n=2) |
| A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 26 | 40321.5 | 38708.7 | 4788 | 47167 | ok (async cancel n=3) |
| A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 16 | 65098.0 | 62578.1 | 9952 | 73875 | ok (async cancel n=5) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
sync,S1,1,"success, plain int return",791369,1.30,1.28,0.0,250,131328,"first of ok d=1",1.28;1.28;1.28;1.28;1.29;1.29;1.29;1.29;1.29;1.29;1.29;1.30;1.30;1.30;1.30;1.30;1.31;1.31;1.31;1.31;1.32;1.32;1.32;1.38
sync,S1,4,"success, plain int return",196433,5.13,4.61,0.0,167,132864,"first of ok d=4",4.61;4.68;4.80;4.81;4.81;4.82;4.91;4.93;5.04;5.04;5.11;5.11;5.13;5.17;5.19;5.21;5.24;5.26;5.29;5.31;5.33;5.35;5.37;5.39
sync,S1,16,"success, plain int return",55868,19.64,18.41,0.0,375,139008,"first of ok d=16",18.41;18.48;18.62;18.66;18.83;18.89;18.99;19.11;19.18;19.18;19.22;19.54;19.64;19.92;20.12;20.59;20.68;20.94;21.36;21.52;21.55;21.55;21.97;22.09
sync,S2,1,"success, struct result checked per level",524949,2.06,1.78,0.0,292,131328,"ok (ok d=1)",1.78;1.79;1.87;1.89;1.91;1.97;1.98;2.00;2.00;2.03;2.04;2.04;2.06;2.06;2.06;2.10;2.10;2.15;2.16;2.16;2.16;2.17;2.19;2.20
sync,S2,4,"success, struct result checked per level",163600,6.10,5.90,0.0,125,132864,"ok (ok d=4)",5.90;5.91;5.93;5.93;5.95;5.96;5.98;5.98;6.03;6.06;6.07;6.07;6.10;6.12;6.17;6.18;6.19;6.21;6.21;6.22;6.24;6.25;6.42;6.42
sync,S2,16,"success, struct result checked per level",45398,22.26,21.89,0.0,208,139008,"ok (ok d=16)",21.89;21.92;22.05;22.06;22.13;22.15;22.15;22.16;22.17;22.20;22.22;22.22;22.26;22.30;22.30;22.32;22.34;22.38;22.42;22.44;22.45;22.52;22.53;22.73
sync,S3,1,"success, try/catch per level, nothing thrown",976555,1.16,1.06,0.0,333,131328,"ok (ok d=1)",1.06;1.09;1.10;1.10;1.11;1.11;1.12;1.12;1.12;1.15;1.16;1.16;1.16;1.18;1.19;1.19;1.21;1.21;1.21;1.22;1.23;1.27;1.27;1.31
sync,S3,4,"success, try/catch per level, nothing thrown",208712,5.21,4.29,0.0,84,132864,"ok (ok d=4)",4.29;4.39;4.51;4.63;4.74;4.86;4.89;4.90;4.97;4.99;5.06;5.20;5.21;5.26;5.27;5.29;5.30;5.31;5.31;5.33;5.37;5.51;5.53;5.57
sync,S3,16,"success, try/catch per level, nothing thrown",56641,21.33,19.28,0.0,208,139008,"ok (ok d=16)",19.28;19.43;19.54;19.93;20.39;20.49;20.64;20.71;20.78;21.27;21.28;21.31;21.33;21.34;21.36;21.43;21.48;21.51;21.52;21.55;21.72;21.85;21.95;22.42
sync,S4,1,"failure as struct result, checked per level",772800,1.30,1.28,0.0,458,51330816,"first of fail d=1",1.28;1.28;1.28;1.28;1.29;1.29;1.30;1.30;1.30;1.30;1.30;1.30;1.30;1.30;1.32;1.32;1.34;1.34;1.35;1.39;1.40;1.41;1.45;1.87
sync,S4,4,"failure as struct result, checked per level",193948,5.83,5.28,0.0,250,51330816,"first of fail d=4",5.28;5.29;5.47;5.48;5.54;5.58;5.58;5.60;5.65;5.72;5.74;5.81;5.83;5.93;6.42;6.59;6.62;6.86;6.96;7.11;8.06;8.11;26.54;27.87
sync,S4,16,"failure as struct result, checked per level",46395,21.86,21.47,0.0,375,51330816,"first of fail d=16",21.47;21.48;21.50;21.52;21.56;21.61;21.61;21.62;21.71;21.76;21.77;21.79;21.86;21.88;21.88;21.90;21.99;22.01;22.10;22.15;22.55;23.26;25.19;29.80
sync,S5,1,"throw new, caught once at the top",284,3663.75,3550.87,323.6,44958,51330816,"ok (fail d=1)",3550.87;3562.35;3588.08;3590.63;3606.31;3612.25;3612.58;3613.24;3619.28;3627.95;3647.15;3652.12;3663.75;3677.60;3680.05;3687.06;3688.03;3706.85;3710.72;3738.72;3745.80;3769.75;3784.06;3798.18
sync,S5,4,"throw new, caught once at the top",219,4954.46,4790.19,350.7,6791,51330816,"ok (fail d=4)",4790.19;4847.20;4864.99;4880.64;4886.89;4889.13;4902.02;4909.44;4916.45;4928.27;4935.19;4941.52;4954.46;4956.19;5000.78;5006.14;5009.63;5010.58;5055.65;5066.76;5068.52;5109.18;5126.36;5131.66
sync,S5,16,"throw new, caught once at the top",96,10510.31,9928.93,552.0,20041,51330816,"ok (fail d=16)",9928.93;9934.35;9943.14;9985.30;10000.98;10015.30;10029.89;10071.45;10093.97;10111.28;10206.33;10234.21;10510.31;10536.30;10925.02;11026.31;12391.65;12599.77;13037.05;13496.53;13501.25;13810.98;15058.27;16097.88
sync,S6,1,"throw new, catch + throw; per level",146,7943.46,6520.37,320.9,56750,563330816,"first of fail+handlers d=1",6520.37;6592.86;6615.94;6619.97;6652.08;6664.88;6692.49;6693.39;6697.95;6704.91;6724.46;6796.59;7943.46;9120.94;10113.76;10645.69;10707.48;10709.05;10772.83;10799.16;10918.95;12299.34;13455.02;14070.99
sync,S6,4,"throw new, catch + throw; per level",54,17384.74,16853.10,340.0,52792,2099330816,"first of fail+handlers d=4",16853.10;16861.21;17033.28;17079.19;17129.63;17132.43;17171.78;17200.62;17270.74;17306.04;17330.06;17367.19;17384.74;17398.63;17526.91;17800.83;17979.65;18061.44;18139.37;19512.44;20530.67;21353.78;25658.76;26037.90
sync,S6,16,"throw new, catch + throw; per level",17,60911.78,56395.21,548.0,59375,8243330816,"first of fail+handlers d=16",56395.21;56678.01;56895.84;56907.77;57030.02;57159.93;57283.69;57437.49;57669.12;57790.76;57918.20;57935.65;60911.78;61172.17;62424.33;65255.21;66837.94;67759.80;69836.40;71063.12;77772.37;78156.57;80924.94;89741.12
sync,S7,1,"throw a pre-allocated instance, caught at the top",287,3682.80,3528.13,158.8,26292,51330816,"ok (fail d=1)",3528.13;3532.94;3555.08;3561.19;3571.59;3607.83;3610.06;3614.04;3629.72;3632.97;3650.22;3657.59;3682.80;3683.09;3690.06;3707.06;3719.15;3727.37;3775.44;3784.44;3785.24;3796.82;3918.59;3928.06
sync,S7,4,"throw a pre-allocated instance, caught at the top",215,4913.11,4814.03,189.3,10792,51330816,"ok (fail d=4)",4814.03;4840.24;4853.54;4855.72;4873.21;4880.33;4881.81;4882.44;4901.19;4906.13;4912.04;4912.60;4913.11;4920.13;4924.15;4934.88;4975.44;4978.10;4981.13;4996.71;5013.83;5014.17;5027.13;5035.20
sync,S7,16,"throw a pre-allocated instance, caught at the top",104,9995.04,9837.74,388.9,15208,51330816,"ok (fail d=16)",9837.74;9857.12;9874.85;9923.03;9932.44;9936.45;9943.41;9944.76;9972.40;9978.47;9983.72;9994.94;9995.04;10035.01;10035.16;10035.76;10062.85;10080.78;10089.90;10147.34;10185.70;10185.75;10213.19;10250.15
sync,S8,1,"throw new, try/finally per level",153,6758.65,6576.63,321.3,13584,563330816,"ok (fail+handlers d=1)",6576.63;6590.65;6631.43;6663.91;6666.56;6676.23;6688.52;6711.02;6722.33;6732.09;6736.55;6750.92;6758.65;6788.74;6819.00;6841.47;6850.87;6913.30;6953.23;6993.09;7003.44;7030.91;7059.47;7081.46
sync,S8,4,"throw new, try/finally per level",59,17148.57,16740.29,340.0,19125,2099330816,"ok (fail+handlers d=4)",16740.29;16760.06;16788.14;16896.28;16920.20;16944.92;16945.26;16948.36;16951.63;16990.29;17029.40;17033.90;17148.57;17161.63;17222.37;17228.20;17239.49;17260.07;17332.90;17336.78;17397.15;17523.13;17583.33;17745.59
sync,S8,16,"throw new, try/finally per level",17,58225.79,57695.15,548.0,60959,8243330816,"ok (fail+handlers d=16)",57695.15;57857.23;57881.43;57903.19;58110.60;58128.97;58128.99;58137.26;58137.88;58208.02;58208.32;58212.31;58225.79;58230.71;58314.04;58431.07;58470.58;58660.23;58757.65;58852.32;58972.42;59334.56;59401.03;60228.25
sync,S5b,1,"S5 with 64 extra frames below the catching frame",170,5874.91,5473.53,1527.0,14959,51330816,"ok (fail d=1)",5473.53;5485.57;5489.49;5491.27;5493.90;5500.21;5506.19;5576.01;5700.73;5732.63;5767.95;5807.69;5874.91;5913.60;5924.17;5975.95;6008.36;6062.19;6115.44;6214.49;6221.78;6232.81;6344.88;6355.30
sync,S5n,16,"S5 with Application.SetStackTraceLogType(all, None)",99,10127.31,9821.39,548.2,13916,51330816,"ok (fail d=16)",9821.39;9825.97;9876.21;9926.56;10012.84;10057.24;10062.92;10076.07;10082.65;10106.95;10112.01;10117.95;10127.31;10150.93;10167.61;10177.77;10191.39;10198.07;10265.47;10271.25;10308.61;10427.45;10522.31;10602.01
sync,X1,4,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",2735,394.04,234.60,940.0,72250,51330816,"first of capture",234.60;234.95;237.74;239.07;241.31;241.44;250.90;251.57;253.75;263.61;354.89;368.36;394.04;394.23;417.33;417.73;417.83;418.58;419.96;422.14;426.23;430.49;449.62;459.61
sync,X1,16,"ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw)",1118,1020.40,512.83,2212.2,1167,51330816,"ok (capture)",512.83;527.78;531.07;534.78;534.85;537.73;545.64;545.87;570.35;580.92;851.46;874.35;1020.40;1039.62;1056.63;1070.84;1085.62;1119.06;1194.91;1215.38;1273.35;1343.79;1390.65;1584.20
UniTask,A1,2,"success, completed synchronously",61234,16.53,16.13,0.0,11750,131840,"first of async ok n=2",16.13;16.15;16.25;16.27;16.27;16.30;16.33;16.36;16.36;16.37;16.45;16.53;16.53;16.72;16.74;16.78;16.91;16.97;17.04;17.04;17.04;17.14;17.21;17.60
UniTask,A1,3,"success, completed synchronously",41007,24.95,24.17,0.0,417,132352,"first of async ok n=3",24.17;24.27;24.36;24.39;24.45;24.49;24.57;24.58;24.71;24.73;24.73;24.75;24.95;25.04;25.11;25.32;25.39;25.42;25.53;25.56;25.59;25.87;25.96;26.11
UniTask,A1,5,"success, completed synchronously",23632,41.85,40.43,0.0,417,133376,"first of async ok n=5",40.43;40.63;40.84;40.92;40.95;40.96;41.01;41.04;41.04;41.40;41.45;41.50;41.85;41.93;42.02;42.16;42.24;42.39;42.48;42.55;42.80;42.85;43.85;45.65
UniTask,A2,2,"success, innermost suspends once (Gate)",10005,115.55,101.13,0.0,74708,131840,"ok (async ok n=2)",101.13;101.52;101.64;101.65;102.14;102.68;102.94;103.67;104.57;105.27;108.54;108.64;115.55;117.42;117.64;117.83;119.34;119.76;119.80;120.31;121.59;122.18;123.03;147.18
UniTask,A2,3,"success, innermost suspends once (Gate)",6861,154.47,143.03,0.0,1291,132352,"ok (async ok n=3)",143.03;143.66;144.15;145.70;146.30;146.45;146.67;146.92;149.34;149.69;151.83;153.52;154.47;154.56;154.57;155.84;155.92;155.93;157.94;160.18;161.23;162.03;162.17;179.04
UniTask,A2,5,"success, innermost suspends once (Gate)",4197,257.17,232.16,0.0,1417,133376,"ok (async ok n=5)",232.16;233.79;238.15;238.67;239.32;240.35;243.90;245.35;247.70;250.96;252.08;254.75;257.17;259.71;263.49;263.64;264.72;270.96;272.92;273.14;279.02;281.88;285.79;291.12
UniTask,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",91,11595.41,11165.18,1052.1,166166,102530816,"first of async cancel n=2",11165.18;11240.10;11288.80;11333.10;11335.91;11355.08;11360.23;11364.41;11427.88;11491.30;11494.56;11526.38;11595.41;11619.50;11639.48;11669.98;11684.75;11713.09;11769.52;11835.56;11892.11;11961.36;11963.83;11983.52
UniTask,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",67,15308.07,14812.11,1432.8,16209,102530816,"first of async cancel n=3",14812.11;14885.03;14886.82;14960.75;15021.92;15045.32;15132.31;15147.47;15220.69;15244.87;15253.42;15266.01;15308.07;15358.21;15365.83;15421.02;15500.39;15587.22;15693.64;15717.04;15779.54;15926.07;15973.64;16010.34
UniTask,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",45,23230.91,22798.38,2280.0,32833,102530816,"first of async cancel n=5",22798.38;22841.67;22904.98;22912.62;22936.92;22952.09;22960.88;22987.27;22990.63;23073.14;23131.60;23215.86;23230.91;23253.94;23267.36;23445.14;23491.55;23564.70;23594.21;23780.32;23841.44;24347.46;24512.96;28370.25
UniTask,A4,2,"OCE after one suspension (Gate TrySetCanceled)",56,18259.67,17845.33,724.0,64208,102530816,"ok (async cancel n=2)",17845.33;17881.88;17949.41;17970.89;18024.65;18036.27;18043.34;18196.06;18202.66;18220.80;18247.02;18255.86;18259.67;18312.96;18326.36;18353.61;18401.88;18492.75;18556.17;18582.03;18736.05;18871.28;18953.22;19279.30
UniTask,A4,3,"OCE after one suspension (Gate TrySetCanceled)",39,25973.70,24494.26,976.0,30833,102530816,"ok (async cancel n=3)",24494.26;24499.59;24527.64;24564.37;24636.48;24778.84;24950.59;25026.44;25059.43;25275.51;25673.74;25803.02;25973.70;25990.39;26134.09;26160.12;26250.80;26289.39;26338.27;26435.23;26452.86;26610.98;27243.46;27931.89
UniTask,A4,5,"OCE after one suspension (Gate TrySetCanceled)",24,40457.68,38514.33,1576.0,45834,102530816,"ok (async cancel n=5)",38514.33;38992.84;38998.70;39133.04;39184.68;39190.54;39424.05;39557.72;39611.33;39811.20;39812.72;40009.33;40457.68;40758.02;40977.65;41677.08;41725.05;41996.53;42061.20;42995.87;43240.66;43592.45;55388.89;59919.06
UniTask,A5s,2,"cancel as value: SuppressCancellationThrow, synchronous",23774,45.40,44.36,63.8,3098750,102530816,"ok (async cancel n=2)",44.36;44.55;44.56;44.56;44.62;44.65;44.70;44.78;44.89;44.97;45.17;45.28;45.40;45.54;45.80;46.22;46.28;46.51;46.78;53.45;54.75;57.07;58.72;58.85
UniTask,A5s,3,"cancel as value: SuppressCancellationThrow, synchronous",17234,57.97,54.77,63.8,500,102530816,"ok (async cancel n=3)",54.77;54.84;55.21;55.35;55.39;55.68;55.91;56.14;56.63;56.95;57.38;57.91;57.97;58.79;59.08;59.91;67.76;78.97;81.31;87.17;104.01;117.77;132.92;222.22
UniTask,A5s,5,"cancel as value: SuppressCancellationThrow, synchronous",12886,80.72,78.91,63.8,2708,102530816,"ok (async cancel n=5)",78.91;78.94;79.12;79.12;79.72;79.89;79.94;80.10;80.16;80.16;80.29;80.38;80.72;80.82;80.90;80.91;80.92;80.96;81.34;81.43;81.60;81.60;81.90;98.23
UniTask,A5p,2,"cancel as value: SuppressCancellationThrow after suspension",4498,257.65,234.67,195.2,579750,102530816,"ok (async cancel n=2)",234.67;237.28;237.74;238.09;241.03;242.20;246.19;246.98;249.09;250.54;251.64;253.62;257.65;258.58;259.46;260.35;264.94;265.97;271.19;272.16;285.14;286.21;303.54;332.89
UniTask,A5p,3,"cancel as value: SuppressCancellationThrow after suspension",3006,317.17,273.42,195.2,1375,102530816,"ok (async cancel n=3)",273.42;291.55;296.94;297.80;298.56;300.77;300.80;303.51;303.78;304.33;306.63;314.27;317.17;317.77;319.73;322.99;326.51;384.35;417.92;497.18;600.19;650.32;728.50;929.58
UniTask,A5p,5,"cancel as value: SuppressCancellationThrow after suspension",2740,406.74,366.37,195.2,2083,102530816,"ok (async cancel n=5)",366.37;372.11;377.31;381.13;387.66;388.33;396.14;398.96;400.39;401.50;403.09;406.58;406.74;420.26;423.53;425.09;426.48;426.51;427.02;431.18;434.02;442.77;454.83;456.77
UniTask,A6v,2,"failure as struct result, synchronous",47536,21.22,20.97,0.0,459,51330816,"first of async fail n=2",20.97;20.98;21.01;21.08;21.09;21.10;21.16;21.16;21.16;21.17;21.17;21.22;21.22;21.25;21.26;21.27;21.27;21.29;21.35;21.35;21.37;21.44;21.45;21.47
UniTask,A6v,3,"failure as struct result, synchronous",29519,35.88,35.00,0.0,166,51330816,"first of async fail n=3",35.00;35.15;35.17;35.26;35.28;35.59;35.59;35.60;35.64;35.66;35.83;35.86;35.88;35.96;35.97;36.00;36.12;36.17;36.18;36.23;36.33;37.08;39.86;42.21
UniTask,A6v,5,"failure as struct result, synchronous",16112,62.11,61.44,0.0,208,51330816,"first of async fail n=5",61.44;61.50;61.55;61.63;61.66;61.75;61.76;61.85;61.88;61.91;61.94;61.97;62.11;62.12;62.13;62.18;62.31;62.36;62.44;62.46;62.56;62.90;63.02;63.39
UniTask,A6t,2,"failure thrown (InvalidOperationException), synchronous",82,12308.43,11917.75,2325.9,85000,51330816,"ok (async fail n=2)",11917.75;11942.90;12059.77;12064.34;12083.14;12146.34;12156.76;12189.15;12192.07;12231.58;12243.33;12305.96;12308.43;12414.13;12464.30;12483.23;12701.41;12773.43;12788.05;12830.92;12909.80;12957.38;13072.28;16703.06
UniTask,A6t,3,"failure thrown (InvalidOperationException), synchronous",61,16817.11,16530.82,3816.0,26834,51330816,"ok (async fail n=3)",16530.82;16575.22;16600.15;16640.80;16705.00;16712.00;16750.43;16759.31;16780.65;16791.07;16804.39;16812.93;16817.11;16927.68;16953.47;16955.94;17076.42;17196.38;17285.18;17431.69;17566.68;17863.22;18142.33;23453.72
UniTask,A6t,5,"failure thrown (InvalidOperationException), synchronous",41,26048.15,24758.76,7480.0,31833,51330816,"ok (async fail n=5)",24758.76;25075.08;25113.19;25171.49;25231.33;25343.25;25501.90;25644.43;25785.95;25975.99;25987.42;26005.59;26048.15;26069.11;26164.89;26201.60;26219.26;26296.50;26477.65;27299.67;27440.16;27508.90;27766.26;33775.79
Task,A1,2,"success, completed synchronously",17641,64.23,60.98,193.0,931166,131840,"ok (async ok n=2)",60.98;61.29;61.72;62.28;62.61;63.03;63.58;63.72;64.04;64.05;64.09;64.18;64.23;65.34;66.33;67.84;71.45;71.98;80.31;80.68;80.83;84.28;84.75;85.22
Task,A1,3,"success, completed synchronously",12264,100.33,90.14,290.0,250,132352,"ok (async ok n=3)",90.14;90.61;91.63;92.06;93.99;94.04;94.11;94.36;95.32;97.45;97.83;98.00;100.33;101.24;101.71;101.95;102.26;102.80;119.69;119.71;121.52;128.24;128.29;128.94
Task,A1,5,"success, completed synchronously",7367,166.61,152.52,484.2,416,133376,"ok (async ok n=5)",152.52;153.27;154.04;157.22;158.40;159.00;159.40;159.79;159.90;163.12;163.70;164.95;166.61;166.74;168.04;169.35;169.82;179.50;201.73;202.44;203.61;211.52;213.08;267.80
Task,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",70,15472.69,14813.10,3964.3,86542,102530816,"ok (async cancel n=2)",14813.10;14922.54;15034.01;15135.42;15164.51;15225.59;15276.93;15296.06;15314.51;15319.42;15320.46;15328.94;15472.69;15514.88;15642.56;15694.94;15934.08;15958.11;15980.28;16015.62;16039.66;16095.39;16176.34;16290.92
Task,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",48,21674.59,20799.48,6744.0,30416,102530816,"ok (async cancel n=3)",20799.48;21150.93;21166.78;21201.27;21220.06;21244.58;21281.14;21284.18;21363.18;21377.28;21427.63;21535.82;21674.59;22100.69;22203.12;22254.78;22264.43;22267.47;22305.99;22377.71;22458.34;22474.60;22661.68;29843.97
Task,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",29,35508.79,33361.53,14400.0,42792,102530816,"ok (async cancel n=5)",33361.53;33551.90;33699.89;33759.87;33930.50;33930.86;33992.64;33996.95;34256.29;34276.22;35010.59;35498.21;35508.79;35721.80;35770.12;35904.45;35920.97;35952.94;35983.84;35999.81;36448.64;36520.66;36596.44;37183.72
Task,A6t,2,"failure thrown (InvalidOperationException), synchronous",73,14375.58,13500.78,3850.5,3046583,51330816,"ok (async fail n=2)",13500.78;13572.06;13585.04;13644.76;13667.88;13681.72;13684.86;13700.20;13903.40;14233.23;14244.65;14251.21;14375.58;14385.63;14425.08;14426.87;14453.27;14639.91;14723.18;14961.83;15072.35;15195.77;15366.51;16347.32
Task,A6t,3,"failure thrown (InvalidOperationException), synchronous",52,20500.80,19120.79,6644.0,27583,51330816,"ok (async fail n=3)",19120.79;19299.18;19318.11;19378.60;19404.64;19503.40;19627.10;19669.67;19817.81;19819.71;20195.42;20473.76;20500.80;20520.23;20564.10;20704.63;20733.67;20757.61;20835.63;21055.49;21310.90;21658.55;27059.69;37671.88
Task,A6t,5,"failure thrown (InvalidOperationException), synchronous",32,32708.01,30908.68,14212.0,48042,51330816,"ok (async fail n=5)",30908.68;31045.25;31113.60;31221.04;31235.35;31260.74;31372.39;31660.16;31722.50;32377.93;32630.21;32704.91;32708.01;32792.80;32849.29;32953.12;33273.60;33362.79;33403.00;33766.76;33784.34;34035.64;34132.81;55416.50
Awaitable,A1,2,"success, completed synchronously",3979,250.98,244.57,0.0,3765792,131840,"ok (async ok n=2)",244.57;248.43;248.44;248.78;248.84;249.22;249.66;249.72;249.82;249.89;250.90;250.91;250.98;251.09;251.10;251.36;251.42;251.52;251.54;252.21;253.00;253.06;254.31;254.48
Awaitable,A1,3,"success, completed synchronously",2518,407.75,400.77,0.0,4541,132352,"ok (async ok n=3)",400.77;402.58;404.05;404.65;405.42;405.47;405.51;405.58;405.72;406.36;407.40;407.48;407.75;408.17;408.43;408.57;412.47;412.64;413.37;414.35;414.96;415.27;415.87;416.97
Awaitable,A1,5,"success, completed synchronously",1477,680.01,669.91,0.0,5792,133376,"ok (async ok n=5)",669.91;672.08;673.17;673.82;676.53;677.25;677.80;678.71;679.20;679.28;679.83;679.87;680.01;680.17;681.12;682.00;683.84;684.44;684.66;685.41;686.08;687.00;690.45;691.30
Awaitable,A3,2,"OCE: ThrowIfCancellationRequested, synchronous",36,28032.56,26755.06,2836.0,1944709,102530816,"ok (async cancel n=2)",26755.06;27539.93;27583.90;27617.91;27622.40;27627.60;27680.56;27711.81;27724.10;27827.55;27910.30;27948.06;28032.56;28120.51;28182.73;28183.31;28265.05;28314.24;28371.96;28394.82;28753.18;29162.76;29367.92;29915.94
Awaitable,A3,3,"OCE: ThrowIfCancellationRequested, synchronous",26,40321.51,38708.73,4788.0,47167,102530816,"ok (async cancel n=3)",38708.73;39151.03;39360.97;39454.32;39454.52;39645.03;39646.83;39765.23;39817.90;39888.42;39940.10;40120.99;40321.51;40453.53;40498.00;40517.23;40530.04;40649.64;40790.67;40920.07;41928.90;42722.15;43394.63;43428.68
Awaitable,A3,5,"OCE: ThrowIfCancellationRequested, synchronous",16,65097.97,62578.12,9952.0,73875,102530816,"ok (async cancel n=5)",62578.12;62578.13;62819.99;62937.15;63195.30;63359.38;63634.12;63717.77;63844.08;64350.91;64536.46;65055.98;65097.97;65113.95;65461.27;65837.56;66237.29;66432.95;66561.86;66833.34;67169.27;69205.73;69261.71;89250.31
```

<!-- run.sh: pass 3 of 3; waited 0s for 1-min load < 8 (saw 6.60); uptime before: 3:08  up 239 days,  9:09, 2 users, load averages: 6.60 7.66 7.02; uptime after: 3:09  up 239 days,  9:11, 2 users, load averages: 6.19 7.41 6.98; other Unity processes at start: 51533:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51728:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity 51734:/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity ; exit code 0 -->
