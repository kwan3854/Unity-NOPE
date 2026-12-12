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
| mixed 70/30 | baseline: hand-written async UniTask | 40.7 | 37.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 77.5 | 75.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 59.6 | 56.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.2 | 51.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 339.6 | 326.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 734.2 | 721.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 125.2 | 99.4 | 281 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 251.6 | 222.1 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 67.7 | 65.6 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.2 | 138.8 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 212.5 | 208.4 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 392.9 | 385.4 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 391.0 | 386.4 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 394.0 | 384.0 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 597.0 | 578.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1114.4 | 1088.8 | 0 | ok |
| all succeed | baseline: hand-written async Task | 416.7 | 391.0 | 696 | ok |
| all succeed | CFE 3.7.0 on Task | 701.2 | 649.0 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 372.4 | 344.4 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 730.3 | 693.9 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.66,37.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",77.54,75.79,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",59.60,56.09,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.22,51.05,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",339.59,326.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",734.21,721.31,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",125.19,99.44,281.2,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",251.59,222.14,610.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.73,65.61,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.15,138.83,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",212.52,208.41,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",392.87,385.43,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",391.05,386.43,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",394.01,384.00,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",597.00,578.70,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1114.36,1088.77,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",416.74,391.04,696.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",701.23,649.05,1183.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",372.39,344.36,536.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",730.30,693.90,1206.8,10193964
```
