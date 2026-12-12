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
| mixed 70/30 | baseline: hand-written async UniTask | 40.6 | 38.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 76.0 | 74.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 59.9 | 57.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 55.1 | 52.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 343.3 | 335.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 733.6 | 722.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 125.2 | 102.2 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 252.5 | 222.2 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 67.1 | 64.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 142.6 | 138.3 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 215.3 | 209.3 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 392.7 | 385.0 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 390.8 | 385.1 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 391.9 | 382.0 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 609.7 | 593.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1134.0 | 1107.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 422.7 | 390.1 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 707.4 | 641.4 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 374.4 | 343.7 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 738.0 | 696.1 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.65,38.52,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",76.01,74.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",59.93,57.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",55.08,52.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",343.31,335.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",733.59,722.25,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",125.25,102.20,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",252.45,222.19,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.08,64.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",142.64,138.35,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",215.32,209.29,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",392.66,385.03,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",390.81,385.10,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",391.91,382.01,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",609.66,593.60,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1133.97,1107.48,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",422.67,390.08,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",707.40,641.38,1184.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",374.36,343.66,536.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",738.02,696.06,1206.8,10193964
```
