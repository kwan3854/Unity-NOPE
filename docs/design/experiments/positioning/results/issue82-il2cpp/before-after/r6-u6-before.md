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
| mixed 70/30 | baseline: hand-written async UniTask | 44.2 | 41.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 75.3 | 73.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 77.2 | 74.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 57.8 | 53.5 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 72.1 | 70.2 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 79.3 | 76.6 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 68.2 | 65.2 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 74.3 | 71.8 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 75.7 | 73.6 | 0 | ok |
| mixed 70/30 | D: prototype again | 77.0 | 74.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.1 | 42.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 758.1 | 726.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1688.1 | 1615.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1038.3 | 981.4 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2576.9 | 2467.2 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 271.5 | 251.4 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 508.4 | 481.0 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 525.7 | 500.7 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 506.3 | 490.1 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1467.4 | 1425.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2589.3 | 2537.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 875.5 | 828.5 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1539.8 | 1489.7 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",44.24,41.80,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",75.26,73.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",77.22,74.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",57.82,53.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",72.06,70.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",79.26,76.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",68.15,65.19,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",74.27,71.84,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",75.67,73.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",77.00,74.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.13,42.16,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",758.13,726.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1688.10,1615.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1038.27,981.37,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2576.87,2467.20,707.5,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",271.47,251.42,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",508.39,481.01,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",525.70,500.68,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",506.29,490.11,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1467.45,1425.71,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2589.33,2537.51,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",875.52,828.55,1425.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1539.83,1489.67,2658.5,10193964
```
