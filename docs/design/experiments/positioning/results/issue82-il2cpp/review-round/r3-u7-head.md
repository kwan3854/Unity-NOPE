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
| mixed 70/30 | baseline: hand-written async UniTask | 42.5 | 38.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 82.4 | 76.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 63.1 | 57.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 57.8 | 53.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 384.6 | 345.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 815.4 | 728.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 130.1 | 103.2 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 287.4 | 221.6 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 69.9 | 63.5 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 150.9 | 138.2 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 231.2 | 206.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 495.3 | 386.6 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 446.4 | 389.5 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 431.2 | 388.7 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 659.0 | 615.4 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1211.3 | 1089.9 | 0 | ok |
| all succeed | baseline: hand-written async Task | 441.2 | 396.1 | 696 | ok |
| all succeed | CFE 3.7.0 on Task | 774.5 | 667.0 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 400.5 | 344.8 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 800.3 | 694.8 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",42.51,38.37,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",82.44,76.25,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",63.07,57.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",57.77,53.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",384.61,345.86,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",815.42,728.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",130.14,103.20,281.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",287.42,221.64,610.2,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",69.95,63.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",150.88,138.16,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",231.15,206.19,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",495.26,386.61,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",446.41,389.47,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",431.23,388.67,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",658.98,615.36,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1211.33,1089.85,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",441.19,396.10,696.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",774.45,666.95,1183.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",400.48,344.84,536.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",800.29,694.77,1206.8,10193964
```
