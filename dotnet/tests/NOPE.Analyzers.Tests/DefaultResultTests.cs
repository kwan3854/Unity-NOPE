using System.Linq;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE007 (#306, finding U-2 of the audit on #84): a Result made as <c>default(Result&lt;T, E&gt;)</c> or
    /// <c>new Result&lt;T, E&gt;()</c>. The rule does not depend on the build of the package, so every case
    /// runs in the four builds (<see cref="Flavors"/>).
    /// </summary>
    [TestFixture]
    public class DefaultResultTests
    {
        private static readonly Flavor[] Builds = Flavors.All;

        [TestCaseSource(nameof(Builds))]
        public void DefaultResult_DefaultExpressionAndParameterlessNew_AreReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.With(@"
    public Result<int, string> Field = default(Result<int, string>); // expect NOPE007

    public Result<int, string> Expression() => default(Result<int, string>); // expect NOPE007

    public Result<int, string> Created() => new Result<int, string>(); // expect NOPE007

    public Result<int, string> TargetTyped() => new(); // expect NOPE007

    public Result<int, string> Initialized() => new Result<int, string> { }; // expect NOPE007

    public Result<int, int> ValueError() => default(Result<int, int>); // expect NOPE007

    public Result<T, E> Generic<T, E>() => default(Result<T, E>); // expect NOPE007

    public void Local()
    {
        var result = default(Result<int, string>); // expect NOPE007
        Use(result);
        Use(default(Result<int, string>)); // expect NOPE007
        Func<Result<int, string>> make = () => new Result<int, string>(); // expect NOPE007
        Use(make());
    }

    public Result<int, string> Ternary(bool ok) => ok ? Save() : default(Result<int, string>); // expect NOPE007
")).Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void DefaultResult_InAsyncMethodsOfEveryKind_IsReported(Flavor flavor)
        {
            var awaitable = flavor == Flavor.Plain
                ? ""
                : @"
    public async Awaitable<Result<int, string>> InAwaitable()
    {
        await WorkAwaitable();
        return default(Result<int, string>); // expect NOPE007
    }
";
            AnalyzerCase.Of(World.With(@"
    public async Task<Result<int, string>> InTask()
    {
        await WorkTask();
        return default(Result<int, string>); // expect NOPE007
    }

    public async UniTask<Result<int, string>> InUniTask()
    {
        await WorkUniTask();
        return new Result<int, string>(); // expect NOPE007
    }

    public async ValueTask<Result<int, string>> InValueTask()
    {
        await WorkValueTask();
        return default(Result<int, string>); // expect NOPE007
    }
" + awaitable)).Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void DefaultResult_TheDefaultLiteralAndOtherTypes_AreNotReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.With(@"
    public Result<int, string> Literal() => default;

    public void Declared(bool ok)
    {
        Result<int, string> result = default;
        if (ok) result = Save();
        Use(result);
    }

    public void Optional(Result<int, string> result = default) { }

    public Result<int, string>? Nullable() => default(Result<int, string>?);

    public Result<int, string>? NullableNew() => new Result<int, string>?();

    public Maybe<int> NoValue() => default(Maybe<int>);

    public Maybe<int> NoValueNew() => new Maybe<int>();

    public Unit Nothing() => default(Unit);

    public Result<int, string> Made() => Result<int, string>.Failure(""missing"");

    public Result<int, string> Converted() => ""missing"";

    public Result<int, string> unassigned;
")).Built(flavor).Verify();
        }

        /// <summary>
        /// Test classes are not analyzed (TestCode), their helpers included. Code that only sees NUnit is analyzed: in
        /// Unity every assembly does (com.unity.ext.nunit is auto-referenced).
        /// </summary>
        [Test]
        public void DefaultResult_InTestCode_IsNotReported()
        {
            AnalyzerCase.Of(World.With(@"
    public Result<int, string> Expression() => default(Result<int, string>); // expect NOPE007
") + @"
public class Levels : Game
{
    [NUnit.Framework.Test]
    public void Combines() => Use(default(Result<int, string>));

    private Result<int, string> Created() => new Result<int, string>();
}
").Referencing(References.All.Add(References.NUnit)).Verify();
        }

        /// <summary>An attribute counts by its namespace and name (TestCode): one that only looks like NUnit's does not make a test class.</summary>
        [TestCase("namespace NUnit.Frameworks { public sealed class TestAttribute : System.Attribute { } }", "NUnit.Frameworks.Test")]
        [TestCase("namespace NUnit { public class Framework { public sealed class TestAttribute : System.Attribute { } } }", "NUnit.Framework.Test")]
        [TestCase("namespace NUnit.Framework { public sealed class FactAttribute : System.Attribute { } }", "NUnit.Framework.Fact")]
        public void DefaultResult_AnAttributeThatOnlyLooksLikeATest_IsNotTestCode(string declaration, string attribute)
        {
            AnalyzerCase.Of(World.With("") + @"
public class Levels : Game
{
    [" + attribute + @"]
    public void Combines() => Use(default(Result<int, string>)); // expect NOPE007
}
" + declaration + "\n").Verify();
        }

        [Test]
        public void DefaultResult_Message_SaysWhatTheErrorIs()
        {
            var findings = Check.Members(@"
    public Result<int, string> Reference() => default(Result<int, string>); // expect NOPE007

    public Result<int, int> Value() => new Result<int, int>(); // expect NOPE007

    public Result<int, int?> NullableValue() => default(Result<int, int?>); // expect NOPE007

    public Result<int, Exception> Generic() => new(); // expect NOPE007

    public Result<int, E> Open<E>() => default(Result<int, E>); // expect NOPE007
").Findings;

            const string Advice = " Create the Result with Success or Failure.";
            CollectionAssert.AreEqual(
                new[]
                {
                    "'default(Result<int, string>)' is a failure whose error is null: no code chose this outcome, and code that reads Error gets null." + Advice,
                    "'new Result<int, int>()' is a failure whose error is default(int): no code chose this outcome, and code that reads Error gets default(int)." + Advice,
                    "'default(Result<int, int?>)' is a failure whose error is null: no code chose this outcome, and code that reads Error gets null." + Advice,
                    "'new()' is a failure whose error is null: no code chose this outcome, and code that reads Error gets null." + Advice,
                    "'default(Result<int, E>)' is a failure whose error is default(E): no code chose this outcome, and code that reads Error gets default(E)." + Advice,
                },
                findings.Select(finding => finding.Message).ToList());
            CollectionAssert.AreEqual(
                new[] { "default(Result<int, string>)", "new Result<int, int>()", "default(Result<int, int?>)", "new()", "default(Result<int, E>)" },
                findings.Select(finding => finding.Text).ToList());
        }
    }
}
