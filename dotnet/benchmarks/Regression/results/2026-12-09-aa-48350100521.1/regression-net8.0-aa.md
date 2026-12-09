## Benchmark regression, CoreCLR net8.0 — A/A run

`.NET 8.0.34 (net8.0), Ubuntu 26.04.1 LTS X64, AMD EPYC 9V45 96-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 1cfba604eb5a (merge of head e764337e07f9); baseline v1.6.0 (55ad50b07d69); 3 passes, A/A (the baseline in both roles)`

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
| X1 | MapSafe, every call throws (reported separately) | ok -400 |  | 640 | 640 | ok |

### Time (advisory)

Candidate/baseline time per pipeline; above 1.00 the candidate is slower. A row is marked when it is slower by more than 5% and more than 0.5 ns (isolated: also outside both 99.9% confidence intervals). Timing does not block: shared runners are noisier than the threshold. The noise floor (results/noise-floor.json, 3 run(s) of the same code in both roles on GitHub-hosted ubuntu26 20261129.15.1 (AMD EPYC 7763 64-Core Processor, AMD EPYC 9V45 96-Core Processor, AMD EPYC 9V74 80-Core Processor)): mixed statistic 0.974 to 1.109 (largest A4), 90% of rows within ±3.4%; isolated ratio 0.899 to 1.103 (largest A1), 90% of rows within ±6.1%.

Mixed call sites (B-4): each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders.

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Δ ns | Isolated: baseline ns | candidate ns | ratio | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 13.76 | 14.04 | 1.003 | 1.020 | 1.020 | +0.27 | 3.26 | 3.22 | 0.990 | -0.03 |
| S1.90 | 12.92 | 13.16 | 0.996 | 1.018 | 1.018 | +0.24 | 3.62 | 3.62 | 1.002 | +0.01 |
| S1.50 | 8.28 | 8.37 | 0.994 | 1.011 | 1.011 | +0.09 | 3.11 | 3.10 | 0.997 | -0.01 |
| S2 | 9.09 | 9.50 | 1.045 | 0.962 | 1.045 | +0.41 | 4.26 | 4.29 | 1.007 | +0.03 |
| S3 | 71.31 | 72.58 | 1.018 | 0.995 | 1.018 | +1.27 | 71.40 | 71.36 | 0.999 | -0.04 |
| S4 | 22.92 | 23.29 | 1.016 | 0.975 | 1.016 | +0.36 | 22.82 | 22.56 | 0.988 | -0.26 |
| S5 | 14.92 | 15.03 | 1.005 | 1.007 | 1.007 | +0.11 | 13.07 | 13.19 | 1.009 | +0.12 |
| S6.tuple | 3.14 | 3.15 | 1.005 | 1.003 | 1.005 | +0.02 | 2.98 | 2.96 | 0.990 | -0.03 |
| S6.params | 32.62 | 33.39 | 1.024 | 0.988 | 1.024 | +0.77 | 32.06 | 32.49 | 1.014 | +0.43 |
| S7 | 4.42 | 4.79 | 1.085 | 1.017 | 1.085 | +0.37 | 4.84 | 4.90 | 1.013 | +0.06 |
| M1.int | 11.40 | 11.78 | 1.008 | 1.034 | 1.034 | +0.39 | 10.87 | 10.75 | 0.989 | -0.12 |
| M2.class | 19.83 | 20.80 | 0.980 | 1.049 | 1.049 | +0.97 | 20.23 | 20.75 | 1.026 | +0.52 |
| F1 | 4.73 | 4.77 | 1.009 | 0.989 | 1.009 | +0.04 | 3.52 | 3.77 | 1.071 | +0.25 |
| L1 | 30.36 | 30.85 | 1.016 | 1.003 | 1.016 | +0.49 | 14.33 | 14.37 | 1.002 | +0.03 |
| C1 | 9.37 | 9.50 | 1.014 | 1.011 | 1.014 | +0.13 | 8.37 | 8.40 | 1.003 | +0.03 |
| A1 | 71.28 | 71.81 | 1.008 | 1.000 | 1.008 | +0.53 | 69.31 | 71.92 | 1.038 | +2.61 |
| A2 | 330.85 | 334.80 | 1.003 | 1.012 | 1.012 | +3.95 | 315.40 | 314.14 | 0.996 | -1.25 |
| A3 | 250.48 | 251.97 | 1.006 | 1.004 | 1.006 | +1.48 | 240.60 | 236.98 | 0.985 | -3.63 |
| A4 | 45.30 | 46.16 | 1.019 | 1.012 | 1.019 | +0.86 | 44.18 | 45.61 | 1.032 | +1.43 |
| calibration (no library code) | 1.43 | 1.44 | 1.007 | 1.006 | 1.007 | +0.01 | | | | |

Reported separately (the exception's cost swamps the library's; isolated mode only, not in the mixed runs):

| Scenario | | Baseline ns | Candidate ns | Ratio |
|---|---|---:|---:|---:|
| X1 | MapSafe, every call throws (reported separately) | 5031 | 4971 | 0.988 |

Marked slower: none. The many-call-site scenarios (M1.int, M2.class) are judged by the mixed statistic only (B-4 rule 2); their isolated ratio is shown, never marked.

