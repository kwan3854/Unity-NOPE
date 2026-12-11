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
| mixed 70/30 | baseline (hand-written) | 18.5 | 16.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 357.0 | 319.0 | 485 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 416.9 | 369.9 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 57.0 | 54.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 65.4 | 62.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 64.8 | 60.1 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 57.3 | 54.4 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 67.7 | 64.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 56.3 | 53.5 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 109.5 | 96.0 | 27 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.49,16.40,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",356.98,319.01,485.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",416.89,369.89,512.8,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",56.99,53.96,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",65.37,62.61,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",64.77,60.06,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",57.25,54.45,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",67.68,64.01,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",56.34,53.48,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",109.47,96.03,27.3,7083272
```
