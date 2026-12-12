// Generated from PendingUniTaskAllocationTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Allocation.AwaitableAllocationInputs;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The pending path (#72, scope 3): one overload per family, called on a task that is still pending and
    /// completed afterwards. The library then has to suspend, so it allocates: the number is today's cost of
    /// that, recorded as a baseline and not expected to be zero. .NET only, where bytes are exact. Each number
    /// includes the manual source the test makes for the pending task; the "input" rows show that part alone.
    /// </summary>
    [Category("DotnetOnly")]
    public sealed class PendingAwaitableAllocationTests : AllocationFixture
    {
        [Test]
        public void Inputs_Awaitable_PendingInput_Allocation()
        {
            Check(Sections.AwaitablePending,
                Member("(input: a pending Awaitable<Result<int, string>>)")
                    .Pending(104, "created, completed and read", () => { var task = Pend<Result<int, string>>(); Complete(Ok); Keep(Done(task)); }).OnDouble(144),
                Member("(input: a pending Awaitable<Maybe<int>>)")
                    .Pending(96, "created, completed and read", () => { var task = Pend<Maybe<int>>(); Complete(Some); Keep(Done(task)); }).OnDouble(136),
                Member("(input: a pending Awaitable<int>)")
                    .Pending(96, "created, completed and read", () => { var task = Pend<int>(); Complete(1); Keep(Done(task)); }).OnDouble(136),
                Member("(input: a pending Awaitable<bool>)")
                    .Pending(96, "created, completed and read", () => { var task = Pend<bool>(); Complete(true); Keep(Done(task)); }).OnDouble(136),
                Member("(input: a pending Awaitable<IEnumerable<int>>)")
                    .Pending(96, "created, completed and read", () => { var task = Pend<IEnumerable<int>>(); Complete(NumberSequence); Keep(Done(task)); }).OnDouble(136));
        }

        [Test]
        public void ResultFamilies_Awaitable_PendingInput_Allocation()
        {
            Check(Sections.AwaitablePending,
                Member("ResultExtensions.Map(Awaitable<Result<TOriginal, E>>, Func<TOriginal, TNew>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().Map(x => x + 1); Complete(Ok); Keep(Done(task)); }).OnDouble(360),
                Member("ResultExtensions.MapSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, TNew>, Func<Exception, E>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().MapSafe(x => x + 1, e => e.Message); Complete(Ok); Keep(Done(task)); }).OnDouble(368),
                Member("ResultExtensions.MapError(Awaitable<Result<T, E1>>, Func<E1, E2>)")
                    .Pending(104, "a pending receiver, then failure", () => { var task = Pend<Result<int, string>>().MapError(e => e.Length); Complete(Err); Keep(Done(task)); }).OnDouble(360),
                Member("ResultExtensions.Bind(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Result<TNew, E>>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().Bind(x => Result<int, string>.Success(x + 1)); Complete(Ok); Keep(Done(task)); }).OnDouble(360),
                Member("ResultExtensions.BindSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Result<TNew, E>>, Func<Exception, E>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message); Complete(Ok); Keep(Done(task)); }).OnDouble(368),
                Member("ResultExtensions.Tap(Awaitable<Result<T, E>>, Action<T>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().Tap(x => Keep(x)); Complete(Ok); Keep(Done(task)); }).OnDouble(360),
                Member("ResultExtensions.TapError(Awaitable<Result<T, E>>, Action<E>)")
                    .Pending(104, "a pending receiver, then failure", () => { var task = Pend<Result<int, string>>().TapError(e => Keep(e)); Complete(Err); Keep(Done(task)); }).OnDouble(360),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Action<T>, Func<Exception, E>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().TapSafe(x => Keep(x), e => e.Message); Complete(Ok); Keep(Done(task)); }).OnDouble(368),
                Member("ResultExtensions.Ensure(Awaitable<Result<T, E>>, Func<T, bool>, E)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().Ensure(x => x > 0, "e2"); Complete(Ok); Keep(Done(task)); }).OnDouble(368),
                Member("ResultExtensions.EnsureWith(Awaitable<Result<T, E>>, Func<T, bool>, Func<T, E>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().EnsureWith(x => x > 0, x => "e2"); Complete(Ok); Keep(Done(task)); }).OnDouble(368),
                Member("ResultExtensions.Check(Awaitable<Result<T, E>>, Func<T, Result<K, E>>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().Check(x => Result<long, string>.Success(x + 1L)); Complete(Ok); Keep(Done(task)); }).OnDouble(360),
                Member("ResultExtensions.Match(Awaitable<Result<T, E>>, Func<T, TResult>, Func<E, TResult>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().Match(x => x, e => -1); Complete(Ok); Keep(Done(task)); }).OnDouble(360),
                Member("ResultExtensions.Finally(Awaitable<Result<T, E>>, Func<Result<T, E>, TOut>)")
                    .Pending(104, "a pending receiver, then success", () => { var task = Pend<Result<int, string>>().Finally(r => r.IsSuccess); Complete(Ok); Keep(Done(task)); }).OnDouble(352),
                Member("ResultExtensions.Or(Awaitable<Result<T, E>>, Result<T, E>)")
                    .Pending(104, "a pending receiver, then failure", () => { var task = Pend<Result<int, string>>().Or(OkAgain); Complete(Err); Keep(Done(task)); }).OnDouble(368),
                Member("ResultExtensions.OrElse(Awaitable<Result<T, E>>, Func<Result<T, E>>)")
                    .Pending(104, "a pending receiver, then failure", () => { var task = Pend<Result<int, string>>().OrElse(() => OkAgain); Complete(Err); Keep(Done(task)); }).OnDouble(360),
                Member("Result.Combine(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>)")
                    .Pending(104, "a pending first task, then success", () => { var task = Result.Combine(Pend<Result<int, string>>(), Completed(UnitOk)); Complete(Ok); Keep(Done(task)); }).OnDouble(456),
                Member("Result.CombineValues(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>)")
                    .Pending(104, "a pending first task, then success", () => { var task = Result.CombineValues(Pend<Result<int, string>>(), Completed(UnitOk)); Complete(Ok); Keep(Done(task)); }).OnDouble(480),
                Member("Result.SuccessIf(Func<Awaitable<bool>>, T, E)")
                    .Pending(96, "a pending condition, then true", () => { var task = Result.SuccessIf(() => Pend<bool>(), 1, "e1"); Complete(true); Keep(Done(task)); }).OnDouble(352),
                Member("Result.FailureIf(Func<Awaitable<bool>>, T, E)")
                    .Pending(96, "a pending condition, then true", () => { var task = Result.FailureIf(() => Pend<bool>(), 1, "e1"); Complete(true); Keep(Done(task)); }).OnDouble(352),
                Member("Result.Of(Func<Awaitable<T>>, Func<Exception, E>)")
                    .Pending(96, "a pending function, then a value", () => { var task = Result.Of(() => Pend<int>(), e => e.Message); Complete(1); Keep(Done(task)); }).OnDouble(352));
        }

        [Test]
        public void MaybeFamilies_Awaitable_PendingInput_Allocation()
        {
            Check(Sections.AwaitablePending,
                Member("MaybeExtensions.Map(Awaitable<Maybe<T>>, Func<T, TNew>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().Map(x => x + 1); Complete(Some); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeExtensions.Bind(Awaitable<Maybe<T>>, Func<T, Maybe<TNew>>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().Bind(x => Maybe<int>.From(x + 1)); Complete(Some); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeExtensions.Tap(Awaitable<Maybe<T>>, Action<T>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().Tap(x => Keep(x)); Complete(Some); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeExtensions.Match(Awaitable<Maybe<T>>, Func<T, TResult>, Func<TResult>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().Match(x => x, () => -1); Complete(Some); Keep(Done(task)); }).OnDouble(352),
                Member("MaybeExtensions.Finally(Awaitable<Maybe<T>>, Action<Maybe<T>>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().Finally(m => Keep(m.HasValue)); Complete(Some); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeExtensions.OrElse(Awaitable<Maybe<T>>, Func<Maybe<T>>)")
                    .Pending(96, "a pending receiver, then none", () => { var task = Pend<Maybe<int>>().OrElse(() => SomeAgain); Complete(None); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeExtensions.ToResult(Awaitable<Maybe<T>>, E)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().ToResult("e1"); Complete(Some); Keep(Done(task)); }).OnDouble(352),
                Member("MaybeSelectExtensions.Select(Awaitable<Maybe<T>>, Func<T, TResult>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().Select(x => x + 1); Complete(Some); Keep(Done(task)); }).OnDouble(552),
                Member("MaybeSelectManyExtensions.SelectMany(Awaitable<Maybe<T>>, Func<T, Maybe<TIntermediate>>, Func<T, TIntermediate, TResult>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().SelectMany(x => SomeAgain, (x, y) => x + y); Complete(Some); Keep(Done(task)); }).OnDouble(352),
                Member("MaybeWhereExtensions.Where(Awaitable<Maybe<T>>, Func<T, bool>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().Where(x => x > 0); Complete(Some); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeAliveExtensions.WhereAlive(Awaitable<Maybe<T>>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().WhereAlive(); Complete(Some); Keep(Done(task)); }).OnDouble(336),
                Member("MaybeUtilExtensions.Execute(Awaitable<Maybe<T>>, Action<T>)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().Execute(x => Keep(x)); Complete(Some); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeUtilExtensions.ExecuteNoValue(Awaitable<Maybe<T>>, Action)")
                    .Pending(96, "a pending receiver, then none", () => { var task = Pend<Maybe<int>>().ExecuteNoValue(() => { }); Complete(None); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeUtilExtensions.Or(Awaitable<Maybe<T>>, Maybe<T>)")
                    .Pending(96, "a pending receiver, then none", () => { var task = Pend<Maybe<int>>().Or(SomeAgain); Complete(None); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeUtilExtensions.GetValueOrDefault(Awaitable<Maybe<T>>, T)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().GetValueOrDefault(7); Complete(Some); Keep(Done(task)); }).OnDouble(336),
                Member("MaybeUtilExtensions.GetValueOrThrow(Awaitable<Maybe<T>>, Exception)")
                    .Pending(96, "a pending receiver, then a value", () => { var task = Pend<Maybe<int>>().GetValueOrThrow(Missing); Complete(Some); Keep(Done(task)); }).OnDouble(344),
                Member("MaybeDictionaryExtensions.TryFind(Awaitable<IDictionary<TKey, TValue>>, TKey)")
                    .Pending(96, "a pending receiver, then a dictionary with the key", () => { var task = Pend<IDictionary<int, int>>().TryFind(1); Complete(Lookup); Keep(Done(task)); }).OnDouble(336),
                Member("MaybeEnumerableExtensions.TryFirst(Awaitable<IEnumerable<T>>)")
                    .Pending(128, "a pending receiver, then an array", () => { var task = Pend<IEnumerable<int>>().TryFirst(); Complete(NumberSequence); Keep(Done(task)); }).OnDouble(368),
                Member("MaybeEnumerableExtensions.TryLast(Awaitable<IEnumerable<T>>)")
                    .Pending(128, "a pending receiver, then an array", () => { var task = Pend<IEnumerable<int>>().TryLast(); Complete(NumberSequence); Keep(Done(task)); }).OnDouble(368),
                Member("MaybeEnumerableExtensions.Choose(Awaitable<IEnumerable<Maybe<T>>>)")
                    .Pending(200, "a pending receiver, then an array with two values", () => { var task = Pend<IEnumerable<Maybe<int>>>().Choose(); Complete(MaybeSequence); Keep(Done(task)); }).OnDouble(440));
        }
    }
}
#endif
