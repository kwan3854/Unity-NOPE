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
PASS Http.GetText: cancelling a request in flight aborts it and throws OperationCanceledException  [returned 0.01 s after the cancel]
```

CORRECTNESS: all checks passed


### control

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| K0 | 0 | empty loop (negative control: 0 B) | 1048576 | 0.7 | 0.7 | 0 | 166 | first of control |
| K1 | 0 | new object() per operation (positive control) | 113271 | 10.0 | 7.2 | 32 | 4750 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 55344 | 19.7 | 12.6 | 80 | 25417 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 499017 | 2.2 | 2.1 | 0 | 458 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 561278 | 1.8 | 1.8 | 0 | 250 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 68376 | 15.9 | 15.3 | 0 | 4833 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 299538 | 3.1 | 2.9 | 0 | 250 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 104728 | 10.5 | 9.9 | 0 | 18958 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 19447 | 53.4 | 50.3 | 0 | 707584 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 71259 | 15.6 | 14.9 | 0 | 107167 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 57646 | 18.5 | 17.8 | 0 | 1804583 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 620687 | 1.9 | 1.7 | 0 | 208 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 281 | 3936.4 | 3715.8 | 337 | 37375 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 51828 | 20.9 | 19.7 | 0 | 708 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 436608 | 2.7 | 2.2 | 0 | 417 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 61348 | 17.4 | 16.5 | 0 | 792 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 27136 | 39.8 | 38.4 | 0 | 7417 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 26963 | 40.8 | 33.5 | 64 | 8042 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 62756 | 17.0 | 16.4 | 0 | 2167 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 47385 | 22.8 | 21.9 | 0 | 825625 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 7801 | 108.8 | 102.5 | 0 | 19291 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 2091 | 493.3 | 477.5 | 0 | 661000 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7319 | 147.5 | 140.3 | 0 | 1307875 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 7481 | 145.1 | 139.8 | 0 | 865625 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 5238 | 207.1 | 185.8 | 324 | 9833 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 7503 | 148.4 | 141.8 | 0 | 38209 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 3733 | 317.4 | 251.6 | 731 | 2856542 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 95 | 11735.2 | 11300.3 | 2379 | 321125 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 11239 | 94.5 | 85.9 | 0 | 1583 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 2974 | 380.8 | 363.2 | 0 | 10541 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7836 | 141.1 | 131.4 | 0 | 2167 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 9644 | 114.6 | 108.1 | 0 | 3125 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 3682 | 305.4 | 241.4 | 731 | 8750 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 5216 | 201.3 | 187.2 | 0 | 97833 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 3888 | 291.1 | 270.7 | 0 | 73458 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 4591 | 245.5 | 228.0 | 0 | 139792 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.3 | 0.3 | 0 | 83 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 83 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 618570 | 1.8 | 1.7 | 0 | 542 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 189672 | 5.2 | 5.1 | 0 | 500 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 213968 | 5.2 | 5.0 | 0 | 625 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 125 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 224399 | 4.9 | 4.7 | 0 | 792 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 275703 | 3.9 | 3.7 | 0 | 292 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.2 | 0.2 | 0 | 125 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 195289 | 5.7 | 5.5 | 0 | 1125 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 91320 | 12.1 | 11.7 | 0 | 1542 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 153835 | 7.1 | 6.8 | 0 | 1667 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 52651 | 21.8 | 21.1 | 48 | 3125 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",1048576,0.68,0.66,0.0,166,130816,"first of control",0.66;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.69;0.69;0.70
control,K1,0,"new object() per operation (positive control)",113271,10.05,7.19,31.8,4750,130816,"ok (control)",7.19;7.51;7.57;7.67;7.71;7.73;7.75;7.76;7.77;7.80;9.85;9.91;10.05;10.06;10.07;10.11;10.12;10.21;10.22;10.31;10.33;10.42;10.53;10.56
control,K2,0,"new long[4] per operation (positive control)",55344,19.73,12.58,79.8,25417,130816,"ok (control)",12.58;12.79;13.79;13.82;13.85;13.89;13.95;14.34;18.14;18.44;18.65;18.89;19.73;19.85;19.90;20.03;20.13;20.15;20.36;20.38;20.39;20.56;20.76;20.83
sync,P1,3,"no library: bool TryX(out value, out enum)",499017,2.18,2.08,0.0,458,132352,"first of sync ok",2.08;2.08;2.10;2.11;2.14;2.15;2.16;2.17;2.17;2.18;2.18;2.18;2.18;2.19;2.19;2.19;2.20;2.20;2.21;2.21;2.21;2.23;2.23;2.27
sync,P2,3,"no library: exceptions, nothing thrown",561278,1.80,1.77,0.0,250,132352,"ok (sync ok)",1.77;1.77;1.77;1.78;1.78;1.78;1.78;1.78;1.78;1.79;1.79;1.79;1.80;1.80;1.80;1.80;1.80;1.80;1.81;1.81;1.81;1.82;1.84;2.39
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",68376,15.90,15.26,0.0,4833,132352,"ok (sync ok)",15.26;15.30;15.58;15.62;15.63;15.73;15.74;15.77;15.78;15.81;15.81;15.82;15.90;15.95;15.98;16.00;16.00;16.01;16.01;16.01;16.03;16.06;16.06;16.06
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",299538,3.13,2.88,0.0,250,132352,"ok (sync ok)",2.88;2.88;2.88;2.88;2.88;2.89;2.89;2.89;2.89;2.89;2.91;2.96;3.13;3.13;3.14;3.14;3.15;3.15;3.15;3.15;3.17;3.20;3.23;3.31
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",104728,10.50,9.91,0.0,18958,132352,"ok (sync ok)",9.91;10.21;10.25;10.26;10.29;10.33;10.36;10.36;10.37;10.44;10.45;10.49;10.50;10.51;10.53;10.54;10.55;10.55;10.65;10.68;10.68;10.72;10.92;11.02
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",19447,53.42,50.29,0.0,707584,132352,"ok (sync ok)",50.29;50.91;51.78;52.15;52.31;52.37;52.76;52.90;53.13;53.34;53.35;53.41;53.42;53.56;53.63;53.69;53.72;53.73;53.74;53.76;53.88;54.24;54.42;55.12
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",71259,15.55,14.88,0.0,107167,132352,"ok (sync ok)",14.88;14.92;14.99;15.05;15.13;15.27;15.29;15.31;15.43;15.48;15.49;15.53;15.55;15.58;15.58;15.59;15.59;15.61;15.62;15.63;15.67;15.68;15.74;15.76
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",57646,18.46,17.77,0.0,1804583,132352,"ok (sync ok)",17.77;18.02;18.05;18.06;18.09;18.12;18.12;18.21;18.26;18.33;18.43;18.46;18.46;18.48;18.53;18.59;18.62;18.62;18.72;18.75;18.77;18.80;18.82;19.35
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",620687,1.93,1.68,0.0,208,51201024,"first of sync fail",1.68;1.69;1.72;1.73;1.75;1.75;1.77;1.83;1.87;1.89;1.91;1.92;1.93;1.93;1.94;1.96;1.96;1.97;1.98;1.98;1.98;1.98;1.98;1.99
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",281,3936.43,3715.77,337.1,37375,51201024,"ok (sync fail)",3715.77;3761.75;3786.40;3787.40;3808.63;3819.01;3839.25;3853.69;3874.22;3882.69;3883.28;3932.35;3936.43;3953.40;3954.74;3956.39;3960.21;3966.43;3966.88;3973.22;3982.52;3988.84;4011.81;4057.29
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",51828,20.89,19.71,0.0,708,51201024,"ok (sync fail)",19.71;19.76;19.96;20.09;20.15;20.18;20.35;20.36;20.60;20.63;20.65;20.84;20.89;20.90;20.93;20.95;20.96;20.97;21.00;21.01;21.01;21.02;21.21;21.21
sync-fail,G2f,3,"Guard: own Result<int, enum>",436608,2.66,2.24,0.0,417,51201024,"ok (sync fail)",2.24;2.24;2.24;2.24;2.24;2.25;2.26;2.26;2.29;2.42;2.48;2.50;2.66;2.66;2.67;2.67;2.67;2.67;2.68;2.69;2.70;2.71;2.75;2.77
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",61348,17.44,16.48,0.0,792,51201024,"ok (sync fail)",16.48;16.86;16.90;17.01;17.06;17.09;17.13;17.19;17.25;17.29;17.34;17.41;17.44;17.45;17.47;17.47;17.47;17.48;17.48;17.48;17.50;17.52;17.53;17.94
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",27136,39.78,38.45,0.0,7417,51201024,"ok (sync fail)",38.45;38.66;38.71;38.80;38.84;38.95;39.00;39.25;39.30;39.48;39.66;39.72;39.78;39.80;39.80;39.82;39.84;39.88;39.89;39.90;40.01;40.04;40.39;42.82
sync-fail,C2f,3,"CFE Result<int, enum>",26963,40.84,33.54,63.8,8042,51201024,"ok (sync fail)",33.54;33.94;34.16;34.27;34.66;35.65;35.87;36.06;36.11;36.40;36.49;40.43;40.84;40.91;40.97;40.97;41.03;41.39;41.85;41.95;42.08;43.27;43.52;45.77
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",62756,17.01,16.40,0.0,2167,51201024,"ok (sync fail)",16.40;16.48;16.68;16.73;16.80;16.85;16.89;16.92;16.92;16.93;16.95;16.96;17.01;17.01;17.03;17.09;17.13;17.13;17.22;17.29;17.35;17.38;17.41;17.41
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",47385,22.82,21.91,0.0,825625,132352,"first of async ok",21.91;21.99;22.06;22.30;22.33;22.40;22.45;22.49;22.58;22.59;22.61;22.73;22.82;22.88;22.90;22.96;22.99;22.99;23.00;23.03;23.03;23.26;23.39;25.09
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",7801,108.80,102.49,0.0,19291,132352,"ok (async ok)",102.49;103.57;104.19;104.64;105.50;105.74;106.49;106.78;107.88;108.25;108.61;108.73;108.80;108.94;108.98;109.14;109.27;109.66;109.71;109.95;110.06;110.21;112.23;129.19
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",2091,493.34,477.49,0.0,661000,132352,"ok (async ok)",477.49;488.28;491.09;491.46;491.87;491.90;491.95;491.98;492.38;492.55;492.62;492.73;493.34;495.26;495.43;496.95;499.47;502.73;506.22;510.42;510.73;511.89;516.34;517.99
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",7319,147.50,140.29,0.0,1307875,132352,"ok (async ok)",140.29;142.67;142.82;143.46;143.56;144.40;146.13;146.23;146.25;146.76;147.18;147.23;147.50;147.61;147.64;147.70;147.74;147.86;147.95;147.97;148.08;148.15;148.43;149.41
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",7481,145.07,139.85,0.0,865625,132352,"ok (async ok)",139.85;139.99;140.26;140.50;141.34;142.32;142.48;143.07;143.52;143.68;144.03;144.08;145.07;146.00;146.05;146.06;146.09;146.38;146.39;146.41;146.49;146.74;146.77;147.20
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",5238,207.13,185.79,324.2,9833,132352,"ok (async ok)",185.79;186.18;186.38;188.60;189.39;190.62;190.68;190.99;191.78;192.16;194.32;207.11;207.13;211.80;212.16;213.00;213.23;215.19;217.38;217.44;217.54;218.45;221.83;245.23
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",7503,148.37,141.78,0.0,38209,132352,"ok (async ok)",141.78;142.38;143.68;144.65;144.97;145.88;146.74;146.76;146.77;147.17;147.76;147.87;148.37;148.53;148.94;149.00;149.61;150.39;151.02;151.18;151.51;151.85;153.27;153.69
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",3733,317.43,251.56,731.2,2856542,132352,"ok (async ok)",251.56;251.68;252.13;253.65;254.74;255.72;259.88;262.41;262.92;263.62;315.57;315.79;317.43;321.43;325.02;328.10;331.91;337.09;339.15;342.19;346.88;348.48;348.49;355.67
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",95,11735.20,11300.33,2379.5,321125,51201024,"first of async fail",11300.33;11327.63;11345.34;11373.03;11485.47;11556.47;11603.40;11608.94;11687.28;11714.47;11719.35;11721.88;11735.20;11778.78;11788.21;11853.89;11914.37;11941.83;12015.90;12082.84;12175.11;12307.02;12333.17;12510.08
async-fail,AGf,3,"Guard: own Result on UniTask",11239,94.48,85.89,0.0,1583,51201024,"ok (async fail)",85.89;89.09;89.21;89.43;90.68;91.07;91.81;92.04;93.04;93.26;93.87;94.46;94.48;94.61;95.04;95.30;95.42;95.62;95.75;95.87;95.91;96.10;96.28;97.36
async-fail,AAf,3,"Guard: own Result on Awaitable",2974,380.82,363.21,0.0,10541,51201024,"ok (async fail)",363.21;365.53;370.58;372.66;373.67;374.43;374.50;376.67;376.98;378.10;378.43;379.51;380.82;381.39;381.41;382.31;383.09;383.96;384.13;384.80;387.28;403.87;404.68;409.78
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",7836,141.15,131.40,0.0,2167,51201024,"ok (async fail)",131.40;133.69;134.17;134.79;136.93;137.07;138.52;138.69;138.82;139.59;139.82;140.65;141.15;141.24;141.61;142.08;142.64;142.83;142.90;143.27;143.30;143.46;143.61;143.86
async-fail,ACf,3,"Companion: CFE Result on UniTask",9644,114.65,108.11,0.0,3125,51201024,"ok (async fail)",108.11;109.99;110.48;111.20;111.20;111.36;111.45;111.65;112.03;112.17;113.39;114.21;114.65;114.95;115.58;115.71;115.96;115.97;116.26;116.36;116.89;117.88;118.18;118.32
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",3682,305.35,241.40,731.2,8750,51201024,"ok (async fail)",241.40;241.47;243.17;243.46;245.74;248.97;249.36;250.92;252.43;299.22;300.37;303.57;305.35;306.87;308.66;310.64;312.72;313.87;314.14;314.59;318.76;321.17;321.38;345.06
async-suspended,SG,3,"Guard: own Result on UniTask",5216,201.25,187.21,0.0,97833,132352,"ok (async ok)",187.21;190.08;192.98;194.72;195.32;196.83;197.04;197.39;197.49;198.41;199.95;200.50;201.25;202.70;203.88;204.24;205.46;205.96;206.23;206.33;208.14;209.08;209.27;209.92
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",3888,291.08,270.69,0.0,73458,132352,"ok (async ok)",270.69;270.95;272.86;273.24;276.21;277.46;277.90;278.32;279.01;281.39;283.64;290.07;291.08;291.85;292.26;292.33;293.00;293.58;294.68;295.02;295.05;295.10;295.33;296.93
async-suspended,SC,3,"Companion: CFE Result on UniTask",4591,245.55,227.99,0.0,139792,132352,"ok (async ok)",227.99;231.94;232.58;233.03;233.05;233.43;235.24;235.66;237.57;237.84;242.45;243.09;245.55;246.90;247.04;247.08;247.14;247.57;247.61;247.66;247.85;248.80;249.11;250.55
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.29,0.28,0.0,83,512,"first of maybe",0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.29,0.28,0.0,83,512,"ok (maybe)",0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.30;0.30;0.30;0.30;0.31
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",618570,1.81,1.74,0.0,542,512,"ok (maybe)",1.74;1.75;1.76;1.78;1.78;1.80;1.81;1.81;1.81;1.81;1.81;1.81;1.81;1.82;1.83;1.83;1.83;1.83;1.83;1.83;1.83;1.83;1.84;1.84
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",189672,5.25,5.10,0.0,500,512,"ok (maybe)",5.10;5.14;5.19;5.20;5.21;5.21;5.21;5.21;5.22;5.22;5.24;5.24;5.25;5.25;5.26;5.26;5.27;5.29;5.30;5.32;5.33;5.33;5.34;5.39
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",213968,5.15,5.01,0.0,625,512,"ok (maybe)",5.01;5.04;5.04;5.06;5.07;5.07;5.10;5.10;5.10;5.10;5.11;5.12;5.15;5.17;5.18;5.18;5.18;5.19;5.20;5.20;5.20;5.20;5.21;5.22
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.28,0.27,0.0,125,512,"ok (maybe)",0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.30
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",224399,4.94,4.67,0.0,792,512,"ok (maybe)",4.67;4.73;4.77;4.88;4.89;4.90;4.90;4.90;4.91;4.92;4.92;4.93;4.94;4.95;4.95;4.95;4.96;4.96;4.96;4.96;4.97;5.01;5.07;5.17
maybe,M8,0,"no library: go != null (Unity operator)",275703,3.95,3.72,0.0,292,512,"ok (maybe)",3.72;3.78;3.84;3.86;3.86;3.87;3.88;3.92;3.93;3.94;3.94;3.94;3.95;3.95;3.96;3.96;3.97;3.97;3.98;4.01;4.06;4.09;4.17;4.22
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.23,0.22,0.0,125,512,"ok (maybe)",0.22;0.22;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.25
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",195289,5.68,5.50,0.0,1125,512,"ok (maybe)",5.50;5.55;5.56;5.56;5.58;5.60;5.61;5.64;5.65;5.67;5.67;5.67;5.68;5.69;5.69;5.69;5.69;5.70;5.70;5.71;5.72;5.74;5.76;5.78
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",91320,12.13,11.74,0.0,1542,512,"ok (maybe)",11.74;11.80;11.83;11.89;11.92;11.96;12.02;12.02;12.02;12.07;12.13;12.13;12.13;12.14;12.15;12.15;12.16;12.16;12.16;12.17;12.20;12.21;12.21;12.22
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",153835,7.07,6.82,0.0,1667,0,"first of error",6.82;6.85;6.90;6.91;6.93;6.93;6.94;6.99;7.02;7.03;7.04;7.05;7.07;7.10;7.11;7.11;7.11;7.13;7.13;7.13;7.13;7.15;7.15;7.17
error,E2,0,"Error.New(...).WithContext(text): one context node",52651,21.83,21.08,48.0,3125,0,"ok (error)",21.08;21.21;21.27;21.30;21.32;21.36;21.50;21.50;21.71;21.75;21.80;21.80;21.83;21.94;22.01;22.09;22.17;22.17;22.18;22.23;25.77;26.87;27.60;28.85
```

<!-- run.sh: pass 1 of 3; waited 0s for 1-min load < 6 (saw 3.12); uptime before: 4:52  up 239 days, 10:53, 2 users, load averages: 3.12 9.49 9.71; uptime after: 4:53  up 239 days, 10:54, 2 users, load averages: 3.51 8.66 9.39; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
