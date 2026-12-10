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
| mixed 70/30 | baseline: hand-written async UniTask | 45.6 | 43.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 82.6 | 75.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 64.9 | 60.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 74.1 | 68.3 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 79.3 | 73.5 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 67.3 | 63.2 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 69.5 | 64.8 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 82.0 | 74.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 81.1 | 75.5 | 0 | ok |
| mixed 70/30 | D: prototype again | 62.4 | 57.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 46.4 | 42.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 790.1 | 752.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1765.6 | 1674.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1178.1 | 1087.5 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2883.0 | 2748.7 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",45.56,43.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",82.65,75.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",64.94,60.69,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",74.05,68.26,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",79.30,73.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",67.28,63.16,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",69.53,64.79,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",81.97,74.60,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",81.07,75.52,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",62.40,56.96,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",46.44,42.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",790.14,752.04,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1765.59,1674.43,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1178.05,1087.49,332.3,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2883.00,2748.71,708.3,9769752
```
