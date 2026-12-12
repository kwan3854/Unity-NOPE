## Unity 7000.0.0a23 player, CoreCLR player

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
| mixed 70/30 | baseline (hand-written) | 2.3 | 2.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 12.9 | 11.7 | 32 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 14.9 | 12.9 | 32 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 11.1 | 10.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 11.3 | 9.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 5.8 | 5.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 11.0 | 9.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 11.1 | 9.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 13.0 | 11.0 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.0 | 13.6 | 0 | ok |
| all succeed | baseline (hand-written) | 2.7 | 2.2 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 10.5 | 10.3 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 12.8 | 12.4 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 3.6 | 3.5 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 7.9 | 7.6 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 9.9 | 9.7 | 0 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 7.6 | 7.5 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 11.2 | 10.1 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 8.0 | 7.0 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 25.2 | 24.4 | 113 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 7.8 | 7.1 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 10.2 | 9.8 | 0 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 4.6 | 4.2 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 5.0 | 3.9 | 0 | ok |
| mixed ids | CFE 3.7.0 | 6.8 | 5.8 | 0 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 32.5 | 31.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 55.5 | 53.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 50.8 | 47.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 37.6 | 36.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 635.7 | 622.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1390.6 | 1359.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 34.3 | 27.7 | 220 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 74.1 | 59.0 | 484 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 43.1 | 40.6 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 89.7 | 87.1 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 120.9 | 113.5 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 240.7 | 227.4 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 256.8 | 245.3 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 255.1 | 241.9 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1321.4 | 1282.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2324.2 | 2241.3 | 0 | ok |
| all succeed | baseline: hand-written async Task | 169.3 | 156.2 | 544 | ok |
| all succeed | CFE 3.7.0 on Task | 299.5 | 280.0 | 968 | ok |
| all succeed | baseline: hand-written async ValueTask | 181.7 | 164.7 | 464 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 351.9 | 326.1 | 1056 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",2.32,2.09,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",12.90,11.71,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",14.90,12.89,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",11.08,10.04,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",11.31,9.53,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",5.81,5.62,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",11.05,9.74,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",11.10,9.76,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",13.00,10.96,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",14.98,13.56,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",2.74,2.23,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",10.52,10.26,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",12.81,12.36,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",3.58,3.51,0.0,-4096
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",7.93,7.63,0.0,-4096
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",9.91,9.71,0.0,-4096
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",7.64,7.48,0.0,7068120
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",11.21,10.07,0.0,7068120
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",7.96,7.05,0.0,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",25.19,24.44,112.9,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",7.77,7.13,0.0,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",10.19,9.80,0.0,7083272
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",4.59,4.20,0.0,2955872
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",5.01,3.93,0.0,2955872
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",6.77,5.79,0.0,2955872
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",32.54,31.33,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",55.50,53.13,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",50.80,47.11,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",37.57,36.24,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",635.71,622.49,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1390.57,1359.31,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",34.30,27.69,220.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",74.07,58.99,483.5,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",43.14,40.60,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",89.71,87.13,0.0,9769752
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",120.95,113.48,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",240.67,227.37,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",256.83,245.28,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",255.12,241.85,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1321.40,1282.58,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2324.19,2241.35,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",169.31,156.18,544.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",299.53,279.95,968.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",181.68,164.74,464.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",351.94,326.14,1056.0,10193964
```
