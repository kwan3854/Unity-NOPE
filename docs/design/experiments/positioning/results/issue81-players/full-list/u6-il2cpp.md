## Unity 6000.0.85f2 player, IL2CPP

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono Unity IL2CPP (Dec 10 2026 06:18:33)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 14.2 | 13.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 104.3 | 79.2 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 142.7 | 116.7 | 514 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 22.9 | 21.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 24.9 | 22.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 26.0 | 21.3 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 21.4 | 19.8 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 22.2 | 19.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 21.7 | 19.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 57.2 | 54.0 | 28 | ok |
| all succeed | baseline (hand-written) | 9.3 | 7.9 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 19.4 | 18.7 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 43.8 | 42.4 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 5.5 | 5.0 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 10.5 | 8.6 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 63.5 | 57.9 | 95 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 27.3 | 26.3 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 48.4 | 46.8 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 25.0 | 20.2 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 439.0 | 401.2 | 404 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 25.1 | 24.5 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 57.6 | 53.8 | 28 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 9.4 | 9.2 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 17.8 | 15.7 | 0 | ok |
| mixed ids | CFE 3.7.0 | 38.9 | 37.7 | 15 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 42.6 | 41.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 65.8 | 61.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 59.8 | 56.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 56.0 | 53.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 756.4 | 724.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1687.1 | 1601.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 985.6 | 930.7 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2463.2 | 2377.5 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 265.9 | 250.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 505.0 | 485.2 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 487.2 | 463.6 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 486.0 | 470.6 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1456.6 | 1375.8 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2601.2 | 2487.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 853.1 | 816.3 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1523.3 | 1468.6 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",14.20,13.25,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",104.35,79.21,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",142.75,116.67,514.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",22.88,21.88,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",24.87,22.68,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",26.00,21.28,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",21.36,19.82,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",22.24,19.36,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",21.68,19.66,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",57.24,53.97,27.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",9.31,7.93,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",19.40,18.69,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",43.84,42.38,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",5.46,4.96,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",10.50,8.63,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",63.45,57.86,95.3,-4096
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",27.30,26.31,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",48.40,46.80,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",25.00,20.25,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",438.95,401.24,403.5,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",25.14,24.54,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",57.56,53.82,27.5,7083272
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",9.44,9.16,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",17.79,15.72,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",38.94,37.69,15.3,2955872
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",42.56,40.99,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",65.84,61.43,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",59.81,56.09,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",56.04,53.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",756.38,724.21,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1687.14,1600.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",985.62,930.68,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2463.20,2377.52,708.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",265.86,250.70,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",504.97,485.25,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",487.17,463.60,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",485.99,470.65,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1456.63,1375.78,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2601.15,2487.48,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",853.06,816.26,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1523.32,1468.55,2658.5,10193964
```
