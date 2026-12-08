## Unity 6000.0.85f2 player, Mono player

- Round: 2 (NOPE 1.4.1, `develop` at `022f845`, harness at `a7a4805`)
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
| mixed 70/30 | baseline (hand-written) | 18.0 | 15.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 452.1 | 400.0 | 484 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 478.5 | 408.2 | 511 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 80.1 | 75.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 92.9 | 88.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 82.1 | 79.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 77.3 | 73.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 113.8 | 99.1 | 27 | ok |
| all succeed | baseline (hand-written) | 15.4 | 14.3 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 73.8 | 68.8 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 83.8 | 80.7 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 8.1 | 7.1 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 48.0 | 45.9 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 144.6 | 119.3 | 95 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 184.8 | 178.8 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 229.6 | 223.9 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 109.3 | 105.7 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 782.5 | 730.3 | 478 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 108.8 | 105.7 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 148.9 | 129.5 | 27 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 17.4 | 15.1 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 66.0 | 62.3 | 0 | ok |
| mixed ids | CFE 3.7.0 | 90.6 | 80.0 | 15 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 142.1 | 136.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 330.3 | 321.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 223.3 | 216.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 216.1 | 210.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 1279.8 | 1254.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 2817.7 | 2738.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 522.5 | 485.5 | 283 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 1140.0 | 1085.8 | 627 | ok |

### 5. Async pipeline, two real suspensions per operation (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 713.8 | 697.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 1313.9 | 1300.1 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 1365.2 | 1338.2 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 1367.5 | 1341.5 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 2212.2 | 2161.5 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 4072.8 | 3999.9 | 0 | ok |
| all succeed | baseline: hand-written async Task | 2513.8 | 2331.9 | 1405 | ok |
| all succeed | CFE 3.7.0 on Task | 4475.3 | 4236.3 | 2607 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.02,15.84,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",452.08,400.04,483.5,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",478.53,408.16,511.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",80.07,75.78,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",92.92,88.27,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",82.09,79.41,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",77.29,73.67,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",113.85,99.07,27.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",15.39,14.31,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",73.80,68.77,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",83.78,80.71,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",8.12,7.08,0.0,-4096
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",48.02,45.94,0.0,-4096
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",144.63,119.27,94.8,-4096
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",184.80,178.83,0.0,7068120
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",229.60,223.85,0.0,7068120
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",109.31,105.75,0.0,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",782.46,730.32,478.0,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",108.76,105.69,0.0,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",148.87,129.52,27.0,7083272
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",17.44,15.10,0.0,2955872
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",65.97,62.30,0.0,2955872
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",90.58,80.00,14.8,2955872
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",142.13,136.27,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",330.27,321.75,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",223.31,216.50,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",216.13,210.60,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",1279.79,1254.28,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",2817.75,2738.45,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",522.49,485.46,283.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",1139.99,1085.80,626.5,9769752
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",713.79,697.58,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",1313.87,1300.10,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",1365.16,1338.16,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",1367.50,1341.52,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",2212.16,2161.53,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",4072.81,3999.93,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",2513.81,2331.87,1405.3,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",4475.26,4236.33,2606.8,10193964
```
