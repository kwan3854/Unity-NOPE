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
| mixed 70/30 | baseline: hand-written async UniTask | 40.9 | 37.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 75.6 | 73.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 60.3 | 58.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 56.3 | 53.8 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 72.3 | 70.5 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 65.9 | 63.4 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 67.2 | 63.9 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 72.9 | 71.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 75.1 | 72.9 | 0 | ok |
| mixed 70/30 | D: prototype again | 59.9 | 57.9 | 0 | ok |
| mixed 70/30 | D: baseline again | 41.1 | 39.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 340.1 | 333.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 731.6 | 717.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 149.8 | 136.1 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 331.9 | 319.1 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 68.0 | 64.0 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.4 | 138.0 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.90,37.45,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",75.57,73.80,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",60.28,58.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",56.26,53.77,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",72.29,70.52,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",65.86,63.41,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",67.24,63.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",72.92,71.64,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",75.12,72.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",59.91,57.85,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",41.10,39.93,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",340.07,333.77,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",731.63,717.53,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",149.78,136.08,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",331.86,319.09,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.98,64.01,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.38,138.01,0.0,9769752
```
