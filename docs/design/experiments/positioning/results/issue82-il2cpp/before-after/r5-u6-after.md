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
| mixed 70/30 | baseline: hand-written async UniTask | 44.2 | 42.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 67.1 | 63.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 82.6 | 75.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 57.8 | 54.8 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 67.4 | 60.9 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 77.4 | 73.6 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 67.2 | 62.0 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 67.6 | 63.2 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 68.1 | 64.5 | 0 | ok |
| mixed 70/30 | D: prototype again | 78.9 | 73.6 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.8 | 42.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 770.1 | 744.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1703.3 | 1655.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1101.9 | 1023.6 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2697.3 | 2602.9 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 275.5 | 260.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 509.8 | 492.9 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 532.5 | 515.2 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 525.3 | 507.4 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1497.2 | 1432.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2643.5 | 2536.4 | 0 | ok |
| all succeed | baseline: hand-written async Task | 909.0 | 839.9 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1586.6 | 1478.6 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",44.21,42.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",67.10,63.47,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",82.60,75.31,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",57.81,54.81,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",67.36,60.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",77.42,73.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",67.16,62.01,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",67.58,63.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",68.08,64.53,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",78.88,73.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.80,42.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",770.10,744.07,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1703.31,1655.26,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1101.90,1023.55,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2697.27,2602.91,707.5,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",275.54,260.08,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",509.80,492.88,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",532.51,515.16,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",525.27,507.37,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1497.17,1432.13,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2643.46,2536.44,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",909.04,839.87,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1586.59,1478.58,2658.5,10193964
```
