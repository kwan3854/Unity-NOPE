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
| mixed 70/30 | baseline: hand-written async UniTask | 46.1 | 41.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 82.4 | 75.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 62.0 | 58.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 72.6 | 67.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 78.7 | 71.5 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 68.5 | 64.8 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 69.5 | 65.8 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 78.7 | 74.1 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 80.8 | 75.2 | 0 | ok |
| mixed 70/30 | D: prototype again | 61.0 | 57.3 | 0 | ok |
| mixed 70/30 | D: baseline again | 45.4 | 42.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 766.8 | 732.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1705.7 | 1666.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1144.2 | 1099.9 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2867.6 | 2749.9 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.08,41.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",82.39,75.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",62.05,58.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",72.61,67.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",78.66,71.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",68.46,64.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",69.53,65.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",78.74,74.14,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",80.84,75.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",60.98,57.28,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",45.40,42.74,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",766.83,731.99,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1705.67,1666.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1144.21,1099.87,332.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2867.63,2749.91,708.0,9769752
```
