using System;
using System.Collections.Generic;
using System.Composition;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The code-fix assembly and the compiler (#305). Unity hands NOPE.Analyzers.CodeFixes.dll to its compiler like
    /// the analyzer assembly, because the label that puts a DLL into the project files an IDE reads also puts it on
    /// the compiler's command line. The assembly references Microsoft.CodeAnalysis.Workspaces, which no compiler has.
    /// These tests say why that does no harm: a compiler reads the metadata, finds no analyzer and no generator, and
    /// never loads the assembly.
    /// </summary>
    [TestFixture]
    public class CodeFixHostTests
    {
        [Test]
        public void FixAssembly_CompilerLoader_FindsNothingLoadsNothingAndReportsNothing()
        {
            var loader = new CountingLoader();
            var reference = new AnalyzerFileReference(ShippedFixes.Assembly.Location, loader);
            var failures = new List<string>();
            reference.AnalyzerLoadFailed += (sender, e) => failures.Add(e.ErrorCode + ": " + e.Message);

            CollectionAssert.IsEmpty(reference.GetAnalyzers(LanguageNames.CSharp), "analyzers for C#");
            CollectionAssert.IsEmpty(reference.GetAnalyzersForAllLanguages(), "analyzers for all languages");
            Assert.AreEqual(0, Generators(reference), "generators");
            CollectionAssert.IsEmpty(failures, "what the compiler would print as CS8032, CS8033 or CS8034");
            Assert.AreEqual(0, loader.Loads, "the compiler loaded the assembly");
        }

        [Test]
        public void FixAssembly_References_AreTheAnalyzersAndWhatAnIdeHas()
        {
            var references = ShippedFixes.Assembly.GetReferencedAssemblies().ToDictionary(name => name.Name, name => name.Version);

            // Microsoft.CodeAnalysis.Workspaces is the one no compiler has. The others are what a compiler has, the
            // analyzers of the same folder, and the attributes an IDE finds the fixes by.
            CollectionAssert.AreEqual(
                new[] { "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp", "Microsoft.CodeAnalysis.Workspaces", "NOPE.Analyzers", "System.Collections.Immutable", "System.Composition.AttributedModel", "netstandard" },
                references.Keys.OrderBy(name => name, StringComparer.Ordinal).ToList());

            // Built against the Roslyn of the analyzers: a host loads an extension built against an older Roslyn, never a newer one.
            Assert.AreEqual(new Version(3, 8, 0, 0), references["Microsoft.CodeAnalysis"]);
            Assert.AreEqual(new Version(3, 8, 0, 0), references["Microsoft.CodeAnalysis.CSharp"]);
            Assert.AreEqual(new Version(3, 8, 0, 0), references["Microsoft.CodeAnalysis.Workspaces"]);

            // The fixes read the analyzers' internals, so they need the build they were compiled with.
            Assert.AreEqual(Shipped.Assembly.GetName().Version, references["NOPE.Analyzers"]);
        }

        [Test]
        public void FixAssembly_TargetsNetStandard20AndHasItsOwnFixedVersion()
        {
            Assert.AreEqual(".NETStandard,Version=v2.0", ShippedFixes.Assembly.GetCustomAttribute<TargetFrameworkAttribute>().FrameworkName);
            Assert.AreEqual("NOPE.Analyzers.CodeFixes", ShippedFixes.Assembly.GetName().Name);
            // 1.0: the fixes of NOPE003, NOPE004 and NOPE005 (#305).
            Assert.AreEqual(new Version(1, 0, 0, 0), ShippedFixes.Assembly.GetName().Version);
        }

        [Test]
        public void FixAssembly_ExportsTheFixesAndTheirBase()
        {
            CollectionAssert.AreEquivalent(
                new[] { "NOPE.Analyzers.CodeFixes.NopeCodeFix", "NOPE.Analyzers.CodeFixes.UncheckedValueCodeFix", "NOPE.Analyzers.CodeFixes.CapturingLambdaCodeFix", "NOPE.Analyzers.CodeFixes.MaybeOfUnityObjectCodeFix" },
                ShippedFixes.Assembly.GetExportedTypes().Select(type => type.FullName).ToList());
        }

        [Test]
        public void FixAssembly_EachFix_IsExportedForCSharpSharedAndFixesOneShippedRule()
        {
            var rules = Shipped.Analyzers().SelectMany(analyzer => analyzer.SupportedDiagnostics).Select(rule => rule.Id).ToList();
            var fixedRules = new List<string>();
            foreach (var provider in ShippedFixes.Providers())
            {
                var type = provider.GetType();
                var export = type.GetCustomAttribute<ExportCodeFixProviderAttribute>();
                CollectionAssert.AreEqual(new[] { LanguageNames.CSharp }, export.Languages, type.Name);
                Assert.AreEqual(type.Name, export.Name, "the name an IDE orders the fixes by");
                // An IDE makes one instance for every document; a fix keeps nothing between calls.
                Assert.IsNotNull(type.GetCustomAttribute<SharedAttribute>(), type.Name + " is not [Shared]");
                Assert.IsTrue(type.IsSealed, type.Name);
                Assert.IsEmpty(type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(field => !field.IsInitOnly).ToList(), type.Name + " has state");
                Assert.AreEqual(1, provider.FixableDiagnosticIds.Length, type.Name);
                CollectionAssert.Contains(rules, provider.FixableDiagnosticIds[0], type.Name + " fixes a rule that is not shipped");
                fixedRules.Add(provider.FixableDiagnosticIds[0]);
            }

            CollectionAssert.AreEqual(new[] { "NOPE004", "NOPE005", "NOPE003" }, fixedRules, "the rules with a fix, by the name of the fix");
        }

        /// <summary>The generators the compiler finds: GetGenerators() on Roslyn 3.8, GetGeneratorsForAllLanguages() from 4.0 on.</summary>
        private static int Generators(AnalyzerFileReference reference)
        {
            var method = typeof(AnalyzerFileReference).GetMethod("GetGeneratorsForAllLanguages", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null)
                ?? typeof(AnalyzerFileReference).GetMethod("GetGenerators", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            Assert.IsNotNull(method, "this compiler has no way to ask an analyzer reference for its generators");
            return ((System.Collections.IEnumerable)method.Invoke(reference, null)).Cast<object>().Count();
        }

        private sealed class CountingLoader : IAnalyzerAssemblyLoader
        {
            public int Loads;

            public void AddDependencyLocation(string fullPath)
            {
            }

            public Assembly LoadFromPath(string fullPath)
            {
                Loads++;
                return ShippedFixes.Assembly;
            }
        }
    }
}
