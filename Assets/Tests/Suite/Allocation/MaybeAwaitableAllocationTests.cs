// Generated from MaybeUniTaskAllocationTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_AWAITABLE
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Allocation.AwaitableAllocationInputs;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The asynchronous API of Maybe on inputs that are already completed: every task the call receives is
    /// completed and every callback returns a completed task, so the call completes synchronously
    /// (AllocationFixture explains a case; OnDouble is the number of the Awaitable flavor on .NET, where the
    /// Awaitable double allocates every Awaitable).
    /// </summary>
    public sealed class MaybeAwaitableAllocationTests : AllocationFixture
    {
        [Test]
        public void Inputs_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("(input: a completed Awaitable<Maybe<int>>)")
                    .Zero("created and read", () => Keep(Done(Completed(Some)))).OnDouble(80),
                Member("(input: a completed Awaitable<IEnumerable<int>>)")
                    .Zero("created and read", () => Keep(Done(Completed(NumberSequence)))).OnDouble(80),
                Member("(input: a completed Awaitable without a result)")
                    .Zero("created and read", () => Completed().GetAwaiter().GetResult()).OnDouble(72));
        }

        [Test]
        public void Map_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Map(Maybe<T>, Func<T, Awaitable<TNew>>)")
                    .Zero("value", () => Keep(Done(Some.Map(x => Completed(x + 1))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Map(x => Completed(x + 1))))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeExtensions.Map(Awaitable<Maybe<T>>, Func<T, TNew>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Map(x => x + 1)))).OnDouble(160).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(Completed(None).Map(x => x + 1)))).OnDouble(160).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.Map(Awaitable<Maybe<T>>, Func<T, Awaitable<TNew>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Map(x => Completed(x + 1))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Map(x => Completed(x + 1))))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void Bind_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Bind(Maybe<T>, Func<T, Awaitable<Maybe<TNew>>>)")
                    .Zero("value", () => Keep(Done(Some.Bind(x => Completed(Maybe<int>.From(x + 1)))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Bind(x => Completed(Maybe<int>.From(x + 1)))))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeExtensions.Bind(Awaitable<Maybe<T>>, Func<T, Maybe<TNew>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Bind(x => Maybe<int>.From(x + 1))))).OnDouble(160).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(Completed(None).Bind(x => Maybe<int>.From(x + 1))))).OnDouble(160).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.Bind(Awaitable<Maybe<T>>, Func<T, Awaitable<Maybe<TNew>>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Bind(x => Completed(Maybe<int>.From(x + 1)))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Bind(x => Completed(Maybe<int>.From(x + 1)))))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void Tap_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Tap(Maybe<T>, Func<T, Awaitable>)")
                    .Zero("value", () => Keep(Done(Some.Tap(x => Completed())))).OnDouble(152).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Tap(x => Completed())))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeExtensions.Tap(Awaitable<Maybe<T>>, Action<T>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Tap(x => Keep(x))))).OnDouble(160).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(Completed(None).Tap(x => Keep(x))))).OnDouble(160).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.Tap(Awaitable<Maybe<T>>, Func<T, Awaitable>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Tap(x => Completed())))).OnDouble(232).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Tap(x => Completed())))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void Match_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Match(Maybe<T>, Func<T, TResult>, Func<Awaitable<TResult>>)")
                    .Zero("value", () => Keep(Done(Some.Match(x => x, () => Completed(-1))))).OnDouble(80).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Match(x => x, () => Completed(-1))))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeExtensions.Match(Maybe<T>, Func<T, Awaitable<TResult>>, Func<TResult>)")
                    .Zero("value", () => Keep(Done(Some.Match(x => Completed(x), () => -1)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Match(x => Completed(x), () => -1)))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeExtensions.Match(Maybe<T>, Func<T, Awaitable<TResult>>, Func<Awaitable<TResult>>)")
                    .Zero("value", () => Keep(Done(Some.Match(x => Completed(x), () => Completed(-1))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Match(x => Completed(x), () => Completed(-1))))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeExtensions.Match(Awaitable<Maybe<T>>, Func<T, TResult>, Func<TResult>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Match(x => x, () => -1)))).OnDouble(160).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(Completed(None).Match(x => x, () => -1)))).OnDouble(160).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.Match(Awaitable<Maybe<T>>, Func<T, TResult>, Func<Awaitable<TResult>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Match(x => x, () => Completed(-1))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Match(x => x, () => Completed(-1))))).OnDouble(240).AllocatesOnDebug(),
                Member("MaybeExtensions.Match(Awaitable<Maybe<T>>, Func<T, Awaitable<TResult>>, Func<TResult>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Match(x => Completed(x), () => -1)))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Match(x => Completed(x), () => -1)))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeExtensions.Match(Awaitable<Maybe<T>>, Func<T, Awaitable<TResult>>, Func<Awaitable<TResult>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Match(x => Completed(x), () => Completed(-1))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Match(x => Completed(x), () => Completed(-1))))).OnDouble(240).AllocatesOnDebug());
        }

        [Test]
        public void Finally_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Finally(Maybe<T>, Func<Maybe<T>, Awaitable>)")
                    .Zero("value", () => Keep(Done(Some.Finally(m => Completed())))).OnDouble(152).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Finally(m => Completed())))).OnDouble(152).AllocatesOnDebug(),
                Member("MaybeExtensions.Finally(Awaitable<Maybe<T>>, Action<Maybe<T>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Finally(m => Keep(m.HasValue))))).OnDouble(160).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(Completed(None).Finally(m => Keep(m.HasValue))))).OnDouble(160).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.Finally(Awaitable<Maybe<T>>, Func<Maybe<T>, Awaitable>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Finally(m => Completed())))).OnDouble(232).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Finally(m => Completed())))).OnDouble(232).AllocatesOnDebug());
        }

        [Test]
        public void OrElse_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.OrElse(Maybe<T>, Func<Awaitable<Maybe<T>>>)")
                    .Zero("value", () => Keep(Done(Some.OrElse(() => Completed(SomeAgain))))).OnDouble(80).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(None.OrElse(() => Completed(SomeAgain))))).OnDouble(160).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.OrElse(Awaitable<Maybe<T>>, Func<Maybe<T>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).OrElse(() => SomeAgain)))).OnDouble(160).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(Completed(None).OrElse(() => SomeAgain)))).OnDouble(160).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.OrElse(Awaitable<Maybe<T>>, Func<Awaitable<Maybe<T>>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).OrElse(() => Completed(SomeAgain))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).OrElse(() => Completed(SomeAgain))))).OnDouble(240).AllocatesOnDebug(),
                Member("MaybeExtensions.OrElse(Maybe<T>, Func<Awaitable<Result<T, E>>>)")
                    .Zero("value", () => Keep(Done(Some.OrElse(() => Completed(Err))))).OnDouble(88).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(None.OrElse(() => Completed(Err))))).OnDouble(176).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.OrElse(Awaitable<Maybe<T>>, Func<Result<T, E>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).OrElse(() => Err)))).OnDouble(168).AllocatesOnDebugWithPooling()
                    .Zero("none", () => Keep(Done(Completed(None).OrElse(() => Err)))).OnDouble(168).AllocatesOnDebugWithPooling(),
                Member("MaybeExtensions.OrElse(Awaitable<Maybe<T>>, Func<Awaitable<Result<T, E>>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).OrElse(() => Completed(Err))))).OnDouble(168).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).OrElse(() => Completed(Err))))).OnDouble(256).AllocatesOnDebug());
        }

        [Test]
        public void ToResult_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.ToResult(Awaitable<Maybe<T>>, E)")
                    .Zero("value", () => Keep(Done(Completed(Some).ToResult("e1")))).OnDouble(168).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).ToResult("e1")))).OnDouble(168).AllocatesOnDebug());
        }

        [Test]
        public void Select_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeSelectExtensions.Select(Maybe<T>, Func<T, Awaitable<TResult>>)")
                    .Zero("value", () => Keep(Done(Some.Select(x => Completed(x + 1))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Select(x => Completed(x + 1))))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeSelectExtensions.Select(Awaitable<Maybe<T>>, Func<T, TResult>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Select(x => x + 1)))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Select(x => x + 1)))).OnDouble(240).AllocatesOnDebug(),
                Member("MaybeSelectExtensions.Select(Awaitable<Maybe<T>>, Func<T, Awaitable<TResult>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Select(x => Completed(x + 1))))).OnDouble(320).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Select(x => Completed(x + 1))))).OnDouble(240).AllocatesOnDebug());
        }

        [Test]
        public void SelectMany_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeSelectManyExtensions.SelectMany(Maybe<T>, Func<T, Maybe<TIntermediate>>, Func<T, TIntermediate, Awaitable<TResult>>)")
                    .Zero("value, then value", () => Keep(Done(Some.SelectMany(x => SomeAgain, (x, y) => Completed(x + y))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.SelectMany(x => SomeAgain, (x, y) => Completed(x + y))))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeSelectManyExtensions.SelectMany(Maybe<T>, Func<T, Awaitable<Maybe<TIntermediate>>>, Func<T, TIntermediate, TResult>)")
                    .Zero("value, then value", () => Keep(Done(Some.SelectMany(x => Completed(SomeAgain), (x, y) => x + y)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.SelectMany(x => Completed(SomeAgain), (x, y) => x + y)))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeSelectManyExtensions.SelectMany(Maybe<T>, Func<T, Awaitable<Maybe<TIntermediate>>>, Func<T, TIntermediate, Awaitable<TResult>>)")
                    .Zero("value, then value", () => Keep(Done(Some.SelectMany(x => Completed(SomeAgain), (x, y) => Completed(x + y))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.SelectMany(x => Completed(SomeAgain), (x, y) => Completed(x + y))))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeSelectManyExtensions.SelectMany(Awaitable<Maybe<T>>, Func<T, Maybe<TIntermediate>>, Func<T, TIntermediate, TResult>)")
                    .Zero("value, then value", () => Keep(Done(Completed(Some).SelectMany(x => SomeAgain, (x, y) => x + y)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).SelectMany(x => SomeAgain, (x, y) => x + y)))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeSelectManyExtensions.SelectMany(Awaitable<Maybe<T>>, Func<T, Maybe<TIntermediate>>, Func<T, TIntermediate, Awaitable<TResult>>)")
                    .Zero("value, then value", () => Keep(Done(Completed(Some).SelectMany(x => SomeAgain, (x, y) => Completed(x + y))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).SelectMany(x => SomeAgain, (x, y) => Completed(x + y))))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeSelectManyExtensions.SelectMany(Awaitable<Maybe<T>>, Func<T, Awaitable<Maybe<TIntermediate>>>, Func<T, TIntermediate, TResult>)")
                    .Zero("value, then value", () => Keep(Done(Completed(Some).SelectMany(x => Completed(SomeAgain), (x, y) => x + y)))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).SelectMany(x => Completed(SomeAgain), (x, y) => x + y)))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeSelectManyExtensions.SelectMany(Awaitable<Maybe<T>>, Func<T, Awaitable<Maybe<TIntermediate>>>, Func<T, TIntermediate, Awaitable<TResult>>)")
                    .Zero("value, then value", () => Keep(Done(Completed(Some).SelectMany(x => Completed(SomeAgain), (x, y) => Completed(x + y))))).OnDouble(320).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).SelectMany(x => Completed(SomeAgain), (x, y) => Completed(x + y))))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void Where_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeWhereExtensions.Where(Maybe<T>, Func<T, Awaitable<bool>>)")
                    .Zero("value, the predicate holds", () => Keep(Done(Some.Where(x => Completed(x > 0))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("value, the predicate fails", () => Keep(Done(Some.Where(x => Completed(x < 0))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Where(x => Completed(x > 0))))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeWhereExtensions.Where(Awaitable<Maybe<T>>, Func<T, bool>)")
                    .Zero("value, the predicate holds", () => Keep(Done(Completed(Some).Where(x => x > 0)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("value, the predicate fails", () => Keep(Done(Completed(Some).Where(x => x < 0)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Where(x => x > 0)))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeWhereExtensions.Where(Awaitable<Maybe<T>>, Func<T, Awaitable<bool>>)")
                    .Zero("value, the predicate holds", () => Keep(Done(Completed(Some).Where(x => Completed(x > 0))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("value, the predicate fails", () => Keep(Done(Completed(Some).Where(x => Completed(x < 0))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Where(x => Completed(x > 0))))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void WhereAlive_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeAliveExtensions.WhereAlive(Awaitable<Maybe<T>>)")
                    .Zero("value", () => Keep(Done(Completed(Some).WhereAlive()))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).WhereAlive()))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void Execute_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeUtilExtensions.Execute(Maybe<T>, Func<T, Awaitable>)")
                    .Zero("value", () => Keep(Done(Some.Execute(x => Completed())))).OnDouble(152).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.Execute(x => Completed())))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeUtilExtensions.Execute(Awaitable<Maybe<T>>, Action<T>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Execute(x => Keep(x))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Execute(x => Keep(x))))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeUtilExtensions.Execute(Awaitable<Maybe<T>>, Func<T, Awaitable>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Execute(x => Completed())))).OnDouble(232).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Execute(x => Completed())))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeUtilExtensions.ExecuteNoValue(Maybe<T>, Func<Awaitable>)")
                    .Zero("value", () => Keep(Done(Some.ExecuteNoValue(() => Completed())))).OnDouble(80).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(None.ExecuteNoValue(() => Completed())))).OnDouble(152).AllocatesOnDebug(),
                Member("MaybeUtilExtensions.ExecuteNoValue(Awaitable<Maybe<T>>, Action)")
                    .Zero("value", () => Keep(Done(Completed(Some).ExecuteNoValue(() => { })))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).ExecuteNoValue(() => { })))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeUtilExtensions.ExecuteNoValue(Awaitable<Maybe<T>>, Func<Awaitable>)")
                    .Zero("value", () => Keep(Done(Completed(Some).ExecuteNoValue(() => Completed())))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).ExecuteNoValue(() => Completed())))).OnDouble(232).AllocatesOnDebug());
        }

        [Test]
        public void Or_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeUtilExtensions.Or(Awaitable<Maybe<T>>, Maybe<T>)")
                    .Zero("value", () => Keep(Done(Completed(Some).Or(SomeAgain)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Or(SomeAgain)))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeUtilExtensions.Or(Awaitable<Maybe<T>>, T)")
                    .Zero("value", () => Keep(Done(Completed(Some).Or(2)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).Or(2)))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void GetValueOr_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeUtilExtensions.GetValueOrDefault(Awaitable<Maybe<T>>, T)")
                    .Zero("value", () => Keep(Done(Completed(Some).GetValueOrDefault(7)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none", () => Keep(Done(Completed(None).GetValueOrDefault(7)))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeUtilExtensions.GetValueOrThrow(Awaitable<Maybe<T>>, Exception)")
                    .Zero("value", () => Keep(Done(Completed(Some).GetValueOrThrow(Missing)))).OnDouble(160).AllocatesOnDebug()
                    .NotMeasured("none", Throws));
        }

        [Test]
        public void TryFind_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeDictionaryExtensions.TryFind(Awaitable<IDictionary<TKey, TValue>>, TKey)")
                    .Zero("the key exists", () => Keep(Done(Completed(Lookup).TryFind(1)))).OnDouble(160).AllocatesOnDebug()
                    .Zero("the key is missing", () => Keep(Done(Completed(Lookup).TryFind(9)))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void TryFirst_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeEnumerableExtensions.TryFirst(IEnumerable<T>, Func<T, Awaitable<bool>>)")
                    .Bytes(32, "an array, an element matches", () => Keep(Done(Numbers.TryFirst(x => Completed(x > 1))))).OnDouble(272).Note(Enumerator)
                    .Bytes(32, "an array, no element matches", () => Keep(Done(Numbers.TryFirst(x => Completed(x > 9))))).OnDouble(352).Note(Enumerator),
                Member("MaybeEnumerableExtensions.TryFirst(Awaitable<IEnumerable<T>>)")
                    .Bytes(32, "an array", () => Keep(Done(Completed(NumberSequence).TryFirst()))).OnDouble(192).Note(Enumerator),
                Member("MaybeEnumerableExtensions.TryFirst(Awaitable<IEnumerable<T>>, Func<T, bool>)")
                    .Bytes(32, "an array, an element matches", () => Keep(Done(Completed(NumberSequence).TryFirst(x => x > 1)))).OnDouble(192).Note(Enumerator)
                    .Bytes(32, "an array, no element matches", () => Keep(Done(Completed(NumberSequence).TryFirst(x => x > 9)))).OnDouble(192).Note(Enumerator),
                Member("MaybeEnumerableExtensions.TryFirst(Awaitable<IEnumerable<T>>, Func<T, Awaitable<bool>>)")
                    .Bytes(32, "an array, an element matches", () => Keep(Done(Completed(NumberSequence).TryFirst(x => Completed(x > 1))))).OnDouble(352).Note(Enumerator)
                    .Bytes(32, "an array, no element matches", () => Keep(Done(Completed(NumberSequence).TryFirst(x => Completed(x > 9))))).OnDouble(432).Note(Enumerator));
        }

        [Test]
        public void TryLast_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeEnumerableExtensions.TryLast(IEnumerable<T>, Func<T, Awaitable<bool>>)")
                    .Bytes(32, "an array, an element matches", () => Keep(Done(Numbers.TryLast(x => Completed(x > 1))))).OnDouble(352).Note(Enumerator)
                    .Bytes(32, "an array, no element matches", () => Keep(Done(Numbers.TryLast(x => Completed(x > 9))))).OnDouble(352).Note(Enumerator),
                Member("MaybeEnumerableExtensions.TryLast(Awaitable<IEnumerable<T>>)")
                    .Bytes(32, "an array", () => Keep(Done(Completed(NumberSequence).TryLast()))).OnDouble(192).Note(Enumerator),
                Member("MaybeEnumerableExtensions.TryLast(Awaitable<IEnumerable<T>>, Func<T, bool>)")
                    .Bytes(32, "an array, an element matches", () => Keep(Done(Completed(NumberSequence).TryLast(x => x > 1)))).OnDouble(192).Note(Enumerator)
                    .Bytes(32, "an array, no element matches", () => Keep(Done(Completed(NumberSequence).TryLast(x => x > 9)))).OnDouble(192).Note(Enumerator),
                Member("MaybeEnumerableExtensions.TryLast(Awaitable<IEnumerable<T>>, Func<T, Awaitable<bool>>)")
                    .Bytes(32, "an array, an element matches", () => Keep(Done(Completed(NumberSequence).TryLast(x => Completed(x > 1))))).OnDouble(432).Note(Enumerator)
                    .Bytes(32, "an array, no element matches", () => Keep(Done(Completed(NumberSequence).TryLast(x => Completed(x > 9))))).OnDouble(432).Note(Enumerator));
        }

        [Test]
        public void Choose_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeEnumerableExtensions.Choose(IEnumerable<Maybe<T>>, Func<T, Awaitable<TResult>>)")
                    .Bytes(104, "an array with two values", () => Keep(Done(Maybes.Choose(x => Completed(x + 1))))).OnDouble(344).Note("the List<T> of the results and the enumerator of the array"),
                Member("MaybeEnumerableExtensions.Choose(Awaitable<IEnumerable<Maybe<T>>>)")
                    .Bytes(104, "an array with two values", () => Keep(Done(Completed(MaybeSequence).Choose()))).OnDouble(264).Note("the List<T> of the results and the enumerator of the array"),
                Member("MaybeEnumerableExtensions.Choose(Awaitable<IEnumerable<Maybe<T>>>, Func<T, TResult>)")
                    .Bytes(104, "an array with two values", () => Keep(Done(Completed(MaybeSequence).Choose(x => x + 1)))).OnDouble(264).Note("the List<T> of the results and the enumerator of the array"),
                Member("MaybeEnumerableExtensions.Choose(Awaitable<IEnumerable<Maybe<T>>>, Func<T, Awaitable<TResult>>)")
                    .Bytes(104, "an array with two values", () => Keep(Done(Completed(MaybeSequence).Choose(x => Completed(x + 1))))).OnDouble(424).Note("the List<T> of the results and the enumerator of the array"));
        }

        // ---- the state overloads of #238: a reference state and a ValueTuple state, nothing captured ----------------

        [Test]
        public void MapState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Map(Maybe<TOriginal>, TState, Func<TOriginal, TState, Awaitable<TNew>>)")
                    .Zero("value, a reference state", () => Keep(Done(Some.Map(RefState, (x, s) => Completed(x + s.Bonus))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("value, a ValueTuple state", () => Keep(Done(Some.Map(TupleState, (x, s) => Completed(x + s.Bonus))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none, a reference state", () => Keep(Done(None.Map(RefState, (x, s) => Completed(x + s.Bonus))))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeExtensions.Map(Awaitable<Maybe<TOriginal>>, TState, Func<TOriginal, TState, Awaitable<TNew>>)")
                    .Zero("value, a reference state", () => Keep(Done(Completed(Some).Map(RefState, (x, s) => Completed(x + s.Bonus))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("value, a ValueTuple state", () => Keep(Done(Completed(Some).Map(TupleState, (x, s) => Completed(x + s.Bonus))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none, a reference state", () => Keep(Done(Completed(None).Map(RefState, (x, s) => Completed(x + s.Bonus))))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void BindState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Bind(Maybe<TOriginal>, TState, Func<TOriginal, TState, Awaitable<Maybe<TNew>>>)")
                    .Zero("value, a reference state", () => Keep(Done(Some.Bind(RefState, (x, s) => Completed(Maybe<int>.From(x + s.Bonus)))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("value, a ValueTuple state", () => Keep(Done(Some.Bind(TupleState, (x, s) => Completed(Maybe<int>.From(x + s.Bonus)))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none, a reference state", () => Keep(Done(None.Bind(RefState, (x, s) => Completed(Maybe<int>.From(x + s.Bonus)))))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeExtensions.Bind(Awaitable<Maybe<TOriginal>>, TState, Func<TOriginal, TState, Awaitable<Maybe<TNew>>>)")
                    .Zero("value, a reference state", () => Keep(Done(Completed(Some).Bind(RefState, (x, s) => Completed(Maybe<int>.From(x + s.Bonus)))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("value, a ValueTuple state", () => Keep(Done(Completed(Some).Bind(TupleState, (x, s) => Completed(Maybe<int>.From(x + s.Bonus)))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none, a reference state", () => Keep(Done(Completed(None).Bind(RefState, (x, s) => Completed(Maybe<int>.From(x + s.Bonus)))))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void TapState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Tap(Maybe<T>, TState, Func<T, TState, Awaitable>)")
                    .Zero("value, a reference state", () => Keep(Done(Some.Tap(RefState, (x, s) => Completed())))).OnDouble(152).AllocatesOnDebug()
                    .Zero("value, a ValueTuple state", () => Keep(Done(Some.Tap(TupleState, (x, s) => Completed())))).OnDouble(152).AllocatesOnDebug()
                    .Zero("none, a reference state", () => Keep(Done(None.Tap(RefState, (x, s) => Completed())))).OnDouble(80).AllocatesOnDebug(),
                Member("MaybeExtensions.Tap(Awaitable<Maybe<T>>, TState, Func<T, TState, Awaitable>)")
                    .Zero("value, a reference state", () => Keep(Done(Completed(Some).Tap(RefState, (x, s) => Completed())))).OnDouble(232).AllocatesOnDebug()
                    .Zero("value, a ValueTuple state", () => Keep(Done(Completed(Some).Tap(TupleState, (x, s) => Completed())))).OnDouble(232).AllocatesOnDebug()
                    .Zero("none, a reference state", () => Keep(Done(Completed(None).Tap(RefState, (x, s) => Completed())))).OnDouble(160).AllocatesOnDebug());
        }

        [Test]
        public void MatchState_Awaitable_Allocation()
        {
            Check(Sections.Awaitable,
                Member("MaybeExtensions.Match(Maybe<T>, TState, Func<T, TState, Awaitable<TResult>>, Func<TState, Awaitable<TResult>>)")
                    .Zero("value, a reference state", () => Keep(Done(Some.Match(RefState, (x, s) => Completed(x + s.Bonus), s => Completed(-s.Bonus))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("value, a ValueTuple state", () => Keep(Done(Some.Match(TupleState, (x, s) => Completed(x + s.Bonus), s => Completed(-s.Bonus))))).OnDouble(160).AllocatesOnDebug()
                    .Zero("none, a reference state", () => Keep(Done(None.Match(RefState, (x, s) => Completed(x + s.Bonus), s => Completed(-s.Bonus))))).OnDouble(160).AllocatesOnDebug(),
                Member("MaybeExtensions.Match(Awaitable<Maybe<T>>, TState, Func<T, TState, Awaitable<TResult>>, Func<TState, Awaitable<TResult>>)")
                    .Zero("value, a reference state", () => Keep(Done(Completed(Some).Match(RefState, (x, s) => Completed(x + s.Bonus), s => Completed(-s.Bonus))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("value, a ValueTuple state", () => Keep(Done(Completed(Some).Match(TupleState, (x, s) => Completed(x + s.Bonus), s => Completed(-s.Bonus))))).OnDouble(240).AllocatesOnDebug()
                    .Zero("none, a reference state", () => Keep(Done(Completed(None).Match(RefState, (x, s) => Completed(x + s.Bonus), s => Completed(-s.Bonus))))).OnDouble(240).AllocatesOnDebug());
        }
    }
}
#endif
