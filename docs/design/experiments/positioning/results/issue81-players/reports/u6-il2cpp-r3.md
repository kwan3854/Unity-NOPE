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
| mixed 70/30 | baseline (hand-written) | 14.9 | 13.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 246.1 | 218.3 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 294.8 | 268.4 | 514 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 23.0 | 20.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 25.4 | 22.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 27.7 | 24.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 20.3 | 17.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 22.5 | 19.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 22.5 | 19.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 66.9 | 59.9 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",14.94,13.72,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",246.09,218.33,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",294.78,268.41,514.3,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",23.03,20.12,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",25.38,22.91,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",27.72,24.58,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",20.26,17.62,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",22.45,19.68,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",22.48,19.66,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",66.85,59.87,27.5,7083272
```
