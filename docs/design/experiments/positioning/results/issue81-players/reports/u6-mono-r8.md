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
| mixed 70/30 | baseline (hand-written) | 18.7 | 16.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 380.7 | 354.8 | 485 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 432.9 | 414.6 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 59.5 | 56.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 69.9 | 67.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 66.3 | 64.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 60.0 | 57.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 70.3 | 67.2 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 59.1 | 56.4 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 110.8 | 102.9 | 27 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.67,16.19,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",380.68,354.77,485.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",432.89,414.56,512.5,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",59.47,56.76,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",69.87,67.07,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",66.30,64.67,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",60.05,57.57,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",70.32,67.21,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",59.07,56.37,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",110.85,102.95,27.0,7083272
```
