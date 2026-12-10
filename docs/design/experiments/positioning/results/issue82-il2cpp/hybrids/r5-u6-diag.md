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
| mixed 70/30 | baseline: hand-written async UniTask | 44.6 | 41.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 79.8 | 75.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 61.4 | 56.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 70.5 | 67.9 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 75.5 | 71.7 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 66.7 | 63.0 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 69.1 | 64.2 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 77.3 | 74.7 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 77.8 | 75.1 | 0 | ok |
| mixed 70/30 | D: prototype again | 61.6 | 56.8 | 0 | ok |
| mixed 70/30 | D: baseline again | 43.8 | 41.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 763.3 | 733.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1697.3 | 1644.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1133.1 | 1098.9 | 333 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2787.0 | 2728.1 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",44.56,41.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",79.76,75.65,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",61.42,56.73,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",70.48,67.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",75.55,71.74,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",66.67,62.99,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",69.09,64.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",77.33,74.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",77.77,75.14,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",61.55,56.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",43.82,41.75,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",763.34,733.28,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1697.30,1644.39,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1133.08,1098.90,332.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2787.04,2728.09,708.3,9769752
```
