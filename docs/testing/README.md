# Testing

Part of #52: the audit of the 1.4.1 test suite and the design of its replacement.

| Document | What it answers |
|---|---|
| [audit.md](audit.md) | How good is the current suite? Coverage, mutation score, defect classes with counts, a verdict per file. |
| [behavior-contract.md](behavior-contract.md) | What does the 1.4.1 public API do today? Shared rules per method family and the explicit exceptions. New tests assert sentences of this document. |
| [test-architecture.md](test-architecture.md) | How is the new suite built? One test source for .NET, Mono, IL2CPP and Unity 7; deterministic asynchronous tests; laws and properties; allocation assertions; CI gates; the prototype results; the implementation plan. |
| [behavior-mutants.json](behavior-mutants.json) | The 72 hand-written behavior mutants of the audit as data: id, file, build region, anchor, replacement, and whether the legacy suite kills each one. |
| [prototype/](prototype/README.md) | The prototype sources behind the numbers: the kit, the contract probes, the `Awaitable` double, the API scan and the mutant runner, with the commands to rerun them. #63 replaces this folder with the committed kit and tools. |

## The numbers in one place

| | 1.4.1 | Target |
|---|---:|---:|
| Tests that exist / are ever compiled | 644 / 429 | every test runs on every runtime |
| Mutation score (sync + UniTask build) | 72.4% | ≥ 95% |
| Mutation score (`Awaitable` build) | not measurable, 0 tests run | ≥ 95% |
| Line / branch coverage | 77.6% / 60.8% | ≥ 99% / ≥ 95% |
| Public members no test references | 36 of 202, and all 121 `Awaitable` members | 0 |
| Hand-seeded behavior mutants killed | 38 of 72 | all |
| Cancellation tests, allocation assertions, invocation-count assertions | 0, 0, 0 | part of every family |

## Implementation plan

The rewrite is split into issues that can be worked on in parallel after the first one. Order and dependencies are in [test-architecture.md §12](test-architecture.md#12-migration-and-issues).

| Order | Issue | Area |
|---:|---|---|
| 1 | #63 | Test infrastructure core |
| 2 | #64 | `Result`, synchronous |
| 2 | #67 | `Maybe`, synchronous |
| 2 | #69 | `Combine` and factories |
| 2 | #70 | Collections and LINQ operators |
| 2 | #71 | Laws and properties |
| 2 | #72 | Allocation suite |
| 2, then last | #73 | CI gates |
| 3 | #65 | `Result`, asynchronous, UniTask |
| 3 | #68 | `Maybe`, asynchronous, both flavors |
| 4 | #66 | `Result`, asynchronous, `Awaitable` |

Behavior that looks wrong was not changed. It is recorded in the contract and tracked in #58, #59, #60, #61, #62 and #78 (and the earlier #46, #51, #54, #55).
