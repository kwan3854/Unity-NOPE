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
| mixed 70/30 | baseline: hand-written async UniTask | 40.6 | 37.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 76.9 | 74.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 59.6 | 56.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.9 | 51.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 343.1 | 336.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 739.4 | 725.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 129.2 | 100.0 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 254.2 | 221.0 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.4 | 62.9 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.2 | 138.5 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 212.6 | 208.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 393.7 | 386.2 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 390.5 | 383.8 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 392.7 | 384.0 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 592.4 | 582.5 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1115.5 | 1074.4 | 0 | ok |
| all succeed | baseline: hand-written async Task | 408.9 | 390.4 | 696 | ok |
| all succeed | CFE 3.7.0 on Task | 703.1 | 655.0 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 375.5 | 344.4 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 738.8 | 694.8 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.58,37.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",76.94,74.55,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",59.59,56.60,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.92,51.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",343.07,336.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",739.44,725.14,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",129.17,100.02,281.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",254.15,221.01,610.2,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.35,62.86,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.20,138.46,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",212.55,208.63,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",393.73,386.24,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",390.49,383.80,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",392.72,384.03,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",592.38,582.50,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1115.47,1074.43,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",408.85,390.35,696.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",703.09,654.98,1184.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",375.54,344.36,536.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",738.81,694.76,1206.8,10193964
```
