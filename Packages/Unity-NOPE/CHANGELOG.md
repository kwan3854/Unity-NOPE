# Changelog

All notable changes to `com.kwanjoong.nope` are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).
Section headings: Breaking, Added, Changed, Deprecated, Removed, Fixed, Performance, Security.

Entries up to 1.4.1 were reconstructed from GitHub release notes and commit history.

## [Unreleased]

### Changed
- The runtime no longer imports `UnityEngine` unless `NOPE_AWAITABLE` is defined, so the core compiles as plain netstandard2.1 / C# 9 (#47).
- `Unit.Value` no longer needs a static constructor; its value is unchanged (#50).

### Fixed
- `Or(…, task)` and the asynchronous `Combine` / `CombineValues` no longer drop the input tasks they do not await (the fallback when it is not needed; the inputs after the first failure, fault or cancellation). They observe them when they complete: with UniTask a fault is now reported through `UniTaskScheduler.UnobservedTaskException` when it happens instead of when the garbage collector finalizes the task, and pooled sources go back to their pool; an `Awaitable` is awaited and its outcome discarded. Results, the order in which inputs are awaited and the moment the returned task completes are unchanged. As before, do not await a task yourself after passing it to these methods (#60).

## [1.4.1] - 2025-08-06
### Fixed
- Synchronous `Result.Combine` / `CombineValues` now return the actual failed result instead of a default instance (#39).

## [1.4.0] - 2025-06-24
### Added
- Fallback methods: `Result.Or` / `OrElse`, `Maybe.OrElse` and `Maybe.ToResult` overloads, with sync, UniTask and Awaitable variants (#38).

## [1.3.5] - 2025-04-05
### Added
- README in Chinese, Japanese and Korean (#37).

## [1.3.4] - 2025-03-19
### Added
- Example scene and example code (`Assets/NOPE_Examples`) (#36).

## [1.3.3] - 2025-02-10
### Fixed
- `using Cysharp.Threading.Tasks` is now inside `#if NOPE_UNITASK`, so the package compiles without UniTask (#35).

## [1.3.2] - 2025-02-04
### Added
- `Result<T, E>` and `Maybe<T>` implement `IEquatable<>` and define `==` / `!=` (#31, #32).

### Fixed
- Hash code calculation of `Maybe<T>`.

## [1.3.1] - 2025-02-02
### Changed
- Extended unit tests for `Maybe` and `Result`; README fixes.

## [1.3.0] - 2025-01-31
### Breaking
- `FinallyAwaitable` was renamed to `Finally` for consistency (only affects `NOPE_AWAITABLE`) (#29).

## [1.2.0] - 2025-01-30
### Added
- `Result.TryGetValue` / `TryGetError` and `Maybe.TryGetValue` (#25, #28).

## [1.1.0] - 2025-01-30
### Added
- `BindSafe`, `MapSafe` and `TapSafe` for `Result` (#26, #27).
- `Tap` / `TapSafe` overloads that take a parameterless action.

## [1.0.3] - 2025-01-29
### Fixed
- Async `Result` factory methods take `Func<UniTask<>>` instead of `UniTask<>`; parameter names made consistent (#22, #23).

## [1.0.2] - 2025-01-29
### Changed
- More accurate comparison benchmarks and updated README results.

## [1.0.1] - 2025-01-29
### Fixed
- Wrong README examples.

## [1.0.0] - 2025-01-29
### Added
- First official release.

### Changed
- Combine methods renamed for clarity; improved result-combining logic.

## [0.3.0] - 2025-01-28
### Added
- `Maybe` extensions for dictionaries and enumerables (`TryFind`, `TryFirst`, `TryLast`, `Choose`).
- `Select` / `SelectMany` for `Maybe`; async `Maybe` and `Result` extensions for UniTask and Awaitable.
- `Result` combine methods.

### Changed
- `Result` and `Maybe` namespaces reorganized.

### Removed
- Async result extensions superseded by the combine methods.

## [0.2.1] - 2025-01-27
### Changed
- `SelectMany` takes a result selector (LINQ query syntax), with better handling of `None` in sync and async binding (#17).

## [0.2.0] - 2025-01-27
### Added
- `Maybe`: `GetValueOrThrow`, `GetValueOrDefault`, `Or`, `Where`, `Select`, `SelectMany`, plus async variants for UniTask and Awaitable.
- `Result`: `SuccessIf`, `FailureIf` (including lazy `Func<bool>` overloads) and `Of` (wraps a call with exception handling).
- Collection utility extensions.

### Changed
- Namespaces reorganized (#16).

## [0.1.0] - 2025-01-27
### Added
- Initial release: `Result<T, E>`, `Maybe<T>`, core extension methods (`Map`, `Bind`, `Tap`, `Ensure`, `Match`, ...) and UniTask / Awaitable async support (#13, #14, #15).

[Unreleased]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.1...HEAD
[1.4.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.4.0...v1.4.1
[1.4.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.5...v1.4.0
[1.3.5]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.4...v1.3.5
[1.3.4]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.3...v1.3.4
[1.3.3]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.2...v1.3.3
[1.3.2]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.1...v1.3.2
[1.3.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.3.0...v1.3.1
[1.3.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/kwan3854/Unity-NOPE/compare/v1.0.3...v1.1.0
[1.0.3]: https://github.com/kwan3854/Unity-NOPE/compare/v1.0.2...v1.0.3
[1.0.2]: https://github.com/kwan3854/Unity-NOPE/compare/v1.0.1...v1.0.2
[1.0.1]: https://github.com/kwan3854/Unity-NOPE/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/kwan3854/Unity-NOPE/compare/v0.3.0...v1.0.0
[0.3.0]: https://github.com/kwan3854/Unity-NOPE/compare/v0.2.1...v0.3.0
[0.2.1]: https://github.com/kwan3854/Unity-NOPE/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/kwan3854/Unity-NOPE/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/kwan3854/Unity-NOPE/releases/tag/v0.1.0
