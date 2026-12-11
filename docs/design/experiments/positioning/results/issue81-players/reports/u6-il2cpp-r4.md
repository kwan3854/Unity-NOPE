## Unity 6000.0.85f2 player, IL2CPP

- Variant: NOPE + CFE + NOPE Awaitable backend
- Platform: OSXPlayer, Apple M4 Max
- Runtime: Mono Unity IL2CPP (Dec 10 2026 06:18:33)
- Allocation probe: heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- Harness: 1024 operations per frame; 5 passes over the list; first pass warms up in 6 rounds of 40 frames with 120 ms pauses; allocation over 16 frames per pass (minimum); 15 timed iterations of 16 frames per pass; median and minimum over all 75 samples of a row.
- Base async check: 4
- Destroyed UnityEngine.Object: `go == null` is True; `(object)go == null` is False; NOPE `Maybe<GameObject>.From(go).HasValue` is True; CFE `Maybe<GameObject>.From(go).HasValue` is True
- A callback that throws on an already-completed source: NOPE 1.4.1: observed when the task is awaited; fast-path prototype: observed when the task is awaited; prototype without the guard: thrown by the operator call

### 1. Sync purchase pipeline, enum error (IL2CPP)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 15.5 | 13.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 257.5 | 244.1 | 487 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 307.2 | 300.6 | 514 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 23.6 | 21.2 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 26.1 | 22.1 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 27.3 | 24.8 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 21.6 | 19.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 23.1 | 22.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 23.0 | 21.5 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 67.7 | 63.9 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",15.49,13.59,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",257.53,244.10,486.5,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",307.21,300.64,514.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",23.59,21.17,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",26.09,22.11,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",27.30,24.83,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",21.58,19.71,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",23.09,22.35,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",23.03,21.47,0.0,7083272
IL2CPP,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",67.69,63.89,27.5,7083272
```
