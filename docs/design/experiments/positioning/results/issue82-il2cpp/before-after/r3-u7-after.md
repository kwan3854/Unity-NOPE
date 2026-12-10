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
| mixed 70/30 | baseline: hand-written async UniTask | 38.9 | 37.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 64.2 | 61.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 58.3 | 54.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.3 | 51.6 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 63.9 | 59.1 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 58.1 | 54.7 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 64.2 | 60.1 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 64.6 | 61.2 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 63.8 | 61.0 | 0 | ok |
| mixed 70/30 | D: prototype again | 59.0 | 54.0 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.9 | 34.4 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 339.4 | 325.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 738.2 | 725.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 118.4 | 92.5 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 247.0 | 210.0 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.4 | 62.2 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 139.4 | 133.7 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 210.3 | 199.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 391.9 | 380.8 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 387.5 | 378.1 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 384.0 | 372.5 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 590.6 | 573.1 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1116.5 | 1080.7 | 0 | ok |
| all succeed | baseline: hand-written async Task | 403.5 | 379.2 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 701.6 | 654.9 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 373.8 | 338.3 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 736.7 | 693.8 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.89,37.19,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",64.18,60.97,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",58.26,54.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.27,51.61,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",63.85,59.13,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",58.07,54.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",64.22,60.07,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",64.58,61.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",63.78,60.98,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",59.01,54.02,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.86,34.45,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",339.40,325.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",738.20,725.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",118.39,92.49,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",246.99,210.03,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.44,62.16,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",139.36,133.66,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",210.25,199.19,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",391.94,380.84,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",387.51,378.07,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",383.98,372.53,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",590.58,573.11,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1116.47,1080.70,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",403.51,379.22,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",701.62,654.91,1184.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",373.77,338.32,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",736.71,693.81,1206.8,10193964
```
