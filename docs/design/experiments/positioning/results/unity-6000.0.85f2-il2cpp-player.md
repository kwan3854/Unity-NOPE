## Unity 6000.0.85f2 player, IL2CPP

- Round: 2 (NOPE 1.4.1, `develop` at `022f845`, harness at `a7a4805`)
- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono Unity IL2CPP (Dec  8 2026 19:31:45)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 12.7 | 11.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 130.4 | 97.6 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 159.9 | 126.7 | 514 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 29.6 | 26.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 31.8 | 29.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 30.9 | 28.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 30.1 | 28.6 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 60.7 | 57.1 | 27 | ok |
| all succeed | baseline (hand-written) | 9.3 | 8.3 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 27.2 | 25.5 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 47.6 | 44.1 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 5.8 | 5.2 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 18.6 | 17.5 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 68.9 | 63.3 | 95 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 41.3 | 37.6 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 50.3 | 48.4 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 33.4 | 32.4 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 491.7 | 440.8 | 404 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 34.7 | 32.5 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 59.8 | 57.1 | 27 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 9.5 | 8.6 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 23.6 | 21.9 | 0 | ok |
| mixed ids | CFE 3.7.0 | 42.2 | 40.1 | 15 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 51.6 | 48.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 110.7 | 106.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 75.2 | 71.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 70.6 | 67.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 815.7 | 798.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1792.8 | 1720.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1045.2 | 993.0 | 331 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2577.3 | 2474.2 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 301.7 | 286.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 534.8 | 506.7 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 575.3 | 529.2 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 577.4 | 522.9 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1554.1 | 1491.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2735.6 | 2653.0 | 0 | ok |
| all succeed | baseline: hand-written async Task | 952.1 | 919.6 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1688.3 | 1618.3 | 2658 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",12.71,11.77,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",130.44,97.58,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",159.88,126.65,513.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",29.63,26.79,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",31.78,29.51,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",30.94,28.27,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",30.05,28.59,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",60.72,57.06,27.3,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",9.30,8.34,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",27.16,25.55,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",47.57,44.11,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",5.82,5.15,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",18.56,17.52,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",68.91,63.27,95.0,-4096
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",41.29,37.64,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",50.32,48.42,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",33.37,32.37,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",491.67,440.81,403.5,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",34.70,32.48,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",59.84,57.12,27.3,7083272
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",9.50,8.64,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",23.55,21.94,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",42.21,40.15,15.0,2955872
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",51.61,48.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",110.72,106.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",75.23,71.81,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",70.65,67.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",815.75,798.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1792.82,1720.85,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1045.17,992.98,331.3,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2577.33,2474.15,707.5,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",301.66,286.11,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",534.81,506.68,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",575.35,529.20,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",577.44,522.91,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1554.09,1491.62,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2735.62,2652.97,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",952.08,919.57,1425.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1688.25,1618.33,2658.3,10193964
```
