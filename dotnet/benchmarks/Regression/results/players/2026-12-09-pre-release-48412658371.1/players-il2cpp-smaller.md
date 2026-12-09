## Benchmark regression, Unity 6000.0.85f2 IL2CPP player (il2cpp-smaller)

`Unity 6000.0.85f2 IL2CPP player (IL2CPP Faster (smaller) builds, Release, IL2CPP compiler configuration Release, code generation OptimizeSize), stripping Minimal, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 7763 64-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate working tree, 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the il2cpp-smaller configuration with optimized code; every checksum of every process equals CoreCLR's.

- **warning:** time (informational on il2cpp-smaller: IL2CPP Faster (smaller) builds, Release is informational (B-5)): S5: 1.149 in the il2cpp-smaller player, above its bound 1.10 (worse scenario order: catalogue, +45.74 ns)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-smaller player saw 4 collection(s) in the baseline role (B-6, advisory)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-smaller player saw 4 collection(s) in the candidate role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-smaller player saw ~1364.29 B/op in the baseline role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-smaller player saw ~1364.29 B/op in the candidate role (B-6, advisory)

### Checksums and allocation

Checksums must equal the CoreCLR run's (blocking). Allocation is advisory (B-6): collections and heap growth over 256,000 operations after a full collection; heap growth comes in blocks, so up to 8192 B counts as 0.

| Scenario | | Checksum | Zero-alloc (CoreCLR) | v1.6.0 | Candidate |
|---|---|---|:---:|---:|---:|
| S1.100 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 100% success | = CoreCLR 20968250 | yes | 0 B | 0 B |
| S1.90 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 90% success | = CoreCLR 18589150 | yes | 0 B | 0 B |
| S1.50 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 50% success | = CoreCLR 8976750 | yes | 0 B | 0 B |
| S2 | Result<class, string>: lookup, Ensure, Map, Bind, Match | = CoreCLR 84810 | yes | 0 B | 0 B |
| S3 | Result<48-byte struct, enum>: Ensure, Map, Bind, Match | = CoreCLR 294213 | yes | 0 B | 0 B |
| S4 | Lambdas that capture per-call state (closures) | = CoreCLR 2565568 |  | 2 collection(s) | 2 collection(s) |
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | 1 collection(s) | 1 collection(s) |
| S6.tuple | CombineValues of 3 results (tuple) | = CoreCLR 1354088 | yes | 0 B | 0 B |
| S6.params | CombineValues of 6 results (params array) | = CoreCLR 904346 |  | 3 collection(s) | 3 collection(s) |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | = CoreCLR 89800 | yes | 0 B | 0 B |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | = CoreCLR 17386062 | yes | 0 B | 0 B |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | = CoreCLR 2635508 | yes | 0 B | 0 B |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | = CoreCLR 60895 | yes | 0 B | 0 B |
| L1 | Long chain: 13 steps on Result<int, enum> | = CoreCLR 10662627 | yes | 0 B | 0 B |
| C1 | Conversions: Maybe to Result to Maybe to Result | = CoreCLR 83960 | yes | 0 B | 0 B |
| A1 | Async pipeline, source already completed | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 4 collection(s) | 4 collection(s) |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | ~1364.29 B/op | ~1364.29 B/op |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | ~179.824 B/op | ~179.808 B/op |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | ~675.2 B/op | ~675.2 B/op |

### Time (informational)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is informational: IL2CPP Faster (smaller) builds, Release is informational (B-5).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 333.07 | 336.97 | 1.003 | 1.012 | 1.012 | 1.10 | +3.89 |
| S1.90 | 330.82 | 334.81 | 1.007 | 1.012 | 1.012 | 1.10 | +3.99 |
| S1.50 | 318.09 | 321.07 | 1.007 | 1.009 | 1.009 | 1.10 | +2.98 |
| S2 | 434.39 | 435.75 | 1.003 | 1.003 | 1.003 | 1.10 | +1.36 |
| S3 | 356.72 | 361.68 | 1.014 | 0.993 | 1.014 | 1.10 | +4.96 |
| S4 | 486.75 | 485.13 | 0.951 | 0.997 | 0.997 | 1.10 | -1.62 |
| S5 | 306.59 | 352.33 | 1.149 | 1.006 | **1.149** | 1.10 | +45.74 |
| S6.tuple | 400.75 | 404.07 | 1.008 | 1.005 | 1.008 | 1.10 | +3.33 |
| S6.params | 1530.62 | 1523.79 | 0.990 | 0.996 | 0.996 | 1.10 | -6.83 |
| S7 | 301.84 | 300.45 | 0.995 | 0.995 | 0.995 | 1.10 | -1.39 |
| M1.int | 400.76 | 406.38 | 1.014 | 1.000 | 1.014 | 1.10 | +5.62 |
| M2.class | 713.53 | 712.87 | 0.997 | 0.999 | 0.999 | 1.10 | -0.67 |
| F1 | 452.89 | 453.79 | 1.002 | 0.997 | 1.002 | 1.10 | +0.89 |
| L1 | 904.46 | 918.09 | 1.015 | 1.003 | 1.015 | 1.10 | +13.64 |
| C1 | 639.86 | 643.64 | 1.006 | 0.999 | 1.006 | 1.10 | +3.77 |
| A1 | 1512.91 | 1541.46 | 1.019 | 1.014 | 1.019 | 1.10 | +28.55 |
| A2 | 5295.95 | 5359.95 | 1.012 | 0.997 | 1.012 | 1.10 | +64.00 |
| A3 | 4151.31 | 4162.58 | 1.003 | 1.000 | 1.003 | 1.10 | +11.27 |
| A4 | 1159.82 | 1173.84 | 1.012 | 0.993 | 1.012 | 1.10 | +14.02 |
| calibration (no library code) | 1.86 | 1.86 | 0.999 | 0.999 | 0.999 | | -0.00 |

Marked slower: S5. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

