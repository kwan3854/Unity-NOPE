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
PASS Http.GetText: cancelling a request in flight aborts it and throws OperationCanceledException  [returned 0.00 s after the cancel]
```

CORRECTNESS: all checks passed


### control

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| K0 | 0 | empty loop (negative control: 0 B) | 1048576 | 0.7 | 0.7 | 0 | 1100 | first of control |
| K1 | 0 | new object() per operation (positive control) | 78644 | 13.6 | 8.6 | 32 | 4200 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 40304 | 26.3 | 13.5 | 80 | 47700 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 498916 | 2.2 | 2.0 | 0 | 5000 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 561297 | 2.0 | 1.8 | 0 | 200 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 57261 | 18.9 | 18.2 | 0 | 14800 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 195273 | 5.6 | 5.4 | 0 | 206400 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 74470 | 14.4 | 13.9 | 0 | 33300 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 18748 | 58.3 | 55.1 | 0 | 88500 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 40099 | 27.5 | 26.1 | 0 | 189200 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 46264 | 23.7 | 22.9 | 0 | 163200 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 641870 | 1.7 | 1.6 | 0 | 300 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 88 | 10178.4 | 9938.5 | 396 | 58800 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 45653 | 23.9 | 22.4 | 0 | 800 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 277960 | 3.7 | 3.5 | 0 | 600 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 56118 | 19.2 | 18.6 | 0 | 1200 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 7639 | 140.1 | 100.2 | 256 | 7300 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 12495 | 82.6 | 62.1 | 128 | 9600 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 52862 | 20.4 | 19.2 | 0 | 2200 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 37232 | 29.2 | 28.4 | 0 | 41800 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 8956 | 119.5 | 112.7 | 0 | 31700 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 984 | 1088.4 | 1051.2 | 0 | 710600 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7127 | 151.1 | 145.8 | 0 | 70300 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 7096 | 151.8 | 147.1 | 0 | 48000 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 4241 | 244.3 | 190.9 | 324 | 5400 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 6864 | 214.7 | 202.5 | 0 | 93800 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 383 | 2841.5 | 2721.4 | 731 | 188800 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 32 | 33544.1 | 27148.4 | 2628 | 119000 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 10296 | 104.6 | 98.9 | 0 | 1800 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 1315 | 826.4 | 789.3 | 0 | 8700 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7327 | 147.3 | 138.6 | 0 | 15200 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 4771 | 259.1 | 216.0 | 256 | 3700 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 429 | 2413.9 | 2310.8 | 923 | 19400 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 4411 | 251.5 | 239.1 | 0 | 79800 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 3467 | 313.4 | 300.6 | 0 | 68500 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 3681 | 299.4 | 290.6 | 0 | 90700 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.7 | 0.7 | 0 | 200 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 100 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 562614 | 1.9 | 1.8 | 0 | 400 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 294023 | 3.6 | 3.4 | 0 | 400 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 299236 | 3.6 | 3.4 | 0 | 1600 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 200 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 317753 | 3.4 | 3.3 | 0 | 500 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 631410 | 1.8 | 1.7 | 0 | 200 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.2 | 0.2 | 0 | 100 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 276681 | 3.9 | 3.7 | 0 | 1100 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 38658 | 26.6 | 25.8 | 0 | 2700 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 154470 | 7.0 | 6.7 | 0 | 3700 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 52032 | 23.0 | 21.8 | 48 | 9900 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",1048576,0.68,0.67,0.0,1100,130816,"first of control",0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.69
control,K1,0,"new object() per operation (positive control)",78644,13.60,8.62,31.8,4200,130816,"ok (control)",8.62;8.84;8.99;9.00;9.02;9.02;9.08;9.09;9.13;11.18;11.66;11.78;13.60;13.61;13.70;13.80;13.81;13.86;13.87;13.89;14.10;14.13;14.21;14.49
control,K2,0,"new long[4] per operation (positive control)",40304,26.27,13.47,80.0,47700,130816,"ok (control)",13.47;13.81;14.18;14.56;14.64;14.68;14.71;14.74;14.83;18.66;18.99;19.51;26.27;26.28;26.36;26.43;26.59;26.60;26.66;26.95;27.00;27.00;27.06;27.31
sync,P1,3,"no library: bool TryX(out value, out enum)",498916,2.16,2.04,0.0,5000,132352,"first of sync ok",2.04;2.09;2.10;2.10;2.10;2.11;2.12;2.12;2.13;2.13;2.13;2.13;2.16;2.17;2.18;2.18;2.18;2.18;2.18;2.18;2.18;2.19;2.20;2.22
sync,P2,3,"no library: exceptions, nothing thrown",561297,1.95,1.77,0.0,200,132352,"ok (sync ok)",1.77;1.77;1.77;1.78;1.78;1.78;1.78;1.78;1.78;1.79;1.80;1.84;1.95;1.96;1.98;1.98;1.98;1.99;1.99;1.99;2.01;2.08;2.21;2.25
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",57261,18.90,18.21,0.0,14800,132352,"ok (sync ok)",18.21;18.24;18.25;18.36;18.41;18.43;18.46;18.47;18.56;18.70;18.79;18.84;18.90;18.92;18.94;19.02;19.09;19.14;19.19;19.20;19.24;19.24;19.24;19.35
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",195273,5.58,5.36,0.0,206400,132352,"ok (sync ok)",5.36;5.40;5.44;5.44;5.45;5.49;5.50;5.50;5.56;5.57;5.57;5.57;5.58;5.60;5.61;5.62;5.62;5.62;5.63;5.63;5.63;5.64;5.64;5.74
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",74470,14.45,13.87,0.0,33300,132352,"ok (sync ok)",13.87;14.09;14.09;14.12;14.14;14.18;14.23;14.27;14.37;14.38;14.41;14.42;14.45;14.59;14.62;14.62;14.65;14.66;14.68;14.72;14.73;14.74;14.74;14.83
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",18748,58.30,55.13,0.0,88500,132352,"ok (sync ok)",55.13;55.79;56.05;56.22;56.33;56.76;56.86;57.05;57.32;57.38;57.76;58.05;58.30;58.42;58.85;59.11;59.12;59.13;59.15;59.19;59.21;59.23;59.23;59.54
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",40099,27.49,26.08,0.0,189200,132352,"ok (sync ok)",26.08;26.50;26.73;26.73;27.02;27.14;27.26;27.44;27.45;27.47;27.47;27.48;27.49;27.50;27.50;27.50;27.52;27.67;27.86;27.86;27.88;27.89;27.91;27.92
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",46264,23.67,22.92,0.0,163200,132352,"ok (sync ok)",22.92;22.99;23.01;23.02;23.03;23.10;23.21;23.32;23.56;23.57;23.62;23.63;23.67;23.70;23.70;23.75;23.88;23.91;24.16;24.22;24.23;24.25;24.27;24.29
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",641870,1.71,1.61,0.0,300,51201024,"first of sync fail",1.61;1.62;1.65;1.66;1.66;1.67;1.67;1.68;1.68;1.69;1.70;1.70;1.71;1.72;1.73;1.73;1.74;1.75;1.75;1.86;1.89;1.91;1.96;1.96
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",88,10178.41,9938.49,395.6,58800,51201024,"ok (sync fail)",9938.49;9957.67;9991.34;10036.08;10046.31;10054.55;10055.82;10060.37;10065.91;10078.84;10088.92;10134.52;10178.41;10181.53;10277.84;10336.93;10573.15;10795.88;11527.41;11534.23;11564.06;11688.78;11897.87;12167.05
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",45653,23.93,22.42,0.0,800,51201024,"ok (sync fail)",22.42;22.99;23.16;23.19;23.49;23.49;23.50;23.60;23.65;23.66;23.69;23.92;23.93;23.96;23.98;24.04;24.06;24.06;24.10;24.13;24.13;24.14;24.16;24.22
sync-fail,G2f,3,"Guard: own Result<int, enum>",277960,3.71,3.52,0.0,600,51201024,"ok (sync fail)",3.52;3.53;3.53;3.58;3.60;3.65;3.65;3.67;3.68;3.68;3.69;3.70;3.71;3.71;3.71;3.71;3.72;3.72;3.72;3.74;3.75;3.76;3.81;3.87
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",56118,19.22,18.62,0.0,1200,51201024,"ok (sync fail)",18.62;18.65;18.83;18.86;18.86;18.90;18.93;18.94;19.02;19.05;19.13;19.15;19.22;19.31;19.36;19.47;19.48;19.52;19.56;19.62;19.66;19.69;19.78;19.81
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",7639,140.09,100.23,255.8,7300,51201024,"ok (sync fail)",100.23;100.62;100.91;100.95;101.00;101.05;101.06;101.08;101.64;103.79;125.45;128.37;140.09;142.33;142.68;143.36;145.02;145.66;146.25;146.41;147.16;147.28;147.33;147.68
sync-fail,C2f,3,"CFE Result<int, enum>",12495,82.57,62.14,127.8,9600,51201024,"ok (sync fail)",62.14;65.42;65.54;65.63;65.74;65.82;66.87;67.41;67.44;67.97;82.04;82.32;82.57;83.87;84.63;85.05;86.01;86.02;86.56;88.42;88.50;88.85;89.90;90.06
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",52862,20.43,19.21,0.0,2200,51201024,"ok (sync fail)",19.21;19.87;19.92;19.93;19.93;19.95;19.96;20.09;20.22;20.23;20.32;20.35;20.43;20.50;20.52;20.52;20.52;20.56;20.57;20.57;20.57;20.61;20.61;20.68
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",37232,29.15,28.43,0.0,41800,132352,"first of async ok",28.43;28.53;28.67;28.70;28.79;28.90;28.90;28.94;29.01;29.12;29.14;29.15;29.15;29.25;29.27;29.54;29.70;29.74;29.76;29.78;30.42;30.55;30.70;30.80
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",8956,119.45,112.72,0.0,31700,132352,"ok (async ok)",112.72;112.99;115.27;115.53;115.62;115.80;115.98;116.06;116.32;116.41;118.36;118.39;119.45;119.51;119.69;119.70;120.18;120.36;120.38;120.42;120.46;120.53;120.73;121.28
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",984,1088.43,1051.22,0.0,710600,132352,"ok (async ok)",1051.22;1052.44;1058.50;1066.11;1068.84;1071.57;1075.34;1079.62;1079.93;1080.17;1084.95;1085.89;1088.43;1091.63;1094.59;1094.61;1097.29;1100.74;1101.33;1101.83;1104.36;1108.99;1110.59;1122.88
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",7127,151.07,145.83,0.0,70300,132352,"ok (async ok)",145.83;146.15;146.91;146.99;147.36;147.52;148.89;149.15;149.33;150.16;150.19;150.38;151.07;151.33;151.75;152.28;152.40;152.47;152.67;152.71;152.92;153.06;153.61;153.80
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",7096,151.75,147.14,0.0,48000,132352,"ok (async ok)",147.14;147.41;147.90;148.00;148.50;148.65;148.75;149.01;149.18;150.81;150.95;151.62;151.75;151.89;152.18;152.68;153.01;153.23;153.38;153.88;154.71;155.14;155.28;156.11
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",4241,244.28,190.87,324.3,5400,132352,"ok (async ok)",190.87;195.68;199.68;200.01;200.21;200.31;202.23;202.27;203.48;205.91;207.60;242.99;244.28;248.77;249.60;252.29;253.17;253.26;253.57;253.95;255.56;255.69;257.42;261.19
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",6864,214.67,202.49,0.0,93800,132352,"ok (async ok)",202.49;204.66;209.47;211.02;212.47;212.93;212.98;213.53;213.56;213.72;213.93;213.97;214.67;214.69;215.40;215.52;216.12;216.54;216.59;217.17;217.26;217.29;217.51;217.63
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",383,2841.51,2721.38,731.2,188800,132352,"ok (async ok)",2721.38;2726.99;2731.20;2740.73;2741.84;2747.29;2748.76;2800.55;2804.96;2806.17;2819.68;2829.01;2841.51;2844.45;2848.11;2862.99;2867.53;2897.98;2910.57;2928.66;2965.18;3068.51;3157.93;3256.10
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",32,33544.14,27148.44,2628.0,119000,51201024,"first of async fail",27148.44;27417.58;28200.39;28635.16;28676.95;29388.28;29571.09;29601.17;30082.03;30579.30;32397.66;33098.05;33544.14;33589.84;33624.61;33645.31;33656.64;33715.63;33807.03;33879.69;33981.25;34130.86;34396.48;34550.00
async-fail,AGf,3,"Guard: own Result on UniTask",10296,104.61,98.85,0.0,1800,51201024,"ok (async fail)",98.85;99.75;101.38;101.84;101.91;102.64;103.17;103.79;103.83;103.84;104.14;104.38;104.61;104.81;105.17;105.94;106.28;106.28;106.35;106.51;106.54;106.72;106.81;107.68
async-fail,AAf,3,"Guard: own Result on Awaitable",1315,826.42,789.32,0.0,8700,51201024,"ok (async fail)",789.32;793.45;796.24;800.20;805.76;813.39;813.94;815.91;817.48;819.26;819.88;820.04;826.42;827.94;829.79;832.60;832.64;834.22;836.02;836.08;840.05;840.57;841.51;886.69
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",7327,147.30,138.60,0.0,15200,51201024,"ok (async fail)",138.60;140.57;141.98;142.23;143.12;145.01;145.30;145.44;146.08;146.86;146.88;147.15;147.30;147.76;147.77;147.84;147.87;147.95;147.97;148.10;148.12;148.51;149.50;149.88
async-fail,ACf,3,"Companion: CFE Result on UniTask",4771,259.13,216.00,255.8,3700,51201024,"ok (async fail)",216.00;217.13;221.71;222.27;223.80;224.39;224.48;224.59;224.69;224.97;225.44;258.42;259.13;259.91;260.11;262.58;262.95;264.33;266.31;266.96;267.64;270.12;274.51;274.82
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",429,2413.90,2310.84,922.6,19400,51201024,"ok (async fail)",2310.84;2322.12;2340.88;2354.60;2368.41;2372.03;2375.44;2378.09;2378.50;2386.33;2389.16;2391.38;2413.90;2426.46;2437.09;2444.81;2446.59;2447.29;2449.21;2455.45;2459.88;2484.50;2517.66;2889.86
async-suspended,SG,3,"Guard: own Result on UniTask",4411,251.50,239.14,0.0,79800,132352,"ok (async ok)",239.14;242.94;244.42;246.01;246.74;247.28;247.34;249.91;250.24;250.58;250.93;251.45;251.50;252.85;252.88;253.31;253.36;253.43;253.62;253.69;254.01;254.09;254.81;279.19
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",3467,313.43,300.65,0.0,68500,132352,"ok (async ok)",300.65;303.04;304.17;305.59;307.80;308.12;309.00;309.47;310.33;311.67;312.32;313.26;313.43;315.67;315.78;315.95;316.05;316.24;316.48;316.55;316.56;316.60;316.98;326.35
async-suspended,SC,3,"Companion: CFE Result on UniTask",3681,299.40,290.60,0.0,90700,132352,"ok (async ok)",290.60;292.25;294.80;295.37;295.84;296.74;296.74;297.50;297.75;297.81;298.06;298.67;299.40;300.57;301.54;301.70;301.74;301.80;301.85;302.01;302.43;302.62;304.09;309.03
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.72,0.67,0.0,200,512,"first of maybe",0.67;0.68;0.68;0.68;0.69;0.70;0.71;0.71;0.71;0.71;0.72;0.72;0.72;0.72;0.73;0.73;0.73;0.73;0.73;0.73;0.74;0.74;0.74;0.74
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.29,0.27,0.0,100,512,"ok (maybe)",0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.30;0.31
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",562614,1.88,1.84,0.0,400,512,"ok (maybe)",1.84;1.85;1.85;1.85;1.85;1.86;1.87;1.87;1.87;1.88;1.88;1.88;1.88;1.88;1.89;1.89;1.89;1.89;1.89;1.89;1.90;1.90;1.92;1.92
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",294023,3.57,3.40,0.0,400,512,"ok (maybe)",3.40;3.44;3.46;3.46;3.46;3.47;3.48;3.49;3.53;3.56;3.56;3.56;3.57;3.57;3.63;3.66;3.67;3.67;3.67;3.67;3.68;3.69;3.69;3.70
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",299236,3.58,3.38,0.0,1600,512,"ok (maybe)",3.38;3.41;3.42;3.44;3.46;3.47;3.47;3.47;3.47;3.48;3.48;3.50;3.58;3.62;3.64;3.65;3.66;3.68;3.70;3.70;3.71;3.71;3.72;3.76
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.28,0.27,0.0,200,512,"ok (maybe)",0.27;0.27;0.27;0.27;0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",317753,3.44,3.26,0.0,500,512,"ok (maybe)",3.26;3.33;3.33;3.33;3.35;3.35;3.36;3.38;3.39;3.40;3.42;3.43;3.44;3.44;3.45;3.45;3.45;3.45;3.46;3.46;3.46;3.47;3.47;3.48
maybe,M8,0,"no library: go != null (Unity operator)",631410,1.79,1.68,0.0,200,512,"ok (maybe)",1.68;1.68;1.70;1.72;1.72;1.72;1.73;1.74;1.74;1.74;1.75;1.75;1.79;1.82;1.85;1.92;1.96;1.98;1.98;1.98;1.98;1.98;1.98;1.98
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.24,0.23,0.0,100,512,"ok (maybe)",0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",276681,3.92,3.73,0.0,1100,512,"ok (maybe)",3.73;3.78;3.79;3.81;3.81;3.83;3.83;3.86;3.89;3.91;3.92;3.92;3.92;3.93;3.93;3.95;3.96;3.96;3.96;3.96;3.96;3.97;3.98;4.00
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",38658,26.65,25.76,0.0,2700,512,"ok (maybe)",25.76;25.81;26.01;26.13;26.21;26.36;26.38;26.42;26.43;26.48;26.49;26.64;26.65;26.90;27.28;27.48;27.68;28.07;28.13;28.51;28.73;29.16;29.19;29.40
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",154470,7.01,6.74,0.0,3700,0,"first of error",6.74;6.78;6.80;6.81;6.82;6.84;6.88;6.92;6.95;6.97;6.98;6.99;7.01;7.06;7.08;7.08;7.09;7.09;7.10;7.10;7.11;7.11;7.12;7.13
error,E2,0,"Error.New(...).WithContext(text): one context node",52032,22.98,21.83,48.3,9900,0,"ok (error)",21.83;21.97;22.04;22.05;22.12;22.41;22.47;22.72;22.80;22.85;22.86;22.86;22.98;23.03;23.05;23.12;23.28;23.31;23.34;25.35;25.71;26.03;26.56;27.36
```

<!-- run.sh: pass 1 of 3; waited 10s for 1-min load < 6 (saw 5.97); uptime before: 4:50  up 239 days, 10:52, 2 users, load averages: 5.97 12.26 10.61; uptime after: 4:51  up 239 days, 10:53, 2 users, load averages: 4.04 10.79 10.16; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
