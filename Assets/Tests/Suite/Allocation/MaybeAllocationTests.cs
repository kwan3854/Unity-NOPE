using System.Collections.Generic;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The synchronous API of Maybe: the type, the extension methods, the LINQ operators and the collection
    /// helpers. One test per family; every member on its paths (AllocationFixture explains a case).
    /// </summary>
    public sealed class MaybeAllocationTests : AllocationFixture
    {
        private static readonly object BoxedSome = Maybe<int>.From(1);
        private static readonly Maybe<Unit> UnitSome = Maybe<Unit>.From(Unit.Value);
        private static readonly Maybe<Unit> UnitSomeAgain = Maybe<Unit>.From(default);
        private static readonly object BoxedUnitSome = Maybe<Unit>.From(default);
        private static readonly object NotAMaybe = "text";
        private static readonly object Plain = new object();
        private static readonly Maybe<object> SomeReference = Maybe<object>.From(Plain);
        private static readonly SerializableMaybe<int> SerializableSome = new SerializableMaybe<int>(1);
        private static readonly SerializableMaybe<object> SerializableReference = new SerializableMaybe<object>(Plain);
        private static readonly SerializableMaybe<object> SerializableNull = new SerializableMaybe<object>(null);

        [Test]
        public void MaybeType_Allocation()
        {
            Check(Sections.Sync,
                Member("Maybe<T>.From(T)")
                    .Zero("a value", () => Keep(Maybe<int>.From(1)))
                    .Zero("a null reference", () => Keep(Maybe<string>.From(null))),
                Member("Maybe<T>.None")
                    .Zero("read", () => Keep(Maybe<int>.None)),
                Member("Maybe<T>.op_Implicit(T)")
                    .Zero("a value", () => Keep((Maybe<int>)1)),
                Member("Maybe<T>.HasValue")
                    .Zero("value", () => Keep(Some.HasValue))
                    .Zero("none", () => Keep(None.HasValue)),
                Member("Maybe<T>.HasNoValue")
                    .Zero("value", () => Keep(Some.HasNoValue))
                    .Zero("none", () => Keep(None.HasNoValue)),
                Member("Maybe<T>.Value")
                    .Zero("value", () => Keep(Some.Value))
                    .NotMeasured("none", Throws),
                Member("Maybe<T>.Equals(Maybe<T>)")
                    .Zero("value and value", () => Keep(Some.Equals(SomeAgain)))
                    .Zero("value and none", () => Keep(Some.Equals(None)))
                    .Zero("none and none", () => Keep(None.Equals(OtherNone)))
                    .Zero("Maybe<Unit>, value and value", () => Keep(UnitSome.Equals(UnitSomeAgain))),
                Member("Maybe<T>.Equals(object)")
                    .Zero("a boxed Maybe", () => Keep(Some.Equals(BoxedSome)))
                    .Zero("another type", () => Keep(Some.Equals(NotAMaybe)))
                    .Zero("null", () => Keep(Some.Equals(null)))
                    .Zero("Maybe<Unit>, a boxed Maybe", () => Keep(UnitSome.Equals(BoxedUnitSome))),
                Member("Maybe<T>.GetHashCode()")
                    .Zero("value", () => Keep(Some.GetHashCode()))
                    .Zero("none", () => Keep(None.GetHashCode()))
                    .Zero("Maybe<Unit>, value", () => Keep(UnitSome.GetHashCode())),
                Member("Maybe<T>.op_Equality(Maybe<T>, Maybe<T>)")
                    .Zero("equal", () => Keep(Some == SomeAgain))
                    .Zero("different", () => Keep(Some == None))
                    .Zero("Maybe<Unit>, equal", () => Keep(UnitSome == UnitSomeAgain)),
                Member("Maybe<T>.op_Inequality(Maybe<T>, Maybe<T>)")
                    .Zero("equal", () => Keep(None != OtherNone))
                    .Zero("different", () => Keep(Some != None))
                    .Zero("Maybe<Unit>, equal", () => Keep(UnitSome != UnitSomeAgain)),
                Member("MaybeExtensions.Deconstruct(Maybe<T>, out bool, out T)")
                    .Zero("value", () => { var (hasValue, value) = Some; Keep(hasValue); Keep(value); })
                    .Zero("none", () => { var (hasValue, value) = None; Keep(hasValue); Keep(value); }),
                Member("Maybe<T>.ToString()")
                    .Bytes(64, "value", () => Keep(Some.ToString())).Note(PrintedBoxedText)
                    .Zero("none", () => Keep(None.ToString())));
        }

        [Test]
        public void Map_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Map(Maybe<TOriginal>, Func<TOriginal, TNew>)")
                    .Zero("value", () => Keep(Some.Map(x => x + 1)))
                    .Zero("none", () => Keep(None.Map(x => x + 1))));
        }

        [Test]
        public void Bind_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Bind(Maybe<TOriginal>, Func<TOriginal, Maybe<TNew>>)")
                    .Zero("value", () => Keep(Some.Bind(x => Maybe<int>.From(x + 1))))
                    .Zero("none", () => Keep(None.Bind(x => Maybe<int>.From(x + 1)))));
        }

        [Test]
        public void Tap_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Tap(Maybe<T>, Action<T>)")
                    .Zero("value", () => Keep(Some.Tap(x => Keep(x))))
                    .Zero("none", () => Keep(None.Tap(x => Keep(x)))));
        }

        [Test]
        public void Match_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Match(Maybe<T>, Func<T, TResult>, Func<TResult>)")
                    .Zero("value", () => Keep(Some.Match(x => x, () => -1)))
                    .Zero("none", () => Keep(None.Match(x => x, () => -1))));
        }

        [Test]
        public void Finally_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Finally(Maybe<T>, Action<Maybe<T>>)")
                    .Zero("value", () => Keep(Some.Finally(m => Keep(m.HasValue))))
                    .Zero("none", () => Keep(None.Finally(m => Keep(m.HasValue)))));
        }

        [Test]
        public void OrElse_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.OrElse(Maybe<T>, Func<Maybe<T>>)")
                    .Zero("value", () => Keep(Some.OrElse(() => SomeAgain)))
                    .Zero("none", () => Keep(None.OrElse(() => SomeAgain))),
                Member("MaybeExtensions.OrElse(Maybe<T>, Func<Result<T, E>>)")
                    .Zero("value", () => Keep(Some.OrElse(() => Err)))
                    .Zero("none", () => Keep(None.OrElse(() => Err))));
        }

        [Test]
        public void ToResult_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.ToResult(Maybe<T>, E)")
                    .Zero("value", () => Keep(Some.ToResult("e1")))
                    .Zero("none", () => Keep(None.ToResult("e1"))));
        }

        [Test]
        public void TryGetValue_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.TryGetValue(Maybe<T>, out T)")
                    .Zero("value", () => Keep(Some.TryGetValue(out _)))
                    .Zero("none", () => Keep(None.TryGetValue(out _))));
        }

        /// <summary>
        /// The liveness helpers (#148) on values that are no Unity objects, which is all that .NET has. What they
        /// do with a Unity object, alive or destroyed, is asserted in Unity by MaybeAliveAllocationTests.
        /// </summary>
        [Test]
        public void Alive_Allocation()
        {
            Check(Sections.Sync,
                Member("Maybe<T>.FromAlive(T)")
                    .Zero("a value", () => Keep(Maybe<int>.FromAlive(1)))
                    .Zero("a nullable value", () => Keep(Maybe<int?>.FromAlive(1)))
                    .Zero("a nullable without a value", () => Keep(Maybe<int?>.FromAlive(null)))
                    .Zero("a reference", () => Keep(Maybe<object>.FromAlive(Plain)))
                    .Zero("a null reference", () => Keep(Maybe<object>.FromAlive(null))),
                Member("MaybeAliveExtensions.WhereAlive(Maybe<T>)")
                    .Zero("value", () => Keep(Some.WhereAlive()))
                    .Zero("a reference", () => Keep(SomeReference.WhereAlive()))
                    .Zero("none", () => Keep(None.WhereAlive())),
                Member("MaybeAliveExtensions.TryGetAlive(Maybe<T>, out T)")
                    .Zero("value", () => Keep(Some.TryGetAlive(out _)))
                    .Zero("a reference", () => Keep(SomeReference.TryGetAlive(out _)))
                    .Zero("none", () => Keep(None.TryGetAlive(out _))));
        }

        /// <summary>
        /// SerializableMaybe (#85) on values that are no Unity objects. Its conversion of a Unity object, alive,
        /// destroyed or unassigned, is asserted in Unity by SerializableMaybeAllocationTests.
        /// </summary>
        [Test]
        public void SerializableMaybe_Allocation()
        {
            Check(Sections.Sync,
                Member("SerializableMaybe<T>..ctor(T)")
                    .Zero("a value", () => Keep(new SerializableMaybe<int>(1)))
                    .Zero("a reference", () => Keep(new SerializableMaybe<object>(Plain))),
                Member("SerializableMaybe<T>.None")
                    .Zero("read", () => Keep(SerializableMaybe<int>.None)),
                Member("SerializableMaybe<T>.ToMaybe()")
                    .Zero("a value", () => Keep(SerializableSome.ToMaybe()))
                    .Zero("toggle off", () => Keep(SerializableMaybe<int>.None.ToMaybe()))
                    .Zero("a reference", () => Keep(SerializableReference.ToMaybe()))
                    .Zero("a null reference", () => Keep(SerializableNull.ToMaybe())));
        }

        [Test]
        public void Select_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeSelectExtensions.Select(Maybe<T>, Func<T, TResult>)")
                    .Zero("value", () => Keep(Some.Select(x => x + 1)))
                    .Zero("none", () => Keep(None.Select(x => x + 1))));
        }

        [Test]
        public void SelectMany_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeSelectManyExtensions.SelectMany(Maybe<T>, Func<T, Maybe<TIntermediate>>, Func<T, TIntermediate, TResult>)")
                    .Zero("value, then value", () => Keep(Some.SelectMany(x => SomeAgain, (x, y) => x + y)))
                    .Zero("value, then none", () => Keep(Some.SelectMany(x => OtherNone, (x, y) => x + y)))
                    .Zero("none", () => Keep(None.SelectMany(x => SomeAgain, (x, y) => x + y))));
        }

        [Test]
        public void Where_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeWhereExtensions.Where(Maybe<T>, Func<T, bool>)")
                    .Zero("value, the predicate holds", () => Keep(Some.Where(x => x > 0)))
                    .Zero("value, the predicate fails", () => Keep(Some.Where(x => x < 0)))
                    .Zero("none", () => Keep(None.Where(x => x > 0))));
        }

        [Test]
        public void Execute_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeUtilExtensions.Execute(Maybe<T>, Action<T>)")
                    .Zero("value", () => Keep(Some.Execute(x => Keep(x))))
                    .Zero("none", () => Keep(None.Execute(x => Keep(x)))),
                Member("MaybeUtilExtensions.ExecuteNoValue(Maybe<T>, Action)")
                    .Zero("value", () => Keep(Some.ExecuteNoValue(() => { })))
                    .Zero("none", () => Keep(None.ExecuteNoValue(() => { }))));
        }

        [Test]
        public void Or_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeUtilExtensions.Or(Maybe<T>, Maybe<T>)")
                    .Zero("value", () => Keep(Some.Or(SomeAgain)))
                    .Zero("none", () => Keep(None.Or(SomeAgain))),
                Member("MaybeUtilExtensions.Or(Maybe<T>, T)")
                    .Zero("value", () => Keep(Some.Or(2)))
                    .Zero("none", () => Keep(None.Or(2))));
        }

        [Test]
        public void GetValueOr_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeUtilExtensions.GetValueOrDefault(Maybe<T>, T)")
                    .Zero("value", () => Keep(Some.GetValueOrDefault(7)))
                    .Zero("none", () => Keep(None.GetValueOrDefault(7))),
                Member("MaybeUtilExtensions.GetValueOrThrow(Maybe<T>, Exception)")
                    .Zero("value", () => Keep(Some.GetValueOrThrow(Missing)))
                    .NotMeasured("none", Throws));
        }

        [Test]
        public void TryFind_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeDictionaryExtensions.TryFind(IDictionary<TKey, TValue>, TKey)")
                    .Zero("the key exists", () => Keep(Lookup.TryFind(1)))
                    .Zero("the key is missing", () => Keep(Lookup.TryFind(9))),
                Member("MaybeDictionaryExtensions.TryFind(Dictionary<TKey, TValue>, TKey)")
                    .Zero("the key exists", () => Keep(LookupDictionary.TryFind(1)))
                    .Zero("the key is missing", () => Keep(LookupDictionary.TryFind(9))),
                Member("MaybeDictionaryExtensions.TryFind(IReadOnlyDictionary<TKey, TValue>, in TKey)")
                    .Zero("the key exists", () => Keep(ReadOnlyLookup.TryFind(1)))
                    .Zero("the key is missing", () => Keep(ReadOnlyLookup.TryFind(9))));
        }

        [Test]
        public void TryFirst_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeEnumerableExtensions.TryFirst(IEnumerable<T>)")
                    .Zero("an array", () => Keep(Numbers.TryFirst()))
                    .Zero("a List<T>", () => Keep(NumberList.TryFirst()))
                    .Zero("an empty array", () => Keep(NoNumbers.TryFirst()))
                    .Bytes(40, "a HashSet<T>", () => Keep(NumberSet.TryFirst())).Note(Enumerator),
                Member("MaybeEnumerableExtensions.TryFirst(IEnumerable<T>, Func<T, bool>)")
                    .Zero("an array, an element matches", () => Keep(Numbers.TryFirst(x => x > 1)))
                    .Zero("an array, no element matches", () => Keep(Numbers.TryFirst(x => x > 9)))
                    .Zero("a List<T>, an element matches", () => Keep(NumberList.TryFirst(x => x > 1)))
                    .Bytes(40, "a HashSet<T>, an element matches", () => Keep(NumberSet.TryFirst(x => x > 1))).Note(Enumerator));
        }

        [Test]
        public void TryLast_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeEnumerableExtensions.TryLast(IEnumerable<T>)")
                    .Zero("an array", () => Keep(Numbers.TryLast()))
                    .Zero("a List<T>", () => Keep(NumberList.TryLast()))
                    .Zero("an empty array", () => Keep(NoNumbers.TryLast()))
                    .Bytes(40, "a HashSet<T>", () => Keep(NumberSet.TryLast())).Note(Enumerator),
                Member("MaybeEnumerableExtensions.TryLast(IEnumerable<T>, Func<T, bool>)")
                    .Zero("an array, an element matches", () => Keep(Numbers.TryLast(x => x > 1)))
                    .Zero("an array, no element matches", () => Keep(Numbers.TryLast(x => x > 9)))
                    .Zero("a List<T>, an element matches", () => Keep(NumberList.TryLast(x => x > 1)))
                    .Bytes(40, "a HashSet<T>, an element matches", () => Keep(NumberSet.TryLast(x => x > 1))).Note(Enumerator));
        }

        [Test]
        public void Choose_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeEnumerableExtensions.Choose(IEnumerable<Maybe<T>>)")
                    .Bytes(56, "an array, the call alone", () => Keep(Maybes.Choose())).Note("the lazy sequence")
                    .Bytes(88, "an array, enumerated", () => Keep(Sum(Maybes.Choose()))).Note("the lazy sequence and the enumerator of the array"),
                Member("MaybeEnumerableExtensions.Choose(IEnumerable<Maybe<T>>, Func<T, TResult>)")
                    .Bytes(72, "an array, the call alone", () => Keep(Maybes.Choose(x => x + 1))).Note("the lazy sequence")
                    .Bytes(104, "an array, enumerated", () => Keep(Sum(Maybes.Choose(x => x + 1)))).Note("the lazy sequence and the enumerator of the array"));
        }

        // ---- the state-passing overloads (#81): a reference state and a ValueTuple state, nothing captured --------

        [Test]
        public void MapState_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Map(Maybe<TOriginal>, TState, Func<TOriginal, TState, TNew>)")
                    .Zero("value, a reference state", () => Keep(Some.Map(RefState, (x, s) => x + s.Bonus)))
                    .Zero("value, a ValueTuple state", () => Keep(Some.Map(TupleState, (x, s) => x + s.Bonus)))
                    .Zero("none, a reference state", () => Keep(None.Map(RefState, (x, s) => x + s.Bonus))));
        }

        [Test]
        public void BindState_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Bind(Maybe<TOriginal>, TState, Func<TOriginal, TState, Maybe<TNew>>)")
                    .Zero("value, a reference state", () => Keep(Some.Bind(RefState, (x, s) => Maybe<int>.From(x + s.Bonus))))
                    .Zero("value, a ValueTuple state", () => Keep(Some.Bind(TupleState, (x, s) => Maybe<int>.From(x + s.Bonus))))
                    .Zero("none, a reference state", () => Keep(None.Bind(RefState, (x, s) => Maybe<int>.From(x + s.Bonus)))));
        }

        [Test]
        public void TapState_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Tap(Maybe<T>, TState, Action<T, TState>)")
                    .Zero("value, a reference state", () => Keep(Some.Tap(RefState, (x, s) => Keep(x + s.Bonus))))
                    .Zero("value, a ValueTuple state", () => Keep(Some.Tap(TupleState, (x, s) => Keep(x + s.Bonus))))
                    .Zero("none, a reference state", () => Keep(None.Tap(RefState, (x, s) => Keep(x + s.Bonus)))));
        }

        [Test]
        public void WhereState_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeWhereExtensions.Where(Maybe<T>, TState, Func<T, TState, bool>)")
                    .Zero("value, the predicate holds, a reference state", () => Keep(Some.Where(RefState, (x, s) => x < s.Bonus)))
                    .Zero("value, the predicate fails, a ValueTuple state", () => Keep(Some.Where(TupleState, (x, s) => x > s.Bonus)))
                    .Zero("none, a reference state", () => Keep(None.Where(RefState, (x, s) => x < s.Bonus))));
        }

        [Test]
        public void MatchState_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.Match(Maybe<T>, TState, Func<T, TState, TResult>, Func<TState, TResult>)")
                    .Zero("value, a reference state", () => Keep(Some.Match(RefState, (x, s) => x + s.Bonus, s => -s.Bonus)))
                    .Zero("value, a ValueTuple state", () => Keep(Some.Match(TupleState, (x, s) => x + s.Bonus, s => -s.Bonus)))
                    .Zero("none, a reference state", () => Keep(None.Match(RefState, (x, s) => x + s.Bonus, s => -s.Bonus))));
        }

        [Test]
        public void ToResultWithState_Allocation()
        {
            Check(Sections.Sync,
                Member("MaybeExtensions.ToResultWith(Maybe<T>, TState, Func<TState, E>)")
                    .Zero("value, a reference state", () => Keep(Some.ToResultWith(RefState, s => s.Bonus)))
                    .Zero("none, a reference state", () => Keep(None.ToResultWith(RefState, s => s.Bonus)))
                    .Zero("none, a ValueTuple state", () => Keep(None.ToResultWith(TupleState, s => s.Label))));
        }
    }
}
