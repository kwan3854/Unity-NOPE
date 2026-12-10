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
| mixed 70/30 | baseline: hand-written async UniTask | 38.1 | 36.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 71.4 | 69.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 56.2 | 52.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 53.4 | 50.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 68.2 | 65.6 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 62.6 | 58.5 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 63.6 | 59.2 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 70.1 | 67.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 71.5 | 68.4 | 0 | ok |
| mixed 70/30 | D: prototype again | 56.5 | 53.6 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.4 | 36.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 340.3 | 320.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 735.0 | 716.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 152.2 | 130.6 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 326.0 | 309.8 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 65.9 | 61.4 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 139.6 | 127.8 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.09,36.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",71.38,69.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",56.21,52.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.42,50.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",68.22,65.56,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",62.65,58.45,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",63.57,59.21,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",70.09,67.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",71.46,68.37,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",56.52,53.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.45,36.39,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",340.30,320.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",734.99,716.53,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",152.15,130.59,282.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",325.97,309.82,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",65.92,61.41,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",139.58,127.78,0.0,9769752
```
