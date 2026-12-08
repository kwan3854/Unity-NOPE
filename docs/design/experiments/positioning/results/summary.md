Minimum ns per operation over the timed iterations / bytes allocated per operation. Medians are in the source files: `results/coreclr-net9.md`, `results/unity-7000.0.0a23-coreclr-player.md`, `results/unity-6000.0.85f2-mono-jit.md`, `results/unity-6000.0.85f2-mono-player.md`, `results/unity-6000.0.85f2-il2cpp-player.md`.

**1. Sync purchase pipeline, enum error**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| mixed 70/30 | baseline (hand-written) | 3.8 / 0 B | 2.0 / 0 B | 12.0 / 0 B | 16.1 / 0 B | 13.1 / 0 B |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 24.1 / 224 B | 11.6 / 32 B | 89.6 / 416 B | 420 / 485 B | 106 / 486 B |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 25.5 / 224 B | 13.4 / 32 B | 100 / 437 B | 406 / 513 B | 134 / 514 B |
| mixed 70/30 | NOPE prototype, state overloads | 10.0 / 0 B | 9.9 / 0 B | 64.6 / 0 B | 71.6 / 0 B | 27.6 / 0 B |
| mixed 70/30 | NOPE prototype, struct functors | 4.5 / 0 B | 6.2 / 0 B | 57.7 / 0 B | 75.5 / 0 B | 28.8 / 0 B |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 11.7 / 0 B | 11.5 / 0 B | 63.4 / 0 B | 71.0 / 0 B | 27.9 / 0 B |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.2 / 0 B | 13.7 / 0 B | 80.9 / 21 B | 102 / 27 B | 55.0 / 28 B |
| all succeed | baseline (hand-written) | 3.6 / 0 B | 2.4 / 0 B | 10.5 / 0 B | 14.1 / 0 B | 7.7 / 0 B |
| all succeed | NOPE 1.4.1, static lambdas | 9.0 / 0 B | 9.5 / 0 B | 58.1 / 0 B | 65.0 / 0 B | 25.2 / 0 B |
| all succeed | CFE 3.7.0, static lambdas | 13.5 / 0 B | 11.4 / 0 B | 71.6 / 0 B | 80.8 / 0 B | 42.6 / 0 B |
| all fail at step 1 | baseline (hand-written) | 4.0 / 0 B | 3.2 / 0 B | 6.5 / 0 B | 7.1 / 0 B | 4.9 / 0 B |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 7.8 / 0 B | 7.1 / 0 B | 37.9 / 0 B | 45.4 / 0 B | 17.0 / 0 B |
| all fail at step 1 | CFE 3.7.0, static lambdas | 11.3 / 0 B | 8.9 / 0 B | 59.5 / 72 B | 122 / 95 B | 60.4 / 95 B |

**2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| string error | NOPE 1.4.1 Result<T,string> | 7.2 / 0 B | 6.7 / 0 B | 84.7 / 0 B | 180 / 0 B | 37.6 / 0 B |
| string error | CFE 3.7.0 Result<T> | 12.2 / 0 B | 10.1 / 0 B | 128 / 0 B | 229 / 0 B | 46.6 / 0 B |
| struct error (no IEquatable) | NOPE 1.4.1 | 7.4 / 0 B | 6.6 / 0 B | 77.3 / 0 B | 106 / 0 B | 32.4 / 0 B |
| struct error (no IEquatable) | CFE 3.7.0 | 29.9 / 113 B | 24.7 / 113 B | 383 / 360 B | 682 / 478 B | 395 / 404 B |
| struct error (IEquatable) | NOPE 1.4.1 | 7.5 / 0 B | 7.2 / 0 B | 77.7 / 0 B | 106 / 0 B | 32.1 / 0 B |
| struct error (IEquatable) | CFE 3.7.0 | 11.1 / 0 B | 9.2 / 0 B | 102 / 21 B | 135 / 27 B | 55.2 / 28 B |

**3. Maybe: dictionary lookup, filter, map, default**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| mixed ids | baseline (hand-written) | 3.7 / 0 B | 4.0 / 0 B | 10.4 / 0 B | 15.1 / 0 B | 8.1 / 0 B |
| mixed ids | NOPE 1.4.1 | 8.1 / 0 B | 4.0 / 0 B | 48.5 / 0 B | 65.5 / 0 B | 21.5 / 0 B |
| mixed ids | CFE 3.7.0 | 9.8 / 0 B | 5.6 / 0 B | 63.7 / 12 B | 76.4 / 15 B | 37.7 / 15 B |

**4. Async pipeline, every step completes synchronously (cache hit)**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| mixed 70/30 | baseline: hand-written async UniTask | 33.4 / 0 B | 37.9 / 0 B | 112 / 0 B | 134 / 0 B | 43.4 / 0 B |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 67.8 / 0 B | 60.8 / 0 B | 265 / 0 B | 309 / 0 B | 95.0 / 0 B |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 34.7 / 0 B | 36.5 / 0 B | 171 / 0 B | 209 / 0 B | 62.9 / 0 B |
| mixed 70/30 | baseline: hand-written async Task | 29.6 / 220 B | 29.6 / 220 B | 180 / 244 B | 493 / 283 B | 939 / 332 B |
| mixed 70/30 | CFE 3.7.0 on Task | 65.7 / 484 B | 61.7 / 484 B | 477 / 544 B | 1113 / 627 B | 2370 / 708 B |
| mixed 70/30 | baseline: hand-written async ValueTask | 45.7 / 0 B | 41.0 / 0 B | n/a | n/a | n/a |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 90.0 / 0 B | 83.0 / 0 B | n/a | n/a | n/a |

**5. Async pipeline, two real suspensions per operation**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|
| all succeed | baseline: hand-written async UniTask | 127 / 0 B | 124 / 0 B | 486 / 0 B | 702 / 0 B | 269 / 0 B |
| all succeed | NOPE 1.4.1 on UniTask | 238 / 0 B | 243 / 0 B | 915 / 0 B | 1286 / 0 B | 478 / 0 B |
| all succeed | NOPE prototype, sync fast path on UniTask | 264 / 0 B | 254 / 0 B | 933 / 0 B | 1345 / 0 B | 484 / 0 B |
| all succeed | baseline: hand-written async Task | 156 / 544 B | 230 / 544 B | 903 / 1176 B | 2315 / 1407 B | 840 / 1425 B |
| all succeed | CFE 3.7.0 on Task | 294 / 968 B | 380 / 968 B | 1667 / 2200 B | 4154 / 2607 B | 1487 / 2658 B |
| all succeed | baseline: hand-written async ValueTask | 171 / 464 B | 228 / 464 B | n/a | n/a | n/a |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 346 / 1056 B | 423 / 1056 B | n/a | n/a | n/a |
