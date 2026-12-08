Minimum ns per operation over the timed iterations / bytes allocated per operation. Medians are in the source files: `results/coreclr-net9.md`, `results/unity-7000.0.0a23-coreclr-player.md`, `results/unity-6000.0.85f2-mono-jit.md` (Round 1 at `04779a1`; its fast-path row is the unguarded prototype), `results/unity-6000.0.85f2-mono-player.md`, `results/unity-6000.0.85f2-il2cpp-player.md`, `results/unity-7000.0.0a23-il2cpp-player.md` (all other columns: Round 2 at `022f845`).

**1. Sync purchase pipeline, enum error**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| mixed 70/30 | baseline (hand-written) | 3.9 / 0 B | 2.1 / 0 B | 12.0 / 0 B | 15.8 / 0 B | 11.8 / 0 B | 10.2 / 0 B |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 24.6 / 224 B | 11.3 / 32 B | 89.6 / 416 B | 400 / 484 B | 97.6 / 486 B | 89.2 / 486 B |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 26.7 / 224 B | 13.2 / 32 B | 100 / 437 B | 408 / 511 B | 127 / 514 B | 97.2 / 486 B |
| mixed 70/30 | NOPE prototype, state overloads | 10.3 / 0 B | 9.9 / 0 B | 64.6 / 0 B | 75.8 / 0 B | 26.8 / 0 B | 23.5 / 0 B |
| mixed 70/30 | NOPE prototype, state overloads, value-tuple state | 10.7 / 0 B | 10.2 / 0 B | n/a | 88.3 / 0 B | 29.5 / 0 B | 26.5 / 0 B |
| mixed 70/30 | NOPE prototype, struct functors | 4.6 / 0 B | 6.4 / 0 B | 57.7 / 0 B | 79.4 / 0 B | 28.3 / 0 B | 23.3 / 0 B |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 12.2 / 0 B | 11.7 / 0 B | 63.4 / 0 B | 73.7 / 0 B | 28.6 / 0 B | 24.8 / 0 B |
| mixed 70/30 | CFE 3.7.0, static lambdas | 15.6 / 0 B | 13.9 / 0 B | 80.9 / 21 B | 99.1 / 27 B | 57.1 / 27 B | 32.9 / 0 B |
| all succeed | baseline (hand-written) | 3.8 / 0 B | 2.4 / 0 B | 10.5 / 0 B | 14.3 / 0 B | 8.3 / 0 B | 7.3 / 0 B |
| all succeed | NOPE 1.4.1, static lambdas | 9.4 / 0 B | 9.7 / 0 B | 58.1 / 0 B | 68.8 / 0 B | 25.6 / 0 B | 21.7 / 0 B |
| all succeed | CFE 3.7.0, static lambdas | 13.8 / 0 B | 11.6 / 0 B | 71.6 / 0 B | 80.7 / 0 B | 44.1 / 0 B | 30.4 / 0 B |
| all fail at step 1 | baseline (hand-written) | 4.1 / 0 B | 3.2 / 0 B | 6.5 / 0 B | 7.1 / 0 B | 5.2 / 0 B | 5.4 / 0 B |
| all fail at step 1 | NOPE 1.4.1, static lambdas | 8.0 / 0 B | 7.1 / 0 B | 37.9 / 0 B | 45.9 / 0 B | 17.5 / 0 B | 15.4 / 0 B |
| all fail at step 1 | CFE 3.7.0, static lambdas | 11.9 / 0 B | 9.1 / 0 B | 59.5 / 72 B | 119 / 95 B | 63.3 / 95 B | 21.1 / 0 B |

**2. Sync purchase pipeline, other error payloads (static lambdas, mixed 70/30)**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| string error | NOPE 1.4.1 Result<T,string> | 7.5 / 0 B | 7.0 / 0 B | 84.7 / 0 B | 179 / 0 B | 37.6 / 0 B | 31.0 / 0 B |
| string error | CFE 3.7.0 Result<T> | 12.5 / 0 B | 10.1 / 0 B | 128 / 0 B | 224 / 0 B | 48.4 / 0 B | 37.5 / 0 B |
| struct error (no IEquatable) | NOPE 1.4.1 | 7.4 / 0 B | 7.0 / 0 B | 77.3 / 0 B | 106 / 0 B | 32.4 / 0 B | 27.2 / 0 B |
| struct error (no IEquatable) | CFE 3.7.0 | 30.4 / 113 B | 23.6 / 113 B | 383 / 360 B | 730 / 478 B | 441 / 404 B | 236 / 376 B |
| struct error (IEquatable) | NOPE 1.4.1 | 7.7 / 0 B | 7.0 / 0 B | 77.7 / 0 B | 106 / 0 B | 32.5 / 0 B | 26.7 / 0 B |
| struct error (IEquatable) | CFE 3.7.0 | 11.6 / 0 B | 9.4 / 0 B | 102 / 21 B | 130 / 27 B | 57.1 / 27 B | 34.1 / 0 B |

