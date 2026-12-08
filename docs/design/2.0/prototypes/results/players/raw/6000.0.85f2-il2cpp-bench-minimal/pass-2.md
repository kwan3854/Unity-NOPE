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
| K0 | 0 | empty loop (negative control: 0 B) | 1048576 | 0.7 | 0.7 | 0 | 121100 | first of control |
| K1 | 0 | new object() per operation (positive control) | 74774 | 14.0 | 8.7 | 32 | 2800 | ok (control) |
| K2 | 0 | new long[4] per operation (positive control) | 39994 | 27.1 | 13.8 | 80 | 24100 | ok (control) |

### sync

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1 | 3 | no library: bool TryX(out value, out enum) | 492580 | 2.2 | 2.1 | 0 | 766300 | first of sync ok |
| P2 | 3 | no library: exceptions, nothing thrown | 561146 | 1.8 | 1.8 | 0 | 300 | ok (sync ok) |
| G1 | 3 | Guard: own Result<int, Error>, TryGetValue guards | 57049 | 19.0 | 18.3 | 0 | 21700 | ok (sync ok) |
| G2 | 3 | Guard: own Result<int, enum>, TryGetValue guards | 235358 | 4.7 | 4.5 | 0 | 74000 | ok (sync ok) |
| G3 | 3 | own Result<int, Error>, fluent Bind with static lambdas | 74002 | 14.6 | 14.1 | 0 | 24500 | ok (sync ok) |
| C1 | 3 | Companion: CFE Result<int, NOPE.Error>, TryGetValue guards | 18684 | 58.5 | 56.7 | 0 | 1210100 | ok (sync ok) |
| C2 | 3 | CFE Result<int, enum>, TryGetValue guards | 40785 | 26.8 | 26.4 | 0 | 1712900 | ok (sync ok) |
| C3 | 3 | CFE README style: Result<int> (string error), fluent Bind | 43369 | 23.7 | 22.1 | 0 | 1748500 | ok (sync ok) |

### sync-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| P1f | 3 | no library: bool TryX(out value, out enum) | 626985 | 1.7 | 1.7 | 0 | 300 | first of sync fail |
| P2f | 3 | no library: throw, caught by the caller of the pipeline | 105 | 10051.1 | 9704.5 | 397 | 49200 | ok (sync fail) |
| G1f | 3 | Guard: own Result<int, Error>, Error.New at the failing step | 45256 | 24.3 | 23.2 | 0 | 600 | ok (sync fail) |
| G2f | 3 | Guard: own Result<int, enum> | 260113 | 3.7 | 3.7 | 0 | 600 | ok (sync fail) |
| G3f | 3 | own Result<int, Error>, fluent Bind with static lambdas | 56057 | 19.4 | 18.7 | 0 | 1200 | ok (sync fail) |
| C1f | 3 | Companion: CFE Result<int, NOPE.Error> | 7408 | 145.6 | 101.0 | 256 | 9100 | ok (sync fail) |
| C2f | 3 | CFE Result<int, enum> | 12283 | 86.8 | 64.2 | 128 | 7900 | ok (sync fail) |
| C3f | 3 | CFE README style: Result<int> (string error), fluent Bind | 53799 | 19.8 | 19.2 | 0 | 1800 | ok (sync fail) |

### async

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| AP | 3 | no library: async UniTask<int>, exceptions, nothing thrown | 36132 | 28.6 | 27.2 | 0 | 916900 | first of async ok |
| AG | 3 | Guard: own Result on UniTask, await + TryGetValue guards | 9034 | 119.7 | 114.6 | 0 | 37600 | ok (async ok) |
| AA | 3 | Guard: own Result on Awaitable, await + TryGetValue guards | 977 | 1096.8 | 1041.2 | 0 | 508900 | ok (async ok) |
| AR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7143 | 152.8 | 146.0 | 0 | 831300 | ok (async ok) |
| ARs | 3 | Railway: own fluent Bind on UniTask, state-passing (TState) | 7049 | 152.8 | 146.5 | 0 | 366000 | ok (async ok) |
| ARc | 3 | Railway: own fluent Bind on UniTask, capturing lambdas | 4294 | 249.6 | 189.6 | 324 | 5400 | ok (async ok) |
| AC | 3 | Companion: CFE Result on UniTask, await + TryGetValue guards | 6853 | 213.8 | 203.8 | 0 | 80300 | ok (async ok) |
| AF | 3 | CFE fluent Bind over Task<Result<T, E>>, static lambdas | 386 | 2736.8 | 2620.7 | 732 | 3425200 | ok (async ok) |

