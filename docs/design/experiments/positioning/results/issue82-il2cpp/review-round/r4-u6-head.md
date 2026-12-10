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
| mixed 70/30 | baseline: hand-written async UniTask | 46.7 | 42.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 82.9 | 80.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 62.5 | 59.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 76.9 | 73.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 799.7 | 761.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1740.9 | 1671.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1039.0 | 988.5 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2607.0 | 2450.2 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 290.1 | 282.3 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 512.2 | 503.4 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 511.6 | 502.8 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 537.9 | 530.3 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1504.8 | 1446.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2662.0 | 2542.6 | 0 | ok |
| all succeed | baseline: hand-written async Task | 914.6 | 875.8 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1656.1 | 1529.6 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.70,42.26,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",82.89,80.31,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",62.54,59.55,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",76.89,73.32,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",799.67,761.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1740.91,1671.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1039.04,988.54,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2607.04,2450.18,708.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",290.06,282.31,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",512.23,503.37,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",511.58,502.77,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",537.90,530.33,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1504.81,1446.72,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2661.99,2542.56,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",914.62,875.84,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1656.06,1529.57,2658.5,10193964
```
