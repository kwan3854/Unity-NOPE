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
| mixed 70/30 | baseline (hand-written) | 18.4 | 16.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 374.4 | 323.0 | 485 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 439.0 | 413.0 | 513 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 59.3 | 54.7 | 0 | ok |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 69.0 | 62.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 66.9 | 63.7 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads | 60.2 | 54.9 | 0 | ok |
| mixed 70/30 | NOPE 1.7.0, state overloads, value-tuple state | 71.1 | 64.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 57.3 | 53.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 110.7 | 93.6 | 28 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",18.42,16.78,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",374.37,322.97,485.3,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",438.98,412.98,513.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",59.27,54.66,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads, value-tuple state",69.01,62.44,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",66.88,63.65,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads",60.19,54.90,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.7.0, state overloads, value-tuple state",71.05,64.27,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",57.26,53.73,0.0,7083272
Mono player,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",110.69,93.58,27.5,7083272
```
