using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq.Expressions;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Combine
{
    /// <summary>
    /// Result.Combine and Result.CombineValues over an IReadOnlyList&lt;Result&lt;T, E&gt;&gt; (#103;
    /// docs/testing/behavior-contract.md, sections 5 and 10): the same results as the params overloads, an
    /// ArgumentNullException for a null list, and an array that keeps binding to the params overloads.
    /// </summary>
    public sealed class CombineListTests
    {
        private static Result<T, string> Ok<T>(T value) => Result<T, string>.Success(value);

        private static Result<T, string> Fail<T>(string error) => Result<T, string>.Failure(error);

        private static Result<Unit, string> OkUnit() => Result<Unit, string>.Success(Unit.Value);

        private static Result<Unit, string> FailUnit(string error) => Result<Unit, string>.Failure(error);

        [Test]
        public void Combine_List_AllSucceed_FirstFailureWins_EmptyIsSuccess()
        {
            Expect.Equal(Result.Combine(new List<Result<Unit, string>> { OkUnit(), OkUnit() }), OkUnit());
            Expect.Equal(Result.Combine(new List<Result<Unit, string>> { OkUnit(), FailUnit("e2"), FailUnit("e3") }), FailUnit("e2"));
            Expect.Equal(Result.Combine(new List<Result<Unit, string>> { FailUnit("e1"), OkUnit() }), FailUnit("e1"));
            Expect.Equal(Result.Combine(new List<Result<Unit, string>>()), OkUnit());
            Expect.Equal(Result.Combine(new List<Result<Unit, string>> { default }), FailUnit(null), "default is a failure");
        }

        [Test]
        public void Combine_List_TakesResultsOfAnyValueType()
        {
            Expect.Equal(Result.Combine(new List<Result<int, string>> { Ok(1), Ok(2) }), OkUnit());
            Expect.Equal(Result.Combine(new List<Result<int, string>> { Ok(1), Fail<int>("e2") }), FailUnit("e2"));
            Expect.Equal(Result.Combine(new[] { Ok("a"), Fail<string>("e2") }), FailUnit("e2"), "an array of Result<string, E> has no params overload");
        }

        [Test]
        public void CombineValues_List_ValuesInOrder_FirstFailureWins()
        {
            var values = Result.CombineValues(new List<Result<int, string>> { Ok(1), Ok(2), Ok(3) });
            Assert.That(values.IsSuccess, Is.True);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, values.Value);

            var failed = Result.CombineValues(new List<Result<int, string>> { Ok(1), Fail<int>("e2"), Fail<int>("e3") });
            Assert.That(failed.IsSuccess, Is.False);
            Assert.That(failed.Error, Is.EqualTo("e2"), "first failure wins");
            Assert.That(Result.CombineValues(new List<Result<int, string>> { Fail<int>("e1"), Ok(2) }).Error, Is.EqualTo("e1"));

            var a = new object();
            var references = Result.CombineValues(new List<Result<object, string>> { Ok(a), Ok<object>(null), Ok(a) });
            Assert.That(references.Value, Has.Length.EqualTo(3));
            Assert.That(references.Value[0], Is.SameAs(a));
            Assert.That(references.Value[1], Is.Null);
            Assert.That(references.Value[2], Is.SameAs(a));
        }

        [Test]
        public void CombineValues_List_Empty_GivesArrayEmpty_AndEachCallANewArray()
        {
            Assert.That(Result.CombineValues(new List<Result<int, string>>()).Value, Is.SameAs(Array.Empty<int>()));

            var list = new List<Result<int, string>> { Ok(1) };
            var first = Result.CombineValues(list).Value;
            var second = Result.CombineValues(list).Value;
            Assert.That(second, Is.Not.SameAs(first));
        }

        [Test]
        public void CombineAndCombineValues_AnyReadOnlyList_GiveWhatTheArrayGives()
        {
            var arrays = new[]
            {
                new[] { Ok(1), Ok(2) },
                new[] { Ok(1), Fail<int>("e2"), Fail<int>("e3") },
                new Result<int, string>[0],
            };
            foreach (var array in arrays)
            {
                IReadOnlyList<Result<int, string>> readOnly = new ReadOnlyCollection<Result<int, string>>(array);
                var fromArray = Result.CombineValues(array);
                var fromList = Result.CombineValues(readOnly);
                Assert.That(fromList.IsSuccess, Is.EqualTo(fromArray.IsSuccess));
                if (fromArray.IsSuccess) CollectionAssert.AreEqual(fromArray.Value, fromList.Value);
                else Assert.That(fromList.Error, Is.EqualTo(fromArray.Error));

                Expect.Equal(Result.Combine(readOnly), fromArray.Map(_ => Unit.Value));
            }
        }

        [Test]
        public void CombineAndCombineValues_NullList_ThrowArgumentNullException()
        {
            List<Result<Unit, string>> nullUnits = null;
            var error = Assert.Throws<ArgumentNullException>(() => Result.Combine(nullUnits));
            Assert.That(error.ParamName, Is.EqualTo("results"));

            IReadOnlyList<Result<int, string>> nullValues = null;
            var valuesError = Assert.Throws<ArgumentNullException>(() => Result.CombineValues(nullValues));
            Assert.That(valuesError.ParamName, Is.EqualTo("results"));
        }

        [Test]
        public void CombineAndCombineValues_AnArray_KeepsTheParamsOverload_Issue103()
        {
            // An array converts to IReadOnlyList, but the array parameter is the better target. A null array still
            // throws NullReferenceException, as the params overloads did before #103; a null list throws
            // ArgumentNullException (above).
            Result<Unit, string>[] nullUnits = null;
            Assert.Throws<NullReferenceException>(() => Result.Combine(nullUnits));
            Result<int, string>[] nullValues = null;
            Assert.Throws<NullReferenceException>(() => Result.CombineValues(nullValues));

            var units = new[] { OkUnit(), OkUnit() };
            var values = new[] { Ok(1), Ok(2) };
            AssertBinds(() => Result.Combine(units), typeof(Result<Unit, string>[]));
            AssertBinds(() => Result.Combine(new[] { OkUnit() }), typeof(Result<Unit, string>[]));
            AssertBinds(() => Result.Combine(OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit()), typeof(Result<Unit, string>[]));
            AssertBinds(() => Result.Combine(new List<Result<Unit, string>>(units)), typeof(IReadOnlyList<Result<Unit, string>>));
            AssertBinds(() => Result.Combine(new List<Result<int, string>>(values)), typeof(IReadOnlyList<Result<int, string>>));
            AssertBinds(() => Result.CombineValues(values), typeof(Result<int, string>[]));
            AssertBinds(() => Result.CombineValues(Ok(1), Ok(2), Ok(3), Ok(4), Ok(5), Ok(6)), typeof(Result<int, string>[]));
            AssertBinds(() => Result.CombineValues(new List<Result<int, string>>(values)), typeof(IReadOnlyList<Result<int, string>>));
        }

        private static void AssertBinds<TResult>(Expression<Func<TResult>> call, Type parameterType)
        {
            // An expression tree is never compiled here, so this also runs under IL2CPP.
            var parameters = ((MethodCallExpression)call.Body).Method.GetParameters();
            Assert.That(parameters, Has.Length.EqualTo(1), call.ToString());
            Assert.That(parameters[0].ParameterType, Is.EqualTo(parameterType), call.ToString());
        }
    }
}
