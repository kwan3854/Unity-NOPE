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
| mixed 70/30 | baseline: hand-written async UniTask | 47.0 | 43.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 82.2 | 75.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 85.9 | 76.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 59.8 | 56.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 77.9 | 71.9 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 86.6 | 83.8 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 70.5 | 66.8 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 81.5 | 74.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 82.1 | 74.5 | 0 | ok |
| mixed 70/30 | D: prototype again | 84.6 | 82.5 | 0 | ok |
| mixed 70/30 | D: baseline again | 46.6 | 43.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 791.9 | 744.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1753.2 | 1669.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1063.0 | 1021.4 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2645.4 | 2543.1 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 280.6 | 270.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 522.2 | 506.7 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 538.6 | 522.8 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 524.8 | 506.6 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1513.5 | 1428.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2663.4 | 2594.6 | 0 | ok |
| all succeed | baseline: hand-written async Task | 931.9 | 881.2 | 1426 | ok |
| all succeed | CFE 3.7.0 on Task | 1613.9 | 1552.4 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.97,43.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",82.22,75.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",85.94,76.28,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",59.81,56.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",77.86,71.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",86.62,83.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",70.54,66.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",81.47,74.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",82.12,74.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",84.61,82.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",46.64,43.08,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",791.88,744.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1753.16,1669.84,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1063.00,1021.40,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2645.36,2543.14,708.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",280.61,270.60,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",522.16,506.74,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",538.61,522.83,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",524.82,506.63,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1513.51,1428.01,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2663.42,2594.61,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",931.92,881.24,1425.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1613.89,1552.40,2658.8,10193964
```
