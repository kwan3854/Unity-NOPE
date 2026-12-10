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
| mixed 70/30 | baseline: hand-written async UniTask | 39.1 | 37.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 72.0 | 68.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.2 | 54.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 53.1 | 50.4 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 69.2 | 65.2 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 63.4 | 60.2 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 63.4 | 60.3 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 69.8 | 67.0 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 72.0 | 68.5 | 0 | ok |
| mixed 70/30 | D: prototype again | 57.8 | 55.2 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.7 | 37.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 339.1 | 325.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 727.1 | 713.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 149.2 | 129.4 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 331.4 | 311.4 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.1 | 61.2 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 138.1 | 128.1 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.13,37.08,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",72.00,68.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.21,54.75,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.08,50.37,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",69.19,65.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",63.42,60.19,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",63.39,60.28,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",69.77,66.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",72.02,68.47,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",57.84,55.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.74,37.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",339.10,325.47,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",727.13,713.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",149.25,129.44,281.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",331.44,311.41,610.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.05,61.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",138.11,128.05,0.0,9769752
```
