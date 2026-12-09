## Benchmark regression, Unity 6000.0.85f2 IL2CPP player (il2cpp-release) — A/A run

`Unity 6000.0.85f2 IL2CPP player (IL2CPP Faster runtime, Release, IL2CPP compiler configuration Release, code generation OptimizeSpeed), stripping Minimal, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V45 96-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the il2cpp-release configuration with optimized code; every checksum of every process equals CoreCLR's.

- note: A2: zero-allocation on CoreCLR, but the il2cpp-release player saw 3 collection(s) in the baseline role (B-6, advisory)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-release player saw 3 collection(s) in the candidate role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-release player saw ~1364.32 B/op in the baseline role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-release player saw ~1364.32 B/op in the candidate role (B-6, advisory)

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
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | ~179.808 B/op | ~179.856 B/op |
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
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | ~1364.32 B/op | ~1364.32 B/op |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | ~179.776 B/op | ~179.776 B/op |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | ~647.04 B/op | ~647.04 B/op |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for il2cpp-release (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 22.77 | 22.86 | 1.004 | 0.995 | 1.004 | 1.10 | +0.09 |
| S1.90 | 23.40 | 23.51 | 1.005 | 0.999 | 1.005 | 1.10 | +0.11 |
| S1.50 | 18.79 | 18.87 | 1.001 | 1.004 | 1.004 | 1.10 | +0.08 |
| S2 | 91.75 | 92.96 | 0.996 | 1.013 | 1.013 | 1.10 | +1.21 |
| S3 | 79.64 | 80.47 | 1.005 | 1.011 | 1.011 | 1.10 | +0.84 |
| S4 | 178.71 | 180.83 | 0.996 | 1.012 | 1.012 | 1.10 | +2.12 |
| S5 | 64.92 | 65.75 | 0.999 | 1.013 | 1.013 | 1.10 | +0.82 |
| S6.tuple | 30.27 | 30.68 | 1.007 | 1.014 | 1.014 | 1.10 | +0.41 |
| S6.params | 240.68 | 243.69 | 0.998 | 1.012 | 1.012 | 1.10 | +3.01 |
| S7 | 50.73 | 50.80 | 0.996 | 1.002 | 1.002 | 1.10 | +0.08 |
| M1.int | 24.33 | 24.48 | 1.005 | 1.006 | 1.006 | 1.10 | +0.14 |
| M2.class | 159.05 | 160.96 | 1.000 | 1.012 | 1.012 | 1.10 | +1.90 |
| F1 | 26.59 | 26.68 | 1.003 | 0.998 | 1.003 | 1.10 | +0.09 |
| L1 | 55.80 | 56.33 | 0.998 | 1.010 | 1.010 | 1.10 | +0.54 |
| C1 | 66.79 | 68.14 | 0.998 | 1.020 | 1.020 | 1.10 | +1.34 |
| A1 | 225.64 | 228.37 | 0.999 | 1.012 | 1.012 | 1.10 | +2.73 |
| A2 | 2155.68 | 2172.85 | 0.984 | 1.008 | 1.008 | 1.10 | +17.17 |
| A3 | 1563.61 | 1588.77 | 0.987 | 1.016 | 1.016 | 1.10 | +25.16 |
| A4 | 221.08 | 223.10 | 1.004 | 1.009 | 1.009 | 1.10 | +2.02 |
| calibration (no library code) | 1.41 | 1.42 | 1.002 | 1.008 | 1.008 | | +0.01 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

