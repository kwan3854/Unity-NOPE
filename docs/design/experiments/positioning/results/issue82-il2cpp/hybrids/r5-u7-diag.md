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
| mixed 70/30 | baseline: hand-written async UniTask | 39.3 | 37.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 71.3 | 68.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.0 | 54.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 53.7 | 50.7 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 70.5 | 65.8 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 64.4 | 59.6 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.3 | 60.5 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 69.0 | 65.8 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 71.7 | 68.9 | 0 | ok |
| mixed 70/30 | D: prototype again | 58.4 | 55.5 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.6 | 37.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 339.4 | 314.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 731.1 | 705.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 145.4 | 125.6 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 320.1 | 292.5 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 65.6 | 62.3 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 138.6 | 129.9 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.29,37.31,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",71.29,68.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.03,54.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.68,50.73,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",70.55,65.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",64.36,59.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.28,60.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",69.04,65.81,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",71.73,68.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",58.38,55.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.61,37.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",339.40,314.94,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",731.12,705.38,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",145.41,125.57,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",320.14,292.48,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",65.60,62.35,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",138.62,129.86,0.0,9769752
```
