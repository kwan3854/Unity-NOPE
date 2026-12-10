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
| mixed 70/30 | baseline: hand-written async UniTask | 39.3 | 36.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 71.4 | 67.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 56.8 | 52.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 52.5 | 49.5 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 68.9 | 65.7 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 64.4 | 60.7 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.0 | 59.5 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 70.4 | 67.9 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 71.5 | 69.0 | 0 | ok |
| mixed 70/30 | D: prototype again | 56.9 | 53.6 | 0 | ok |
| mixed 70/30 | D: baseline again | 39.2 | 37.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 339.8 | 329.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 740.5 | 722.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 149.6 | 133.6 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 321.4 | 306.7 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 65.6 | 62.0 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 138.9 | 129.4 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.33,36.77,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",71.43,67.94,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",56.79,52.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",52.45,49.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",68.86,65.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",64.44,60.74,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.03,59.52,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",70.39,67.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",71.46,69.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",56.90,53.60,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",39.22,37.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",339.79,329.03,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",740.52,722.35,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",149.56,133.63,282.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",321.43,306.69,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",65.57,61.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",138.91,129.42,0.0,9769752
```
