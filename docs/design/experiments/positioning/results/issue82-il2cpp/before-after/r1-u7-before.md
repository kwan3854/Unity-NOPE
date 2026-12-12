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
| mixed 70/30 | baseline: hand-written async UniTask | 40.0 | 37.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 73.4 | 68.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.9 | 55.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 55.4 | 50.8 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 72.9 | 66.5 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 64.0 | 58.8 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 65.5 | 59.7 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 72.1 | 66.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 72.6 | 69.0 | 0 | ok |
| mixed 70/30 | D: prototype again | 58.7 | 54.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 39.3 | 37.0 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 345.7 | 327.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 742.1 | 716.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 124.6 | 91.1 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 254.0 | 209.8 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 67.9 | 63.5 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.3 | 131.8 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 213.4 | 202.9 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 393.0 | 381.3 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 392.5 | 372.1 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 388.6 | 373.9 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 610.2 | 594.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1141.3 | 1110.1 | 0 | ok |
| all succeed | baseline: hand-written async Task | 423.5 | 388.8 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 717.8 | 659.9 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 381.3 | 342.5 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 746.5 | 685.5 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.01,37.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",73.43,68.51,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.91,55.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",55.40,50.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",72.91,66.53,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",64.02,58.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",65.51,59.74,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",72.07,66.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",72.64,69.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",58.74,54.03,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",39.33,37.04,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",345.66,327.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",742.13,716.81,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",124.65,91.09,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",254.01,209.75,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.94,63.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.28,131.84,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",213.39,202.90,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",393.02,381.26,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",392.47,372.12,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",388.55,373.90,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",610.18,594.19,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1141.28,1110.07,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",423.53,388.77,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",717.81,659.95,1184.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",381.31,342.51,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",746.51,685.51,1206.8,10193964
```
