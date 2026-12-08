## Unity 6000.0.85f2 player, IL2CPP

- Runtime: Mono Unity IL2CPP (Dec  9 2026 03:39:50); scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: variant bench; Unity 6000.0.85f2; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.10; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: operations per frame calibrated per row to about 1 ms of work; first pass warms up in 5 rounds of 24 frames with 120 ms pauses; allocation over 16 frames of 64 to 1024 operations (minimum over passes); 12 samples of 8 frames per pass, 2 passes over the list; median and minimum over all samples of a row.

### Correctness

```
PASS own default(Result<int, Error>) is a failure with ErrorKind.Uninitialized
INFO CFE default(Result<int, Error>)  [IsSuccess = True, IsFailure = False, Value = 0]
PASS own Result.Try lets OperationCanceledException through
INFO CFE Result.Try(() => throw new OperationCanceledException())  [returned a Result: IsFailure = True, Error = "The operation was canceled."]
PASS Companion UnityResult.Try (CFE types) lets OperationCanceledException through
PASS own Result.Try turns an exception into a failure that keeps the exception  [exception.InvalidOperationException: boom (Correctness.cs:88)]
PASS Error records file name and line in this player  [probe.site: where am I (Correctness.cs:93)]
INFO Error.File (the string the compiler embedded)  [~/orca/workspaces/Unity-NOPE/nope-synthesis-121/docs/design/2.0/prototypes/unity/work/6000.0.85f2-il2cpp-bench-minimal/Assets/Bench/Correctness.cs]
INFO Environment.StackTrace has file names in this player  [no]
PASS Json.Parse: valid text
PASS Json.Parse: empty text is a failure
PASS Json.Parse: broken text is a failure  [json.syntax: JSON parse error: Invalid value. (Correctness.cs:102)]
PASS Companion CfeJson.Parse: broken text is a failure (CFE Result)
PASS SaveFiles.ReadText: a missing file is NotFound
PASS SaveFiles.WriteText then ReadText
PASS own Maybe<T> round-trips through JsonUtility  [{"name":"Ann","level":7,"lastSlot":{"hasValue":true,"value":2},"nickname":{"hasValue":true,"value":"A"},"unset":{"hasValue":false,"value":0},"companionSlot":{"hasValue":true,"value":5}}]
PASS Companion SerializableMaybe<T> round-trips through JsonUtility and converts to CFE Maybe
PASS Destroy, same frame: the object is still alive and own Maybe has a value  [same frame: own HasValue = True, CFE HasValue = True, CFE + TryGetAlive = True, Unity (go != null) = True]
PASS Destroy, next frame: own Maybe<GameObject>.HasValue is false  [next frame: own HasValue = False, CFE HasValue = True, CFE + TryGetAlive = False, Unity (go != null) = False]
PASS Destroy, next frame: own Maybe equals None
INFO CFE Maybe<GameObject> of a destroyed object  [HasValue = True; with Companion TryGetAlive = False]
PASS Companion TryGetAlive sees the destroyed object
PASS own Maybe.From(destroyed object) is None
INFO CFE Maybe.From(destroyed object)  [HasValue = True]
PASS Companion AliveOrNone(destroyed object) is None
PASS DestroyImmediate: own Maybe<IProbe> and Maybe<object> lose the value at once  [own Maybe<IProbe> = False, own Maybe<object> = False, CFE Maybe<IProbe> = True]
PASS engine-free check agrees (interface, object, concrete)
PASS own Maybe<string> keeps its value
PASS async UniTask guard: early return disposes `using` and runs `finally`  [step.failed (Correctness.cs:225) <- guard with cleanup]
PASS async Awaitable guard: early return disposes `using` and runs `finally`
PASS Awaitable<Result<int, Error>> carries a success across a real suspension
PASS UniTaskResult.Try: an exception after a suspension becomes a failure
PASS UniTaskResult.Try: cancellation stays an OperationCanceledException
PASS CancellationAsError: the explicit opt-in returns Error.Canceled without a throw reaching the caller
PASS Assets.Load: an existing Resources asset
PASS Assets.Load: a missing asset is NotFound, with the caller's line  [asset.not_found: proto_missing (Correctness.cs:291)]
PASS Http.GetText: file:// URL of an existing file
PASS Http.GetText: an unreachable URL is a failure value  [http.status.404: HTTP/1.1 404 Not Found (Correctness.cs:297)]
PASS Http.GetText: a cancelled token is an OperationCanceledException, not a failure value
PASS Http.GetText: cancelling a request in flight aborts it and throws OperationCanceledException  [returned 0.01 s after the cancel]
```

