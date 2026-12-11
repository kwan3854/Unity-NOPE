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
| mixed 70/30 | baseline (hand-written) | 11.9 | 9.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 155.8 | 145.5 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 175.1 | 161.2 | 486 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 19.2 | 17.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 21.7 | 19.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 20.4 | 18.0 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 17.6 | 17.1 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 20.2 | 17.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 19.7 | 17.2 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 33.6 | 31.8 | 0 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",11.90,9.76,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",155.78,145.53,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",175.13,161.20,486.2,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",19.16,17.40,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",21.73,19.88,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",20.37,18.03,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",17.65,17.10,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",20.18,17.88,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",19.75,17.17,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",33.59,31.79,0.0,7083272
```
