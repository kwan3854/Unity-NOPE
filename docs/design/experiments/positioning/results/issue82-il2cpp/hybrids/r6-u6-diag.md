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
| mixed 70/30 | baseline: hand-written async UniTask | 47.9 | 43.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 81.2 | 74.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 62.2 | 57.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 74.9 | 66.7 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 76.5 | 70.8 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 67.5 | 62.9 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 70.4 | 64.3 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 78.5 | 73.8 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 78.6 | 74.0 | 0 | ok |
| mixed 70/30 | D: prototype again | 61.6 | 59.3 | 0 | ok |
| mixed 70/30 | D: baseline again | 46.4 | 43.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 793.9 | 758.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1741.0 | 1676.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1172.7 | 1121.1 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2942.7 | 2850.4 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",47.88,43.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",81.22,74.47,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",62.25,57.73,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",74.95,66.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",76.54,70.84,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",67.52,62.95,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",70.36,64.32,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",78.49,73.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",78.56,73.99,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",61.57,59.28,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",46.35,43.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",793.93,758.79,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1741.03,1676.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1172.72,1121.12,332.3,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2942.66,2850.43,708.3,9769752
```
