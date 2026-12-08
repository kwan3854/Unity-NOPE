## .NET 9.0.3 (CoreCLR)

- OS / arch: Darwin 25.4.0 Darwin Kernel Version 25.4.0: Thu Mar 19 19:33:25 PDT 2026; root:xnu-12377.101.15~1/RELEASE_ARM64_T6041 / Arm64
- Round: 2 (NOPE 1.4.1, `develop` at `022f845`, harness at `a7a4805`)
- NOPE: package sources at `022f845` (1.4.1), compiled with NOPE_UNITASK
- CSharpFunctionalExtensions: CSharpFunctionalExtensions 3.7.0 (.NETCoreApp,Version=v8.0)
- UniTask: UniTask 2.5.10+7c0f199fe0d3fc528024488ccd671e6c7b27745b (.NETCoreApp,Version=v7.0)
- Harness: 3 passes over the list, each with 15 iterations of about 100 ms per row after warm-up; median and minimum ns/op over all 45 samples of a row; B/op is the minimum of the fixed-size allocation passes.
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 4.1 | 3.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 26.3 | 24.6 | 224 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 27.7 | 26.7 | 224 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 10.5 | 10.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 11.0 | 10.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 4.8 | 4.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 12.6 | 12.1 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 16.1 | 15.6 | 0 | ok |
| all succeed | baseline (hand-written) | 4.2 | 3.8 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 10.8 | 9.4 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 13.9 | 13.8 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 4.2 | 4.1 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 8.1 | 8.0 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 12.2 | 11.9 | 0 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 7.6 | 7.5 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 12.8 | 12.5 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 7.7 | 7.4 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 31.2 | 30.4 | 113 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 7.8 | 7.7 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 11.8 | 11.6 | 0 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 3.9 | 3.8 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 9.3 | 8.9 | 0 | ok |
| mixed ids | CFE 3.7.0 | 10.9 | 10.6 | 0 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 35.8 | 33.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 75.1 | 73.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.1 | 56.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 40.0 | 38.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 33.2 | 30.8 | 220 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 74.1 | 68.4 | 484 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 47.5 | 46.2 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 107.5 | 105.9 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 139.6 | 133.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 271.4 | 250.0 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 298.1 | 286.0 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 294.1 | 273.0 | 0 | ok |
| all succeed | baseline: hand-written async Task | 172.8 | 163.7 | 544 | ok |
| all succeed | CFE 3.7.0 on Task | 336.7 | 310.1 | 968 | ok |
| all succeed | baseline: hand-written async ValueTask | 198.3 | 185.6 | 464 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 382.2 | 363.3 | 1056 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",4.08,3.93,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",26.32,24.57,224.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",27.67,26.66,224.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",10.53,10.29,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",11.04,10.69,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",4.77,4.62,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",12.60,12.15,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",16.15,15.55,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",4.25,3.76,0.0,10193964
CoreCLR,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",10.82,9.41,0.0,10193964
CoreCLR,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",13.93,13.75,0.0,10193964
CoreCLR,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",4.19,4.09,0.0,-4096
CoreCLR,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",8.11,7.99,0.0,-4096
CoreCLR,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",12.21,11.89,0.0,-4096
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",7.55,7.46,0.0,7068120
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",12.79,12.48,0.0,7068120
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",7.69,7.44,0.0,7083272
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",31.25,30.40,112.9,7083272
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",7.80,7.67,0.0,7083272
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",11.84,11.56,0.0,7083272
CoreCLR,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",3.94,3.84,0.0,2955872
CoreCLR,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",9.28,8.88,0.0,2955872
CoreCLR,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",10.93,10.59,0.0,2955872
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",35.79,33.69,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",75.12,73.01,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.07,56.93,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",40.05,38.41,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",33.15,30.76,220.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",74.09,68.43,483.5,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",47.48,46.17,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",107.48,105.91,0.0,9769752
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",139.65,132.96,0.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",271.38,249.95,0.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",298.07,286.01,0.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",294.12,273.03,0.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",172.80,163.66,544.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",336.68,310.05,968.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",198.28,185.57,464.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",382.24,363.29,1056.0,10193964
```

### 6. Thread affinity after background work (simulated Unity main thread)

`source.Map(...).Tap(updateUi)`, started on the main thread: how many of 20 runs executed the `Tap` lambda off the main thread.

| The source completes on a worker thread through | Library and setting | Lambda ran off the main thread |
|---|---|---:|
| `Task.Run(...)` | CFE 3.7.0 on Task, default (`DefaultConfigureAwait = false`) | 20 / 20 |
| `Task.Run(...)` | CFE 3.7.0 on Task, `Result.Configuration.DefaultConfigureAwait = true` | 0 / 20 |
| `Task.Run(...).AsUniTask()` | NOPE 1.4.1 on UniTask | 0 / 20 |
| `TaskCompletionSource.TrySetResult` on a pool thread | CFE 3.7.0 on Task, default (`DefaultConfigureAwait = false`) | 20 / 20 |
| `TaskCompletionSource.TrySetResult` on a pool thread | CFE 3.7.0 on Task, `Result.Configuration.DefaultConfigureAwait = true` | 0 / 20 |
| `UniTaskCompletionSource.TrySetResult` on a pool thread | NOPE 1.4.1 on UniTask | 20 / 20 |
| a step that does `await UniTask.SwitchToThreadPool()` | NOPE 1.4.1 on UniTask | 20 / 20 |
