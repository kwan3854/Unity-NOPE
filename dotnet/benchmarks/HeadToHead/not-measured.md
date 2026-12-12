- **Task and ValueTask without a third-party package.** CFE's async API runs on `Task` and `ValueTask`, which every
  .NET runtime has, and the CFE package depends on no other package (netstandard2.0, net6.0, net8.0). NOPE's async
  API needs UniTask (`NOPE_UNITASK`) or Unity 6's `Awaitable` (`NOPE_AWAITABLE`). Outside Unity, or in code that is
  already written on `Task`, that is a difference this suite does not weigh.
- **More than results and optional values.** CFE also ships domain-modelling types (`Entity`, `ValueObject`,
  `EnumValueObject`, `ComparableValueObject`, `SimpleValueObject`) that NOPE does not have. The suite compares only
  what both libraries offer.
- **Debugging.** CFE's `Result` and `Maybe` print their state through `ToString()`, and its `Result` deconstructs
  (`var (isSuccess, isFailure, value, error) = result`); NOPE's do both once #90 is released, with one
  `Deconstruct` shape, `(isSuccess, value, error)` (positioning.md 9.1). What a debugger shows is not a number.
- **What a number cannot show.** API breadth, documentation, adoption and how long each library has been used in
  production are not measured, nor is compile time. Of a build's size, only the code each library adds to an IL2CPP
  player is measured (section "Code size").
