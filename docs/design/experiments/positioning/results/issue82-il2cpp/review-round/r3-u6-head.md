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
| mixed 70/30 | baseline: hand-written async UniTask | 45.4 | 43.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 80.9 | 78.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 61.8 | 59.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 76.2 | 74.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 805.1 | 785.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1762.6 | 1681.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1078.0 | 991.6 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2649.2 | 2454.3 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 298.4 | 287.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 517.9 | 500.3 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 524.8 | 505.5 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 579.2 | 528.6 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1529.3 | 1455.3 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2710.2 | 2552.8 | 0 | ok |
| all succeed | baseline: hand-written async Task | 939.0 | 879.0 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1624.3 | 1549.6 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",45.36,43.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",80.94,78.87,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",61.76,59.93,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",76.17,74.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",805.06,785.38,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1762.65,1681.44,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1078.00,991.56,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2649.24,2454.34,707.8,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",298.40,286.98,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",517.93,500.27,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",524.82,505.47,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",579.16,528.56,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1529.26,1455.32,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2710.16,2552.77,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",939.04,878.98,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1624.34,1549.65,2658.5,10193964
```
