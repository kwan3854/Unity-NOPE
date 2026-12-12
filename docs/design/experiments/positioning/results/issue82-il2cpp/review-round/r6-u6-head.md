## Unity 6000.0.85f2 player, IL2CPP

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono Unity IL2CPP (Dec 10 2026 06:18:33)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 4. Async pipeline, every step completes synchronously (cache hit) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 45.1 | 41.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 78.6 | 74.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 61.8 | 56.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 76.3 | 69.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 785.0 | 750.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1710.8 | 1654.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1016.0 | 965.0 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2498.7 | 2410.2 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 292.7 | 273.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 503.8 | 477.5 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 503.7 | 483.5 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 526.7 | 501.9 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1471.2 | 1439.8 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2616.9 | 2524.7 | 0 | ok |
| all succeed | baseline: hand-written async Task | 879.4 | 840.4 | 1426 | ok |
| all succeed | CFE 3.7.0 on Task | 1544.0 | 1499.2 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",45.12,41.27,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",78.59,74.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",61.77,56.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",76.33,68.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",785.00,750.13,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1710.82,1654.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1016.05,965.01,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2498.66,2410.23,707.8,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",292.73,273.24,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",503.84,477.51,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",503.73,483.50,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",526.73,501.86,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1471.22,1439.79,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2616.86,2524.66,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",879.41,840.37,1425.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1544.05,1499.22,2658.8,10193964
```
