using System.Linq;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE008 (#306, from the audit on #84): a Result made with a constant null as its error or its value.
    /// The rule does not depend on the build of the package, so every case runs in the four builds
    /// (<see cref="Flavors"/>).
    /// </summary>
    [TestFixture]
    public class NullArgumentTests
    {
        private static readonly Flavor[] Builds = Flavors.All;

        [TestCaseSource(nameof(Builds))]
        public void NullArgument_ConstantNullError_IsReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.With(@"
    public Result<int, string> Literal() => Result<int, string>.Failure(null); // expect NOPE008

    public Result<int, string> DefaultOfType() => Result<int, string>.Failure(default(string)); // expect NOPE008

    public Result<int, string> DefaultLiteral() => Result<int, string>.Failure(default); // expect NOPE008

    public Result<int, string> Cast() => Result<int, string>.Failure((string)null); // expect NOPE008

    public Result<int, Exception> Exception() => Result<int, Exception>.Failure(null); // expect NOPE008

    public Result<int, string> Returned() => null; // expect NOPE008

    public Result<int, string> ReturnedDefault() => default(string); // expect NOPE008

    public Result<T, E> Generic<T, E>() where E : class => Result<T, E>.Failure(null); // expect NOPE008

    public void Argument()
    {
        Use(Result<int, string>.Failure(null)); // expect NOPE008
        Use(null); // expect NOPE008
    }

    // Equals(Result<int, string>) wins over Equals(object): the null becomes a failure through the conversion from E.
    public bool Compared(Result<int, string> result) => result.Equals(null); // expect NOPE008
")).Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void NullArgument_ConstantNullValue_IsReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.With(@"
    public Result<string, int> Literal() => Result<string, int>.Success(null); // expect NOPE008

    public Result<string, int> DefaultOfType() => Result<string, int>.Success(default(string)); // expect NOPE008

    public Result<string, int> Returned() => null; // expect NOPE008

    public Result<object, int> Object() => Result<object, int>.Success(null); // expect NOPE008
")).Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void NullArgument_InAsyncMethodsAndLambdas_IsReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.With(@"
    public async Task<Result<int, string>> InTask()
    {
        await WorkTask();
        return Result<int, string>.Failure(null); // expect NOPE008
    }

    public async UniTask<Result<int, string>> InUniTask()
    {
        await WorkUniTask();
        return Result<int, string>.Failure(null); // expect NOPE008
    }

    public Result<int, string> InLambda() => Save().Bind(x => Result<int, string>.Failure(null)); // expect NOPE008

    public Result<int, string> InOrElse() => Save().OrElse(() => Result<int, string>.Failure(null)); // expect NOPE008
")).Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void NullArgument_NullThatIsMeantOrNotAConstant_IsNotReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.With(@"
    public string missing;

    public Result<int?, string> NullableValue() => Result<int?, string>.Success(null);

    public Result<int, int?> NullableError() => Result<int, int?>.Failure(null);

    public Result<int?, string> NullableConverted() => (int?)null;

    public Result<int, string> Variable() => Result<int, string>.Failure(missing);

    public Result<int, string> Call() => Result<int, string>.Failure(Describe());

    public Result<int, string> Message() => Result<int, string>.Failure(""missing"");

    public Result<int, string> SuccessValue() => Result<int, string>.Success(0);

    public Result<int, string> Guarded(bool ok) => Result.SuccessIf(ok, 1, ""failed"");

    public Maybe<string> NoValue() => Maybe<string>.From(null);

    public string Describe() => null;
")).Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void NullArgument_NullPassedToAnotherMethodOrOperator_IsNotReported(Flavor flavor)
        {
            // Only Success and Failure of Result<T, E> and its conversion operators: not another member of
            // Result, nor a method of the same name or a conversion of another type.
            AnalyzerCase.Of(World.With(@"
    public static class Outcome
    {
        public static int Success(string value) => 0;

        public static int Failure(string error) => 0;
    }

    public struct Money
    {
        public static implicit operator Money(string amount) => throw null;
    }

    public bool Same(Result<int, string> result) => result.Equals((object)null);

    public int Kept() => Outcome.Success(null);

    public int Lost() => Outcome.Failure(null);

    public Money Cash() => (string)null;
")).Built(flavor).Verify();
        }

        [TestCaseSource(nameof(Builds))]
        public void NullArgument_AnnotatedNullable_IsNotReported(Flavor flavor)
        {
            AnalyzerCase.Of(World.With(@"
#nullable enable
    public Result<int, string?> AnnotatedError() => Result<int, string?>.Failure(null);

    public Result<string?, int> AnnotatedValue() => Result<string?, int>.Success(null);

    public Result<int, string?> AnnotatedConverted() => (string?)null;

    public Result<int, string> NotAnnotated() => Result<int, string>.Failure(null!); // expect NOPE008
#nullable restore
")).Built(flavor).Verify();
        }

        /// <summary>
        /// Test classes are not analyzed (TestCode), their helpers included. Code that only sees NUnit is analyzed: in
        /// Unity every assembly does (com.unity.ext.nunit is auto-referenced).
        /// </summary>
        [Test]
        public void NullArgument_InTestCode_IsNotReported()
        {
            AnalyzerCase.Of(World.With(@"
    public Result<int, string> Outside() => Result<int, string>.Failure(null); // expect NOPE008
") + @"
public class Levels : Game
{
    [NUnit.Framework.Test]
    public void Pins() => Use(Result<int, string>.Failure(null));

    private Result<string, int> Value() => Result<string, int>.Success(null);

    private Result<int, string> Returned() => null;
}
").Referencing(References.All.Add(References.NUnit)).Verify();
        }

        [Test]
        public void NullArgument_Message_SaysWhichSideIsNull()
        {
            var findings = Check.Members(@"
    public Result<int, string> Failure() => Result<int, string>.Failure(null); // expect NOPE008

    public Result<string, int> Success() => Result<string, int>.Success(null); // expect NOPE008

    public Result<int, string> Error() => null; // expect NOPE008

    public Result<string, int> Value() => null; // expect NOPE008
").Findings;

            const string Error = "code that reads Error gets null. Pass an error that says what failed.";
            const string Value = "code that reads Value gets null. Use a Maybe for a value that can be missing, or pass a value.";
            CollectionAssert.AreEqual(
                new[]
                {
                    "The error of this Failure call is a constant null: Result does not check its arguments, so " + Error,
                    "The value of this Success call is a constant null: Result does not check its arguments, so " + Value,
                    "The error of this conversion to Result<int, string> is a constant null: Result does not check its arguments, so " + Error,
                    "The value of this conversion to Result<string, int> is a constant null: Result does not check its arguments, so " + Value,
                },
                findings.Select(finding => finding.Message).ToList());
            CollectionAssert.AreEqual(new[] { "null", "null", "null", "null" }, findings.Select(finding => finding.Text).ToList());
        }
    }
}
