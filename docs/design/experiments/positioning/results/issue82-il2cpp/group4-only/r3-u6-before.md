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
| mixed 70/30 | baseline: hand-written async UniTask | 46.9 | 43.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 80.4 | 78.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 62.7 | 59.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 59.3 | 56.6 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 76.5 | 74.3 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 69.4 | 66.1 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 71.2 | 68.5 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 80.4 | 75.8 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 80.8 | 77.6 | 0 | ok |
| mixed 70/30 | D: prototype again | 63.1 | 61.7 | 0 | ok |
| mixed 70/30 | D: baseline again | 47.1 | 46.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 780.7 | 751.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1701.4 | 1646.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1136.9 | 1104.5 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2793.4 | 2706.7 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.92,43.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",80.39,78.13,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",62.70,59.56,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",59.34,56.64,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",76.46,74.28,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",69.35,66.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",71.19,68.45,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",80.40,75.85,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",80.85,77.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",63.09,61.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",47.08,46.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",780.65,751.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1701.39,1646.29,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1136.94,1104.46,332.3,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2793.37,2706.68,708.3,9769752
```
