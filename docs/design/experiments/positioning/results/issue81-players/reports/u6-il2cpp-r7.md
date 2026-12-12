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
| mixed 70/30 | baseline (hand-written) | 15.3 | 13.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 277.0 | 247.4 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 335.2 | 309.4 | 515 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 23.3 | 21.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 26.0 | 23.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 27.2 | 24.8 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 21.3 | 17.5 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 22.9 | 19.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 21.9 | 19.3 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 68.4 | 62.2 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",15.31,13.36,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",277.01,247.37,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",335.21,309.36,514.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",23.31,21.03,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",26.05,23.91,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",27.22,24.77,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",21.27,17.50,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",22.86,19.76,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",21.89,19.35,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",68.41,62.21,28.0,7083272
```
