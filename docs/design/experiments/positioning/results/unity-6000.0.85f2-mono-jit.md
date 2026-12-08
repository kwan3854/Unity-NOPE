## Unity Mono (6.13.0 (explicit/31fc4219 Fri Oct 23 00:42:52 UTC 2026))

- OS / arch: Unix 25.4.0.0 / Arm64
- Round: 1 (NOPE 1.4.1 at `04779a1`, first-round harness; not rerun at `022f845` — its sync fast-path row is the unguarded prototype)
- NOPE: package sources at `04779a1` (1.4.1), compiled with NOPE_UNITASK
- CSharpFunctionalExtensions: CSharpFunctionalExtensions 3.7.0 (.NETStandard,Version=v2.0)
- UniTask: UniTask 2.5.10+7c0f199fe0d3fc528024488ccd671e6c7b27745b (.NETStandard,Version=v2.0)
- Harness: 3 passes over the list, each with 15 iterations of about 100 ms per row after warm-up; median and minimum ns/op over all 45 samples of a row; B/op is the minimum of the fixed-size allocation passes.

### 1. Sync purchase pipeline, enum error (Mono)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 12.4 | 12.0 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 91.8 | 89.6 | 416 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 107.4 | 100.4 | 437 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 66.2 | 64.6 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 59.3 | 57.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 64.2 | 63.4 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 82.7 | 80.9 | 21 | ok |
| all succeed | baseline (hand-written) | 10.9 | 10.5 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 60.8 | 58.1 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 75.2 | 71.6 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 6.9 | 6.5 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 39.8 | 37.9 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 61.3 | 59.5 | 72 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (Mono)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 88.8 | 84.7 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 140.0 | 128.5 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 82.9 | 77.3 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 399.4 | 383.3 | 360 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 79.4 | 77.7 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 104.8 | 101.7 | 21 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (Mono)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 10.9 | 10.4 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 50.3 | 48.5 | 0 | ok |
| mixed ids | CFE 3.7.0 | 65.3 | 63.7 | 12 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (Mono)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 115.1 | 112.3 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 272.9 | 265.4 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 176.6 | 170.8 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 183.9 | 179.6 | 244 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 495.5 | 476.8 | 544 | ok |

### 5. Async pipeline, two real suspensions per operation (Mono)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 546.7 | 485.9 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 1079.2 | 915.3 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 991.3 | 933.0 | 0 | ok |
| all succeed | baseline: hand-written async Task | 933.1 | 902.6 | 1176 | ok |
| all succeed | CFE 3.7.0 on Task | 1741.8 | 1666.8 | 2200 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
Mono,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",12.45,11.99,0.0,7083272
Mono,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",91.81,89.63,416.0,7083272
Mono,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",107.40,100.44,437.1,7083272
Mono,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",66.16,64.59,0.0,7083272
Mono,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",59.28,57.69,0.0,7083272
Mono,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",64.18,63.40,0.0,7083272
Mono,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",82.71,80.86,21.1,7083272
Mono,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",10.91,10.54,0.0,10193964
Mono,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",60.83,58.08,0.0,10193964
Mono,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",75.25,71.61,0.0,10193964
Mono,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",6.86,6.53,0.0,-4096
Mono,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",39.78,37.85,0.0,-4096
Mono,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",61.29,59.51,72.0,-4096
Mono,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",88.84,84.67,0.0,7068120
Mono,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",140.03,128.48,0.0,7068120
Mono,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",82.91,77.31,0.0,7083272
Mono,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",399.44,383.26,359.7,7083272
Mono,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",79.39,77.72,0.0,7083272
Mono,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",104.80,101.73,21.1,7083272
Mono,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",10.85,10.41,0.0,2955872
Mono,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",50.28,48.48,0.0,2955872
Mono,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",65.31,63.68,11.9,2955872
Mono,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",115.06,112.27,0.0,9769752
Mono,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",272.91,265.38,0.0,9769752
Mono,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",176.62,170.78,0.0,9769752
Mono,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",183.93,179.65,243.6,9769752
Mono,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",495.51,476.75,543.7,9769752
Mono,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",546.74,485.90,0.0,10193964
Mono,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",1079.18,915.30,0.0,10193964
Mono,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",991.32,932.96,0.0,10193964
Mono,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",933.07,902.60,1176.0,10193964
Mono,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",1741.85,1666.83,2200.0,10193964
```

### 6. Thread affinity after background work (simulated Unity main thread)

`Task.Run(parse).Map(...).Tap(updateUi)`: how many of 20 runs executed the `Tap` lambda off the main thread.

| Configuration | Lambda ran off the main thread |
|---|---:|
| CFE 3.7.0 on Task, default (`DefaultConfigureAwait = false`) | 20 / 20 |
| CFE 3.7.0 on Task, `Result.Configuration.DefaultConfigureAwait = true` | 0 / 20 |
| NOPE 1.4.1 on UniTask (`Task.Run(...).AsUniTask()`) | 0 / 20 |
