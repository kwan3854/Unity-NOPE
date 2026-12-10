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
| mixed 70/30 | baseline: hand-written async UniTask | 39.8 | 37.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 76.3 | 70.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 59.0 | 56.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.8 | 52.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 73.0 | 70.1 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 64.7 | 61.8 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 65.2 | 62.5 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 74.4 | 68.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 77.2 | 73.9 | 0 | ok |
| mixed 70/30 | D: prototype again | 59.2 | 56.9 | 0 | ok |
| mixed 70/30 | D: baseline again | 40.7 | 37.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 343.9 | 337.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 744.8 | 725.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 127.6 | 99.1 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 258.7 | 224.0 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 67.7 | 63.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.8 | 138.9 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 214.7 | 208.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 400.3 | 391.5 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 400.6 | 389.7 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 398.3 | 387.0 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 607.2 | 582.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1120.7 | 1098.4 | 0 | ok |
| all succeed | baseline: hand-written async Task | 422.4 | 390.9 | 696 | ok |
| all succeed | CFE 3.7.0 on Task | 726.0 | 678.3 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 387.1 | 352.7 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 760.7 | 710.0 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.78,37.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",76.26,70.91,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",59.04,56.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.82,52.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",73.03,70.13,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",64.74,61.77,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",65.23,62.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",74.40,68.56,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",77.19,73.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",59.18,56.87,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",40.72,37.70,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",343.86,337.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",744.77,725.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",127.61,99.09,281.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",258.69,223.96,610.2,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.68,63.74,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.83,138.85,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",214.65,208.62,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",400.31,391.53,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",400.62,389.72,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",398.34,386.96,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",607.24,582.67,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1120.69,1098.41,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",422.37,390.89,696.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",726.02,678.31,1183.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",387.07,352.70,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",760.73,710.04,1206.8,10193964
```
