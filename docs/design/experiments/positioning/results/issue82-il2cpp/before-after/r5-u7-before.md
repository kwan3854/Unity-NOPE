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
| mixed 70/30 | baseline: hand-written async UniTask | 39.8 | 36.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 73.6 | 68.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 59.5 | 54.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 55.0 | 51.1 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 71.8 | 65.9 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 64.3 | 59.6 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 65.8 | 60.7 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 72.9 | 69.1 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 74.9 | 69.5 | 0 | ok |
| mixed 70/30 | D: prototype again | 59.1 | 54.9 | 0 | ok |
| mixed 70/30 | D: baseline again | 40.1 | 37.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 344.4 | 328.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 742.4 | 726.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 123.6 | 96.2 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 258.1 | 212.7 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 67.6 | 64.1 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 141.7 | 136.2 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 212.3 | 203.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 398.4 | 381.7 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 398.8 | 382.3 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 393.3 | 381.8 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 601.0 | 577.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1130.3 | 1097.3 | 0 | ok |
| all succeed | baseline: hand-written async Task | 406.1 | 382.3 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 709.5 | 658.2 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 375.3 | 340.1 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 728.4 | 689.1 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",39.79,36.68,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",73.63,68.49,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",59.54,54.42,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.97,51.05,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",71.77,65.90,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",64.31,59.58,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",65.78,60.71,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",72.91,69.10,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",74.94,69.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",59.07,54.85,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",40.06,37.48,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",344.43,328.92,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",742.41,726.67,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",123.62,96.17,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",258.07,212.74,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",67.64,64.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",141.65,136.21,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",212.35,203.60,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",398.41,381.67,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",398.79,382.30,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",393.29,381.80,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",600.97,576.99,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1130.32,1097.31,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",406.05,382.27,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",709.46,658.19,1184.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",375.32,340.14,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",728.44,689.13,1206.8,10193964
```
