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
| mixed 70/30 | baseline: hand-written async UniTask | 45.3 | 42.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 66.5 | 63.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 81.5 | 76.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 59.3 | 53.9 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 66.9 | 62.3 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 78.3 | 72.7 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 67.7 | 62.5 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 67.5 | 62.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 67.6 | 63.9 | 0 | ok |
| mixed 70/30 | D: prototype again | 82.6 | 75.9 | 0 | ok |
| mixed 70/30 | D: baseline again | 45.6 | 43.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 784.7 | 754.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1725.5 | 1670.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1079.1 | 1023.1 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2687.0 | 2591.4 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 275.7 | 260.5 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 520.0 | 491.3 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 529.9 | 509.9 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 520.2 | 496.9 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1497.2 | 1458.4 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2631.3 | 2575.1 | 0 | ok |
| all succeed | baseline: hand-written async Task | 906.5 | 860.2 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1581.3 | 1518.6 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",45.33,42.61,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",66.52,63.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",81.52,76.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",59.33,53.93,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",66.88,62.26,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",78.28,72.71,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",67.66,62.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",67.49,62.57,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",67.63,63.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",82.59,75.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",45.56,43.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",784.73,754.85,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1725.51,1670.64,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1079.12,1023.08,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2686.97,2591.45,707.5,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",275.70,260.48,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",519.96,491.35,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",529.91,509.89,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",520.17,496.94,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1497.20,1458.41,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2631.25,2575.10,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",906.48,860.17,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1581.34,1518.60,2658.5,10193964
```
