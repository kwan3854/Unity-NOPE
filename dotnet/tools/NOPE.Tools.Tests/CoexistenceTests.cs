using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using NOPE.Tools.ApiCoverage;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    /// <summary>The IL checks of the coexistence smoke test (#109): tools/ApiCoverage/Coexistence.cs.</summary>
    public sealed class CoexistenceTests
    {
        private const string Fixtures = "NOPE.Tools.Tests.CoexistenceFixtures.";

        private static readonly string[] Linq = { "System.Linq" };

        [Test]
        public void Required_ListsEveryPublicTypeAndFamilyOfTheRuntime()
        {
            var enums = new HashSet<string>(StringComparer.Ordinal);
            using var runtime = AssemblyDefinition.ReadAssembly(Repository.RuntimeAssembly);

            var required = Coexistence.Required(runtime.MainModule, enums);

            // The runtime of this assembly is the NOPE_UNITASK build with the Unity adapters. 82 extension families: 46 on
            // values and sequences (TryFind on Dictionary and on IReadOnlyDictionary from #103 among them), 36 on UniTask
            // receivers (ToMaybe on the tuple of SuppressCancellationThrow() from #106 among them). The same counts come
            // out of dotnet/api/{core,modules,unitask}.
            Assert.That(Count(required, Coexistence.TypeKind), Is.EqualTo(19)); // 17, SerializableMaybe<T> (#85) and CatchPolicy (#106)
            Assert.That(Count(required, Coexistence.ExtensionKind), Is.EqualTo(82));
            Assert.That(
                required.Where(key => key.StartsWith(Coexistence.StaticKind + " ", StringComparison.Ordinal)),
                Is.EqualTo(new[]
                {
                    "Core.Maybe.Maybe<>.From", "Core.Maybe.Maybe<>.FromAlive",
                    "Core.Result.Result.Combine", "Core.Result.Result.CombineValues", "Core.Result.Result.FailureIf", "Core.Result.Result.Of",
                    "Core.Result.Result.SuccessIf", "Core.Result.Result<,>.Failure", "Core.Result.Result<,>.Success",
                    "UnityKit.NopeJson.FromJson", "UnityKit.NopeJson.FromJsonOverwrite",
                    "UnityKit.NopeWebRequest.GetBytesUniTask", "UnityKit.NopeWebRequest.GetTextUniTask", "UnityKit.NopeWebRequest.SendUniTask",
                }.Select(name => "static NOPE.Runtime." + name)),
                "operators, property accessors and obsolete methods are not listed");
            Assert.That(required, Does.Contain("type NOPE.Runtime.Core.Result.Result<,>"));
            Assert.That(required, Does.Contain("type NOPE.Runtime.Core.Unit"));
            Assert.That(required, Does.Contain("extension NOPE.Runtime.Core.Result.ResultExtensions.Map(this Result<_, _>)"));
            Assert.That(required, Does.Contain("extension NOPE.Runtime.Core.Result.ResultExtensions.Map(this UniTask<Result<_, _>>)"));
            Assert.That(required, Does.Contain("extension NOPE.Runtime.Core.Maybe.MaybeEnumerableExtensions.Choose(this IEnumerable<Maybe<_>>)"));
            Assert.That(required, Does.Contain("extension NOPE.Runtime.UnityKit.NopeWebRequest.ToResult(this UnityWebRequest)"));
            Assert.That(required, Does.Contain("extension NOPE.Runtime.Core.Maybe.MaybeUtilExtensions.ToMaybe(this UniTask<ValueTuple<Boolean, _>>)"));
            Assert.That(enums, Is.EquivalentTo(new[] { "NOPE.Runtime.Core.Result.CatchPolicy", "NOPE.Runtime.UnityKit.NopeErrorKind" }));
        }

        [Test]
        public void Covered_CountsCallsInLambdasAndStateMachinesAndStaticMethods()
        {
            var covered = Covered("Surface", out _);

            Assert.That(covered, Does.Contain("extension NOPE.Runtime.Core.Result.ResultExtensions.Map(this Result<_, _>)"));
            Assert.That(covered, Does.Contain("extension NOPE.Runtime.Core.Result.ResultExtensions.Map(this UniTask<Result<_, _>>)"), "in a lambda");
            Assert.That(covered, Does.Contain("extension NOPE.Runtime.Core.Maybe.MaybeWhereExtensions.Where(this UniTask<Maybe<_>>)"), "in an async method");
            Assert.That(covered, Does.Contain("static NOPE.Runtime.Core.Result.Result.SuccessIf"));
            Assert.That(covered, Does.Contain("type NOPE.Runtime.Core.Maybe.MaybeWhereExtensions"));
            Assert.That(covered, Does.Not.Contain("type NOPE.Runtime.Core.Maybe.Maybe<>"), "the extensions on Maybe<T> are not its members");
            Assert.That(covered, Does.Contain("type NOPE.Runtime.UnityKit.NopeError"));
            Assert.That(covered, Does.Contain("type NOPE.Runtime.UnityKit.NopeErrorKind"), "an enum named in a signature");
            Assert.That(covered, Does.Not.Contain("extension NOPE.Runtime.Core.Result.ResultExtensions.Bind(this Result<_, _>)"));
            Assert.That(covered, Does.Not.Contain("type NOPE.Runtime.Core.Unit"));
        }

        [Test]
        public void Covered_ANamedTypeIsUsedOnlyWhenItIsAnEnum()
        {
            var covered = Covered("NamesOnly", out var required);

            Assert.That(required, Does.Contain("type NOPE.Runtime.Core.Unit"));
            Assert.That(covered, Is.EqualTo(new[] { "type NOPE.Runtime.UnityKit.NopeErrorKind" }), "boxing a Unit uses no member of it");
        }

        [Test]
        public void CompareBindings_SameBodiesAgree()
        {
            using var module = ModuleDefinition.ReadModule(Repository.TestAssembly);

            var problems = Coexistence.CompareBindings(module, Fixtures + "Calls", Fixtures + "Twin", Linq, out var compared);

            Assert.That(problems, Is.Empty);
            Assert.That(compared, Is.EqualTo(3));
        }

        [Test]
        public void CompareBindings_ReportsACallBoundElsewhereInALambdaOrAStateMachine()
        {
            using var module = ModuleDefinition.ReadModule(Repository.TestAssembly);

            var problems = Coexistence.CompareBindings(module, Fixtures + "Calls", Fixtures + "Rebound", Linq, out var compared);

            Assert.That(compared, Is.EqualTo(3));
            Assert.That(problems, Has.Count.EqualTo(2));
            Assert.That(problems[0], Does.StartWith("InLambda() binds differently"));
            Assert.That(problems[0], Does.Contain(" With: System.Int32 System.Linq.Enumerable::Count<System.Int32>("));
            Assert.That(problems[0], Does.Contain(" Without: System.Int32 System.Linq.Enumerable::Max("));
            Assert.That(problems[1], Does.StartWith("InStateMachine(Task<Int32[]>) binds differently"));
            Assert.That(problems[1], Does.Contain(" With: System.Int32 System.Linq.Enumerable::Sum("));
            Assert.That(problems[1], Does.Contain(" Without: System.Int32 System.Linq.Enumerable::Max("));
        }

        [Test]
        public void CompareBindings_ReportsAMethodWithoutTwin()
        {
            using var module = ModuleDefinition.ReadModule(Repository.TestAssembly);

            var problems = Coexistence.CompareBindings(module, Fixtures + "Calls", Fixtures + "Mismatched", Linq, out var compared);

            Assert.That(compared, Is.EqualTo(2));
            Assert.That(problems, Is.EqualTo(new[]
            {
                Fixtures + "Calls.InStateMachine(Task<Int32[]>) has no twin in " + Fixtures + "Mismatched",
                Fixtures + "Mismatched.Extra(IEnumerable<Int32>) has no twin in " + Fixtures + "Calls",
            }));
        }

        [Test]
        public void CompareBindings_ReportsAPairThatCallsNoLibrary()
        {
            using var module = ModuleDefinition.ReadModule(Repository.TestAssembly);

            var problems = Coexistence.CompareBindings(module, Fixtures + "Calls", Fixtures + "Twin", new[] { "System.Xml" }, out _);

            Assert.That(problems, Has.Count.EqualTo(3));
            Assert.That(problems, Has.All.EndsWith("calls no method of System.Xml: it checks nothing"));
        }

        [Test]
        public void CompareBindings_ReportsAMissingType()
        {
            using var module = ModuleDefinition.ReadModule(Repository.TestAssembly);

            var problems = Coexistence.CompareBindings(module, Fixtures + "Calls", Fixtures + "Absent", Linq, out var compared);

            Assert.That(problems, Is.EqualTo(new[] { "no type " + Fixtures + "Absent in " + module.Name }));
            Assert.That(compared, Is.Zero);
        }

        [TestCase("NOPE.Tools.Tests.CoexistenceFixtures.Calls", "Direct", "System.Linq.Enumerable::Select")]
        [TestCase("NOPE.Tools.Tests.CoexistenceFixtures.Calls", "InLambda", "System.Linq.Enumerable::Count")]
        [TestCase("NOPE.Tools.Tests.CoexistenceFixtures.Calls", "InStateMachine", "System.Linq.Enumerable::Sum")]
        public void Targets_FollowLambdasAndStateMachines(string type, string method, string expected)
        {
            using var module = ModuleDefinition.ReadModule(Repository.TestAssembly);
            var root = module.GetType(type);

            var targets = Coexistence.Targets(root.Methods.Single(m => m.Name == method), root).Keys.ToList();

            Assert.That(targets, Has.Some.Contains(expected));
            Assert.That(targets, Has.None.Contains("CoexistenceFixtures"), "the class's own lambdas and state machine are followed, not listed");
        }

        [Test]
        public void Display_WritesGenericArgumentsAndTypeKey_TheArity()
        {
            using var module = ModuleDefinition.ReadModule(Repository.TestAssembly);
            var reference = module.ImportReference(typeof(Dictionary<int, string>));

            Assert.That(Coexistence.Display(reference, true), Is.EqualTo("Dictionary<Int32, String>"));
            Assert.That(Coexistence.Display(reference, false), Is.EqualTo("System.Collections.Generic.Dictionary<System.Int32, System.String>"));
            Assert.That(Coexistence.TypeKey(reference), Is.EqualTo("System.Collections.Generic.Dictionary<,>"));
        }

        private static SortedSet<string> Covered(string fixture, out SortedSet<string> required)
        {
            var enums = new HashSet<string>(StringComparer.Ordinal);
            using var runtime = AssemblyDefinition.ReadAssembly(Repository.RuntimeAssembly);
            required = Coexistence.Required(runtime.MainModule, enums);
            using var module = ModuleDefinition.ReadModule(Repository.TestAssembly);
            return Coexistence.Covered(module, Fixtures + fixture, runtime.Name.Name, enums);
        }

        private static int Count(IEnumerable<string> keys, string kind)
        {
            return keys.Count(key => key.StartsWith(kind + " ", StringComparison.Ordinal));
        }
    }
}
