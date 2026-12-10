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
| mixed 70/30 | baseline: hand-written async UniTask | 38.9 | 36.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 71.3 | 68.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.9 | 54.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 53.3 | 50.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 68.9 | 65.6 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 62.7 | 59.4 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 65.4 | 59.8 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 70.9 | 67.4 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 75.1 | 70.8 | 0 | ok |
| mixed 70/30 | D: prototype again | 57.7 | 54.5 | 0 | ok |
| mixed 70/30 | D: baseline again | 39.0 | 37.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 344.5 | 328.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 727.1 | 706.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 148.2 | 129.9 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 333.5 | 309.8 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.2 | 61.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 137.7 | 130.2 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.89,36.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",71.29,68.78,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.88,54.70,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.29,50.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",68.85,65.60,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",62.72,59.41,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",65.43,59.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",70.89,67.45,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",75.11,70.78,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",57.74,54.53,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.96,37.19,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",344.50,328.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",727.06,706.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",148.16,129.91,281.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",333.47,309.78,610.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.22,61.84,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",137.73,130.23,0.0,9769752
```
