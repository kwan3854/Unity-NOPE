## Unity 7000.0.0a23 player, CoreCLR player

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: .NET 10.0.10-dev
- Allocation probe: GC.GetAllocatedBytesForCurrentThread
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (CoreCLR player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 2.3 | 2.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 13.3 | 12.8 | 32 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 15.4 | 13.8 | 32 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 11.0 | 10.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 11.1 | 10.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 5.8 | 5.3 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 11.3 | 10.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 11.0 | 10.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 12.8 | 11.4 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.3 | 14.6 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",2.34,2.29,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",13.32,12.77,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",15.40,13.78,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",11.05,10.77,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",11.14,10.77,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",5.82,5.32,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",11.33,10.86,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",11.04,10.76,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",12.85,11.42,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",15.27,14.59,0.0,7083272
```
