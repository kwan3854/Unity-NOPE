## Unity 7000.0.0a23 player, IL2CPP

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: .NET 10.0.10-dev
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 11.2 | 9.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 170.0 | 154.4 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 190.2 | 164.2 | 486 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 19.7 | 17.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 22.0 | 19.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 20.3 | 17.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 17.9 | 16.0 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 20.3 | 17.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 19.8 | 17.9 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 35.7 | 31.9 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",11.17,9.60,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",170.03,154.37,486.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",190.19,164.19,486.2,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",19.72,17.86,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",22.00,19.67,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",20.32,17.85,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",17.85,15.96,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",20.27,17.55,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",19.80,17.85,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",35.69,31.94,0.0,7083272
```
