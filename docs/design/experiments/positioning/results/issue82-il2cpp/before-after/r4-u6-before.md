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
| mixed 70/30 | baseline: hand-written async UniTask | 46.1 | 42.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 77.5 | 74.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 78.8 | 74.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 58.7 | 56.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 74.1 | 69.8 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 81.7 | 77.4 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 70.3 | 64.5 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 78.8 | 74.0 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 78.7 | 74.1 | 0 | ok |
| mixed 70/30 | D: prototype again | 80.0 | 75.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.9 | 42.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 765.9 | 744.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1692.8 | 1653.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1057.6 | 997.0 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2596.7 | 2510.9 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 278.1 | 264.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 522.2 | 497.0 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 534.1 | 514.8 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 520.3 | 492.9 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1485.2 | 1429.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2614.6 | 2503.6 | 0 | ok |
| all succeed | baseline: hand-written async Task | 898.8 | 853.7 | 1426 | ok |
| all succeed | CFE 3.7.0 on Task | 1592.8 | 1502.4 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.08,42.65,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",77.52,74.14,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",78.83,74.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",58.70,56.05,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",74.07,69.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",81.70,77.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",70.35,64.51,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",78.84,74.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",78.72,74.07,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",79.99,75.01,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.88,42.57,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",765.90,744.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1692.82,1653.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1057.63,997.05,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2596.67,2510.88,707.8,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",278.09,264.24,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",522.24,497.02,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",534.15,514.79,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",520.32,492.86,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1485.19,1429.67,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2614.58,2503.64,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",898.77,853.67,1425.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1592.76,1502.40,2658.8,10193964
```
