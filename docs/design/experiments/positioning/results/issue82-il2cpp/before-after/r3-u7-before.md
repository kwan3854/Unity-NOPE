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
| mixed 70/30 | baseline: hand-written async UniTask | 40.0 | 37.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 75.0 | 69.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 60.0 | 55.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 55.4 | 51.7 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 71.9 | 66.1 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 65.1 | 61.6 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 66.2 | 59.4 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 71.5 | 68.3 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 74.0 | 69.6 | 0 | ok |
| mixed 70/30 | D: prototype again | 59.1 | 54.5 | 0 | ok |
| mixed 70/30 | D: baseline again | 40.1 | 37.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 350.1 | 336.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 753.4 | 732.9 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 124.8 | 93.3 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 255.3 | 213.4 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 67.5 | 60.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.0 | 135.6 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 217.4 | 206.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 399.7 | 383.1 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 394.4 | 382.2 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 389.5 | 377.7 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 605.4 | 586.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1118.6 | 1089.7 | 0 | ok |
| all succeed | baseline: hand-written async Task | 406.2 | 386.9 | 696 | ok |
| all succeed | CFE 3.7.0 on Task | 716.8 | 663.6 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 378.3 | 339.2 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 741.7 | 695.0 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.95,37.77,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",74.95,69.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",60.05,55.12,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",55.45,51.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",71.90,66.14,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",65.13,61.56,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",66.25,59.38,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",71.52,68.29,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",74.03,69.64,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",59.07,54.55,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",40.06,37.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",350.08,336.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",753.39,732.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",124.81,93.29,281.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",255.29,213.39,610.2,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.50,60.78,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.03,135.56,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",217.42,206.00,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",399.70,383.08,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",394.37,382.24,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",389.48,377.74,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",605.42,586.13,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1118.62,1089.68,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",406.25,386.87,696.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",716.82,663.64,1184.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",378.34,339.15,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",741.73,695.03,1206.8,10193964
```
