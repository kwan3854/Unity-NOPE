// Generated from UniTaskCombineTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_AWAITABLE
using System;
using System.Threading;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.Suite.Combine
{
    /// <summary>
    /// Asynchronous Result.Combine and Result.CombineValues (Awaitable flavor; the Awaitable twin is generated
    /// from this file by dotnet/tools/FlavorTwins).
    /// Covers sync ≡ async for all 10 overloads (arities 2 to 5 and params), exhaustive AsyncMode matrices
    /// for arities 2 and 3, sequential argument-order awaiting, short-circuiting at the first failure
    /// (contract X3, #60), fault/cancellation propagation vs non-observation after first failure,
    /// the 1.4.0 regression, null/empty/default params arrays, and compile-time overload resolution.
    /// </summary>
    public sealed class AwaitableCombineTests
    {
        private const string StopAtFirstFailure = "X3: Combine stops awaiting at the first failure";

        private static readonly OutcomeComparer<Result<int[], string>> ArrayResultComparer =
            Compare.By<Result<int[], string>, object[]>(r =>
                r.IsSuccess ? new object[] { true, r.Value } : new object[] { false, r.Error });

        private static Result<T, string> Ok<T>(T value) => Result<T, string>.Success(value);

        private static Result<T, string> Fail<T>(string error) => Result<T, string>.Failure(error);

        private static Result<Unit, string> OkUnit() => Result<Unit, string>.Success(Unit.Value);

        private static Result<Unit, string> FailUnit(string error) => Result<Unit, string>.Failure(error);

        private static int FirstFailureIndex<T>(Result<T, string>[] values)
        {
            for (var i = 0; i < values.Length; i++)
            {
                if (values[i].IsFailure) return i + 1;
            }

            return values.Length;
        }

        // ---- sync ≡ async via Inputs / InputArray drivers (all 10 overloads) -----------------------

        [Test]
        public void Combine_Awaitable_Arity2_SyncEqualsAsync()
        {
            var values = new[]
            {
                (Ok(11), Ok("two")),
                (Fail<int>("e1"), Ok("two")),
                (Ok(11), Fail<string>("e2")),
                (Fail<int>("e1"), Fail<string>("e2")),
            };

            AwaitableEquivalence.Inputs<Result<int, string>, Result<string, string>, Result<Unit, string>>(
                "Result.Combine(2)",
                values,
                (a, b) => Result.Combine(a, b),
                (a, b) => Result.Combine(a, b),
                Deviation.InputsNotAwaited<(Result<int, string>, Result<string, string>)>(
                    60, StopAtFirstFailure, v => v.Item1.IsFailure ? 1 : 2));
        }

        [Test]
        public void Combine_Awaitable_Arity3_SyncEqualsAsync()
        {
            var values = new[]
            {
                (Ok(11), Ok("two"), Ok(true)),
                (Fail<int>("e1"), Ok("two"), Ok(true)),
                (Ok(11), Fail<string>("e2"), Ok(true)),
                (Ok(11), Ok("two"), Fail<bool>("e3")),
                (Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3")),
                (Ok(11), Fail<string>("e2"), Fail<bool>("e3")),
            };

            AwaitableEquivalence.Inputs<Result<int, string>, Result<string, string>, Result<bool, string>, Result<Unit, string>>(
                "Result.Combine(3)",
                values,
                (a, b, c) => Result.Combine(a, b, c),
                (a, b, c) => Result.Combine(a, b, c),
                Deviation.InputsNotAwaited<(Result<int, string>, Result<string, string>, Result<bool, string>)>(
                    60, StopAtFirstFailure, v => v.Item1.IsFailure ? 1 : v.Item2.IsFailure ? 2 : 3));
        }

        [Test]
        public void Combine_Awaitable_Arity4_SyncEqualsAsync()
        {
            var values = new[]
            {
                (Ok(11), Ok("two"), Ok(true), Ok(4.5)),
                (Fail<int>("e1"), Ok("two"), Ok(true), Ok(4.5)),
                (Ok(11), Fail<string>("e2"), Ok(true), Ok(4.5)),
                (Ok(11), Ok("two"), Fail<bool>("e3"), Ok(4.5)),
                (Ok(11), Ok("two"), Ok(true), Fail<double>("e4")),
                (Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4")),
                (Ok(11), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4")),
                (Ok(11), Ok("two"), Fail<bool>("e3"), Fail<double>("e4")),
            };

            AwaitableEquivalence.Inputs<Result<int, string>, Result<string, string>, Result<bool, string>, Result<double, string>, Result<Unit, string>>(
                "Result.Combine(4)",
                values,
                (a, b, c, d) => Result.Combine(a, b, c, d),
                (a, b, c, d) => Result.Combine(a, b, c, d),
                Deviation.InputsNotAwaited<(Result<int, string>, Result<string, string>, Result<bool, string>, Result<double, string>)>(
                    60, StopAtFirstFailure, v => v.Item1.IsFailure ? 1 : v.Item2.IsFailure ? 2 : v.Item3.IsFailure ? 3 : 4));
        }

        [Test]
        public void Combine_Awaitable_Arity5_SyncEqualsAsync()
        {
            var values = new[]
            {
                (Ok(11), Ok("two"), Ok(true), Ok(4.5), Ok('Z')),
                (Fail<int>("e1"), Ok("two"), Ok(true), Ok(4.5), Ok('Z')),
                (Ok(11), Fail<string>("e2"), Ok(true), Ok(4.5), Ok('Z')),
                (Ok(11), Ok("two"), Fail<bool>("e3"), Ok(4.5), Ok('Z')),
                (Ok(11), Ok("two"), Ok(true), Fail<double>("e4"), Ok('Z')),
                (Ok(11), Ok("two"), Ok(true), Ok(4.5), Fail<char>("e5")),
                (Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")),
                (Ok(11), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")),
                (Ok(11), Ok("two"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")),
                (Ok(11), Ok("two"), Ok(true), Fail<double>("e4"), Fail<char>("e5")),
            };

            AwaitableEquivalence.Inputs<Result<int, string>, Result<string, string>, Result<bool, string>, Result<double, string>, Result<char, string>, Result<Unit, string>>(
                "Result.Combine(5)",
                values,
                (a, b, c, d, e) => Result.Combine(a, b, c, d, e),
                (a, b, c, d, e) => Result.Combine(a, b, c, d, e),
                Deviation.InputsNotAwaited<(Result<int, string>, Result<string, string>, Result<bool, string>, Result<double, string>, Result<char, string>)>(
                    60, StopAtFirstFailure, v => v.Item1.IsFailure ? 1 : v.Item2.IsFailure ? 2 : v.Item3.IsFailure ? 3 : v.Item4.IsFailure ? 4 : 5));
        }

        [Test]
        public void Combine_Awaitable_Params_SyncEqualsAsync()
        {
            var values = new[]
            {
                Array.Empty<Result<Unit, string>>(),
                new[] { OkUnit() },
                new[] { FailUnit("only") },
                new[] { OkUnit(), OkUnit(), OkUnit() },
                new[] { FailUnit("e1"), OkUnit(), OkUnit() },
                new[] { OkUnit(), FailUnit("e2"), OkUnit() },
                new[] { OkUnit(), OkUnit(), FailUnit("e3") },
                new[] { FailUnit("e1"), FailUnit("e2"), FailUnit("e3") },
                new[] { OkUnit(), FailUnit("e2"), FailUnit("e3") },
                new[] { OkUnit(), default(Result<Unit, string>), OkUnit() },
            };

            AwaitableEquivalence.InputArray<Result<Unit, string>, Result<Unit, string>>(
                "Result.Combine(params)",
                values,
                items => Result.Combine(items),
                tasks => Result.Combine(tasks),
                Deviation.InputsNotAwaited<Result<Unit, string>[]>(60, StopAtFirstFailure, FirstFailureIndex));
        }

        [Test]
        public void CombineValues_Awaitable_Arity2_SyncEqualsAsync()
        {
            var values = new[]
            {
                (Ok(11), Ok("two")),
                (Fail<int>("e1"), Ok("two")),
                (Ok(11), Fail<string>("e2")),
                (Fail<int>("e1"), Fail<string>("e2")),
            };

            AwaitableEquivalence.Inputs<Result<int, string>, Result<string, string>, Result<(int, string), string>>(
                "Result.CombineValues(2)",
                values,
                (a, b) => Result.CombineValues(a, b),
                (a, b) => Result.CombineValues(a, b),
                Deviation.InputsNotAwaited<(Result<int, string>, Result<string, string>)>(
                    60, StopAtFirstFailure, v => v.Item1.IsFailure ? 1 : 2));
        }

        [Test]
        public void CombineValues_Awaitable_Arity3_SyncEqualsAsync()
        {
            var values = new[]
            {
                (Ok(11), Ok("two"), Ok(true)),
                (Fail<int>("e1"), Ok("two"), Ok(true)),
                (Ok(11), Fail<string>("e2"), Ok(true)),
                (Ok(11), Ok("two"), Fail<bool>("e3")),
                (Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3")),
                (Ok(11), Fail<string>("e2"), Fail<bool>("e3")),
            };

            AwaitableEquivalence.Inputs<Result<int, string>, Result<string, string>, Result<bool, string>, Result<(int, string, bool), string>>(
                "Result.CombineValues(3)",
                values,
                (a, b, c) => Result.CombineValues(a, b, c),
                (a, b, c) => Result.CombineValues(a, b, c),
                Deviation.InputsNotAwaited<(Result<int, string>, Result<string, string>, Result<bool, string>)>(
                    60, StopAtFirstFailure, v => v.Item1.IsFailure ? 1 : v.Item2.IsFailure ? 2 : 3));
        }

        [Test]
        public void CombineValues_Awaitable_Arity4_SyncEqualsAsync()
        {
            var values = new[]
            {
                (Ok(11), Ok("two"), Ok(true), Ok(4.5)),
                (Fail<int>("e1"), Ok("two"), Ok(true), Ok(4.5)),
                (Ok(11), Fail<string>("e2"), Ok(true), Ok(4.5)),
                (Ok(11), Ok("two"), Fail<bool>("e3"), Ok(4.5)),
                (Ok(11), Ok("two"), Ok(true), Fail<double>("e4")),
                (Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4")),
                (Ok(11), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4")),
                (Ok(11), Ok("two"), Fail<bool>("e3"), Fail<double>("e4")),
            };

            AwaitableEquivalence.Inputs<Result<int, string>, Result<string, string>, Result<bool, string>, Result<double, string>, Result<(int, string, bool, double), string>>(
                "Result.CombineValues(4)",
                values,
                (a, b, c, d) => Result.CombineValues(a, b, c, d),
                (a, b, c, d) => Result.CombineValues(a, b, c, d),
                Deviation.InputsNotAwaited<(Result<int, string>, Result<string, string>, Result<bool, string>, Result<double, string>)>(
                    60, StopAtFirstFailure, v => v.Item1.IsFailure ? 1 : v.Item2.IsFailure ? 2 : v.Item3.IsFailure ? 3 : 4));
        }

        [Test]
        public void CombineValues_Awaitable_Arity5_SyncEqualsAsync()
        {
            var values = new[]
            {
                (Ok(11), Ok("two"), Ok(true), Ok(4.5), Ok('Z')),
                (Fail<int>("e1"), Ok("two"), Ok(true), Ok(4.5), Ok('Z')),
                (Ok(11), Fail<string>("e2"), Ok(true), Ok(4.5), Ok('Z')),
                (Ok(11), Ok("two"), Fail<bool>("e3"), Ok(4.5), Ok('Z')),
                (Ok(11), Ok("two"), Ok(true), Fail<double>("e4"), Ok('Z')),
                (Ok(11), Ok("two"), Ok(true), Ok(4.5), Fail<char>("e5")),
                (Fail<int>("e1"), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")),
                (Ok(11), Fail<string>("e2"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")),
                (Ok(11), Ok("two"), Fail<bool>("e3"), Fail<double>("e4"), Fail<char>("e5")),
                (Ok(11), Ok("two"), Ok(true), Fail<double>("e4"), Fail<char>("e5")),
            };

            AwaitableEquivalence.Inputs<Result<int, string>, Result<string, string>, Result<bool, string>, Result<double, string>, Result<char, string>, Result<(int, string, bool, double, char), string>>(
                "Result.CombineValues(5)",
                values,
                (a, b, c, d, e) => Result.CombineValues(a, b, c, d, e),
                (a, b, c, d, e) => Result.CombineValues(a, b, c, d, e),
                Deviation.InputsNotAwaited<(Result<int, string>, Result<string, string>, Result<bool, string>, Result<double, string>, Result<char, string>)>(
                    60, StopAtFirstFailure, v => v.Item1.IsFailure ? 1 : v.Item2.IsFailure ? 2 : v.Item3.IsFailure ? 3 : v.Item4.IsFailure ? 4 : 5));
        }

        [Test]
        public void CombineValues_Awaitable_Params_SyncEqualsAsync()
        {
            var values = new[]
            {
                Array.Empty<Result<int, string>>(),
                new[] { Ok(42) },
                new[] { Fail<int>("only") },
                new[] { Ok(10), Ok(20), Ok(30) },
                new[] { Fail<int>("e1"), Ok(20), Ok(30) },
                new[] { Ok(10), Fail<int>("e2"), Ok(30) },
                new[] { Ok(10), Ok(20), Fail<int>("e3") },
                new[] { Fail<int>("e1"), Fail<int>("e2"), Fail<int>("e3") },
                new[] { Ok(10), Fail<int>("e2"), Fail<int>("e3") },
                new[] { Ok(10), default(Result<int, string>), Ok(30) },
            };

            AwaitableEquivalence.InputArray<Result<int, string>, Result<int[], string>>(
                "Result.CombineValues(params)",
                values,
                items => Result.CombineValues(items),
                tasks => Result.CombineValues(tasks),
                ArrayResultComparer,
                Deviation.InputsNotAwaited<Result<int, string>[]>(60, StopAtFirstFailure, FirstFailureIndex));
        }

        // ---- Exhaustive AsyncMode matrices for arities 2 (6^2 = 36) and 3 (6^3 = 216) --------------

        [Test]
        public void Combine_Awaitable_Arity2_ExhaustiveModes_SyncEqualsAsync()
        {
            var valueCases = new[]
            {
                (Ok(11), Ok("two")),
                (Fail<int>("e1"), Ok("two")),
                (Ok(11), Fail<string>("e2")),
                (Fail<int>("e1"), Fail<string>("e2")),
            };

            CheckExhaustiveArity2(
                "Result.Combine(2) exhaustive",
                valueCases,
                (a, b) => Result.Combine(a, b),
                (a, b) => Result.Combine(a, b));
        }

        [Test]
        public void CombineValues_Awaitable_Arity2_ExhaustiveModes_SyncEqualsAsync()
        {
            var valueCases = new[]
            {
                (Ok(11), Ok("two")),
                (Fail<int>("e1"), Ok("two")),
                (Ok(11), Fail<string>("e2")),
                (Fail<int>("e1"), Fail<string>("e2")),
            };

            CheckExhaustiveArity2(
                "Result.CombineValues(2) exhaustive",
                valueCases,
                (a, b) => Result.CombineValues(a, b),
                (a, b) => Result.CombineValues(a, b));
        }

        [Test]
        public void Combine_Awaitable_Arity3_ExhaustiveModes_SyncEqualsAsync()
        {
            var valueCases = new[]
            {
                (Ok(11), Ok("two"), Ok(true)),
                (Fail<int>("e1"), Ok("two"), Ok(true)),
                (Ok(11), Fail<string>("e2"), Ok(true)),
                (Ok(11), Ok("two"), Fail<bool>("e3")),
            };

            CheckExhaustiveArity3(
                "Result.Combine(3) exhaustive",
                valueCases,
                (a, b, c) => Result.Combine(a, b, c),
                (a, b, c) => Result.Combine(a, b, c));
        }

        [Test]
        public void CombineValues_Awaitable_Arity3_ExhaustiveModes_SyncEqualsAsync()
        {
            var valueCases = new[]
            {
                (Ok(11), Ok("two"), Ok(true)),
                (Fail<int>("e1"), Ok("two"), Ok(true)),
                (Ok(11), Fail<string>("e2"), Ok(true)),
                (Ok(11), Ok("two"), Fail<bool>("e3")),
            };

            CheckExhaustiveArity3(
                "Result.CombineValues(3) exhaustive",
                valueCases,
                (a, b, c) => Result.CombineValues(a, b, c),
                (a, b, c) => Result.CombineValues(a, b, c));
        }

        // ---- Sequential order, short-circuit (X3, #60), null arrays, 1.4.0 regression, overloads ---

        [Test]
        public void Combine_Awaitable_SequentialOrder_AndStopsAtFirstFailure_Issue60()
        {
            // Pending order: completing later inputs before earlier inputs does not complete Combine.
            var first = new ManualAwaitable<Result<int, string>>();
            var second = new ManualAwaitable<Result<string, string>>();
            var third = new ManualAwaitable<Result<bool, string>>();
            var probe = AwaitableProbe.Observe(() => Result.Combine(first.Task, second.Task, third.Task));

            third.SetException(new InvalidOperationException("unreached fault"));
            second.SetCanceled(CancelTokens.Create("unreached cancel"));
            Assert.That(probe.IsPending, Is.True, "must wait for input 1 before looking at inputs 2 and 3");

            first.SetResult(Fail<int>("first-err"));
            Assert.That(probe.IsCompleted, Is.True);
            Expect.Equal(probe.Outcome, Outcome<Result<Unit, string>>.OfValue(FailUnit("first-err")));
            if (ManualAwaitable.CountsAwaits)
            {
                Assert.That(first.AwaitCount, Is.EqualTo(1));
                Assert.That(second.AwaitCount, Is.EqualTo(0), "X3 (#60): input 2 is never awaited after input 1 fails");
                Assert.That(third.AwaitCount, Is.EqualTo(0), "X3 (#60): input 3 is never awaited after input 1 fails");
            }

            // Same short-circuit rule for params Combine: failure at index 1 leaves index 2 unawaited.
            var p0 = new ManualAwaitable<Result<Unit, string>>();
            var p1 = new ManualAwaitable<Result<Unit, string>>();
            var p2 = new ManualAwaitable<Result<Unit, string>>();
            var paramsProbe = AwaitableProbe.Observe(() => Result.Combine(new[] { p0.Task, p1.Task, p2.Task }));

            p1.SetResult(FailUnit("p1-err"));
            Assert.That(paramsProbe.IsPending, Is.True, "must wait for index 0 first");
            p0.SetResult(OkUnit());
            Assert.That(paramsProbe.IsCompleted, Is.True, "must complete without awaiting index 2");
            Expect.Equal(paramsProbe.Outcome, Outcome<Result<Unit, string>>.OfValue(FailUnit("p1-err")));
            p2.SetException(new InvalidOperationException("unreached params fault"));
            if (ManualAwaitable.CountsAwaits)
            {
                Assert.That(p0.AwaitCount, Is.EqualTo(1));
                Assert.That(p1.AwaitCount, Is.EqualTo(1));
                Assert.That(p2.AwaitCount, Is.EqualTo(0));
            }
        }

        [Test]
        public void CombineValues_Awaitable_SequentialOrder_AndStopsAtFirstFailure_Issue60()
        {
            var first = new ManualAwaitable<Result<int, string>>();
            var second = new ManualAwaitable<Result<string, string>>();
            var third = new ManualAwaitable<Result<bool, string>>();
            var probe = AwaitableProbe.Observe(() => Result.CombineValues(first.Task, second.Task, third.Task));

            second.SetResult(Fail<string>("second-err"));
            Assert.That(probe.IsPending, Is.True, "must wait for input 1 before reading input 2");
            first.SetResult(Ok(11));
            Assert.That(probe.IsCompleted, Is.True, "must stop at input 2 failure while input 3 is pending");
            Expect.Equal(probe.Outcome, Outcome<Result<(int, string, bool), string>>.OfValue(Result<(int, string, bool), string>.Failure("second-err")));

            third.SetCanceled(CancelTokens.Create("unreached combinevalues cancel"));
            if (ManualAwaitable.CountsAwaits)
            {
                Assert.That(first.AwaitCount, Is.EqualTo(1));
                Assert.That(second.AwaitCount, Is.EqualTo(1));
                Assert.That(third.AwaitCount, Is.EqualTo(0), "X3 (#60): input 3 is never awaited");
            }

            // Params short-circuit with faulted later task
            var p0 = new ManualAwaitable<Result<int, string>>();
            var p1 = new ManualAwaitable<Result<int, string>>();
            var p2 = new ManualAwaitable<Result<int, string>>();
            var paramsProbe = AwaitableProbe.Observe(() => Result.CombineValues(new[] { p0.Task, p1.Task, p2.Task }));

            p0.SetResult(Fail<int>("p0-err"));
            Assert.That(paramsProbe.IsCompleted, Is.True);
            Expect.Equal(paramsProbe.Outcome.Kind, OutcomeKind.Value);
            Expect.Equal(paramsProbe.Outcome.Value.Error, "p0-err");
            p1.SetException(new InvalidOperationException("unreached p1"));
            p2.SetCanceled(CancelTokens.Create("unreached p2"));
            if (ManualAwaitable.CountsAwaits)
            {
                Assert.That(p0.AwaitCount, Is.EqualTo(1));
                Assert.That(p1.AwaitCount, Is.EqualTo(0));
                Assert.That(p2.AwaitCount, Is.EqualTo(0));
            }
        }

        [Test]
        public void Combine_Awaitable_Params_AllSuccesses_Regression140_AndDefaultElement()
        {
            var ok = AwaitableProbe.Observe(() => Result.Combine(
                new[]
                {
                    ManualAwaitable<Result<Unit, string>>.Completed(OkUnit()),
                    ManualAwaitable<Result<Unit, string>>.Completed(OkUnit()),
                    ManualAwaitable<Result<Unit, string>>.Completed(OkUnit()),
                }));
            Expect.Equal(ok.Outcome, Outcome<Result<Unit, string>>.OfValue(OkUnit()));

            var withDefault = AwaitableProbe.Observe(() => Result.Combine(
                new[]
                {
                    ManualAwaitable<Result<Unit, string>>.Completed(OkUnit()),
                    ManualAwaitable<Result<Unit, string>>.Completed(default),
                    ManualAwaitable<Result<Unit, string>>.Completed(OkUnit()),
                }));
            Expect.Equal(withDefault.Outcome, Outcome<Result<Unit, string>>.OfValue(Result<Unit, string>.Failure(null)));
        }

        [Test]
        public void CombineValues_Awaitable_Params_AllSuccesses_Regression140_AndDefaultElement()
        {
            var ok = AwaitableProbe.Observe(() => Result.CombineValues(
                new[]
                {
                    ManualAwaitable<Result<int, string>>.Completed(Ok(10)),
                    ManualAwaitable<Result<int, string>>.Completed(Ok(20)),
                    ManualAwaitable<Result<int, string>>.Completed(Ok(30)),
                }));
            Assert.That(ok.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(ok.Outcome.Value.IsSuccess, Is.True);
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, ok.Outcome.Value.Value);

            var withDefault = AwaitableProbe.Observe(() => Result.CombineValues(
                new[]
                {
                    ManualAwaitable<Result<int, string>>.Completed(Ok(10)),
                    ManualAwaitable<Result<int, string>>.Completed(default),
                    ManualAwaitable<Result<int, string>>.Completed(Ok(30)),
                }));
            Assert.That(withDefault.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(withDefault.Outcome.Value.IsFailure, Is.True);
            Assert.That(withDefault.Outcome.Value.Error, Is.Null);
        }

        [Test]
        public void Combine_Awaitable_NullArray_ReturnsFaultedTask()
        {
            Awaitable<Result<Unit, string>>[] nullArray = null;
            var probe = AwaitableProbe.Observe(() => Result.Combine(nullArray));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "A1: null array faults the returned task");
            Assert.That(probe.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void CombineValues_Awaitable_NullArray_ReturnsFaultedTask()
        {
            Awaitable<Result<int, string>>[] nullArray = null;
            var probe = AwaitableProbe.Observe(() => Result.CombineValues(nullArray));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "A1: null array faults the returned task");
            Assert.That(probe.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void CombineValues_Awaitable_OverloadResolution_TwoToFiveSameTypeBindToFixedArityTuple()
        {
            // Pins both fixed-arity overload resolution for same-type inputs AND tuple item ordering for
            // same-type inputs in arities 2 to 5 (killing same-type tuple item swaps).
            Func<Awaitable<Result<(int, int), string>>> c2 = () => Result.CombineValues(
                ManualAwaitable<Result<int, string>>.Completed(Ok(10)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(20)));
            Func<Awaitable<Result<(int, int, int), string>>> c3 = () => Result.CombineValues(
                ManualAwaitable<Result<int, string>>.Completed(Ok(10)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(20)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(30)));
            Func<Awaitable<Result<(int, int, int, int), string>>> c4 = () => Result.CombineValues(
                ManualAwaitable<Result<int, string>>.Completed(Ok(10)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(20)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(30)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(40)));
            Func<Awaitable<Result<(int, int, int, int, int), string>>> c5 = () => Result.CombineValues(
                ManualAwaitable<Result<int, string>>.Completed(Ok(10)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(20)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(30)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(40)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(50)));
            Func<Awaitable<Result<int[], string>>> c6 = () => Result.CombineValues(
                ManualAwaitable<Result<int, string>>.Completed(Ok(10)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(20)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(30)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(40)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(50)),
                ManualAwaitable<Result<int, string>>.Completed(Ok(60)));

            Expect.Equal(AwaitableProbe.Observe(c2).Outcome, Outcome<Result<(int, int), string>>.OfValue(Result<(int, int), string>.Success((10, 20))));
            Expect.Equal(AwaitableProbe.Observe(c3).Outcome, Outcome<Result<(int, int, int), string>>.OfValue(Result<(int, int, int), string>.Success((10, 20, 30))));
            Expect.Equal(AwaitableProbe.Observe(c4).Outcome, Outcome<Result<(int, int, int, int), string>>.OfValue(Result<(int, int, int, int), string>.Success((10, 20, 30, 40))));
            Expect.Equal(AwaitableProbe.Observe(c5).Outcome, Outcome<Result<(int, int, int, int, int), string>>.OfValue(Result<(int, int, int, int, int), string>.Success((10, 20, 30, 40, 50))));
            CollectionAssert.AreEqual(new[] { 10, 20, 30, 40, 50, 60 }, AwaitableProbe.Observe(c6).Outcome.Value.Value);
        }

        // ---- Exhaustive matrix helpers -------------------------------------------------------------

        private static readonly CancellationToken Token1 = CancelTokens.Create("combine input 1 token");
        private static readonly CancellationToken Token2 = CancelTokens.Create("combine input 2 token");
        private static readonly CancellationToken Token3 = CancelTokens.Create("combine input 3 token");

        private static Exception NewFault(int input) => new InvalidOperationException("input " + input + " fault");

        private static void ApplyMode<T>(ManualAwaitable<T> source, AsyncMode mode, T value, Exception fault, CancellationToken token)
        {
            if (AsyncModes.IsValue(mode)) source.SetResult(value);
            else if (AsyncModes.IsCancel(mode)) source.SetCanceled(token);
            else source.SetException(fault);
        }

        private static ManualAwaitable<T> CreateSource<T>(AsyncMode mode, T value, Exception fault, CancellationToken token)
        {
            var source = new ManualAwaitable<T>();
            if (!AsyncModes.IsPending(mode)) ApplyMode(source, mode, value, fault, token);
            return source;
        }

        private static void CheckExhaustiveArity2<T1, T2, TOut>(
            string what,
            (Result<T1, string>, Result<T2, string>)[] valueCases,
            Func<Result<T1, string>, Result<T2, string>, TOut> sync,
            Func<Awaitable<Result<T1, string>>, Awaitable<Result<T2, string>>, Awaitable<TOut>> asyncOp)
        {
            var failures = new Failures();
            foreach (var v in valueCases)
            {
                var needed = v.Item1.IsFailure ? 1 : 2;
                foreach (var m1 in AsyncModes.ForTasks)
                {
                    foreach (var m2 in AsyncModes.ForTasks)
                    {
                        var modes = new[] { m1, m2 };
                        var faults = new[] { NewFault(1), NewFault(2) };
                        var expected = ExpectedArity2(v, modes, faults, needed, sync, out var awaited);
                        var pendingNeeded = (awaited >= 1 && AsyncModes.IsPending(m1) ? 1 : 0)
                            + (awaited >= 2 && AsyncModes.IsPending(m2) ? 1 : 0);

                        RunExhaustiveCase2(failures, v, modes, faults, awaited, expected, false, asyncOp);
                        if (pendingNeeded > 1)
                        {
                            var reverseFaults = new[] { NewFault(1), NewFault(2) };
                            var reverseExpected = ExpectedArity2(v, modes, reverseFaults, needed, sync, out _);
                            RunExhaustiveCase2(failures, v, modes, reverseFaults, awaited, reverseExpected, true, asyncOp);
                        }
                    }
                }
            }

            failures.AssertNone(what);
        }

        private static Outcome<TOut> ExpectedArity2<T1, T2, TOut>(
            (Result<T1, string>, Result<T2, string>) v,
            AsyncMode[] modes,
            Exception[] faults,
            int needed,
            Func<Result<T1, string>, Result<T2, string>, TOut> sync,
            out int awaited)
        {
            var tokens = new[] { Token1, Token2 };
            for (var i = 0; i < needed; i++)
            {
                if (AsyncModes.IsValue(modes[i])) continue;
                awaited = i + 1;
                return AsyncModes.IsCancel(modes[i]) ? Outcome<TOut>.Canceled(tokens[i]) : Outcome<TOut>.Faulted(faults[i]);
            }

            awaited = needed;
            return Outcome<TOut>.Capture(() => sync(v.Item1, v.Item2)).AsAsync();
        }

        private static void RunExhaustiveCase2<T1, T2, TOut>(
            Failures failures,
            (Result<T1, string>, Result<T2, string>) v,
            AsyncMode[] modes,
            Exception[] faults,
            int awaited,
            Outcome<TOut> expected,
            bool reverse,
            Func<Awaitable<Result<T1, string>>, Awaitable<Result<T2, string>>, Awaitable<TOut>> asyncOp)
        {
            failures.Case();
            var caseName = "values=" + Describe.Value(v) + " modes=" + Describe.Value(modes) + (reverse ? " reverse" : "");

            var s1 = CreateSource(modes[0], v.Item1, faults[0], Token1);
            var s2 = CreateSource(modes[1], v.Item2, faults[1], Token2);
            var probe = AwaitableProbe.Observe(() => asyncOp(s1.Task, s2.Task));

            Action<int> release = index =>
            {
                if (index == 0) ApplyMode(s1, modes[0], v.Item1, faults[0], Token1);
                else ApplyMode(s2, modes[1], v.Item2, faults[1], Token2);
            };
            Func<int, bool> isPending = index => index == 0 ? !s1.IsCompleted : !s2.IsCompleted;

            for (var step = 0; step < awaited; step++)
            {
                var idx = reverse ? awaited - 1 - step : step;
                if (!isPending(idx)) continue;
                if (probe.IsCompleted) failures.Add(caseName, "completed before input " + (idx + 1) + " completed: " + probe.Outcome);
                release(idx);
            }

            if (probe.IsPending) failures.Add(caseName, "did not complete when awaited inputs completed");

            for (var idx = awaited; idx < 2; idx++)
            {
                if (isPending(idx)) release(idx);
            }

            if (probe.CompletionCount != 1) failures.Add(caseName, "completed " + probe.CompletionCount + " times");
            if (!probe.Outcome.Equals(expected)) failures.Add(caseName, "outcome " + probe.Outcome + ", expected " + expected);

            if (ManualAwaitable.CountsAwaits)
            {
                var counts = new[] { s1.AwaitCount, s2.AwaitCount };
                for (var idx = 0; idx < 2; idx++)
                {
                    var expectedCount = idx < awaited ? 1 : 0;
                    if (counts[idx] != expectedCount) failures.Add(caseName, "input " + (idx + 1) + " AwaitCount " + counts[idx] + ", expected " + expectedCount);
                }
            }
        }

        private static void CheckExhaustiveArity3<T1, T2, T3, TOut>(
            string what,
            (Result<T1, string>, Result<T2, string>, Result<T3, string>)[] valueCases,
            Func<Result<T1, string>, Result<T2, string>, Result<T3, string>, TOut> sync,
            Func<Awaitable<Result<T1, string>>, Awaitable<Result<T2, string>>, Awaitable<Result<T3, string>>, Awaitable<TOut>> asyncOp)
        {
            var failures = new Failures();
            foreach (var v in valueCases)
            {
                var needed = v.Item1.IsFailure ? 1 : v.Item2.IsFailure ? 2 : 3;
                foreach (var m1 in AsyncModes.ForTasks)
                {
                    foreach (var m2 in AsyncModes.ForTasks)
                    {
                        foreach (var m3 in AsyncModes.ForTasks)
                        {
                            var modes = new[] { m1, m2, m3 };
                            var faults = new[] { NewFault(1), NewFault(2), NewFault(3) };
                            var expected = ExpectedArity3(v, modes, faults, needed, sync, out var awaited);
                            var pendingNeeded = (awaited >= 1 && AsyncModes.IsPending(m1) ? 1 : 0)
                                + (awaited >= 2 && AsyncModes.IsPending(m2) ? 1 : 0)
                                + (awaited >= 3 && AsyncModes.IsPending(m3) ? 1 : 0);

                            RunExhaustiveCase3(failures, v, modes, faults, awaited, expected, false, asyncOp);
                            if (pendingNeeded > 1)
                            {
                                var reverseFaults = new[] { NewFault(1), NewFault(2), NewFault(3) };
                                var reverseExpected = ExpectedArity3(v, modes, reverseFaults, needed, sync, out _);
                                RunExhaustiveCase3(failures, v, modes, reverseFaults, awaited, reverseExpected, true, asyncOp);
                            }
                        }
                    }
                }
            }

            failures.AssertNone(what);
        }

        private static Outcome<TOut> ExpectedArity3<T1, T2, T3, TOut>(
            (Result<T1, string>, Result<T2, string>, Result<T3, string>) v,
            AsyncMode[] modes,
            Exception[] faults,
            int needed,
            Func<Result<T1, string>, Result<T2, string>, Result<T3, string>, TOut> sync,
            out int awaited)
        {
            var tokens = new[] { Token1, Token2, Token3 };
            for (var i = 0; i < needed; i++)
            {
                if (AsyncModes.IsValue(modes[i])) continue;
                awaited = i + 1;
                return AsyncModes.IsCancel(modes[i]) ? Outcome<TOut>.Canceled(tokens[i]) : Outcome<TOut>.Faulted(faults[i]);
            }

            awaited = needed;
            return Outcome<TOut>.Capture(() => sync(v.Item1, v.Item2, v.Item3)).AsAsync();
        }

        private static void RunExhaustiveCase3<T1, T2, T3, TOut>(
            Failures failures,
            (Result<T1, string>, Result<T2, string>, Result<T3, string>) v,
            AsyncMode[] modes,
            Exception[] faults,
            int awaited,
            Outcome<TOut> expected,
            bool reverse,
            Func<Awaitable<Result<T1, string>>, Awaitable<Result<T2, string>>, Awaitable<Result<T3, string>>, Awaitable<TOut>> asyncOp)
        {
            failures.Case();
            var caseName = "values=" + Describe.Value(v) + " modes=" + Describe.Value(modes) + (reverse ? " reverse" : "");

            var s1 = CreateSource(modes[0], v.Item1, faults[0], Token1);
            var s2 = CreateSource(modes[1], v.Item2, faults[1], Token2);
            var s3 = CreateSource(modes[2], v.Item3, faults[2], Token3);
            var probe = AwaitableProbe.Observe(() => asyncOp(s1.Task, s2.Task, s3.Task));

            Action<int> release = index =>
            {
                if (index == 0) ApplyMode(s1, modes[0], v.Item1, faults[0], Token1);
                else if (index == 1) ApplyMode(s2, modes[1], v.Item2, faults[1], Token2);
                else ApplyMode(s3, modes[2], v.Item3, faults[2], Token3);
            };
            Func<int, bool> isPending = index => index == 0 ? !s1.IsCompleted : index == 1 ? !s2.IsCompleted : !s3.IsCompleted;

            for (var step = 0; step < awaited; step++)
            {
                var idx = reverse ? awaited - 1 - step : step;
                if (!isPending(idx)) continue;
                if (probe.IsCompleted) failures.Add(caseName, "completed before input " + (idx + 1) + " completed: " + probe.Outcome);
                release(idx);
            }

            if (probe.IsPending) failures.Add(caseName, "did not complete when awaited inputs completed");

            for (var idx = awaited; idx < 3; idx++)
            {
                if (isPending(idx)) release(idx);
            }

            if (probe.CompletionCount != 1) failures.Add(caseName, "completed " + probe.CompletionCount + " times");
            if (!probe.Outcome.Equals(expected)) failures.Add(caseName, "outcome " + probe.Outcome + ", expected " + expected);

            if (ManualAwaitable.CountsAwaits)
            {
                var counts = new[] { s1.AwaitCount, s2.AwaitCount, s3.AwaitCount };
                for (var idx = 0; idx < 3; idx++)
                {
                    var expectedCount = idx < awaited ? 1 : 0;
                    if (counts[idx] != expectedCount) failures.Add(caseName, "input " + (idx + 1) + " AwaitCount " + counts[idx] + ", expected " + expectedCount);
                }
            }
        }
    }
}
#endif
