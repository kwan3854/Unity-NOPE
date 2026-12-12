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
| mixed 70/30 | baseline (hand-written) | 10.8 | 9.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 166.0 | 147.2 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 184.7 | 166.2 | 486 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 19.5 | 17.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 22.6 | 20.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 19.8 | 18.1 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 18.1 | 16.0 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 20.1 | 17.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 19.7 | 17.2 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 34.4 | 31.4 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",10.80,9.68,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",166.00,147.19,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",184.72,166.17,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",19.52,17.21,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",22.64,19.98,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",19.79,18.13,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",18.14,15.96,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",20.13,17.31,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",19.68,17.25,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",34.43,31.40,0.0,7083272
```
