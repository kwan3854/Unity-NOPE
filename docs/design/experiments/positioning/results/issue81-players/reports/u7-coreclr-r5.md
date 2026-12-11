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
| mixed 70/30 | baseline (hand-written) | 2.6 | 2.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 14.5 | 11.4 | 32 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 16.9 | 15.1 | 32 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 12.5 | 10.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 12.3 | 11.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 6.4 | 4.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 12.3 | 11.8 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 12.3 | 9.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 14.3 | 13.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 16.5 | 12.9 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",2.60,2.54,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",14.45,11.42,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",16.85,15.12,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",12.51,10.81,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",12.25,11.02,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",6.38,4.71,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",12.29,11.77,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",12.28,9.78,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",14.28,13.72,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",16.46,12.95,0.0,7083272
```
