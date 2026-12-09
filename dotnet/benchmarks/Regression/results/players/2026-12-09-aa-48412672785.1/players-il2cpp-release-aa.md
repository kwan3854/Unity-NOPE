## Benchmark regression, Unity 6000.0.85f2 IL2CPP player (il2cpp-release) — A/A run

`Unity 6000.0.85f2 IL2CPP player (IL2CPP Faster runtime, Release, IL2CPP compiler configuration Release, code generation OptimizeSpeed), stripping Minimal, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V45 96-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the il2cpp-release configuration with optimized code; every checksum of every process equals CoreCLR's.

- note: A2: zero-allocation on CoreCLR, but the il2cpp-release player saw 3 collection(s) in the baseline role (B-6, advisory)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-release player saw 3 collection(s) in the candidate role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-release player saw ~1364.32 B/op in the baseline role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-release player saw ~1364.29 B/op in the candidate role (B-6, advisory)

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
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | ~179.856 B/op | ~179.808 B/op |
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
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | ~1364.32 B/op | ~1364.29 B/op |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | ~179.776 B/op | ~179.792 B/op |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | ~646.4 B/op | ~647.04 B/op |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for il2cpp-release (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 21.95 | 22.15 | 0.962 | 1.009 | 1.009 | 1.10 | +0.20 |
| S1.90 | 22.42 | 22.64 | 0.965 | 1.010 | 1.010 | 1.10 | +0.22 |
| S1.50 | 18.68 | 18.89 | 0.945 | 1.011 | 1.011 | 1.10 | +0.21 |
| S2 | 92.52 | 93.47 | 0.993 | 1.010 | 1.010 | 1.10 | +0.95 |
| S3 | 79.48 | 81.04 | 0.997 | 1.020 | 1.020 | 1.10 | +1.57 |
| S4 | 180.06 | 182.96 | 0.979 | 1.016 | 1.016 | 1.10 | +2.90 |
| S5 | 64.86 | 65.73 | 0.991 | 1.013 | 1.013 | 1.10 | +0.87 |
| S6.tuple | 30.96 | 31.49 | 0.995 | 1.017 | 1.017 | 1.10 | +0.52 |
| S6.params | 242.17 | 246.19 | 0.997 | 1.017 | 1.017 | 1.10 | +4.01 |
| S7 | 52.40 | 53.11 | 0.982 | 1.013 | 1.013 | 1.10 | +0.71 |
| M1.int | 24.56 | 24.54 | 0.953 | 0.999 | 0.999 | 1.10 | -0.02 |
| M2.class | 159.25 | 161.77 | 0.995 | 1.016 | 1.016 | 1.10 | +2.53 |
| F1 | 26.01 | 26.19 | 0.954 | 1.007 | 1.007 | 1.10 | +0.18 |
| L1 | 55.59 | 55.82 | 0.951 | 1.004 | 1.004 | 1.10 | +0.23 |
| C1 | 67.62 | 68.51 | 0.975 | 1.013 | 1.013 | 1.10 | +0.88 |
| A1 | 225.83 | 229.66 | 0.996 | 1.017 | 1.017 | 1.10 | +3.83 |
| A2 | 2164.52 | 2203.87 | 0.994 | 1.018 | 1.018 | 1.10 | +39.34 |
| A3 | 1568.49 | 1599.03 | 0.993 | 1.019 | 1.019 | 1.10 | +30.54 |
| A4 | 221.37 | 225.02 | 1.005 | 1.017 | 1.017 | 1.10 | +3.66 |
| calibration (no library code) | 1.41 | 1.43 | 1.004 | 1.018 | 1.018 | | +0.02 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

