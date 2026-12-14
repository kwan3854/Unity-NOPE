// Generated from ResultUniTaskAllocationTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_AWAITABLE
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using static NOPE.Tests.Suite.Allocation.AwaitableAllocationInputs;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The asynchronous API of Result on inputs that are already completed: every task the call receives is
    /// completed and every callback returns a completed task, so the call completes synchronously and whatever
    /// is allocated, the library allocated it (AllocationFixture explains a case; OnDouble is the number of
    /// the Awaitable flavor on .NET, where the Awaitable double allocates every Awaitable).
    /// </summary>
    public sealed class ResultAwaitableAllocationTests : AllocationFixture
    {
        [Test]
        public void Inputs_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("(input: a completed Awaitable<Result<int, string>>)")
                    .Zero("created and read", () => Keep(Done(Completed(Ok)))).OnDouble(88),
                Member("(input: a completed Awaitable<int>)")
                    .Zero("created and read", () => Keep(Done(Completed(1)))).OnDouble(80),
                Member("(input: a completed Awaitable<bool>)")
                    .Zero("created and read", () => Keep(Done(Completed(true)))).OnDouble(80),
                Member("(input: an array of three completed Awaitable<Result<int, string>>)")
                    .Zero("created and read", () =>
                    {
                        var tasks = CompletedArray(Ok, Ok, Ok);
                        Keep(Done(tasks[0]));
                        Keep(Done(tasks[1]));
                        Keep(Done(tasks[2]));
                    }).OnDouble(264));
        }

        [Test]
        public void Factories_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("Result.SuccessIf(Func<Awaitable<bool>>, T, E)")
                    .Zero("true", () => Keep(Done(Result.SuccessIf(() => Completed(true), 1, "e1")))).OnDouble(168).AllocatesOnDebug()
                    .Zero("false", () => Keep(Done(Result.SuccessIf(() => Completed(false), 1, "e1")))).OnDouble(168).AllocatesOnDebug(),
                Member("Result.FailureIf(Func<Awaitable<bool>>, T, E)")
                    .Zero("true", () => Keep(Done(Result.FailureIf(() => Completed(true), 1, "e1")))).OnDouble(168).AllocatesOnDebug()
                    .Zero("false", () => Keep(Done(Result.FailureIf(() => Completed(false), 1, "e1")))).OnDouble(168).AllocatesOnDebug(),
                Member("Result.Of(Func<Awaitable<T>>, Func<Exception, E>)")
                    .Zero("the function returns", () => Keep(Done(Result.Of(() => Completed(1), e => e.Message)))).OnDouble(168).AllocatesOnDebug()
                    .NotMeasured("the function throws", Throws),
                Member("Result.Of(Func<Awaitable<T>>, Func<Exception, E>, CatchPolicy)")
                    .Zero("the function returns", () => Keep(Done(Result.Of(() => Completed(1), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(168).AllocatesOnDebug()
                    .NotMeasured("the function throws", Throws));
        }

        [Test]
        public void Combine_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("Result.Combine(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>)")
                    .Zero("all success", () => Keep(Done(Result.Combine(Completed(Ok), Completed(Ok))))).OnDouble(264).AllocatesOnDebug()
                    .Zero("a failure", () => Keep(Done(Result.Combine(Completed(Ok), Completed(Err))))).OnDouble(264).AllocatesOnDebug(),
                Member("Result.Combine(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>, Awaitable<Result<T3, E>>)")
                    .Zero("all success", () => Keep(Done(Result.Combine(Completed(Ok), Completed(Ok), Completed(Ok))))).OnDouble(352).AllocatesOnDebug()
                    .Zero("a failure", () => Keep(Done(Result.Combine(Completed(Ok), Completed(Ok), Completed(Err))))).OnDouble(352).AllocatesOnDebug(),
                Member("Result.Combine(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>, Awaitable<Result<T3, E>>, Awaitable<Result<T4, E>>)")
                    .Zero("all success", () => Keep(Done(Result.Combine(Completed(Ok), Completed(Ok), Completed(Ok), Completed(Ok))))).OnDouble(440).AllocatesOnDebug()
                    .Zero("a failure", () => Keep(Done(Result.Combine(Completed(Ok), Completed(Ok), Completed(Ok), Completed(Err))))).OnDouble(440).AllocatesOnDebug(),
                Member("Result.Combine(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>, Awaitable<Result<T3, E>>, Awaitable<Result<T4, E>>, Awaitable<Result<T5, E>>)")
                    .Zero("all success", () => Keep(Done(Result.Combine(Completed(Ok), Completed(Ok), Completed(Ok), Completed(Ok), Completed(Ok))))).OnDouble(528).AllocatesOnDebug()
                    .Zero("a failure", () => Keep(Done(Result.Combine(Completed(Ok), Completed(Ok), Completed(Ok), Completed(Ok), Completed(Err))))).OnDouble(528).AllocatesOnDebug(),
                Member("Result.Combine(Awaitable<Result<Unit, E>>[])")
                    .Zero("all success, an existing array", () => Keep(Done(Result.Combine(CompletedArray(UnitOk, UnitOk, UnitOk))))).OnDouble(352).AllocatesOnDebug()
                    .Zero("a failure, an existing array", () => Keep(Done(Result.Combine(CompletedArray(UnitOk, UnitErr, UnitOk))))).OnDouble(352).AllocatesOnDebug()
                    .DiffersWithPooling(On.Unity, NotAwaited));
        }

        [Test]
        public void CombineValues_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("Result.CombineValues(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>)")
                    .Zero("all success", () => Keep(Done(Result.CombineValues(Completed(Ok), Completed(Ok))))).OnDouble(272).AllocatesOnDebug()
                    .Zero("a failure", () => Keep(Done(Result.CombineValues(Completed(Ok), Completed(Err))))).OnDouble(272).AllocatesOnDebug(),
                Member("Result.CombineValues(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>, Awaitable<Result<T3, E>>)")
                    .Zero("all success", () => Keep(Done(Result.CombineValues(Completed(Ok), Completed(Ok), Completed(Ok))))).OnDouble(368).AllocatesOnDebug()
                    .Zero("a failure", () => Keep(Done(Result.CombineValues(Completed(Ok), Completed(Ok), Completed(Err))))).OnDouble(368).AllocatesOnDebug(),
                Member("Result.CombineValues(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>, Awaitable<Result<T3, E>>, Awaitable<Result<T4, E>>)")
                    .Zero("all success", () => Keep(Done(Result.CombineValues(Completed(Ok), Completed(Ok), Completed(Ok), Completed(Ok))))).OnDouble(456).AllocatesOnDebug()
                    .Zero("a failure", () => Keep(Done(Result.CombineValues(Completed(Ok), Completed(Ok), Completed(Ok), Completed(Err))))).OnDouble(456).AllocatesOnDebug(),
                Member("Result.CombineValues(Awaitable<Result<T1, E>>, Awaitable<Result<T2, E>>, Awaitable<Result<T3, E>>, Awaitable<Result<T4, E>>, Awaitable<Result<T5, E>>)")
                    .Zero("all success", () => Keep(Done(Result.CombineValues(Completed(Ok), Completed(Ok), Completed(Ok), Completed(Ok), Completed(Ok))))).OnDouble(552).AllocatesOnDebug()
                    .Zero("a failure", () => Keep(Done(Result.CombineValues(Completed(Ok), Completed(Ok), Completed(Ok), Completed(Ok), Completed(Err))))).OnDouble(552).AllocatesOnDebug(),
                Member("Result.CombineValues(Awaitable<Result<T, E>>[])")
                    .Bytes(40, "all success, an existing array", () => Keep(Done(Result.CombineValues(CompletedArray(Ok, Ok, Ok))))).OnDouble(400).Note(ValuesArray)
                    .Bytes(40, "a failure, an existing array", () => Keep(Done(Result.CombineValues(CompletedArray(Ok, Err, Ok))))).OnDouble(400).Note(ValuesArray)
                    .NoteWithPooling(NotAwaited));
        }

        [Test]
        public void Map_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Map(Result<TOriginal, E>, Func<TOriginal, Awaitable<TNew>>)")
                    .Zero("success", () => Keep(Done(Ok.Map(x => Completed(x + 1))))).OnDouble(168).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Map(x => Completed(x + 1))))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Map(Awaitable<Result<TOriginal, E>>, Func<TOriginal, TNew>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Map(x => x + 1)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Map(x => x + 1)))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Map(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Awaitable<TNew>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Map(x => Completed(x + 1))))).OnDouble(256).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Map(x => Completed(x + 1))))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void MapSafe_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.MapSafe(Result<TOriginal, E>, Func<TOriginal, Awaitable<TNew>>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Ok.MapSafe(x => Completed(x + 1), e => e.Message)))).OnDouble(248).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Err.MapSafe(x => Completed(x + 1), e => e.Message)))).OnDouble(88).AllocatesOnDebugWithPooling()
                    .NotMeasured("the selector throws", Throws),
                Member("ResultExtensions.MapSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, TNew>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).MapSafe(x => x + 1, e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).MapSafe(x => x + 1, e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the selector throws", Throws),
                Member("ResultExtensions.MapSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Awaitable<TNew>>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).MapSafe(x => Completed(x + 1), e => e.Message)))).OnDouble(336).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).MapSafe(x => Completed(x + 1), e => e.Message)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .NotMeasured("the selector throws", Throws),
                Member("ResultExtensions.MapSafe(Result<TOriginal, E>, Func<TOriginal, Awaitable<TNew>>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Ok.MapSafe(x => Completed(x + 1), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(248).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Err.MapSafe(x => Completed(x + 1), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(88).AllocatesOnDebugWithPooling()
                    .NotMeasured("the selector throws", Throws),
                Member("ResultExtensions.MapSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, TNew>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Completed(Ok).MapSafe(x => x + 1, e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).MapSafe(x => x + 1, e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the selector throws", Throws),
                Member("ResultExtensions.MapSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Awaitable<TNew>>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Completed(Ok).MapSafe(x => Completed(x + 1), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(336).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).MapSafe(x => Completed(x + 1), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .NotMeasured("the selector throws", Throws));
        }

        [Test]
        public void MapError_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.MapError(Result<T, E1>, Func<E1, Awaitable<E2>>)")
                    .Zero("success", () => Keep(Done(Ok.MapError(e => Completed(e.Length))))).OnDouble(88).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.MapError(e => Completed(e.Length))))).OnDouble(168).AllocatesOnDebug(),
                Member("ResultExtensions.MapError(Awaitable<Result<T, E1>>, Func<E1, E2>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).MapError(e => e.Length)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).MapError(e => e.Length)))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.MapError(Awaitable<Result<T, E1>>, Func<E1, Awaitable<E2>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).MapError(e => Completed(e.Length))))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).MapError(e => Completed(e.Length))))).OnDouble(256).AllocatesOnDebug());
        }

        [Test]
        public void Bind_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Bind(Result<TOriginal, E>, Func<TOriginal, Awaitable<Result<TNew, E>>>)")
                    .Zero("success", () => Keep(Done(Ok.Bind(x => Completed(Result<int, string>.Success(x + 1)))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Err.Bind(x => Completed(Result<int, string>.Success(x + 1)))))).OnDouble(88).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Bind(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Result<TNew, E>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Bind(x => Result<int, string>.Success(x + 1))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Bind(x => Result<int, string>.Success(x + 1))))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Bind(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Awaitable<Result<TNew, E>>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Bind(x => Completed(Result<int, string>.Success(x + 1)))))).OnDouble(264).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Bind(x => Completed(Result<int, string>.Success(x + 1)))))).OnDouble(176).AllocatesOnDebugWithPooling());
        }

        [Test]
        public void BindSafe_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.BindSafe(Result<TOriginal, E>, Func<TOriginal, Awaitable<Result<TNew, E>>>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Ok.BindSafe(x => Completed(Result<int, string>.Success(x + 1)), e => e.Message)))).OnDouble(264).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Err.BindSafe(x => Completed(Result<int, string>.Success(x + 1)), e => e.Message)))).OnDouble(88).AllocatesOnDebugWithPooling()
                    .NotMeasured("the binder throws", Throws),
                Member("ResultExtensions.BindSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Result<TNew, E>>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the binder throws", Throws),
                Member("ResultExtensions.BindSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Awaitable<Result<TNew, E>>>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).BindSafe(x => Completed(Result<int, string>.Success(x + 1)), e => e.Message)))).OnDouble(352).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).BindSafe(x => Completed(Result<int, string>.Success(x + 1)), e => e.Message)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .NotMeasured("the binder throws", Throws),
                Member("ResultExtensions.BindSafe(Result<TOriginal, E>, Func<TOriginal, Awaitable<Result<TNew, E>>>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Ok.BindSafe(x => Completed(Result<int, string>.Success(x + 1)), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(264).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Err.BindSafe(x => Completed(Result<int, string>.Success(x + 1)), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(88).AllocatesOnDebugWithPooling()
                    .NotMeasured("the binder throws", Throws),
                Member("ResultExtensions.BindSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Result<TNew, E>>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Completed(Ok).BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).BindSafe(x => Result<int, string>.Success(x + 1), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the binder throws", Throws),
                Member("ResultExtensions.BindSafe(Awaitable<Result<TOriginal, E>>, Func<TOriginal, Awaitable<Result<TNew, E>>>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Completed(Ok).BindSafe(x => Completed(Result<int, string>.Success(x + 1)), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(352).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).BindSafe(x => Completed(Result<int, string>.Success(x + 1)), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .NotMeasured("the binder throws", Throws));
        }

        [Test]
        public void Tap_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Tap(Result<T, E>, Func<Awaitable>)")
                    .Zero("success", () => Keep(Done(Ok.Tap(() => Completed())))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Tap(() => Completed())))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Tap(Result<T, E>, Func<T, Awaitable>)")
                    .Zero("success", () => Keep(Done(Ok.Tap(x => Completed())))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Tap(x => Completed())))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Tap(Awaitable<Result<T, E>>, Action)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Tap(() => { })))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Tap(() => { })))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Tap(Awaitable<Result<T, E>>, Action<T>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Tap(x => Keep(x))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Tap(x => Keep(x))))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Tap(Awaitable<Result<T, E>>, Func<Awaitable>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Tap(() => Completed())))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Tap(() => Completed())))).OnDouble(176).AllocatesOnDebug(),
                Member("ResultExtensions.Tap(Awaitable<Result<T, E>>, Func<T, Awaitable>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Tap(x => Completed())))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Tap(x => Completed())))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void TapError_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.TapError(Result<T, E>, Func<E, Awaitable>)")
                    .Zero("success", () => Keep(Done(Ok.TapError(e => Completed())))).OnDouble(88).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.TapError(e => Completed())))).OnDouble(160).AllocatesOnDebug(),
                Member("ResultExtensions.TapError(Awaitable<Result<T, E>>, Action<E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapError(e => Keep(e))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapError(e => Keep(e))))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.TapError(Awaitable<Result<T, E>>, Func<E, Awaitable>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapError(e => Completed())))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapError(e => Completed())))).OnDouble(248).AllocatesOnDebug());
        }

        [Test]
        public void TapSafe_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.TapSafe(Result<T, E>, Func<Awaitable>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Ok.TapSafe(() => Completed(), e => e.Message)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.TapSafe(() => Completed(), e => e.Message)))).OnDouble(88).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Result<T, E>, Func<T, Awaitable>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Ok.TapSafe(x => Completed(), e => e.Message)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.TapSafe(x => Completed(), e => e.Message)))).OnDouble(88).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Action, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapSafe(() => { }, e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapSafe(() => { }, e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Action<T>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapSafe(x => Keep(x), e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapSafe(x => Keep(x), e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Func<Awaitable>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapSafe(() => Completed(), e => e.Message)))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapSafe(() => Completed(), e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Func<T, Awaitable>, Func<Exception, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapSafe(x => Completed(), e => e.Message)))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapSafe(x => Completed(), e => e.Message)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Result<T, E>, Func<Awaitable>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Ok.TapSafe(() => Completed(), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.TapSafe(() => Completed(), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(88).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Result<T, E>, Func<T, Awaitable>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Ok.TapSafe(x => Completed(), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.TapSafe(x => Completed(), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(88).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Action, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapSafe(() => { }, e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapSafe(() => { }, e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Action<T>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapSafe(x => Keep(x), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapSafe(x => Keep(x), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Func<Awaitable>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapSafe(() => Completed(), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapSafe(() => Completed(), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws),
                Member("ResultExtensions.TapSafe(Awaitable<Result<T, E>>, Func<T, Awaitable>, Func<Exception, E>, CatchPolicy)")
                    .Zero("success", () => Keep(Done(Completed(Ok).TapSafe(x => Completed(), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).TapSafe(x => Completed(), e => e.Message, CatchPolicy.PropagateCancellation)))).OnDouble(176).AllocatesOnDebug()
                    .NotMeasured("the action throws", Throws));
        }

        [Test]
        public void Ensure_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Ensure(Result<T, E>, Func<T, Awaitable<bool>>, E)")
                    .Zero("success, the predicate holds", () => Keep(Done(Ok.Ensure(x => Completed(x > 0), "e2")))).OnDouble(168).AllocatesOnDebug()
                    .Zero("success, the predicate fails", () => Keep(Done(Ok.Ensure(x => Completed(x < 0), "e2")))).OnDouble(168).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Ensure(x => Completed(x > 0), "e2")))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Ensure(Awaitable<Result<T, E>>, Func<T, bool>, E)")
                    .Zero("success, the predicate holds", () => Keep(Done(Completed(Ok).Ensure(x => x > 0, "e2")))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, the predicate fails", () => Keep(Done(Completed(Ok).Ensure(x => x < 0, "e2")))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Ensure(x => x > 0, "e2")))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Ensure(Awaitable<Result<T, E>>, Func<T, Awaitable<bool>>, E)")
                    .Zero("success, the predicate holds", () => Keep(Done(Completed(Ok).Ensure(x => Completed(x > 0), "e2")))).OnDouble(256).AllocatesOnDebug()
                    .Zero("success, the predicate fails", () => Keep(Done(Completed(Ok).Ensure(x => Completed(x < 0), "e2")))).OnDouble(256).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Ensure(x => Completed(x > 0), "e2")))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void EnsureWith_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.EnsureWith(Awaitable<Result<T, E>>, Func<T, bool>, Func<T, E>)")
                    .Zero("success, the predicate holds", () => Keep(Done(Completed(Ok).EnsureWith(x => x > 0, x => "e2")))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, the predicate fails", () => Keep(Done(Completed(Ok).EnsureWith(x => x < 0, x => "e2")))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).EnsureWith(x => x > 0, x => "e2")))).OnDouble(176).AllocatesOnDebugWithPooling());
        }

        [Test]
        public void Check_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Check(Result<T, E>, Func<T, Awaitable<Result<K, E>>>)")
                    .Zero("success, the binder succeeds", () => Keep(Done(Ok.Check(x => Completed(Result<long, string>.Success(x + 1L)))))).OnDouble(184).AllocatesOnDebug()
                    .Zero("success, the binder fails", () => Keep(Done(Ok.Check(x => Completed(Result<long, string>.Failure("e2")))))).OnDouble(184).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Check(x => Completed(Result<long, string>.Success(x + 1L)))))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Check(Awaitable<Result<T, E>>, Func<T, Result<K, E>>)")
                    .Zero("success, the binder succeeds", () => Keep(Done(Completed(Ok).Check(x => Result<long, string>.Success(x + 1L))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, the binder fails", () => Keep(Done(Completed(Ok).Check(x => Result<long, string>.Failure("e2"))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Check(x => Result<long, string>.Success(x + 1L))))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Check(Awaitable<Result<T, E>>, Func<T, Awaitable<Result<K, E>>>)")
                    .Zero("success, the binder succeeds", () => Keep(Done(Completed(Ok).Check(x => Completed(Result<long, string>.Success(x + 1L)))))).OnDouble(272).AllocatesOnDebug()
                    .Zero("success, the binder fails", () => Keep(Done(Completed(Ok).Check(x => Completed(Result<long, string>.Failure("e2")))))).OnDouble(272).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Check(x => Completed(Result<long, string>.Success(x + 1L)))))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void Match_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Match(Result<T, E>, Func<T, TResult>, Func<E, Awaitable<TResult>>)")
                    .Zero("success", () => Keep(Done(Ok.Match(x => x, e => Completed(-1))))).OnDouble(80).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Match(x => x, e => Completed(-1))))).OnDouble(160).AllocatesOnDebug(),
                Member("ResultExtensions.Match(Result<T, E>, Func<T, Awaitable<TResult>>, Func<E, TResult>)")
                    .Zero("success", () => Keep(Done(Ok.Match(x => Completed(x), e => -1)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Match(x => Completed(x), e => -1)))).OnDouble(80).AllocatesOnDebug(),
                Member("ResultExtensions.Match(Result<T, E>, Func<T, Awaitable<TResult>>, Func<E, Awaitable<TResult>>)")
                    .Zero("success", () => Keep(Done(Ok.Match(x => Completed(x), e => Completed(-1))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Match(x => Completed(x), e => Completed(-1))))).OnDouble(160).AllocatesOnDebug(),
                Member("ResultExtensions.Match(Awaitable<Result<T, E>>, Func<T, TResult>, Func<E, TResult>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Match(x => x, e => -1)))).OnDouble(168).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Match(x => x, e => -1)))).OnDouble(168).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Match(Awaitable<Result<T, E>>, Func<T, TResult>, Func<E, Awaitable<TResult>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Match(x => x, e => Completed(-1))))).OnDouble(168).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Match(x => x, e => Completed(-1))))).OnDouble(248).AllocatesOnDebug(),
                Member("ResultExtensions.Match(Awaitable<Result<T, E>>, Func<T, Awaitable<TResult>>, Func<E, TResult>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Match(x => Completed(x), e => -1)))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Match(x => Completed(x), e => -1)))).OnDouble(168).AllocatesOnDebug(),
                Member("ResultExtensions.Match(Awaitable<Result<T, E>>, Func<T, Awaitable<TResult>>, Func<E, Awaitable<TResult>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Match(x => Completed(x), e => Completed(-1))))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Match(x => Completed(x), e => Completed(-1))))).OnDouble(248).AllocatesOnDebug());
        }

        [Test]
        public void Finally_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Finally(Result<T, E>, Func<Result<T, E>, Awaitable<TOut>>)")
                    .Zero("success", () => Keep(Done(Ok.Finally(r => Completed(r.IsSuccess))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Err.Finally(r => Completed(r.IsSuccess))))).OnDouble(160).AllocatesOnDebug(),
                Member("ResultExtensions.Finally(Awaitable<Result<T, E>>, Func<Result<T, E>, TOut>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Finally(r => r.IsSuccess)))).OnDouble(168).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).Finally(r => r.IsSuccess)))).OnDouble(168).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Finally(Awaitable<Result<T, E>>, Func<Result<T, E>, Awaitable<TOut>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Finally(r => Completed(r.IsSuccess))))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Finally(r => Completed(r.IsSuccess))))).OnDouble(248).AllocatesOnDebug());
        }

        [Test]
        public void Or_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Or(Result<T, E>, Awaitable<Result<T, E>>)")
                    .Zero("success", () => Keep(Done(Ok.Or(Completed(OkAgain))))).OnDouble(176).AllocatesOnDebug()
                    .DiffersWithPooling(On.Unity, NotAwaited)
                    .Zero("failure", () => Keep(Done(Err.Or(Completed(OkAgain))))).OnDouble(176).AllocatesOnDebug(),
                Member("ResultExtensions.Or(Awaitable<Result<T, E>>, Result<T, E>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Or(OkAgain)))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).Or(OkAgain)))).OnDouble(176).AllocatesOnDebug(),
                Member("ResultExtensions.Or(Awaitable<Result<T, E>>, Awaitable<Result<T, E>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).Or(Completed(OkAgain))))).OnDouble(264).AllocatesOnDebug()
                    .DiffersWithPooling(On.Unity, NotAwaited)
                    .Zero("failure", () => Keep(Done(Completed(Err).Or(Completed(OkAgain))))).OnDouble(264).AllocatesOnDebug());
        }

        [Test]
        public void OrElse_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.OrElse(Result<T, E>, Func<Awaitable<Result<T, E>>>)")
                    .Zero("success", () => Keep(Done(Ok.OrElse(() => Completed(OkAgain))))).OnDouble(88).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Err.OrElse(() => Completed(OkAgain))))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.OrElse(Awaitable<Result<T, E>>, Func<Result<T, E>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).OrElse(() => OkAgain)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure", () => Keep(Done(Completed(Err).OrElse(() => OkAgain)))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.OrElse(Awaitable<Result<T, E>>, Func<Awaitable<Result<T, E>>>)")
                    .Zero("success", () => Keep(Done(Completed(Ok).OrElse(() => Completed(OkAgain))))).OnDouble(176).AllocatesOnDebug()
                    .Zero("failure", () => Keep(Done(Completed(Err).OrElse(() => Completed(OkAgain))))).OnDouble(264).AllocatesOnDebug());
        }

        // ---- the state overloads (#105, #212): a reference state and a ValueTuple state, nothing captured ------------

        [Test]
        public void MapState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Map(Result<TOriginal, E>, TState, Func<TOriginal, TState, Awaitable<TNew>>)")
                    .Zero("success, a reference state", () => Keep(Done(Ok.Map(RefState, (x, s) => Completed(x + s.Bonus))))).OnDouble(168).AllocatesOnDebug()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Ok.Map(TupleState, (x, s) => Completed(x + s.Bonus))))).OnDouble(168).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Err.Map(RefState, (x, s) => Completed(x + s.Bonus))))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Map(Awaitable<Result<TOriginal, E>>, TState, Func<TOriginal, TState, TNew>)")
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).Map(RefState, (x, s) => x + s.Bonus)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Completed(Ok).Map(TupleState, (x, s) => x + s.Bonus)))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Map(RefState, (x, s) => x + s.Bonus)))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Map(Awaitable<Result<TOriginal, E>>, TState, Func<TOriginal, TState, Awaitable<TNew>>)")
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).Map(RefState, (x, s) => Completed(x + s.Bonus))))).OnDouble(256).AllocatesOnDebug()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Completed(Ok).Map(TupleState, (x, s) => Completed(x + s.Bonus))))).OnDouble(256).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Map(RefState, (x, s) => Completed(x + s.Bonus))))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void BindState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Bind(Result<TOriginal, E>, TState, Func<TOriginal, TState, Awaitable<Result<TNew, E>>>)")
                    .Zero("success, a reference state", () => Keep(Done(Ok.Bind(RefState, (x, s) => Completed(Result<int, string>.Success(x + s.Bonus)))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Ok.Bind(TupleState, (x, s) => Completed(Result<int, string>.Success(x + s.Bonus)))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure, a reference state", () => Keep(Done(Err.Bind(RefState, (x, s) => Completed(Result<int, string>.Success(x + s.Bonus)))))).OnDouble(88).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Bind(Awaitable<Result<TOriginal, E>>, TState, Func<TOriginal, TState, Result<TNew, E>>)")
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).Bind(RefState, (x, s) => Result<int, string>.Success(x + s.Bonus))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Completed(Ok).Bind(TupleState, (x, s) => Result<int, string>.Success(x + s.Bonus))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Bind(RefState, (x, s) => Result<int, string>.Success(x + s.Bonus))))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Bind(Awaitable<Result<TOriginal, E>>, TState, Func<TOriginal, TState, Awaitable<Result<TNew, E>>>)")
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).Bind(RefState, (x, s) => Completed(Result<int, string>.Success(x + s.Bonus)))))).OnDouble(264).AllocatesOnDebugWithPooling()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Completed(Ok).Bind(TupleState, (x, s) => Completed(Result<int, string>.Success(x + s.Bonus)))))).OnDouble(264).AllocatesOnDebugWithPooling()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Bind(RefState, (x, s) => Completed(Result<int, string>.Success(x + s.Bonus)))))).OnDouble(176).AllocatesOnDebugWithPooling());
        }

        [Test]
        public void TapState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Tap(Result<T, E>, TState, Func<T, TState, Awaitable>)")
                    .Zero("success, a reference state", () => Keep(Done(Ok.Tap(RefState, (x, s) => Completed())))).OnDouble(160).AllocatesOnDebug()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Ok.Tap(TupleState, (x, s) => Completed())))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Err.Tap(RefState, (x, s) => Completed())))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Tap(Awaitable<Result<T, E>>, TState, Action<T, TState>)")
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).Tap(RefState, (x, s) => Keep(x + s.Bonus))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Completed(Ok).Tap(TupleState, (x, s) => Keep(x + s.Bonus))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Tap(RefState, (x, s) => Keep(x + s.Bonus))))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Tap(Awaitable<Result<T, E>>, TState, Func<T, TState, Awaitable>)")
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).Tap(RefState, (x, s) => Completed())))).OnDouble(248).AllocatesOnDebug()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Completed(Ok).Tap(TupleState, (x, s) => Completed())))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Tap(RefState, (x, s) => Completed())))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void EnsureState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Ensure(Result<T, E>, TState, Func<T, TState, Awaitable<bool>>, E)")
                    .Zero("success, the predicate holds, a reference state", () => Keep(Done(Ok.Ensure(RefState, (x, s) => Completed(x < s.Bonus), "e2")))).OnDouble(168).AllocatesOnDebug()
                    .Zero("success, the predicate fails, a ValueTuple state", () => Keep(Done(Ok.Ensure(TupleState, (x, s) => Completed(x > s.Bonus), "e2")))).OnDouble(168).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Err.Ensure(RefState, (x, s) => Completed(x < s.Bonus), "e2")))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Ensure(Awaitable<Result<T, E>>, TState, Func<T, TState, bool>, E)")
                    .Zero("success, the predicate holds, a reference state", () => Keep(Done(Completed(Ok).Ensure(RefState, (x, s) => x < s.Bonus, "e2")))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, the predicate fails, a ValueTuple state", () => Keep(Done(Completed(Ok).Ensure(TupleState, (x, s) => x > s.Bonus, "e2")))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Ensure(RefState, (x, s) => x < s.Bonus, "e2")))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Ensure(Awaitable<Result<T, E>>, TState, Func<T, TState, Awaitable<bool>>, E)")
                    .Zero("success, the predicate holds, a reference state", () => Keep(Done(Completed(Ok).Ensure(RefState, (x, s) => Completed(x < s.Bonus), "e2")))).OnDouble(256).AllocatesOnDebug()
                    .Zero("success, the predicate fails, a ValueTuple state", () => Keep(Done(Completed(Ok).Ensure(TupleState, (x, s) => Completed(x > s.Bonus), "e2")))).OnDouble(256).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Ensure(RefState, (x, s) => Completed(x < s.Bonus), "e2")))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void MatchState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Match(Result<T, E>, TState, Func<T, TState, Awaitable<TResult>>, Func<E, TState, Awaitable<TResult>>)")
                    .Zero("success, a reference state", () => Keep(Done(Ok.Match(RefState, (x, s) => Completed(x + s.Bonus), (e, s) => Completed(-s.Bonus))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Ok.Match(TupleState, (x, s) => Completed(x + s.Bonus), (e, s) => Completed(-s.Bonus))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Err.Match(RefState, (x, s) => Completed(x + s.Bonus), (e, s) => Completed(-s.Bonus))))).OnDouble(160).AllocatesOnDebug(),
                Member("ResultExtensions.Match(Awaitable<Result<T, E>>, TState, Func<T, TState, TResult>, Func<E, TState, TResult>)")
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).Match(RefState, (x, s) => x + s.Bonus, (e, s) => -s.Bonus)))).OnDouble(168).AllocatesOnDebugWithPooling()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Completed(Ok).Match(TupleState, (x, s) => x + s.Bonus, (e, s) => -s.Bonus)))).OnDouble(168).AllocatesOnDebugWithPooling()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Match(RefState, (x, s) => x + s.Bonus, (e, s) => -s.Bonus)))).OnDouble(168).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.Match(Awaitable<Result<T, E>>, TState, Func<T, TState, Awaitable<TResult>>, Func<E, TState, Awaitable<TResult>>)")
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).Match(RefState, (x, s) => Completed(x + s.Bonus), (e, s) => Completed(-s.Bonus))))).OnDouble(248).AllocatesOnDebug()
                    .Zero("success, a ValueTuple state", () => Keep(Done(Completed(Ok).Match(TupleState, (x, s) => Completed(x + s.Bonus), (e, s) => Completed(-s.Bonus))))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Match(RefState, (x, s) => Completed(x + s.Bonus), (e, s) => Completed(-s.Bonus))))).OnDouble(248).AllocatesOnDebug());
        }

        // ---- the state overloads of #238: OrElse, TapError and Check, with an asynchronous callback ----------------

        [Test]
        public void OrElseState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.OrElse(Result<T, E>, TState, Func<TState, Awaitable<Result<T, E>>>)")
                    .Zero("failure, a reference state", () => Keep(Done(Err.OrElse(RefState, s => Completed(Result<int, string>.Success(s.Bonus)))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("failure, a ValueTuple state", () => Keep(Done(Err.OrElse(TupleState, s => Completed(Result<int, string>.Success(s.Bonus)))))).OnDouble(176).AllocatesOnDebugWithPooling()
                    .Zero("success, a reference state", () => Keep(Done(Ok.OrElse(RefState, s => Completed(Result<int, string>.Success(s.Bonus)))))).OnDouble(88).AllocatesOnDebugWithPooling(),
                Member("ResultExtensions.OrElse(Awaitable<Result<T, E>>, TState, Func<TState, Awaitable<Result<T, E>>>)")
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).OrElse(RefState, s => Completed(Result<int, string>.Success(s.Bonus)))))).OnDouble(264).AllocatesOnDebug()
                    .Zero("failure, a ValueTuple state", () => Keep(Done(Completed(Err).OrElse(TupleState, s => Completed(Result<int, string>.Success(s.Bonus)))))).OnDouble(264).AllocatesOnDebug()
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).OrElse(RefState, s => Completed(Result<int, string>.Success(s.Bonus)))))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void TapErrorState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.TapError(Result<T, E>, TState, Func<E, TState, Awaitable>)")
                    .Zero("failure, a reference state", () => Keep(Done(Err.TapError(RefState, (e, s) => Completed())))).OnDouble(160).AllocatesOnDebug()
                    .Zero("failure, a ValueTuple state", () => Keep(Done(Err.TapError(TupleState, (e, s) => Completed())))).OnDouble(160).AllocatesOnDebug()
                    .Zero("success, a reference state", () => Keep(Done(Ok.TapError(RefState, (e, s) => Completed())))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.TapError(Awaitable<Result<T, E>>, TState, Func<E, TState, Awaitable>)")
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).TapError(RefState, (e, s) => Completed())))).OnDouble(248).AllocatesOnDebug()
                    .Zero("failure, a ValueTuple state", () => Keep(Done(Completed(Err).TapError(TupleState, (e, s) => Completed())))).OnDouble(248).AllocatesOnDebug()
                    .Zero("success, a reference state", () => Keep(Done(Completed(Ok).TapError(RefState, (e, s) => Completed())))).OnDouble(176).AllocatesOnDebug());
        }

        [Test]
        public void CheckState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("ResultExtensions.Check(Result<T, E>, TState, Func<T, TState, Awaitable<Result<K, E>>>)")
                    .Zero("success, the binder succeeds, a reference state", () => Keep(Done(Ok.Check(RefState, (x, s) => Completed(Result<long, string>.Success(x + (long)s.Bonus)))))).OnDouble(184).AllocatesOnDebug()
                    .Zero("success, the binder fails, a ValueTuple state", () => Keep(Done(Ok.Check(TupleState, (x, s) => Completed(Result<long, string>.Failure(s.Label)))))).OnDouble(184).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Err.Check(RefState, (x, s) => Completed(Result<long, string>.Success(x + (long)s.Bonus)))))).OnDouble(88).AllocatesOnDebug(),
                Member("ResultExtensions.Check(Awaitable<Result<T, E>>, TState, Func<T, TState, Awaitable<Result<K, E>>>)")
                    .Zero("success, the binder succeeds, a reference state", () => Keep(Done(Completed(Ok).Check(RefState, (x, s) => Completed(Result<long, string>.Success(x + (long)s.Bonus)))))).OnDouble(272).AllocatesOnDebug()
                    .Zero("success, the binder fails, a ValueTuple state", () => Keep(Done(Completed(Ok).Check(TupleState, (x, s) => Completed(Result<long, string>.Failure(s.Label)))))).OnDouble(272).AllocatesOnDebug()
                    .Zero("failure, a reference state", () => Keep(Done(Completed(Err).Check(RefState, (x, s) => Completed(Result<long, string>.Success(x + (long)s.Bonus)))))).OnDouble(176).AllocatesOnDebug());
        }
    }
}
#endif
