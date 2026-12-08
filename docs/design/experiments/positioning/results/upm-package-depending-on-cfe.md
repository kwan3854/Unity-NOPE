## UPM package that depends on CSharpFunctionalExtensions, Unity 6000.0.85f2

- Round: 2 (harness at `a7a4805`, branch at `fe9ee42`)

A local UPM package (`unity/upm-bridge/package`) lists `"org.nuget.csharpfunctionalextensions": "3.7.0"` as a
dependency and contains code that uses CFE and `UnityEngine`. The project's only dependency is that package;
the scoped registry is `https://package.openupm.com` with the scope `org.nuget`.

- Result: **resolved, compiled and ran** (editor exit code 0)
- Unity 6000.0.85f2, Mono 6.13.0 (explicit/31fc4219)
- CFE assembly: CSharpFunctionalExtensions 3.7.0.0, built for .NETStandard,Version=v2.0, loaded from `Library/PackageCache/org.nuget.csharpfunctionalextensions@275a8850a383/lib/netstandard2.0/CSharpFunctionalExtensions.dll`
- `ValueTask` overloads in that assembly: no
- `Result.Success<int, string>(41).Map(x => x + 1)` in project code: Success(42)
- Destroyed `GameObject`: CFE `Maybe<GameObject>.From(go).HasValue` is True; the bridge package's `UnityMaybe.FromUnity(go).HasValue` is False
- Resolved packages: `com.example.cfe-unity-bridge` file:../LocalPackages/com.example.cfe-unity-bridge (local), `org.nuget.csharpfunctionalextensions` 3.7.0 (registry)
- Diagnostics `MSBU0006` / `MSBU0007` (NuGet policy) in the editor log: 0 lines
- Editor log lines that mention the package's publisher or signature:

## UPM package that depends on CSharpFunctionalExtensions, Unity 7000.0.0a23

A local UPM package (`unity/upm-bridge/package`) lists `"org.nuget.csharpfunctionalextensions": "3.7.0"` as a
dependency and contains code that uses CFE and `UnityEngine`. The project's only dependency is that package;
the scoped registry is `https://package.openupm.com` with the scope `org.nuget`.

- Result: **resolved, compiled and ran** (editor exit code 0)
- Unity 7000.0.0a23, .NET 10.0.10-dev
- CFE assembly: CSharpFunctionalExtensions 3.7.0.0, built for .NETStandard,Version=v2.0, loaded from `Library/PackageCache/org.nuget.csharpfunctionalextensions@275a8850a383/lib/netstandard2.0/CSharpFunctionalExtensions.dll`
- `ValueTask` overloads in that assembly: no
- `Result.Success<int, string>(41).Map(x => x + 1)` in project code: Success(42)
- Destroyed `GameObject`: CFE `Maybe<GameObject>.From(go).HasValue` is True; the bridge package's `UnityMaybe.FromUnity(go).HasValue` is False
- Resolved packages: `com.example.cfe-unity-bridge` file:../LocalPackages/com.example.cfe-unity-bridge (local), `org.nuget.csharpfunctionalextensions` 3.7.0 (registry)
- Diagnostics `MSBU0006` / `MSBU0007` (NuGet policy) in the editor log: 0 lines
- Editor log lines that mention the package's publisher or signature:
