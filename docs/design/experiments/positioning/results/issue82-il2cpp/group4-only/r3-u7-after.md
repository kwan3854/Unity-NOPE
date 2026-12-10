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
| mixed 70/30 | baseline: hand-written async UniTask | 40.9 | 40.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 65.4 | 62.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 59.1 | 58.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 55.8 | 52.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 65.0 | 61.7 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 60.2 | 56.7 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.8 | 61.8 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 65.6 | 62.9 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 65.0 | 62.6 | 0 | ok |
| mixed 70/30 | D: prototype again | 59.1 | 58.1 | 0 | ok |
| mixed 70/30 | D: baseline again | 40.9 | 37.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 352.0 | 341.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 745.5 | 721.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 153.8 | 135.8 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 333.7 | 321.0 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.7 | 64.0 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 140.7 | 138.2 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.92,40.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",65.42,62.75,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",59.09,58.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",55.77,52.21,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",64.96,61.70,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",60.22,56.71,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.80,61.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",65.64,62.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",64.97,62.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",59.09,58.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",40.93,37.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",352.04,341.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",745.47,721.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",153.81,135.78,282.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",333.65,320.99,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.73,64.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",140.71,138.22,0.0,9769752
```
