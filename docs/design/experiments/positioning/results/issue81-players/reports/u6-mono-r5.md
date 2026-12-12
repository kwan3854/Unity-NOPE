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
| mixed 70/30 | baseline (hand-written) | 18.6 | 16.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 368.4 | 334.0 | 485 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 420.9 | 401.2 | 512 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 59.5 | 58.3 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 69.9 | 67.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 66.1 | 63.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 58.0 | 54.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 70.3 | 65.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 58.8 | 56.0 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 110.3 | 98.8 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.62,16.26,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",368.42,334.04,484.8,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",420.87,401.21,512.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",59.53,58.25,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",69.93,67.38,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",66.06,63.74,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",58.04,54.61,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",70.28,65.42,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",58.75,55.99,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",110.30,98.77,27.5,7083272
```
