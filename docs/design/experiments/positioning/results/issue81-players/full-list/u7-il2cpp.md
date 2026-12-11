## Unity 7000.0.0a23 player, IL2CPP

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
| mixed 70/30 | baseline (hand-written) | 11.0 | 10.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 96.8 | 73.0 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 109.3 | 85.2 | 486 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 19.2 | 18.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 22.2 | 19.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 19.6 | 17.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 17.5 | 16.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 20.2 | 18.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 19.5 | 18.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 32.3 | 31.4 | 0 | ok |
| all succeed | baseline (hand-written) | 8.0 | 7.7 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 16.3 | 15.4 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 30.1 | 28.9 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 6.0 | 5.8 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 10.7 | 10.2 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 22.8 | 21.1 | 0 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 24.4 | 23.5 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 38.4 | 37.2 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 21.6 | 20.5 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 247.2 | 217.4 | 376 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 21.7 | 21.2 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 36.5 | 34.0 | 0 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 8.4 | 8.1 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 16.4 | 14.3 | 0 | ok |
| mixed ids | CFE 3.7.0 | 27.6 | 26.3 | 0 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 38.3 | 37.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 59.1 | 56.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 55.8 | 53.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 51.2 | 49.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 339.6 | 317.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 718.0 | 695.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 115.9 | 91.5 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 240.1 | 207.5 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 64.6 | 59.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 135.0 | 127.7 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 207.4 | 192.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 381.2 | 364.0 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 380.7 | 362.6 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 380.8 | 369.5 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 578.6 | 561.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1086.9 | 1055.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 383.9 | 359.7 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 657.8 | 605.5 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 360.3 | 327.9 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 703.8 | 674.3 | 1206 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",11.04,10.62,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",96.78,72.98,486.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",109.31,85.22,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",19.17,18.64,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",22.21,19.36,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",19.63,17.70,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",17.53,16.91,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",20.15,18.71,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",19.51,18.84,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",32.30,31.41,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",8.01,7.72,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",16.32,15.43,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",30.06,28.86,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",6.05,5.77,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",10.70,10.21,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",22.83,21.06,0.0,-4096
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",24.36,23.52,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",38.40,37.17,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",21.55,20.49,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",247.21,217.38,375.5,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",21.73,21.22,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",36.48,33.96,0.0,7083272
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",8.37,8.14,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",16.35,14.34,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",27.56,26.28,0.0,2955872
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.25,36.99,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",59.12,56.38,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",55.79,53.87,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",51.19,49.07,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",339.61,316.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",717.98,695.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",115.88,91.47,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",240.14,207.48,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",64.61,59.73,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",135.02,127.71,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",207.40,192.65,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",381.19,364.01,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",380.68,362.57,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",380.76,369.49,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",578.56,561.00,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1086.93,1055.50,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",383.90,359.67,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",657.79,605.51,1184.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",360.26,327.90,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",703.80,674.35,1206.2,10193964
```
