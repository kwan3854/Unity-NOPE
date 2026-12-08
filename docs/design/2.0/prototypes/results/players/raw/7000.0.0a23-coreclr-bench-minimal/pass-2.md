## Unity 7000.0.0a23 player, CoreCLR

- Runtime: .NET 10.0.10-dev; scripting backend CoreCLR; Debug.isDebugBuild = False
- Build: variant bench; Unity 7000.0.0a23; backend CoreCLR; managed stripping Minimal; development build False; script debugging False; editor flags "-batchmode -nographics -releaseCodeOptimization"; UniTask 2.5.11; PlayerSettings stack trace for Exception ScriptOnly, for Log ScriptOnly
- Player C# assembly: DebuggableAttribute IsJITOptimizerDisabled = False, IsJITTrackingEnabled = False
- Platform: OSXPlayer, Apple M4 Max, 16 logical processors, 65536 MB, Mac OS X 26.4.1
- Stack trace log types (Log, Warning, Error, Exception): ScriptOnly, ScriptOnly, ScriptOnly, ScriptOnly
- Allocation probe: GC.GetAllocatedBytesForCurrentThread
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
INFO Error.File (the string the compiler embedded)  [~/orca/workspaces/Unity-NOPE/nope-synthesis-121/docs/design/2.0/prototypes/unity/work/7000.0.0a23-coreclr-bench-minimal/Assets/Bench/Correctness.cs]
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
| K0 | 0 | empty loop (negative control: 0 B) | 893816 | 1.2 | 1.1 | 0 | 38875 | first of control |
| K1 | 0 | new object() per operation (positive control) | 332184 | 3.9 | 3.8 | 24 | 72750 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 213594 | 5.3 | 5.0 | 56 | 93625 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 469195 | 2.3 | 2.3 | 0 | 185500 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 479202 | 2.3 | 2.2 | 0 | 204000 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 72903 | 14.4 | 13.7 | 0 | 235000 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 199123 | 5.1 | 4.5 | 0 | 236625 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 76308 | 14.0 | 13.2 | 0 | 340750 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 66497 | 15.2 | 14.8 | 0 | 426583 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 276455 | 3.7 | 3.5 | 0 | 519334 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 110522 | 9.5 | 9.0 | 0 | 746958 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 560435 | 2.1 | 1.9 | 0 | 94333 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 409 | 2506.1 | 2394.2 | 480 | 176417 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 75159 | 14.2 | 13.5 | 0 | 65208 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 359170 | 3.0 | 2.9 | 0 | 81250 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 59893 | 17.7 | 17.0 | 0 | 70458 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 73422 | 14.3 | 13.7 | 0 | 175875 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 314602 | 3.5 | 3.2 | 0 | 178250 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 115559 | 9.5 | 9.3 | 0 | 82667 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 106397 | 9.9 | 9.6 | 0 | 587833 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 18568 | 57.5 | 54.3 | 0 | 664416 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 1231 | 852.6 | 808.1 | 0 | 1532125 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 11301 | 96.3 | 91.1 | 0 | 552375 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 11387 | 95.7 | 91.3 | 0 | 539709 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 10273 | 107.7 | 102.9 | 152 | 204958 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 17496 | 61.6 | 58.3 | 0 | 765875 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 14292 | 85.1 | 79.7 | 560 | 1860333 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 136 | 7776.5 | 7363.2 | 1192 | 218791 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 22598 | 47.1 | 45.2 | 0 | 88958 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 1675 | 636.5 | 595.7 | 0 | 98708 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 11527 | 95.6 | 88.9 | 0 | 155958 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 20003 | 53.0 | 50.6 | 0 | 63791 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 14804 | 88.9 | 86.0 | 560 | 169417 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 9301 | 122.8 | 116.6 | 0 | 873291 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 5956 | 198.8 | 174.7 | 0 | 398166 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 8853 | 124.1 | 116.0 | 0 | 929083 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.3 | 0.3 | 0 | 36166 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 99125 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 1048576 | 0.5 | 0.5 | 0 | 129583 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 308158 | 3.4 | 3.3 | 0 | 67292 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 293430 | 3.7 | 3.5 | 0 | 125500 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 123000 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 606369 | 1.7 | 1.7 | 0 | 102208 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 611001 | 1.7 | 1.7 | 0 | 127667 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.3 | 0.3 | 0 | 121375 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 559656 | 1.7 | 1.7 | 0 | 105541 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 167523 | 6.4 | 6.2 | 0 | 137417 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 1048576 | 1.0 | 0.9 | 0 | 173750 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 292753 | 4.6 | 4.3 | 32 | 129416 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",893816,1.16,1.12,0.0,38875,130816,"first of control",1.12;1.13;1.13;1.14;1.14;1.14;1.14;1.14;1.15;1.15;1.15;1.16;1.16;1.16;1.16;1.16;1.16;1.16;1.16;1.16;1.17;1.17;1.17;1.18
control,K1,0,"new object() per operation (positive control)",332184,3.90,3.77,24.0,72750,130816,"ok (control)",3.77;3.80;3.82;3.83;3.85;3.86;3.88;3.89;3.89;3.90;3.90;3.90;3.90;3.92;3.93;3.94;3.99;3.99;4.01;4.01;4.01;4.02;4.03;4.03
control,K2,0,"new long[4] per operation (positive control)",213594,5.29,5.05,56.0,93625,130816,"ok (control)",5.05;5.05;5.09;5.12;5.13;5.17;5.19;5.21;5.21;5.24;5.24;5.25;5.29;5.29;5.29;5.30;5.30;5.32;5.35;5.38;5.39;5.40;5.43;5.46
sync,P1,3,"no library: bool TryX(out value, out enum)",469195,2.35,2.28,0.0,185500,132352,"first of sync ok",2.28;2.29;2.30;2.32;2.32;2.32;2.32;2.32;2.33;2.33;2.33;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.37
sync,P2,3,"no library: exceptions, nothing thrown",479202,2.31,2.22,0.0,204000,132352,"ok (sync ok)",2.22;2.25;2.26;2.26;2.28;2.28;2.28;2.30;2.30;2.30;2.30;2.30;2.31;2.31;2.31;2.31;2.32;2.32;2.32;2.32;2.32;2.33;2.33;2.35
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",72903,14.36,13.74,0.0,235000,132352,"ok (sync ok)",13.74;13.83;13.88;13.95;14.01;14.02;14.13;14.17;14.25;14.28;14.30;14.35;14.36;14.38;14.38;14.47;14.52;14.52;14.55;14.56;14.56;14.58;14.58;14.62
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",199123,5.15,4.47,0.0,236625,132352,"ok (sync ok)",4.47;4.55;4.62;4.85;4.95;4.95;4.95;5.05;5.06;5.09;5.11;5.13;5.15;5.25;5.26;5.27;5.28;5.29;5.29;5.30;5.30;5.31;5.31;5.32
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",76308,14.01,13.24,0.0,340750,132352,"ok (sync ok)",13.24;13.41;13.48;13.51;13.53;13.55;13.57;13.60;13.60;13.77;14.00;14.01;14.01;14.05;14.12;14.12;14.13;14.13;14.13;14.14;14.17;14.17;14.21;14.27
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",66497,15.22,14.81,0.0,426583,132352,"ok (sync ok)",14.81;14.87;14.91;14.94;14.96;14.97;14.99;15.10;15.10;15.13;15.14;15.17;15.22;15.33;15.48;15.53;15.60;15.64;15.64;15.66;15.72;15.74;15.76;15.80
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",276455,3.67,3.52,0.0,519334,132352,"ok (sync ok)",3.52;3.53;3.55;3.56;3.56;3.58;3.59;3.59;3.61;3.65;3.66;3.67;3.67;3.72;3.74;3.74;3.74;3.75;3.75;3.75;3.76;3.76;3.77;3.77
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",110522,9.52,9.02,0.0,746958,132352,"ok (sync ok)",9.02;9.15;9.17;9.21;9.33;9.34;9.35;9.38;9.40;9.42;9.45;9.47;9.52;9.56;9.60;9.61;9.63;9.65;9.67;9.68;9.73;9.75;9.80;9.83
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",560435,2.11,1.94,0.0,94333,51201024,"first of sync fail",1.94;1.96;1.98;2.02;2.02;2.03;2.04;2.04;2.05;2.07;2.08;2.09;2.11;2.13;2.14;2.17;2.17;2.18;2.22;2.22;2.23;2.23;2.23;2.30
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",409,2506.09,2394.15,480.0,176417,51201024,"ok (sync fail)",2394.15;2462.50;2469.46;2472.58;2474.79;2484.01;2488.22;2490.04;2494.45;2499.16;2499.96;2504.84;2506.09;2514.75;2515.89;2516.58;2517.46;2569.07;2598.31;2609.78;2642.01;2684.21;2684.55;2771.11
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",75159,14.24,13.53,0.0,65208,51201024,"ok (sync fail)",13.53;13.61;13.64;13.71;13.81;13.87;13.99;14.00;14.03;14.08;14.16;14.24;14.24;14.27;14.27;14.29;14.32;14.36;14.38;14.40;14.41;14.42;14.43;14.43
sync-fail,G2f,3,"Guard: own Result<int, enum>",359170,2.99,2.87,0.0,81250,51201024,"ok (sync fail)",2.87;2.90;2.93;2.93;2.94;2.96;2.96;2.97;2.98;2.99;2.99;2.99;2.99;2.99;3.00;3.01;3.03;3.03;3.03;3.04;3.04;3.04;3.04;3.12
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",59893,17.66,16.98,0.0,70458,51201024,"ok (sync fail)",16.98;17.11;17.13;17.18;17.22;17.30;17.39;17.40;17.43;17.45;17.47;17.49;17.66;17.71;17.71;17.77;17.86;17.87;17.88;17.89;17.89;17.96;18.05;18.07
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",73422,14.33,13.66,0.0,175875,51201024,"ok (sync fail)",13.66;13.76;13.78;13.86;13.90;13.91;13.93;13.98;13.98;14.26;14.26;14.33;14.33;14.36;14.37;14.38;14.40;14.42;14.43;14.44;14.44;14.49;14.52;14.67
sync-fail,C2f,3,"CFE Result<int, enum>",314602,3.45,3.17,0.0,178250,51201024,"ok (sync fail)",3.17;3.17;3.20;3.26;3.28;3.36;3.39;3.40;3.41;3.42;3.44;3.45;3.45;3.46;3.46;3.46;3.46;3.46;3.46;3.46;3.46;3.47;3.47;3.51
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",115559,9.54,9.27,0.0,82667,51201024,"ok (sync fail)",9.27;9.27;9.31;9.33;9.42;9.42;9.42;9.42;9.44;9.51;9.52;9.54;9.54;9.56;9.57;9.57;9.57;9.57;9.59;9.59;9.60;9.62;9.63;9.68
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",106397,9.92,9.64,0.0,587833,132352,"first of async ok",9.64;9.73;9.73;9.77;9.78;9.79;9.80;9.80;9.80;9.82;9.85;9.86;9.92;10.01;10.03;10.04;10.09;10.14;10.15;10.24;10.30;10.34;10.42;10.42
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",18568,57.52,54.31,0.0,664416,132352,"ok (async ok)",54.31;55.15;55.35;55.62;56.05;56.20;56.24;56.25;56.35;56.65;56.71;56.92;57.52;57.64;57.73;57.91;58.00;58.04;58.25;58.30;58.33;58.41;58.51;58.60
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",1231,852.58,808.11,0.0,1532125,132352,"ok (async ok)",808.11;811.33;813.96;815.21;815.59;816.02;820.93;822.53;829.64;831.64;842.59;852.14;852.58;856.02;856.86;861.94;862.20;868.36;870.93;872.51;873.47;876.23;889.10;896.47
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",11301,96.33,91.10,0.0,552375,132352,"ok (async ok)",91.10;91.37;91.74;92.85;93.33;93.65;93.94;94.24;95.38;95.80;95.81;96.19;96.33;96.37;96.51;96.59;96.70;96.97;96.99;97.34;97.40;97.70;97.83;98.04
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",11387,95.68,91.33,0.0,539709,132352,"ok (async ok)",91.33;92.15;92.97;93.29;93.47;93.70;94.66;94.91;95.20;95.30;95.55;95.63;95.68;95.75;95.79;95.84;96.09;96.19;96.22;96.27;96.37;96.63;96.66;97.95
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",10273,107.69,102.92,152.0,204958,132352,"ok (async ok)",102.92;103.52;104.10;104.35;104.78;104.99;105.18;106.04;106.69;107.26;107.38;107.50;107.69;108.69;109.05;109.24;109.48;109.49;110.45;110.71;110.89;111.94;111.95;112.19
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",17496,61.63,58.26,0.0,765875,132352,"ok (async ok)",58.26;58.54;59.47;59.62;60.10;60.38;60.46;60.74;61.23;61.37;61.38;61.56;61.63;61.72;61.76;61.85;62.08;62.19;62.52;62.56;62.60;63.21;63.84;63.85
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",14292,85.06,79.66,560.0,1860333,132352,"ok (async ok)",79.66;81.82;82.34;82.60;82.85;83.29;83.30;84.00;84.38;84.49;84.74;84.95;85.06;85.25;85.31;85.34;85.96;86.06;86.27;86.36;86.54;86.62;87.18;87.81
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",136,7776.50,7363.16,1192.0,218791,51201024,"first of async fail",7363.16;7465.65;7523.51;7572.76;7593.06;7595.05;7596.39;7650.54;7691.87;7708.30;7715.92;7743.83;7776.50;7798.44;7800.17;7802.35;7827.93;7829.51;7833.37;7833.53;7853.59;7857.08;8013.48;8207.18
async-fail,AGf,3,"Guard: own Result on UniTask",22598,47.10,45.20,0.0,88958,51201024,"ok (async fail)",45.20;45.23;45.46;45.52;45.80;45.88;46.67;46.71;46.84;46.88;46.91;46.94;47.10;47.22;47.38;47.40;47.42;47.50;47.53;47.65;47.75;47.77;48.37;48.60
async-fail,AAf,3,"Guard: own Result on Awaitable",1675,636.53,595.74,0.0,98708,51201024,"ok (async fail)",595.74;597.57;599.23;601.64;601.85;602.20;602.97;603.39;604.36;604.37;607.86;612.18;636.53;636.73;638.78;638.89;643.04;643.35;644.89;648.88;649.19;649.42;652.78;654.00
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",11527,95.57,88.90,0.0,155958,51201024,"ok (async fail)",88.90;91.07;91.07;91.49;91.97;92.59;93.23;93.27;93.50;93.80;93.82;94.25;95.57;95.74;95.79;95.89;96.25;96.42;97.30;97.52;97.66;98.05;98.42;99.98
async-fail,ACf,3,"Companion: CFE Result on UniTask",20003,53.03,50.60,0.0,63791,51201024,"ok (async fail)",50.60;51.28;51.49;51.66;51.74;52.03;52.04;52.11;52.18;52.56;52.75;52.96;53.03;53.25;53.27;53.36;53.43;53.44;53.48;53.51;53.57;53.82;54.23;54.32
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",14804,88.85,85.99,560.0,169417,51201024,"ok (async fail)",85.99;86.13;87.39;87.41;87.62;87.70;87.71;88.02;88.10;88.31;88.34;88.37;88.85;89.01;89.21;89.43;90.12;90.32;90.38;90.38;90.47;90.73;90.75;90.77
async-suspended,SG,3,"Guard: own Result on UniTask",9301,122.75,116.59,0.0,873291,132352,"ok (async ok)",116.59;118.25;118.34;119.40;120.43;121.52;121.60;121.63;121.64;121.82;121.86;122.41;122.75;122.80;123.17;123.21;123.48;123.89;124.02;124.24;124.68;125.83;126.82;133.47
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",5956,198.78,174.66,0.0,398166,132352,"ok (async ok)",174.66;178.73;179.40;180.12;180.71;181.54;182.14;183.44;186.49;187.98;188.20;188.53;198.78;200.57;204.30;204.45;205.42;210.35;212.77;212.78;216.83;219.79;220.84;221.06
async-suspended,SC,3,"Companion: CFE Result on UniTask",8853,124.08,115.99,0.0,929083,132352,"ok (async ok)",115.99;117.54;119.13;119.73;120.69;121.74;121.94;122.41;122.98;123.33;123.83;123.90;124.08;124.15;124.73;125.67;126.03;127.72;127.81;127.81;128.01;128.28;131.08;138.29
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.30,0.28,0.0,36166,512,"first of maybe",0.28;0.29;0.29;0.29;0.29;0.30;0.30;0.30;0.30;0.30;0.30;0.30;0.30;0.30;0.30;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.32;0.32
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.29,0.26,0.0,99125,512,"ok (maybe)",0.26;0.27;0.27;0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",1048576,0.54,0.51,0.0,129583,512,"ok (maybe)",0.51;0.51;0.52;0.52;0.52;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.54;0.54;0.54;0.54;0.54;0.54;0.54;0.54;0.54;0.54;0.54;0.54
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",308158,3.41,3.25,0.0,67292,512,"ok (maybe)",3.25;3.28;3.30;3.32;3.33;3.35;3.36;3.40;3.40;3.40;3.40;3.40;3.41;3.41;3.43;3.43;3.43;3.43;3.43;3.44;3.44;3.44;3.45;3.54
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",293430,3.66,3.48,0.0,125500,512,"ok (maybe)",3.48;3.52;3.56;3.57;3.58;3.61;3.62;3.62;3.63;3.64;3.65;3.66;3.66;3.67;3.69;3.69;3.70;3.70;3.70;3.70;3.71;3.71;3.72;3.73
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.32,0.29,0.0,123000,512,"ok (maybe)",0.29;0.30;0.30;0.30;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",606369,1.74,1.67,0.0,102208,512,"ok (maybe)",1.67;1.67;1.70;1.71;1.71;1.71;1.72;1.72;1.73;1.73;1.73;1.73;1.74;1.74;1.74;1.75;1.75;1.75;1.75;1.75;1.75;1.76;1.76;1.76
maybe,M8,0,"no library: go != null (Unity operator)",611001,1.73,1.68,0.0,127667,512,"ok (maybe)",1.68;1.70;1.70;1.70;1.70;1.72;1.72;1.72;1.72;1.72;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.73;1.74;1.74;1.74;1.75
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.32,0.30,0.0,121375,512,"ok (maybe)",0.30;0.30;0.30;0.31;0.31;0.31;0.31;0.31;0.31;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.33;0.33;0.33;0.33;0.33
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",559656,1.73,1.68,0.0,105541,512,"ok (maybe)",1.68;1.68;1.68;1.69;1.69;1.69;1.70;1.72;1.72;1.72;1.73;1.73;1.73;1.74;1.74;1.74;1.74;1.74;1.74;1.75;1.75;1.75;1.76;1.76
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",167523,6.43,6.16,0.0,137417,512,"ok (maybe)",6.16;6.23;6.24;6.26;6.28;6.31;6.34;6.35;6.36;6.41;6.43;6.43;6.43;6.43;6.44;6.44;6.44;6.44;6.45;6.47;6.47;6.47;6.48;6.49
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",1048576,0.99,0.94,0.0,173750,0,"first of error",0.94;0.95;0.95;0.95;0.96;0.96;0.97;0.98;0.99;0.99;0.99;0.99;0.99;0.99;0.99;0.99;0.99;0.99;1.00;1.00;1.01;1.02;1.04;1.04
error,E2,0,"Error.New(...).WithContext(text): one context node",292753,4.58,4.27,32.0,129416,0,"ok (error)",4.27;4.32;4.33;4.43;4.45;4.45;4.47;4.51;4.52;4.52;4.53;4.57;4.58;4.58;4.59;4.60;5.42;5.42;5.48;5.49;5.50;5.51;5.57;8.62
```

<!-- run.sh: pass 2 of 3; waited 0s for 1-min load < 6 (saw 2.63); uptime before: 4:54  up 239 days, 10:55, 2 users, load averages: 2.63 7.63 8.96; uptime after: 4:55  up 239 days, 10:56, 2 users, load averages: 2.51 6.82 8.59; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
