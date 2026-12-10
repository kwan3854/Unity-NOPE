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
| mixed 70/30 | baseline: hand-written async UniTask | 40.0 | 37.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 74.3 | 69.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 59.0 | 54.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 55.5 | 52.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 72.7 | 66.3 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 65.6 | 61.4 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.3 | 59.2 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 72.8 | 66.9 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 74.8 | 68.8 | 0 | ok |
| mixed 70/30 | D: prototype again | 58.6 | 55.1 | 0 | ok |
| mixed 70/30 | D: baseline again | 39.1 | 36.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 344.7 | 322.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 737.9 | 711.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 151.3 | 130.2 | 281 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 330.6 | 309.3 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 68.1 | 64.2 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.4 | 134.5 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.97,37.32,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",74.35,69.29,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",59.01,54.38,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",55.49,52.25,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",72.71,66.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",65.59,61.39,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.33,59.16,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",72.82,66.87,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",74.76,68.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",58.55,55.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",39.12,36.79,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",344.75,322.21,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",737.88,711.69,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",151.31,130.20,281.2,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",330.57,309.27,610.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",68.13,64.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.40,134.49,0.0,9769752
```
