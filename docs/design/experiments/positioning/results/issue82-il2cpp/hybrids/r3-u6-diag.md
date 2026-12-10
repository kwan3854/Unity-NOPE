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
| mixed 70/30 | baseline: hand-written async UniTask | 45.4 | 42.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 79.8 | 75.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 63.0 | 57.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 71.6 | 67.7 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 74.5 | 71.3 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 67.7 | 64.3 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 70.0 | 65.9 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 77.9 | 74.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 80.6 | 75.3 | 0 | ok |
| mixed 70/30 | D: prototype again | 62.5 | 57.9 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.6 | 42.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 776.2 | 739.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1720.9 | 1676.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1136.1 | 1110.2 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2856.1 | 2760.2 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",45.43,42.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",79.75,75.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",63.04,57.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",71.55,67.70,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",74.45,71.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",67.74,64.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",70.04,65.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",77.89,74.55,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",80.61,75.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",62.54,57.86,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.59,42.36,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",776.25,739.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1720.92,1676.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1136.07,1110.16,332.3,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2856.14,2760.22,708.3,9769752
```
