## .NET 9 CoreCLR, one process per row

- Round: 1 (NOPE 1.4.1 at `04779a1`, first-round harness; not rerun at `022f845`)

The "mixed 70/30" rows of group 1 of `coreclr-net9.md`, measured again with the same console harness but
with one process per row (`--filter "<group> / <scenario> / <library>" --passes 2`). This is the situation
BenchmarkDotNet creates: every delegate call site inside an operator sees a single lambda, and the JIT's
profile-guided devirtualisation can inline it. In `coreclr-net9.md` all rows share one process, as the
pipelines of a game do.

| Scenario | Library | Median ns/op | Min ns/op | B/op | Checksum |
|---|---|---:|---:|---:|---|
| mixed 70/30 | baseline (hand-written) | 5.9 | 5.7 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, capturing lambdas | 26.2 | 25.4 | 224 | ok |
| mixed 70/30 | CFE 3.7.0, capturing lambdas | 27.1 | 26.7 | 224 | ok |
| mixed 70/30 | NOPE prototype, state overloads | 6.6 | 6.5 | 0 | ok |
| mixed 70/30 | NOPE prototype, struct functors | 5.2 | 3.6 | 0 | ok |
| mixed 70/30 | NOPE 1.4.1, static lambdas | 6.6 | 6.5 | 0 | ok |
| mixed 70/30 | CFE 3.7.0, static lambdas | 14.0 | 13.5 | 0 | ok |
