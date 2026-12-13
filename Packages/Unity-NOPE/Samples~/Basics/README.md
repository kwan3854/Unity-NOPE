# Basics

NOPE's synchronous API in one purchase, in `PurchaseExamples.cs`:

- **A `Result` pipeline:** `ToResultWith`, `Ensure`, `EnsureWith`, `Tap` and `Map`. The first failure skips the rest of
  the steps, and nothing throws.
- **`Maybe`:** `TryFind`, `Where` and `Map`, with no `null` to check.
- **Deconstruction:** `purchase switch { (true, var gold, _) => …, (_, _, var error) => … }`, and
  `var (hasValue, value) = price;`.
- **Without allocations:** what a step needs goes in as the state, the argument before the lambda, and every lambda is
  `static`, so nothing is captured. An error message is built by a factory (`ToResultWith`, `EnsureWith`), which runs
  only on failure.

To run it, add `BasicsSample` to a GameObject and enter Play Mode. It logs one line per example.

## What it needs

NOPE 1.7.0 or newer, and nothing else. The assembly definition sets `NOPE_1_7_OR_NEWER` from the version of
`com.kwanjoong.nope` (*Version Defines*), and compiles only when that symbol is set (*Define Constraints*). Without NOPE,
or with an older version, the sample compiles to nothing instead of failing.

It references `UniTask` by name, although it does not use UniTask. With `NOPE_UNITASK`, some of NOPE's overloads take
or return UniTask types, and the compiler needs UniTask's assembly to choose among them; without it, a call such as
`TryFind` or `Map` is error CS0012. An assembly definition of yours that uses NOPE needs the same reference. Without
UniTask, Unity drops the reference without an error.
