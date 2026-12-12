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
| mixed 70/30 | baseline (hand-written) | 2.4 | 2.1 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 13.0 | 11.7 | 32 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 15.0 | 13.2 | 32 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 11.2 | 9.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 11.6 | 9.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 5.9 | 4.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 11.2 | 10.1 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 10.9 | 9.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 13.2 | 11.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.3 | 13.5 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",2.38,2.13,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",13.01,11.70,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",15.01,13.25,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",11.16,9.83,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",11.57,9.81,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",5.89,4.60,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",11.24,10.15,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",10.90,9.19,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",13.15,11.72,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",15.26,13.47,0.0,7083272
```
