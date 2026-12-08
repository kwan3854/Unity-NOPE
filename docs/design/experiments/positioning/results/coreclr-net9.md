## .NET 9.0.3 (CoreCLR)

- OS / arch: Darwin 25.4.0 Darwin Kernel Version 25.4.0: Thu Mar 19 19:33:25 PDT 2026; root:xnu-12377.101.15~1/RELEASE_ARM64_T6041 / Arm64
- NOPE: package sources at this commit (1.4.1), compiled with NOPE_UNITASK
- CSharpFunctionalExtensions: CSharpFunctionalExtensions 3.7.0 (.NETCoreApp,Version=v8.0)
- UniTask: UniTask 2.5.10+7c0f199fe0d3fc528024488ccd671e6c7b27745b (.NETCoreApp,Version=v7.0)
- Harness: 3 passes over the list, each with 15 iterations of about 100 ms per row after warm-up; median and minimum ns/op over all 45 samples of a row; B/op is the minimum of the fixed-size allocation passes.

### 1. Sync purchase pipeline, enum error (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 4.0 | 3.8 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 24.9 | 24.1 | 224 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 26.1 | 25.5 | 224 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 10.3 | 10.0 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 4.6 | 4.5 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 11.8 | 11.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.5 | 15.2 | 0 | ok |
| all succeed | baseline (hand-written) | 3.8 | 3.6 | 0 | ok |
| all succeed | NOPE 1.4.1, static lambdas | 10.1 | 9.0 | 0 | ok |
| all succeed | CFE 3.7.0, static lambdas | 13.7 | 13.5 | 0 | ok |
| all fail at step 1 | baseline (hand-written) | 4.1 | 4.0 | 0 | ok |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 7.9 | 7.8 | 0 | ok |
| all fail at step 1 | CFE 3.7.0, static lambdas | 11.8 | 11.3 | 0 | ok |

### 2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30) (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| string error | NOPE 1.4.1 Result<T,string> | 7.3 | 7.1 | 0 | ok |
| string error | CFE 3.7.0 Result<T> | 12.4 | 12.2 | 0 | ok |
| struct error (no IEquatable) | NOPE 1.4.1 | 7.5 | 7.4 | 0 | ok |
| struct error (no IEquatable) | CFE 3.7.0 | 30.4 | 29.9 | 113 | ok |
| struct error (IEquatable) | NOPE 1.4.1 | 7.5 | 7.5 | 0 | ok |
| struct error (IEquatable) | CFE 3.7.0 | 11.5 | 11.1 | 0 | ok |

### 3. Maybe: dictionary lookup, filter, map, default (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed ids | baseline (hand-written) | 3.8 | 3.7 | 0 | ok |
| mixed ids | NOPE 1.4.1 | 8.3 | 8.1 | 0 | ok |
| mixed ids | CFE 3.7.0 | 10.0 | 9.8 | 0 | ok |

### 4. Async pipeline, every step completes synchronously (cache hit) (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline: hand-written async UniTask | 35.7 | 33.4 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 71.5 | 67.8 | 0 | ok |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 36.2 | 34.7 | 0 | ok |
| mixed 70/30 | baseline: hand-written async Task | 30.5 | 29.6 | 220 | ok |
| mixed 70/30 | CFE 3.7.0 on Task | 67.1 | 65.7 | 484 | ok |
| mixed 70/30 | baseline: hand-written async ValueTask | 47.2 | 45.7 | 0 | ok |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 104.0 | 90.0 | 0 | ok |

### 5. Async pipeline, two real suspensions per operation (CoreCLR)

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| all succeed | baseline: hand-written async UniTask | 131.5 | 126.7 | 0 | ok |
| all succeed | NOPE 1.4.1 on UniTask | 249.0 | 237.9 | 0 | ok |
| all succeed | NOPE prototype, sync fast path on UniTask | 269.8 | 263.8 | 0 | ok |
| all succeed | baseline: hand-written async Task | 162.9 | 156.3 | 544 | ok |
| all succeed | CFE 3.7.0 on Task | 305.5 | 294.4 | 968 | ok |
| all succeed | baseline: hand-written async ValueTask | 179.9 | 170.6 | 464 | ok |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 364.3 | 346.2 | 1056 | ok |

