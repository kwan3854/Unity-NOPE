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
| mixed 70/30 | baseline (hand-written) | 10.9 | 9.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 154.2 | 141.7 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 166.3 | 155.5 | 486 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 19.3 | 17.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 21.8 | 19.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 20.3 | 17.4 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 17.7 | 15.8 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 19.9 | 17.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 19.6 | 17.1 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 36.2 | 32.1 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",10.93,9.50,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",154.16,141.73,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",166.29,155.50,486.2,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",19.26,17.31,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",21.76,19.51,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",20.26,17.45,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",17.65,15.79,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",19.91,17.58,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",19.58,17.14,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",36.18,32.09,0.0,7083272
```
