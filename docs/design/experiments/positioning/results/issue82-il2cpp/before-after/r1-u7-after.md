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
| mixed 70/30 | baseline: hand-written async UniTask | 40.0 | 37.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 63.9 | 59.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 57.7 | 52.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.2 | 50.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 65.1 | 60.4 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 58.2 | 53.1 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.1 | 59.7 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 64.5 | 59.7 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 63.3 | 59.6 | 0 | ok |
| mixed 70/30 | D: prototype again | 57.8 | 53.6 | 0 | ok |
| mixed 70/30 | D: baseline again | 39.9 | 37.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 343.4 | 331.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 743.3 | 715.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 119.0 | 91.6 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 251.0 | 213.4 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.5 | 61.3 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 140.7 | 128.2 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 212.8 | 200.9 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 390.5 | 379.3 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 391.6 | 377.0 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 385.6 | 376.3 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 603.0 | 576.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1125.1 | 1089.9 | 0 | ok |
| all succeed | baseline: hand-written async Task | 415.8 | 381.1 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 718.5 | 671.0 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 385.1 | 341.0 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 735.3 | 685.5 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.04,37.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",63.89,58.96,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",57.67,52.75,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.22,50.16,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",65.05,60.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",58.19,53.09,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.05,59.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",64.49,59.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",63.31,59.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",57.84,53.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",39.87,37.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",343.39,331.75,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",743.34,715.35,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",118.96,91.57,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",251.00,213.42,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.54,61.35,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",140.66,128.24,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",212.84,200.89,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",390.47,379.30,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",391.55,377.02,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",385.63,376.27,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",602.96,576.08,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1125.14,1089.86,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",415.82,381.12,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",718.51,671.05,1184.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",385.09,341.00,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",735.34,685.49,1206.8,10193964
```
