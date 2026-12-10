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
| mixed 70/30 | baseline: hand-written async UniTask | 46.2 | 42.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 82.1 | 79.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 62.2 | 59.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 76.4 | 74.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 790.2 | 772.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1731.6 | 1653.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1028.9 | 979.4 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2552.4 | 2476.0 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 287.4 | 282.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 508.6 | 501.8 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 513.0 | 504.9 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 538.0 | 528.6 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1508.5 | 1473.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2685.4 | 2603.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 900.7 | 871.2 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1585.0 | 1520.6 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.15,42.77,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",82.11,79.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",62.24,59.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",76.43,73.99,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",790.18,772.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1731.64,1653.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1028.89,979.39,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2552.44,2476.00,707.5,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",287.40,282.09,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",508.64,501.82,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",513.01,504.92,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",537.95,528.61,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1508.52,1473.04,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2685.36,2603.53,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",900.73,871.19,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1584.96,1520.55,2658.5,10193964
```