### async-fail

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| APf | 3 | no library: throw in step 2, caught by the caller of the pipeline | 32 | 32889.8 | 28389.5 | 2624 | 1036400 | first of async fail |
| AGf | 3 | Guard: own Result on UniTask | 10126 | 106.1 | 99.3 | 0 | 2400 | ok (async fail) |
| AAf | 3 | Guard: own Result on Awaitable | 1305 | 825.5 | 798.0 | 0 | 9000 | ok (async fail) |
| ARf | 3 | Railway: own fluent Bind on UniTask, static lambdas | 7307 | 146.4 | 141.7 | 0 | 10300 | ok (async fail) |
| ACf | 3 | Companion: CFE Result on UniTask | 3855 | 266.1 | 217.6 | 256 | 7200 | ok (async fail) |
| AFf | 3 | CFE fluent Bind over Task<Result<T, E>> | 444 | 2352.5 | 2097.6 | 923 | 22300 | ok (async fail) |

### async-suspended

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| SG | 3 | Guard: own Result on UniTask | 4325 | 253.8 | 239.1 | 0 | 84800 | ok (async ok) |
| SR | 3 | Railway: own fluent Bind on UniTask, static lambdas | 3380 | 317.7 | 303.4 | 0 | 55200 | ok (async ok) |
| SC | 3 | Companion: CFE Result on UniTask | 3674 | 298.5 | 285.9 | 0 | 90100 | ok (async ok) |

### maybe

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| M1 | 0 | own Maybe<int>.TryGetValue | 1048576 | 0.7 | 0.6 | 0 | 0 | first of maybe |
| M2 | 0 | CFE Maybe<int>.HasValue | 1048576 | 0.3 | 0.3 | 0 | 300 | ok (maybe) |
| M3 | 0 | own Maybe<string>.TryGetValue (type test, never a Unity object) | 589589 | 1.9 | 1.8 | 0 | 500 | ok (maybe) |
| M4 | 0 | own Maybe<GameObject>.TryGetValue (liveness checked) | 298401 | 3.5 | 3.3 | 0 | 700 | ok (maybe) |
| M5 | 0 | own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked) | 296748 | 3.5 | 3.3 | 0 | 1900 | ok (maybe) |
| M6 | 0 | CFE Maybe<GameObject>.HasValue (no liveness check) | 1048576 | 0.3 | 0.3 | 0 | 200 | ok (maybe) |
| M7 | 0 | Companion: CFE Maybe<GameObject> + TryGetAlive helper | 345097 | 3.2 | 3.0 | 0 | 600 | ok (maybe) |
| M8 | 0 | no library: go != null (Unity operator) | 558891 | 2.0 | 1.9 | 0 | 300 | ok (maybe) |
| M9 | 0 | no library: (object)go != null (misses destroyed objects) | 1048576 | 0.2 | 0.2 | 0 | 200 | ok (maybe) |
| M10 | 0 | engine-free check on GameObject (virtual Equals(null), per-T flag) | 263937 | 3.9 | 3.8 | 0 | 900 | ok (maybe) |
| M11 | 0 | engine-free check on IProbe (runtime-type cache + Equals(null)) | 40111 | 27.1 | 25.7 | 0 | 3000 | ok (maybe) |

### error

