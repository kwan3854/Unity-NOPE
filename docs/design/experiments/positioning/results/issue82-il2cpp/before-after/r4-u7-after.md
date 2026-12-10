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
| mixed 70/30 | baseline: hand-written async UniTask | 38.7 | 37.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 64.1 | 58.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 57.3 | 53.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.0 | 50.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 63.9 | 58.7 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 57.7 | 54.3 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 63.7 | 59.7 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 64.2 | 59.8 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 63.4 | 59.5 | 0 | ok |
| mixed 70/30 | D: prototype again | 57.0 | 54.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 39.0 | 37.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 347.5 | 334.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 744.5 | 725.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 121.7 | 94.1 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 244.6 | 209.0 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.5 | 60.9 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 139.7 | 132.0 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 212.0 | 202.9 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 389.4 | 378.4 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 396.8 | 382.5 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 385.7 | 374.7 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 610.3 | 583.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1130.4 | 1096.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 410.9 | 385.4 | 696 | ok |
| all succeed | CFE 3.7.0 on Task | 698.5 | 656.7 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 374.4 | 338.3 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 725.5 | 687.3 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.70,37.31,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",64.12,58.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",57.34,53.20,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.96,50.22,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",63.94,58.75,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",57.67,54.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",63.74,59.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",64.16,59.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",63.36,59.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",56.98,54.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",39.02,37.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",347.48,334.51,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",744.47,725.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",121.70,94.12,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",244.63,208.96,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.54,60.94,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",139.66,132.00,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",212.05,202.88,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",389.40,378.43,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",396.77,382.51,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",385.72,374.66,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",610.31,583.25,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1130.40,1096.49,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",410.95,385.37,696.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",698.49,656.68,1184.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",374.36,338.30,536.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",725.55,687.27,1206.8,10193964
```
