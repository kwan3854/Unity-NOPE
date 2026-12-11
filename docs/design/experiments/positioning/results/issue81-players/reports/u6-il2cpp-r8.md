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
| mixed 70/30 | baseline (hand-written) | 15.8 | 12.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 264.7 | 252.5 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 317.0 | 302.6 | 515 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 23.3 | 20.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 26.1 | 22.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 26.6 | 23.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 21.7 | 19.3 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 23.1 | 19.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 22.6 | 19.3 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 68.0 | 62.1 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",15.77,12.85,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",264.70,252.53,486.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",317.03,302.62,514.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",23.34,20.13,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",26.10,22.64,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",26.56,23.88,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",21.69,19.31,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",23.07,19.89,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",22.58,19.27,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",68.02,62.10,27.8,7083272
```
