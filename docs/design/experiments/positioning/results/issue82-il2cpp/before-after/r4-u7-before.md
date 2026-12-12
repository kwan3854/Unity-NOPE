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
| mixed 70/30 | baseline: hand-written async UniTask | 38.9 | 37.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 72.6 | 69.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.2 | 54.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.4 | 50.7 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 69.2 | 65.7 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 64.5 | 59.9 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.9 | 61.1 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 70.2 | 67.3 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 72.0 | 69.7 | 0 | ok |
| mixed 70/30 | D: prototype again | 58.2 | 54.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.9 | 36.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 346.4 | 334.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 737.4 | 721.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 123.6 | 94.7 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 246.3 | 212.6 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.2 | 61.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 139.7 | 130.8 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 211.5 | 201.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 389.2 | 377.9 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 386.1 | 375.0 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 385.1 | 371.4 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 596.9 | 585.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1102.8 | 1084.5 | 0 | ok |
| all succeed | baseline: hand-written async Task | 402.3 | 365.4 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 693.1 | 649.4 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 378.4 | 330.7 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 730.7 | 686.7 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.93,37.12,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",72.60,69.32,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.17,54.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.42,50.73,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",69.20,65.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",64.47,59.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.94,61.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",70.19,67.32,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",71.98,69.73,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",58.24,53.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.93,36.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",346.37,334.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",737.38,721.57,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",123.62,94.71,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",246.25,212.59,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.24,61.81,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",139.69,130.81,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",211.46,201.74,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",389.17,377.91,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",386.14,374.98,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",385.06,371.45,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",596.88,585.59,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1102.80,1084.53,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",402.35,365.41,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",693.05,649.41,1184.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",378.40,330.72,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",730.72,686.70,1206.8,10193964
```
