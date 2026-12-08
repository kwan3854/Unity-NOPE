## Unity 6000.0.85f2 player, Mono player

- Variant: NOPE + CFE
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono 6.13.0 (explicit/31fc4219)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True

### 1. Sync purchase pipeline, enum error (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 18.4 | 16.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 470.9 | 419.7 | 485 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 467.8 | 405.9 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 79.2 | 71.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 82.3 | 75.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 78.7 | 71.0 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 120.5 | 102.2 | 27 | ok |
| all succeed | baseline (hand-written) | 14.8 | 14.1 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 70.6 | 65.0 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 83.9 | 80.8 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 7.6 | 7.1 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 47.5 | 45.4 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 153.3 | 122.0 | 95 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 187.8 | 180.1 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 237.9 | 229.3 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 109.7 | 106.2 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 775.9 | 681.9 | 478 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 108.1 | 105.5 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 146.7 | 135.0 | 27 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 18.3 | 15.1 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 67.3 | 65.5 | 0 | ok |
| mixed ids | CFE 3.7.0 | 91.8 | 76.4 | 15 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 141.3 | 134.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 326.5 | 309.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 212.4 | 208.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 530.7 | 493.1 | 283 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 1161.3 | 1112.9 | 627 | ok |

### 5. Async pipeline, two real suspensions per operation (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 716.5 | 702.5 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 1319.3 | 1286.0 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 1371.2 | 1345.0 | 0 | ok |
| all succeed | baseline: hand-written async Task | 2714.5 | 2315.2 | 1407 | ok |
| all succeed | CFE 3.7.0 on Task | 4657.2 | 4154.2 | 2607 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.43,16.07,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",470.92,419.67,485.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",467.76,405.94,512.8,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",79.16,71.63,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",82.26,75.50,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",78.73,70.98,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",120.51,102.17,27.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",14.83,14.11,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",70.59,65.04,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",83.87,80.80,0.0,10193964
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",7.62,7.07,0.0,-4096
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",47.55,45.36,0.0,-4096
Mono player,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",153.28,122.03,95.0,-4096
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",187.81,180.11,0.0,7068120
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",237.90,229.35,0.0,7068120
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",109.70,106.19,0.0,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",775.90,681.92,478.3,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",108.08,105.51,0.0,7083272
Mono player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",146.67,134.97,27.3,7083272
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",18.27,15.13,0.0,2955872
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",67.31,65.53,0.0,2955872
Mono player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",91.84,76.41,15.0,2955872
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",141.30,134.14,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",326.46,309.09,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",212.38,208.89,0.0,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",530.74,493.10,283.3,9769752
Mono player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",1161.30,1112.93,626.8,9769752
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",716.48,702.50,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",1319.27,1286.03,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",1371.19,1345.04,0.0,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",2714.52,2315.17,1407.3,10193964
Mono player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",4657.22,4154.24,2607.3,10193964
```
