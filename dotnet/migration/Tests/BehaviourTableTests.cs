using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CSharpFunctionalExtensions;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using Cfe = CSharpFunctionalExtensions;
using Nope = NOPE.Runtime.Core;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// One test per row of the guide's table "Behaviour differences", each running CFE and NOPE side by side. Both
    /// namespaces are imported for their extension methods; every type is named through an alias.
    /// </summary>
    [NonParallelizable] // changes the current culture
    public class BehaviourTableTests
    {
        private static readonly Func<int> Throws = () => throw new InvalidOperationException("boom");

        [Test]
        public void EveryRowNamesATestThatExists()
        {
            var rows = Guide.Rows(Guide.Chapter("Behaviour differences"));
            Assert.That(rows, Is.Not.Empty);
            var assembly = typeof(BehaviourTableTests).Assembly;
            foreach (var row in rows)
            {
                StringAssert.StartsWith("b-", row.Id);
                var names = Regex.Matches(row.Cell(3), @"`([A-Za-z]+Tests(?:\.[A-Za-z_]+)?)`").Select(m => m.Groups[1].Value).ToList();
                Assert.That(names, Is.Not.Empty, row.Id + ": the Test column names no test");
                foreach (var name in names)
                {
                    var parts = name.Split('.');
                    var type = assembly.GetType("NOPE.Migration.Tests." + parts[0]);
                    Assert.That(type, Is.Not.Null, row.Id + ": no test class " + parts[0]);
                    if (parts.Length == 1)
                    {
                        Assert.That(type.GetMethods().Any(IsTest), Is.True, row.Id + ": " + parts[0] + " has no test");
                        continue;
                    }

                    var method = type.GetMethod(parts[1]);
                    Assert.That(method != null && IsTest(method), Is.True, row.Id + ": no test " + name);
                }
            }
        }

        private static bool IsTest(MethodInfo method) =>
            method.IsDefined(typeof(TestAttribute), false) || method.IsDefined(typeof(TestCaseAttribute), false);

        [Test]
        public void Default_IsASuccessInCfe_AndAFailureInNope()
        {
            Assert.That(default(Cfe.Result<int, string>).IsSuccess, Is.True);
            Assert.That(default(Cfe.Result<int>).IsSuccess, Is.True);
            Assert.That(default(Cfe.UnitResult<string>).IsSuccess, Is.True);
            Assert.That(default(Cfe.Result).IsSuccess, Is.True);
            Assert.That(default(Cfe.Result<int, string>).Value, Is.EqualTo(0));

            var nope = default(Nope.Result.Result<int, string>);
            Assert.That(nope.IsSuccess, Is.False);
            Assert.That(nope.IsFailure, Is.True);
            Assert.That(nope.Error, Is.Null);
            Assert.That(default(Nope.Result.Result<Nope.Unit, GameErrorCode>).Error, Is.EqualTo(default(GameErrorCode)));
        }

        [TestCase(null)]
        [TestCase("")]
        public void NullOrEmptyError_ThrowsInCfe_AndIsAllowedInNope(string error)
        {
            Assert.Throws<ArgumentNullException>(() => Cfe.Result.Failure<int, string>(error));
            Assert.Throws<ArgumentNullException>(() => Cfe.Result.Failure<int>(error));
            Assert.Throws<ArgumentNullException>(() => Cfe.Result.Failure(error));
            Assert.Throws<ArgumentNullException>(() => Cfe.UnitResult.Failure(error));

            var nope = Nope.Result.Result<int, string>.Failure(error);
            Assert.That(nope.IsFailure, Is.True);
            Assert.That(nope.Error, Is.EqualTo(error));
        }

        [Test]
        public void NullErrorObject_ThrowsInCfe_AndIsAllowedInNope()
        {
            Assert.Throws<ArgumentNullException>(() => Cfe.Result.Failure<int, object>(null));
            Assert.That(Nope.Result.Result<int, object>.Failure(null).IsFailure, Is.True);
        }

        [Test]
        public void ResultOf_CatchesNothingInCfe_AndCatchesInNope()
        {
            Assert.That(Cfe.Result.Of(42).Value, Is.EqualTo(42));
            Assert.Throws<InvalidOperationException>(() => Cfe.Result.Of(Throws));

            var cfeTry = Cfe.Result.Try(Throws, e => e.Message);
            Assert.That(cfeTry.IsFailure, Is.True);
            Assert.That(cfeTry.Error, Is.EqualTo("boom"));

            var nope = Nope.Result.Result.Of(Throws, e => e.Message);
            Assert.That(nope.IsFailure, Is.True);
            Assert.That(nope.Error, Is.EqualTo("boom"));
        }

        [Test]
        public void ValueOfAFailure_ThrowsAnotherException()
        {
            var typed = Assert.Throws<ResultFailureException<string>>(() => _ = Cfe.Result.Failure<int, string>("boom").Value);
            StringAssert.Contains("boom", typed.Message);
            var text = Assert.Throws<ResultFailureException>(() => _ = Cfe.Result.Failure<int>("boom").Value);
            StringAssert.Contains("boom", text.Message);

            var nope = Assert.Throws<InvalidOperationException>(() => _ = Nope.Result.Result<int, string>.Failure("boom").Value);
            Assert.That(nope.Message, Is.EqualTo("Attempted to access Value of a failed Result."));
        }

        [Test]
        public void ErrorOfASuccess_ThrowsAnotherException()
        {
            Assert.Throws<ResultSuccessException>(() => _ = Cfe.Result.Success<int, string>(42).Error);

            var nope = Assert.Throws<InvalidOperationException>(() => _ = Nope.Result.Result<int, string>.Success(42).Error);
            Assert.That(nope.Message, Is.EqualTo("Attempted to access Error of a successful Result."));
        }

        [Test]
        public void CombineOfTwoFailures_JoinsInCfe_AndKeepsTheFirstInNope()
        {
            Assert.That(Cfe.Result.Configuration.ErrorMessagesSeparator, Is.EqualTo(", "));
            Assert.That(Cfe.Result.Combine(Cfe.Result.Failure("a"), Cfe.Result.Failure("b")).Error, Is.EqualTo("a, b"));
            var list = new[] { Cfe.Result.Failure<int>("a"), Cfe.Result.Failure<int>("b") };
            Assert.That(list.Combine().Error, Is.EqualTo("a, b"));
            Assert.That(list.Combine().ToString(), Is.EqualTo("Failure(a, b)"));

            var values = Nope.Result.Result.CombineValues(
                Nope.Result.Result<int, string>.Failure("a"), Nope.Result.Result<int, string>.Failure("b"));
            Assert.That(values.Error, Is.EqualTo("a"));
            Assert.That(values.ToString(), Is.EqualTo("Failure(a)"));
            var units = Nope.Result.Result.Combine(
                Nope.Result.Result<Nope.Unit, string>.Failure("a"), Nope.Result.Result<Nope.Unit, string>.Failure("b"));
            Assert.That(units.Error, Is.EqualTo("a"));
        }

        [Test]
        public void ToString_OfAValueAndOfAnError_IsTheSame()
        {
            Assert.That(Cfe.Result.Success<int, string>(42).ToString(), Is.EqualTo("Success(42)"));
            Assert.That(Cfe.Result.Failure<int, string>("boom").ToString(), Is.EqualTo("Failure(boom)"));
            Assert.That(Cfe.Result.Success(42).ToString(), Is.EqualTo("Success(42)"));

            Assert.That(Nope.Result.Result<int, string>.Success(42).ToString(), Is.EqualTo("Success(42)"));
            Assert.That(Nope.Result.Result<int, string>.Failure("boom").ToString(), Is.EqualTo("Failure(boom)"));
        }

        [Test]
        public void ToString_OfAFormattablePayload_UsesTheCurrentCultureInCfe_AndTheInvariantCultureInNope()
        {
            // A culture with a decimal comma, built here so that the test does not depend on the culture data of the
            // machine (invariant globalisation mode has no de-DE).
            var comma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            comma.NumberFormat.NumberDecimalSeparator = ",";
            var previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = comma;
            try
            {
                Assert.That(Cfe.Result.Success<double, string>(1.5).ToString(), Is.EqualTo("Success(1,5)"));
                Assert.That(Nope.Result.Result<double, string>.Success(1.5).ToString(), Is.EqualTo("Success(1.5)"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Test]
        public void ToString_OfANullPayload_AndOfDefault()
        {
            Assert.That(Cfe.Result.Success<string, string>(null).ToString(), Is.EqualTo("Success()"));
            Assert.That(default(Cfe.Result<int, string>).ToString(), Is.EqualTo("Success(0)"));

            Assert.That(Nope.Result.Result<string, string>.Success(null).ToString(), Is.EqualTo("Success(null)"));
            Assert.That(default(Nope.Result.Result<int, string>).ToString(), Is.EqualTo("Failure(null)"));
        }

        [Test]
        public void ToString_OfASuccessWithoutAValue()
        {
            Assert.That(Cfe.Result.Success().ToString(), Is.EqualTo("Success"));
            Assert.That(Cfe.UnitResult.Success<string>().ToString(), Is.EqualTo("Success"));

            Assert.That(Nope.Result.Result<Nope.Unit, string>.Success(Nope.Unit.Value).ToString(), Is.EqualTo("Success(())"));
        }

        [Test]
        public void MaybeToString_IsTheBareValueInCfe_AndSomeOrNoneInNope()
        {
            Assert.That(Cfe.Maybe<int>.From(42).ToString(), Is.EqualTo("42"));
            Assert.That(Cfe.Maybe<int>.None.ToString(), Is.EqualTo("No value"));

            Assert.That(Nope.Maybe.Maybe<int>.From(42).ToString(), Is.EqualTo("Some(42)"));
            Assert.That(Nope.Maybe.Maybe<int>.None.ToString(), Is.EqualTo("None"));
        }

        [Test]
        public void Deconstruct_WithThreeNames_BindsOtherPositions()
        {
            // The same line, written for CFE, compiles against NOPE with other meanings.
            var (cfeSuccess, cfeFailure, cfeValue) = Cfe.Result.Failure<bool, string>("boom");
            Assert.That(cfeSuccess, Is.False);
            Assert.That(cfeFailure, Is.True);
            Assert.That(cfeValue, Is.False);

            var (isSuccess, isFailure, value) = Nope.Result.Result<bool, string>.Failure("boom");
            Assert.That(isSuccess, Is.False);
            Assert.That(isFailure, Is.False, "the second name receives the value, default(bool) on a failure");
            Assert.That(value, Is.EqualTo("boom"), "the third name receives the error");

            var (_, _, text) = Nope.Result.Result<string, string>.Success("item");
            Assert.That(text, Is.Null, "on a success, the third name receives the error: null");

            var (ok, item, _) = Nope.Result.Result<string, string>.Success("item");
            Assert.That(ok, Is.True);
            Assert.That(item, Is.EqualTo("item"), "the guide's replacement: (isSuccess, value, _)");
        }

        private enum GameErrorCode
        {
            None,
            NotFound,
        }
    }
}
