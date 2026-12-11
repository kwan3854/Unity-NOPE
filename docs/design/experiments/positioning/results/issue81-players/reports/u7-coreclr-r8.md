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
| mixed 70/30 | baseline (hand-written) | 2.6 | 2.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 14.0 | 11.1 | 32 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 16.2 | 13.2 | 32 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 12.3 | 9.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 12.0 | 9.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 6.1 | 4.8 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 12.4 | 10.0 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 12.2 | 9.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 14.2 | 12.4 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 16.4 | 14.2 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",2.58,2.39,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",13.97,11.05,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",16.24,13.20,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",12.28,9.75,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",11.96,9.85,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",6.13,4.76,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",12.36,9.97,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",12.18,9.94,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",14.17,12.45,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",16.37,14.22,0.0,7083272
```
