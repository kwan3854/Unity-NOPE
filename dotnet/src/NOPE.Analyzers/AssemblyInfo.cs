using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;

// Written by hand (GenerateAssemblyInfo is off): what the SDK would generate depends on the SDK version
// and on the commit, and the committed DLL must be reproducible byte for byte.
//
// The version is the analyzer's own, not the package's: a release that only bumps package.json must not
// change this file's bytes. Raise it when a rule changes.
[assembly: AssemblyTitle("NOPE.Analyzers")]
[assembly: AssemblyProduct("NOPE")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]
[assembly: AssemblyInformationalVersion("1.5.0")]
[assembly: TargetFramework(".NETStandard,Version=v2.0", FrameworkDisplayName = ".NET Standard 2.0")]

// The code fixes (#305) are an assembly of their own, because they need Microsoft.CodeAnalysis.Workspaces, which
// no compiler has. They read what the rules found (what a lambda captures, where an overload takes its state)
// instead of working it out a second time.
[assembly: InternalsVisibleTo("NOPE.Analyzers.CodeFixes")]
