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
| mixed 70/30 | baseline: hand-written async UniTask | 44.8 | 42.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 67.1 | 62.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 80.1 | 75.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 57.8 | 54.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 66.4 | 61.6 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 77.1 | 72.4 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 66.5 | 61.5 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 66.2 | 62.2 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 66.1 | 62.2 | 0 | ok |
| mixed 70/30 | D: prototype again | 78.0 | 74.8 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.7 | 41.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 778.9 | 746.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1736.6 | 1665.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1089.7 | 1034.0 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2703.2 | 2583.4 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 276.3 | 263.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 514.9 | 491.9 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 543.1 | 525.6 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 523.6 | 502.2 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1484.0 | 1439.4 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2632.7 | 2574.3 | 0 | ok |
| all succeed | baseline: hand-written async Task | 888.1 | 855.2 | 1426 | ok |
| all succeed | CFE 3.7.0 on Task | 1592.3 | 1510.8 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",44.77,42.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",67.14,62.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",80.05,75.80,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",57.79,54.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",66.38,61.56,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",77.06,72.38,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",66.46,61.52,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",66.19,62.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",66.13,62.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",78.03,74.77,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.67,41.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",778.91,745.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1736.57,1665.19,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1089.69,1034.01,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2703.22,2583.43,708.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",276.31,263.04,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",514.89,491.93,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",543.14,525.61,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",523.64,502.23,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1484.00,1439.38,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2632.71,2574.27,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",888.11,855.19,1425.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1592.28,1510.79,2658.8,10193964
```
