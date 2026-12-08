## Unity 7000.0.0a23 player, IL2CPP

- Runtime: .NET 10.0.10-dev; scripting backend IL2CPP; Debug.isDebugBuild = False
- Build: variant bench; Unity 7000.0.0a23; backend IL2CPP; IL2CPP code generation OptimizeSpeed, C++ compiler configuration Release, stack trace information MethodOnly; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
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
INFO Error.File (the string the compiler embedded)  [~/orca/workspaces/Unity-NOPE/nope-synthesis-121/docs/design/2.0/prototypes/unity/work/7000.0.0a23-il2cpp-bench-minimal/Assets/Bench/Correctness.cs]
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
PASS Http.GetText: cancelling a request in flight aborts it and throws OperationCanceledException  [returned 0.09 s after the cancel]
```

CORRECTNESS: all checks passed


### control

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| K0 | 0 | empty loop (negative control: 0 B) | 1048576 | 0.7 | 0.7 | 0 | 83 | first of control |
| K1 | 0 | new object() per operation (positive control) | 113104 | 9.9 | 7.2 | 32 | 7250 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 54389 | 19.5 | 13.2 | 80 | 33584 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 495352 | 2.2 | 2.1 | 0 | 500 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 561094 | 1.8 | 1.8 | 0 | 375 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 68405 | 15.8 | 15.2 | 0 | 4333 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 345357 | 3.0 | 2.9 | 0 | 250 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 104867 | 10.4 | 9.9 | 0 | 21708 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 20921 | 52.9 | 50.9 | 0 | 107167 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 72444 | 15.1 | 14.6 | 0 | 107208 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 57273 | 18.4 | 17.7 | 0 | 1194041 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 620243 | 1.7 | 1.6 | 0 | 583 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 262 | 3973.7 | 3777.7 | 336 | 40542 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 45856 | 20.9 | 19.7 | 0 | 625 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 408479 | 2.7 | 2.5 | 0 | 375 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 63058 | 17.4 | 16.6 | 0 | 916 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 28146 | 39.1 | 37.5 | 0 | 8625 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 27108 | 39.5 | 35.0 | 64 | 8833 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 62824 | 16.8 | 16.3 | 0 | 1833 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 42783 | 22.9 | 22.0 | 0 | 17042 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 8927 | 108.6 | 102.1 | 0 | 19750 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 2229 | 488.2 | 467.0 | 0 | 688541 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7399 | 146.8 | 139.9 | 0 | 71167 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 7372 | 142.5 | 136.6 | 0 | 61417 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 5368 | 205.5 | 175.5 | 324 | 10333 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 6342 | 154.7 | 140.4 | 0 | 73375 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 3653 | 312.0 | 235.0 | 732 | 390417 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 94 | 11620.1 | 11166.2 | 2378 | 135666 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 11464 | 91.8 | 87.6 | 0 | 1958 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 2795 | 370.9 | 356.4 | 0 | 8833 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7818 | 138.4 | 132.0 | 0 | 2000 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 9666 | 112.8 | 107.6 | 0 | 3084 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 3629 | 298.1 | 225.7 | 732 | 10750 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 5527 | 198.0 | 187.3 | 0 | 133667 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 3881 | 280.9 | 273.5 | 0 | 76458 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 4454 | 237.5 | 225.3 | 0 | 175166 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.3 | 0.3 | 0 | 41 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 208 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 615405 | 1.8 | 1.7 | 0 | 417 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 207472 | 5.2 | 4.8 | 0 | 500 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 209667 | 5.2 | 5.0 | 0 | 750 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 125 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 213986 | 4.9 | 4.7 | 0 | 417 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 280659 | 4.0 | 3.9 | 0 | 291 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.2 | 0.2 | 0 | 125 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 195100 | 5.7 | 5.4 | 0 | 1084 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 91526 | 12.0 | 11.7 | 0 | 1666 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 153334 | 7.0 | 6.8 | 0 | 4250 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 53155 | 21.8 | 20.9 | 48 | 2958 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",1048576,0.68,0.66,0.0,83,130816,"first of control",0.66;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.69;0.69;0.69;0.72;0.76
control,K1,0,"new object() per operation (positive control)",113104,9.89,7.22,31.8,7250,130816,"ok (control)",7.22;7.32;7.36;7.43;7.46;7.49;7.52;7.59;7.63;9.43;9.69;9.81;9.89;9.92;10.00;10.02;10.06;10.06;10.09;10.17;10.17;10.32;10.40;10.47
control,K2,0,"new long[4] per operation (positive control)",54389,19.48,13.19,79.5,33584,130816,"ok (control)",13.19;13.27;13.53;13.59;13.62;13.64;13.83;13.92;13.97;17.93;18.03;18.78;19.48;19.64;19.66;19.76;19.77;19.97;20.11;20.27;20.34;20.49;20.49;20.67
sync,P1,3,"no library: bool TryX(out value, out enum)",495352,2.19,2.11,0.0,500,132352,"first of sync ok",2.11;2.14;2.14;2.15;2.15;2.15;2.16;2.16;2.16;2.16;2.17;2.18;2.19;2.19;2.19;2.19;2.20;2.20;2.20;2.20;2.20;2.20;2.21;2.21
sync,P2,3,"no library: exceptions, nothing thrown",561094,1.79,1.77,0.0,375,132352,"ok (sync ok)",1.77;1.77;1.77;1.77;1.78;1.78;1.78;1.78;1.78;1.79;1.79;1.79;1.79;1.79;1.80;1.80;1.80;1.81;1.81;1.81;1.81;1.81;1.85;1.89
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",68405,15.84,15.22,0.0,4333,132352,"ok (sync ok)",15.22;15.34;15.46;15.54;15.55;15.60;15.60;15.65;15.73;15.74;15.79;15.83;15.84;15.96;15.98;16.00;16.01;16.03;16.04;16.04;16.05;16.05;16.14;16.28
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",345357,3.01,2.88,0.0,250,132352,"ok (sync ok)",2.88;2.90;2.91;2.92;2.92;2.92;2.93;2.93;2.93;2.93;2.94;2.96;3.01;3.06;3.06;3.06;3.09;3.10;3.13;3.13;3.13;3.13;3.41;3.44
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",104867,10.44,9.91,0.0,21708,132352,"ok (sync ok)",9.91;9.92;10.09;10.20;10.23;10.25;10.26;10.32;10.34;10.37;10.39;10.40;10.44;10.49;10.49;10.49;10.50;10.50;10.51;10.51;10.51;10.52;10.53;10.59
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",20921,52.88,50.86,0.0,107167,132352,"ok (sync ok)",50.86;51.10;51.15;51.24;51.26;51.53;52.20;52.31;52.40;52.71;52.81;52.83;52.88;52.89;52.90;52.96;53.07;53.10;53.12;53.21;53.29;53.52;53.86;56.37
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",72444,15.13,14.57,0.0,107208,132352,"ok (sync ok)",14.57;14.61;14.71;14.84;14.85;14.87;14.93;14.94;15.01;15.03;15.07;15.09;15.13;15.14;15.15;15.23;15.30;15.31;15.55;15.56;15.59;15.59;15.60;15.62
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",57273,18.41,17.68,0.0,1194041,132352,"ok (sync ok)",17.68;17.80;17.82;17.83;17.92;17.99;18.00;18.12;18.13;18.19;18.22;18.34;18.41;18.43;18.51;18.64;18.68;18.73;18.74;18.74;18.76;18.77;18.77;18.79
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",620243,1.74,1.63,0.0,583,51201024,"first of sync fail",1.63;1.70;1.70;1.71;1.72;1.72;1.72;1.73;1.73;1.73;1.74;1.74;1.74;1.76;1.81;1.85;1.87;1.89;1.91;1.94;1.97;1.98;1.98;1.98
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",262,3973.70,3777.73,336.1,40542,51201024,"ok (sync fail)",3777.73;3777.91;3780.18;3884.70;3901.60;3933.62;3934.42;3934.74;3937.58;3946.03;3950.50;3967.16;3973.70;3977.38;4003.64;4066.99;4082.68;4115.54;4139.79;4368.54;4383.23;4437.78;4493.70;4853.39
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",45856,20.86,19.73,0.0,625,51201024,"ok (sync fail)",19.73;20.09;20.10;20.24;20.34;20.44;20.50;20.58;20.63;20.78;20.78;20.81;20.86;20.88;20.88;20.88;20.91;20.92;20.94;20.94;20.96;20.98;21.09;21.24
sync-fail,G2f,3,"Guard: own Result<int, enum>",408479,2.66,2.46,0.0,375,51201024,"ok (sync fail)",2.46;2.47;2.48;2.49;2.54;2.59;2.61;2.63;2.65;2.66;2.66;2.66;2.66;2.67;2.67;2.67;2.67;2.67;2.67;2.67;2.68;2.69;2.69;2.71
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",63058,17.42,16.57,0.0,916,51201024,"ok (sync fail)",16.57;16.59;16.61;16.72;16.75;16.84;17.09;17.14;17.20;17.26;17.31;17.31;17.42;17.43;17.43;17.44;17.44;17.47;17.49;17.54;17.57;17.61;17.63;17.83
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",28146,39.12,37.53,0.0,8625,51201024,"ok (sync fail)",37.53;37.58;37.94;38.19;38.20;38.33;38.42;38.43;38.47;38.78;38.82;39.11;39.12;39.14;39.18;39.46;39.50;39.56;39.56;39.57;39.60;39.63;39.63;39.66
sync-fail,C2f,3,"CFE Result<int, enum>",27108,39.53,35.03,63.8,8833,51201024,"ok (sync fail)",35.03;35.21;35.55;36.12;36.37;36.49;36.59;36.77;37.26;37.39;37.50;39.45;39.53;39.54;39.61;39.73;39.74;39.94;40.17;40.23;40.48;40.73;41.43;45.67
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",62824,16.83,16.34,0.0,1833,51201024,"ok (sync fail)",16.34;16.42;16.49;16.54;16.66;16.72;16.74;16.80;16.81;16.82;16.82;16.82;16.83;16.83;16.84;16.84;16.85;16.89;16.89;16.90;16.90;16.98;17.06;17.07
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",42783,22.90,21.95,0.0,17042,132352,"first of async ok",21.95;21.98;22.08;22.15;22.19;22.21;22.28;22.40;22.77;22.78;22.80;22.84;22.90;22.92;22.96;22.98;23.01;23.05;23.06;23.11;23.33;23.43;24.37;24.70
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",8927,108.63,102.13,0.0,19750,132352,"ok (async ok)",102.13;103.15;103.97;104.21;104.25;105.59;105.86;105.94;106.26;107.01;107.42;107.85;108.63;108.63;108.80;109.26;109.30;109.48;109.57;109.58;109.62;109.63;110.86;111.90
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",2229,488.17,467.04,0.0,688541,132352,"ok (async ok)",467.04;475.95;476.31;477.93;479.41;482.44;485.99;487.09;487.48;487.70;487.99;488.00;488.17;488.74;489.54;490.99;492.09;492.94;493.29;494.42;495.87;497.82;506.47;516.85
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",7399,146.80,139.93,0.0,71167,132352,"ok (async ok)",139.93;140.22;141.91;142.00;144.96;145.31;145.46;145.51;145.53;145.60;146.06;146.44;146.80;147.48;147.59;147.62;147.69;148.04;148.23;148.23;148.38;148.41;148.45;148.50
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",7372,142.52,136.64,0.0,61417,132352,"ok (async ok)",136.64;136.70;136.92;137.85;138.51;139.30;140.09;140.55;141.20;141.64;142.38;142.46;142.52;144.39;144.88;145.81;146.59;146.94;148.08;148.41;149.23;149.92;151.48;153.72
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",5368,205.49,175.50,324.2,10333,132352,"ok (async ok)",175.50;181.53;182.95;183.53;184.24;184.32;184.36;184.38;184.41;187.24;201.94;205.38;205.49;206.12;209.10;209.65;209.79;212.87;213.00;213.46;215.38;217.99;232.71;238.89
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",6342,154.67,140.42,0.0,73375,132352,"ok (async ok)",140.42;141.56;142.92;143.10;145.16;145.64;145.66;145.78;145.95;146.04;146.10;146.16;154.67;157.50;165.38;165.98;166.30;167.01;169.92;171.30;172.30;174.41;175.16;179.38
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",3653,311.97,234.98,731.5,390417,132352,"ok (async ok)",234.98;241.52;242.32;242.81;243.38;244.22;248.52;250.14;252.32;257.12;307.29;309.27;311.97;313.43;314.58;315.84;317.01;320.38;321.05;321.30;323.01;324.83;326.14;328.77
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",94,11620.07,11166.22,2377.5,135666,51201024,"first of async fail",11166.22;11309.18;11311.11;11355.16;11388.02;11401.71;11439.38;11447.42;11458.44;11553.91;11602.06;11616.24;11620.07;11710.49;11792.61;11810.45;11816.82;11837.32;11837.54;11841.09;11884.20;12121.84;12385.86;14402.54
async-fail,AGf,3,"Guard: own Result on UniTask",11464,91.81,87.57,0.0,1958,51201024,"ok (async fail)",87.57;88.36;88.49;89.06;89.26;90.34;90.90;91.00;91.38;91.53;91.64;91.78;91.81;91.98;92.41;92.42;92.71;92.73;92.88;92.90;93.05;93.27;93.57;93.70
async-fail,AAf,3,"Guard: own Result on Awaitable",2795,370.87,356.42,0.0,8833,51201024,"ok (async fail)",356.42;359.44;363.50;367.79;370.46;370.48;370.64;370.66;370.73;370.78;370.79;370.87;370.87;370.95;371.04;371.06;371.08;371.64;371.65;371.68;375.03;375.09;375.59;376.30
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",7818,138.41,132.04,0.0,2000,51201024,"ok (async fail)",132.04;132.24;133.76;134.13;134.25;134.38;134.61;135.58;135.92;136.48;137.65;137.85;138.41;138.47;138.52;138.88;138.96;139.18;139.38;139.43;139.44;139.57;139.64;140.28
async-fail,ACf,3,"Companion: CFE Result on UniTask",9666,112.83,107.58,0.0,3084,51201024,"ok (async fail)",107.58;108.67;109.47;109.90;110.52;110.79;111.15;111.32;112.23;112.25;112.66;112.74;112.83;112.86;112.90;113.04;113.11;113.15;113.30;113.35;113.56;113.80;113.94;113.98
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",3629,298.07,225.67,731.5,10750,51201024,"ok (async fail)",225.67;227.11;228.46;231.54;231.66;232.39;232.70;232.89;233.51;235.55;293.05;296.63;298.07;298.30;298.78;299.44;300.34;300.35;301.02;304.42;304.51;305.39;306.79;310.84
async-suspended,SG,3,"Guard: own Result on UniTask",5527,198.00,187.30,0.0,133667,132352,"ok (async ok)",187.30;190.77;191.34;191.65;191.79;192.07;193.62;194.50;194.76;196.02;196.83;196.91;198.00;198.64;198.96;199.19;199.30;199.34;199.88;199.93;200.02;200.30;200.71;220.07
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",3881,280.90,273.51,0.0,76458,132352,"ok (async ok)",273.51;276.32;276.41;276.49;276.73;277.35;277.84;278.77;278.90;279.97;280.49;280.64;280.90;281.44;282.37;282.81;283.69;283.73;284.05;284.63;284.86;284.94;286.31;291.84
async-suspended,SC,3,"Companion: CFE Result on UniTask",4454,237.49,225.31,0.0,175166,132352,"ok (async ok)",225.31;225.46;227.05;231.73;232.53;234.27;234.97;235.85;236.63;237.11;237.21;237.36;237.49;238.39;239.16;239.26;240.32;240.79;240.93;241.40;241.84;242.50;242.57;244.60
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.28,0.27,0.0,41,512,"first of maybe",0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.29,0.28,0.0,208,512,"ok (maybe)",0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.30;0.32;0.32;0.34;0.34;0.34;0.34
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",615405,1.79,1.70,0.0,417,512,"ok (maybe)",1.70;1.74;1.74;1.74;1.75;1.76;1.76;1.76;1.77;1.77;1.77;1.77;1.79;1.80;1.80;1.80;1.80;1.80;1.80;1.80;1.80;1.81;1.81;1.82
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",207472,5.18,4.84,0.0,500,512,"ok (maybe)",4.84;4.95;5.02;5.05;5.06;5.10;5.10;5.11;5.15;5.16;5.17;5.18;5.18;5.19;5.19;5.19;5.19;5.19;5.19;5.20;5.20;5.20;5.20;5.23
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",209667,5.20,4.99,0.0,750,512,"ok (maybe)",4.99;5.01;5.05;5.08;5.09;5.09;5.12;5.16;5.17;5.19;5.19;5.19;5.20;5.20;5.20;5.20;5.20;5.21;5.21;5.21;5.21;5.22;5.22;5.23
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.29,0.27,0.0,125,512,"ok (maybe)",0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.30
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",213986,4.95,4.74,0.0,417,512,"ok (maybe)",4.74;4.77;4.82;4.82;4.85;4.87;4.88;4.89;4.92;4.92;4.93;4.95;4.95;4.95;4.95;4.95;4.95;4.95;4.95;4.95;4.96;4.97;5.00;5.00
maybe,M8,0,"no library: go != null (Unity operator)",280659,3.96,3.88,0.0,291,512,"ok (maybe)",3.88;3.89;3.90;3.92;3.94;3.94;3.95;3.96;3.96;3.96;3.96;3.96;3.96;3.96;3.96;3.97;4.01;4.03;4.06;4.06;4.12;4.14;4.16;4.21
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.23,0.22,0.0,125,512,"ok (maybe)",0.22;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.25;0.25
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",195100,5.68,5.43,0.0,1084,512,"ok (maybe)",5.43;5.50;5.50;5.52;5.53;5.55;5.56;5.62;5.62;5.63;5.63;5.65;5.68;5.68;5.68;5.69;5.69;5.69;5.69;5.69;5.69;5.71;5.72;5.76
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",91526,12.00,11.65,0.0,1666,512,"ok (maybe)",11.65;11.67;11.72;11.74;11.74;11.76;11.84;11.85;11.89;11.89;11.91;11.97;12.00;12.05;12.08;12.09;12.11;12.12;12.14;12.14;12.14;12.14;12.16;12.18
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",153334,7.02,6.76,0.0,4250,0,"first of error",6.76;6.83;6.84;6.84;6.85;6.87;6.89;6.89;6.92;6.96;6.99;7.01;7.02;7.05;7.06;7.08;7.10;7.14;7.14;7.14;7.15;7.15;7.16;7.25
error,E2,0,"Error.New(...).WithContext(text): one context node",53155,21.78,20.93,48.2,2958,0,"ok (error)",20.93;21.01;21.08;21.19;21.22;21.34;21.40;21.54;21.65;21.66;21.72;21.75;21.78;21.95;21.96;21.98;21.98;22.00;22.06;22.08;22.49;25.79;26.53;27.05
```

<!-- run.sh: pass 3 of 3; waited 0s for 1-min load < 6 (saw 2.44); uptime before: 4:57  up 239 days, 10:59, 2 users, load averages: 2.44 5.09 7.58; uptime after: 4:58  up 239 days, 10:59, 2 users, load averages: 2.90 4.77 7.32; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
