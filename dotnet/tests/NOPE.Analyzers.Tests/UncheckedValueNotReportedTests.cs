using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE003, the cases that are not reported: a read that every path reaches after a check, and the
    /// values the rule does not follow, because it would have to guess (#84: a false report is worse than
    /// a missed one).
    /// </summary>
    [TestFixture]
    public class UncheckedValueNotReportedTests
    {
        [Test]
        public void UncheckedValue_ReadInTheCheckedBranch_IsNotReported()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        if (result.IsSuccess) Log(result.Value);
        else Log(result.Error);
    }

    void B()
    {
        var result = Save();
        if (result.IsFailure) Log(result.Error);
        else Log(result.Value);
    }

    void C()
    {
        var found = Find();
        if (found.HasValue) Log(found.Value);
        if (!found.HasNoValue) Log(found.Value);
    }

    void D()
    {
        var result = Save();
        if (result.IsSuccess == true) Log(result.Value);
        if (result.IsFailure != true) Log(result.Value);
        if (result.IsSuccess is true) Log(result.Value);
        if (result.IsFailure is not true) Log(result.Value);
    }");
        }

        [Test]
        public void UncheckedValue_ReadAfterAnEarlyExit_IsNotReported()
        {
            Check.Members(@"
    int A()
    {
        var result = Save();
        if (result.IsFailure) return 0;
        return result.Value;
    }

    int B()
    {
        var result = Save();
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error);
        return result.Value;
    }

    string C()
    {
        var result = Save();
        if (result.IsSuccess) return ""ok"";
        return result.Error;
    }

    int D()
    {
        var found = Find();
        if (found.HasNoValue) return -1;
        return found.Value;
    }

    void E(List<int> values)
    {
        foreach (var unused in values)
        {
            var result = Save();
            if (result.IsFailure) continue;
            Log(result.Value);
        }
    }");
        }

        [Test]
        public void UncheckedValue_ReadInTheSameCondition_IsNotReported()
        {
            Check.Members(@"
    int A()
    {
        var result = Save();
        return result.IsSuccess ? result.Value : 0;
    }

    bool B()
    {
        var result = Save();
        return result.IsSuccess && result.Value > 0;
    }

    bool C()
    {
        var result = Save();
        return result.IsFailure || result.Value > 0;
    }

    int D()
    {
        var result = Save();
        return result.IsSuccess switch { true => result.Value, false => result.Error.Length };
    }

    int E()
    {
        var found = Find();
        while (found.HasNoValue) found = Find();
        return found.Value;
    }");
        }

        [Test]
        public void UncheckedValue_AfterTryGet_IsNotReported()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        if (result.TryGetValue(out var value)) Log(result.Value);
        if (!result.TryGetValue(out _)) return;
        Log(result.Value);
    }

    void B()
    {
        var result = Save();
        if (result.TryGetError(out var error)) Log(result.Error);
    }

    void C()
    {
        var found = Find();
        if (found.TryGetValue(out var value)) Log(found.Value);
    }");
        }

        [Test]
        public void UncheckedValue_CheckedAfterAnAwait_IsNotReported()
        {
            Check.Members(@"
    async Task<int> A()
    {
        var result = await SaveTask();
        if (result.IsFailure) return 0;
        return result.Value;
    }

    async UniTask<int> B()
    {
        var result = await SaveUniTask();
        if (result.IsFailure) return 0;
        await WorkUniTask();
        return result.Value;
    }

    async Awaitable<int> C()
    {
        var result = await SaveAwaitable();
        if (!result.IsSuccess) return 0;
        await WorkAwaitable();
        return result.Value;
    }

    async UniTask<string> D()
    {
        var result = await SaveUniTask();
        return result.IsSuccess ? ""ok"" : result.Error;
    }");
        }

        [Test]
        public void UncheckedValue_ValuesFromElsewhere_AreNotFollowed()
        {
            Check.Members(@"
    Result<int, string> field;
    Result<int, string> Property => field;
    Maybe<int> found;

    int A(Result<int, string> result) => result.Value;
    int B() => field.Value;
    int C() => Property.Value;
    int D() => found.Value;
    string E(Result<int, string>[] results) => results[0].Error;

    int F(object boxed)
    {
        if (boxed is Result<int, string> result) return result.Value;
        return 0;
    }

    int G(List<Result<int, string>> results)
    {
        var total = 0;
        foreach (var result in results) total += result.Value;
        return total;
    }

    int H()
    {
        Result<int, string> result = default;
        return result.Value;
    }

    int I(string text)
    {
        var found = Maybe<string>.From(text);
        Maybe<string> converted = text;
        return found.Value.Length + converted.Value.Length;
    }

    int J() => Result<int, string>.Success(1).Value;
    string K() => Result<int, string>.Failure(""lost"").Error;
    int L() => Maybe<int>.From(1).Value;");
        }

        [Test]
        public void UncheckedValue_AfterTheCodeHandedTheValueOn_IsNotReported()
        {
            Check.Members(@"
    void Validate(Result<int, string> result) { }
    void IsTrue(bool condition) { }
    void Refresh(ref Result<int, string> result) { }
    bool Reload(out Result<int, string> result) => throw null;

    void A()
    {
        var result = Save();
        Validate(result);
        Log(result.Value);
    }

    void B()
    {
        var result = Save();
        IsTrue(result.IsSuccess);
        Log(result.Value);
    }

    void C()
    {
        var result = Save();
        var ok = result.IsSuccess;
        if (ok) Log(result.Value);
    }

    void D()
    {
        var result = Result<int, string>.Failure(""lost"");
        Refresh(ref result);
        Log(result.Value);
    }

    void E()
    {
        var result = Save();
        Reload(out result);
        Log(result.Value);
    }

    void F()
    {
        var result = Save();
        var (ok, value, error) = result;
        if (ok) Log(result.Value);
    }

    void G()
    {
        var result = Save();
        var copy = result;
        if (copy.IsFailure) return;
        Log(result.Value);
    }

    void H()
    {
        var result = Save();
        result.Match(value => value, error => 0);
        Log(result.Value);
    }");
        }

        [Test]
        public void UncheckedValue_PathsThatDisagree_AreNotReported()
        {
            Check.Members(@"
    void A(bool flag)
    {
        var result = Save();
        if (result.IsFailure) Log(result.Error);
        Log(flag ? 1 : 2);
        if (result.IsSuccess) Log(result.Value);
    }

    void B()
    {
        var result = Save();
        var succeeded = true;
        if (result.IsFailure) succeeded = false;
        if (succeeded) Log(result.Value);
    }

    int C()
    {
        Result<int, string> result = default;
        for (var i = 0; i < 3; i++)
        {
            result = Save();
            if (result.IsSuccess) break;
        }

        return result.Value;
    }");
        }

        /// <summary>
        /// The failure reaches the read only in the third round of the loop: a success on the first round, a
        /// failure from the third on. The paths disagree.
        /// </summary>
        [Test]
        public void UncheckedValue_AStateALoopChangesLate_IsNotKnown()
        {
            Check.Members(@"
    void A()
    {
        var result = Result<int, string>.Success(1);
        var previous = Result<int, string>.Success(1);
        while (Count() > 0)
        {
            Log(previous.Error);
            previous = result;
            result = Result<int, string>.Failure(""lost"");
        }
    }");
        }

        /// <summary>A use ends what the rule knows on that path; where it meets a known failure, the paths disagree.</summary>
        [Test]
        public void UncheckedValue_AUseOnOnePath_IsNotAKnownState()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        if (Count() > 0) Use(result);
        else result = Result<int, string>.Failure(""lost"");
        Log(result.Value);
    }

    void B()
    {
        var found = Find();
        if (Count() > 0) Log(found.HasValue);
        else found = Maybe<int>.None;
        Log(found.Value);
    }");
        }

        [Test]
        public void UncheckedValue_LocalsThatOtherCodeCanChange_AreNotFollowed()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        Action check = () => { if (result.IsFailure) throw new InvalidOperationException(); };
        check();
        Log(result.Value);
    }

    void B()
    {
        var result = Save();
        Ensure();
        Log(result.Value);

        void Ensure()
        {
            if (result.IsFailure) throw new InvalidOperationException();
        }
    }

    void C()
    {
        var result = Save();
        ref var alias = ref result;
        alias = Result<int, string>.Success(1);
        Log(result.Value);
    }

    void D()
    {
        var result = Save();
        try
        {
            Work();
        }
        finally
        {
            if (result.IsFailure) throw new InvalidOperationException();
        }

        Log(result.Value);
    }

    void E()
    {
        var result = Result<int, string>.Success(1);
        try
        {
            result = Result<int, string>.Failure(""lost"");
            Work();
            result = Result<int, string>.Success(2);
        }
        catch (InvalidOperationException)
        {
        }

        Log(result.Error);
    }");
        }

        [Test]
        public void UncheckedValue_ChecksWrittenAsComparisons_AreChecks()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        if (result.IsSuccess != false) Log(result.Value);
    }

    void B()
    {
        var result = Save();
        if (result.IsFailure != true) Log(result.Value);
    }

    void C()
    {
        var found = Find();
        if (false != found.HasNoValue) return;
        Log(found.Value);
    }");
        }

        /// <summary>
        /// A write through <c>out</c>, <c>ref</c> or a deconstruction makes the value one the rule does not
        /// know, also after it knew the state.
        /// </summary>
        [Test]
        public void UncheckedValue_AfterAWrite_IsNotKnown()
        {
            Check.Members(@"
    void Make(out Result<int, string> result) => throw null;
    void Change(ref Result<int, string> result) => throw null;
    (Result<int, string>, int) Pair() => throw null;

    void A()
    {
        var result = Result<int, string>.Success(1);
        Make(out result);
        Log(result.Error);
    }

    void B()
    {
        var result = Result<int, string>.Success(1);
        Change(ref result);
        Log(result.Error);
    }

    void C()
    {
        var result = Result<int, string>.Success(1);
        int count;
        (result, count) = Pair();
        Log(result.Error);
    }

    void D()
    {
        var result = Result<int, string>.Success(1);
        (result, _) = Pair();
        Log(result.Error);
    }

    void E()
    {
        var (found, count) = Pair();
        Log(found.Error);
    }");
        }

        /// <summary>A ref local, and the local it points to, are not followed: each changes the other.</summary>
        [Test]
        public void UncheckedValue_RefLocals_AreNotFollowed()
        {
            Check.Members(@"
    Result<int, string> stored;
    ref Result<int, string> Stored() => ref stored;

    void A()
    {
        var result = Result<int, string>.Success(1);
        ref var alias = ref result;
        alias = Save();
        Log(alias.Value);
    }

    void B()
    {
        var result = Save();
        if (result.IsFailure) return;
        ref var alias = ref result;
        alias = Result<int, string>.Failure(""changed"");
        Log(result.Error);
    }

    void C()
    {
        ref var kept = ref Stored();
        Log(kept.Value);
    }");
        }

        /// <summary>
        /// NOPE's TryGetValue and TryGetError check the value they are given, also through named arguments.
        /// A method of the same name elsewhere is an ordinary call.
        /// </summary>
        [Test]
        public void UncheckedValue_TryGetByName_ChecksTheReceiver()
        {
            Check.Source(World.Usings + @"
public static class OwnChecks
{
    public static bool TryGetValue(this Result<int, string> result, out long value) => throw null;
}
" + World.Declarations + @"
public partial class Game
{
    void A()
    {
        var found = Find();
        if (MaybeExtensions.TryGetValue(value: out var item, maybe: found)) Log(found.Value);
    }

    void B()
    {
        var result = Save();
        if (!ResultExtensions.TryGetError(error: out var error, result: result)) Log(result.Value);
    }

    void C()
    {
        var result = Save();
        if (!result.TryGetValue(out long value)) Log(result.Value);
    }
}
");
        }

        /// <summary>
        /// The rule takes NOPE's TryGetValue and TryGetError by name, with the receiver as their first
        /// parameter. This holds NOPE to that shape.
        /// </summary>
        [Test]
        public void UncheckedValue_NopesTryGetMethods_AreExtensionsOfResultAndMaybe()
        {
            var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create("Shape", references: References.All);
            var nope = compilation.GetTypeByMetadataName("NOPE.Runtime.Core.Result.Result`2").ContainingAssembly;
            var found = new System.Collections.Generic.List<string>();
            Collect(nope.GlobalNamespace, found);
            found.Sort(System.StringComparer.Ordinal);

            CollectionAssert.AreEqual(
                new[]
                {
                    "MaybeExtensions.TryGetValue(this NOPE.Runtime.Core.Maybe.Maybe<T>, out T)",
                    "ResultExtensions.TryGetError(this NOPE.Runtime.Core.Result.Result<T, E>, out E)",
                    "ResultExtensions.TryGetValue(this NOPE.Runtime.Core.Result.Result<T, E>, out T)",
                },
                found);
        }

        private static void Collect(Microsoft.CodeAnalysis.INamespaceOrTypeSymbol container, System.Collections.Generic.List<string> found)
        {
            foreach (var member in container.GetMembers())
            {
                if (member is Microsoft.CodeAnalysis.INamespaceOrTypeSymbol nested)
                {
                    Collect(nested, found);
                }
                else if ((member.Name == "TryGetValue" || member.Name == "TryGetError") && member is Microsoft.CodeAnalysis.IMethodSymbol method)
                {
                    found.Add(method.ContainingType.Name + "." + method.Name + "(" + string.Join(", ", System.Linq.Enumerable.Select(method.Parameters, parameter =>
                        (parameter.Ordinal == 0 && method.IsExtensionMethod ? "this " : "") + (parameter.RefKind == Microsoft.CodeAnalysis.RefKind.Out ? "out " : "") + parameter.Type.ToDisplayString())) + ")");
                }
            }
        }

        /// <summary>Only Maybe's own None is known to be empty; From and the conversion to a Maybe are not followed.</summary>
        [Test]
        public void UncheckedValue_MaybesThatMayHoldAValue_AreNotReported()
        {
            Check.Members(@"
    static class Options
    {
        public static Maybe<int> None => throw null;
    }

    string Name() => throw null;

    void A()
    {
        var found = Options.None;
        Log(found.Value);
    }

    void B()
    {
        var found = Maybe<int>.From(Count());
        Log(found.Value);
    }

    void C()
    {
        Maybe<string> found = Name();
        Log(found.Value);
        Maybe<int> counted = Count();
        Log(counted.Value);
    }

    void D()
    {
        var found = Maybe<string>.From(Name());
        if (found.HasValue) return;
        Log(found.Value); // expect NOPE003
    }");
        }

        /// <summary>
        /// Test code is not analyzed (TestCode): in a test, a read that throws fails the test, which is how the test
        /// says what it expects. Each attribute that makes a method a test or a part of one makes its class a test
        /// class, from NUnit's assembly or from another build of it (Unity's Test Framework brings its own), and every
        /// member of that class is test code, the helpers and lambdas included.
        /// </summary>
        [TestCase("NUnit.Framework.Test")]
        [TestCase("NUnit.Framework.TestCase(1)")]
        [TestCase("NUnit.Framework.TestCaseSource(\"Cases\")")]
        [TestCase("NUnit.Framework.Theory")]
        [TestCase("NUnit.Framework.SetUp")]
        [TestCase("NUnit.Framework.TearDown")]
        [TestCase("NUnit.Framework.OneTimeSetUp")]
        [TestCase("NUnit.Framework.OneTimeTearDown")]
        [TestCase("UnityEngine.TestTools.UnityTest")]
        [TestCase("UnityEngine.TestTools.UnitySetUp")]
        [TestCase("UnityEngine.TestTools.UnityTearDown")]
        public void UncheckedValue_TestClass_IsNotAnalyzed(string attribute)
        {
            AnalyzerCase.Of(World.With("") + @"
public class Levels : Game
{
    [" + attribute + @"]
    public void Loads(int level = 0)
    {
        var result = Save();
        NUnit.Framework.Assert.That(result.Value, NUnit.Framework.Is.EqualTo(1));
        NUnit.Framework.Assert.Throws<InvalidOperationException>(() => Log(Result<int, string>.Failure(""lost"").Value));
    }

    private int Helper() => Find().Value;

    private void Local()
    {
        int Read() => Save().Value;
        Func<int> read = () => Save().Value;
    }

    private sealed class Nested
    {
        int Read(Game game) => game.Save().Value;
    }
}
" + UnityTestAttributes).Referencing(References.All.Add(References.NUnit)).Verify();
        }

        /// <summary>A class that carries TestFixture or TestFixtureSource, or derives from a test class, is a test class without a test of its own.</summary>
        [Test]
        public void UncheckedValue_FixtureAndDerivedClass_AreNotAnalyzed()
        {
            AnalyzerCase.Of(World.With("") + @"
[NUnit.Framework.TestFixture]
public class Fixture : Game
{
    int Read() => Save().Value;
}

[NUnit.Framework.TestFixtureSource(""Sources"")]
public class SourcedFixture : Game
{
    int Read() => Save().Value;
}

public abstract class TestBase<T> : Game
{
    [NUnit.Framework.SetUp]
    public void Prepare() { }
}

public class Derived : TestBase<int>
{
    int Read() => Save().Value;
}

public class DerivedTwice : Derived
{
    int Read() => Save().Value;
}

public class CustomTestAttribute : NUnit.Framework.TestAttribute
{
}

public class Custom : Game
{
    [CustomTest]
    public void Run() => Log(Save().Value);
}
").Referencing(References.All.Add(References.NUnit)).Verify();
        }

        /// <summary>
        /// Another build of NUnit counts as NUnit: the attributes are found by namespace and name, declared here in the
        /// compilation's own source.
        /// </summary>
        [Test]
        public void UncheckedValue_TestClassWithAnotherNUnitBuild_IsNotAnalyzed()
        {
            Check.Source(World.With("") + @"
public class Levels : Game
{
    [NUnit.Framework.Test]
    public void Loads() => Log(Save().Value);
}

namespace NUnit.Framework
{
    public sealed class TestAttribute : System.Attribute { }
}
");
        }

        /// <summary>
        /// The regression of #84 in Unity: every assembly there sees NUnit (com.unity.ext.nunit is auto-referenced), so
        /// NUnit alone does not make test code. A class without a test attribute is analyzed, in a compilation that
        /// references NUnit and next to a test class; so is a class that only nests a test class.
        /// </summary>
        [Test]
        public void UncheckedValue_CodeThatOnlySeesNUnit_IsAnalyzed()
        {
            AnalyzerCase.Of(World.With(@"
    void M()
    {
        var result = Save();
        Log(result.Value); // expect NOPE003
    }") + @"
public class Levels : Game
{
    [NUnit.Framework.Test]
    public void Loads() => Log(Save().Value);
}

public class Outer : Game
{
    int Read() => Save().Value; // expect NOPE003

    [NUnit.Framework.TestFixture]
    private sealed class Tests
    {
    }
}

public class Plain : Game
{
    [NUnit.Framework.Category(""Fast"")]
    [Obsolete]
    public void Run() => Log(Save().Value); // expect NOPE003
}
").Referencing(References.All.Add(References.NUnit)).Verify();
        }

        /// <summary>Each declaration in a compilation of its own: an attribute of the same name elsewhere does not make a test.</summary>
        [TestCase("namespace NUnit.Frameworks { public sealed class TestAttribute : System.Attribute { } }", "NUnit.Frameworks.Test")]
        [TestCase("namespace Framework { public sealed class TestAttribute : System.Attribute { } }", "Framework.Test")]
        [TestCase("namespace Other.NUnit.Framework { public sealed class TestAttribute : System.Attribute { } }", "Other.NUnit.Framework.Test")]
        [TestCase("namespace NUnit { public class Framework { public sealed class TestAttribute : System.Attribute { } } }", "NUnit.Framework.Test")]
        [TestCase("namespace NUnit.Framework { public sealed class FactAttribute : System.Attribute { } }", "NUnit.Framework.Fact")]
        [TestCase("namespace UnityEngine.TestTools { public sealed class TestAttribute : System.Attribute { } }", "UnityEngine.TestTools.Test")]
        [TestCase("namespace UnityEngine { public sealed class UnityTestAttribute : System.Attribute { } }", "UnityEngine.UnityTest")]
        [TestCase("namespace Other.UnityEngine.TestTools { public sealed class UnityTestAttribute : System.Attribute { } }", "Other.UnityEngine.TestTools.UnityTest")]
        public void UncheckedValue_AnAttributeThatOnlyLooksLikeATest_IsAnalyzed(string declaration, string attribute)
        {
            Check.Source(World.With("") + @"
public class Levels : Game
{
    [" + attribute + @"]
    public void Loads() => Log(Save().Value); // expect NOPE003
}
" + declaration + "\n");
        }

        /// <summary>
        /// A reference to Unity's Test Framework says nothing either: Unity 6 compiles every Editor assembly against
        /// UnityEngine.TestRunner and UnityEditor.TestRunner (#84). There, as anywhere, only test classes are left alone:
        /// a helper without a test attribute is analyzed.
        /// </summary>
        [Test]
        public void UncheckedValue_AssemblyThatSeesUnitysTestFramework_IsAnalyzedOutsideTestClasses()
        {
            var engine = Probe.Image(AnalyzerCase.Empty().Named("UnityEngine.TestRunner").File("Runner.cs", "public static class EngineRunner { }").Referencing(new[] { References.NetStandard }));
            var editor = Probe.Image(AnalyzerCase.Empty().Named("UnityEditor.TestRunner").File("Runner.cs", "public static class EditorRunner { }").Referencing(new[] { References.NetStandard }));

            AnalyzerCase.Of(World.With(@"
    void M()
    {
        var result = Save();
        Log(result.Value); // expect NOPE003
    }") + @"
public class Levels : Game
{
    [NUnit.Framework.Test]
    public void Loads() => Log(Save().Value);
}

public static class LevelData
{
    public static int First(Game game) => game.Save().Value; // expect NOPE003
}
").Referencing(References.All.Add(References.NUnit).Add(engine).Add(editor)).Verify();
        }

        /// <summary>The Unity attributes of the tests above, as UnityEngine.TestRunner declares them; NUnit's come from its assembly.</summary>
        private const string UnityTestAttributes = @"
namespace UnityEngine.TestTools
{
    public sealed class UnityTestAttribute : System.Attribute { }
    public sealed class UnitySetUpAttribute : System.Attribute { }
    public sealed class UnityTearDownAttribute : System.Attribute { }
}
";

        [Test]
        public void UncheckedValue_ReadThatIsNeverRun_IsNotReported()
        {
            Check.Members(@"
    void M()
    {
        System.Linq.Expressions.Expression<Func<int>> a = () => Save().Value;
        System.Linq.Expressions.Expression<Func<IStore, string>> b = s => s.Save().Error;
        System.Linq.Expressions.Expression<Func<Func<int>>> c = () => () => Find().Value;
    }

    void InNameOf()
    {
        var result = Save();
        Log(nameof(result.Value));
        Log(nameof(result.Error));
    }");
        }

        [Test]
        public void UncheckedValue_OtherTypesWithAValue_AreNotReported()
        {
            Check.Members(@"
    int? Nullable() => throw null;
    Lazy<int> Lazy() => throw null;
    KeyValuePair<int, string> Pair() => throw null;

    void M()
    {
        Log(Nullable().Value);
        Log(Lazy().Value);
        Log(Pair().Value);
        Log(Unit.Value);
    }");
        }

        [Test]
        public void UncheckedValue_ParametersOfLambdas_AreNotFollowed()
        {
            Check.Members(@"
    int M(List<Result<int, string>> results)
    {
        results.ForEach(result => Log(result.Value));
        Func<Maybe<int>, int> read = found => found.Value;
        return read(Find());
    }");
        }

        /// <summary>An assignment behind a condition that is the constant false never runs: it does not reach the read after it.</summary>
        [Test]
        public void UncheckedValue_AssignmentThatNeverRuns_IsNotFollowed()
        {
            Check.Members(@"
    int A()
    {
        var result = Result<int, string>.Success(1);
        if (false) result = Save();
        return result.Value;
    }

    int B()
    {
        const bool debug = false;
        var found = Maybe<int>.From(1);
        if (debug) found = Find();
        return found.Value;
    }

    int C()
    {
        var result = Result<int, string>.Success(1);
        while (false) result = Save();
        return result.Value;
    }");
        }

        /// <summary>
        /// A read of Value through the type does not compile (CS0120) and has no instance: it is not reported, the
        /// rule does not break on it, and it reports the rest.
        /// </summary>
        [Test]
        public void UncheckedValue_ReadWithoutAnInstance_IsNotReported()
        {
            AnalyzerCase.Of(World.With(@"
    void M()
    {
        Log(Result<int, string>.Value);
        var result = Save();
        Log(result.Value); // expect NOPE003
    }")).NotCompiling().Verify();
        }

        /// <summary>
        /// A write through <c>out</c>, <c>ref</c> or a deconstruction across a branching sub-expression captures
        /// the local in a flow capture before the write: the rule still forgets the prior state.
        /// </summary>
        [Test]
        public void UncheckedValue_AfterAWriteThroughAFlowCapture_IsNotKnown()
        {
            Check.Members(@"
    void Make(out Result<int, string> result, int mode) => throw null;
    void Change(ref Result<int, string> result, int mode) => throw null;
    (Result<int, string>, int) Pair() => throw null;

    void A(bool fast)
    {
        var result = Result<int, string>.Failure(""lost"");
        Make(out result, fast ? 1 : 2);
        Log(result.Value);
    }

    void B(bool fast)
    {
        var result = Result<int, string>.Failure(""lost"");
        Change(ref result, fast ? 1 : 2);
        Log(result.Value);
    }

    void C(bool fast)
    {
        var result = Result<int, string>.Failure(""lost"");
        (result, _) = fast ? Pair() : Pair();
        Log(result.Value);
    }");
        }

        /// <summary>
        /// Assigning a fresh value and checking it in the same branch condition (<c>if</c>, <c>while</c>,
        /// <c>TryGetValue</c>) checks the local on each side of the branch.
        /// </summary>
        [Test]
        public void UncheckedValue_AssignmentInACondition_IsChecked()
        {
            Check.Members(@"
    void A()
    {
        Result<int, string> result;
        if ((result = Save()).IsSuccess) Log(result.Value);
    }

    void B()
    {
        Result<int, string> result;
        while ((result = Save()).IsSuccess) Log(result.Value);
    }

    void C()
    {
        Result<int, string> result;
        if ((result = Save()).IsFailure) return;
        Log(result.Value);
    }

    void D()
    {
        Result<int, string> result;
        if ((result = Save()).TryGetValue(out var value)) Log(result.Value);
    }

    void E()
    {
        Maybe<int> found;
        while ((found = Find()).HasValue) Log(found.Value);
    }");
        }

        /// <summary>
        /// An assignment whose value the code goes on to use is a use of the local, as the local itself in that
        /// place would be: matched by a pattern, kept in a check, passed to a method, the receiver of a call.
        /// Each of these is silent without the assignment too (<c>var result = Save(); if (IsGood(result)) …</c>).
        /// </summary>
        [Test]
        public void UncheckedValue_AssignmentUsedAsAValue_IsAUseOfTheLocal()
        {
            Check.Members(@"
    bool IsGood(Result<int, string> result) => throw null;

    void A()
    {
        Result<int, string> result;
        if ((result = Save()) is { IsSuccess: true }) Log(result.Value);
    }

    void B()
    {
        Result<int, string> result;
        while ((result = Save()) is { IsSuccess: true }) Log(result.Value);
    }

    void C()
    {
        Maybe<int> found;
        if ((found = Find()) is { HasValue: true }) Log(found.Value);
    }

    void D()
    {
        Result<int, string> result;
        var ok = (result = Save()).IsSuccess;
        if (ok) Log(result.Value);
    }

    void E()
    {
        Result<int, string> result;
        if (IsGood(result = Save())) Log(result.Value);
    }

    void F()
    {
        Result<int, string> result;
        if ((result = Save()).Match(value => true, error => false)) Log(result.Value);
    }");
        }
    }
}