**3. Maybe: dictionary lookup, filter, map, default**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| mixed ids | baseline (hand-written) | 3.8 / 0 B | 3.5 / 0 B | 10.4 / 0 B | 15.1 / 0 B | 8.6 / 0 B | 7.0 / 0 B |
| mixed ids | NOPE 1.4.1 | 8.9 / 0 B | 4.0 / 0 B | 48.5 / 0 B | 62.3 / 0 B | 21.9 / 0 B | 20.1 / 0 B |
| mixed ids | CFE 3.7.0 | 10.6 / 0 B | 5.8 / 0 B | 63.7 / 12 B | 80.0 / 15 B | 40.1 / 15 B | 26.5 / 0 B |

**4. Async pipeline, every step completes synchronously (cache hit)**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| mixed 70/30 | baseline: hand-written async UniTask | 33.7 / 0 B | 39.1 / 0 B | 112 / 0 B | 136 / 0 B | 48.5 / 0 B | 41.3 / 0 B |
| mixed 70/30 | NOPE 1.4.1 on UniTask | 73.0 / 0 B | 76.4 / 0 B | 265 / 0 B | 322 / 0 B | 106 / 0 B | 95.4 / 0 B |
| mixed 70/30 | NOPE prototype, sync fast path on UniTask | 56.9 / 0 B | 54.7 / 0 B | 171 / 0 B | 216 / 0 B | 71.8 / 0 B | 64.9 / 0 B |
| mixed 70/30 | NOPE prototype, fast path without the exception guard | 38.4 / 0 B | 37.5 / 0 B | n/a | 211 / 0 B | 67.3 / 0 B | 59.6 / 0 B |
| mixed 70/30 | baseline: hand-written async Task | 30.8 / 220 B | 28.6 / 220 B | 180 / 244 B | 485 / 283 B | 993 / 331 B | 104 / 282 B |
| mixed 70/30 | CFE 3.7.0 on Task | 68.4 / 484 B | 58.5 / 484 B | 477 / 544 B | 1086 / 626 B | 2474 / 708 B | 227 / 610 B |
| mixed 70/30 | baseline: hand-written async ValueTask | 46.2 / 0 B | 42.9 / 0 B | n/a | n/a | n/a | 65.2 / 0 B |
| mixed 70/30 | CFE 3.7.0 on ValueTask (net8.0 asset only) | 106 / 0 B | 90.9 / 0 B | n/a | n/a | n/a | 134 / 0 B |
| mixed 70/30 | baseline: hand-written async Awaitable | n/a | 633 / 0 B | n/a | 1254 / 0 B | 798 / 0 B | 352 / 0 B |
| mixed 70/30 | NOPE 1.4.1 on Awaitable | n/a | 1359 / 0 B | n/a | 2738 / 0 B | 1721 / 0 B | 745 / 0 B |

**5. Async pipeline, two real suspensions per operation**

| Scenario | Library | .NET 9 CoreCLR (console) | Unity 7 CoreCLR player | Unity 6 Mono JIT (console) | Unity 6 Mono player | Unity 6 IL2CPP player | Unity 7 IL2CPP player |
|---|---|---:|---:|---:|---:|---:|---:|
| all succeed | baseline: hand-written async UniTask | 133 / 0 B | 119 / 0 B | 486 / 0 B | 698 / 0 B | 286 / 0 B | 214 / 0 B |
| all succeed | NOPE 1.4.1 on UniTask | 250 / 0 B | 243 / 0 B | 915 / 0 B | 1300 / 0 B | 507 / 0 B | 380 / 0 B |
| all succeed | NOPE prototype, sync fast path on UniTask | 286 / 0 B | 261 / 0 B | 933 / 0 B | 1338 / 0 B | 529 / 0 B | 402 / 0 B |
| all succeed | NOPE prototype, fast path without the exception guard | 273 / 0 B | 263 / 0 B | n/a | 1342 / 0 B | 523 / 0 B | 398 / 0 B |
| all succeed | baseline: hand-written async Task | 164 / 544 B | 172 / 544 B | 903 / 1176 B | 2332 / 1405 B | 920 / 1425 B | 400 / 696 B |
| all succeed | CFE 3.7.0 on Task | 310 / 968 B | 305 / 968 B | 1667 / 2200 B | 4236 / 2607 B | 1618 / 2658 B | 692 / 1184 B |
| all succeed | baseline: hand-written async ValueTask | 186 / 464 B | 177 / 464 B | n/a | n/a | n/a | 362 / 536 B |
| all succeed | CFE 3.7.0 on ValueTask (net8.0 asset only) | 363 / 1056 B | 368 / 1056 B | n/a | n/a | n/a | 739 / 1207 B |
| all succeed | baseline: hand-written async Awaitable | n/a | 1286 / 0 B | n/a | 2162 / 0 B | 1492 / 0 B | 624 / 0 B |
| all succeed | NOPE 1.4.1 on Awaitable | n/a | 2231 / 0 B | n/a | 4000 / 0 B | 2653 / 0 B | 1150 / 0 B |
