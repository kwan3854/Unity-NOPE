# Package samples in Unity (#216, #108, #88)

This project compiles every sample of `Packages/Unity-NOPE/Samples~` (`Basics`, `AsyncUniTask`, `VContainer`, `MessagePipe`, and `CSharpFunctionalExtensionsInterop`) from its assembly definition, which .NET does not read. Unity resolves each sample's references (`NOPE.Runtime`, `UniTask`, `VContainer`, `MessagePipe`, and the precompiled `CSharpFunctionalExtensions.dll`), honours each sample's `versionDefines` and `defineConstraints`, and runs EditMode checks in `Assets/SampleChecks`. The workflow `.github/workflows/unity-samples.yml` runs it on Unity 6000.0.85f2.

- **.NET CI** also compiles the C# of `CSharpFunctionalExtensionsInterop` in `dotnet/migration` (`Sample` with `NOPE_UNITASK`, `Sample.Plain` without) and runs its round-trip tests in `dotnet/migration/Tests`.

## What a run does

1. `.github/scripts/prepare_sample_project.py` sets up the project as a user's project would be:
   - It copies the sample to `Assets/Samples/Unity NOPE/<version>/CSharpFunctionalExtensions interop/`, where the
     Package Manager imports it.
   - It copies the `netstandard2.0` DLL of CSharpFunctionalExtensions to `Assets/Plugins`. The version is the one
     `dotnet/migration/Directory.Packages.props` pins. The DLL comes from a locked NuGet restore of `Sample.Plain`,
     which fails with NU1403 when the package does not have the content hash of the lock file. Its SHA-256 must equal
     the one `dotnet/benchmarks/HeadToHead/catalogue.json` pins for that version.
   - With `--config plain`, it also removes UniTask, VContainer and MessagePipe from the manifest and `NOPE_UNITASK` from the scripting defines.

   Nothing it copies is committed: the sample stays in the package only, and the DLL is never vendored.
2. Unity compiles the project and runs its EditMode checks (`Assets/SampleChecks`):
   - Unity built the sample's assembly from its asmdef, from every `.cs` file of the folder.
   - The assembly references the DLL in `Assets/Plugins`, `NOPE.Runtime`, and `UniTask` exactly with `NOPE_UNITASK`.
   - The `Task` bridge (methods that return `UniTask`) is in the assembly exactly with `NOPE_UNITASK`.

   The checks find the sample by name and do not reference it. An asmdef that Unity skips (a define constraint, an
   excluded platform) therefore fails here with a message, not with a CS0246.
3. The job fails in any of these cases:
   - a test fails;
   - the Editor log has an `error CS` line;
   - `Library/ScriptAssemblies/NOPE.Samples.CSharpFunctionalExtensionsInterop.dll` is missing;
   - the executed-test gate does not see its 2 tests (`ci-samples-<config>-6000.0.85f2` in
     `dotnet/tests/test-floors.json`).

   It annotates warnings in the sample's files without failing.

| Configuration | Project | Sample assemblies built |
|---|---|---|
| `unitask` | as committed: UniTask 2.5.11 and VContainer 1.19.0 (matching `Packages/manifest.json`), MessagePipe 1.8.2 (matching `dotnet/tests/NOPE.Coexistence/Unity/Packages/manifest.json`), `NOPE_UNITASK` in the Standalone defines | `Basics`, `AsyncUniTask`, `VContainer`, `MessagePipe`, `CSharpFunctionalExtensionsInterop` (with `Task` bridge) |
| `plain` | without UniTask, VContainer, MessagePipe and `NOPE_UNITASK` | `Basics`, `CSharpFunctionalExtensionsInterop` (without `Task` bridge); `AsyncUniTask`, `VContainer` and `MessagePipe` are skipped cleanly by their define constraints with zero errors |

## When it runs

On pull requests into `develop` or `main`, and on pushes to them, that touch one of:

- `Packages/Unity-NOPE/Samples~/**`
- `Packages/Unity-NOPE/Runtime/**/*.asmdef`
- `dotnet/migration/Directory.Packages.props`
- the inputs of the DLL's restore and checks: `dotnet/migration/*/packages.lock.json`,
  `dotnet/migration/Sample.Plain/NOPE.Migration.Sample.Plain.csproj` and `dotnet/benchmarks/HeadToHead/catalogue.json`
- this folder
- the workflow
- the preparation script

Any other pull request starts no run of the workflow, so it uses no Unity license. A run can also be started by hand
(`workflow_dispatch`).

## Running it locally

From the repository root, with Unity 6000.0.85f2 (macOS path shown):

```sh
export NUGET_PACKAGES="$PWD/.nuget-sample"          # any empty folder
dotnet restore dotnet/migration/Sample.Plain/NOPE.Migration.Sample.Plain.csproj --locked-mode
python3 .github/scripts/prepare_sample_project.py --config unitask --packages "$NUGET_PACKAGES"   # or plain
/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity -batchmode -nographics \
  -projectPath dotnet/migration/Unity -runTests -testPlatform EditMode -testResults "$PWD/sample-results.xml"
```

Afterwards, run `git checkout -- dotnet/migration/Unity` (after `plain`) and delete `Library`, `Assets/Samples` and
`Assets/Plugins` (all ignored by git).
