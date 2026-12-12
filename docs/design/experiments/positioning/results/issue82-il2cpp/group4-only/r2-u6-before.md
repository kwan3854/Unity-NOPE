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
| mixed 70/30 | baseline: hand-written async UniTask | 47.3 | 44.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 82.2 | 79.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 63.1 | 59.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 59.7 | 58.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 78.5 | 76.8 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 68.8 | 67.5 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 70.7 | 69.2 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 81.8 | 79.2 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 82.7 | 80.3 | 0 | ok |
| mixed 70/30 | D: prototype again | 63.4 | 61.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 47.1 | 44.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 783.9 | 771.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1736.4 | 1669.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1145.0 | 1117.8 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2808.6 | 2708.5 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",47.28,44.41,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",82.20,79.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",63.12,59.47,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",59.68,58.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",78.46,76.79,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",68.84,67.55,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",70.65,69.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",81.77,79.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",82.70,80.29,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",63.37,61.03,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",47.06,44.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",783.85,771.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1736.36,1669.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1145.00,1117.80,332.3,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2808.62,2708.48,708.0,9769752
```
