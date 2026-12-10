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
| mixed 70/30 | baseline: hand-written async UniTask | 46.8 | 43.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 68.1 | 65.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 85.6 | 82.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 59.1 | 55.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 68.0 | 61.3 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 81.1 | 78.4 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 67.3 | 64.9 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 68.0 | 66.1 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 68.2 | 64.5 | 0 | ok |
| mixed 70/30 | D: prototype again | 84.7 | 82.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 46.6 | 44.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 805.0 | 779.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1763.6 | 1715.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1132.6 | 1051.6 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2759.9 | 2616.1 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 284.9 | 277.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 533.4 | 511.9 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 548.6 | 528.1 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 536.5 | 518.4 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1524.8 | 1482.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2688.9 | 2593.4 | 0 | ok |
| all succeed | baseline: hand-written async Task | 923.5 | 891.1 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1620.0 | 1542.0 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.80,43.27,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",68.14,65.77,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",85.59,82.85,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",59.15,55.05,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",67.99,61.27,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",81.07,78.43,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",67.30,64.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",67.99,66.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",68.23,64.51,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",84.66,81.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",46.61,44.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",805.04,779.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1763.58,1715.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1132.56,1051.60,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2759.86,2616.10,707.8,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",284.95,277.12,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",533.40,511.92,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",548.59,528.10,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",536.53,518.38,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1524.84,1482.70,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2688.93,2593.36,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",923.48,891.05,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1619.97,1542.03,2658.8,10193964
```
