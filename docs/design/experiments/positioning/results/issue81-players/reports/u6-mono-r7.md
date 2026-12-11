## Unity 6000.0.85f2 player, Mono player

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono 6.13.0 (explicit/31fc4219)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (Mono player)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 19.1 | 16.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 376.5 | 357.4 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 424.0 | 386.5 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 59.7 | 57.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 69.9 | 67.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 66.5 | 63.5 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 59.9 | 57.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 70.5 | 67.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 59.1 | 56.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 113.1 | 103.7 | 27 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",19.11,16.93,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",376.49,357.37,485.5,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",423.97,386.54,513.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",59.75,57.48,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",69.86,67.60,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",66.53,63.54,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",59.88,57.56,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",70.48,67.42,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",59.12,56.71,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",113.06,103.69,27.3,7083272
```
