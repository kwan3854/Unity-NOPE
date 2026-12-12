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
| mixed 70/30 | baseline: hand-written async UniTask | 44.9 | 41.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 76.2 | 72.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 61.4 | 56.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 57.3 | 54.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 72.6 | 70.0 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 67.4 | 62.3 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 69.1 | 63.8 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 75.0 | 72.7 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 75.8 | 71.9 | 0 | ok |
| mixed 70/30 | D: prototype again | 60.8 | 57.8 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.4 | 42.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 764.7 | 746.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1687.0 | 1653.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1137.6 | 1113.1 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2780.9 | 2724.9 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",44.95,41.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",76.19,72.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",61.38,56.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",57.34,54.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",72.63,70.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",67.44,62.27,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",69.11,63.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",75.02,72.71,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",75.85,71.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",60.77,57.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.43,42.14,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",764.66,746.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1686.96,1653.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1137.62,1113.13,332.3,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2780.89,2724.85,708.3,9769752
```
