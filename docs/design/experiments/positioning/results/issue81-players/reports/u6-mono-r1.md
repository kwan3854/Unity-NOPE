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
| mixed 70/30 | baseline (hand-written) | 18.7 | 16.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 395.6 | 368.4 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 449.0 | 429.7 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 59.2 | 57.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 69.5 | 67.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 66.2 | 62.4 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 58.7 | 56.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 70.7 | 67.9 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 59.1 | 56.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 115.0 | 104.4 | 27 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.72,16.41,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",395.61,368.40,485.5,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",449.04,429.65,513.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",59.23,57.04,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",69.54,67.47,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",66.24,62.37,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",58.71,56.57,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",70.73,67.91,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",59.11,56.71,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",115.03,104.39,27.3,7083272
```
