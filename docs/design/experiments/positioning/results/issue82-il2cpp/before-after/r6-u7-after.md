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
| mixed 70/30 | baseline: hand-written async UniTask | 38.6 | 36.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 63.3 | 59.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 56.9 | 53.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 54.6 | 49.6 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 63.5 | 60.0 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 58.1 | 53.8 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 62.3 | 58.2 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 64.4 | 60.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 63.0 | 58.1 | 0 | ok |
| mixed 70/30 | D: prototype again | 57.2 | 53.5 | 0 | ok |
| mixed 70/30 | D: baseline again | 38.6 | 36.6 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 342.2 | 324.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 729.5 | 708.5 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 117.5 | 91.4 | 282 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 251.6 | 214.1 | 610 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 66.6 | 61.1 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 139.1 | 129.0 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 210.5 | 197.0 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 390.8 | 380.0 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 396.7 | 383.6 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 387.0 | 369.8 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 605.4 | 582.6 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 1108.2 | 1075.9 | 0 | ok |
| all succeed | baseline: hand-written async Task | 403.8 | 378.8 | 697 | ok |
| all succeed | CFE 3.7.0 on Task | 715.6 | 655.9 | 1184 | ok |
| all succeed | baseline: hand-written async ValueTask | 378.7 | 341.7 | 536 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 750.4 | 686.9 | 1207 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",38.58,36.93,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",63.34,58.95,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",56.87,53.16,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",54.61,49.65,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",63.51,59.97,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",58.06,53.83,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",62.29,58.24,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",64.39,60.60,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",63.03,58.09,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",57.18,53.46,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",38.57,36.65,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",342.23,324.25,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",729.51,708.50,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",117.50,91.43,281.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",251.61,214.05,610.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",66.55,61.11,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",139.08,129.03,0.0,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",210.45,196.96,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",390.81,380.00,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",396.74,383.63,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",387.04,369.84,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",605.40,582.57,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",1108.24,1075.90,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",403.77,378.77,696.8,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",715.60,655.95,1184.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",378.75,341.72,536.2,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",750.44,686.88,1206.8,10193964
```