| Row | d or n | What | Ops/frame | Median ns/op | Min ns/op | B/op | First op ns | Check |
|---|---:|---|---:|---:|---:|---:|---:|---|
| E1 | 0 | Error.New(code, null, kind): creation with caller file and line | 155420 | 7.0 | 6.7 | 0 | 2300 | first of error |
| E2 | 0 | Error.New(...).WithContext(text): one context node | 50901 | 22.8 | 21.6 | 48 | 12900 | ok (error) |

```csv
family,id,depth,label,slice,median_ns,min_ns,bytes_per_op,first_op_ns,checksum,check,samples
control,K0,0,"empty loop (negative control: 0 B)",1048576,0.68,0.66,0.0,121100,130816,"first of control",0.66;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.67;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.69;0.69;0.69;0.69;0.70
control,K1,0,"new object() per operation (positive control)",74774,13.95,8.75,31.8,2800,130816,"ok (control)",8.75;9.00;9.16;9.18;9.19;9.26;9.39;9.39;9.42;9.47;11.88;12.15;13.95;14.04;14.08;14.18;14.19;14.26;14.31;14.40;14.46;14.53;14.71;14.74
control,K2,0,"new long[4] per operation (positive control)",39994,27.15,13.79,80.0,24100,130816,"ok (control)",13.79;13.94;14.46;14.51;14.54;14.57;14.65;14.67;14.72;19.00;19.17;19.30;27.15;27.29;27.44;27.57;27.71;27.74;27.75;27.77;28.04;28.16;28.18;28.20
sync,P1,3,"no library: bool TryX(out value, out enum)",492580,2.17,2.07,0.0,766300,132352,"first of sync ok",2.07;2.09;2.10;2.10;2.10;2.11;2.11;2.11;2.14;2.15;2.16;2.17;2.17;2.18;2.18;2.18;2.18;2.19;2.19;2.20;2.20;2.23;2.26;2.27
sync,P2,3,"no library: exceptions, nothing thrown",561146,1.79,1.77,0.0,300,132352,"ok (sync ok)",1.77;1.77;1.77;1.77;1.77;1.78;1.78;1.78;1.78;1.78;1.78;1.78;1.79;1.79;1.79;1.80;1.80;1.80;1.80;1.80;1.81;1.81;1.83;1.83
sync,G1,3,"Guard: own Result<int, Error>, TryGetValue guards",57049,19.04,18.30,0.0,21700,132352,"ok (sync ok)",18.30;18.53;18.56;18.70;18.71;18.79;18.84;18.85;18.85;18.89;18.98;19.03;19.04;19.08;19.09;19.10;19.13;19.16;19.19;19.21;19.23;19.27;19.28;19.32
sync,G2,3,"Guard: own Result<int, enum>, TryGetValue guards",235358,4.69,4.48,0.0,74000,132352,"ok (sync ok)",4.48;4.52;4.54;4.59;4.61;4.62;4.62;4.63;4.63;4.65;4.68;4.69;4.69;4.70;4.70;4.70;4.70;4.71;4.72;4.73;4.74;4.81;4.81;4.92
sync,G3,3,"own Result<int, Error>, fluent Bind with static lambdas",74002,14.58,14.08,0.0,24500,132352,"ok (sync ok)",14.08;14.12;14.18;14.22;14.33;14.45;14.47;14.49;14.50;14.51;14.52;14.55;14.58;14.60;14.60;14.64;14.66;14.72;14.75;14.78;14.82;14.82;14.88;14.89
sync,C1,3,"Companion: CFE Result<int, NOPE.Error>, TryGetValue guards",18684,58.53,56.67,0.0,1210100,132352,"ok (sync ok)",56.67;57.25;57.38;57.65;57.65;57.68;57.76;57.98;58.11;58.12;58.18;58.44;58.53;58.54;58.65;58.86;58.92;58.98;59.19;59.23;59.44;59.61;59.86;60.00
sync,C2,3,"CFE Result<int, enum>, TryGetValue guards",40785,26.76,26.42,0.0,1712900,132352,"ok (sync ok)",26.42;26.45;26.63;26.66;26.69;26.71;26.71;26.73;26.73;26.75;26.75;26.76;26.76;26.76;26.78;26.78;26.82;26.82;26.92;27.20;27.46;27.69;27.75;27.88
sync,C3,3,"CFE README style: Result<int> (string error), fluent Bind",43369,23.70,22.14,0.0,1748500,132352,"ok (sync ok)",22.14;22.23;22.65;22.83;22.84;22.95;23.09;23.10;23.17;23.34;23.42;23.69;23.70;23.75;23.75;23.77;23.78;23.78;23.80;23.89;23.94;24.00;24.03;24.05
sync-fail,P1f,3,"no library: bool TryX(out value, out enum)",626985,1.75,1.65,0.0,300,51201024,"first of sync fail",1.65;1.69;1.70;1.70;1.72;1.72;1.73;1.73;1.74;1.74;1.74;1.75;1.75;1.79;1.88;1.95;1.96;1.98;1.98;1.98;1.98;1.98;1.98;1.98
sync-fail,P2f,3,"no library: throw, caught by the caller of the pipeline",105,10051.07,9704.52,397.4,49200,51201024,"ok (sync fail)",9704.52;9794.64;9924.29;10012.38;10014.40;10025.36;10033.21;10035.71;10035.95;10036.19;10037.62;10045.71;10051.07;10059.52;10067.26;10110.12;10790.12;11034.17;11225.60;11690.24;12081.19;12106.67;12245.95;12246.07
sync-fail,G1f,3,"Guard: own Result<int, Error>, Error.New at the failing step",45256,24.34,23.22,0.0,600,51201024,"ok (sync fail)",23.22;23.24;23.36;23.41;23.43;23.45;23.65;23.73;23.78;23.93;24.11;24.30;24.34;24.44;24.47;24.50;24.53;24.54;24.56;24.56;24.56;24.57;24.59;24.62
sync-fail,G2f,3,"Guard: own Result<int, enum>",260113,3.72,3.65,0.0,600,51201024,"ok (sync fail)",3.65;3.67;3.68;3.68;3.70;3.70;3.70;3.71;3.71;3.71;3.71;3.71;3.72;3.72;3.73;4.00;4.02;4.06;4.07;4.08;4.14;4.18;4.18;4.20
sync-fail,G3f,3,"own Result<int, Error>, fluent Bind with static lambdas",56057,19.38,18.71,0.0,1200,51201024,"ok (sync fail)",18.71;18.77;18.81;19.04;19.04;19.07;19.11;19.15;19.17;19.19;19.21;19.24;19.38;19.43;19.47;19.52;19.54;19.57;19.60;19.64;19.65;19.65;19.66;19.78
sync-fail,C1f,3,"Companion: CFE Result<int, NOPE.Error>",7408,145.62,101.05,255.8,9100,51201024,"ok (sync fail)",101.05;101.44;101.44;101.69;101.86;101.97;102.06;102.16;102.31;102.36;105.40;123.22;145.62;146.04;146.32;146.48;147.20;147.29;150.81;151.98;152.13;153.14;153.79;154.57
sync-fail,C2f,3,"CFE Result<int, enum>",12283,86.81,64.18,127.8,7900,51201024,"ok (sync fail)",64.18;64.31;64.86;65.26;65.58;67.40;67.65;67.98;68.12;68.17;68.40;81.66;86.81;87.70;88.35;89.29;89.49;90.06;90.37;90.73;91.12;92.14;92.69;94.98
sync-fail,C3f,3,"CFE README style: Result<int> (string error), fluent Bind",53799,19.81,19.21,0.0,1800,51201024,"ok (sync fail)",19.21;19.25;19.39;19.48;19.54;19.72;19.74;19.78;19.79;19.80;19.81;19.81;19.81;19.83;19.83;19.84;19.84;19.98;20.10;20.11;20.12;20.16;20.20;20.33
async,AP,3,"no library: async UniTask<int>, exceptions, nothing thrown",36132,28.58,27.18,0.0,916900,132352,"first of async ok",27.18;27.56;27.90;27.90;27.99;28.01;28.20;28.38;28.38;28.40;28.55;28.58;28.58;28.58;28.59;28.60;28.60;28.65;28.65;28.70;28.84;28.93;29.76;29.83
async,AG,3,"Guard: own Result on UniTask, await + TryGetValue guards",9034,119.75,114.61,0.0,37600,132352,"ok (async ok)",114.61;114.88;115.47;115.71;115.74;116.42;116.72;116.84;117.11;118.54;118.61;119.34;119.75;120.05;120.25;120.45;120.58;120.66;120.73;120.89;121.13;121.91;122.95;123.07
async,AA,3,"Guard: own Result on Awaitable, await + TryGetValue guards",977,1096.84,1041.18,0.0,508900,132352,"ok (async ok)",1041.18;1066.12;1069.26;1080.13;1083.48;1085.21;1086.13;1089.74;1093.13;1093.32;1094.29;1095.96;1096.84;1097.01;1097.07;1097.79;1098.69;1099.74;1100.72;1112.82;1114.00;1114.05;1129.67;1157.27
async,AR,3,"Railway: own fluent Bind on UniTask, static lambdas",7143,152.78,145.96,0.0,831300,132352,"ok (async ok)",145.96;146.84;147.15;147.57;147.74;148.04;148.06;148.36;148.58;149.36;151.69;151.90;152.78;153.24;153.41;153.52;153.93;153.97;154.12;154.13;154.15;154.18;154.27;211.14
async,ARs,3,"Railway: own fluent Bind on UniTask, state-passing (TState)",7049,152.77,146.55,0.0,366000,132352,"ok (async ok)",146.55;146.97;147.35;148.82;149.68;151.15;151.24;151.61;152.15;152.25;152.56;152.63;152.77;153.25;153.93;153.93;154.25;154.59;154.75;154.86;155.22;155.36;155.42;155.70
async,ARc,3,"Railway: own fluent Bind on UniTask, capturing lambdas",4294,249.60,189.57,324.3,5400,132352,"ok (async ok)",189.57;193.92;196.58;198.91;200.98;201.58;201.73;201.83;202.38;207.50;207.66;244.67;249.60;250.16;252.16;252.32;253.34;254.73;255.18;257.37;261.61;261.75;262.28;276.40
async,AC,3,"Companion: CFE Result on UniTask, await + TryGetValue guards",6853,213.78,203.83,0.0,80300,132352,"ok (async ok)",203.83;208.41;209.27;211.31;211.34;211.40;211.56;212.13;212.29;213.12;213.18;213.62;213.78;213.88;215.05;215.14;215.67;215.88;216.53;217.35;217.82;217.86;218.22;218.22
async,AF,3,"CFE fluent Bind over Task<Result<T, E>>, static lambdas",386,2736.79,2620.73,731.5,3425200,132352,"ok (async ok)",2620.73;2627.17;2634.29;2637.14;2645.47;2665.48;2676.46;2706.25;2706.61;2711.72;2721.96;2732.35;2736.79;2740.67;2756.22;2758.26;2759.68;2774.68;2777.49;2805.76;2807.16;2834.10;2856.83;2878.11
async-fail,APf,3,"no library: throw in step 2, caught by the caller of the pipeline",32,32889.84,28389.45,2624.0,1036400,51201024,"first of async fail",28389.45;28467.58;28489.06;28687.89;28739.45;28740.63;28795.31;28799.22;28812.11;28866.02;29615.23;29678.13;32889.84;33085.55;33100.78;33888.28;34510.16;34516.41;34635.94;34981.64;35046.48;35471.88;35921.88;36337.11
async-fail,AGf,3,"Guard: own Result on UniTask",10126,106.14,99.32,0.0,2400,51201024,"ok (async fail)",99.32;101.33;103.41;103.92;104.34;104.68;104.97;105.66;105.91;105.95;106.00;106.12;106.14;106.16;106.18;106.20;106.23;106.28;106.35;106.39;106.46;106.47;106.50;107.73
async-fail,AAf,3,"Guard: own Result on Awaitable",1305,825.54,798.04,0.0,9000,51201024,"ok (async fail)",798.04;801.23;801.25;807.95;808.82;811.49;815.50;819.31;823.08;823.36;823.40;824.80;825.54;825.62;827.48;830.39;830.53;834.93;838.18;840.71;843.21;847.14;848.40;849.10
async-fail,ARf,3,"Railway: own fluent Bind on UniTask, static lambdas",7307,146.36,141.71,0.0,10300,51201024,"ok (async fail)",141.71;142.07;142.84;143.29;143.64;143.90;144.04;144.24;144.86;145.55;145.66;146.29;146.36;146.64;146.67;147.26;147.86;148.05;148.13;148.22;148.38;148.73;149.01;150.12
async-fail,ACf,3,"Companion: CFE Result on UniTask",3855,266.09,217.62,255.8,7200,51201024,"ok (async fail)",217.62;218.05;218.89;220.68;221.18;221.56;221.88;225.37;226.61;228.34;229.44;262.20;266.09;266.52;266.66;279.20;281.54;325.00;325.31;327.27;328.16;328.63;328.70;335.75
async-fail,AFf,3,"CFE fluent Bind over Task<Result<T, E>>",444,2352.53,2097.58,923.1,22300,51201024,"ok (async fail)",2097.58;2104.39;2124.16;2124.35;2125.73;2131.11;2142.68;2158.45;2164.89;2172.72;2174.38;2179.45;2352.53;2419.17;2426.38;2444.34;2465.06;2466.02;2466.41;2468.50;2473.73;2505.01;2543.83;2591.69
async-suspended,SG,3,"Guard: own Result on UniTask",4325,253.77,239.12,0.0,84800,132352,"ok (async ok)",239.12;241.75;243.10;245.04;245.42;246.11;247.51;249.53;252.08;252.17;252.86;253.39;253.77;253.78;253.83;253.85;254.00;254.08;254.31;255.99;256.31;257.20;257.40;273.97
async-suspended,SR,3,"Railway: own fluent Bind on UniTask, static lambdas",3380,317.71,303.37,0.0,55200,132352,"ok (async ok)",303.37;307.41;307.46;312.66;314.22;314.28;315.22;316.11;316.80;316.88;317.03;317.11;317.71;318.04;318.10;318.75;319.00;319.56;319.67;320.12;320.43;320.48;320.67;359.63
async-suspended,SC,3,"Companion: CFE Result on UniTask",3674,298.47,285.94,0.0,90100,132352,"ok (async ok)",285.94;288.95;289.16;289.99;292.04;292.57;293.23;293.52;294.14;294.67;294.73;297.57;298.47;299.68;300.04;300.62;300.79;301.13;301.60;301.67;302.44;302.58;303.19;304.84
maybe,M1,0,"own Maybe<int>.TryGetValue",1048576,0.68,0.65,0.0,0,512,"first of maybe",0.65;0.65;0.65;0.65;0.66;0.66;0.66;0.67;0.67;0.67;0.67;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.68;0.69
maybe,M2,0,"CFE Maybe<int>.HasValue",1048576,0.28,0.27,0.0,300,512,"ok (maybe)",0.27;0.27;0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29;0.29;0.29;0.29;0.29;0.29
maybe,M3,0,"own Maybe<string>.TryGetValue (type test, never a Unity object)",589589,1.87,1.80,0.0,500,512,"ok (maybe)",1.80;1.84;1.84;1.85;1.85;1.85;1.85;1.86;1.86;1.86;1.86;1.87;1.87;1.87;1.87;1.88;1.88;1.88;1.88;1.88;1.88;1.88;1.88;1.89
maybe,M4,0,"own Maybe<GameObject>.TryGetValue (liveness checked)",298401,3.46,3.34,0.0,700,512,"ok (maybe)",3.34;3.35;3.36;3.37;3.40;3.41;3.41;3.42;3.44;3.45;3.46;3.46;3.46;3.47;3.47;3.56;3.57;3.59;3.67;3.67;3.69;3.71;3.72;3.73
maybe,M5,0,"own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)",296748,3.47,3.30,0.0,1900,512,"ok (maybe)",3.30;3.34;3.35;3.35;3.40;3.43;3.43;3.45;3.46;3.46;3.47;3.47;3.47;3.47;3.47;3.48;3.52;3.61;3.63;3.64;3.65;3.66;3.70;3.70
maybe,M6,0,"CFE Maybe<GameObject>.HasValue (no liveness check)",1048576,0.28,0.27,0.0,200,512,"ok (maybe)",0.27;0.27;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.28;0.29;0.29;0.29
maybe,M7,0,"Companion: CFE Maybe<GameObject> + TryGetAlive helper",345097,3.21,3.03,0.0,600,512,"ok (maybe)",3.03;3.06;3.07;3.12;3.13;3.15;3.16;3.18;3.18;3.18;3.20;3.21;3.21;3.22;3.22;3.22;3.22;3.22;3.22;3.23;3.24;3.24;3.25;3.31
maybe,M8,0,"no library: go != null (Unity operator)",558891,1.98,1.87,0.0,300,512,"ok (maybe)",1.87;1.90;1.91;1.91;1.91;1.91;1.93;1.93;1.94;1.96;1.97;1.97;1.98;1.98;1.98;1.98;1.98;1.98;1.98;1.98;1.98;1.98;1.98;1.99
maybe,M9,0,"no library: (object)go != null (misses destroyed objects)",1048576,0.23,0.22,0.0,200,512,"ok (maybe)",0.22;0.22;0.22;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.23;0.24;0.24;0.24;0.24;0.24;0.24;0.24;0.24
maybe,M10,0,"engine-free check on GameObject (virtual Equals(null), per-T flag)",263937,3.94,3.78,0.0,900,512,"ok (maybe)",3.78;3.79;3.81;3.82;3.83;3.83;3.86;3.88;3.90;3.93;3.93;3.93;3.94;3.95;3.95;3.95;3.96;3.96;3.96;3.96;3.97;3.98;3.98;4.02
maybe,M11,0,"engine-free check on IProbe (runtime-type cache + Equals(null))",40111,27.13,25.65,0.0,3000,512,"ok (maybe)",25.65;25.88;26.13;26.34;26.73;26.75;26.91;26.93;27.00;27.02;27.10;27.10;27.13;27.20;27.24;27.99;28.11;28.12;28.13;28.13;28.14;28.15;28.17;28.17
error,E1,0,"Error.New(code, null, kind): creation with caller file and line",155420,7.03,6.70,0.0,2300,0,"first of error",6.70;6.74;6.80;6.83;6.84;6.88;6.89;6.94;6.95;6.96;6.98;7.00;7.03;7.07;7.08;7.11;7.12;7.12;7.13;7.13;7.13;7.14;7.15;7.35
error,E2,0,"Error.New(...).WithContext(text): one context node",50901,22.79,21.65,48.3,12900,0,"ok (error)",21.65;21.79;22.01;22.08;22.10;22.18;22.30;22.34;22.37;22.45;22.57;22.77;22.79;22.80;22.83;22.85;23.07;23.25;23.27;23.32;25.35;25.98;26.34;26.58
```

<!-- run.sh: pass 2 of 3; waited 0s for 1-min load < 6 (saw 3.51); uptime before: 4:53  up 239 days, 10:54, 2 users, load averages: 3.51 8.66 9.39; uptime after: 4:54  up 239 days, 10:55, 2 users, load averages: 2.63 7.63 8.96; Unity editors running at start: 81049:6000.3.30f1 ; exit code 0 -->