CORRECTNESS: all checks passed


### control

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| K0 | 0 | empty loop (negative control: 0 B) | 1048576 | 0.7 | 0.7 | 0 | 8500 | first of control |
| K1 | 0 | new object() per operation (positive control) | 77028 | 13.7 | 9.0 | 32 | 1800 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 41101 | 25.8 | 14.8 | 80 | 26200 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 498661 | 2.2 | 2.1 | 0 | 16000 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 562107 | 1.8 | 1.8 | 0 | 200 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 57182 | 19.1 | 18.2 | 0 | 21200 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 204177 | 5.3 | 4.5 | 0 | 87000 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 74599 | 14.6 | 13.9 | 0 | 21900 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 18552 | 58.8 | 57.3 | 0 | 507400 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 40576 | 27.7 | 26.5 | 0 | 1514900 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 47174 | 23.2 | 22.5 | 0 | 1617500 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 640076 | 1.9 | 1.7 | 0 | 100 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 109 | 10224.0 | 9747.6 | 397 | 50900 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 45673 | 23.9 | 23.0 | 0 | 500 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 320708 | 3.6 | 3.4 | 0 | 400 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 56136 | 19.5 | 18.8 | 0 | 1100 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 7602 | 144.2 | 98.9 | 256 | 8600 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 12561 | 85.5 | 62.6 | 128 | 8400 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 54084 | 20.3 | 19.6 | 0 | 2100 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 37884 | 29.1 | 27.1 | 0 | 314500 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 9095 | 119.5 | 114.4 | 0 | 32600 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 990 | 1094.4 | 1021.7 | 0 | 594000 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7166 | 152.4 | 145.6 | 0 | 1203300 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 7098 | 153.6 | 146.9 | 0 | 901400 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 4393 | 248.2 | 192.0 | 324 | 5300 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 6848 | 213.8 | 206.2 | 0 | 80000 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 393 | 2645.7 | 2471.9 | 732 | 2391300 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 36 | 29305.9 | 28063.5 | 2628 | 1048300 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 10270 | 104.3 | 99.8 | 0 | 2000 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 1331 | 819.6 | 783.1 | 0 | 9300 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7401 | 145.3 | 137.7 | 0 | 8700 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 4166 | 263.7 | 209.9 | 256 | 3600 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 444 | 2335.5 | 2052.8 | 923 | 18000 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 4345 | 252.3 | 240.5 | 0 | 83300 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 3460 | 315.5 | 301.7 | 0 | 59300 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 3649 | 307.3 | 288.7 | 0 | 90800 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.7 | 0.6 | 0 | 0 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 300 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 551016 | 1.9 | 1.9 | 0 | 400 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 313107 | 3.4 | 3.3 | 0 | 700 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 324806 | 3.4 | 3.1 | 0 | 1400 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 200 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 341547 | 3.2 | 3.1 | 0 | 800 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 617718 | 1.7 | 1.7 | 0 | 300 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.2 | 0.2 | 0 | 100 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 280889 | 3.9 | 3.8 | 0 | 900 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 40680 | 27.4 | 25.8 | 0 | 2700 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 155278 | 7.1 | 6.8 | 0 | 2000 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 51644 | 23.1 | 22.0 | 48 | 7200 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",1048576,0.68,0.66,0.0,8500,130816,"first of control",0.66;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.69
control,K1,0,"new object() per operation (positive control)",77028,13.74,9.01,31.8,1800,130816,"ok (control)",9.01;9.09;9.13;9.16;9.17;9.18;9.21;9.24;9.25;10.93;12.04;12.06;13.74;13.85;13.88;14.00;14.01;14.12;14.14;14.14;14.16;14.24;14.25;14.51
control,K2,0,"new long[4] per operation (positive control)",41101,25.85,14.75,80.0,26200,130816,"ok (control)",14.75;14.82;14.83;14.84;14.87;14.99;15.10;15.12;15.21;19.14;19.39;19.43;25.85;25.93;26.12;26.15;26.27;26.27;26.31;26.94;26.97;27.04;27.33;27.40
sync,P1,3,"no library: bool TryX(out value, out enum)",498661,2.17,2.08,0.0,16000,132352,"first of sync ok",2.08;2.10;2.10;2.11;2.12;2.12;2.12;2.14;2.15;2.15;2.15;2.16;2.17;2.18;2.18;2.19;2.19;2.19;2.19;2.19;2.19;2.20;2.20;2.26
sync,P2,3,"no library: exceptions, nothing thrown",562107,1.79,1.77,0.0,200,132352,"ok (sync ok)",1.77;1.77;1.77;1.77;1.78;1.78;1.78;1.78;1.78;1.78;1.79;1.79;1.79;1.80;1.81;1.81;1.81;1.81;1.81;1.81;1.82;1.82;1.83;1.90
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",57182,19.13,18.19,0.0,21200,132352,"ok (sync ok)",18.19;18.31;18.47;18.64;18.67;18.74;18.78;18.80;18.86;18.87;18.93;19.12;19.13;19.14;19.17;19.19;19.20;19.21;19.23;19.23;19.24;19.28;19.35;19.36
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",204177,5.27,4.47,0.0,87000,132352,"ok (sync ok)",4.47;4.50;4.52;4.57;4.64;4.71;4.78;4.81;5.01;5.20;5.21;5.22;5.27;5.34;5.49;5.58;5.59;5.59;5.60;5.60;5.65;5.66;5.66;5.69
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",74599,14.55,13.90,0.0,21900,132352,"ok (sync ok)",13.90;14.02;14.09;14.12;14.16;14.20;14.31;14.41;14.42;14.49;14.49;14.51;14.55;14.56;14.63;14.63;14.65;14.68;14.68;14.69;14.72;14.76;14.85;15.25
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",18552,58.78,57.31,0.0,507400,132352,"ok (sync ok)",57.31;57.64;57.69;57.71;57.82;57.84;57.92;58.02;58.15;58.18;58.33;58.59;58.78;58.79;58.92;59.09;59.16;59.56;59.57;59.61;59.69;59.81;60.10;60.21
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",40576,27.67,26.53,0.0,1514900,132352,"ok (sync ok)",26.53;26.60;26.61;26.77;26.77;26.85;27.01;27.09;27.11;27.41;27.54;27.64;27.67;27.80;27.96;27.97;27.98;28.00;28.02;28.02;28.03;28.05;28.09;28.43
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",47174,23.24,22.54,0.0,1617500,132352,"ok (sync ok)",22.54;22.57;22.72;22.82;22.83;22.84;22.89;22.94;23.13;23.18;23.18;23.24;23.24;23.28;23.29;23.33;23.39;23.40;23.50;23.55;23.61;23.75;23.76;23.79
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",640076,1.87,1.65,0.0,100,51201024,"first of sync fail",1.65;1.67;1.68;1.69;1.70;1.71;1.73;1.74;1.74;1.75;1.77;1.79;1.87;1.89;1.94;1.95;1.95;1.95;1.96;1.96;1.96;1.96;1.96;1.96
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",109,10223.97,9747.59,396.9,50900,51201024,"ok (sync fail)",9747.59;10008.14;10033.14;10037.04;10059.63;10077.64;10091.97;10125.23;10147.82;10189.45;10192.66;10199.20;10223.97;10246.22;10255.16;10354.70;10389.45;10427.52;11380.39;11652.18;11697.36;11994.95;12251.26;12274.77
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",45673,23.89,22.98,0.0,500,51201024,"ok (sync fail)",22.98;23.28;23.33;23.35;23.40;23.41;23.41;23.45;23.50;23.51;23.52;23.61;23.89;23.90;24.03;24.04;24.05;24.07;24.10;24.14;24.16;24.25;24.26;24.32
sync-fail,G2f,3,"Guard: own Result<int, enum>",320708,3.56,3.37,0.0,400,51201024,"ok (sync fail)",3.37;3.38;3.39;3.40;3.41;3.46;3.46;3.46;3.48;3.49;3.53;3.54;3.56;3.59;3.60;3.60;3.65;3.66;3.69;3.71;3.71;3.71;3.79;3.80
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",56136,19.50,18.83,0.0,1100,51201024,"ok (sync fail)",18.83;18.85;18.86;18.86;18.86;19.00;19.24;19.35;19.35;19.37;19.47;19.49;19.50;19.51;19.62;19.64;19.68;19.70;19.72;19.72;19.73;19.74;19.74;19.87
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",7602,144.24,98.90,255.8,8600,51201024,"ok (sync fail)",98.90;100.08;101.52;102.07;102.16;102.83;102.94;103.36;103.93;106.05;121.94;126.49;144.24;145.06;147.81;149.30;149.33;150.86;150.98;151.17;152.34;155.33;164.70;164.82
sync-fail,C2f,3,"CFE Result<int, enum>",12561,85.45,62.62,127.8,8400,51201024,"ok (sync fail)",62.62;64.63;65.23;65.50;65.62;66.19;66.42;66.43;67.82;68.76;80.73;81.27;85.45;85.80;86.06;86.22;86.89;86.98;87.02;88.49;88.96;89.72;89.74;90.66
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",54084,20.35,19.59,0.0,2100,51201024,"ok (sync fail)",19.59;19.65;19.65;19.86;19.96;20.10;20.10;20.15;20.22;20.24;20.25;20.28;20.35;20.37;20.54;20.55;20.56;20.57;20.57;20.63;20.68;20.69;20.76;20.83
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",37884,29.09,27.09,0.0,314500,132352,"first of async ok",27.09;27.68;27.92;28.07;28.27;28.28;28.29;28.38;28.40;28.60;28.69;28.95;29.09;29.25;29.31;29.66;29.68;30.08;30.11;30.15;30.19;30.24;30.45;30.53
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",9095,119.50,114.39,0.0,32600,132352,"ok (async ok)",114.39;115.11;115.11;115.37;115.67;116.91;117.12;117.62;117.81;118.15;118.18;119.18;119.50;119.71;120.56;120.58;120.58;120.79;120.85;120.87;120.88;121.35;121.59;121.66
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",990,1094.42,1021.74,0.0,594000,132352,"ok (async ok)",1021.74;1060.30;1061.64;1062.02;1063.72;1070.93;1079.07;1079.89;1086.21;1087.15;1089.14;1092.53;1094.42;1095.44;1095.97;1097.71;1102.21;1107.23;1107.87;1110.48;1118.22;1126.33;1141.82;1146.05
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",7166,152.42,145.64,0.0,1203300,132352,"ok (async ok)",145.64;146.35;147.12;147.26;147.90;149.61;149.97;150.22;150.64;151.09;152.08;152.22;152.42;152.62;152.87;153.16;153.16;153.20;153.22;153.35;153.57;153.66;154.17;154.41
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",7098,153.63,146.88,0.0,901400,132352,"ok (async ok)",146.88;147.76;148.46;148.65;149.20;149.91;150.67;150.74;151.35;152.59;152.80;153.26;153.63;153.67;153.77;154.18;154.39;154.40;154.67;154.71;154.84;154.91;154.96;155.07
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",4393,248.16,191.96,324.3,5300,132352,"ok (async ok)",191.96;194.71;195.73;199.88;200.12;200.37;200.68;200.97;201.07;202.81;206.15;244.53;248.16;251.42;252.28;253.14;253.33;253.84;254.38;255.08;257.77;258.43;259.28;261.70
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",6848,213.84,206.18,0.0,80000,132352,"ok (async ok)",206.18;206.54;207.44;207.80;208.25;209.44;210.25;210.36;210.78;210.79;212.63;213.60;213.84;214.21;214.28;215.49;215.57;215.57;216.07;216.20;216.71;217.11;217.21;217.45
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",393,2645.74,2471.88,731.5,2391300,132352,"ok (async ok)",2471.88;2553.82;2559.61;2560.11;2582.16;2593.96;2602.35;2616.67;2618.26;2628.53;2630.69;2639.09;2645.74;2650.19;2656.84;2661.77;2675.70;2694.50;2718.26;2746.22;2773.79;2793.45;2800.54;2833.56
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",36,29305.90,28063.54,2628.0,1048300,51201024,"first of async fail",28063.54;28301.39;28307.29;28308.33;28311.11;28356.60;28412.50;28444.10;28595.49;28895.14;29021.88;29151.04;29305.90;29805.56;30078.47;30307.99;31126.74;31690.63;32336.46;33098.96;33842.71;33944.79;34712.50;34857.99
async-fail,AGf,3,"Guard: own Result on UniTask",10270,104.25,99.79,0.0,2000,51201024,"ok (async fail)",99.79;100.25;100.76;101.40;101.89;102.28;102.50;102.61;103.22;103.95;103.96;104.11;104.25;104.31;105.64;105.67;105.69;105.80;105.84;106.23;106.28;106.51;106.64;106.72
async-fail,AAf,3,"Guard: own Result on Awaitable",1331,819.59,783.06,0.0,9300,51201024,"ok (async fail)",783.06;787.68;793.21;793.55;797.01;798.38;805.50;812.93;813.04;817.04;819.12;819.32;819.59;819.62;819.62;821.02;821.89;822.67;823.18;823.19;824.08;826.19;826.60;836.41
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",7401,145.26,137.68,0.0,8700,51201024,"ok (async fail)",137.68;140.79;140.84;141.20;142.83;142.83;142.84;143.83;144.40;144.43;144.52;144.64;145.26;145.83;146.02;146.31;146.75;146.81;146.91;146.96;147.01;147.73;147.96;148.11
async-fail,ACf,3,"Companion: CFE Result on UniTask",4166,263.73,209.85,255.8,3600,51201024,"ok (async fail)",209.85;219.67;221.46;222.05;225.71;225.75;226.71;226.96;226.96;227.26;227.36;260.22;263.73;264.09;264.32;265.91;266.90;268.99;269.48;270.74;271.19;272.34;273.48;277.55
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",444,2335.50,2052.79,923.1,18000,51201024,"ok (async fail)",2052.79;2126.97;2136.18;2152.36;2162.30;2164.61;2165.01;2178.21;2219.59;2220.92;2250.99;2304.73;2335.50;2342.68;2348.40;2376.55;2396.88;2418.50;2421.26;2424.58;2424.61;2468.13;2481.33;2639.95
async-suspended,SG,3,"Guard: own Result on UniTask",4345,252.28,240.51,0.0,83300,132352,"ok (async ok)",240.51;241.06;242.81;245.49;245.80;247.31;248.04;248.66;249.59;250.58;251.79;251.83;252.28;252.99;253.20;254.17;254.50;254.63;254.72;255.00;255.21;255.22;255.38;278.14
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",3460,315.53,301.70,0.0,59300,132352,"ok (async ok)",301.70;303.11;303.22;304.35;306.00;306.08;307.26;307.87;308.37;309.60;311.69;311.90;315.53;319.58;327.88;329.28;329.77;331.01;332.98;335.29;336.68;346.95;347.99;365.42
async-suspended,SC,3,"Companion: CFE Result on UniTask",3649,307.33,288.73,0.0,90800,132352,"ok (async ok)",288.73;291.09;291.72;291.85;293.50;295.84;296.75;299.58;303.82;304.13;304.56;307.11;307.33;308.76;308.78;308.83;309.33;309.34;309.36;309.57;309.67;309.87;310.32;320.90
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.69,0.64,0.0,0,512,"first of maybe",0.64;0.64;0.64;0.65;0.66;0.66;0.67;0.67;0.67;0.68;0.68;0.69;0.69;0.69;0.69;0.69;0.69;0.69;0.69;0.70;0.70;0.70;0.70;0.70
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.29,0.27,0.0,300,512,"ok (maybe)",0.27;0.27;0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.30;0.30;0.30;0.30;0.30;0.30;0.30;0.31;0.31;0.31
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",551016,1.93,1.89,0.0,400,512,"ok (maybe)",1.89;1.89;1.89;1.90;1.91;1.91;1.91;1.91;1.91;1.91;1.91;1.93;1.93;1.94;1.94;1.95;1.95;1.96;1.97;1.98;1.99;1.99;2.00;2.00
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",313107,3.44,3.29,0.0,700,512,"ok (maybe)",3.29;3.33;3.34;3.35;3.37;3.38;3.39;3.39;3.43;3.43;3.43;3.44;3.44;3.44;3.44;3.45;3.45;3.46;3.46;3.51;3.56;3.56;3.58;3.66
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",324806,3.40,3.06,0.0,1400,512,"ok (maybe)",3.06;3.13;3.20;3.22;3.22;3.23;3.30;3.32;3.38;3.38;3.38;3.39;3.40;3.42;3.44;3.45;3.46;3.46;3.47;3.48;3.51;3.56;3.57;3.57
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.29,0.27,0.0,200,512,"ok (maybe)",0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.30;0.30;0.30;0.30;0.30;0.30;0.31;0.31
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",341547,3.20,3.06,0.0,800,512,"ok (maybe)",3.06;3.07;3.10;3.10;3.10;3.10;3.11;3.13;3.13;3.15;3.18;3.19;3.20;3.20;3.21;3.21;3.21;3.22;3.22;3.22;3.35;3.44;3.46;3.46
maybe,M8,0,"no library: go != null (Unity operator)",617718,1.73,1.66,0.0,300,512,"ok (maybe)",1.66;1.70;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.74;1.74;1.74;1.74;1.74;1.74;1.75;1.76;1.82;1.92
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.23,0.22,0.0,100,512,"ok (maybe)",0.22;0.22;0.22;0.22;0.22;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.25;0.25
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",280889,3.94,3.79,0.0,900,512,"ok (maybe)",3.79;3.82;3.82;3.84;3.85;3.88;3.89;3.91;3.91;3.92;3.92;3.93;3.94;3.94;3.95;3.95;3.96;3.96;3.96;3.96;3.96;3.96;3.97;4.00
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",40680,27.42,25.80,0.0,2700,512,"ok (maybe)",25.80;25.88;26.35;26.41;26.62;26.89;26.91;26.96;27.00;27.11;27.20;27.40;27.42;27.44;27.47;27.49;27.49;27.49;27.50;27.55;28.07;28.47;28.88;28.98
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",155278,7.06,6.77,0.0,2000,0,"first of error",6.77;6.79;6.84;6.84;6.87;6.88;6.91;6.91;6.95;6.98;6.99;6.99;7.06;7.06;7.06;7.07;7.10;7.10;7.11;7.12;7.12;7.12;7.14;7.19
error,E2,0,"Error.New(...).WithContext(text): one context node",51644,23.14,22.01,48.3,7200,0,"ok (error)",22.01;22.07;22.30;22.30;22.44;22.45;22.50;22.67;22.68;22.76;22.88;23.06;23.14;23.14;23.35;23.40;23.50;23.62;23.68;27.01;27.34;27.53;27.68;28.79
```

<!-- run.sh: pass 3 of 3; waited 0s for 1-min load < 6 (saw 2.51); uptime before: 4:55  up 239 days, 10:57, 2 users, load averages: 2.51 6.10 8.21; uptime after: 4:56  up 239 days, 10:58, 2 users, load averages: 2.85 5.61 7.90; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
