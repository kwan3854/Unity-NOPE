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
| mixed 70/30 | baseline: hand-written async UniTask | 39.9 | 37.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 75.7 | 70.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.5 | 54.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.2 | 50.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 347.6 | 329.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 742.5 | 709.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 121.8 | 95.3 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 256.0 | 222.2 | 611 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.9 | 62.1 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.9 | 131.9 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 214.6 | 204.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 398.6 | 382.0 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 403.5 | 386.6 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 395.3 | 383.5 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 606.2 | 581.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1138.3 | 1106.7 | 0 | ok |
| all succeed | baseline: hand-written async Task | 408.1 | 388.0 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 713.7 | 644.1 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 386.7 | 353.4 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 741.8 | 691.2 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.92,37.25,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",75.70,70.36,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.51,54.64,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.24,50.54,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",347.61,329.65,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",742.46,709.75,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",121.83,95.30,282.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",256.04,222.21,610.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.91,62.13,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.88,131.93,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",214.60,204.22,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",398.65,382.05,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",403.47,386.63,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",395.29,383.51,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",606.18,581.09,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1138.30,1106.65,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",408.05,388.00,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",713.67,644.06,1184.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",386.75,353.39,536.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",741.83,691.22,1206.8,10193964
```
