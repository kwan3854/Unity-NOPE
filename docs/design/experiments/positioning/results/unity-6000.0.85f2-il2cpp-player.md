## Unity 6000.0.85f2 player, IL2CPP

- Variant: NOPE + CFE
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono Unity IL2CPP (Dec  8 2026 19:31:45)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True

### 1. Sync purchase pipeline, enum error (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 14.7 | 13.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 115.0 | 105.5 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 146.5 | 134.2 | 514 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 30.4 | 27.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 30.5 | 28.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 30.1 | 27.9 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 60.0 | 55.0 | 28 | ok |
| all succeed | baseline (hand-written) | 8.2 | 7.7 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 26.2 | 25.2 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 43.8 | 42.6 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 5.1 | 4.9 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 19.0 | 17.0 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 66.2 | 60.4 | 95 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 39.5 | 37.6 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 48.9 | 46.6 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 33.8 | 32.4 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 451.0 | 395.0 | 404 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 33.6 | 32.1 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 57.9 | 55.2 | 28 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 9.4 | 8.1 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 23.9 | 21.5 | 0 | ok |
| mixed ids | CFE 3.7.0 | 39.1 | 37.7 | 15 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 48.6 | 43.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 102.4 | 95.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 65.9 | 62.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1011.2 | 938.5 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2488.2 | 2369.8 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 288.4 | 269.4 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 499.2 | 477.9 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 509.7 | 484.4 | 0 | ok |
| all succeed | baseline: hand-written async Task | 918.4 | 839.7 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1601.2 | 1487.0 | 2658 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",14.65,13.05,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",114.98,105.55,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",146.54,134.17,514.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",30.38,27.55,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",30.51,28.83,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",30.15,27.95,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",59.95,55.04,27.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",8.17,7.65,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",26.18,25.16,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",43.76,42.57,0.0,10193964
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",5.10,4.88,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",18.97,16.97,0.0,-4096
IL2CPP,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",66.24,60.44,95.3,-4096
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",39.48,37.61,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",48.86,46.64,0.0,7068120
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",33.82,32.37,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",450.98,395.00,403.5,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",33.55,32.12,0.0,7083272
IL2CPP,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",57.95,55.17,27.5,7083272
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",9.40,8.12,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",23.94,21.53,0.0,2955872
IL2CPP,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",39.12,37.66,15.3,2955872
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",48.64,43.39,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",102.39,95.01,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",65.91,62.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1011.18,938.51,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2488.20,2369.78,707.8,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",288.41,269.45,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",499.24,477.92,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",509.74,484.36,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",918.38,839.70,1424.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1601.18,1486.97,2658.0,10193964
```
