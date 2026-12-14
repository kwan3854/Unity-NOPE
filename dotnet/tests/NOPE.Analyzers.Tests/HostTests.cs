using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using Microsoft.CodeAnalysis;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The analyzer assembly and the compiler that hosts it (#146, "Unity loads it"). The assembly is built
    /// once against Microsoft.CodeAnalysis 3.8.0; every test project of build/NOPE.AnalyzerTests.targets
    /// runs it on another compiler, and these tests say which one.
    /// </summary>
    [TestFixture]
    public class HostTests
    {
        /// <summary>The compiler version the test project names (RoslynHostVersion), such as "3.8.0".</summary>
        internal static string Declared()
        {
            return typeof(HostTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == "RoslynHostVersion").Value;
        }

        private static Version Expected()
        {
            var version = Version.Parse(Declared());
            return new Version(version.Major, version.Minor);
        }

        [Test]
        public void Host_Compiler_IsTheVersionTheProjectNames()
        {
            var common = typeof(Compilation).Assembly.GetName().Version;
            var csharp = typeof(Microsoft.CodeAnalysis.CSharp.CSharpCompilation).Assembly.GetName().Version;

            Assert.AreEqual(Expected(), new Version(common.Major, common.Minor), "Microsoft.CodeAnalysis");
            Assert.AreEqual(Expected(), new Version(csharp.Major, csharp.Minor), "Microsoft.CodeAnalysis.CSharp");
        }

        [Test]
        public void Host_Compiler_IsOneOfTheThreeUnityBrings()
        {
            CollectionAssert.Contains(new[] { new Version(3, 8), new Version(4, 3), new Version(5, 6) }, Expected());
        }

        [Test]
        public void Host_Loader_FindsEveryAnalyzerWithoutAComplaint()
        {
            var analyzers = Shipped.Load(out var failures);

            CollectionAssert.IsEmpty(failures);
            CollectionAssert.AreEquivalent(new[] { "IgnoredResultAnalyzer", "SwallowedCancellationAnalyzer", "UncheckedValueAnalyzer", "CapturingLambdaAnalyzer", "MaybeOfUnityObjectAnalyzer", "AsyncCallbackAnalyzer", "DefaultResultAnalyzer", "NullArgumentAnalyzer" }, analyzers.Select(analyzer => analyzer.GetType().Name).ToList());
        }

        [Test]
        public void Host_AnalyzerAssembly_IsBuiltAgainstRoslyn38()
        {
            var references = Shipped.Assembly.GetReferencedAssemblies().ToDictionary(name => name.Name, name => name.Version);

            Assert.AreEqual(new Version(3, 8, 0, 0), references["Microsoft.CodeAnalysis"]);
            Assert.AreEqual(new Version(3, 8, 0, 0), references["Microsoft.CodeAnalysis.CSharp"]);
        }

        [Test]
        public void Host_AnalyzerAssembly_NeedsOnlyWhatEveryCompilerHas()
        {
            var references = Shipped.Assembly.GetReferencedAssemblies().Select(name => name.Name).OrderBy(name => name, StringComparer.Ordinal).ToList();

            CollectionAssert.AreEqual(new[] { "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp", "System.Collections.Immutable", "netstandard" }, references);
        }

        [Test]
        public void Host_AnalyzerAssembly_TargetsNetStandard20()
        {
            Assert.AreEqual(".NETStandard,Version=v2.0", Shipped.Assembly.GetCustomAttribute<TargetFrameworkAttribute>().FrameworkName);
        }

        [Test]
        public void Host_AnalyzerAssembly_ExportsOnlyTheAnalyzers()
        {
            CollectionAssert.AreEquivalent(
                new[] { "NOPE.Analyzers.IgnoredResultAnalyzer", "NOPE.Analyzers.SwallowedCancellationAnalyzer", "NOPE.Analyzers.UncheckedValueAnalyzer", "NOPE.Analyzers.CapturingLambdaAnalyzer", "NOPE.Analyzers.MaybeOfUnityObjectAnalyzer", "NOPE.Analyzers.AsyncCallbackAnalyzer", "NOPE.Analyzers.DefaultResultAnalyzer", "NOPE.Analyzers.NullArgumentAnalyzer" },
                Shipped.Assembly.GetExportedTypes().Select(type => type.FullName).ToList());
        }

        [Test]
        public void Host_AnalyzerAssembly_HasItsOwnFixedVersion()
        {
            Assert.AreEqual("NOPE.Analyzers", Shipped.Assembly.GetName().Name);
            // 1.1: NOPE003 (#84). 1.2: NOPE004 (#84). 1.3: NOPE005 (#84). 1.4: NOPE006 to NOPE008 (#306).
            // 1.5: what the code fixes read (#305): its internals, and the property of an unchecked read of NOPE003.
            Assert.AreEqual(new Version(1, 5, 0, 0), Shipped.Assembly.GetName().Version);
        }
    }
}
