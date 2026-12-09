## Benchmark regression, CoreCLR net9.0 — A/A run

`.NET 9.0.23 (net9.0), Ubuntu 26.04.1 LTS X64, AMD EPYC 7763 64-Core Processor (4 cores), GitHub-hosted ubuntu26 20261207.23.1; candidate v1.6.0 (55ad50b07d69), 1cfba604eb5a (merge of head e764337e07f9); baseline v1.6.0 (55ad50b07d69); 3 passes, A/A (the baseline in both roles)`

### Blocking gates: passed

Checksums agree in every scenario and every process; no zero-allocation scenario allocates; no other scenario allocates more than v1.6.0 without a recorded reason.

### Checksums and allocation (exact, B/op)

| Scenario | | Checksum | Zero-alloc | v1.6.0 B/op | Candidate B/op | Verdict |
|---|---|---|:---:|---:|---:|---|
| S1.100 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 100% success | ok 655250 | yes | 0 | 0 | ok |
| S1.90 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 90% success | ok 580900 | yes | 0 | 0 | ok |
| S1.50 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 50% success | ok 280500 | yes | 0 | 0 | ok |
| S2 | Result<class, string>: lookup, Ensure, Map, Bind, Match | ok 84810 | yes | 0 | 0 | ok |
| S3 | Result<48-byte struct, enum>: Ensure, Map, Bind, Match | ok 294213 | yes | 0 | 0 | ok |
| S4 | Lambdas that capture per-call state (closures) | ok 80174 |  | 160.096 | 160.096 | ok |
| S5 | MapSafe, nothing thrown | ok 5509 |  | 97.6 | 97.6 | ok |
| S6.tuple | CombineValues of 3 results (tuple) | ok 1354088 | yes | 0 | 0 | ok |
| S6.params | CombineValues of 6 results (params array) | ok 904346 |  | 182.688 | 182.688 | ok |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | ok 89800 | yes | 0 | 0 | ok |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | ok 655025 | yes | 0 | 0 | ok |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | ok 81770 | yes | 0 | 0 | ok |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | ok 60895 | yes | 0 | 0 | ok |
| L1 | Long chain: 13 steps on Result<int, enum> | ok 315979 | yes | 0 | 0 | ok |
| C1 | Conversions: Maybe to Result to Maybe to Result | ok 83960 | yes | 0 | 0 | ok |
| A1 | Async pipeline, source already completed | ok 1351700 | yes | 0 | 0 | ok |
| A2 | Async pipeline, source pending | ok 1351700 | yes | 0 | 0 | ok |
| A3 | Async pipeline, one real await mid-chain | ok 449900 | yes | 0 | 0 | ok |
| A4 | Async MapSafe, source completed | ok 5509 |  | 97.6 | 97.6 | ok |
| X1 | MapSafe, every call throws (reported separately) | ok -400 |  | 568 | 568 | ok |

### Time (advisory)

Candidate/baseline time per pipeline; above 1.00 the candidate is slower. A row is marked when it is slower by more than 5% and more than 0.5 ns (isolated: also outside both 99.9% confidence intervals). Timing does not block: shared runners are noisier than the threshold. The noise floor (results/noise-floor.json, 3 run(s) of the same code in both roles on GitHub-hosted ubuntu26 20261129.15.1, GitHub-hosted ubuntu26 20261207.23.1 (AMD EPYC 7763 64-Core Processor, AMD EPYC 9V74 80-Core Processor)): mixed statistic 0.979 to 1.084 (largest L1), 90% of rows within ±3.5%; isolated ratio 0.887 to 1.132 (largest A1), 90% of rows within ±5.3%.

Mixed call sites (B-4): each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders.

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Δ ns | Isolated: baseline ns | candidate ns | ratio | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 4.62 | 4.66 | 1.008 | 1.001 | 1.008 | +0.04 | 4.47 | 4.46 | 0.998 | -0.01 |
| S1.90 | 16.10 | 16.08 | 0.992 | 0.999 | 0.999 | -0.02 | 3.79 | 3.80 | 1.002 | +0.01 |
| S1.50 | 10.06 | 10.06 | 0.967 | 1.000 | 1.000 | -0.00 | 4.03 | 4.02 | 0.998 | -0.01 |
| S2 | 11.34 | 11.95 | 1.054 | 0.990 | **1.054** | +0.61 | 7.02 | 7.01 | 0.999 | -0.00 |
| S3 | 63.46 | 64.18 | 1.011 | 0.986 | 1.011 | +0.72 | 67.10 | 64.43 | 0.960 | -2.67 |
| S4 | 33.59 | 33.84 | 1.007 | 0.984 | 1.007 | +0.25 | 30.53 | 32.14 | 1.053 | +1.60 |
| S5 | 32.11 | 32.29 | 1.006 | 0.994 | 1.006 | +0.18 | 23.77 | 24.27 | 1.021 | +0.51 |
| S6.tuple | 4.70 | 4.85 | 1.000 | 1.031 | 1.031 | +0.15 | 5.01 | 5.01 | 0.999 | -0.01 |
| S6.params | 103.01 | 101.92 | 0.989 | 0.989 | 0.989 | -1.09 | 46.12 | 48.84 | 1.059 | +2.72 |
| S7 | 8.29 | 8.44 | 0.998 | 1.018 | 1.018 | +0.15 | 8.17 | 8.14 | 0.996 | -0.04 |
| M1.int | 22.13 | 22.29 | 1.001 | 1.007 | 1.007 | +0.16 | 23.00 | 23.04 | 1.002 | +0.04 |
| M2.class | 38.74 | 39.36 | 1.016 | 1.004 | 1.016 | +0.63 | 35.13 | 33.16 | 0.944 | -1.98 |
| F1 | 7.31 | 7.38 | 1.010 | 1.000 | 1.010 | +0.07 | 5.72 | 5.72 | 1.001 | +0.00 |
| L1 | 58.19 | 60.20 | 1.035 | 1.011 | 1.035 | +2.01 | 18.07 | 18.36 | 1.016 | +0.29 |
| C1 | 12.69 | 12.68 | 0.999 | 0.999 | 0.999 | -0.01 | 10.83 | 10.73 | 0.991 | -0.10 |
| A1 | 83.27 | 81.51 | 0.979 | 0.971 | 0.979 | -1.75 | 71.07 | 71.07 | 1.000 | +0.00 |
| A2 | 346.97 | 358.15 | 1.032 | 0.984 | 1.032 | +11.18 | 309.59 | 312.82 | 1.010 | +3.23 |
| A3 | 268.65 | 273.82 | 1.019 | 1.009 | 1.019 | +5.17 | 243.75 | 245.59 | 1.008 | +1.84 |
| A4 | 66.39 | 68.73 | 1.035 | 0.999 | 1.035 | +2.34 | 54.65 | 54.45 | 0.996 | -0.20 |
| calibration (no library code) | 1.85 | 1.85 | 0.999 | 1.000 | 1.000 | +0.00 | | | | |

Reported separately (the exception's cost swamps the library's; isolated mode only, not in the mixed runs):

| Scenario | | Baseline ns | Candidate ns | Ratio |
|---|---|---:|---:|---:|
| X1 | MapSafe, every call throws (reported separately) | 3972 | 3983 | 1.003 |

Marked slower: S2. The many-call-site scenarios (M1.int, M2.class) are judged by the mixed statistic only (B-4 rule 2); their isolated ratio is shown, never marked.

