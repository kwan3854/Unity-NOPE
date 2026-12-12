## Unity 7000.0.0a23 player, IL2CPP

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: .NET 10.0.10-dev
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 4. Async pipeline, every step completes synchronously (cache hit) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 38.4 | 36.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 74.0 | 68.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 57.2 | 53.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 53.3 | 49.4 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 71.4 | 65.7 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 63.2 | 58.2 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 65.7 | 59.4 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 75.6 | 68.0 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 75.3 | 69.0 | 0 | ok |
| mixed 70/30 | D: prototype again | 58.9 | 53.5 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.6 | 36.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 343.6 | 319.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 743.1 | 719.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 153.7 | 134.6 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 336.1 | 305.9 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 68.0 | 62.4 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.0 | 129.4 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.38,36.78,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",73.99,68.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",57.22,53.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.30,49.37,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",71.43,65.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",63.20,58.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",65.66,59.35,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",75.57,68.04,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",75.31,69.03,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",58.91,53.54,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.59,36.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",343.65,319.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",743.12,719.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",153.66,134.62,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",336.13,305.85,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",68.02,62.39,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.01,129.41,0.0,9769752
```
