## Benchmark regression, CoreCLR net9.0

`.NET 9.0.23 (net9.0), Ubuntu 26.04.1 LTS X64, AMD EPYC 9V74 80-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate working tree, aa0d8d62ee48 (merge of head 2826ab868fc7); baseline v1.6.0 (55ad50b07d69); 3 passes`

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
| S1.100 | 3.77 | 3.77 | 1.001 | 0.999 | 1.001 | +0.00 | 3.77 | 3.77 | 1.001 | +0.00 |
| S1.90 | 12.32 | 12.33 | 1.000 | 1.001 | 1.001 | +0.01 | 3.20 | 3.21 | 1.002 | +0.01 |
| S1.50 | 12.10 | 12.10 | 1.000 | 0.998 | 1.000 | +0.00 | 3.34 | 3.34 | 0.997 | -0.01 |
| S2 | 8.48 | 8.73 | 0.970 | 1.030 | 1.030 | +0.25 | 5.78 | 5.79 | 1.002 | +0.01 |
| S3 | 58.08 | 59.50 | 1.016 | 1.024 | 1.024 | +1.42 | 59.37 | 59.30 | 0.999 | -0.07 |
| S4 | 30.84 | 30.99 | 1.005 | 0.988 | 1.005 | +0.15 | 29.72 | 29.26 | 0.984 | -0.46 |
| S5 | 23.72 | 23.95 | 1.010 | 0.995 | 1.010 | +0.23 | 16.69 | 16.80 | 1.006 | +0.10 |
| S6.tuple | 3.59 | 3.59 | 1.000 | 1.001 | 1.001 | +0.00 | 3.61 | 3.59 | 0.996 | -0.02 |
| S6.params | 34.36 | 35.33 | 0.999 | 1.028 | 1.028 | +0.97 | 33.67 | 36.12 | 1.073 | +2.45 |
| S7 | 6.30 | 6.30 | 1.000 | 0.996 | 1.000 | -0.00 | 6.33 | 6.37 | 1.007 | +0.05 |
| M1.int | 13.83 | 14.11 | 1.005 | 1.020 | 1.020 | +0.28 | 13.36 | 13.52 | 1.012 | +0.16 |
| M2.class | 22.62 | 24.26 | 0.995 | 1.073 | **1.073** | +1.64 | 44.27 | 49.50 | 1.118 | +5.23 |
| F1 | 6.46 | 6.46 | 0.990 | 1.001 | 1.001 | +0.01 | 4.93 | 4.97 | 1.008 | +0.04 |
| L1 | 15.44 | 15.81 | 0.999 | 1.024 | 1.024 | +0.37 | 14.85 | 14.64 | 0.986 | -0.21 |
| C1 | 9.30 | 9.22 | 0.992 | 0.981 | 0.992 | -0.07 | 8.50 | 8.29 | 0.975 | -0.21 |
| A1 | 64.90 | 66.91 | 0.971 | 1.031 | 1.031 | +2.01 | 59.06 | 66.84 | **1.132** | +7.78 |
| A2 | 248.00 | 246.00 | 0.992 | 0.992 | 0.992 | -2.00 | 234.42 | 240.97 | 1.028 | +6.55 |
| A3 | 186.01 | 185.73 | 0.998 | 0.998 | 0.998 | -0.28 | 185.64 | 206.98 | 1.115 | +21.33 |
| A4 | 47.78 | 48.13 | 1.007 | 0.999 | 1.007 | +0.34 | 38.50 | 38.46 | 0.999 | -0.04 |
| calibration (no library code) | 1.63 | 1.63 | 1.000 | 1.000 | 1.000 | +0.00 | | | | |

Reported separately (the exception's cost swamps the library's; isolated mode only, not in the mixed runs):

| Scenario | | Baseline ns | Candidate ns | Ratio |
|---|---|---:|---:|---:|
| X1 | MapSafe, every call throws (reported separately) | 2751 | 2723 | 0.990 |

Marked slower: M2.class, A1. The many-call-site scenarios (M1.int, M2.class) are judged by the mixed statistic only (B-4 rule 2); their isolated ratio is shown, never marked.

