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
| mixed 70/30 | baseline: hand-written async UniTask | 44.6 | 42.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 77.2 | 73.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 78.0 | 74.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 59.6 | 54.9 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 74.5 | 70.3 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 81.5 | 77.2 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 70.5 | 65.3 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 77.7 | 72.2 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 77.1 | 72.4 | 0 | ok |
| mixed 70/30 | D: prototype again | 81.1 | 74.7 | 0 | ok |
| mixed 70/30 | D: baseline again | 45.5 | 42.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 777.7 | 744.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1755.1 | 1672.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1096.6 | 1006.8 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2681.6 | 2525.5 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 289.8 | 275.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 535.2 | 499.6 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 541.7 | 520.2 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 538.0 | 510.4 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1507.0 | 1435.8 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2693.5 | 2594.7 | 0 | ok |
| all succeed | baseline: hand-written async Task | 922.7 | 879.1 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1588.4 | 1522.9 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",44.65,42.47,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",77.24,73.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",78.04,74.37,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",59.57,54.94,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",74.54,70.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",81.51,77.19,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",70.48,65.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",77.72,72.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",77.09,72.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",81.10,74.70,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",45.54,42.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",777.71,744.29,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1755.14,1672.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1096.62,1006.82,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2681.61,2525.46,707.5,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",289.80,275.00,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",535.18,499.61,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",541.75,520.25,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",538.02,510.36,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1506.99,1435.77,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2693.54,2594.72,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",922.74,879.14,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1588.40,1522.94,2658.5,10193964
```
