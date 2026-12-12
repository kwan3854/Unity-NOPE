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
| mixed 70/30 | baseline: hand-written async UniTask | 39.1 | 37.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 70.7 | 67.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 57.2 | 53.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 53.5 | 47.7 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 68.5 | 65.7 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 64.4 | 60.5 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.4 | 60.0 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 70.0 | 67.5 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 71.4 | 67.5 | 0 | ok |
| mixed 70/30 | D: prototype again | 57.0 | 53.7 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.4 | 37.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 342.2 | 327.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 740.4 | 725.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 147.6 | 130.5 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 312.1 | 294.7 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.0 | 61.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 139.2 | 129.9 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.08,37.04,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",70.71,67.25,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",57.23,53.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.46,47.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",68.51,65.69,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",64.36,60.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.39,59.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",69.99,67.47,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",71.44,67.45,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",56.97,53.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.36,37.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",342.17,326.95,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",740.37,725.35,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",147.57,130.52,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",312.09,294.65,610.2,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.05,61.65,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",139.23,129.88,0.0,9769752
```
