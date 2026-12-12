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
| mixed 70/30 | baseline: hand-written async UniTask | 46.1 | 43.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 68.8 | 65.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 61.7 | 58.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 58.6 | 55.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 67.3 | 64.1 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 62.9 | 59.6 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 66.6 | 63.6 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 67.6 | 64.0 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 68.6 | 65.4 | 0 | ok |
| mixed 70/30 | D: prototype again | 61.7 | 58.4 | 0 | ok |
| mixed 70/30 | D: baseline again | 46.3 | 42.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 786.5 | 765.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1716.2 | 1678.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1185.4 | 1143.6 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2904.8 | 2795.2 | 708 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.12,43.44,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",68.76,65.16,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",61.66,58.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",58.61,55.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",67.32,64.09,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",62.94,59.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",66.64,63.64,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",67.57,64.03,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",68.55,65.44,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",61.68,58.43,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",46.30,42.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",786.55,765.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1716.24,1678.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1185.39,1143.62,332.3,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2904.81,2795.21,708.3,9769752
```
