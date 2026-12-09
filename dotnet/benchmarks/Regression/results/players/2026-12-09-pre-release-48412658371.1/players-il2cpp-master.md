## Benchmark regression, Unity 6000.0.85f2 IL2CPP player (il2cpp-master)

`Unity 6000.0.85f2 IL2CPP player (IL2CPP Faster runtime, Master, IL2CPP compiler configuration Master, code generation OptimizeSpeed), stripping Minimal, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 7763 64-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate working tree, 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the il2cpp-master configuration with optimized code; every checksum of every process equals CoreCLR's.

- note: A2: zero-allocation on CoreCLR, but the il2cpp-master player saw 3 collection(s) in the baseline role (B-6, advisory)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-master player saw 3 collection(s) in the candidate role (B-6, advisory)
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
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 3 collection(s) | 3 collection(s) |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | ~1364.3 B/op | ~1364.3 B/op |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | ~179.808 B/op | ~179.792 B/op |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | ~647.68 B/op | ~647.04 B/op |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for il2cpp-master (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 24.17 | 24.61 | 1.018 | 1.018 | 1.018 | 1.10 | +0.44 |
| S1.90 | 24.56 | 24.94 | 1.016 | 1.013 | 1.016 | 1.10 | +0.38 |
| S1.50 | 24.21 | 24.54 | 1.009 | 1.014 | 1.014 | 1.10 | +0.33 |
| S2 | 112.32 | 113.01 | 1.006 | 0.995 | 1.006 | 1.10 | +0.69 |
| S3 | 88.08 | 88.44 | 1.004 | 0.985 | 1.004 | 1.10 | +0.35 |
| S4 | 179.63 | 180.61 | 0.998 | 1.005 | 1.005 | 1.10 | +0.98 |
| S5 | 61.47 | 65.10 | 1.059 | 0.999 | 1.059 | 1.10 | +3.63 |
| S6.tuple | 35.03 | 35.05 | 1.001 | 0.999 | 1.001 | 1.10 | +0.02 |
| S6.params | 334.24 | 336.77 | 1.000 | 1.008 | 1.008 | 1.10 | +2.53 |
| S7 | 56.47 | 56.23 | 0.996 | 0.989 | 0.996 | 1.10 | -0.24 |
| M1.int | 53.85 | 54.30 | 0.970 | 1.008 | 1.008 | 1.10 | +0.45 |
| M2.class | 209.73 | 210.55 | 1.004 | 0.998 | 1.004 | 1.10 | +0.82 |
| F1 | 32.28 | 32.71 | 1.013 | 1.007 | 1.013 | 1.10 | +0.43 |
| L1 | 98.04 | 98.86 | 0.997 | 1.008 | 1.008 | 1.10 | +0.82 |
| C1 | 86.83 | 86.76 | 0.999 | 0.993 | 0.999 | 1.10 | -0.08 |
| A1 | 220.77 | 222.77 | 1.009 | 0.993 | 1.009 | 1.10 | +2.00 |
| A2 | 1996.57 | 2005.61 | 0.994 | 1.005 | 1.005 | 1.10 | +9.04 |
| A3 | 1426.15 | 1443.02 | 1.012 | 1.011 | 1.012 | 1.10 | +16.87 |
| A4 | 202.47 | 205.11 | 1.013 | 1.005 | 1.013 | 1.10 | +2.64 |
| calibration (no library code) | 1.85 | 1.85 | 1.000 | 1.001 | 1.001 | | +0.00 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

