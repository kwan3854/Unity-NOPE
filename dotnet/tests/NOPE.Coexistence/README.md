# Coexistence smoke test: NOPE next to UniTask, R3, VContainer and MessagePipe

A project that uses NOPE usually also uses some of UniTask, R3, VContainer and MessagePipe. This test fails when a
change to NOPE (or a bump of one of those libraries) makes a name or a call ambiguous between them, or quietly
changes which method a call binds to (#109; [docs/design/04-ecosystem-coexistence.md](../../../docs/design/04-ecosystem-coexistence.md),
E-1 to E-3).

## What it checks

| Check | How | Where it runs |
|---|---|---|
| One file imports every namespace of the five libraries and compiles | [`Unity/Assets/Coexistence/AllNamespaces.cs`](Unity/Assets/Coexistence/AllNamespaces.cs). Any CS0104 or CS0121 fails the build | .NET: *Build, analyzers, API gate, tests* (both projects are in `NOPE.sln`). Unity: *Coexistence in Unity* |
| It calls every public NOPE type, one overload of every extension-method family and every other static method name | `NopeSurface` in that file. `tools/ApiCoverage --coexistence` lists what `NOPE.Runtime` and `NOPE.R3` declare and fails on anything the IL of `NopeSurface` does not use | .NET: *Coexistence*. Unity: *Coexistence in Unity*, on the assemblies Unity compiled |
| The other libraries' calls on NOPE's types bind the same methods with and without NOPE's namespaces | `ForeignCalls` (with NOPE's namespaces) and [`ForeignCallsWithoutNope.cs`](Unity/Assets/Coexistence/ForeignCallsWithoutNope.cs) (without them) hold the same bodies; the tool compares the methods each pair calls, lambdas and async state machines included | Same as above |
| R3's two-lambda `Subscribe` on `Observable<Result<T, E>>` gives no CS0121 | `ForeignCalls.R3SubscribeTwoLambdas` and its twin | Same as above |
| It imports every namespace of the libraries | `AllNamespaces_ImportsEveryNamespaceOfTheLibraries`, an EditMode test that lists the namespaces of the libraries' public types in the Editor | Unity |
| The libraries work together | `Scenario.Run`: VContainer builds MessagePipe's broker of `Result` messages; an R3 subject receives them; `NOPE.R3` and NOPE's operators transform and split values from errors. `Tests/R3/` runs the full `NOPE.R3` behavioral and zero-allocation suite in Unity too | Unity |
| Only the documented aliases are used, and `AllNamespaces.cs` declares them | [`.github/scripts/check_coexistence.py`](../../../.github/scripts/check_coexistence.py) reads every `using X = Y;` line of `README*.md` and `Packages/Unity-NOPE/Documentation~/**/*.md` | .NET: *Coexistence* |
| The known collisions still fail, exactly as documented | [`KnownCollisions.cs`](KnownCollisions.cs), [`KnownCollisionsWithAliases.cs`](KnownCollisionsWithAliases.cs), built with `-p:NopeCoexistenceProbe=true`; `check_expected_errors.py` | .NET: *Coexistence* |
| The library versions are pinned | `check_coexistence.py` | .NET: *Coexistence* |

The two lambdas in `ForeignCalls` only pass their parameter on (`Sink.Take`, `Sink.Keep`, `Sink.Same`). A body that
used the parameter as an `int` or a `string` would rule out a competing overload, and hide the ambiguity the test
looks for.

## The negative pins

