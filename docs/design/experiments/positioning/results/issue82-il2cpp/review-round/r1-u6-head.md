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
| mixed 70/30 | baseline: hand-written async UniTask | 46.7 | 43.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 82.3 | 74.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 61.3 | 56.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 75.2 | 69.1 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Awaitable | 798.7 | 735.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | 1761.1 | 1711.3 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 1053.7 | 1007.5 | 332 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 2598.0 | 2503.9 | 708 | ok |

### 5. Async pipeline, two real suspensions per operation (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 295.0 | 283.5 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 521.4 | 505.8 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 520.6 | 501.4 | 0 | ok |
| all succeed | NOPE prototype, fast path without the exception guard | 538.5 | 518.0 | 0 | ok |
| all succeed | baseline: hand-written async Awaitable | 1506.3 | 1456.8 | 0 | ok |
| all succeed | NOPE 1.4.1 on Awaitable | 2669.8 | 2556.7 | 0 | ok |
| all succeed | baseline: hand-written async Task | 920.9 | 867.4 | 1425 | ok |
| all succeed | CFE 3.7.0 on Task | 1612.4 | 1556.9 | 2659 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",46.70,43.71,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",82.33,74.29,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",61.28,56.55,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, fast path without the exception guard",75.22,69.13,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Awaitable",798.68,735.89,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on Awaitable",1761.11,1711.30,0.0,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",1053.70,1007.45,331.8,9769752
IL2CPP,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",2597.97,2503.95,707.8,9769752
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",295.01,283.47,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",521.45,505.85,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",520.62,501.40,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, fast path without the exception guard",538.54,517.99,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Awaitable",1506.34,1456.76,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on Awaitable",2669.77,2556.71,0.0,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",920.87,867.40,1425.3,10193964
IL2CPP,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1612.40,1556.93,2658.8,10193964
```
