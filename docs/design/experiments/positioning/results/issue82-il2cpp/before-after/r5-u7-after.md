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
| mixed 70/30 | baseline: hand-written async UniTask | 38.3 | 36.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 63.8 | 60.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 57.1 | 54.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.4 | 50.4 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 64.4 | 59.9 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 58.1 | 55.0 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.2 | 59.7 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 65.4 | 60.5 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 64.7 | 59.3 | 0 | ok |
| mixed 70/30 | D: prototype again | 57.8 | 53.8 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.4 | 37.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 341.5 | 324.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 731.5 | 710.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 115.5 | 90.6 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 241.5 | 209.5 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 65.0 | 60.3 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 137.4 | 129.1 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 207.8 | 196.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 382.3 | 372.3 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 388.9 | 376.8 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 381.7 | 371.4 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 593.1 | 569.4 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1099.0 | 1077.3 | 0 | ok |
| all succeed | baseline: hand-written async Task | 393.0 | 379.6 | 696 | ok |
| all succeed | CFE 3.7.0 on Task | 686.7 | 647.9 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 368.9 | 337.8 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 714.0 | 670.1 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.33,36.74,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",63.77,60.06,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",57.13,54.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.42,50.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",64.35,59.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",58.15,55.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.25,59.73,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",65.35,60.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",64.73,59.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",57.78,53.80,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.40,37.15,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",341.48,324.95,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",731.45,710.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",115.50,90.61,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",241.55,209.53,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",65.03,60.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",137.38,129.06,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",207.76,196.73,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",382.29,372.27,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",388.90,376.85,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",381.70,371.43,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",593.08,569.44,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1099.02,1077.28,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",393.02,379.62,696.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",686.74,647.94,1184.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",368.92,337.83,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",714.04,670.10,1206.8,10193964
```
