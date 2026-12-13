using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// The assemblies the analyzed code is compiled against: what a Unity assembly that uses NOPE references.
    /// The build puts them next to the test assembly (build/NOPE.AnalyzerTests.targets).
    /// </summary>
    internal static class References
    {
        /// <summary>The netstandard2.1 reference assembly: the API profile of Unity's ".NET Standard 2.1".</summary>
        public static readonly MetadataReference NetStandard = InOutput("References", "netstandard.dll");

        /// <summary>
        /// The net10.0 reference pack (Microsoft.NETCore.App.Ref 10.0.11) that Unity 7's CoreCLR compiles against. Unlike
        /// <see cref="NetStandard"/>, it is annotated for nullability. It includes the netstandard.dll facade, so UniTask
        /// and the stubs bind against it.
        /// </summary>
        public static readonly ImmutableArray<MetadataReference> CoreClr = Directory("References", "net10.0");

        /// <summary>UniTask, netstandard2.1 build.</summary>
        public static readonly MetadataReference UniTask = InOutput("References", "UniTask.dll");

        /// <summary>NOPE.Runtime, UniTask flavor: the assembly whose reference switches the analyzers on.</summary>
        public static readonly MetadataReference Nope = InOutput("NOPE.Runtime.dll");

        /// <summary>The stub that declares UnityEngine.Awaitable.</summary>
        public static readonly MetadataReference Unity = InOutput("UnityEngine.Stubs.dll");

        /// <summary>The doubles of Unity's built-in modules that the Unity adapters use (UnityWebRequest, JsonUtility).</summary>
        public static readonly MetadataReference ModuleDoubles = InOutput("UnityEngine.ModuleDoubles.dll");

        /// <summary>NUnit, the netstandard2.0 build these tests run on: for code under analysis that is a test itself.</summary>
        public static readonly MetadataReference NUnit = InOutput("nunit.framework.dll");

        /// <summary>Everything: an assembly that uses NOPE with UniTask on Unity 6.</summary>
        public static readonly ImmutableArray<MetadataReference> All = ImmutableArray.Create(NetStandard, Nope, UniTask, Unity);

        /// <summary>NOPE.Runtime with NOPE_UNITASK and NOPE_AWAITABLE: it has the Awaitable overloads too.</summary>
        public static readonly MetadataReference NopeWithAwaitable = InOutput("References", "Awaitable", "NOPE.Runtime.dll");

        /// <summary>The Awaitable double that <see cref="NopeWithAwaitable"/> is built against, in place of <see cref="Unity"/>.</summary>
        public static readonly MetadataReference AwaitableDouble = InOutput("References", "Awaitable", "UnityEngine.AwaitableDouble.dll");

        /// <summary>An assembly that uses NOPE with UniTask and Awaitable on Unity 6.</summary>
        public static readonly ImmutableArray<MetadataReference> AllWithAwaitable = ImmutableArray.Create(NetStandard, NopeWithAwaitable, UniTask, AwaitableDouble);

        /// <summary>An assembly that has nothing to do with NOPE.</summary>
        public static readonly ImmutableArray<MetadataReference> WithoutNope = ImmutableArray.Create(NetStandard, UniTask, Unity);

        public static string OutputPath(params string[] parts)
        {
            return Path.Combine(AppContext.BaseDirectory, Path.Combine(parts));
        }

        private static ImmutableArray<MetadataReference> Directory(params string[] parts)
        {
            var path = OutputPath(parts);
            var files = System.IO.Directory.Exists(path) ? System.IO.Directory.GetFiles(path, "*.dll") : Array.Empty<string>();
            if (files.Length == 0 || !files.Any(file => Path.GetFileName(file) == "System.Runtime.dll"))
                throw new FileNotFoundException("The build did not copy the reference pack of the analyzed code: " + path, path);
            return files.OrderBy(file => file, StringComparer.Ordinal)
                .Select(file => (MetadataReference)MetadataReference.CreateFromFile(file))
                .ToImmutableArray();
        }

        private static MetadataReference InOutput(params string[] parts)
        {
            var path = OutputPath(parts);
            if (!File.Exists(path)) throw new FileNotFoundException("The build did not copy a reference of the analyzed code: " + path, path);
            return MetadataReference.CreateFromFile(path);
        }
    }
}
