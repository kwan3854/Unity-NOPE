# NOPE with VContainer

Using NOPE across a VContainer DI boundary without any adapter assembly:

- **Repository (`IQuestRepository`):** returns `Maybe<Quest>` via `TryFind` instead of `null`.
- **Service (`IQuestService` / `QuestService`):** returns `Result<QuestReward, QuestError>` using `static` lambdas with explicit state (`Ensure(playerLevel, static ...)`), so domain failures cross the DI boundary as values with zero closure allocations. Container misconfiguration still throws from VContainer.
- **Entry point (`QuestPresenter : IStartable`):** injects `IQuestService` and `IQuestView` and consumes the `Result` at the edge via deconstruction.
- **Composition root (`QuestLifetimeScope`):** registers the repository, service, view and entry point with ordinary VContainer calls.

To run it, add `QuestLifetimeScope` to a GameObject and enter Play Mode. It logs four claim attempts (success, already claimed, level too low and not found).

## What it needs

- NOPE 1.7.0 or newer (`com.kwanjoong.nope`).
- [VContainer](https://github.com/hadashiA/VContainer) 1.7.0 or newer (`jp.hadashikick.vcontainer`): the sample calls `RegisterEntryPoint<T>()` without a `Lifetime`, which older versions do not accept.

The assembly definition sets `NOPE_1_7_OR_NEWER` from `com.kwanjoong.nope` and `NOPE_SAMPLES_VCONTAINER` from `jp.hadashikick.vcontainer` 1.7.0 or newer (*Version Defines*), and compiles only when both symbols are set (*Define Constraints*). Imported into a project without VContainer 1.7.0+ (or without NOPE 1.7.0+), the sample compiles to nothing instead of breaking the build.

It also references `UniTask` by name so projects that define `NOPE_UNITASK` do not hit CS0012 on NOPE's extension methods; without UniTask, Unity drops that reference without an error.
