# Contributing to NOPE

NOPE (`com.kwanjoong.nope`) is a Unity package that provides `Result<T, E>` and `Maybe<T>`. This guide covers how changes get into it.

- [Repository layout](#repository-layout)
- [Branches and pull requests](#branches-and-pull-requests)
- [Backward compatibility and breaking changes](#backward-compatibility-and-breaking-changes)
- [Coding standards](#coding-standards)
- [Running the checks locally](#running-the-checks-locally)
- [CHANGELOG](#changelog)
- [Reviews](#reviews)

## Repository layout

| Path | Contents |
|---|---|
| `Packages/Unity-NOPE/` | **The package** (what users install). Runtime sources: `Runtime/Core/{Result,Maybe}` |
| `Assets/Tests/` | NUnit tests (Unity Test Framework), shared with the .NET test run |
| `Assets/NOPE_Examples/` | Sample scene (VContainer + UniTask) |
| `dotnet/` | Out-of-Unity build: analyzers, public API gate, CoreCLR tests, benchmarks ([dotnet/README.md](dotnet/README.md)) |
| `docs/` | Design notes (`docs/design/`) and process docs (`docs/process/`) |
| `.github/` | CI workflows, issue and PR templates |

The repository root is a Unity project (editor version in `ProjectSettings/ProjectVersion.txt`). The package supports Unity **2022.3+**.

## Branches and pull requests

```
feature/fix branch ──PR──▶ develop ──release PR (release/vX.Y.Z)──▶ main ──tag vX.Y.Z──▶ OpenUPM
```

- **`develop`** is the integration branch. Start every change from `origin/develop` and open the PR **into `develop`**.
- **`main`** is the last release. It changes only through a release PR from `develop`, which the maintainer approves.
- Nobody pushes directly to `develop` or `main`, and nobody creates tags or GitHub Releases by hand. OpenUPM publishes every `v*` tag permanently.
- Work from an issue. The PR description says `Closes #<n>` (or `Part of #<n>`) and fills in the [PR template](.github/pull_request_template.md): compatibility, runtimes tested, and the review link.
- Keep PRs small and focused. Put mechanical changes (formatting, renames) in their own commit, separate from logic changes.
- Every CI check must be green before merge.

## Backward compatibility and breaking changes

NOPE is **backward compatible by default**. A change is *breaking* when it:

- removes or changes any public type or member: signature, parameter name or default, return type, generic constraint, `struct`/`class`, `readonly`, ...,
- changes observable behavior: return values, exception type or message contract, when callbacks run, async continuation/cancellation semantics, allocation guarantees that users rely on, or
- raises the minimum Unity version or adds a required dependency.

Breaking changes are **never implemented first**. The process:

1. Open an issue with the **Breaking change proposal** template. It gets the `breaking-change` + `needs-approval` labels.
2. The maintainer decides on the issue. On approval they remove `needs-approval` and comment.
3. Only then open the PR, linking the approved issue in the PR template's breaking-change checkbox. Where possible, add the new API first and mark the old one `[Obsolete]` in a minor release; remove it in the next major.

### Public API gate

`dotnet build` compares the runtime's public API with `dotnet/api/{core,unitask,awaitable}/PublicAPI.*.txt` (one set per scripting define) and fails on any difference:

- **New public API** → `RS0016`. Add the symbol to the matching `PublicAPI.Unshipped.txt`. The IDE quick fix, or `dotnet format analyzers NOPE.sln --diagnostics RS0016` run from `dotnet/` (so its `global.json` SDK pin applies), writes the line for you. The diff of that file is the API review.
- **Removed or changed public API** → `RS0017`. This is a breaking change, so follow the process above. Do not edit `PublicAPI.Shipped.txt` to silence it.

## Coding standards

- **Language level: C# 9**, the level Unity 2022.3 / 6000.x compile with. The `dotnet/` build enforces it (`LangVersion 9.0`), so newer syntax fails CI.
- The runtime must compile **without UnityEngine** unless `NOPE_AWAITABLE` is defined. Put `using UnityEngine;` and any Unity API inside `#if NOPE_AWAITABLE`. UniTask code goes inside `#if NOPE_UNITASK`.
- Formatting and style come from [`.editorconfig`](.editorconfig) (Allman braces, 4 spaces, LF, no trailing whitespace, no unused usings). `dotnet format --verify-no-changes` enforces it in CI.
- Analyzers: .NET analyzers (`AnalysisMode` *Recommended*) run with **warnings as errors** on the runtime. Fix the finding; if a rule really doesn't fit, turn it down in `dotnet/build/NOPE.Runtime.globalconfig` with a written reason, in the same PR.
- Any new file or folder under `Packages/Unity-NOPE/` needs its Unity `.meta` file, with a fresh GUID, committed. Unity ignores assets without one in an immutable (registry) package.
- Performance work: do not trade real-game performance for micro-benchmark wins. Include BenchmarkDotNet numbers (`dotnet/benchmarks`) with the environment header, before and after.

## Running the checks locally

You need the .NET SDK 9.x; the net8.0 tests also need the .NET 8 runtime. From `dotnet/`:

```sh
dotnet build NOPE.sln -c Release            # all define variants, analyzers as errors, public API gate
dotnet test  NOPE.sln -c Release            # Assets/Tests on CoreCLR (net8.0 + net9.0)
dotnet format NOPE.sln --verify-no-changes  # style gate; run without the flag to fix
dotnet run -c Release --project benchmarks/NOPE.Benchmarks -f net8.0 -- --filter '*' --job dry
```

The CI workflow `.github/workflows/dotnet-ci.yml` runs these on Ubuntu and Windows for every PR, and also on macOS for pushes to `develop`/`main`. Unity runs (EditMode/PlayMode on Mono, IL2CPP players) are covered by the Unity workflows and local runner scripts. Tick what you ran in the PR template.

## CHANGELOG

User-visible changes go into [`Packages/Unity-NOPE/CHANGELOG.md`](Packages/Unity-NOPE/CHANGELOG.md) under `## [Unreleased]` ([Keep a Changelog](https://keepachangelog.com/en/1.1.0/) sections: Added / Changed / Deprecated / Removed / Fixed / Performance). **Feature PRs never change `version` in `package.json`.** Only release PRs do.

## Reviews

The review process is described in [docs/process/review-policy.md](docs/process/review-policy.md). Codex reviews every PR first. When it is unavailable, Claude and Antigravity fallback reviewers take over, and high-risk PRs get two independent reviews. Every PR needs at least one completed review of its head commit with all blocking findings resolved, plus green CI. Release PRs also need the maintainer's approval.
