## Unity 7000.0.0a23 player, CoreCLR player

- Variant: NOPE + CFE
- Platform: OSXPlayer, Apple M4 Max
- Runtime: .NET 10.0.10-dev
- Allocation probe: GC.GetAllocatedBytesForCurrentThread
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True

### 1. Sync purchase pipeline, enum error (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 2.3 | 2.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 13.3 | 11.6 | 32 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 15.1 | 13.4 | 32 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 11.3 | 9.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 7.2 | 6.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 13.4 | 11.5 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.5 | 13.7 | 0 | ok |
| all succeed | baseline (hand-written) | 2.9 | 2.3 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 10.0 | 9.5 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 13.8 | 11.4 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 3.4 | 3.2 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 8.0 | 7.1 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 10.8 | 8.9 | 0 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 8.3 | 6.7 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 11.4 | 10.1 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 7.3 | 6.6 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 26.6 | 24.7 | 113 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 8.1 | 7.2 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 10.3 | 9.2 | 0 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 4.6 | 4.0 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 5.0 | 4.0 | 0 | ok |
| mixed ids | CFE 3.7.0 | 6.6 | 5.6 | 0 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 39.9 | 37.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 63.2 | 60.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 39.4 | 36.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 35.4 | 29.6 | 220 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 78.8 | 61.7 | 484 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 44.0 | 41.0 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 85.1 | 83.0 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 131.5 | 123.8 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 256.7 | 243.1 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 265.8 | 254.1 | 0 | ok |
| all succeed | baseline: hand-written async Task | 237.9 | 229.8 | 544 | ok |
| all succeed | CFE 3.7.0 on Task | 405.0 | 380.4 | 968 | ok |
| all succeed | baseline: hand-written async ValueTask | 250.4 | 228.0 | 464 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 457.3 | 423.4 | 1056 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",2.32,2.02,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",13.32,11.63,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",15.13,13.37,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",11.25,9.88,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",7.22,6.19,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",13.40,11.52,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",15.51,13.66,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",2.88,2.35,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",9.99,9.48,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",13.80,11.44,0.0,10193964
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",3.39,3.20,0.0,-4096
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",7.97,7.07,0.0,-4096
CoreCLR player,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",10.85,8.87,0.0,-4096
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",8.30,6.73,0.0,7068120
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",11.38,10.13,0.0,7068120
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",7.34,6.57,0.0,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",26.56,24.72,112.9,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",8.09,7.21,0.0,7083272
CoreCLR player,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",10.28,9.24,0.0,7083272
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",4.59,4.04,0.0,2955872
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",5.03,3.97,0.0,2955872
CoreCLR player,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",6.57,5.63,0.0,2955872
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.92,37.93,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",63.18,60.77,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",39.38,36.51,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",35.35,29.59,220.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",78.75,61.74,483.5,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",43.96,40.99,0.0,9769752
CoreCLR player,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",85.09,83.02,0.0,9769752
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",131.46,123.77,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",256.67,243.08,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",265.84,254.08,0.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",237.94,229.80,544.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",405.00,380.42,968.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",250.38,228.01,464.0,10193964
CoreCLR player,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",457.30,423.45,1056.0,10193964
```
