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
| mixed 70/30 | baseline: hand-written async UniTask | 45.1 | 42.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 79.9 | 75.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 61.0 | 56.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 70.4 | 66.6 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 75.1 | 71.4 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 66.6 | 62.3 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 69.7 | 65.0 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 78.7 | 74.9 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 80.8 | 75.9 | 0 | ok |
| mixed 70/30 | D: prototype again | 61.0 | 57.1 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.4 | 42.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 773.5 | 742.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1715.9 | 1656.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1133.8 | 1078.9 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2785.1 | 2709.5 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",45.13,42.13,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",79.91,75.03,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",60.97,56.16,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",70.42,66.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",75.15,71.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",66.64,62.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",69.72,64.97,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",78.66,74.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",80.81,75.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",61.02,57.06,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.41,41.97,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",773.52,741.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1715.92,1656.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1133.81,1078.87,332.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2785.13,2709.46,708.0,9769752
```
