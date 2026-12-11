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
| mixed 70/30 | baseline (hand-written) | 13.8 | 12.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 252.6 | 230.9 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 302.0 | 283.4 | 515 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 22.8 | 19.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 25.2 | 24.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 26.7 | 24.0 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 20.2 | 18.0 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 22.0 | 19.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 21.7 | 19.4 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 66.5 | 59.5 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",13.76,12.25,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",252.63,230.86,486.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",301.99,283.44,514.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",22.78,19.88,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",25.20,23.97,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",26.65,24.03,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",20.21,18.04,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",22.03,19.69,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",21.71,19.37,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",66.50,59.55,27.8,7083272
```
