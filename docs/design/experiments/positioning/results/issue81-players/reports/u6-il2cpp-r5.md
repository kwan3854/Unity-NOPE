## Unity 6000.0.85f2 player, IL2CPP

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono Unity IL2CPP (Dec 10 2026 06:18:33)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 15.3 | 12.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 239.8 | 232.2 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 295.5 | 281.9 | 514 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 24.0 | 22.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 26.0 | 25.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 25.9 | 23.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 21.3 | 17.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 23.1 | 19.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 22.2 | 19.0 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 66.2 | 62.0 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",15.33,12.45,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",239.79,232.24,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",295.51,281.92,514.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",24.00,22.36,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",25.98,25.29,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",25.94,23.67,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",21.31,17.90,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",23.06,19.74,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",22.24,19.00,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",66.24,62.04,27.5,7083272
```
