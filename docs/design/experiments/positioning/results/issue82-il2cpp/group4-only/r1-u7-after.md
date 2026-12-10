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
| mixed 70/30 | baseline: hand-written async UniTask | 38.6 | 36.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 62.0 | 58.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 57.6 | 53.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 53.0 | 50.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 62.3 | 58.2 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 56.9 | 53.9 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 61.9 | 59.1 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 63.0 | 59.0 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 62.1 | 58.6 | 0 | ok |
| mixed 70/30 | D: prototype again | 56.7 | 54.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.2 | 36.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 336.6 | 323.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 727.0 | 708.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 145.6 | 131.2 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 321.7 | 293.5 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 64.2 | 59.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 138.0 | 128.7 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.60,36.47,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",61.99,58.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",57.62,53.19,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.03,50.23,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",62.31,58.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",56.90,53.94,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",61.91,59.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",63.05,59.05,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",62.07,58.55,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",56.69,53.96,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.24,36.69,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",336.57,322.95,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",727.00,708.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",145.64,131.16,282.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",321.66,293.51,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",64.16,59.80,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",137.98,128.69,0.0,9769752
```
