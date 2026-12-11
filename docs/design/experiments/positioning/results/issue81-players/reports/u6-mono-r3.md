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
| mixed 70/30 | baseline (hand-written) | 18.5 | 17.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 369.1 | 336.7 | 486 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 428.3 | 371.9 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 57.6 | 53.9 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 68.7 | 63.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 65.8 | 59.6 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 59.1 | 55.2 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 70.6 | 64.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 59.0 | 53.3 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 113.6 | 96.9 | 27 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.51,16.97,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",369.12,336.73,485.5,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",428.31,371.86,513.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",57.65,53.86,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",68.65,63.43,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",65.76,59.58,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",59.06,55.16,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",70.62,63.97,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",58.97,53.31,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",113.64,96.88,27.3,7083272
```
