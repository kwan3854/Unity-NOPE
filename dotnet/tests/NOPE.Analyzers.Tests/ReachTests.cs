using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// Where the rules apply (#146, "Reach"): in a compilation that references the assembly NOPE.Runtime,
    /// and nowhere else. Unity's asmdef scope already keeps the analyzer away from other assemblies; these
    /// tests are about the analyzer's own check, which holds wherever the DLL ends up.
    /// </summary>
    [TestFixture]
    public class ReachTests
    {
        /// <summary>A shape of each rule, with a Result type of the namespace and name of NOPE's.</summary>
        private const string Shapes = @"
using System;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Result;

public class Service
{
    Result<int, string> Save() => default;

    void Ignored()
    {
        Save();
    }

    async Task Swallowed()
    {
        try { await Task.Yield(); }
        catch (Exception) { }
    }

    int Unchecked()
    {
        var result = Save();
        return result.Value;
    }

    void Callback()
    {
        _ = Save().Tap(new Action<int>(async x => await Task.Yield()));
    }

    Result<int, string> Made() => default(Result<int, string>);

    Result<int, string> Failed() => Result<int, string>.Failure(null);
}
";

        private const string MarkedShapes = @"
using System;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Result;

public class Service
{
    Result<int, string> Save() => default;

    void Ignored()
    {
        Save(); // expect NOPE001
    }

    async Task Swallowed()
    {
        try { await Task.Yield(); }
        catch (Exception) { } // expect NOPE002
    }

    int Unchecked()
    {
        var result = Save();
        return result.Value; // expect NOPE003
    }

    void Callback()
    {
        _ = Save().Tap(new Action<int>(async x => await Task.Yield())); // expect NOPE006
    }

    Result<int, string> Made() => default(Result<int, string>); // expect NOPE007

    Result<int, string> Failed() => Result<int, string>.Failure(null); // expect NOPE008
}
";

        private const string ResultType = @"
namespace NOPE.Runtime.Core.Result
{
    public readonly struct Result<T, E>
    {
        public T Value => default;

        public static Result<T, E> Failure(E error) => default;

        public Result<T, E> Tap(System.Action<T> action) => this;
    }
}
";

        [Test]
        public void Reach_AssemblyThatReferencesNope_IsAnalyzed()
        {
            AnalyzerCase.Of(MarkedShapes).Verify();
        }

        [Test]
        public void Reach_AssemblyWithoutNope_IsNotAnalyzed()
        {
            AnalyzerCase.Of(Shapes + ResultType).Referencing(References.WithoutNope).Verify();
        }

        [Test]
        public void Reach_AssemblyWithoutNope_RegistersNoAction()
        {
            // Not only silent: the analyzers do no work at all in an assembly that does not reference NOPE.
            var without = AnalyzerCase.Of(Shapes + ResultType).Referencing(References.WithoutNope).Actions();
            var with = AnalyzerCase.Of(Shapes).Actions();

            Assert.AreEqual("AsyncCallbackAnalyzer: 0 operation, 0 operation block, 0 syntax node; CapturingLambdaAnalyzer: 0 operation, 0 operation block, 0 syntax node; DefaultResultAnalyzer: 0 operation, 0 operation block, 0 syntax node; IgnoredResultAnalyzer: 0 operation, 0 operation block, 0 syntax node; MaybeOfUnityObjectAnalyzer: 0 operation, 0 operation block, 0 syntax node; NullArgumentAnalyzer: 0 operation, 0 operation block, 0 syntax node; SwallowedCancellationAnalyzer: 0 operation, 0 operation block, 0 syntax node; UncheckedValueAnalyzer: 0 operation, 0 operation block, 0 syntax node", without);
            Assert.AreEqual("AsyncCallbackAnalyzer: 1 operation, 0 operation block, 0 syntax node; CapturingLambdaAnalyzer: 1 operation, 0 operation block, 0 syntax node; DefaultResultAnalyzer: 1 operation, 0 operation block, 0 syntax node; IgnoredResultAnalyzer: 1 operation, 0 operation block, 0 syntax node; MaybeOfUnityObjectAnalyzer: 0 operation, 0 operation block, 0 syntax node; NullArgumentAnalyzer: 2 operation, 0 operation block, 0 syntax node; SwallowedCancellationAnalyzer: 0 operation, 0 operation block, 1 syntax node; UncheckedValueAnalyzer: 0 operation, 1 operation block, 0 syntax node", with);
        }

        [Test]
        public void Reach_AssemblyThatSeesTheTestFrameworks_RegistersEveryAction()
        {
            // NOPE003, NOPE004 and NOPE005 leave test classes alone, not assemblies (TestCode): in Unity every assembly
            // sees NUnit, and every Editor assembly sees UnityEngine.TestRunner. NOPE007 and NOPE008 leave an
            // assembly that sees NUnit alone (#306).
            var runner = Probe.Image(AnalyzerCase.Empty().Named("UnityEngine.TestRunner").File("Runner.cs", "public static class Runner { }").Referencing(new[] { References.NetStandard }));
            var tests = AnalyzerCase.Of(Shapes).Referencing(UnityObjects.All.Add(References.NUnit).Add(runner)).Actions();
            var nunit = AnalyzerCase.Of(Shapes).Referencing(UnityObjects.All.Add(References.NUnit)).Actions();

            Assert.AreEqual("AsyncCallbackAnalyzer: 1 operation, 0 operation block, 0 syntax node; CapturingLambdaAnalyzer: 1 operation, 0 operation block, 0 syntax node; DefaultResultAnalyzer: 0 operation, 0 operation block, 0 syntax node; IgnoredResultAnalyzer: 1 operation, 0 operation block, 0 syntax node; MaybeOfUnityObjectAnalyzer: 2 operation, 0 operation block, 0 syntax node; NullArgumentAnalyzer: 0 operation, 0 operation block, 0 syntax node; SwallowedCancellationAnalyzer: 0 operation, 0 operation block, 1 syntax node; UncheckedValueAnalyzer: 0 operation, 1 operation block, 0 syntax node", tests);
            Assert.AreEqual(tests, nunit);
        }

        /// <summary>NOPE005 needs UnityEngine.Object from a referenced assembly as well as NOPE.</summary>
        [Test]
        public void Reach_MaybeOfUnityObject_RegistersOnlyWhereUnityObjectIsReferenced()
        {
            string Of(string actions) => actions.Split(new[] { "; " }, StringSplitOptions.None).Single(part => part.StartsWith("MaybeOfUnityObjectAnalyzer", StringComparison.Ordinal));

            Assert.AreEqual("MaybeOfUnityObjectAnalyzer: 2 operation, 0 operation block, 0 syntax node", Of(AnalyzerCase.Of(Shapes).Referencing(UnityObjects.All).Actions()));
            Assert.AreEqual("MaybeOfUnityObjectAnalyzer: 0 operation, 0 operation block, 0 syntax node", Of(AnalyzerCase.Of(Shapes).Referencing(References.All).Actions()));
            Assert.AreEqual("MaybeOfUnityObjectAnalyzer: 0 operation, 0 operation block, 0 syntax node", Of(AnalyzerCase.Of(Shapes + ResultType).Referencing(References.WithoutNope.Add(UnityObjects.Reference)).Actions()));
        }

        [Test]
        public void Reach_TestAssembly_RegistersNoDefaultResultOrNullArgumentAction()
        {
            // NOPE007 and NOPE008 leave test code alone (a test makes such a Result on purpose): the other rules still apply there.
            var tests = AnalyzerCase.Of(Shapes).Referencing(References.All.Add(References.NUnit)).Actions();

            Assert.AreEqual("AsyncCallbackAnalyzer: 1 operation, 0 operation block, 0 syntax node; CapturingLambdaAnalyzer: 1 operation, 0 operation block, 0 syntax node; DefaultResultAnalyzer: 0 operation, 0 operation block, 0 syntax node; IgnoredResultAnalyzer: 1 operation, 0 operation block, 0 syntax node; MaybeOfUnityObjectAnalyzer: 0 operation, 0 operation block, 0 syntax node; NullArgumentAnalyzer: 0 operation, 0 operation block, 0 syntax node; SwallowedCancellationAnalyzer: 0 operation, 0 operation block, 1 syntax node; UncheckedValueAnalyzer: 0 operation, 1 operation block, 0 syntax node", tests);
        }

        [Test]
        public void Reach_NopeRuntimeItself_IsNotAnalyzed()
        {
            AnalyzerCase.Of(Shapes + ResultType).Named("NOPE.Runtime").Referencing(References.WithoutNope).Verify();
        }

        [Test]
        public void Reach_ResultTypeInAnAssemblyOfAnotherName_DoesNotCount()
        {
            var other = Probe.Image(AnalyzerCase.Of(ResultType).Named("Other.Runtime").Referencing(new[] { References.NetStandard }));

            AnalyzerCase.Of(Shapes).Referencing(new[] { References.NetStandard, other }).Verify();
        }

        [Test]
        public void Reach_AssemblyNamedNopeRuntime_Counts()
        {
            var runtime = Probe.Image(AnalyzerCase.Of(ResultType).Named("NOPE.Runtime").Referencing(new[] { References.NetStandard }));

            AnalyzerCase.Of(MarkedShapes).Referencing(new[] { References.NetStandard, runtime }).Verify();
        }

        [Test]
        public void Reach_AssemblyNamedNopeRuntimeWithoutResult_DoesNotCount()
        {
            var runtime = Probe.Image(AnalyzerCase.Of("namespace NOPE.Runtime.Core.Result { public class Other { } }").Named("NOPE.Runtime").Referencing(new[] { References.NetStandard }));

            AnalyzerCase.Of(Shapes + ResultType).Referencing(new[] { References.NetStandard, runtime }).Verify();
        }

        [Test]
        public void Reach_AssemblyNameIsCaseSensitive()
        {
            var runtime = Probe.Image(AnalyzerCase.Of(ResultType).Named("nope.runtime").Referencing(new[] { References.NetStandard }));

            AnalyzerCase.Of(Shapes).Referencing(new[] { References.NetStandard, runtime }).Verify();
        }

        [Test]
        public void Reach_ReferenceWithAnAlias_Counts()
        {
            const string source = @"
extern alias nope;
using System;
using System.Threading.Tasks;
using nope::NOPE.Runtime.Core.Result;

public class Service
{
    Result<int, string> Save() => default;

    void Ignored()
    {
        Save(); // expect NOPE001
    }

    async Task Swallowed()
    {
        try { await Task.Yield(); }
        catch (Exception) { } // expect NOPE002
    }
}
";

            AnalyzerCase.Of(source).Referencing(new[] { References.NetStandard, References.Nope.WithAliases(new[] { "nope" }), References.UniTask }).Verify();
        }

        [Test]
        public void Reach_ProjectReferenceToNope_Counts()
        {
            var runtime = AnalyzerCase.Of(ResultType).Named("NOPE.Runtime").Referencing(new[] { References.NetStandard }).Compile().ToMetadataReference();

            AnalyzerCase.Of(MarkedShapes).Referencing(new MetadataReference[] { References.NetStandard, runtime }).Verify();
        }

        [Test]
        public void Reach_ResultOfTheUsersOwnAssembly_IsNotTheOneOfNope()
        {
            const string source = @"
namespace Mine
{
    public readonly struct Result<T, E> { }

    public class Service
    {
        Result<int, string> Save() => default;
        NOPE.Runtime.Core.Result.Result<int, string> SaveNope() => default;

        void Ignored()
        {
            Save();
            SaveNope(); // expect NOPE001
        }
    }
}
";

            AnalyzerCase.Of(source).Verify();
        }
    }
}
