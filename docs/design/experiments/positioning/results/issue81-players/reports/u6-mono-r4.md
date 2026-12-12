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
| mixed 70/30 | baseline (hand-written) | 18.1 | 14.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 336.4 | 305.6 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 407.7 | 360.0 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 57.0 | 53.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 65.9 | 63.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 63.8 | 59.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 56.8 | 53.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 66.5 | 60.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 54.6 | 53.3 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 98.8 | 93.7 | 27 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.11,14.42,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",336.38,305.62,485.5,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",407.71,359.97,513.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",57.00,53.53,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",65.89,63.13,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",63.75,59.89,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",56.81,53.91,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",66.53,60.60,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",54.57,53.34,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",98.81,93.70,27.3,7083272
```
