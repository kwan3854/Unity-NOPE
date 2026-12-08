<!-- PRs go into `develop`. Only release PRs (release/vX.Y.Z) target `main`. See CONTRIBUTING.md. -->

## Linked issue

Closes #<!-- issue number --> <!-- or "Part of #..." -->

## What and why

<!-- What changes, and why. Link design notes in docs/design/ if any. -->

## Compatibility

- [ ] No public API change (`dotnet/api/**/PublicAPI.*.txt` unchanged)
- [ ] Public API **added**: new entries are in `PublicAPI.Unshipped.txt`
- [ ] **Breaking change** (public API removed/changed, or observable behavior changed)
  - Approved breaking-change issue (`breaking-change` + `needs-approval`, approved by the maintainer): #<!-- issue -->
- [ ] `Packages/Unity-NOPE/CHANGELOG.md` has an entry under `## [Unreleased]` (required when `Packages/Unity-NOPE/Runtime/**` changes; feature PRs never bump `package.json` `version`)

## Runtimes tested

<!-- Tick what you actually ran, and say how. CI covers CoreCLR (.NET 8/9) automatically. -->

- [ ] CoreCLR / .NET (`dotnet test` in `dotnet/`)
- [ ] Mono (Unity editor, EditMode / PlayMode)
- [ ] IL2CPP (player build)
- [ ] Unity 7 (CoreCLR)
- [ ] Not applicable (docs / CI only)

Performance claims: <!-- before/after numbers with the BenchmarkDotNet environment header, or "none" -->

## Review

Review: Codex / fallback (<!-- link to the review, see docs/process/review-policy.md -->)

## Checklist

- [ ] CI is green
- [ ] Ran the local checks in CONTRIBUTING.md (`dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`)
- [ ] New files under `Packages/Unity-NOPE/` have a `.meta` file
