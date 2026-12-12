# CSharpFunctionalExtensions interop

> **Import this sample only into a project that already has CSharpFunctionalExtensions.** Without it, the project
> stops compiling with `error CS0246: The type or namespace name 'CSharpFunctionalExtensions' could not be found`.
> To undo the import, delete the folder Unity imported it to,
> `Assets/Samples/Unity NOPE/<version>/CSharpFunctionalExtensions interop`, and the error goes away.

Conversions at the boundary between code that still uses [CSharpFunctionalExtensions](https://github.com/vkhorikov/CSharpFunctionalExtensions)
and code that already uses NOPE, for a project in the middle of a migration. The guide that goes with it is
*Migrating from CSharpFunctionalExtensions*, `migrating-from-csharpfunctionalextensions.md` in the package's
`Documentation~` folder: `Packages/com.kwanjoong.nope/Documentation~` in a Unity project, `Packages/Unity-NOPE/Documentation~`
in the repository. No link here, because this README is copied to `Assets/Samples` when the sample is imported.

The sample is written and tested against CSharpFunctionalExtensions 3.7.0. The NOPE package itself does not depend on CSharpFunctionalExtensions. This code enters your project only when you import
the sample, and the import assumes you already have CSharpFunctionalExtensions, however it arrived: NuGetForUnity, the
UnityNuGet build on OpenUPM (`org.nuget.csharpfunctionalextensions`), or a DLL you copied.

## What it needs

| | Needed for | How |
|---|---|---|
| CSharpFunctionalExtensions (`CSharpFunctionalExtensions.dll`, the `netstandard2.0` build) | every file | The assembly definition lists it under *Assembly References* (`overrideReferences` with `precompiledReferences`), which works whether the DLL is auto-referenced or not |
| NOPE | every file | `NOPE.Runtime`, referenced by name |
| UniTask and the scripting define `NOPE_UNITASK` | `CfeTaskInterop.cs` only | As for NOPE's own UniTask operators. Without them that file compiles to nothing and the rest still works |

The assembly is auto-referenced, so scripts without an assembly definition (`Assembly-CSharp`) can call the conversions.
An assembly definition of yours that calls them adds a reference to `NOPE.Samples.CSharpFunctionalExtensionsInterop`.

## The conversions

```csharp
using NOPE.Samples.CSharpFunctionalExtensionsInterop;
```

| CSharpFunctionalExtensions | `ToNope()` gives | Back with |
|---|---|---|
| `Result<T, E>` | `Result<T, E>` | `ToCfe()` |
| `Result<T>` | `Result<T, string>` | `ToCfeResult()` |
| `UnitResult<E>` | `Result<Unit, E>` | `ToCfeUnitResult()` |
| `Result` (no value) | `Result<Unit, string>` | `ToCfeResult()` |
| `Maybe<T>` | `Maybe<T>` | `ToCfe()` |
| `Task<Result<T, E>>`, `Task<Result<T>>`, `Task<UnitResult<E>>`, `Task<Result>` | `UniTask<Result<…>>` (needs `NOPE_UNITASK`) | `(await uniTask)` and the method of its row, in an `async Task` method |

```csharp
// CSharpFunctionalExtensions code you have not migrated yet
Task<CSharpFunctionalExtensions.Result<Save, string>> LoadSaveAsync(string path) { /* ... */ }

// NOPE code that calls it
UniTask<Result<int, string>> LoadLevelAsync(string path) =>
    LoadSaveAsync(path)
        .ToNope()                      // UniTask<Result<Save, string>>
        .Map(save => save.Level);
```

Each conversion copies the state and the value or the error. Two things to know:

- **A NOPE failure without an error has no CSharpFunctionalExtensions equivalent.** CSharpFunctionalExtensions refuses a
  failure whose error is `null`, or an empty string for a `string` error. NOPE allows both. `ToCfe()`, `ToCfeResult()`
  and `ToCfeUnitResult()` throw `ArgumentNullException` for such a failure, as CSharpFunctionalExtensions' own `Failure`
  factories do. `default(Result<T, E>)` is one when `E` is a reference type, such as `string`, or a `Nullable<>`. For
  a value-type `E` (an enum, a struct), `default(Result<T, E>)` is a failure holding `default(E)`, and it converts to
  a CSharpFunctionalExtensions failure holding `default(E)` without an exception.
- **`Task` to `UniTask` resumes on the `SynchronizationContext` of the caller** (in Unity, the main thread when the
  call is made there), whatever thread completed the task; called on a thread without one, it resumes on the thread
  that completed the task. The guide's table of behaviour differences has the row on threads. The conversion awaits the
  task itself rather than calling `task.AsUniTask()`, which throws `InvalidOperationException` on a thread without a
  `SynchronizationContext`.

When the migration is done, nothing calls the conversions any more: delete the sample's folder.
