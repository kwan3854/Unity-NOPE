using System.Collections.Generic;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The synchronous API of Result: the type, the factories, Combine and the extension methods. One test per
    /// family; every member on its paths (AllocationFixture explains a case).
    /// </summary>
    public sealed class ResultAllocationTests : AllocationFixture
    {
        private static readonly object BoxedOk = Result<int, string>.Success(1);
        private static readonly object NotAResult = "text";
        private static readonly Result<Unit, string> UnitOkAgain = Result<Unit, string>.Success(default);
        private static readonly object BoxedUnitOk = Result<Unit, string>.Success(default);
        private static readonly Unit OtherUnit = default;
        private static readonly object BoxedUnit = default(Unit);
        private static readonly Result<Unit, string>[] UnitOks = { UnitOk, UnitOk, UnitOk };
        private static readonly Result<Unit, string>[] UnitOksAndAnErr = { UnitOk, UnitErr, UnitOk };
        private static readonly Result<int, string>[] Oks = { Ok, Ok, Ok };
        private static readonly Result<int, string>[] OksAndAnErr = { Ok, Err, Ok };
        private static readonly Result<int, string>[] NoResults = { };
        private static readonly List<Result<Unit, string>> UnitOkList = new List<Result<Unit, string>> { UnitOk, UnitOk, UnitOk };
        private static readonly List<Result<Unit, string>> UnitOkAndAnErrList = new List<Result<Unit, string>> { UnitOk, UnitErr, UnitOk };
        private static readonly List<Result<int, string>> OkList = new List<Result<int, string>> { Ok, Ok, Ok };
        private static readonly List<Result<int, string>> OkAndAnErrList = new List<Result<int, string>> { Ok, Err, Ok };
        private static readonly List<Result<int, string>> NoResultList = new List<Result<int, string>>();

        [Test]
        public void ResultType_Allocation()
        {
            Check(Sections.Sync,
                Member("Result<T, E>.Success(T)")
                    .Zero("value", () => Keep(Result<int, string>.Success(1))),
                Member("Result<T, E>.Failure(E)")
                    .Zero("error", () => Keep(Result<int, string>.Failure("e1"))),
                Member("Result<T, E>.op_Implicit(T)")
                    .Zero("value", () => Keep((Result<int, string>)1)),
                Member("Result<T, E>.op_Implicit(E)")
                    .Zero("error", () => Keep((Result<int, string>)"e1")),
                Member("Result<T, E>.IsSuccess")
                    .Zero("success", () => Keep(Ok.IsSuccess))
                    .Zero("failure", () => Keep(Err.IsSuccess)),
                Member("Result<T, E>.IsFailure")
                    .Zero("success", () => Keep(Ok.IsFailure))
                    .Zero("failure", () => Keep(Err.IsFailure)),
                Member("Result<T, E>.Value")
                    .Zero("success", () => Keep(Ok.Value))
                    .NotMeasured("failure", Throws),
                Member("Result<T, E>.Error")
                    .Zero("failure", () => Keep(Err.Error))
                    .NotMeasured("success", Throws),
                Member("Result<T, E>.Equals(Result<T, E>)")
                    .Zero("success and success", () => Keep(Ok.Equals(OkAgain)))
                    .Zero("failure and failure", () => Keep(Err.Equals(ErrAgain)))
                    .Zero("success and failure", () => Keep(Ok.Equals(Err)))
                    .Zero("Result<Unit, E>, success and success", () => Keep(UnitOk.Equals(UnitOkAgain))),
                Member("Result<T, E>.Equals(object)")
                    .Zero("a boxed Result", () => Keep(Ok.Equals(BoxedOk)))
                    .Zero("another type", () => Keep(Ok.Equals(NotAResult)))
                    .Zero("null", () => Keep(Ok.Equals((object)null)))
                    .Zero("Result<Unit, E>, a boxed Result", () => Keep(UnitOk.Equals(BoxedUnitOk))),
                Member("Result<T, E>.GetHashCode()")
                    .Zero("success", () => Keep(Ok.GetHashCode()))
                    .Zero("failure", () => Keep(Err.GetHashCode()))
                    .Zero("Result<Unit, E>, success", () => Keep(UnitOk.GetHashCode())),
                Member("Result<T, E>.op_Equality(Result<T, E>, Result<T, E>)")
                    .Zero("equal", () => Keep(Ok == OkAgain))
                    .Zero("different", () => Keep(Ok == Err))
                    .Zero("Result<Unit, E>, equal", () => Keep(UnitOk == UnitOkAgain)),
                Member("Result<T, E>.op_Inequality(Result<T, E>, Result<T, E>)")
                    .Zero("equal", () => Keep(Err != ErrAgain))
                    .Zero("different", () => Keep(Ok != Err))
                    .Zero("Result<Unit, E>, equal", () => Keep(UnitOk != UnitOkAgain)),
                Member("ResultExtensions.Deconstruct(Result<T, E>, out bool, out T, out E)")
                    .Zero("success", () => { var (isSuccess, value, _) = Ok; Keep(isSuccess); Keep(value); })
                    .Zero("failure", () => { var (isSuccess, _, error) = Err; Keep(isSuccess); Keep(error); }),
                Member("Result<T, E>.ToString()")
                    .Bytes(72, "success", () => Keep(Ok.ToString())).Note(PrintedBoxedText)
                    .Bytes(48, "failure", () => Keep(Err.ToString())).Note(PrintedText),
                Member("Unit.Value")
                    .Zero("read", () => Keep(Unit.Value)),
                Member("Unit.Equals(object)")
                    .Zero("a boxed Unit", () => Keep(Unit.Value.Equals(BoxedUnit)))
                    .Zero("another type", () => Keep(Unit.Value.Equals(NotAResult)))
                    .Zero("null", () => Keep(Unit.Value.Equals((object)null))),
                Member("Unit.GetHashCode()")
                    .Zero("a Unit", () => Keep(Unit.Value.GetHashCode())),
                Member("Unit.op_Equality(Unit, Unit)")
                    .Zero("two Units", () => Keep(Unit.Value == OtherUnit)),
                Member("Unit.op_Inequality(Unit, Unit)")
                    .Zero("two Units", () => Keep(Unit.Value != OtherUnit)),
                Member("Unit.ToString()")
                    .Zero("a Unit", () => Keep(Unit.Value.ToString())));
        }

        [Test]
        public void Factories_Allocation()
        {
            Check(Sections.Sync,
                Member("Result.SuccessIf(bool, T, E)")
                    .Zero("true", () => Keep(Result.SuccessIf(true, 1, "e1")))
                    .Zero("false", () => Keep(Result.SuccessIf(false, 1, "e1"))),
                Member("Result.SuccessIf(Func<bool>, T, E)")
                    .Zero("true", () => Keep(Result.SuccessIf(() => true, 1, "e1")))
                    .Zero("false", () => Keep(Result.SuccessIf(() => false, 1, "e1"))),
                Member("Result.FailureIf(bool, T, E)")
                    .Zero("true", () => Keep(Result.FailureIf(true, 1, "e1")))
                    .Zero("false", () => Keep(Result.FailureIf(false, 1, "e1"))),
                Member("Result.FailureIf(Func<bool>, T, E)")
                    .Zero("true", () => Keep(Result.FailureIf(() => true, 1, "e1")))
                    .Zero("false", () => Keep(Result.FailureIf(() => false, 1, "e1"))),
                Member("Result.Of(Func<T>, Func<Exception, E>)")
                    .Zero("the function returns", () => Keep(Result.Of(() => 1, e => e.Message)))
                    .NotMeasured("the function throws", Throws),
                Member("Result.Of(Func<T>, Func<Exception, E>, CatchPolicy)")
                    .Zero("the function returns", () => Keep(Result.Of(() => 1, e => e.Message, CatchPolicy.PropagateCancellation)))
                    .NotMeasured("the function throws", Throws));
        }

        [Test]
        public void Combine_Allocation()
        {
            Check(Sections.Sync,
                Member("Result.Combine(Result<T1, E>, Result<T2, E>)")
                    .Zero("all success", () => Keep(Result.Combine(Ok, Ok)))
                    .Zero("a failure", () => Keep(Result.Combine(Ok, Err))),
                Member("Result.Combine(Result<T1, E>, Result<T2, E>, Result<T3, E>)")
                    .Zero("all success", () => Keep(Result.Combine(Ok, Ok, Ok)))
                    .Zero("a failure", () => Keep(Result.Combine(Ok, Ok, Err))),
                Member("Result.Combine(Result<T1, E>, Result<T2, E>, Result<T3, E>, Result<T4, E>)")
                    .Zero("all success", () => Keep(Result.Combine(Ok, Ok, Ok, Ok)))
                    .Zero("a failure", () => Keep(Result.Combine(Ok, Ok, Ok, Err))),
                Member("Result.Combine(Result<T1, E>, Result<T2, E>, Result<T3, E>, Result<T4, E>, Result<T5, E>)")
                    .Zero("all success", () => Keep(Result.Combine(Ok, Ok, Ok, Ok, Ok)))
                    .Zero("a failure", () => Keep(Result.Combine(Ok, Ok, Ok, Ok, Err))),
                Member("Result.Combine(Result<Unit, E>[])")
                    .Zero("all success, an existing array", () => Keep(Result.Combine(UnitOks)))
                    .Zero("a failure, an existing array", () => Keep(Result.Combine(UnitOksAndAnErr)))
                    .Bytes(120, "all success, six arguments", () => Keep(Result.Combine(UnitOk, UnitOk, UnitOk, UnitOk, UnitOk, UnitOk))).Note("six arguments: the compiler allocates the params array at the call"),
                Member("Result.Combine(IReadOnlyList<Result<T, E>>)")
                    .Zero("all success, a List<T>", () => Keep(Result.Combine(UnitOkList)))
                    .Zero("a failure, a List<T>", () => Keep(Result.Combine(UnitOkAndAnErrList)))
                    .Zero("Result<int, E>, all success, a List<T>", () => Keep(Result.Combine(OkList))));
        }

        [Test]
        public void CombineValues_Allocation()
        {
            Check(Sections.Sync,
                Member("Result.CombineValues(Result<T1, E>, Result<T2, E>)")
                    .Zero("all success", () => Keep(Result.CombineValues(Ok, Ok)))
                    .Zero("a failure", () => Keep(Result.CombineValues(Ok, Err))),
                Member("Result.CombineValues(Result<T1, E>, Result<T2, E>, Result<T3, E>)")
                    .Zero("all success", () => Keep(Result.CombineValues(Ok, Ok, Ok)))
                    .Zero("a failure", () => Keep(Result.CombineValues(Ok, Ok, Err))),
                Member("Result.CombineValues(Result<T1, E>, Result<T2, E>, Result<T3, E>, Result<T4, E>)")
                    .Zero("all success", () => Keep(Result.CombineValues(Ok, Ok, Ok, Ok)))
                    .Zero("a failure", () => Keep(Result.CombineValues(Ok, Ok, Ok, Err))),
                Member("Result.CombineValues(Result<T1, E>, Result<T2, E>, Result<T3, E>, Result<T4, E>, Result<T5, E>)")
                    .Zero("all success", () => Keep(Result.CombineValues(Ok, Ok, Ok, Ok, Ok)))
                    .Zero("a failure", () => Keep(Result.CombineValues(Ok, Ok, Ok, Ok, Err))),
                Member("Result.CombineValues(Result<T, E>[])")
                    .Bytes(40, "all success, an existing array", () => Keep(Result.CombineValues(Oks))).Note("the array of the values, which the signature requires (#100)")
                    .Zero("a failure, an existing array", () => Keep(Result.CombineValues(OksAndAnErr)))
                    .Zero("empty, an existing array", () => Keep(Result.CombineValues(NoResults))),
                Member("Result.CombineValues(IReadOnlyList<Result<T, E>>)")
                    .Bytes(40, "all success, a List<T>", () => Keep(Result.CombineValues(OkList))).Note("the array of the values, which the signature requires (#100)")
                    .Zero("a failure, a List<T>", () => Keep(Result.CombineValues(OkAndAnErrList)))
                    .Zero("empty, a List<T>", () => Keep(Result.CombineValues(NoResultList))));
        }

        [Test]
        public void Map_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Map(Result<TOriginal, E>, Func<TOriginal, TNew>)")
                    .Zero("success", () => Keep(Ok.Map(x => x + 1)))
                    .Zero("failure", () => Keep(Err.Map(x => x + 1))));
        }

        [Test]
        public void MapSafe_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.MapSafe(Result<TOriginal, E>, Func<TOriginal, TNew>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Ok.MapSafe(x => x + 1, e => e.Message)))
                    .Zero("failure", () => Keep(Err.MapSafe(x => x + 1, e => e.Message)))
                    .NotMeasured("the selector throws", Throws),
                Member("ResultExtensions.MapSafe(Result<TOriginal, E>, Func<TOriginal, TNew>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Ok.MapSafe(x => x + 1, e => e.Message, CatchPolicy.PropagateCancellation)))
                    .Zero("failure", () => Keep(Err.MapSafe(x => x + 1, e => e.Message, CatchPolicy.PropagateCancellation)))
                    .NotMeasured("the selector throws", Throws));
        }

        [Test]
        public void MapError_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.MapError(Result<T, E1>, Func<E1, E2>)")
                    .Zero("success", () => Keep(Ok.MapError(e => e.Length)))
                    .Zero("failure", () => Keep(Err.MapError(e => e.Length))));
        }

        [Test]
        public void Bind_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Bind(Result<TOriginal, E>, Func<TOriginal, Result<TNew, E>>)")
                    .Zero("success", () => Keep(Ok.Bind(x => Result<int, string>.Success(x + 1))))
                    .Zero("failure", () => Keep(Err.Bind(x => Result<int, string>.Success(x + 1)))));
        }

        [Test]
        public void BindSafe_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.BindSafe(Result<TOriginal, E>, Func<TOriginal, Result<TNew, E>>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Ok.BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message)))
                    .Zero("failure", () => Keep(Err.BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message)))
                    .NotMeasured("the binder throws", Throws),
                Member("ResultExtensions.BindSafe(Result<TOriginal, E>, Func<TOriginal, Result<TNew, E>>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Ok.BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message, CatchPolicy.PropagateCancellation)))
                    .Zero("failure", () => Keep(Err.BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message, CatchPolicy.PropagateCancellation)))
                    .NotMeasured("the binder throws", Throws));
        }

        [Test]
        public void Tap_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Tap(Result<T, E>, Action)")
                    .Zero("success", () => Keep(Ok.Tap(() => { })))
                    .Zero("failure", () => Keep(Err.Tap(() => { }))),
                Member("ResultExtensions.Tap(Result<T, E>, Action<T>)")
                    .Zero("success", () => Keep(Ok.Tap(x => Keep(x))))
                    .Zero("failure", () => Keep(Err.Tap(x => Keep(x)))));
        }

        [Test]
        public void TapError_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.TapError(Result<T, E>, Action<E>)")
                    .Zero("success", () => Keep(Ok.TapError(e => Keep(e))))
                    .Zero("failure", () => Keep(Err.TapError(e => Keep(e)))));
        }

        [Test]
        public void TapSafe_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.TapSafe(Result<T, E>, Action, Func<Exception, E>)")
                    .Zero("success", () => Keep(Ok.TapSafe(() => { }, e => e.Message)))
                    .Zero("failure", () => Keep(Err.TapSafe(() => { }, e => e.Message)))
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Result<T, E>, Action<T>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Ok.TapSafe(x => Keep(x), e => e.Message)))
                    .Zero("failure", () => Keep(Err.TapSafe(x => Keep(x), e => e.Message)))
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Result<T, E>, Action, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Ok.TapSafe(() => { }, e => e.Message, CatchPolicy.PropagateCancellation)))
                    .Zero("failure", () => Keep(Err.TapSafe(() => { }, e => e.Message, CatchPolicy.PropagateCancellation)))
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Result<T, E>, Action<T>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Ok.TapSafe(x => Keep(x), e => e.Message, CatchPolicy.PropagateCancellation)))
                    .Zero("failure", () => Keep(Err.TapSafe(x => Keep(x), e => e.Message, CatchPolicy.PropagateCancellation)))
                    .NotMeasured("the action throws", Throws));
        }

        [Test]
        public void Ensure_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Ensure(Result<T, E>, Func<T, bool>, E)")
                    .Zero("success, the predicate holds", () => Keep(Ok.Ensure(x => x > 0, "e2")))
                    .Zero("success, the predicate fails", () => Keep(Ok.Ensure(x => x < 0, "e2")))
                    .Zero("failure", () => Keep(Err.Ensure(x => x > 0, "e2"))));
        }

        [Test]
        public void EnsureWith_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.EnsureWith(Result<T, E>, Func<T, bool>, Func<T, E>)")
                    .Zero("success, the predicate holds", () => Keep(Ok.EnsureWith(x => x > 0, x => "e2")))
                    .Zero("success, the predicate fails", () => Keep(Ok.EnsureWith(x => x < 0, x => "e2")))
                    .Zero("failure", () => Keep(Err.EnsureWith(x => x > 0, x => "e2"))));
        }

        [Test]
        public void Check_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Check(Result<T, E>, Func<T, Result<K, E>>)")
                    .Zero("success, the binder succeeds", () => Keep(Ok.Check(x => Result<long, string>.Success(x + 1L))))
                    .Zero("success, the binder fails", () => Keep(Ok.Check(x => Result<long, string>.Failure("e2"))))
                    .Zero("failure", () => Keep(Err.Check(x => Result<long, string>.Success(x + 1L)))));
        }

        [Test]
        public void Match_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Match(Result<T, E>, Func<T, TResult>, Func<E, TResult>)")
                    .Zero("success", () => Keep(Ok.Match(x => x, e => -1)))
                    .Zero("failure", () => Keep(Err.Match(x => x, e => -1))));
        }

        [Test]
        public void Finally_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Finally(Result<T, E>, Func<Result<T, E>, TOut>)")
                    .Zero("success", () => Keep(Ok.Finally(r => r.IsSuccess)))
                    .Zero("failure", () => Keep(Err.Finally(r => r.IsSuccess))));
        }

        [Test]
        public void Or_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Or(Result<T, E>, Result<T, E>)")
                    .Zero("success", () => Keep(Ok.Or(Err)))
                    .Zero("failure", () => Keep(Err.Or(Ok))));
        }

        [Test]
        public void OrElse_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.OrElse(Result<T, E>, Func<Result<T, E>>)")
                    .Zero("success", () => Keep(Ok.OrElse(() => OkAgain)))
                    .Zero("failure", () => Keep(Err.OrElse(() => OkAgain))));
        }

        [Test]
        public void GetValueOrDefault_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.GetValueOrDefault(Result<T, E>, T)")
                    .Zero("success", () => Keep(Ok.GetValueOrDefault(5)))
                    .Zero("failure", () => Keep(Err.GetValueOrDefault(5))));
        }

        [Test]
        public void TryGet_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.TryGetValue(Result<T, E>, out T)")
                    .Zero("success", () => Keep(Ok.TryGetValue(out _)))
                    .Zero("failure", () => Keep(Err.TryGetValue(out _))),
                Member("ResultExtensions.TryGetError(Result<T, E>, out E)")
                    .Zero("success", () => Keep(Ok.TryGetError(out _)))
                    .Zero("failure", () => Keep(Err.TryGetError(out _))));
        }

        // ---- the state-passing overloads (#81): a reference state and a ValueTuple state, nothing captured --------

        [Test]
        public void MapState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Map(Result<TOriginal, E>, TState, Func<TOriginal, TState, TNew>)")
                    .Zero("success, a reference state", () => Keep(Ok.Map(RefState, (x, s) => x + s.Bonus)))
                    .Zero("success, a ValueTuple state", () => Keep(Ok.Map(TupleState, (x, s) => x + s.Bonus)))
                    .Zero("failure, a reference state", () => Keep(Err.Map(RefState, (x, s) => x + s.Bonus))));
        }

        [Test]
        public void BindState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Bind(Result<TOriginal, E>, TState, Func<TOriginal, TState, Result<TNew, E>>)")
                    .Zero("success, a reference state", () => Keep(Ok.Bind(RefState, (x, s) => Result<int, string>.Success(x + s.Bonus))))
                    .Zero("success, a ValueTuple state", () => Keep(Ok.Bind(TupleState, (x, s) => Result<int, string>.Success(x + s.Bonus))))
                    .Zero("failure, a reference state", () => Keep(Err.Bind(RefState, (x, s) => Result<int, string>.Success(x + s.Bonus)))));
        }

        [Test]
        public void TapState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Tap(Result<T, E>, TState, Action<T, TState>)")
                    .Zero("success, a reference state", () => Keep(Ok.Tap(RefState, (x, s) => Keep(x + s.Bonus))))
                    .Zero("success, a ValueTuple state", () => Keep(Ok.Tap(TupleState, (x, s) => Keep(x + s.Bonus))))
                    .Zero("failure, a reference state", () => Keep(Err.Tap(RefState, (x, s) => Keep(x + s.Bonus)))));
        }

        [Test]
        public void EnsureState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Ensure(Result<T, E>, TState, Func<T, TState, bool>, E)")
                    .Zero("success, the predicate holds, a reference state", () => Keep(Ok.Ensure(RefState, (x, s) => x < s.Bonus, "e2")))
                    .Zero("success, the predicate fails, a ValueTuple state", () => Keep(Ok.Ensure(TupleState, (x, s) => x > s.Bonus, "e2")))
                    .Zero("failure, a reference state", () => Keep(Err.Ensure(RefState, (x, s) => x < s.Bonus, "e2"))));
        }

        [Test]
        public void MatchState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Match(Result<T, E>, TState, Func<T, TState, TResult>, Func<E, TState, TResult>)")
                    .Zero("success, a reference state", () => Keep(Ok.Match(RefState, (x, s) => x + s.Bonus, (e, s) => -s.Bonus)))
                    .Zero("success, a ValueTuple state", () => Keep(Ok.Match(TupleState, (x, s) => x + s.Bonus, (e, s) => -s.Bonus)))
                    .Zero("failure, a reference state", () => Keep(Err.Match(RefState, (x, s) => x + s.Bonus, (e, s) => -s.Bonus))));
        }

        [Test]
        public void MapErrorState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.MapError(Result<T, E1>, TState, Func<E1, TState, E2>)")
                    .Zero("success, a reference state", () => Keep(Ok.MapError(RefState, (e, s) => e.Length + s.Bonus)))
                    .Zero("failure, a reference state", () => Keep(Err.MapError(RefState, (e, s) => e.Length + s.Bonus)))
                    .Zero("failure, a ValueTuple state", () => Keep(Err.MapError(TupleState, (e, s) => e.Length + s.Bonus))));
        }

        [Test]
        public void OrElseState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.OrElse(Result<T, E>, TState, Func<TState, Result<T, E>>)")
                    .Zero("success, a reference state", () => Keep(Ok.OrElse(RefState, s => Result<int, string>.Success(s.Bonus))))
                    .Zero("failure, a reference state", () => Keep(Err.OrElse(RefState, s => Result<int, string>.Success(s.Bonus))))
                    .Zero("failure, a ValueTuple state", () => Keep(Err.OrElse(TupleState, s => Result<int, string>.Success(s.Bonus)))));
        }

        [Test]
        public void FinallyState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Finally(Result<T, E>, TState, Func<Result<T, E>, TState, TOut>)")
                    .Zero("success, a reference state", () => Keep(Ok.Finally(RefState, (r, s) => r.IsSuccess ? s.Bonus : -s.Bonus)))
                    .Zero("success, a ValueTuple state", () => Keep(Ok.Finally(TupleState, (r, s) => r.IsSuccess ? s.Bonus : -s.Bonus)))
                    .Zero("failure, a reference state", () => Keep(Err.Finally(RefState, (r, s) => r.IsSuccess ? s.Bonus : -s.Bonus))));
        }

        [Test]
        public void TapErrorState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.TapError(Result<T, E>, TState, Action<E, TState>)")
                    .Zero("success, a reference state", () => Keep(Ok.TapError(RefState, (e, s) => Keep(e.Length + s.Bonus))))
                    .Zero("failure, a reference state", () => Keep(Err.TapError(RefState, (e, s) => Keep(e.Length + s.Bonus))))
                    .Zero("failure, a ValueTuple state", () => Keep(Err.TapError(TupleState, (e, s) => Keep(e.Length + s.Bonus)))));
        }

        [Test]
        public void CheckState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.Check(Result<T, E>, TState, Func<T, TState, Result<K, E>>)")
                    .Zero("success, the binder succeeds, a reference state", () => Keep(Ok.Check(RefState, (x, s) => Result<long, string>.Success(x + (long)s.Bonus))))
                    .Zero("success, the binder fails, a ValueTuple state", () => Keep(Ok.Check(TupleState, (x, s) => Result<long, string>.Failure(s.Label))))
                    .Zero("failure, a reference state", () => Keep(Err.Check(RefState, (x, s) => Result<long, string>.Success(x + (long)s.Bonus)))));
        }

        [Test]
        public void EnsureWithState_Allocation()
        {
            Check(Sections.Sync,
                Member("ResultExtensions.EnsureWith(Result<T, E>, TState, Func<T, TState, bool>, Func<T, TState, E>)")
                    .Zero("success, the predicate holds, a reference state", () => Keep(Ok.EnsureWith(RefState, (x, s) => x < s.Bonus, (x, s) => "e2")))
                    .Zero("success, the predicate fails, a ValueTuple state", () => Keep(Ok.EnsureWith(TupleState, (x, s) => x > s.Bonus, (x, s) => s.Label)))
                    .Zero("failure, a reference state", () => Keep(Err.EnsureWith(RefState, (x, s) => x < s.Bonus, (x, s) => "e2"))));
        }
    }
}
