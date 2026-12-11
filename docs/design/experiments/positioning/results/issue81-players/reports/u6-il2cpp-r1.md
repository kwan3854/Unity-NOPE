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
| mixed 70/30 | baseline (hand-written) | 14.7 | 13.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 273.1 | 252.4 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 331.7 | 301.5 | 514 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 23.2 | 20.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 25.6 | 23.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 26.8 | 23.5 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 21.5 | 18.0 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 22.1 | 19.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 22.6 | 19.4 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 70.1 | 60.6 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",14.72,13.11,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",273.08,252.44,486.3,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",331.67,301.48,513.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",23.23,20.07,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",25.62,23.05,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",26.78,23.50,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",21.55,17.98,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",22.06,19.30,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",22.61,19.38,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",70.07,60.60,27.5,7083272
```
