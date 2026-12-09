## Benchmark regression, Unity 6000.0.85f2 IL2CPP player (il2cpp-master) — A/A run

`Unity 6000.0.85f2 IL2CPP player (IL2CPP Faster runtime, Master, IL2CPP compiler configuration Master, code generation OptimizeSpeed), stripping Minimal, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V74 80-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the il2cpp-master configuration with optimized code; every checksum of every process equals CoreCLR's.

- **warning:** time (advisory on il2cpp-master: no noise floor is measured for il2cpp-master (results/players/noise-floor.json)): S5: 1.215 in the il2cpp-master player, above its bound 1.10 (worse scenario order: catalogue, +10.18 ns)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-master player saw 3 collection(s) in the baseline role (B-6, advisory)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-master player saw 2 collection(s) in the candidate role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-master player saw ~1364.3 B/op in the baseline role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-master player saw ~1364.3 B/op in the candidate role (B-6, advisory)

### Checksums and allocation

Checksums must equal the CoreCLR run's (blocking). Allocation is advisory (B-6): collections and heap growth over 256,000 operations after a full collection; heap growth comes in blocks, so up to 8192 B counts as 0.

| Scenario | | Checksum | Zero-alloc (CoreCLR) | v1.6.0 | Candidate |
|---|---|---|:---:|---:|---:|
| S1.100 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 100% success | = CoreCLR 20968250 | yes | 0 B | 0 B |
| S1.90 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 90% success | = CoreCLR 18589150 | yes | 0 B | 0 B |
| S1.50 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 50% success | = CoreCLR 8976750 | yes | 0 B | 0 B |
| S2 | Result<class, string>: lookup, Ensure, Map, Bind, Match | = CoreCLR 84810 | yes | 0 B | 0 B |
| S3 | Result<48-byte struct, enum>: Ensure, Map, Bind, Match | = CoreCLR 294213 | yes | 0 B | 0 B |
| S4 | Lambdas that capture per-call state (closures) | = CoreCLR 2565568 |  | 1 collection(s) | 1 collection(s) |
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | ~179.84 B/op | ~179.856 B/op |
| S6.tuple | CombineValues of 3 results (tuple) | = CoreCLR 1354088 | yes | 0 B | 0 B |
| S6.params | CombineValues of 6 results (params array) | = CoreCLR 904346 |  | 1 collection(s) | 1 collection(s) |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | = CoreCLR 89800 | yes | 0 B | 0 B |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | = CoreCLR 17386062 | yes | 0 B | 0 B |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | = CoreCLR 2635508 | yes | 0 B | 0 B |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | = CoreCLR 60895 | yes | 0 B | 0 B |
| L1 | Long chain: 13 steps on Result<int, enum> | = CoreCLR 10662627 | yes | 0 B | 0 B |
| C1 | Conversions: Maybe to Result to Maybe to Result | = CoreCLR 83960 | yes | 0 B | 0 B |
| A1 | Async pipeline, source already completed | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 3 collection(s) | 2 collection(s) |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | ~1364.3 B/op | ~1364.3 B/op |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | ~179.824 B/op | ~179.808 B/op |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | ~647.68 B/op | ~647.68 B/op |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for il2cpp-master (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 19.28 | 18.77 | 0.974 | 0.925 | 0.974 | 1.10 | -0.51 |
| S1.90 | 19.58 | 19.32 | 0.987 | 0.919 | 0.987 | 1.10 | -0.25 |
| S1.50 | 19.13 | 18.93 | 0.990 | 0.946 | 0.990 | 1.10 | -0.20 |
| S2 | 95.42 | 96.52 | 1.012 | 1.001 | 1.012 | 1.10 | +1.11 |
| S3 | 66.67 | 66.78 | 1.002 | 0.998 | 1.002 | 1.10 | +0.11 |
| S4 | 149.96 | 152.09 | 1.014 | 1.008 | 1.014 | 1.10 | +2.13 |
| S5 | 47.32 | 57.50 | 1.215 | 1.000 | **1.215** | 1.10 | +10.18 |
| S6.tuple | 28.69 | 28.73 | 1.001 | 1.001 | 1.001 | 1.10 | +0.03 |
| S6.params | 270.92 | 270.87 | 0.972 | 1.000 | 1.000 | 1.10 | -0.05 |
| S7 | 47.31 | 47.50 | 1.004 | 0.997 | 1.004 | 1.10 | +0.19 |
| M1.int | 29.35 | 29.93 | 0.976 | 1.020 | 1.020 | 1.10 | +0.58 |
| M2.class | 170.69 | 171.71 | 1.006 | 0.994 | 1.006 | 1.10 | +1.02 |
| F1 | 24.89 | 24.79 | 0.996 | 0.994 | 0.996 | 1.10 | -0.10 |
| L1 | 54.51 | 54.61 | 1.002 | 0.992 | 1.002 | 1.10 | +0.10 |
| C1 | 69.03 | 69.22 | 1.003 | 0.998 | 1.003 | 1.10 | +0.19 |
| A1 | 158.70 | 158.69 | 0.999 | 1.000 | 1.000 | 1.10 | -0.01 |
| A2 | 1725.39 | 1720.40 | 0.982 | 0.997 | 0.997 | 1.10 | -5.00 |
| A3 | 1239.82 | 1244.86 | 0.983 | 1.004 | 1.004 | 1.10 | +5.04 |
| A4 | 150.10 | 151.39 | 0.999 | 1.009 | 1.009 | 1.10 | +1.30 |
| calibration (no library code) | 1.63 | 1.63 | 1.000 | 1.000 | 1.000 | | +0.00 |

Marked slower: S5. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

