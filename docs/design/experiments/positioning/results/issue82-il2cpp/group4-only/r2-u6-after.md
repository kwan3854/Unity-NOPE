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
| mixed 70/30 | baseline: hand-written async UniTask | 43.6 | 41.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 64.0 | 61.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.6 | 56.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 55.4 | 52.5 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 64.4 | 61.0 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 59.6 | 56.2 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 65.2 | 58.8 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 64.7 | 60.9 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 65.4 | 60.7 | 0 | ok |
| mixed 70/30 | D: prototype again | 59.3 | 55.2 | 0 | ok |
| mixed 70/30 | D: baseline again | 45.7 | 40.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 755.6 | 726.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1681.5 | 1624.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1131.1 | 1087.5 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2806.6 | 2748.9 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",43.60,41.60,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",64.03,61.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.58,56.13,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",55.43,52.54,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",64.43,61.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",59.59,56.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",65.16,58.80,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",64.75,60.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",65.40,60.74,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",59.30,55.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",45.69,40.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",755.63,726.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1681.55,1623.97,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1131.06,1087.51,332.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2806.64,2748.94,708.3,9769752
```
