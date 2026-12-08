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
| K0 | 0 | empty loop (negative control: 0 B) | 896502 | 1.1 | 1.1 | 0 | 39041 | first of control |
| K1 | 0 | new object() per operation (positive control) | 333650 | 3.9 | 3.8 | 24 | 43959 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 213722 | 5.2 | 5.0 | 56 | 76625 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 434816 | 2.5 | 2.4 | 0 | 223791 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 479879 | 2.3 | 2.2 | 0 | 219958 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 73368 | 14.3 | 13.7 | 0 | 276084 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 199319 | 5.1 | 4.8 | 0 | 244458 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 75537 | 14.5 | 13.8 | 0 | 269834 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 66500 | 15.8 | 14.7 | 0 | 480917 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 281540 | 3.7 | 3.5 | 0 | 430708 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 109327 | 9.8 | 9.3 | 0 | 786166 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 561951 | 2.1 | 2.0 | 0 | 76625 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 413 | 2617.2 | 2434.5 | 480 | 177708 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 75691 | 14.4 | 13.7 | 0 | 63750 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 343400 | 3.0 | 2.9 | 0 | 69167 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 57683 | 17.9 | 16.9 | 0 | 90292 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 75272 | 14.2 | 13.6 | 0 | 172375 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 336339 | 3.2 | 3.2 | 0 | 176042 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 114566 | 9.6 | 9.3 | 0 | 95167 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 106170 | 9.8 | 9.4 | 0 | 610000 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 18684 | 56.1 | 53.9 | 0 | 687833 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 1168 | 905.3 | 853.5 | 0 | 1883834 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 11280 | 95.8 | 91.3 | 0 | 536583 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 11405 | 94.9 | 91.4 | 0 | 537083 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 10341 | 108.9 | 102.8 | 152 | 199667 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 17682 | 60.3 | 56.8 | 0 | 751375 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 16167 | 83.3 | 78.5 | 560 | 1806208 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 143 | 7814.3 | 7102.3 | 1192 | 201459 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 22640 | 47.5 | 45.4 | 0 | 85333 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 1496 | 665.5 | 637.3 | 0 | 86084 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 11647 | 93.7 | 88.8 | 0 | 141083 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 17679 | 56.6 | 52.7 | 0 | 46083 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 11918 | 89.9 | 86.8 | 560 | 190791 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 9036 | 121.3 | 113.4 | 0 | 1002750 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 5888 | 187.0 | 180.4 | 0 | 359958 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 9125 | 122.2 | 114.1 | 0 | 885583 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.3 | 0.3 | 0 | 38291 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 74292 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 1048576 | 0.5 | 0.5 | 0 | 109000 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 285499 | 3.5 | 3.3 | 0 | 127125 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 275034 | 3.8 | 3.6 | 0 | 125542 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 120375 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 606480 | 1.7 | 1.7 | 0 | 106042 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 640569 | 1.7 | 1.7 | 0 | 93417 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.3 | 0.3 | 0 | 120875 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 592348 | 1.7 | 1.7 | 0 | 150417 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 164792 | 6.4 | 6.2 | 0 | 140792 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 1048576 | 1.0 | 0.9 | 0 | 142958 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 293165 | 4.5 | 4.3 | 32 | 116708 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",896502,1.14,1.11,0.0,39041,130816,"first of control",1.11;1.12;1.12;1.13;1.13;1.13;1.13;1.13;1.13;1.14;1.14;1.14;1.14;1.14;1.14;1.15;1.15;1.15;1.15;1.15;1.15;1.16;1.16;1.16
control,K1,0,"new object() per operation (positive control)",333650,3.93,3.82,24.0,43959,130816,"ok (control)",3.82;3.82;3.86;3.87;3.87;3.87;3.88;3.90;3.91;3.92;3.93;3.93;3.93;3.94;3.96;3.98;3.99;4.00;4.00;4.01;4.01;4.02;4.04;4.04
control,K2,0,"new long[4] per operation (positive control)",213722,5.20,4.97,56.0,76625,130816,"ok (control)",4.97;5.02;5.05;5.07;5.07;5.08;5.08;5.12;5.13;5.13;5.15;5.19;5.20;5.20;5.23;5.23;5.25;5.26;5.29;5.32;5.34;5.35;5.35;5.37
sync,P1,3,"no library: bool TryX(out value, out enum)",434816,2.46,2.39,0.0,223791,132352,"first of sync ok",2.39;2.40;2.41;2.41;2.42;2.42;2.44;2.44;2.44;2.45;2.45;2.46;2.46;2.47;2.47;2.47;2.47;2.48;2.48;2.48;2.49;2.49;2.50;2.51
sync,P2,3,"no library: exceptions, nothing thrown",479879,2.31,2.21,0.0,219958,132352,"ok (sync ok)",2.21;2.24;2.24;2.25;2.27;2.27;2.30;2.30;2.30;2.31;2.31;2.31;2.31;2.31;2.32;2.32;2.32;2.32;2.32;2.32;2.33;2.33;2.34;2.36
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",73368,14.32,13.69,0.0,276084,132352,"ok (sync ok)",13.69;13.70;13.71;13.94;13.95;14.01;14.15;14.21;14.22;14.24;14.28;14.28;14.32;14.38;14.38;14.39;14.42;14.42;14.42;14.43;14.46;14.47;14.47;14.52
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",199319,5.10,4.79,0.0,244458,132352,"ok (sync ok)",4.79;4.84;4.86;4.89;4.97;4.98;4.99;5.04;5.05;5.07;5.08;5.09;5.10;5.10;5.21;5.23;5.23;5.23;5.25;5.28;5.28;5.37;5.46;5.48
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",75537,14.47,13.80,0.0,269834,132352,"ok (sync ok)",13.80;13.90;13.92;14.00;14.05;14.07;14.09;14.28;14.30;14.38;14.39;14.40;14.47;14.75;14.79;15.12;15.14;15.21;15.22;15.28;15.32;15.40;15.43;15.49
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",66500,15.82,14.73,0.0,480917,132352,"ok (sync ok)",14.73;14.80;14.83;14.95;14.98;15.01;15.06;15.11;15.19;15.23;15.27;15.34;15.82;16.03;16.12;16.15;16.19;16.20;16.22;16.36;16.48;16.49;16.87;17.14
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",281540,3.71,3.47,0.0,430708,132352,"ok (sync ok)",3.47;3.49;3.51;3.56;3.58;3.61;3.61;3.62;3.63;3.69;3.70;3.71;3.71;3.74;3.74;3.77;3.78;3.79;3.81;3.81;3.83;3.83;3.84;4.31
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",109327,9.82,9.31,0.0,786166,132352,"ok (sync ok)",9.31;9.32;9.37;9.40;9.41;9.42;9.44;9.54;9.59;9.68;9.76;9.78;9.82;9.85;9.86;10.02;10.02;10.13;10.15;10.15;10.28;10.42;10.84;11.22
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",561951,2.05,1.95,0.0,76625,51201024,"first of sync fail",1.95;1.97;1.99;2.00;2.00;2.01;2.03;2.03;2.03;2.03;2.04;2.05;2.05;2.05;2.06;2.06;2.10;2.13;2.13;2.15;2.21;2.23;2.24;2.30
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",413,2617.17,2434.47,480.0,177708,51201024,"ok (sync fail)",2434.47;2499.79;2512.50;2541.88;2564.87;2572.56;2573.21;2578.62;2585.70;2598.44;2601.44;2605.05;2617.17;2626.97;2633.01;2633.32;2633.53;2633.83;2637.99;2650.32;2675.58;2690.22;2715.12;2878.90
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",75691,14.42,13.74,0.0,63750,51201024,"ok (sync fail)",13.74;13.75;13.88;13.91;14.05;14.17;14.20;14.21;14.24;14.27;14.28;14.42;14.42;14.45;14.45;14.57;14.62;14.71;14.90;14.95;15.01;15.03;15.05;15.07
sync-fail,G2f,3,"Guard: own Result<int, enum>",343400,3.01,2.86,0.0,69167,51201024,"ok (sync fail)",2.86;2.91;2.92;2.92;2.94;2.96;2.97;2.98;2.99;3.00;3.00;3.01;3.01;3.02;3.03;3.04;3.04;3.04;3.04;3.04;3.05;3.06;3.06;3.08
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",57683,17.92,16.93,0.0,90292,51201024,"ok (sync fail)",16.93;16.96;17.05;17.27;17.29;17.36;17.50;17.53;17.55;17.65;17.69;17.74;17.92;17.94;17.96;17.96;17.97;17.99;17.99;18.00;18.04;18.06;18.08;18.46
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",75272,14.22,13.65,0.0,172375,51201024,"ok (sync fail)",13.65;13.81;13.84;13.94;13.95;13.95;14.01;14.02;14.09;14.17;14.18;14.20;14.22;14.23;14.32;14.35;14.38;14.39;14.39;14.41;14.42;14.44;14.44;14.46
sync-fail,C2f,3,"CFE Result<int, enum>",336339,3.23,3.15,0.0,176042,51201024,"ok (sync fail)",3.15;3.18;3.19;3.20;3.21;3.21;3.21;3.21;3.21;3.21;3.22;3.23;3.23;3.23;3.24;3.24;3.25;3.25;3.25;3.25;3.25;3.25;3.26;3.28
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",114566,9.60,9.28,0.0,95167,51201024,"ok (sync fail)",9.28;9.32;9.33;9.38;9.40;9.49;9.52;9.55;9.55;9.56;9.59;9.59;9.60;9.62;9.63;9.63;9.68;9.69;9.70;9.72;9.72;9.73;9.78;10.22
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",106170,9.79,9.39,0.0,610000,132352,"first of async ok",9.39;9.40;9.58;9.61;9.61;9.63;9.63;9.70;9.73;9.74;9.75;9.76;9.79;9.82;9.83;9.85;9.88;9.90;9.98;9.98;9.98;10.04;10.07;10.38
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",18684,56.14,53.87,0.0,687833,132352,"ok (async ok)",53.87;54.05;55.08;55.10;55.14;55.28;55.51;55.51;55.53;55.64;55.69;55.94;56.14;56.31;56.41;56.48;56.54;56.66;56.75;56.98;57.30;58.20;62.93;63.05
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",1168,905.33,853.52,0.0,1883834,132352,"ok (async ok)",853.52;856.20;856.86;857.27;858.06;858.50;862.83;864.05;864.41;865.54;866.78;873.27;905.33;907.22;908.50;908.96;909.21;910.04;910.68;910.70;911.03;912.58;912.95;917.00
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",11280,95.82,91.30,0.0,536583,132352,"ok (async ok)",91.30;92.58;92.66;92.85;93.04;94.59;94.67;94.91;95.29;95.54;95.64;95.73;95.82;95.82;95.89;95.96;95.97;96.15;96.15;96.48;96.56;96.80;97.05;97.35
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",11405,94.87,91.39,0.0,537083,132352,"ok (async ok)",91.39;92.09;92.46;92.79;92.91;93.16;94.14;94.20;94.45;94.53;94.55;94.70;94.87;95.02;95.34;95.35;95.41;95.50;95.54;95.64;95.90;96.17;96.36;97.03
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",10341,108.88,102.83,152.0,199667,132352,"ok (async ok)",102.83;102.97;103.84;104.58;105.54;106.45;107.47;107.69;107.73;108.24;108.57;108.63;108.88;109.40;109.52;109.72;109.74;110.37;110.98;111.38;111.58;111.60;111.70;112.05
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",17682,60.31,56.82,0.0,751375,132352,"ok (async ok)",56.82;57.14;57.27;58.20;58.22;58.60;59.14;59.16;59.34;59.86;60.01;60.12;60.31;60.42;60.71;60.72;60.74;61.01;61.13;61.27;61.36;61.42;61.45;61.84
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",16167,83.29,78.49,560.0,1806208,132352,"ok (async ok)",78.49;81.35;81.69;81.77;82.14;82.35;82.67;82.81;82.84;82.88;83.09;83.17;83.29;83.49;83.82;83.82;84.65;84.92;85.05;85.11;85.13;85.13;85.17;86.04
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",143,7814.29,7102.31,1192.0,201459,51201024,"first of async fail",7102.31;7163.75;7210.12;7218.35;7240.71;7271.63;7300.59;7301.79;7388.04;7670.78;7782.31;7785.88;7814.29;7814.32;7819.89;7869.17;7885.05;7891.39;7896.27;7953.82;7975.20;8105.84;8161.20;8299.13
async-fail,AGf,3,"Guard: own Result on UniTask",22640,47.53,45.43,0.0,85333,51201024,"ok (async fail)",45.43;45.46;45.52;45.67;46.10;46.36;46.38;46.60;46.64;46.77;47.32;47.44;47.53;47.60;47.65;47.74;47.75;47.80;47.80;47.85;48.23;48.27;48.56;48.57
async-fail,AAf,3,"Guard: own Result on Awaitable",1496,665.51,637.25,0.0,86084,51201024,"ok (async fail)",637.25;638.05;638.13;639.75;640.61;640.73;642.75;643.46;644.38;644.42;646.69;648.81;665.51;668.98;669.45;671.89;671.93;672.00;672.51;674.53;674.91;677.15;679.11;704.25
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",11647,93.75,88.85,0.0,141083,51201024,"ok (async fail)",88.85;89.55;91.08;91.53;91.84;92.28;92.37;92.53;92.79;92.87;92.99;93.29;93.75;94.26;94.34;95.02;95.03;95.04;95.20;95.28;96.22;96.58;96.92;101.29
async-fail,ACf,3,"Companion: CFE Result on UniTask",17679,56.62,52.70,0.0,46083,51201024,"ok (async fail)",52.70;53.34;53.60;53.68;53.98;54.05;54.26;54.75;54.90;55.23;55.84;56.48;56.62;56.77;56.91;56.92;56.97;57.01;57.12;57.49;57.54;57.58;57.61;57.65
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",11918,89.85,86.80,560.0,190791,51201024,"ok (async fail)",86.80;87.28;87.41;87.54;88.08;88.83;88.89;89.31;89.34;89.60;89.66;89.76;89.85;89.97;90.11;90.15;90.18;90.21;91.79;92.63;92.69;92.69;101.66;111.21
async-suspended,SG,3,"Guard: own Result on UniTask",9036,121.26,113.36,0.0,1002750,132352,"ok (async ok)",113.36;114.83;117.00;118.17;119.07;119.33;119.35;119.53;120.65;120.88;120.99;121.02;121.26;121.33;121.48;121.86;122.38;123.08;123.10;123.14;124.01;126.59;127.01;128.61
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",5888,187.01,180.37,0.0,359958,132352,"ok (async ok)",180.37;181.33;181.74;182.89;183.32;183.32;183.59;184.20;184.78;185.48;186.53;186.61;187.01;187.13;187.34;187.67;187.69;188.43;188.79;188.92;189.03;189.45;189.47;189.48
async-suspended,SC,3,"Companion: CFE Result on UniTask",9125,122.17,114.15,0.0,885583,132352,"ok (async ok)",114.15;116.82;118.33;118.68;119.05;119.70;119.76;119.77;120.15;120.26;120.85;121.38;122.17;122.33;122.70;123.94;124.11;124.34;124.54;124.57;124.66;125.40;125.89;126.05
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.31,0.29,0.0,38291,512,"first of maybe",0.29;0.29;0.29;0.29;0.29;0.30;0.30;0.30;0.30;0.30;0.30;0.31;0.31;0.31;0.31;0.31;0.31;0.32;0.32;0.32;0.32;0.32;0.32;0.32
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.28,0.26,0.0,74292,512,"ok (maybe)",0.26;0.26;0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",1048576,0.53,0.50,0.0,109000,512,"ok (maybe)",0.50;0.51;0.51;0.52;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.53;0.54;0.54;0.54;0.54;0.54;0.54;0.55
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",285499,3.51,3.31,0.0,127125,512,"ok (maybe)",3.31;3.39;3.39;3.41;3.41;3.42;3.43;3.43;3.45;3.48;3.49;3.49;3.51;3.54;3.56;3.61;3.65;3.65;3.67;3.67;4.13;4.32;4.35;4.35
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",275034,3.82,3.62,0.0,125542,512,"ok (maybe)",3.62;3.63;3.68;3.71;3.72;3.72;3.75;3.77;3.77;3.81;3.81;3.82;3.82;3.83;3.86;3.87;3.87;3.89;3.92;3.92;3.93;3.93;3.93;3.95
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.31,0.29,0.0,120375,512,"ok (maybe)",0.29;0.29;0.29;0.29;0.30;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.31;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",606480,1.75,1.67,0.0,106042,512,"ok (maybe)",1.67;1.67;1.68;1.69;1.69;1.70;1.71;1.71;1.73;1.73;1.74;1.74;1.75;1.75;1.75;1.75;1.75;1.75;1.75;1.76;1.76;1.76;1.76;1.76
maybe,M8,0,"no library: go != null (Unity operator)",640569,1.73,1.65,0.0,93417,512,"ok (maybe)",1.65;1.66;1.67;1.68;1.69;1.71;1.72;1.73;1.73;1.73;1.73;1.73;1.73;1.74;1.74;1.74;1.74;1.74;1.74;1.74;1.74;1.74;1.75;1.76
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.32,0.30,0.0,120875,512,"ok (maybe)",0.30;0.30;0.30;0.31;0.31;0.31;0.31;0.31;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.32;0.33;0.33;0.33;0.33;0.33;0.33
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",592348,1.74,1.68,0.0,150417,512,"ok (maybe)",1.68;1.68;1.69;1.72;1.73;1.73;1.73;1.74;1.74;1.74;1.74;1.74;1.74;1.74;1.74;1.75;1.75;1.75;1.75;1.75;1.77;1.77;1.77;1.77
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",164792,6.42,6.16,0.0,140792,512,"ok (maybe)",6.16;6.25;6.26;6.27;6.28;6.28;6.28;6.29;6.30;6.34;6.38;6.39;6.42;6.42;6.43;6.44;6.44;6.44;6.44;6.44;6.45;6.45;6.46;6.47
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",1048576,0.98,0.93,0.0,142958,0,"first of error",0.93;0.94;0.95;0.95;0.95;0.96;0.96;0.96;0.96;0.97;0.97;0.97;0.98;0.98;0.98;0.98;0.98;0.98;0.98;0.98;0.99;0.99;0.99;1.00
error,E2,0,"Error.New(...).WithContext(text): one context node",293165,4.47,4.30,32.0,116708,0,"ok (error)",4.30;4.30;4.33;4.34;4.37;4.38;4.43;4.44;4.44;4.45;4.45;4.46;4.47;4.48;4.48;4.51;4.52;4.55;4.55;4.55;4.55;4.55;4.55;4.55
```

<!-- run.sh: pass 3 of 3; waited 0s for 1-min load < 6 (saw 2.85); uptime before: 4:56  up 239 days, 10:58, 2 users, load averages: 2.85 5.61 7.90; uptime after: 4:57  up 239 days, 10:59, 2 users, load averages: 2.44 5.09 7.58; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
