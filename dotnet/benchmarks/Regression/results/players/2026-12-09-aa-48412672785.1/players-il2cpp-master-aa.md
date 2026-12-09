## Benchmark regression, Unity 6000.0.85f2 IL2CPP player (il2cpp-master) — A/A run

`Unity 6000.0.85f2 IL2CPP player (IL2CPP Faster runtime, Master, IL2CPP compiler configuration Master, code generation OptimizeSpeed), stripping Minimal, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V74 80-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the il2cpp-master configuration with optimized code; every checksum of every process equals CoreCLR's.

- note: A2: zero-allocation on CoreCLR, but the il2cpp-master player saw 3 collection(s) in the baseline role (B-6, advisory)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-master player saw 3 collection(s) in the candidate role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-master player saw ~1364.34 B/op in the baseline role (B-6, advisory)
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
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | ~179.856 B/op | ~179.84 B/op |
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
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | ~1364.34 B/op | ~1364.3 B/op |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | ~179.776 B/op | ~179.808 B/op |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | ~647.04 B/op | ~647.04 B/op |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for il2cpp-master (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 24.02 | 24.08 | 1.002 | 0.979 | 1.002 | 1.10 | +0.05 |
| S1.90 | 24.51 | 24.50 | 0.999 | 0.974 | 0.999 | 1.10 | -0.01 |
| S1.50 | 24.60 | 24.67 | 1.002 | 0.967 | 1.002 | 1.10 | +0.06 |
| S2 | 123.21 | 123.86 | 0.999 | 1.005 | 1.005 | 1.10 | +0.65 |
| S3 | 86.11 | 86.17 | 0.999 | 1.001 | 1.001 | 1.10 | +0.06 |
| S4 | 188.36 | 191.29 | 1.002 | 1.016 | 1.016 | 1.10 | +2.93 |
| S5 | 59.40 | 63.41 | 1.067 | 0.999 | 1.067 | 1.10 | +4.01 |
| S6.tuple | 37.05 | 37.08 | 1.000 | 1.001 | 1.001 | 1.10 | +0.03 |
| S6.params | 340.70 | 341.29 | 1.002 | 0.999 | 1.002 | 1.10 | +0.59 |
| S7 | 60.75 | 60.69 | 0.996 | 0.999 | 0.999 | 1.10 | -0.06 |
| M1.int | 37.99 | 38.61 | 1.011 | 1.016 | 1.016 | 1.10 | +0.61 |
| M2.class | 219.83 | 219.95 | 1.001 | 1.000 | 1.001 | 1.10 | +0.12 |
| F1 | 31.99 | 32.10 | 1.003 | 1.000 | 1.003 | 1.10 | +0.11 |
| L1 | 70.38 | 70.17 | 0.997 | 0.983 | 0.997 | 1.10 | -0.21 |
| C1 | 90.13 | 90.26 | 0.993 | 1.001 | 1.001 | 1.10 | +0.13 |
| A1 | 204.41 | 204.67 | 0.997 | 1.001 | 1.001 | 1.10 | +0.27 |
| A2 | 2147.70 | 2146.00 | 0.994 | 0.999 | 0.999 | 1.10 | -1.70 |
| A3 | 1526.85 | 1527.97 | 1.001 | 0.992 | 1.001 | 1.10 | +1.12 |
| A4 | 190.57 | 195.53 | 1.026 | 0.993 | 1.026 | 1.10 | +4.96 |
| calibration (no library code) | 2.10 | 2.10 | 1.000 | 1.000 | 1.000 | | +0.00 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

