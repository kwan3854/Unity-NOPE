## Unity 7000.0.0a23 player, IL2CPP

- Round: 2 (NOPE 1.4.1, `develop` at `022f845`, harness at `a7a4805`)
- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: .NET 10.0.10-dev
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 11.6 | 10.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 121.2 | 89.2 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 130.6 | 97.2 | 486 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 25.3 | 23.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 29.5 | 26.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 25.9 | 23.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 26.0 | 24.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 34.5 | 32.9 | 0 | ok |
| all succeed | baseline (hand-written) | 8.1 | 7.3 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 23.8 | 21.7 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 33.2 | 30.4 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 5.9 | 5.4 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 17.5 | 15.4 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 23.0 | 21.1 | 0 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 33.5 | 31.0 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 40.3 | 37.5 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 29.6 | 27.2 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 272.5 | 235.9 | 376 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 28.8 | 26.7 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 37.1 | 34.1 | 0 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 8.7 | 7.0 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 22.2 | 20.1 | 0 | ok |
| mixed ids | CFE 3.7.0 | 29.0 | 26.5 | 0 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 43.5 | 41.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 96.8 | 95.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 68.5 | 64.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 63.1 | 59.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 360.8 | 351.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 771.3 | 744.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 134.4 | 103.9 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 264.7 | 227.4 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 68.5 | 65.2 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 142.4 | 134.5 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 221.4 | 214.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 394.1 | 379.8 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 410.8 | 402.2 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 416.5 | 398.4 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 636.4 | 624.3 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1177.5 | 1150.0 | 0 | ok |
| all succeed | baseline: hand-written async Task | 427.8 | 399.8 | 696 | ok |
| all succeed | CFE 3.7.0 on Task | 754.7 | 691.9 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 400.2 | 362.2 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 784.1 | 739.0 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",11.58,10.17,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",121.21,89.15,486.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",130.60,97.23,486.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",25.27,23.47,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",29.49,26.53,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",25.86,23.34,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",26.01,24.77,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",34.47,32.93,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",8.14,7.29,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",23.82,21.69,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",33.24,30.44,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",5.88,5.36,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",17.47,15.44,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",22.96,21.11,0.0,-4096
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",33.48,31.03,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",40.27,37.50,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",29.56,27.22,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",272.51,235.90,375.8,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",28.84,26.72,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",37.14,34.11,0.0,7083272
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",8.67,6.99,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",22.21,20.10,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",28.98,26.49,0.0,2955872
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",43.47,41.31,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",96.83,95.37,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",68.46,64.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",63.15,59.61,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",360.85,351.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",771.25,744.53,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",134.45,103.87,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",264.69,227.43,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",68.51,65.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",142.35,134.46,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",221.40,213.97,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",394.11,379.79,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",410.80,402.25,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",416.53,398.42,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",636.38,624.33,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1177.51,1149.98,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",427.83,399.79,696.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",754.69,691.88,1183.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",400.23,362.17,536.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",784.05,739.01,1206.8,10193964
```
