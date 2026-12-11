## Unity 6000.0.85f2 player, Mono player

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono 6.13.0 (explicit/31fc4219)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 18.1 | 16.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 365.1 | 317.3 | 484 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 416.2 | 396.8 | 512 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 59.4 | 54.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 65.5 | 63.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 63.4 | 60.1 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 55.4 | 53.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 65.5 | 60.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 55.1 | 53.1 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 101.0 | 92.3 | 27 | ok |
| all succeed | baseline (hand-written) | 15.8 | 15.1 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 54.2 | 52.4 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 75.8 | 74.2 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 7.8 | 7.0 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 31.3 | 29.2 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 121.0 | 108.2 | 95 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 120.0 | 115.1 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 222.9 | 211.0 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 66.7 | 62.8 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 686.7 | 621.2 | 478 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 64.8 | 63.2 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 127.9 | 121.4 | 27 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 17.6 | 15.9 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 45.3 | 43.9 | 0 | ok |
| mixed ids | CFE 3.7.0 | 76.8 | 69.6 | 15 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 124.2 | 118.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 187.5 | 180.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 175.4 | 170.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 168.3 | 163.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 1191.1 | 1136.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 2624.3 | 2537.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 467.2 | 417.5 | 284 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 1023.4 | 986.5 | 627 | ok |

### 5. Async pipeline, two real suspensions per operation (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 656.8 | 630.9 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 1266.4 | 1204.6 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 1251.0 | 1207.1 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 1239.3 | 1185.9 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 2113.0 | 2032.8 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 3907.8 | 3766.9 | 0 | ok |
| all succeed | baseline: hand-written async Task | 2248.9 | 2084.7 | 1405 | ok |
| all succeed | CFE 3.7.0 on Task | 4100.2 | 3932.0 | 2606 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.13,16.02,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",365.07,317.27,484.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",416.20,396.80,511.5,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",59.38,54.60,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",65.53,63.42,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",63.43,60.14,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",55.44,53.71,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",65.50,60.54,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",55.10,53.13,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",101.00,92.28,27.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",15.76,15.07,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",54.22,52.40,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",75.76,74.24,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",7.83,7.00,0.0,-4096
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",31.27,29.22,0.0,-4096
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",121.01,108.21,95.0,-4096
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",119.99,115.14,0.0,7068120
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",222.94,211.02,0.0,7068120
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",66.66,62.76,0.0,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",686.72,621.23,478.0,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",64.79,63.21,0.0,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",127.87,121.41,27.3,7083272
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",17.62,15.89,0.0,2955872
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",45.33,43.88,0.0,2955872
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",76.79,69.60,15.0,2955872
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",124.20,118.52,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",187.53,180.04,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",175.39,170.81,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",168.29,163.91,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",1191.13,1136.81,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",2624.28,2537.39,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",467.20,417.52,283.5,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",1023.41,986.53,626.8,9769752
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",656.81,630.90,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",1266.41,1204.60,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",1250.99,1207.13,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",1239.32,1185.93,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",2113.04,2032.79,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",3907.77,3766.89,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",2248.86,2084.67,1405.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",4100.20,3931.98,2606.3,10193964
```
