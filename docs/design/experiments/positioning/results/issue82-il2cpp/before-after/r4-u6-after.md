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
| mixed 70/30 | baseline: hand-written async UniTask | 46.1 | 42.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 67.8 | 63.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 81.4 | 75.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 58.6 | 54.3 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 68.1 | 64.0 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 80.5 | 73.8 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 67.3 | 62.3 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 67.7 | 63.7 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 67.1 | 63.1 | 0 | ok |
| mixed 70/30 | D: prototype again | 82.8 | 75.2 | 0 | ok |
| mixed 70/30 | D: baseline again | 46.3 | 43.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 780.5 | 752.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1703.6 | 1680.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1102.0 | 1058.0 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2751.6 | 2601.9 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 279.4 | 266.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 519.3 | 503.6 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 533.5 | 514.6 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 524.4 | 507.0 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1491.9 | 1459.3 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2637.3 | 2543.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 897.3 | 863.1 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1576.6 | 1528.0 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.05,42.31,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",67.83,63.70,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",81.40,75.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",58.56,54.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",68.12,63.97,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",80.55,73.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",67.29,62.35,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",67.74,63.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",67.11,63.09,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",82.81,75.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",46.26,43.41,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",780.51,752.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1703.64,1680.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1102.02,1057.95,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2751.61,2601.89,708.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",279.45,266.73,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",519.26,503.64,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",533.50,514.58,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",524.44,506.97,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1491.89,1459.30,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2637.29,2543.53,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",897.26,863.13,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1576.64,1528.02,2658.8,10193964
```
