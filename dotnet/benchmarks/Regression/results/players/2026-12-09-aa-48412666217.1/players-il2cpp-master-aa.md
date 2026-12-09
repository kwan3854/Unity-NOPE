## Benchmark regression, Unity 6000.0.85f2 IL2CPP player (il2cpp-master) — A/A run

`Unity 6000.0.85f2 IL2CPP player (IL2CPP Faster runtime, Master, IL2CPP compiler configuration Master, code generation OptimizeSpeed), stripping Minimal, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V45 96-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the il2cpp-master configuration with optimized code; every checksum of every process equals CoreCLR's.

- note: A2: zero-allocation on CoreCLR, but the il2cpp-master player saw 2 collection(s) in the baseline role (B-6, advisory)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-master player saw 3 collection(s) in the candidate role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-master player saw ~1364.32 B/op in the baseline role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-master player saw ~1364.32 B/op in the candidate role (B-6, advisory)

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
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | ~179.872 B/op | ~179.872 B/op |
| S6.tuple | CombineValues of 3 results (tuple) | = CoreCLR 1354088 | yes | 0 B | 0 B |
| S6.params | CombineValues of 6 results (params array) | = CoreCLR 904346 |  | 1 collection(s) | 1 collection(s) |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | = CoreCLR 89800 | yes | 0 B | 0 B |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | = CoreCLR 17386062 | yes | 0 B | 0 B |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | = CoreCLR 2635508 | yes | 0 B | 0 B |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | = CoreCLR 60895 | yes | 0 B | 0 B |
| L1 | Long chain: 13 steps on Result<int, enum> | = CoreCLR 10662627 | yes | 0 B | 0 B |
| C1 | Conversions: Maybe to Result to Maybe to Result | = CoreCLR 83960 | yes | 0 B | 0 B |
| A1 | Async pipeline, source already completed | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 2 collection(s) | 3 collection(s) |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | ~1364.32 B/op | ~1364.32 B/op |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | ~179.808 B/op | ~179.776 B/op |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | ~647.04 B/op | ~647.04 B/op |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for il2cpp-master (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 14.62 | 14.58 | 0.988 | 0.997 | 0.997 | 1.10 | -0.04 |
| S1.90 | 15.64 | 15.46 | 0.976 | 0.988 | 0.988 | 1.10 | -0.18 |
| S1.50 | 13.67 | 13.73 | 1.004 | 1.001 | 1.004 | 1.10 | +0.06 |
| S2 | 87.32 | 87.57 | 0.992 | 1.003 | 1.003 | 1.10 | +0.25 |
| S3 | 50.89 | 51.25 | 1.004 | 1.007 | 1.007 | 1.10 | +0.36 |
| S4 | 174.86 | 182.40 | 1.043 | 0.997 | 1.043 | 1.10 | +7.55 |
| S5 | 62.03 | 62.08 | 0.968 | 1.001 | 1.001 | 1.10 | +0.05 |
| S6.tuple | 21.68 | 21.73 | 0.990 | 1.002 | 1.002 | 1.10 | +0.05 |
| S6.params | 232.35 | 237.08 | 1.020 | 1.017 | 1.020 | 1.10 | +4.73 |
| S7 | 42.52 | 42.94 | 0.981 | 1.010 | 1.010 | 1.10 | +0.42 |
| M1.int | 17.20 | 17.49 | 0.952 | 1.017 | 1.017 | 1.10 | +0.29 |
| M2.class | 153.39 | 154.83 | 0.981 | 1.009 | 1.009 | 1.10 | +1.45 |
| F1 | 17.45 | 17.66 | 0.988 | 1.012 | 1.012 | 1.10 | +0.21 |
| L1 | 39.70 | 38.29 | 0.945 | 0.965 | 0.965 | 1.10 | -1.40 |
| C1 | 55.15 | 55.18 | 0.991 | 1.001 | 1.001 | 1.10 | +0.03 |
| A1 | 206.94 | 207.81 | 1.002 | 1.004 | 1.004 | 1.10 | +0.87 |
| A2 | 1775.84 | 1789.72 | 1.008 | 1.008 | 1.008 | 1.10 | +13.88 |
| A3 | 1310.25 | 1320.63 | 1.002 | 1.008 | 1.008 | 1.10 | +10.38 |
| A4 | 206.68 | 207.91 | 1.004 | 1.006 | 1.006 | 1.10 | +1.23 |
| calibration (no library code) | 1.41 | 1.41 | 0.991 | 1.000 | 1.000 | | -0.00 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

