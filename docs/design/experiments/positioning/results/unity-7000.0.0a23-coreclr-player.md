## Unity 7000.0.0a23 player, CoreCLR player

- Round: 2 (NOPE 1.4.1, `develop` at `022f845`, harness at `a7a4805`)
- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: .NET 10.0.10-dev
- Allocation probe: GC.GetAllocatedBytesForCurrentThread
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 2.5 | 2.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 13.2 | 11.3 | 32 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 15.3 | 13.2 | 32 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 11.5 | 9.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 11.6 | 10.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 7.6 | 6.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 13.1 | 11.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.4 | 13.9 | 0 | ok |
| all succeed | baseline (hand-written) | 2.9 | 2.4 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 10.9 | 9.7 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 12.5 | 11.6 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 3.7 | 3.2 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 8.1 | 7.1 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 10.5 | 9.1 | 0 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 8.0 | 6.9 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 11.5 | 10.1 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 8.3 | 7.0 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 26.8 | 23.6 | 113 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 8.0 | 7.0 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 10.5 | 9.4 | 0 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 4.2 | 3.5 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 4.6 | 4.0 | 0 | ok |
| mixed ids | CFE 3.7.0 | 6.7 | 5.8 | 0 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 42.3 | 39.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 79.5 | 76.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.3 | 54.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 39.6 | 37.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 669.4 | 632.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1455.6 | 1358.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 32.9 | 28.7 | 220 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 80.0 | 58.5 | 484 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 46.5 | 42.9 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 100.7 | 90.9 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 128.1 | 119.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 253.8 | 242.8 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 275.2 | 261.1 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 280.2 | 262.6 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1365.5 | 1285.9 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2369.3 | 2230.8 | 0 | ok |
| all succeed | baseline: hand-written async Task | 182.9 | 172.1 | 544 | ok |
| all succeed | CFE 3.7.0 on Task | 330.5 | 305.0 | 968 | ok |
| all succeed | baseline: hand-written async ValueTask | 199.2 | 177.0 | 464 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 383.5 | 367.9 | 1056 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",2.48,2.06,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",13.21,11.29,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",15.29,13.23,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",11.48,9.94,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",11.61,10.19,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",7.55,6.42,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",13.12,11.73,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",15.41,13.88,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",2.89,2.43,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",10.91,9.68,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",12.46,11.63,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",3.69,3.21,0.0,-4096
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",8.12,7.11,0.0,-4096
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",10.48,9.09,0.0,-4096
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",7.96,6.95,0.0,7068120
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",11.46,10.09,0.0,7068120
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",8.31,7.04,0.0,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",26.82,23.55,112.9,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",8.02,7.03,0.0,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",10.49,9.42,0.0,7083272
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",4.22,3.52,0.0,2955872
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",4.61,4.00,0.0,2955872
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",6.68,5.82,0.0,2955872
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",42.25,39.07,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",79.47,76.41,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.31,54.66,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",39.58,37.49,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",669.44,632.89,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1455.57,1358.79,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",32.87,28.65,220.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",80.01,58.53,483.5,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",46.49,42.86,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",100.66,90.92,0.0,9769752
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",128.05,119.18,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",253.85,242.83,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",275.23,261.11,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",280.15,262.61,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1365.52,1285.89,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2369.26,2230.84,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",182.95,172.07,544.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",330.54,305.04,968.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",199.24,176.97,464.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",383.48,367.88,1056.0,10193964
```