```csv
runtime,group,scenario,lib,median_ns_per_op,min_ns_per_op,bytes_per_op,checksum
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","baseline (hand-written)",3.99,3.83,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, capturing lambdas",24.94,24.15,224.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, capturing lambdas",26.05,25.46,224.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, state overloads",10.27,9.96,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE prototype, struct functors",4.58,4.51,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","NOPE 1.4.1, static lambdas",11.81,11.68,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","mixed 70/30","CFE 3.7.0, static lambdas",15.53,15.19,0.0,7083272
CoreCLR,"1. Sync purchase pipeline, enum error","all succeed","baseline (hand-written)",3.81,3.56,0.0,10193964
CoreCLR,"1. Sync purchase pipeline, enum error","all succeed","NOPE 1.4.1, static lambdas",10.05,9.02,0.0,10193964
CoreCLR,"1. Sync purchase pipeline, enum error","all succeed","CFE 3.7.0, static lambdas",13.71,13.50,0.0,10193964
CoreCLR,"1. Sync purchase pipeline, enum error","all fail at step 1","baseline (hand-written)",4.07,4.00,0.0,-4096
CoreCLR,"1. Sync purchase pipeline, enum error","all fail at step 1","NOPE 1.4.1, static lambdas",7.91,7.78,0.0,-4096
CoreCLR,"1. Sync purchase pipeline, enum error","all fail at step 1","CFE 3.7.0, static lambdas",11.78,11.30,0.0,-4096
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","NOPE 1.4.1 Result<T,string>",7.34,7.15,0.0,7068120
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","string error","CFE 3.7.0 Result<T>",12.44,12.18,0.0,7068120
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","NOPE 1.4.1",7.53,7.42,0.0,7083272
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (no IEquatable)","CFE 3.7.0",30.38,29.90,112.9,7083272
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","NOPE 1.4.1",7.54,7.48,0.0,7083272
CoreCLR,"2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)","struct error (IEquatable)","CFE 3.7.0",11.53,11.14,0.0,7083272
CoreCLR,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","baseline (hand-written)",3.81,3.73,0.0,2955872
CoreCLR,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","NOPE 1.4.1",8.30,8.05,0.0,2955872
CoreCLR,"3. Maybe: dictionary lookup, filter, map, default","mixed ids","CFE 3.7.0",10.02,9.81,0.0,2955872
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async UniTask",35.65,33.44,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE 1.4.1 on UniTask",71.54,67.81,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","NOPE prototype, sync fast path on UniTask",36.18,34.68,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async Task",30.49,29.63,220.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on Task",67.11,65.69,483.5,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","baseline: hand-written async ValueTask",47.22,45.72,0.0,9769752
CoreCLR,"4. Async pipeline, every step completes synchronously (cache hit)","mixed 70/30","CFE 3.7.0 on ValueTask (net8.0 asset only)",104.04,89.99,0.0,9769752
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async UniTask",131.47,126.70,0.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE 1.4.1 on UniTask",248.96,237.92,0.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","NOPE prototype, sync fast path on UniTask",269.80,263.78,0.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async Task",162.89,156.32,544.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on Task",305.54,294.41,968.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","baseline: hand-written async ValueTask",179.89,170.60,464.0,10193964
CoreCLR,"5. Async pipeline, two real suspensions per operation","all succeed","CFE 3.7.0 on ValueTask (net8.0 asset only)",364.31,346.20,1056.0,10193964
```

### 6. Thread affinity after background work (simulated Unity main thread)

`Task.Run(parse).Map(...).Tap(updateUi)`: how many of 20 runs executed the `Tap` lambda off the main thread.

| Configuration | Lambda ran off the main thread |
|---|---:|
| CFE 3.7.0 on Task, default (`DefaultConfigureAwait = false`) | 20 / 20 |
| CFE 3.7.0 on Task, `Result.Configuration.DefaultConfigureAwait = true` | 0 / 20 |
| NOPE 1.4.1 on UniTask (`Task.Run(...).AsUniTask()`) | 0 / 20 |
