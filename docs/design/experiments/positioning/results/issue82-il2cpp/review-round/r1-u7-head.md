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
| mixed 70/30 | baseline: hand-written async UniTask | 39.9 | 37.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 76.1 | 70.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.2 | 54.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 55.1 | 51.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 348.7 | 327.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 750.7 | 737.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 124.0 | 96.5 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 257.0 | 215.4 | 611 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.4 | 61.9 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 140.9 | 131.1 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 214.4 | 205.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 395.3 | 383.2 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 395.5 | 382.3 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 393.3 | 380.4 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 602.8 | 583.8 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1139.0 | 1106.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 415.1 | 387.2 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 705.2 | 660.9 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 375.4 | 330.8 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 734.7 | 681.4 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.88,37.84,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",76.06,70.36,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.22,54.29,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",55.05,51.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",348.68,327.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",750.66,737.93,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",124.00,96.49,282.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",256.96,215.40,610.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.35,61.93,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",140.95,131.12,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",214.44,205.02,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",395.28,383.18,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",395.54,382.26,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",393.30,380.36,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",602.83,583.83,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1138.96,1106.51,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",415.06,387.17,697.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",705.17,660.91,1184.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",375.42,330.82,536.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",734.70,681.44,1206.8,10193964
```
