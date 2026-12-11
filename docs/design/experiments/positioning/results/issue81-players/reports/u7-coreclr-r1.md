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
| mixed 70/30 | baseline (hand-written) | 2.3 | 2.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 12.8 | 11.4 | 32 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 14.8 | 13.2 | 32 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 11.3 | 10.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 11.6 | 10.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 4.8 | 4.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 11.0 | 9.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 11.7 | 10.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 12.9 | 11.5 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 14.5 | 13.5 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",2.27,2.03,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",12.85,11.41,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",14.84,13.25,32.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",11.34,10.22,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",11.56,10.12,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",4.83,4.60,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",10.98,9.95,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",11.67,9.97,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",12.92,11.51,0.0,7083272
CoreCLR player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",14.45,13.50,0.0,7083272
```
