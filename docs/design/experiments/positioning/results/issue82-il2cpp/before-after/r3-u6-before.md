## Unity 6000.0.85f2 player, IL2CPP

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono Unity IL2CPP (Dec 10 2026 06:18:33)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 4. Async pipeline, every step completes synchronously (cache hit) (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 44.8 | 42.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 78.5 | 74.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 78.5 | 75.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 58.3 | 55.2 | 0 | ok |
| mixed 70/30 | D: prototype Ensure, PR rest | 73.7 | 70.6 | 0 | ok |
| mixed 70/30 | D: prototype Bind, PR rest | 80.2 | 77.1 | 0 | ok |
| mixed 70/30 | D: prototype Map, PR rest | 69.2 | 64.4 | 0 | ok |
| mixed 70/30 | D: prototype Match, PR rest | 77.5 | 73.6 | 0 | ok |
| mixed 70/30 | D: PR again (after the prototype) | 77.3 | 74.4 | 0 | ok |
| mixed 70/30 | D: prototype again | 83.3 | 76.3 | 0 | ok |
| mixed 70/30 | D: baseline again | 44.4 | 42.2 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 771.6 | 737.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1700.7 | 1651.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1054.8 | 993.7 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2605.0 | 2511.1 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 275.0 | 260.8 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 511.5 | 494.4 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 525.9 | 511.5 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 517.8 | 504.7 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1463.5 | 1436.2 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2602.6 | 2506.7 | 0 | ok |
| all succeed | baseline: hand-written async Task | 889.5 | 860.7 | 1426 | ok |
| all succeed | CFE 3.7.0 on Task | 1553.9 | 1517.0 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",44.83,42.35,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",78.52,74.74,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",78.50,75.59,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",58.30,55.25,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Ensure, PR rest",73.71,70.55,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Bind, PR rest",80.22,77.06,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Map, PR rest",69.18,64.36,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype Match, PR rest",77.51,73.62,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: PR again (after the prototype)",77.34,74.43,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: prototype again",83.29,76.26,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","D: baseline again",44.36,42.17,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",771.55,737.18,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1700.72,1651.82,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1054.80,993.65,331.5,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2605.04,2511.10,707.5,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",275.02,260.85,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",511.47,494.37,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",525.87,511.51,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",517.77,504.68,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1463.46,1436.24,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2602.64,2506.74,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",889.54,860.69,1425.5,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1553.88,1517.04,2658.8,10193964
```
