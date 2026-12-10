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
| mixed 70/30 | baseline: hand-written async UniTask | 45.9 | 42.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 67.5 | 62.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 82.6 | 75.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 58.9 | 54.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 67.3 | 64.1 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 79.7 | 72.5 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 67.0 | 64.3 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 67.0 | 61.8 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 66.0 | 61.4 | 0 | ok |
| mixed 70/30 | D: prototype again | 79.7 | 74.9 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.5 | 41.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 787.8 | 760.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1741.4 | 1683.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1089.7 | 1038.5 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2664.8 | 2579.1 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 275.0 | 264.9 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 517.7 | 502.3 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 533.2 | 521.5 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 518.9 | 502.7 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1488.5 | 1435.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2632.4 | 2563.4 | 0 | ok |
| all succeed | baseline: hand-written async Task | 897.9 | 862.1 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1577.9 | 1516.6 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",45.89,42.53,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",67.47,62.51,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",82.59,75.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",58.95,54.07,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",67.33,64.14,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",79.75,72.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",67.01,64.32,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",67.03,61.84,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",65.96,61.38,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",79.74,74.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.50,41.95,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",787.82,760.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1741.44,1683.39,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1089.70,1038.47,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2664.83,2579.11,707.8,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",274.95,264.86,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",517.75,502.27,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",533.23,521.49,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",518.95,502.72,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1488.48,1435.63,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2632.36,2563.43,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",897.88,862.14,1425.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1577.91,1516.62,2658.5,10193964
```