| File | Line | Error | What it proves |
|---|---|---|---|
| `KnownCollisions.cs` | `default(Unit)`, `Result<Unit, string>`, `Unit.Value` | CS0104 (×3) | `Unit` collides with `R3.Unit` (E-1) |
| | `Result.Of`, `Result.SuccessIf`, `Result.FailureIf`, `Result.Combine`, `Result.CombineValues` | CS0104 (×5) | `Result`, which holds the factories, collides with `R3.Result` (E-1) |
| | `Result<int, string> ok = 1;`, `ok.Map(...)`, `Maybe`'s `Select`/`Where` inside R3's `Select`/`Where` | none | Nothing else collides: the generic `Result<T, E>` and the shared operator names on other receivers compile |
| `KnownCollisionsWithAliases.cs` | `Result.Of` in `namespace Game.Result` | CS0234 | The aliases do not help in a namespace whose last segment is `Result` (E-2, #111) |
| | `Result<Unit, string> unit = Unit.Value;` there | none | They do fix `Unit` |

A marked line that compiles, or an unmarked line that fails, means the collisions changed. Update the
documentation (README, "R3 in the same file"; E-1) and these files in the same pull request.

## Two vehicles

| | .NET (`NOPE.Coexistence`, `NOPE.Coexistence.Awaitable`) | Unity (`Unity/`, 6000.0.85f2) |
|---|---|---|
| NOPE | `src/NOPE.Runtime` (UniTask) and `src/NOPE.Runtime.Awaitable` | `Packages/Unity-NOPE` of the checkout, `NOPE_UNITASK` or `NOPE_AWAITABLE` |
| Libraries | NuGet: UniTask, R3, MessagePipe | UPM: UniTask, R3 (core from NuGet through UnityNuGet, plus `R3.Unity`), VContainer, MessagePipe and MessagePipe.VContainer |
| Compiled only there | | VContainer, UniTask's `Timeout`, MessagePipe's `IAsyncSubscriber` (UniTask in Unity, `ValueTask` on .NET), `Awaitable.AsUniTask` |
| Cost | Seconds, no license, every OS of the build job | One editor per flavor, EditMode only |

The negative pins run on .NET only: R3's core is the same `R3.dll` in both, and the build log there is plain text
that `check_expected_errors.py` reads.

## Pinned versions

| Library | .NET (`dotnet/Directory.Packages.props`) | Unity (`Unity/Packages/manifest.json`) |
|---|---|---|
| UniTask | 2.5.10 (the last on NuGet) | 2.5.11, the version of NOPE's own Unity tests (`Packages/manifest.json`) |
| R3 | 1.3.1 | `org.nuget.r3` 1.3.1, `com.cysharp.r3` 1.3.1 |
| MessagePipe | 1.8.2 | `com.cysharp.messagepipe` 1.8.2, `com.cysharp.messagepipe.vcontainer` 1.8.2 |
| MemoryPack | 1.22.0 | `com.cysharp.memorypack` 1.22.0 (`MemoryPack.Core.dll`, `MemoryPack.Generator.dll`, and `System.Collections.Immutable.dll` staged from locked NuGet restore by `.github/scripts/prepare_memorypack_unity.py`) |
| VContainer | (no NuGet package) | `jp.hadashikick.vcontainer` 1.19.0 |

`Unity/Packages/packages-lock.json` pins what those depend on. `check_coexistence.py` fails when R3 or MessagePipe
differ between the two files, when UniTask differs from the main project's, or when a library of the manifest is not
an exact version. A bump is an edit of both files (and the lock files) in one pull request.

## When it fails

- **New public API is not used by `NopeSurface`.** Add one call to `NopeSurface` in `AllNamespaces.cs`, in the
  flavor block it belongs to (`UniTaskFlavor`, `AwaitableFlavor`, or `Sync`).
- **A pair binds differently, or CS0121.** A NOPE method now competes with a library's method on the same receiver.
  Rename it (E-3: no NOPE extension reuses a name the library defines on that receiver).
- **A namespace is not imported.** A library added one: add its `using` to `AllNamespaces.cs` and, if it is a foreign
  namespace, to `ForeignCallsWithoutNope.cs` too.

## Running it locally

From `dotnet/`:

```sh
dotnet build tests/NOPE.Coexistence -c Release && dotnet build tests/NOPE.Coexistence.Awaitable -c Release
dotnet build tools/ApiCoverage -c Release
for p in NOPE.Coexistence NOPE.Coexistence.Awaitable; do
  dotnet tools/ApiCoverage/bin/Release/net9.0/ApiCoverage.dll --coexistence \
    tests/$p/bin/Release/netstandard2.1/NOPE.Runtime.dll tests/$p/bin/Release/netstandard2.1/$p.dll
  dotnet tools/ApiCoverage/bin/Release/net9.0/ApiCoverage.dll --coexistence \
    tests/$p/bin/Release/netstandard2.1/NOPE.R3.dll tests/$p/bin/Release/netstandard2.1/$p.dll
done
python3 ../.github/scripts/check_coexistence.py
```

The Unity project opens in Unity 6000.0.85f2 (`Unity/`); its tests are in *Window > General > Test Runner*,
EditMode. `ProjectSettings.asset` sets `NOPE_UNITASK`; CI switches it to `NOPE_AWAITABLE` for the other flavor.

## Covered optional integrations

The `NOPE.R3` adapter (`Packages/Unity-NOPE/Integrations/R3`, #88) is compiled and checked here in both vehicles (every public type, extension family and static method used in `NopeSurface`, next to R3's own `Subscribe`, `FromAsync`, `SelectAwait`, `FirstOrDefaultAsync` and `ToObservable`, plus its behavioral and zero-allocation tests in `Unity/Assets/Coexistence/Tests/R3/` and `dotnet/tests/NOPE.R3.Tests`).
