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
| mixed 70/30 | baseline: hand-written async UniTask | 38.9 | 36.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 71.9 | 69.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.0 | 54.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 53.9 | 50.3 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 69.0 | 66.3 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 63.8 | 59.1 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.6 | 60.6 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 70.5 | 67.3 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 72.2 | 68.6 | 0 | ok |
| mixed 70/30 | D: prototype again | 57.4 | 53.6 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.7 | 36.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 340.9 | 325.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 736.1 | 722.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 120.8 | 92.3 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 246.2 | 205.4 | 611 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 67.1 | 61.3 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 140.2 | 131.6 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 210.4 | 203.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 388.8 | 377.2 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 387.4 | 377.4 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 385.1 | 374.2 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 603.9 | 587.5 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1115.6 | 1089.4 | 0 | ok |
| all succeed | baseline: hand-written async Task | 399.4 | 375.6 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 693.1 | 657.2 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 373.2 | 336.8 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 730.3 | 693.1 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.91,36.56,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",71.87,69.00,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",57.97,54.88,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",53.92,50.27,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",68.96,66.26,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",63.83,59.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.60,60.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",70.50,67.34,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",72.23,68.63,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",57.38,53.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.72,36.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",340.94,325.81,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",736.07,722.60,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",120.75,92.26,282.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",246.23,205.37,610.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.10,61.27,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",140.24,131.56,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",210.38,202.98,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",388.80,377.18,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",387.40,377.39,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",385.06,374.18,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",603.86,587.47,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1115.55,1089.36,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",399.35,375.59,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",693.07,657.24,1183.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",373.18,336.81,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",730.27,693.11,1206.8,10193964
```
