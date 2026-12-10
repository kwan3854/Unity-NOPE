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
| mixed 70/30 | baseline: hand-written async UniTask | 50.8 | 46.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 90.9 | 83.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 70.6 | 63.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 84.9 | 78.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 880.0 | 836.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1914.8 | 1835.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1186.0 | 1103.6 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2891.5 | 2752.3 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 375.9 | 357.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 678.9 | 637.8 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 686.3 | 624.9 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 712.1 | 656.8 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1666.0 | 1565.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2973.1 | 2800.8 | 0 | ok |
| all succeed | baseline: hand-written async Task | 1039.8 | 988.0 | 1426 | ok |
| all succeed | CFE 3.7.0 on Task | 1819.0 | 1710.1 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",50.81,46.81,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",90.89,83.21,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",70.57,63.25,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",84.88,78.05,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",880.05,836.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1914.85,1835.53,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1185.99,1103.58,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2891.46,2752.31,707.8,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",375.86,357.70,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",678.94,637.75,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",686.25,624.93,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",712.06,656.84,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1666.01,1565.00,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2973.07,2800.78,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",1039.76,988.01,1425.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1818.96,1710.14,2658.8,10193964
```
