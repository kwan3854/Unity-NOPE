# C# language and runtime features a Unity package can use (6000.0.85f2, 6000.3.30f1, 7000.0.0a23)

Status: DRAFT, player sections are filled in as runs finish. Raw outputs are in `results/`.

## Question
Which C# language version, and which language and runtime features, can a Unity package use on Unity 6000.0.85f2,
6000.3.30f1 and 7000.0.0a23, in the Editor and in the players (6000.x: Mono, IL2CPP; 7000.0: CoreCLR, IL2CPP)?

## Method
1. **Compilers.** Ran the C# compiler each Editor bundles with `-version` and `-langversion:?`.
2. **Unity's own compiler arguments.** 6000.x: the Bee response file of an ordinary asmdef
   (`Library/Bee/artifacts/*/Boot.rsp`, invoked as `dotnet exec csc.dll /nostdlib /noconfig /shared @Boot.rsp`).
   7000.0: Unity 7 compiles through MSBuild (`<asmdef>.gen.csproj`, `Sdk="Unity.Sdk"`); the exact csc arguments come
   from a design-time MSBuild run with Unity's bundled SDK (`scripts/u7-csc-args.sh`: `ProvideCommandLineArgs=true`,
   `SkipCompilerExecution=true`), for the Editor (`Debug`) and the player (`StandaloneOSX+Release`) configuration.
3. **Compile matrix** (`scripts/csc-matrix.py`). 87 probe files in `features/`, one feature per file, each compiled
   alone (plus `features/_Polyfills.cs`) with the bundled compiler and Unity's exact references, defines and options:
   at Unity's default `-langversion`, at `-langversion:preview` (the highest value the compiler accepts), and at
   `preview` without the polyfill file. Interceptor probes get one more run with `InterceptorsNamespaces` set.
4. **Run matrix.** `scripts/gen-project.py` puts every probe that compiled at `preview` into an embedded package
   (`Packages/com.langprobe.features`, asmdef + `csc.rsp` with `-langversion:preview`), plus gate assemblies and a
   nullable probe. `scripts/run-editor.sh` lets the Editor compile it (this is the in-Unity confirmation of the
   matrix) and runs every probe inside the Editor; `scripts/player.sh` builds a macOS arm64 player and runs it.
   A probe returns `ok` only if it computed the expected value; exceptions are caught per probe.
5. **Negative checks inside Unity** (`scripts/negative.sh`): an asmdef without `csc.rsp` that uses C# 10 / C# 15
   syntax, and an asmdef whose `csc.rsp` sets `-nullable:enable -warnaserror+`.
6. **Polyfill conflicts** (`scripts/polyfill-conflict.sh`): two package assemblies that both declare
   `System.Runtime.CompilerServices.IsExternalInit`, public or internal, and a consumer that references both.
7. **Manual**: the "C# compiler", ".NET profile support" and "MSBuild compilation" pages of the 6000.0, 6000.3 and
   7000.0 manuals, accessed 2026-12-08.

## Environment
Apple M4 Max, 16 cores, 64 GB, macOS 26.4.1 (arm64). The machine was shared with about 15 other agents running Unity
builds (load average above 300 during the runs); nothing here is a timing measurement.
Players: macOS Standalone arm64, release (not development) build, managed stripping **Minimal**, IL2CPP C++ compiler
configuration **Release**, IL2CPP code generation **OptimizeSpeed**; Unity 7 builds pass `-releaseCodeOptimization`.
The runtime identity of every run is in the header of its TSV (`Application.unityVersion`,
`RuntimeInformation.FrameworkDescription`, backend define, `RuntimeFeature.IsSupported(...)`).

## How to reproduce
```
cd docs/design/2.0/experiments/csharp-language
for v in 6000.0.85f2 6000.3.30f1 7000.0.0a23; do scripts/bootstrap.sh $v; done          # creates work/, work-u7/
scripts/u7-csc-args.sh work-u7/u7000.0 Assets/Boot/Boot.gen.csproj "$PWD/work-u7/csc-args-boot.json"
python3 scripts/make-base-rsp.py 6000.0.85f2 work/u6000.0 work/base-6000.0.rsp
python3 scripts/make-base-rsp.py 6000.3.30f1 work/u6000.3 work/base-6000.3.rsp
python3 scripts/make-base-rsp.py 7000.0.0a23 work-u7/u7000.0 work-u7/base.rsp
python3 scripts/csc-matrix.py 6000.0.85f2 work/base-6000.0.rsp results/csc-6000.0.85f2.tsv work/csc-logs-6000.0
python3 scripts/csc-matrix.py 6000.3.30f1 work/base-6000.3.rsp results/csc-6000.3.30f1.tsv work/csc-logs-6000.3
python3 scripts/csc-matrix.py 7000.0.0a23 work-u7/base.rsp results/csc-7000.0.0a23.tsv work-u7/csc-logs
scripts/run-editor.sh 6000.0.85f2; scripts/run-editor.sh 6000.3.30f1; scripts/run-editor.sh 7000.0.0a23
scripts/player.sh 6000.0.85f2 il2cpp; scripts/player.sh 6000.0.85f2 mono
scripts/player.sh 7000.0.0a23 coreclr; scripts/player.sh 7000.0.0a23 il2cpp
scripts/negative.sh 6000.0.85f2; scripts/negative.sh 7000.0.0a23
scripts/polyfill-conflict.sh 6000.0.85f2 work/base-6000.0.rsp results/polyfill-conflict-6000.0.85f2.txt
scripts/polyfill-conflict.sh 7000.0.0a23 work-u7/base.rsp results/polyfill-conflict-7000.0.0a23.txt
python3 scripts/merge-results.py
```
No third-party code or NuGet packages are used.
