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
| mixed 70/30 | baseline: hand-written async UniTask | 44.9 | 42.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 76.0 | 73.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 78.1 | 75.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 58.8 | 55.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 72.3 | 69.8 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 79.8 | 77.2 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 68.7 | 63.5 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 75.1 | 72.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 75.3 | 72.9 | 0 | ok |
| mixed 70/30 | D: prototype again | 77.7 | 74.2 | 0 | ok |
| mixed 70/30 | D: baseline again | 45.0 | 42.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 760.7 | 744.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1697.7 | 1651.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1039.8 | 992.5 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2615.0 | 2480.3 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 272.2 | 260.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 510.6 | 491.6 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 525.3 | 499.2 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 512.9 | 493.9 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1479.5 | 1437.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2607.2 | 2554.2 | 0 | ok |
| all succeed | baseline: hand-written async Task | 888.6 | 846.4 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1560.1 | 1522.3 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",44.87,42.32,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",76.03,73.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",78.15,75.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",58.82,55.07,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",72.31,69.85,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",79.83,77.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",68.74,63.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",75.07,72.60,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",75.26,72.86,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",77.70,74.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.98,42.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",760.73,744.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1697.65,1651.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1039.84,992.50,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2614.97,2480.34,708.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",272.21,259.95,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",510.63,491.64,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",525.28,499.15,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",512.90,493.93,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1479.50,1437.73,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2607.17,2554.22,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",888.62,846.43,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1560.07,1522.31,2658.5,10193964
```
