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
| mixed 70/30 | baseline: hand-written async UniTask | 40.9 | 37.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 66.1 | 63.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 61.0 | 59.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 57.7 | 54.7 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 66.2 | 63.7 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 60.7 | 57.1 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 66.0 | 63.9 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 66.7 | 64.9 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 66.1 | 63.0 | 0 | ok |
| mixed 70/30 | D: prototype again | 60.8 | 58.2 | 0 | ok |
| mixed 70/30 | D: baseline again | 41.2 | 39.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 345.8 | 336.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 743.1 | 735.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 153.2 | 137.4 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 334.6 | 322.3 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.7 | 64.2 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 140.5 | 137.8 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.95,37.64,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",66.12,63.73,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",60.98,59.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",57.68,54.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",66.18,63.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",60.67,57.05,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",66.03,63.87,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",66.70,64.86,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",66.13,63.01,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",60.75,58.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",41.23,39.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",345.79,336.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",743.10,735.44,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",153.16,137.44,282.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",334.65,322.32,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.71,64.19,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",140.50,137.81,0.0,9769752
```
