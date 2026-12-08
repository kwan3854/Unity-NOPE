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
PASS Http.GetText: cancelling a request in flight aborts it and throws OperationCanceledException  [returned 0.00 s after the cancel]
```

CORRECTNESS: all checks passed


### control

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| K0 | 0 | empty loop (negative control: 0 B) | 1048576 | 0.7 | 0.7 | 0 | 83 | first of control |
| K1 | 0 | new object() per operation (positive control) | 105535 | 10.0 | 7.4 | 32 | 5750 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 55418 | 19.4 | 13.0 | 80 | 30500 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 483436 | 2.2 | 2.1 | 0 | 458 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 561818 | 1.8 | 1.8 | 0 | 250 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 68405 | 15.9 | 14.9 | 0 | 7584 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 321370 | 3.1 | 2.9 | 0 | 333 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 101741 | 10.5 | 9.9 | 0 | 20125 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 19301 | 53.3 | 51.5 | 0 | 117500 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 72423 | 15.2 | 14.5 | 0 | 107208 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 58212 | 18.3 | 17.6 | 0 | 2576166 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 641545 | 1.8 | 1.7 | 0 | 333 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 277 | 3958.2 | 3771.2 | 336 | 38416 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 51567 | 20.6 | 19.6 | 0 | 584 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 443477 | 2.3 | 2.2 | 0 | 250 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 63541 | 17.4 | 16.5 | 0 | 917 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 28008 | 39.5 | 37.4 | 0 | 10000 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 27332 | 39.6 | 34.5 | 64 | 9083 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 64951 | 16.8 | 16.3 | 0 | 1916 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 47758 | 22.8 | 21.9 | 0 | 24125 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 9883 | 109.5 | 104.1 | 0 | 19333 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 2272 | 489.9 | 476.1 | 0 | 582542 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7411 | 145.9 | 139.8 | 0 | 971833 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 7457 | 147.3 | 141.8 | 0 | 901708 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 5217 | 206.4 | 175.1 | 324 | 12084 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 7513 | 145.2 | 140.6 | 0 | 38500 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 3550 | 314.8 | 244.0 | 732 | 1622709 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 95 | 11727.9 | 11225.2 | 2379 | 348250 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 11740 | 93.0 | 87.7 | 0 | 1500 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 2949 | 371.3 | 362.9 | 0 | 9625 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7842 | 139.5 | 132.2 | 0 | 2333 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 9491 | 111.6 | 109.1 | 0 | 2791 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 3457 | 305.7 | 243.1 | 732 | 9250 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 5473 | 207.4 | 195.9 | 0 | 100208 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 3850 | 285.3 | 274.3 | 0 | 71500 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 4511 | 240.1 | 225.2 | 0 | 152875 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.3 | 0.3 | 0 | 208 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 292 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 614304 | 1.8 | 1.7 | 0 | 625 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 209618 | 5.2 | 5.0 | 0 | 542 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 212717 | 5.2 | 4.9 | 0 | 542 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 167 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 217333 | 5.2 | 4.9 | 0 | 542 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 280875 | 4.2 | 3.8 | 0 | 250 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.2 | 0.2 | 0 | 125 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 192000 | 5.7 | 5.5 | 0 | 1042 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 89973 | 12.1 | 11.6 | 0 | 1583 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 154124 | 7.0 | 6.8 | 0 | 2667 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 54156 | 22.0 | 20.8 | 48 | 2750 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",1048576,0.68,0.66,0.0,83,130816,"first of control",0.66;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.69;0.73
control,K1,0,"new object() per operation (positive control)",105535,10.02,7.35,31.8,5750,130816,"ok (control)",7.35;7.49;7.56;7.58;7.61;7.64;7.70;7.71;7.90;9.58;9.83;9.86;10.02;10.07;10.08;10.09;10.18;10.20;10.21;10.24;10.37;10.47;10.49;10.53
control,K2,0,"new long[4] per operation (positive control)",55418,19.42,12.99,79.5,30500,130816,"ok (control)",12.99;13.21;13.23;13.30;13.46;13.58;13.74;13.82;13.87;17.86;18.32;18.67;19.42;19.49;19.56;19.57;19.67;19.71;19.78;19.85;19.86;20.18;20.61;20.65
sync,P1,3,"no library: bool TryX(out value, out enum)",483436,2.19,2.06,0.0,458,132352,"first of sync ok",2.06;2.08;2.08;2.10;2.15;2.15;2.16;2.17;2.17;2.18;2.18;2.18;2.19;2.19;2.19;2.19;2.19;2.20;2.20;2.20;2.20;2.20;2.20;2.21
sync,P2,3,"no library: exceptions, nothing thrown",561818,1.79,1.77,0.0,250,132352,"ok (sync ok)",1.77;1.77;1.77;1.78;1.78;1.78;1.78;1.78;1.78;1.79;1.79;1.79;1.79;1.79;1.79;1.79;1.80;1.80;1.80;1.81;1.81;1.82;1.87;2.19
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",68405,15.94,14.93,0.0,7584,132352,"ok (sync ok)",14.93;15.22;15.29;15.40;15.42;15.45;15.54;15.58;15.68;15.72;15.72;15.79;15.94;15.95;15.95;15.96;15.96;15.99;16.02;16.04;16.04;16.06;16.06;16.08
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",321370,3.14,2.89,0.0,333,132352,"ok (sync ok)",2.89;2.90;2.94;2.95;2.97;2.99;3.02;3.03;3.08;3.08;3.10;3.11;3.14;3.16;3.18;3.32;3.32;3.32;3.33;3.33;3.33;3.33;3.33;3.34
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",101741,10.49,9.91,0.0,20125,132352,"ok (sync ok)",9.91;10.10;10.15;10.16;10.17;10.35;10.39;10.41;10.45;10.46;10.46;10.46;10.49;10.50;10.51;10.51;10.51;10.52;10.54;10.56;10.57;10.57;10.62;10.71
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",19301,53.35,51.52,0.0,117500,132352,"ok (sync ok)",51.52;51.82;52.04;52.12;52.22;52.31;52.89;53.12;53.12;53.22;53.32;53.34;53.35;53.37;53.41;53.43;53.47;53.48;53.70;53.76;53.80;53.86;53.97;57.92
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",72423,15.19,14.47,0.0,107208,132352,"ok (sync ok)",14.47;14.63;14.71;14.87;14.88;14.95;15.05;15.08;15.09;15.14;15.15;15.17;15.19;15.22;15.25;15.26;15.28;15.41;15.47;15.48;15.58;15.58;15.59;15.61
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",58212,18.28,17.56,0.0,2576166,132352,"ok (sync ok)",17.56;17.59;17.79;17.90;17.91;17.95;17.98;18.08;18.18;18.19;18.22;18.26;18.28;18.29;18.31;18.35;18.37;18.37;18.41;18.43;18.45;18.63;18.65;19.53
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",641545,1.78,1.66,0.0,333,51201024,"first of sync fail",1.66;1.69;1.71;1.71;1.71;1.72;1.73;1.73;1.73;1.73;1.73;1.76;1.78;1.81;1.81;1.81;1.83;1.88;1.91;1.94;1.95;1.95;1.96;1.96
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",277,3958.24,3771.23,336.4,38416,51201024,"ok (sync fail)",3771.23;3838.00;3860.82;3866.16;3892.50;3894.24;3896.70;3910.80;3915.48;3916.01;3935.43;3952.26;3958.24;3965.84;3966.89;3979.82;3982.91;4042.79;4066.11;4072.16;4077.81;4114.06;4137.88;4184.59
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",51567,20.59,19.61,0.0,584,51201024,"ok (sync fail)",19.61;19.93;19.96;20.02;20.02;20.08;20.10;20.16;20.28;20.40;20.40;20.47;20.59;20.61;20.65;20.66;20.67;20.77;20.77;20.84;20.93;20.97;21.01;21.08
sync-fail,G2f,3,"Guard: own Result<int, enum>",443477,2.31,2.22,0.0,250,51201024,"ok (sync fail)",2.22;2.23;2.23;2.23;2.23;2.23;2.24;2.25;2.25;2.26;2.27;2.28;2.31;2.33;2.33;2.35;2.42;2.43;2.45;2.46;2.47;2.48;2.48;2.61
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",63541,17.37,16.54,0.0,917,51201024,"ok (sync fail)",16.54;16.60;16.71;16.73;16.77;16.80;16.83;16.96;17.01;17.21;17.33;17.34;17.37;17.38;17.47;17.47;17.48;17.48;17.48;17.48;17.50;17.52;17.53;17.56
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",28008,39.46,37.37,0.0,10000,51201024,"ok (sync fail)",37.37;37.66;38.43;38.59;38.67;38.73;38.87;38.87;38.98;39.07;39.14;39.45;39.46;39.50;39.50;39.51;39.51;39.52;39.53;39.68;39.70;39.75;39.80;39.86
sync-fail,C2f,3,"CFE Result<int, enum>",27332,39.60,34.49,63.8,9083,51201024,"ok (sync fail)",34.49;34.58;34.58;34.58;34.60;34.68;35.06;35.14;35.32;35.66;36.39;39.58;39.60;39.85;40.07;40.16;40.27;40.35;40.37;41.31;41.61;41.85;42.45;43.00
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",64951,16.84,16.31,0.0,1916,51201024,"ok (sync fail)",16.31;16.34;16.50;16.58;16.61;16.64;16.75;16.76;16.76;16.78;16.81;16.82;16.84;16.84;16.84;16.84;16.86;16.88;16.91;16.95;17.08;17.15;17.20;17.33
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",47758,22.76,21.89,0.0,24125,132352,"first of async ok",21.89;21.97;22.11;22.13;22.28;22.37;22.45;22.46;22.71;22.74;22.74;22.76;22.76;22.82;22.92;22.93;22.93;22.93;23.01;23.04;23.13;23.64;23.79;23.90
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",9883,109.48,104.09,0.0,19333,132352,"ok (async ok)",104.09;104.86;104.97;105.15;105.28;105.29;107.08;108.28;108.33;109.10;109.12;109.20;109.48;109.81;109.92;109.96;110.04;110.11;110.23;110.37;110.44;110.58;110.72;110.90
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",2272,489.86,476.12,0.0,582542,132352,"ok (async ok)",476.12;477.14;481.24;484.40;486.16;486.66;486.90;489.36;489.44;489.46;489.54;489.79;489.86;490.05;490.26;490.43;493.26;494.16;495.92;496.35;497.01;503.95;504.69;505.97
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",7411,145.88,139.83,0.0,971833,132352,"ok (async ok)",139.83;139.95;140.37;140.75;141.15;141.22;141.31;142.74;143.69;143.87;144.36;145.63;145.88;147.15;148.35;148.36;148.43;148.71;148.84;148.95;149.46;149.55;149.71;149.79
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",7457,147.29,141.81,0.0,901708,132352,"ok (async ok)",141.81;141.90;141.95;142.46;142.67;143.85;144.92;146.51;146.58;146.70;146.72;147.06;147.29;147.66;147.71;147.73;147.73;147.80;147.92;147.95;149.24;150.25;150.36;151.05
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",5217,206.37,175.08,324.5,12084,132352,"ok (async ok)",175.08;182.80;184.26;185.88;186.13;186.24;187.06;187.34;187.50;190.46;205.23;205.51;206.37;207.42;209.19;209.98;210.49;210.87;210.90;211.35;218.29;224.88;234.09;234.18
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",7513,145.20,140.62,0.0,38500,132352,"ok (async ok)",140.62;140.74;141.02;141.59;141.88;142.02;142.23;142.89;142.99;143.07;144.62;144.65;145.20;145.36;145.77;145.96;146.00;146.30;146.49;146.50;146.79;146.89;147.22;147.23
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",3550,314.75,244.03,731.5,1622709,132352,"ok (async ok)",244.03;246.09;247.55;247.89;249.78;250.28;250.90;251.25;258.37;258.76;308.52;313.24;314.75;316.45;317.97;321.00;321.19;321.32;321.67;322.07;322.11;325.64;333.70;335.02
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",95,11727.91,11225.22,2379.5,348250,51201024,"first of async fail",11225.22;11405.54;11448.19;11475.39;11496.93;11614.42;11652.19;11689.31;11695.72;11699.89;11705.97;11712.94;11727.91;11770.83;11776.70;11794.35;11912.06;11956.14;11959.87;11967.22;12004.22;12034.54;12045.83;12374.56
async-fail,AGf,3,"Guard: own Result on UniTask",11740,92.96,87.74,0.0,1500,51201024,"ok (async fail)",87.74;88.49;89.28;90.21;91.11;91.23;91.32;91.36;91.64;92.22;92.46;92.52;92.96;93.18;93.32;93.58;93.63;93.77;93.80;93.85;93.97;94.13;94.19;94.72
async-fail,AAf,3,"Guard: own Result on Awaitable",2949,371.31,362.95,0.0,9625,51201024,"ok (async fail)",362.95;363.47;365.02;368.25;368.27;368.41;368.49;370.14;370.61;370.76;371.11;371.21;371.31;371.40;371.43;371.46;372.38;372.86;372.95;373.33;373.69;374.25;374.33;381.52
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",7842,139.46,132.16,0.0,2333,51201024,"ok (async fail)",132.16;134.10;134.62;135.74;135.85;135.90;136.09;137.19;137.73;137.93;138.22;138.71;139.46;139.46;139.52;139.57;139.78;139.85;140.01;140.27;140.48;140.93;141.32;142.62
async-fail,ACf,3,"Companion: CFE Result on UniTask",9491,111.61,109.11,0.0,2791,51201024,"ok (async fail)",109.11;109.24;109.44;109.47;109.58;109.78;110.06;110.16;111.07;111.18;111.27;111.50;111.61;112.26;112.29;112.62;113.15;113.39;113.44;113.71;113.89;114.30;114.35;115.16
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",3457,305.69,243.09,731.5,9250,51201024,"ok (async fail)",243.09;246.07;247.76;249.18;249.67;251.55;253.37;254.13;256.51;290.36;302.78;304.47;305.69;307.66;308.79;309.73;311.38;313.60;313.93;314.79;316.66;318.19;339.63;355.27
async-suspended,SG,3,"Guard: own Result on UniTask",5473,207.40,195.88,0.0,100208,132352,"ok (async ok)",195.88;197.67;198.51;198.66;199.79;200.59;202.86;203.98;204.63;205.40;206.03;206.11;207.40;208.66;209.19;209.30;210.04;210.44;212.95;215.81;219.71;225.62;228.58;234.28
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",3850,285.32,274.33,0.0,71500,132352,"ok (async ok)",274.33;275.72;277.24;278.70;280.65;281.56;281.70;283.11;283.45;283.59;283.80;285.04;285.32;286.79;286.84;286.86;287.25;287.30;287.70;288.18;290.86;291.31;293.33;293.48
async-suspended,SC,3,"Companion: CFE Result on UniTask",4511,240.08,225.20,0.0,152875,132352,"ok (async ok)",225.20;231.65;233.72;235.61;236.55;236.61;236.92;237.79;238.81;238.97;239.24;239.86;240.08;241.15;241.31;242.23;242.24;242.35;242.62;242.62;242.67;242.90;243.60;245.79
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.29,0.27,0.0,208,512,"first of maybe",0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.30;0.30
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.29,0.27,0.0,292,512,"ok (maybe)",0.27;0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",614304,1.80,1.73,0.0,625,512,"ok (maybe)",1.73;1.75;1.78;1.79;1.79;1.79;1.79;1.80;1.80;1.80;1.80;1.80;1.80;1.81;1.81;1.81;1.81;1.81;1.81;1.82;1.82;1.82;1.82;1.82
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",209618,5.20,5.01,0.0,542,512,"ok (maybe)",5.01;5.03;5.04;5.05;5.06;5.09;5.10;5.13;5.15;5.17;5.17;5.18;5.20;5.21;5.22;5.22;5.24;5.28;5.32;5.34;5.35;5.79;5.80;5.82
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",212717,5.15,4.93,0.0,542,512,"ok (maybe)",4.93;4.98;5.00;5.01;5.02;5.04;5.07;5.09;5.10;5.13;5.14;5.14;5.15;5.17;5.17;5.17;5.19;5.21;5.22;5.23;5.24;5.24;5.25;5.25
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.30,0.27,0.0,167,512,"ok (maybe)",0.27;0.27;0.27;0.27;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.30;0.30;0.30;0.30;0.30;0.30;0.31;0.31;0.31;0.31;0.31;0.31
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",217333,5.19,4.89,0.0,542,512,"ok (maybe)",4.89;4.98;4.98;4.99;5.00;5.02;5.04;5.05;5.08;5.10;5.11;5.12;5.19;5.19;5.20;5.20;5.20;5.20;5.21;5.21;5.21;5.24;5.29;5.33
maybe,M8,0,"no library: go != null (Unity operator)",280875,4.18,3.80,0.0,250,512,"ok (maybe)",3.80;3.92;3.94;3.95;3.97;3.99;4.05;4.07;4.08;4.12;4.15;4.18;4.18;4.19;4.19;4.20;4.20;4.21;4.21;4.21;4.21;4.21;4.21;4.23
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.24,0.22,0.0,125,512,"ok (maybe)",0.22;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.25;0.26
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",192000,5.69,5.52,0.0,1042,512,"ok (maybe)",5.52;5.56;5.58;5.59;5.60;5.61;5.62;5.65;5.65;5.68;5.69;5.69;5.69;5.69;5.69;5.69;5.69;5.69;5.70;5.70;5.70;5.72;5.76;5.76
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",89973,12.12,11.57,0.0,1583,512,"ok (maybe)",11.57;11.61;11.64;11.75;11.82;11.87;11.93;11.97;11.97;12.03;12.06;12.10;12.12;12.12;12.13;12.13;12.13;12.13;12.13;12.15;12.16;12.18;12.24;12.27
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",154124,7.03,6.76,0.0,2667,0,"first of error",6.76;6.79;6.79;6.82;6.82;6.84;6.85;6.87;6.92;6.95;6.98;7.03;7.03;7.05;7.08;7.08;7.10;7.12;7.12;7.15;7.16;7.21;7.21;7.23
error,E2,0,"Error.New(...).WithContext(text): one context node",54156,21.96,20.85,48.0,2750,0,"ok (error)",20.85;20.90;20.90;21.06;21.13;21.20;21.45;21.58;21.65;21.68;21.83;21.90;21.96;21.99;22.14;22.15;22.16;22.19;22.27;22.47;25.47;26.24;27.12;27.27
```

<!-- run.sh: pass 2 of 3; waited 0s for 1-min load < 6 (saw 2.51); uptime before: 4:55  up 239 days, 10:56, 2 users, load averages: 2.51 6.82 8.59; uptime after: 4:55  up 239 days, 10:57, 2 users, load averages: 2.51 6.10 8.21; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
