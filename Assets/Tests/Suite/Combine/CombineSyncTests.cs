using System;
using System.Linq.Expressions;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Combine
{
    /// <summary>
    /// Synchronous Result.Combine and Result.CombineValues (docs/testing/behavior-contract.md, sections 5 and 10).
    /// Covers all 10 synchronous overloads: arities 2 to 5 and params, all-success, single failure at every
    /// position, multiple failures (first in argument order wins), empty/single/null/default params inputs,
    /// the 1.4.0 FirstOrDefault regression (83e8d59), and fixed-arity overload resolution.
    /// </summary>
    public sealed class CombineSyncTests
    {
        private static Result<T, string> Ok<T>(T value) => Result<T, string>.Success(value);

        private static Result<T, string> Fail<T>(string error) => Result<T, string>.Failure(error);

        private static Result<Unit, string> OkUnit() => Result<Unit, string>.Success(Unit.Value);

        private static Result<Unit, string> FailUnit(string error) => Result<Unit, string>.Failure(error);

        // ---- Combine (fixed arities 2 to 5) --------------------------------------------------------

        [Test]
        public void Combine_Arity2_AllSucceed_SingleFailureAtEachPosition_AndFirstFailureWins()
        {
            Expect.Equal(Result.Combine(Ok(11), Ok("two")), OkUnit(), "all succeed");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Ok("two")), FailUnit("e1"), "position 1 fails");
            Expect.Equal(Result.Combine(Ok(11), Fail<string>("e2")), FailUnit("e2"), "position 2 fails");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Fail<string>("e2")), FailUnit("e1"), "first failure wins");
        }

        [Test]
        public void Combine_Arity3_AllSucceed_SingleFailureAtEachPosition_AndFirstFailureWins()
        {
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Ok(true)), OkUnit(), "all succeed");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Ok("two"), Ok(true)), FailUnit("e1"), "position 1 fails");
            Expect.Equal(Result.Combine(Ok(11), Fail<string>("e2"), Ok(true)), FailUnit("e2"), "position 2 fails");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Fail<bool>("e3")), FailUnit("e3"), "position 3 fails");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3")), FailUnit("e1"), "all fail: pos 1 wins");
            Expect.Equal(Result.Combine(Ok(11), Fail<string>("e2"), Fail<bool>("e3")), FailUnit("e2"), "pos 2 & 3 fail: pos 2 wins");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Ok("two"), Fail<bool>("e3")), FailUnit("e1"), "pos 1 & 3 fail: pos 1 wins");
        }

        [Test]
        public void Combine_Arity4_AllSucceed_SingleFailureAtEachPosition_AndFirstFailureWins()
        {
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Ok(true), Ok(4.5)), OkUnit(), "all succeed");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Ok("two"), Ok(true), Ok(4.5)), FailUnit("e1"), "position 1 fails");
            Expect.Equal(Result.Combine(Ok(11), Fail<string>("e2"), Ok(true), Ok(4.5)), FailUnit("e2"), "position 2 fails");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Fail<bool>("e3"), Ok(4.5)), FailUnit("e3"), "position 3 fails");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Ok(true), Fail<double>("e4")), FailUnit("e4"), "position 4 fails");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4")), FailUnit("e1"), "all fail");
            Expect.Equal(Result.Combine(Ok(11), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4")), FailUnit("e2"), "pos 2..4 fail");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Fail<bool>("e3"), Fail<double>("e4")), FailUnit("e3"), "pos 3..4 fail");
        }

        [Test]
        public void Combine_Arity5_AllSucceed_SingleFailureAtEachPosition_AndFirstFailureWins()
        {
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Ok(true), Ok(4.5), Ok('Z')), OkUnit(), "all succeed");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Ok("two"), Ok(true), Ok(4.5), Ok('Z')), FailUnit("e1"), "position 1 fails");
            Expect.Equal(Result.Combine(Ok(11), Fail<string>("e2"), Ok(true), Ok(4.5), Ok('Z')), FailUnit("e2"), "position 2 fails");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Fail<bool>("e3"), Ok(4.5), Ok('Z')), FailUnit("e3"), "position 3 fails");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Ok(true), Fail<double>("e4"), Ok('Z')), FailUnit("e4"), "position 4 fails");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Ok(true), Ok(4.5), Fail<char>("e5")), FailUnit("e5"), "position 5 fails");
            Expect.Equal(Result.Combine(Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")), FailUnit("e1"), "all fail");
            Expect.Equal(Result.Combine(Ok(11), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")), FailUnit("e2"), "pos 2..5 fail");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")), FailUnit("e3"), "pos 3..5 fail");
            Expect.Equal(Result.Combine(Ok(11), Ok("two"), Ok(true), Fail<double>("e4"), Fail<char>("e5")), FailUnit("e4"), "pos 4..5 fail");
        }

        // ---- Combine (params) ----------------------------------------------------------------------

        [Test]
        public void Combine_Params_EmptySingleAllSuccessesAndFirstFailureWins()
        {
            Expect.Equal(Result.Combine(Array.Empty<Result<Unit, string>>()), OkUnit(), "empty array is success");
            Expect.Equal(Result.Combine(OkUnit()), OkUnit(), "single success");
            Expect.Equal(Result.Combine(FailUnit("only")), FailUnit("only"), "single failure");

            // Single failure at each index (4-element array)
            Expect.Equal(Result.Combine(new[] { FailUnit("e1"), OkUnit(), OkUnit(), OkUnit() }), FailUnit("e1"), "index 0 fails");
            Expect.Equal(Result.Combine(new[] { OkUnit(), FailUnit("e2"), OkUnit(), OkUnit() }), FailUnit("e2"), "index 1 fails");
            Expect.Equal(Result.Combine(new[] { OkUnit(), OkUnit(), FailUnit("e3"), OkUnit() }), FailUnit("e3"), "index 2 fails");
            Expect.Equal(Result.Combine(new[] { OkUnit(), OkUnit(), OkUnit(), FailUnit("e4") }), FailUnit("e4"), "index 3 fails");

            // Multiple failures: first in argument order wins
            Expect.Equal(Result.Combine(new[] { FailUnit("e1"), FailUnit("e2"), FailUnit("e3") }), FailUnit("e1"), "all fail");
            Expect.Equal(Result.Combine(new[] { OkUnit(), FailUnit("e2"), OkUnit(), FailUnit("e4") }), FailUnit("e2"), "indices 1 & 3 fail");
            Expect.Equal(Result.Combine(OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit(), FailUnit("e6")), FailUnit("e6"), "6 params arguments, last fails");
        }

        [Test]
        public void Combine_Params_AllSuccesses_Regression140_FirstOrDefaultBug()
        {
            // Commit 83e8d59 (v1.4.1): FirstOrDefault(r => r.IsFailure) on a struct whose default is a failure
            // reported an all-success params array as a failure.
            var combined = Result.Combine(new[] { OkUnit(), OkUnit(), OkUnit() });
            Assert.That(combined.IsSuccess, Is.True);
            Expect.Equal(combined, OkUnit());
        }

        [Test]
        public void Combine_Params_NullArray_ThrowsNullReferenceException()
        {
            Result<Unit, string>[] nullArray = null;
            Assert.Throws<NullReferenceException>(() => Result.Combine(nullArray));
        }

        [Test]
        public void Combine_Params_DefaultElement_IsFailureWithDefaultError()
        {
            var withNullError = Result.Combine(new[] { OkUnit(), default(Result<Unit, string>), OkUnit() });
            Assert.That(withNullError.IsFailure, Is.True);
            Expect.Equal(withNullError, Result<Unit, string>.Failure(null));

            var withValueTypeError = Result.Combine(new[]
            {
                Result<Unit, int>.Success(Unit.Value),
                default(Result<Unit, int>),
                Result<Unit, int>.Failure(99),
            });
            Expect.Equal(withValueTypeError, Result<Unit, int>.Failure(0), "default element fails before later error");
        }

        // ---- CombineValues (fixed arities 2 to 5) --------------------------------------------------

        [Test]
        public void CombineValues_Arity2_AllSucceedInOrder_SingleFailureAtEachPosition_AndFirstFailureWins()
        {
            // Distinct types and distinct values
            Expect.Equal(
                Result.CombineValues(Ok(11), Ok("two")),
                Result<(int, string), string>.Success((11, "two")),
                "distinct types succeed in order");

            // Same type and distinct values (pins tuple item order against same-type swaps)
            Expect.Equal(
                Result.CombineValues(Ok(10), Ok(20)),
                Result<(int, int), string>.Success((10, 20)),
                "same type succeeds in argument order");

            Expect.Equal(Result.CombineValues(Fail<int>("e1"), Ok("two")), Result<(int, string), string>.Failure("e1"), "position 1 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Fail<string>("e2")), Result<(int, string), string>.Failure("e2"), "position 2 fails");
            Expect.Equal(Result.CombineValues(Fail<int>("e1"), Fail<string>("e2")), Result<(int, string), string>.Failure("e1"), "first failure wins");
        }

        [Test]
        public void CombineValues_Arity3_AllSucceedInOrder_SingleFailureAtEachPosition_AndFirstFailureWins()
        {
            Expect.Equal(
                Result.CombineValues(Ok(11), Ok("two"), Ok(true)),
                Result<(int, string, bool), string>.Success((11, "two", true)),
                "distinct types succeed in order");
            Expect.Equal(
                Result.CombineValues(Ok(10), Ok(20), Ok(30)),
                Result<(int, int, int), string>.Success((10, 20, 30)),
                "same type succeeds in argument order");

            Expect.Equal(Result.CombineValues(Fail<int>("e1"), Ok("two"), Ok(true)), Result<(int, string, bool), string>.Failure("e1"), "position 1 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Fail<string>("e2"), Ok(true)), Result<(int, string, bool), string>.Failure("e2"), "position 2 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Fail<bool>("e3")), Result<(int, string, bool), string>.Failure("e3"), "position 3 fails");
            Expect.Equal(Result.CombineValues(Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3")), Result<(int, string, bool), string>.Failure("e1"), "all fail");
            Expect.Equal(Result.CombineValues(Ok(11), Fail<string>("e2"), Fail<bool>("e3")), Result<(int, string, bool), string>.Failure("e2"), "pos 2 & 3 fail");
        }

        [Test]
        public void CombineValues_Arity4_AllSucceedInOrder_SingleFailureAtEachPosition_AndFirstFailureWins()
        {
            Expect.Equal(
                Result.CombineValues(Ok(11), Ok("two"), Ok(true), Ok(4.5)),
                Result<(int, string, bool, double), string>.Success((11, "two", true, 4.5)),
                "distinct types succeed in order");
            Expect.Equal(
                Result.CombineValues(Ok(10), Ok(20), Ok(30), Ok(40)),
                Result<(int, int, int, int), string>.Success((10, 20, 30, 40)),
                "same type succeeds in argument order");

            Expect.Equal(Result.CombineValues(Fail<int>("e1"), Ok("two"), Ok(true), Ok(4.5)), Result<(int, string, bool, double), string>.Failure("e1"), "position 1 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Fail<string>("e2"), Ok(true), Ok(4.5)), Result<(int, string, bool, double), string>.Failure("e2"), "position 2 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Fail<bool>("e3"), Ok(4.5)), Result<(int, string, bool, double), string>.Failure("e3"), "position 3 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Ok(true), Fail<double>("e4")), Result<(int, string, bool, double), string>.Failure("e4"), "position 4 fails");
            Expect.Equal(Result.CombineValues(Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4")), Result<(int, string, bool, double), string>.Failure("e1"), "all fail");
            Expect.Equal(Result.CombineValues(Ok(11), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4")), Result<(int, string, bool, double), string>.Failure("e2"), "pos 2..4 fail");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Fail<bool>("e3"), Fail<double>("e4")), Result<(int, string, bool, double), string>.Failure("e3"), "pos 3..4 fail");
        }

        [Test]
        public void CombineValues_Arity5_AllSucceedInOrder_SingleFailureAtEachPosition_AndFirstFailureWins()
        {
            Expect.Equal(
                Result.CombineValues(Ok(11), Ok("two"), Ok(true), Ok(4.5), Ok('Z')),
                Result<(int, string, bool, double, char), string>.Success((11, "two", true, 4.5, 'Z')),
                "distinct types succeed in order");
            Expect.Equal(
                Result.CombineValues(Ok(10), Ok(20), Ok(30), Ok(40), Ok(50)),
                Result<(int, int, int, int, int), string>.Success((10, 20, 30, 40, 50)),
                "same type succeeds in argument order");

            Expect.Equal(Result.CombineValues(Fail<int>("e1"), Ok("two"), Ok(true), Ok(4.5), Ok('Z')), Result<(int, string, bool, double, char), string>.Failure("e1"), "position 1 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Fail<string>("e2"), Ok(true), Ok(4.5), Ok('Z')), Result<(int, string, bool, double, char), string>.Failure("e2"), "position 2 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Fail<bool>("e3"), Ok(4.5), Ok('Z')), Result<(int, string, bool, double, char), string>.Failure("e3"), "position 3 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Ok(true), Fail<double>("e4"), Ok('Z')), Result<(int, string, bool, double, char), string>.Failure("e4"), "position 4 fails");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Ok(true), Ok(4.5), Fail<char>("e5")), Result<(int, string, bool, double, char), string>.Failure("e5"), "position 5 fails");
            Expect.Equal(Result.CombineValues(Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")), Result<(int, string, bool, double, char), string>.Failure("e1"), "all fail");
            Expect.Equal(Result.CombineValues(Ok(11), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")), Result<(int, string, bool, double, char), string>.Failure("e2"), "pos 2..5 fail");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")), Result<(int, string, bool, double, char), string>.Failure("e3"), "pos 3..5 fail");
            Expect.Equal(Result.CombineValues(Ok(11), Ok("two"), Ok(true), Fail<double>("e4"), Fail<char>("e5")), Result<(int, string, bool, double, char), string>.Failure("e4"), "pos 4..5 fail");
        }

        // ---- CombineValues (params) ----------------------------------------------------------------

        [Test]
        public void CombineValues_Params_EmptySingleAllSuccessesInOrderAndFirstFailureWins()
        {
            var empty = Result.CombineValues(Array.Empty<Result<int, string>>());
            Assert.That(empty.IsSuccess, Is.True, "empty array is success");
            Assert.That(empty.Value, Is.Empty);

            var singleOk = Result.CombineValues(Ok(42));
            Assert.That(singleOk.IsSuccess, Is.True);
            CollectionAssert.AreEqual(new[] { 42 }, singleOk.Value);

            var singleFail = Result.CombineValues(Fail<int>("only"));
            Assert.That(singleFail.IsFailure, Is.True);
            Expect.Equal(singleFail.Error, "only");

            // All succeed: preserves exact argument order
            var ordered = Result.CombineValues(new[] { Ok(10), Ok(20), Ok(30), Ok(40) });
            Assert.That(ordered.IsSuccess, Is.True);
            CollectionAssert.AreEqual(new[] { 10, 20, 30, 40 }, ordered.Value);

            // Single failure at each index
            Expect.Equal(Result.CombineValues(new[] { Fail<int>("e1"), Ok(20), Ok(30), Ok(40) }).Error, "e1", "index 0 fails");
            Expect.Equal(Result.CombineValues(new[] { Ok(10), Fail<int>("e2"), Ok(30), Ok(40) }).Error, "e2", "index 1 fails");
            Expect.Equal(Result.CombineValues(new[] { Ok(10), Ok(20), Fail<int>("e3"), Ok(40) }).Error, "e3", "index 2 fails");
            Expect.Equal(Result.CombineValues(new[] { Ok(10), Ok(20), Ok(30), Fail<int>("e4") }).Error, "e4", "index 3 fails");

            // Multiple failures: first in argument order wins
            Expect.Equal(Result.CombineValues(new[] { Fail<int>("e1"), Fail<int>("e2"), Fail<int>("e3") }).Error, "e1", "all fail");
            Expect.Equal(Result.CombineValues(new[] { Ok(10), Fail<int>("e2"), Ok(30), Fail<int>("e4") }).Error, "e2", "indices 1 & 3 fail");
            Expect.Equal(Result.CombineValues(Ok(1), Ok(2), Ok(3), Ok(4), Ok(5), Fail<int>("e6")).Error, "e6", "6 params arguments, last fails");
        }

        [Test]
        public void CombineValues_Params_AllSuccesses_Regression140_FirstOrDefaultBug()
        {
            // Commit 83e8d59 (v1.4.1): FirstOrDefault(r => r.IsFailure) on a struct whose default is a failure
            // reported an all-success params array as a failure.
            var combined = Result.CombineValues(new[] { Ok("a"), Ok("b"), Ok("c") });
            Assert.That(combined.IsSuccess, Is.True);
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, combined.Value);
        }

        [Test]
        public void CombineValues_Params_NullArray_ThrowsNullReferenceException()
        {
            Result<int, string>[] nullArray = null;
            Assert.Throws<NullReferenceException>(() => Result.CombineValues(nullArray));
        }

        [Test]
        public void CombineValues_Params_DefaultElement_IsFailureWithDefaultError()
        {
            var withNullError = Result.CombineValues(new[] { Ok(10), default(Result<int, string>), Ok(30) });
            Assert.That(withNullError.IsFailure, Is.True);
            Assert.That(withNullError.Error, Is.Null);

            var withValueTypeError = Result.CombineValues(new[]
            {
                Result<int, int>.Success(10),
                default(Result<int, int>),
                Result<int, int>.Failure(99),
            });
            Assert.That(withValueTypeError.IsFailure, Is.True);
            Assert.That(withValueTypeError.Error, Is.EqualTo(0));
        }

        // What CombineValues (params) did when it built its array with LINQ, pinned before #100 replaced it.

        [Test]
        public void CombineValues_Params_Empty_ReturnsTheSharedEmptyArray()
        {
            // Select(...).ToArray() returns Array.Empty<T>() for an empty source, on CoreCLR and on Mono: every empty
            // call returns the same instance and allocates nothing.
            // On IL2CPP, the old LINQ (Unity's unityaot System.Core) returned a new T[0] on every call instead.
            var ints = Result.CombineValues(Array.Empty<Result<int, string>>());
            Assert.That(ints.IsSuccess, Is.True);
            Assert.That(ints.Value, Is.SameAs(Array.Empty<int>()), "Result<int, string>");

            var strings = Result.CombineValues(new Result<string, string>[0]);
            Assert.That(strings.IsSuccess, Is.True);
            Assert.That(strings.Value, Is.SameAs(Array.Empty<string>()), "Result<string, string>");
        }

        [Test]
        public void CombineValues_Params_Success_ReturnsANewArrayPerCall_AndLeavesTheInputAlone()
        {
            var input = new[] { Ok(1), Ok(2), Ok(3) };
            var before = (Result<int, string>[])input.Clone();

            var first = Result.CombineValues(input).Value;
            var second = Result.CombineValues(input).Value;
            Assert.That(second, Is.Not.SameAs(first), "each call returns an array of its own");

            first[0] = 99;
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, second, "writing into one call's array changes no other call's");
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, Result.CombineValues(input).Value, "nor a later call's");
            CollectionAssert.AreEqual(before, input, "the input array is not changed");
        }

        [Test]
        public void CombineValues_Params_ReferenceAndStructValues_AreCopiedExactly()
        {
            var a = new object();
            var b = new object();
            var references = Result.CombineValues(new[] { Ok(a), Ok<object>(null), Ok(b), Ok(a) });
            Assert.That(references.IsSuccess, Is.True, "a success with a null value is a success");
            Assert.That(references.Value.Length, Is.EqualTo(4));
            Assert.That(references.Value[0], Is.SameAs(a));
            Assert.That(references.Value[1], Is.Null);
            Assert.That(references.Value[2], Is.SameAs(b));
            Assert.That(references.Value[3], Is.SameAs(a));

            // A value larger than a machine word, with a reference inside it.
            var structs = Result.CombineValues(new[] { Ok((long.MinValue, "x", 1L)), Ok((2L, (string)null, long.MaxValue)) });
            Assert.That(structs.IsSuccess, Is.True);
            CollectionAssert.AreEqual(new[] { (long.MinValue, "x", 1L), (2L, (string)null, long.MaxValue) }, structs.Value);
        }

        [Test]
        public void CombineValues_Params_LongArray_ValuesInOrder_AndFirstFailureWinsAtEveryPosition()
        {
            // The laws (Laws/CombineLawTests.cs) draw up to 8 results; this goes past them.
            const int length = 40;
            var values = new int[length];
            var results = new Result<int, string>[length];
            for (var i = 0; i < length; i++)
            {
                values[i] = (i * 37) - 500;
                results[i] = Ok(values[i]);
            }

            var all = Result.CombineValues(results);
            Assert.That(all.IsSuccess, Is.True);
            CollectionAssert.AreEqual(values, all.Value, "every value, in argument order");

            for (var first = 0; first < length; first++)
            {
                var failing = (Result<int, string>[])results.Clone();
                failing[first] = Fail<int>("first at " + first);
                for (var later = first + 1; later < length; later += 7)
                {
                    failing[later] = Fail<int>("later at " + later);
                }

                Expect.Equal(Result.CombineValues(failing), Result<int[], string>.Failure("first at " + first), "first failure at " + first);
            }
        }

        [Test]
        public void CombineValues_FixedArity_DefaultElement_IsFailureWithDefaultError()
        {
            Expect.Equal(
                Result.CombineValues(Ok(10), default(Result<string, string>)),
                Result<(int, string), string>.Failure(null));
            Expect.Equal(
                Result.Combine(Ok(10), default(Result<string, string>)),
                Result<Unit, string>.Failure(null));
        }

        // ---- Overload resolution (contract section 10) ---------------------------------------------

        [Test]
        public void CombineValues_OverloadResolution_TwoToFiveSameTypeBindToFixedArityTuple()
        {
            // Compile-time fact pinned by the static type of each result: two to five arguments of one type
            // bind to the fixed-arity tuple overloads, while 0, 1 and 6+ arguments bind to params (T[]).
            Result<(int, int), string> arity2 = Result.CombineValues(Ok(1), Ok(2));
            Result<(int, int, int), string> arity3 = Result.CombineValues(Ok(1), Ok(2), Ok(3));
            Result<(int, int, int, int), string> arity4 = Result.CombineValues(Ok(1), Ok(2), Ok(3), Ok(4));
            Result<(int, int, int, int, int), string> arity5 = Result.CombineValues(Ok(1), Ok(2), Ok(3), Ok(4), Ok(5));
            Result<int[], string> arity0 = Result.CombineValues(Array.Empty<Result<int, string>>());
            Result<int[], string> arity1 = Result.CombineValues(Ok(1));
            Result<int[], string> arity6 = Result.CombineValues(Ok(1), Ok(2), Ok(3), Ok(4), Ok(5), Ok(6));

            Expect.Equal(arity2, Result<(int, int), string>.Success((1, 2)));
            Expect.Equal(arity3, Result<(int, int, int), string>.Success((1, 2, 3)));
            Expect.Equal(arity4, Result<(int, int, int, int), string>.Success((1, 2, 3, 4)));
            Expect.Equal(arity5, Result<(int, int, int, int, int), string>.Success((1, 2, 3, 4, 5)));
            CollectionAssert.AreEqual(Array.Empty<int>(), arity0.Value);
            CollectionAssert.AreEqual(new[] { 1 }, arity1.Value);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, arity6.Value);

            // For Combine with Result<Unit, string>, both fixed-arity and params return Result<Unit, string>,
            // so inspect the bound MethodInfo via expression trees (never compiled — AOT/IL2CPP-safe).
            // Two to five arguments must bind to the fixed-arity overloads; 0, 1 and 6 bind to params.
            AssertCombineOverload(() => Result.Combine(OkUnit(), OkUnit()), expectedParameters: 2, isParams: false, label: "Combine(2)");
            AssertCombineOverload(() => Result.Combine(OkUnit(), OkUnit(), OkUnit()), expectedParameters: 3, isParams: false, label: "Combine(3)");
            AssertCombineOverload(() => Result.Combine(OkUnit(), OkUnit(), OkUnit(), OkUnit()), expectedParameters: 4, isParams: false, label: "Combine(4)");
            AssertCombineOverload(() => Result.Combine(OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit()), expectedParameters: 5, isParams: false, label: "Combine(5)");
            AssertCombineOverload(() => Result.Combine(Array.Empty<Result<Unit, string>>()), expectedParameters: 1, isParams: true, label: "Combine(0)");
            AssertCombineOverload(() => Result.Combine(OkUnit()), expectedParameters: 1, isParams: true, label: "Combine(1)");
            AssertCombineOverload(() => Result.Combine(OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit()), expectedParameters: 1, isParams: true, label: "Combine(6)");

            Expect.Equal(Result.Combine(OkUnit(), OkUnit()), OkUnit());
            Expect.Equal(Result.Combine(OkUnit(), OkUnit(), OkUnit()), OkUnit());
            Expect.Equal(Result.Combine(OkUnit(), OkUnit(), OkUnit(), OkUnit()), OkUnit());
            Expect.Equal(Result.Combine(OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit()), OkUnit());
            Expect.Equal(Result.Combine(Array.Empty<Result<Unit, string>>()), OkUnit());
            Expect.Equal(Result.Combine(OkUnit()), OkUnit());
            Expect.Equal(Result.Combine(OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit(), OkUnit()), OkUnit());
        }

        private static void AssertCombineOverload(
            Expression<Func<Result<Unit, string>>> call,
            int expectedParameters,
            bool isParams,
            string label)
        {
            var method = ((MethodCallExpression)call.Body).Method;
            var parameters = method.GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(expectedParameters), label + " parameter count");
            if (isParams)
            {
                Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(Result<Unit, string>[])), label + " params array parameter");
                Assert.That(method.GetGenericArguments().Length, Is.EqualTo(1), label + " generic arity");
            }
            else
            {
                Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(Result<Unit, string>)), label + " fixed-arity parameter");
                Assert.That(method.GetGenericArguments().Length, Is.EqualTo(expectedParameters + 1), label + " generic arity");
            }
        }
    }
}
