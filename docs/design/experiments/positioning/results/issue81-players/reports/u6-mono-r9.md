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
| mixed 70/30 | baseline (hand-written) | 18.3 | 15.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 344.0 | 324.6 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 401.8 | 373.9 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 59.3 | 55.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 66.5 | 62.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 64.6 | 59.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 57.5 | 54.4 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 67.6 | 63.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 56.5 | 53.5 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 102.6 | 94.6 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.27,15.59,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",343.96,324.60,485.8,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",401.79,373.91,513.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",59.31,55.54,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",66.51,62.46,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",64.62,59.87,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",57.48,54.36,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",67.64,63.60,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",56.54,53.52,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",102.64,94.57,27.5,7083272
```
