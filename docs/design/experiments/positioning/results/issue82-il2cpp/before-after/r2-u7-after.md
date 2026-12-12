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
| mixed 70/30 | baseline: hand-written async UniTask | 40.6 | 37.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 64.2 | 60.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 57.9 | 53.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.8 | 51.0 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 64.5 | 61.1 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 58.3 | 55.1 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.4 | 60.7 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 65.2 | 61.5 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 64.8 | 60.8 | 0 | ok |
| mixed 70/30 | D: prototype again | 58.7 | 55.3 | 0 | ok |
| mixed 70/30 | D: baseline again | 39.6 | 36.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 351.6 | 336.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 765.7 | 733.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 124.1 | 97.0 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 268.1 | 226.3 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 67.1 | 62.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 140.2 | 137.4 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 214.4 | 206.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 397.7 | 381.4 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 390.0 | 380.1 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 388.2 | 377.5 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 606.4 | 584.4 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1152.2 | 1086.8 | 0 | ok |
| all succeed | baseline: hand-written async Task | 416.4 | 390.3 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 726.5 | 657.1 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 385.4 | 346.4 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 752.2 | 683.8 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",40.61,37.43,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",64.18,60.27,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",57.86,53.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.82,50.96,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",64.47,61.12,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",58.30,55.09,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.44,60.66,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",65.18,61.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",64.85,60.76,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",58.73,55.33,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",39.56,36.40,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",351.58,336.72,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",765.70,733.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",124.10,96.96,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",268.07,226.34,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.14,62.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",140.20,137.37,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",214.41,206.03,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",397.72,381.45,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",390.01,380.06,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",388.19,377.47,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",606.36,584.37,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1152.17,1086.78,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",416.39,390.29,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",726.55,657.15,1183.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",385.37,346.37,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",752.20,683.84,1206.8,10193964
```
