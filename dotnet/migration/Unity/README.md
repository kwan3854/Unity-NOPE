# Package samples in Unity (#216, #108, #88, #295)

This project compiles every sample of `Packages/Unity-NOPE/Samples~` (`Basics`, `AsyncUniTask`, `VContainer`, `MessagePipe`, and `CSharpFunctionalExtensionsInterop`) from its assembly definition, which .NET does not read. Unity resolves each sample's references (`NOPE.Runtime`, `UniTask`, `VContainer`, `MessagePipe`, and the precompiled `CSharpFunctionalExtensions.dll`), honours each sample's `versionDefines` and `defineConstraints`, and runs EditMode checks in `Assets/SampleChecks`. The workflow `.github/workflows/unity-samples.yml` runs it on Unity 6000.0.85f2.

- **.NET CI** also compiles the C# of `CSharpFunctionalExtensionsInterop` in `dotnet/migration` (`Sample` with `NOPE_UNITASK`, `Sample.Plain` without) and runs its round-trip tests in `dotnet/migration/Tests`.

## What a run does

1. `.github/scripts/prepare_sample_project.py` sets up the project as a user's project would be:
   - It copies every sample to `Assets/Samples/Unity NOPE/<version>/<sample>/`, where the Package Manager imports it.
   - It copies the `netstandard2.0` DLL of CSharpFunctionalExtensions to `Assets/Plugins`. The version is the one
     `dotnet/migration/Directory.Packages.props` pins. The DLL comes from a locked NuGet restore of `Sample.Plain`,
     which fails with NU1403 when the package does not have the content hash of the lock file. Its SHA-256 must equal
     the one `dotnet/benchmarks/HeadToHead/catalogue.json` pins for that version.
   - It reads the samples' floors: the version each sample's `versionDefines` require of VContainer and MessagePipe.
     Each must be a version (an empty expression accepts versions the sample does not compile with), the samples must
     agree on it, and the asmdefs of `Assets/SampleChecks` must name the same one.
   - With `--config plain`, `awaitable` or `floors`, it sets the manifest and the Standalone scripting defines as the
     table below says.

   Nothing it copies is committed: the sample stays in the package only, and the DLL is never vendored.
2. Unity compiles the project and runs its EditMode checks (`Assets/SampleChecks`):
   - Unity built each sample's assembly from its asmdef, from every `.cs` file of the folder, exactly in the
     configurations whose packages and defines it needs.
   - The assembly references what its asmdef names: `UniTask` whenever the package is installed, with or without
     `NOPE_UNITASK`. `NOPE_UNITASK` and `NOPE_AWAITABLE` are defined exactly as configured.
   - The `Task` bridge of the interop sample (methods that return `UniTask`) is in the assembly exactly with `NOPE_UNITASK`.
   - The samples' own tests run (`SampleBehaviourTests`, and those of `EditorUniTask`, `EditorVContainer` and
     `EditorMessagePipe` where their samples are built).

   The checks find the sample by name and do not reference it. An asmdef that Unity skips (a define constraint, an
   excluded platform) therefore fails here with a message, not with a CS0246.
3. The job fails in any of these cases:
   - a test fails;
   - the Editor log has an `error CS` line, or a warning in a sample's files;
   - `Packages/packages-lock.json` shows that Unity resolved another version of UniTask, VContainer or MessagePipe than
     the manifest asks for (`prepare_sample_project.py --resolved`);
   - a sample's assembly in `Library/ScriptAssemblies` is missing, or present where the table says it is not built;
   - the executed-test gate does not see the configuration's tests (`ci-samples-<config>-6000.0.85f2` in
     `dotnet/tests/test-floors.json`).

| Configuration | Project | Sample assemblies built |
|---|---|---|
| `unitask` | as committed: UniTask 2.5.11 and VContainer 1.19.0 (matching `Packages/manifest.json`), MessagePipe 1.8.2 (matching `dotnet/tests/NOPE.Coexistence/Unity/Packages/manifest.json`), `NOPE_UNITASK` in the Standalone defines | `Basics`, `AsyncUniTask`, `VContainer`, `MessagePipe`, `CSharpFunctionalExtensionsInterop` (with `Task` bridge) |
| `plain` | without UniTask, VContainer, MessagePipe and `NOPE_UNITASK` | `Basics`, `CSharpFunctionalExtensionsInterop` (without `Task` bridge); `AsyncUniTask`, `VContainer` and `MessagePipe` are skipped cleanly by their define constraints with zero errors |
| `awaitable` | VContainer at the samples' floor (1.7.0), `NOPE_AWAITABLE` instead of `NOPE_UNITASK`, no UniTask, no MessagePipe | `Basics`, `CSharpFunctionalExtensionsInterop` (without `Task` bridge), `VContainer` (without its `UniTask` reference); `AsyncUniTask` and `MessagePipe` are skipped |
| `floors` | MessagePipe at the samples' floor (1.3.0), VContainer 1.6.0 (below its floor), UniTask 2.5.11 and `NOPE_UNITASK` | `Basics`, `AsyncUniTask`, `MessagePipe`, `CSharpFunctionalExtensionsInterop` (with `Task` bridge); `VContainer` is skipped by its version define |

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
python3 .github/scripts/prepare_sample_project.py --config unitask --packages "$NUGET_PACKAGES"   # or plain, awaitable, floors
/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity -batchmode -nographics \
  -projectPath dotnet/migration/Unity -runTests -testPlatform EditMode -testResults "$PWD/sample-results.xml"
python3 .github/scripts/prepare_sample_project.py --resolved
```

Afterwards, run `git checkout -- dotnet/migration/Unity` (after any configuration but `unitask`) and delete `Library`,
`Assets/Samples` and `Assets/Plugins` (all ignored by git).
