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
| K0 | 0 | empty loop (negative control: 0 B) | 899634 | 1.2 | 1.1 | 0 | 35000 | first of control |
| K1 | 0 | new object() per operation (positive control) | 261680 | 4.8 | 4.7 | 24 | 53459 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 186560 | 6.1 | 5.8 | 56 | 85375 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 471383 | 2.4 | 2.2 | 0 | 241709 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 475535 | 2.3 | 2.2 | 0 | 177667 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 73646 | 14.4 | 13.8 | 0 | 191834 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 178646 | 5.4 | 4.6 | 0 | 254583 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 76293 | 14.2 | 13.6 | 0 | 342834 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 67133 | 15.4 | 14.6 | 0 | 543041 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 277008 | 3.7 | 3.5 | 0 | 498875 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 118124 | 9.0 | 8.5 | 0 | 721375 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 542991 | 2.1 | 2.0 | 0 | 72500 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 414 | 2589.4 | 2438.4 | 480 | 191583 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 75466 | 14.1 | 13.5 | 0 | 45000 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 361298 | 3.0 | 2.9 | 0 | 63375 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 57242 | 18.4 | 17.6 | 0 | 66333 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 74120 | 14.6 | 13.7 | 0 | 135417 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 333553 | 3.3 | 3.1 | 0 | 134500 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 134565 | 8.3 | 8.0 | 0 | 95583 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 105897 | 9.9 | 9.5 | 0 | 609292 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 18617 | 57.7 | 54.8 | 0 | 679292 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 1218 | 895.5 | 818.5 | 0 | 1622166 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 11975 | 93.4 | 89.2 | 0 | 581833 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 11267 | 95.4 | 91.5 | 0 | 520709 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 10253 | 110.1 | 104.1 | 152 | 185791 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 17695 | 59.8 | 57.1 | 0 | 723334 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 16032 | 82.3 | 79.1 | 560 | 1386875 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 144 | 7381.4 | 6776.0 | 1192 | 226666 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 22140 | 48.4 | 47.0 | 0 | 79834 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 1642 | 665.5 | 609.8 | 0 | 91291 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 11770 | 91.7 | 88.5 | 0 | 151167 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 20591 | 52.1 | 49.9 | 0 | 57333 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 11918 | 88.3 | 83.7 | 560 | 178208 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 9440 | 116.2 | 110.0 | 0 | 881875 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 5979 | 186.0 | 177.5 | 0 | 384875 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 9077 | 120.5 | 113.2 | 0 | 970417 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.5 | 0.4 | 0 | 29708 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 53667 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 1048576 | 0.5 | 0.5 | 0 | 95250 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 287649 | 3.4 | 3.3 | 0 | 102666 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 275431 | 3.7 | 3.5 | 0 | 110709 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 108958 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 602483 | 1.7 | 1.7 | 0 | 145125 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 628560 | 1.7 | 1.7 | 0 | 124542 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.3 | 0.3 | 0 | 91917 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 535158 | 1.7 | 1.7 | 0 | 141250 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 172051 | 6.4 | 6.1 | 0 | 134250 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 1048576 | 1.0 | 0.9 | 0 | 146375 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 288274 | 4.5 | 4.3 | 32 | 108250 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",899634,1.15,1.12,0.0,35000,130816,"first of control",1.12;1.12;1.13;1.14;1.14;1.14;1.14;1.14;1.14;1.14;1.15;1.15;1.15;1.16;1.16;1.16;1.16;1.16;1.17;1.17;1.17;1.17;1.18;1.18
control,K1,0,"new object() per operation (positive control)",261680,4.81,4.69,24.0,53459,130816,"ok (control)",4.69;4.72;4.72;4.72;4.75;4.76;4.78;4.79;4.80;4.80;4.81;4.81;4.81;4.81;4.82;4.83;4.83;4.83;4.85;4.86;4.86;4.87;4.89;4.90
control,K2,0,"new long[4] per operation (positive control)",186560,6.13,5.84,56.0,85375,130816,"ok (control)",5.84;5.86;5.92;6.01;6.02;6.02;6.02;6.03;6.04;6.05;6.05;6.10;6.13;6.14;6.14;6.14;6.16;6.21;6.21;6.22;6.24;6.25;6.28;6.30
sync,P1,3,"no library: bool TryX(out value, out enum)",471383,2.35,2.25,0.0,241709,132352,"first of sync ok",2.25;2.27;2.29;2.31;2.31;2.34;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.35;2.36;2.36;2.36;2.36;2.36;2.37;2.37;2.37;2.38
sync,P2,3,"no library: exceptions, nothing thrown",475535,2.31,2.24,0.0,177667,132352,"ok (sync ok)",2.24;2.26;2.26;2.27;2.28;2.28;2.28;2.29;2.29;2.30;2.30;2.31;2.31;2.31;2.31;2.31;2.31;2.31;2.31;2.31;2.32;2.32;2.32;2.33
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",73646,14.42,13.78,0.0,191834,132352,"ok (sync ok)",13.78;13.79;13.85;13.89;13.92;13.96;14.02;14.08;14.09;14.17;14.25;14.41;14.42;14.44;14.45;14.51;14.52;14.53;14.53;14.56;14.56;14.58;14.59;14.65
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",178646,5.40,4.55,0.0,254583,132352,"ok (sync ok)",4.55;4.56;4.84;5.15;5.23;5.30;5.31;5.31;5.33;5.34;5.35;5.40;5.40;5.54;5.58;5.66;5.67;6.03;6.04;6.10;6.19;6.22;6.25;6.43
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",76293,14.19,13.56,0.0,342834,132352,"ok (sync ok)",13.56;13.61;13.79;13.83;13.87;13.97;14.02;14.05;14.11;14.12;14.16;14.18;14.19;14.19;14.25;14.28;14.34;14.35;14.38;14.45;14.48;14.53;14.57;14.59
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",67133,15.42,14.57,0.0,543041,132352,"ok (sync ok)",14.57;14.74;14.74;14.82;14.83;14.94;14.95;15.03;15.04;15.09;15.16;15.40;15.42;15.43;15.48;15.51;15.54;15.57;15.61;15.61;15.63;15.65;15.68;15.68
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",277008,3.70,3.49,0.0,498875,132352,"ok (sync ok)",3.49;3.51;3.54;3.55;3.56;3.63;3.63;3.64;3.67;3.67;3.69;3.70;3.70;3.71;3.72;3.73;3.74;3.75;3.75;3.75;3.75;3.75;3.76;3.76
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",118124,9.00,8.45,0.0,721375,132352,"ok (sync ok)",8.45;8.56;8.60;8.62;8.68;8.73;8.77;8.82;8.83;8.84;8.87;8.92;9.00;9.00;9.00;9.01;9.02;9.02;9.02;9.02;9.02;9.03;9.04;9.05
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",542991,2.11,2.00,0.0,72500,51201024,"first of sync fail",2.00;2.01;2.02;2.02;2.02;2.02;2.02;2.03;2.05;2.09;2.11;2.11;2.11;2.11;2.13;2.15;2.16;2.18;2.23;2.23;2.23;2.24;2.26;2.27
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",414,2589.38,2438.38,480.0,191583,51201024,"ok (sync fail)",2438.38;2477.42;2485.57;2518.15;2525.25;2528.05;2528.54;2539.43;2540.99;2561.58;2575.86;2579.95;2589.38;2597.25;2599.08;2600.27;2603.73;2608.88;2617.44;2669.84;2682.18;2693.59;2703.44;2722.52
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",75466,14.12,13.46,0.0,45000,51201024,"ok (sync fail)",13.46;13.54;13.63;13.75;13.77;13.83;13.87;13.89;14.02;14.03;14.03;14.11;14.12;14.19;14.20;14.21;14.25;14.25;14.29;14.30;14.32;14.35;14.38;14.38
sync-fail,G2f,3,"Guard: own Result<int, enum>",361298,3.02,2.89,0.0,63375,51201024,"ok (sync fail)",2.89;2.91;2.92;2.93;2.95;2.96;2.96;2.97;2.99;2.99;3.02;3.02;3.02;3.03;3.03;3.03;3.03;3.03;3.04;3.05;3.05;3.05;3.05;3.06
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",57242,18.41,17.61,0.0,66333,51201024,"ok (sync fail)",17.61;17.84;17.85;17.86;18.00;18.01;18.10;18.10;18.14;18.15;18.25;18.29;18.41;18.42;18.49;18.51;18.57;18.58;18.69;18.97;19.20;19.24;19.44;19.56
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",74120,14.60,13.72,0.0,135417,51201024,"ok (sync fail)",13.72;13.86;13.91;13.97;14.00;14.03;14.19;14.40;14.44;14.49;14.58;14.59;14.60;14.60;14.60;14.61;14.62;14.64;14.65;14.66;14.67;14.72;14.76;14.77
sync-fail,C2f,3,"CFE Result<int, enum>",333553,3.28,3.14,0.0,134500,51201024,"ok (sync fail)",3.14;3.19;3.20;3.20;3.21;3.22;3.23;3.24;3.25;3.25;3.25;3.27;3.28;3.28;3.28;3.28;3.29;3.36;3.36;3.45;3.46;3.46;3.46;3.46
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",134565,8.31,7.98,0.0,95583,51201024,"ok (sync fail)",7.98;7.99;8.11;8.11;8.11;8.21;8.27;8.27;8.29;8.30;8.30;8.30;8.31;8.32;8.33;8.34;8.34;8.35;8.36;8.37;8.38;8.40;8.41;8.42
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",105897,9.88,9.51,0.0,609292,132352,"first of async ok",9.51;9.56;9.67;9.68;9.79;9.83;9.83;9.84;9.85;9.86;9.87;9.87;9.88;9.90;9.91;9.92;9.93;9.96;10.02;10.05;10.08;10.15;10.17;10.32
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",18617,57.66,54.81,0.0,679292,132352,"ok (async ok)",54.81;54.83;55.59;55.70;55.79;56.29;56.39;56.39;56.88;56.97;57.31;57.64;57.66;57.72;57.86;57.87;57.87;57.98;58.21;58.60;58.73;58.84;58.86;60.05
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",1218,895.46,818.49,0.0,1622166,132352,"ok (async ok)",818.49;824.82;825.91;826.17;829.09;829.21;830.85;834.88;835.64;838.41;840.64;844.42;895.46;896.45;897.75;898.84;899.84;900.39;903.56;906.43;913.25;916.51;930.67;989.92
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",11975,93.44,89.17,0.0,581833,132352,"ok (async ok)",89.17;89.32;90.00;90.33;90.65;91.18;91.20;91.68;91.79;92.00;92.70;93.43;93.44;93.68;94.31;94.35;94.38;94.80;94.91;94.92;95.11;95.22;95.42;96.55
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",11267,95.42,91.46,0.0,520709,132352,"ok (async ok)",91.46;91.94;92.53;93.00;93.26;93.42;93.68;94.77;94.83;95.16;95.21;95.32;95.42;96.07;96.21;96.48;97.04;97.05;97.17;97.26;97.45;97.80;98.60;101.81
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",10253,110.07,104.10,152.0,185791,132352,"ok (async ok)",104.10;104.16;104.88;105.09;106.65;106.75;106.92;106.94;107.04;109.04;109.19;109.95;110.07;110.52;110.56;110.73;111.84;112.36;112.62;113.02;113.15;113.48;114.48;115.06
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",17695,59.82,57.07,0.0,723334,132352,"ok (async ok)",57.07;58.40;58.46;58.52;58.66;58.80;58.88;59.01;59.44;59.58;59.78;59.82;59.82;59.93;60.00;60.02;60.42;60.48;60.61;60.72;60.93;61.09;61.44;61.63
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",16032,82.27,79.15,560.0,1386875,132352,"ok (async ok)",79.15;79.38;80.10;80.73;81.24;81.36;81.42;81.50;81.51;81.80;81.98;82.13;82.27;82.39;82.62;82.73;82.89;83.09;83.09;83.12;83.27;83.27;83.44;84.48
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",144,7381.44,6776.01,1192.0,226666,51201024,"first of async fail",6776.01;6872.68;6875.43;6897.17;6931.35;7005.82;7028.57;7107.53;7114.98;7220.45;7291.45;7372.58;7381.44;7411.35;7442.42;7450.23;7484.88;7524.45;7524.56;7548.03;7624.38;7674.19;7703.70;8004.41
async-fail,AGf,3,"Guard: own Result on UniTask",22140,48.41,46.97,0.0,79834,51201024,"ok (async fail)",46.97;46.97;47.01;47.20;47.39;47.41;47.44;47.48;47.94;48.09;48.17;48.36;48.41;48.46;48.57;48.66;48.68;48.71;48.75;48.78;48.94;48.95;48.97;49.08
async-fail,AAf,3,"Guard: own Result on Awaitable",1642,665.54,609.76,0.0,91291,51201024,"ok (async fail)",609.76;612.45;613.31;614.09;614.37;615.07;615.65;616.35;619.93;620.73;621.48;624.33;665.54;672.12;675.72;677.84;680.65;681.07;683.65;684.67;684.73;684.75;685.04;696.86
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",11770,91.68,88.53,0.0,151167,51201024,"ok (async fail)",88.53;88.74;88.85;89.37;89.51;89.63;89.71;90.20;90.32;91.00;91.07;91.15;91.68;92.22;92.23;92.27;92.46;93.26;93.56;94.79;94.90;95.10;97.76;103.46
async-fail,ACf,3,"Companion: CFE Result on UniTask",20591,52.07,49.93,0.0,57333,51201024,"ok (async fail)",49.93;50.00;50.03;50.09;50.33;50.69;50.85;51.10;51.46;51.66;51.92;52.05;52.07;52.25;52.32;52.40;52.44;52.49;52.51;52.59;52.63;52.64;52.68;52.94
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",11918,88.33,83.74,560.0,178208,51201024,"ok (async fail)",83.74;84.23;84.57;84.66;85.24;85.46;85.54;86.22;87.42;87.94;88.15;88.25;88.33;88.42;88.48;88.50;88.55;88.75;90.13;90.18;90.59;90.80;91.03;107.90
async-suspended,SG,3,"Guard: own Result on UniTask",9440,116.23,110.02,0.0,881875,132352,"ok (async ok)",110.02;110.83;111.08;111.11;111.54;112.59;113.78;114.13;114.61;114.76;114.91;115.14;116.23;118.37;119.28;119.67;119.82;119.90;120.05;120.46;121.02;122.45;124.32;126.10
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",5979,185.98,177.45,0.0,384875,132352,"ok (async ok)",177.45;177.82;179.51;182.10;182.23;182.45;182.84;183.41;184.91;185.21;185.26;185.73;185.98;185.99;186.06;186.38;186.40;186.59;186.63;186.72;186.73;186.77;186.82;186.93
async-suspended,SC,3,"Companion: CFE Result on UniTask",9077,120.46,113.16,0.0,970417,132352,"ok (async ok)",113.16;113.63;117.01;117.28;117.81;119.62;119.65;119.74;119.88;120.19;120.30;120.34;120.46;121.35;121.58;122.44;122.51;122.54;122.95;123.12;123.36;123.59;124.13;124.86
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.45,0.45,0.0,29708,512,"first of maybe",0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.45;0.46;0.46;0.46;0.46;0.46;0.46
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.28,0.27,0.0,53667,512,"ok (maybe)",0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",1048576,0.53,0.50,0.0,95250,512,"ok (maybe)",0.50;0.50;0.51;0.51;0.51;0.52;0.52;0.52;0.52;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.54;0.54;0.54;0.54;0.54;0.54;0.54;0.55
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",287649,3.44,3.34,0.0,102666,512,"ok (maybe)",3.34;3.35;3.37;3.38;3.38;3.40;3.41;3.42;3.42;3.42;3.42;3.43;3.44;3.44;3.44;3.45;3.48;3.49;3.49;3.63;3.64;3.65;3.67;3.69
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",275431,3.72,3.48,0.0,110709,512,"ok (maybe)",3.48;3.52;3.54;3.63;3.64;3.64;3.69;3.70;3.70;3.70;3.71;3.72;3.72;3.72;3.76;3.78;3.80;3.82;3.84;3.86;3.88;3.89;3.91;3.92
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.31,0.29,0.0,108958,512,"ok (maybe)",0.29;0.29;0.30;0.30;0.30;0.30;0.30;0.30;0.30;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.32
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",602483,1.75,1.67,0.0,145125,512,"ok (maybe)",1.67;1.69;1.71;1.71;1.71;1.72;1.73;1.73;1.73;1.74;1.75;1.75;1.75;1.75;1.75;1.75;1.75;1.75;1.75;1.75;1.76;1.76;1.76;1.76
maybe,M8,0,"no library: go != null (Unity operator)",628560,1.74,1.70,0.0,124542,512,"ok (maybe)",1.70;1.70;1.71;1.71;1.72;1.72;1.72;1.72;1.72;1.72;1.73;1.73;1.74;1.74;1.74;1.74;1.75;1.75;1.75;1.75;1.75;1.75;1.75;1.75
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.32,0.30,0.0,91917,512,"ok (maybe)",0.30;0.30;0.30;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.32;0.32;0.32;0.32;0.32;0.32;0.33;0.33;0.33;0.33;0.33;0.33;0.33;0.33
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",535158,1.73,1.66,0.0,141250,512,"ok (maybe)",1.66;1.67;1.69;1.70;1.70;1.70;1.71;1.72;1.72;1.73;1.73;1.73;1.73;1.74;1.74;1.74;1.74;1.74;1.74;1.75;1.75;1.75;1.75;1.75
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",172051,6.45,6.06,0.0,134250,512,"ok (maybe)",6.06;6.11;6.14;6.18;6.18;6.20;6.31;6.31;6.33;6.37;6.41;6.43;6.45;6.49;6.51;6.51;6.51;6.51;6.51;6.52;6.53;6.53;6.55;6.56
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",1048576,0.99,0.93,0.0,146375,0,"first of error",0.93;0.94;0.95;0.96;0.96;0.96;0.96;0.97;0.97;0.98;0.98;0.98;0.99;0.99;0.99;0.99;0.99;0.99;0.99;0.99;0.99;0.99;0.99;0.99
error,E2,0,"Error.New(...).WithContext(text): one context node",288274,4.50,4.28,32.0,108250,0,"ok (error)",4.28;4.37;4.39;4.39;4.40;4.42;4.44;4.44;4.44;4.46;4.47;4.49;4.50;4.50;4.50;4.53;4.53;4.55;4.56;4.56;4.57;4.58;4.58;4.65
```

<!-- run.sh: pass 1 of 3; waited 0s for 1-min load < 6 (saw 4.04); uptime before: 4:51  up 239 days, 10:53, 2 users, load averages: 4.04 10.79 10.16; uptime after: 4:52  up 239 days, 10:53, 2 users, load averages: 3.12 9.49 9.71; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
