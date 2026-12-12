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
| mixed 70/30 | baseline (hand-written) | 11.8 | 10.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 160.9 | 142.1 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 177.6 | 161.8 | 487 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 20.1 | 18.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 22.5 | 21.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 20.4 | 19.2 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 18.3 | 15.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 20.3 | 18.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 19.8 | 16.8 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 33.8 | 32.0 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",11.78,9.95,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",160.93,142.08,486.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",177.64,161.83,486.8,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",20.13,18.69,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",22.51,21.42,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",20.43,19.19,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",18.31,15.73,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",20.33,18.94,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",19.85,16.75,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",33.81,31.95,0.0,7083272
```
