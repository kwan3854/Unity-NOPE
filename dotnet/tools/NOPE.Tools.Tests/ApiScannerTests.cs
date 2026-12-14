using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using NOPE.Tools.ApiCoverage;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    public sealed class ApiScannerTests
    {
        private const string Fixtures = "NOPE.Tools.Tests.ApiFixtures.";

        private static readonly string[] NoNamespaces = Array.Empty<string>();

        [TestCase("DirectCall", "Maybe`1::From(T)")]
        [TestCase("MethodGroup", "Result`2::Failure(E)")]
        [TestCase("Lambda", "Result`2::Success(T)")]
        [TestCase("GenericInstantiation", "ResultExtensions::Map(NOPE.Runtime.Core.Result.Result`2<TOriginal,E>,System.Func`2<TOriginal,TNew>)")]
        [TestCase("PropertyAccessor", "Maybe`1::get_HasValue()")]
        [TestCase("Operator", "Maybe`1::op_Equality(NOPE.Runtime.Core.Maybe.Maybe`1<T>,NOPE.Runtime.Core.Maybe.Maybe`1<T>)")]
        [TestCase("Conversion", "Maybe`1::op_Implicit(T)")]
        [TestCase("Field", "Unit::Value")]
        [TestCase("AsyncMethod", "Maybe`1::get_HasNoValue()")]
        [TestCase("ConstrainedEquals", "Maybe`1::Equals(System.Object)")]
        [TestCase("ConstrainedGetHashCode", "Result`2::GetHashCode()")]
        public void Scan_CountsOneReference(string fixture, string expected)
        {
            Assert.That(ReferencedFrom(new[] { Fixtures + fixture }, NoNamespaces), Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void Scan_NamingATypeReferencesNoMember()
        {
            Assert.That(ReferencedFrom(new[] { Fixtures + "Nothing" }, NoNamespaces), Is.Empty);
        }

        [Test]
        public void Scan_AConstrainedCallOfAMethodTheStructDoesNotOverride_ReferencesNoMember()
        {
            Assert.That(ReferencedFrom(new[] { Fixtures + "ConstrainedWithoutOverride" }, NoNamespaces), Is.Empty);
        }

        [Test]
        public void Scan_AReferenceFromTheKitNamespaceDoesNotCount()
        {
            // The fixture does reference the member ...
            Assert.That(ReferencedFrom(new[] { ApiScanner.KitNamespace }, NoNamespaces), Is.EqualTo(new[] { "Maybe`1::get_None()" }));

            // ... and the scan of the whole assembly, as the tool runs it, does not see it.
            var referenced = ReferencedFrom(NoNamespaces, new[] { ApiScanner.KitNamespace });
            Assert.That(referenced, Has.None.EqualTo("Maybe`1::get_None()"));
            Assert.That(referenced, Has.Member("Maybe`1::From(T)"), "the other fixtures still count");
        }

        [Test]
        public void Scan_AnIgnoredNamespaceCoversTheNamespacesBelowIt_ButNotItsNeighbours()
        {
            Assert.That(ApiScanner.IsInNamespace("NOPE.TestKit", "NOPE.TestKit"), Is.True);
            Assert.That(ApiScanner.IsInNamespace("NOPE.TestKit.Drivers", "NOPE.TestKit"), Is.True);
            Assert.That(ApiScanner.IsInNamespace("NOPE.TestKitchen", "NOPE.TestKit"), Is.False);
            Assert.That(ApiScanner.IsInNamespace("NOPE.Tests", "NOPE.TestKit"), Is.False);
        }

        [Test]
        public void Scan_ListsThePublicMembersOfTheRuntime()
        {
            var members = Scan(NoNamespaces, NoNamespaces, true);

            // 84 members exist without defines and 122 are added by NOPE_UNITASK.
            // The Unity adapters (#147) add 12 in the region none (NopeError 9, NopeJson 2, ToResult) and 3 with
            // NOPE_UNITASK; the six members of the enum NopeErrorKind are constants, which are not listed.
            // Unit's equality (#102) adds 4 in the region none: Equals(object), GetHashCode, == and != (its
            // IEquatable<Unit>.Equals is explicit, so not public). #90 adds 5 in the region none: ToString of Result,
            // Maybe and Unit, and Deconstruct of Result and Maybe.
            // The parity operators of #91 add 4 in the region none (TapError, Check, EnsureWith, GetValueOrDefault) and 7
            // with NOPE_UNITASK (TapError and Check with three shapes each, EnsureWith with a task receiver).
            // The state-passing overloads of #81 add 17 in the region none: 11 on Result, 6 on Maybe (ToResultWith
            // included), and 10 with NOPE_UNITASK: the overloads reserved for #105, obsolete as errors (6 on Result, 4 on
            // Maybe).
            // #105 and #212 (one change, sized to fit the release budget) add 12 with NOPE_UNITASK, for Map, Bind, Tap,
            // Ensure and Match of Result: the 5 state overloads with a task receiver and a synchronous callback (#212), the 5
            // with a task receiver and an asynchronous callback, and Bind and Ensure with a plain receiver and an
            // asynchronous callback (#105). The reserved Map, Tap and Match become those overloads, with the same signatures.
            // The collection helpers of #103 add 4 in the region none: TryFind on Dictionary and on IReadOnlyDictionary,
            // and Combine and CombineValues over IReadOnlyList. They have no async overloads.
            // SerializableMaybe<T> (#85) adds 2 in the region none: None and ToMaybe (its constructor is not listed).
            // #238 adds 10 with NOPE_UNITASK: OrElse, TapError and Check of Result and Map, Bind, Tap and Match of Maybe
            // with a state, a task receiver and an asynchronous callback (7), and OrElse, Check and Maybe's Bind with a
            // state, a plain receiver and an asynchronous callback (3). The reserved TapError and the reserved Map, Tap
            // and Match of Maybe become the other four, with the same signatures.
            // #106 adds 5 in the region none, the overloads of Result.Of, MapSafe, BindSafe and TapSafe (two) with a
            // CatchPolicy (the two members of the enum are constants, which are not listed), and 14 with NOPE_UNITASK:
            // the 13 asynchronous overloads with a CatchPolicy and ToMaybe on UniTask<(bool IsCanceled, T Result)>.
            Assert.That(members.Count, Is.EqualTo(206 + 15 + 4 + 5 + 11 + 17 + 10 + 12 + 4 + 2 + 10 + 19));
            Assert.That(members.Count(member => member.Region == BuildRegions.None), Is.EqualTo(84 + 12 + 4 + 5 + 4 + 17 + 4 + 2 + 5));
            Assert.That(members.Count(member => member.Region == BuildRegions.UniTask), Is.EqualTo(122 + 3 + 7 + 10 + 12 + 10 + 14));
            Assert.That(members.Select(member => member.Name), Has.None.Contains("NopeErrorKind::"), "constants are not listed");
            Assert.That(members.Select(member => member.Name), Has.None.Contains("::.ctor"), "constructors are not listed");
            Assert.That(members.Where(member => member.File == null || !File.Exists(member.File)).Select(member => member.Name), Is.Empty, "every member has a source file");
        }

        [TestCase("Maybe`1::From(T)", "Maybe.cs", BuildRegions.None)]
        [TestCase("ResultExtensions::Map(NOPE.Runtime.Core.Result.Result`2<TOriginal,E>,System.Func`2<TOriginal,TNew>)", "ResultExtensions.Map.cs", BuildRegions.None)]
        [TestCase(
            "ResultExtensions::Map(Cysharp.Threading.Tasks.UniTask`1<NOPE.Runtime.Core.Result.Result`2<TOriginal,E>>,System.Func`2<TOriginal,TNew>)",
            "ResultExtensions.Map.cs", BuildRegions.UniTask, Description = "an async method: its code is in a state machine")]
        public void Scan_LocatesAMemberByItsCode(string name, string file, string region)
        {
            var member = Scan(NoNamespaces, NoNamespaces, true).Single(candidate => Short(candidate) == name);

            Assert.That(Path.GetFileName(member.File), Is.EqualTo(file));
            Assert.That(member.Region, Is.EqualTo(region));
        }

        [TestCase("Unit::Value", "Unit.cs", "public static readonly Unit Value;", Description = "a field without code: no initializer, so no static constructor")]
        [TestCase("NopeError::get_Kind()", "NopeError.cs", "public NopeErrorKind Kind { get; }", Description = "an auto-property has no sequence point")]
        public void Scan_LocatesAMemberWithoutCodeByItsDeclaration(string name, string file, string declaration)
        {
            var member = Scan(NoNamespaces, NoNamespaces, true).Single(candidate => Short(candidate) == name);

            Assert.That(Path.GetFileName(member.File), Is.EqualTo(file));
            Assert.That(File.ReadAllLines(member.File)[member.Line - 1].Trim(), Is.EqualTo(declaration));
            Assert.That(member.Region, Is.EqualTo(BuildRegions.None));
        }

        [Test]
        public void DocumentsOf_ATypeWithoutCode_IsTheFileThatDeclaresIt()
        {
            // Until #102 Unit was the runtime's type without code and Scan reached this fallback through Unit::Value.
            // The fixture is a type of this assembly. Scanning this whole assembly as the runtime does not work: its
            // symbols also name Microsoft.NET.Test.Sdk's Program.cs in the NuGet cache, so its sources would be every
            // *.cs file below the home directory.
            var type = typeof(TypeWithoutCodeFixture.FieldOnly);
            const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            Assert.That(type.GetMethods(Declared), Is.Empty, "the fixture has no method");
            Assert.That(type.GetConstructors(Declared), Is.Empty, "the fixture has no constructor, not even a static one");

            using var assembly = AssemblyDefinition.ReadAssembly(Repository.TestAssembly, new ReaderParameters { ReadSymbols = true });
            var definition = assembly.MainModule.GetType(type.FullName);
            var sources = Directory.EnumerateFiles(Path.Combine(Repository.Root, "dotnet", "tools", "NOPE.Tools.Tests"), "*.cs")
                .OrderBy(file => file, StringComparer.Ordinal).ToList();
            Assert.That(sources.Select(Path.GetFileName), Has.Member("ApiScannerTests.cs"), "a file that names the type without declaring it");

            Assert.That(ApiScanner.DocumentsOf(definition, sources).Select(Path.GetFileName), Is.EqualTo(new[] { "TypeWithoutCode.cs" }));
        }

        private static List<string> ReferencedFrom(IReadOnlyCollection<string> only, IReadOnlyCollection<string> ignored)
        {
            return Scan(only, ignored, false).Where(member => member.Referenced).Select(Short).ToList();
        }

        private static IReadOnlyList<ApiMember> Scan(IReadOnlyCollection<string> only, IReadOnlyCollection<string> ignored, bool locate)
        {
            return ApiScanner.Scan(Repository.RuntimeAssembly, new[] { Repository.TestAssembly }, ignored, only, locate);
        }

        /// <summary>"Maybe`1::From(T)" for "NOPE.Runtime.Core.Maybe.Maybe`1&lt;T&gt; NOPE.Runtime.Core.Maybe.Maybe`1::From(T)".</summary>
        private static string Short(ApiMember member)
        {
            var type = member.DeclaringType.Substring(member.DeclaringType.LastIndexOf('.') + 1);
            return type + member.Name.Substring(member.Name.IndexOf("::", StringComparison.Ordinal));
        }
    }
}
