using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Collections
{
    /// <summary>
    /// The list fast paths of #103 inside the synchronous TryFirst and TryLast (docs/testing/behavior-contract.md,
    /// section 7). Without a predicate, an IList&lt;T&gt; or IReadOnlyList&lt;T&gt; is read by index and never enumerated.
    /// With a predicate, an array is read by index and a List&lt;T&gt; through its struct enumerator: the predicate sees
    /// the same elements in the same order as before, and a List&lt;T&gt; that changes under it still throws. The
    /// allocation suite pins the 0 B.
    /// </summary>
    public sealed class ListFastPathTests
    {
        // ---- Without a predicate: read by index -------------------------------------------------

        [Test]
        public void TryFirstAndTryLast_ArraysAndLists_ReturnTheEnds()
        {
            Expect.Equal(new[] { 10, 20, 30 }.TryFirst(), Maybe<int>.From(10));
            Expect.Equal(new[] { 10, 20, 30 }.TryLast(), Maybe<int>.From(30));
            Expect.Equal(new[] { 10 }.TryLast(), Maybe<int>.From(10));
            Expect.Equal(new List<int> { 10, 20, 30 }.TryFirst(), Maybe<int>.From(10));
            Expect.Equal(new List<int> { 10, 20, 30 }.TryLast(), Maybe<int>.From(30));
            Expect.Equal(new ReadOnlyCollection<int>(new[] { 1, 2 }).TryLast(), Maybe<int>.From(2));

            Expect.Equal(Array.Empty<int>().TryFirst(), Maybe<int>.None);
            Expect.Equal(Array.Empty<int>().TryLast(), Maybe<int>.None);
            Expect.Equal(new List<int>().TryFirst(), Maybe<int>.None);
            Expect.Equal(new List<int>().TryLast(), Maybe<int>.None);
        }

        [Test]
        public void TryFirstAndTryLast_NullAtTheEnd_GiveNone_X4_Issue62()
        {
            // Documented, not changed by #103: a null element and an empty list both give None.
            Expect.Equal(new string[] { null, "after" }.TryFirst(), Maybe<string>.None);
            Expect.Equal(new List<string> { "before", null }.TryLast(), Maybe<string>.None);
            Expect.Equal(new ReadOnlyOnlyList<string>(null, "after").TryFirst(), Maybe<string>.None);
            Expect.Equal(new ReadOnlyOnlyList<string>("before", null).TryLast(), Maybe<string>.None);
        }

        [Test]
        public void TryFirstAndTryLast_AnIListThatIsNotAnIReadOnlyList_IsReadByIndex()
        {
            var list = new IndexedList<int>(new[] { 1, 2, 3 });

            Expect.Equal(list.TryFirst(), Maybe<int>.From(1));
            Expect.Equal(list.TryLast(), Maybe<int>.From(3));
            Assert.That(list.Enumerations, Is.Zero);
            Assert.That(list.IndexReads, Is.EqualTo(2));

            var empty = new IndexedList<int>(new int[0]);
            Expect.Equal(empty.TryFirst(), Maybe<int>.None);
            Expect.Equal(empty.TryLast(), Maybe<int>.None);
            Assert.That(empty.Enumerations, Is.Zero);
            Assert.That(empty.IndexReads, Is.Zero);
        }

        [Test]
        public void TryFirstAndTryLast_AnIReadOnlyListThatIsNotAnIList_IsReadByIndex()
        {
            var list = new ReadOnlyOnlyList<int>(1, 2, 3);

            Expect.Equal(list.TryFirst(), Maybe<int>.From(1));
            Expect.Equal(list.TryLast(), Maybe<int>.From(3));
            Assert.That(list.Enumerations, Is.Zero);
            Assert.That(list.IndexReads, Is.EqualTo(2));

            var single = new ReadOnlyOnlyList<int>(7);
            Expect.Equal(single.TryFirst(), Maybe<int>.From(7));
            Expect.Equal(single.TryLast(), Maybe<int>.From(7));

            var empty = new ReadOnlyOnlyList<int>();
            Expect.Equal(empty.TryFirst(), Maybe<int>.None);
            Expect.Equal(empty.TryLast(), Maybe<int>.None);
            Assert.That(empty.Enumerations, Is.Zero);
            Assert.That(empty.IndexReads, Is.Zero);
        }

        [Test]
        public void TryFirstAndTryLast_AListWhoseIndexerDisagreesWithItsEnumerator_ReturnWhatTheIndexerSays_Issue103()
        {
            // Behaviour note of #103, pinned on purpose: the contract of LINQ's First() and Last(). Until 1.7.0 these
            // read the enumerator; a list whose indexer and enumerator agree, as every list of the BCL, gives the same.
            var list = new IndexedList<int>(new[] { 1, 2, 3 }, enumerated: new[] { 7, 8, 9 });

            Expect.Equal(list.TryFirst(), Maybe<int>.From(1));
            Expect.Equal(list.TryLast(), Maybe<int>.From(3));
            Assert.That(list.Enumerations, Is.Zero);
        }

        [Test]
        public void TryFirstAndTryLast_ATypeThatIsBothKindsOfList_IsReadThroughIList()
        {
            var both = new BothKindsOfList();

            Expect.Equal(both.TryFirst(), Maybe<int>.From(BothKindsOfList.ThroughIList));
            Expect.Equal(both.TryLast(), Maybe<int>.From(BothKindsOfList.ThroughIList));
        }

        // ---- With a predicate: arrays by index, List<T> through its struct enumerator -----------

        [Test]
        public void TryFirstAndTryLast_WithPredicate_ArraysAndLists_SeeEveryElementInOrder()
        {
            foreach (var source in new IEnumerable<int>[] { new[] { 5, 8, 13, 21 }, new List<int> { 5, 8, 13, 21 } })
            {
                var firstSeen = new List<int>();
                Expect.Equal(source.TryFirst(x => { firstSeen.Add(x); return x > 6; }), Maybe<int>.From(8));
                Assert.That(firstSeen, Is.EqualTo(new[] { 5, 8 }), "TryFirst stops at the first match");

                var lastSeen = new List<int>();
                Expect.Equal(source.TryLast(x => { lastSeen.Add(x); return x < 20; }), Maybe<int>.From(13));
                Assert.That(lastSeen, Is.EqualTo(new[] { 5, 8, 13, 21 }), "TryLast runs the predicate once per element, in order");

                Expect.Equal(source.TryFirst(x => x > 100), Maybe<int>.None);
                Expect.Equal(source.TryLast(x => x > 100), Maybe<int>.None);
            }

            Expect.Equal(new int[0].TryFirst(x => true), Maybe<int>.None);
            Expect.Equal(new int[0].TryLast(x => true), Maybe<int>.None);
            Expect.Equal(new List<int>().TryFirst(x => true), Maybe<int>.None);
            Expect.Equal(new List<int>().TryLast(x => true), Maybe<int>.None);
        }

        [Test]
        public void TryFirstAndTryLast_WithPredicate_NullMatches_GiveNone_X4_Issue62()
        {
            Expect.Equal(new[] { "a", null, "b" }.TryFirst(x => x != "a"), Maybe<string>.None);
            Expect.Equal(new List<string> { "a", null, "b" }.TryFirst(x => x != "a"), Maybe<string>.None);
            Expect.Equal(new[] { "a", "b", null }.TryLast(x => true), Maybe<string>.None);
            Expect.Equal(new List<string> { "a", "b", null }.TryLast(x => true), Maybe<string>.None);
        }

        [Test]
        public void TryFirstAndTryLast_WithPredicate_ACovariantArray_IsReadByIndex()
        {
            IEnumerable<object> covariant = new[] { "a", "bb", "ccc" };

            Expect.Equal(covariant.TryFirst(x => ((string)x).Length > 1), Maybe<object>.From("bb"));
            Expect.Equal(covariant.TryLast(x => ((string)x).Length < 3), Maybe<object>.From("bb"));
            Expect.Equal(covariant.TryFirst(), Maybe<object>.From("a"));
            Expect.Equal(covariant.TryLast(), Maybe<object>.From("ccc"));
        }

        [Test]
        public void TryFirstAndTryLast_WithPredicate_AListChangedByThePredicate_StillThrows()
        {
            // As before #103: List<T>'s enumerator, boxed then and a struct now, checks the list's version.
            var growing = new List<int> { 1, 2, 3 };
            Assert.Throws<InvalidOperationException>(() => growing.TryFirst(x => { growing.Add(x); return false; }));

            var shrinking = new List<int> { 1, 2, 3 };
            Assert.Throws<InvalidOperationException>(() => shrinking.TryLast(x => { shrinking.Remove(3); return false; }));
        }

        [Test]
        public void TryFirstAndTryLast_WithPredicate_AListSubclassThatReimplementsGetEnumerator_UsesListsEnumerator_Issue103()
        {
            // Behaviour note of #103, pinned on purpose: a List<T> is enumerated through List<T>.GetEnumerator(), as a
            // foreach over the subclass does. Until 1.7.0 it was enumerated through IEnumerable<T>, so a
            // re-implementation of IEnumerable<T>.GetEnumerator ran. Without a predicate the list is read by index.
            var list = new ReimplementingList { 1, 2, 3 };

            Expect.Equal(list.TryFirst(x => x > 1), Maybe<int>.From(2));
            Expect.Equal(list.TryLast(x => x > 0), Maybe<int>.From(3));
            Assert.That(list.Reimplementations, Is.Zero);

            Expect.Equal(((IEnumerable<int>)list).TryFirst(x => x > 1), Maybe<int>.From(2));
            Assert.That(list.Reimplementations, Is.Zero, "the declared type does not matter: the object is a List<T>");
        }

        /// <summary>An IList&lt;T&gt; that is not an IReadOnlyList&lt;T&gt;, and counts how it is read.</summary>
        private sealed class IndexedList<T> : IList<T>
        {
            private readonly T[] _indexed;
            private readonly T[] _enumerated;

            public IndexedList(T[] indexed, T[] enumerated = null)
            {
                _indexed = indexed;
                _enumerated = enumerated ?? indexed;
            }

            public int IndexReads { get; private set; }

            public int Enumerations { get; private set; }

            public int Count => _indexed.Length;

            public bool IsReadOnly => true;

            public T this[int index]
            {
                get
                {
                    IndexReads++;
                    return _indexed[index];
                }
                set => throw new NotSupportedException();
            }

            public IEnumerator<T> GetEnumerator()
            {
                Enumerations++;
                return ((IEnumerable<T>)_enumerated).GetEnumerator();
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            public int IndexOf(T item) => throw new NotSupportedException();

            public void Insert(int index, T item) => throw new NotSupportedException();

            public void RemoveAt(int index) => throw new NotSupportedException();

            public void Add(T item) => throw new NotSupportedException();

            public void Clear() => throw new NotSupportedException();

            public bool Contains(T item) => throw new NotSupportedException();

            public void CopyTo(T[] array, int arrayIndex) => throw new NotSupportedException();

            public bool Remove(T item) => throw new NotSupportedException();
        }

        /// <summary>An IReadOnlyList&lt;T&gt; that is not an IList&lt;T&gt;, and counts how it is read.</summary>
        private sealed class ReadOnlyOnlyList<T> : IReadOnlyList<T>
        {
            private readonly T[] _items;

            public ReadOnlyOnlyList(params T[] items)
            {
                _items = items;
            }

            public int IndexReads { get; private set; }

            public int Enumerations { get; private set; }

            public int Count => _items.Length;

            public T this[int index]
            {
                get
                {
                    IndexReads++;
                    return _items[index];
                }
            }

            public IEnumerator<T> GetEnumerator()
            {
                Enumerations++;
                return ((IEnumerable<T>)_items).GetEnumerator();
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        /// <summary>Both kinds of list, with indexers that answer differently.</summary>
        private sealed class BothKindsOfList : IList<int>, IReadOnlyList<int>
        {
            public const int ThroughIList = 1;
            public const int ThroughIReadOnlyList = 2;

            public int Count => 1;

            public bool IsReadOnly => true;

            int IList<int>.this[int index]
            {
                get => ThroughIList;
                set => throw new NotSupportedException();
            }

            int IReadOnlyList<int>.this[int index] => ThroughIReadOnlyList;

            public IEnumerator<int> GetEnumerator() => throw new NotSupportedException();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            public int IndexOf(int item) => throw new NotSupportedException();

            public void Insert(int index, int item) => throw new NotSupportedException();

            public void RemoveAt(int index) => throw new NotSupportedException();

            public void Add(int item) => throw new NotSupportedException();

            public void Clear() => throw new NotSupportedException();

            public bool Contains(int item) => throw new NotSupportedException();

            public void CopyTo(int[] array, int arrayIndex) => throw new NotSupportedException();

            public bool Remove(int item) => throw new NotSupportedException();
        }

        /// <summary>A List&lt;T&gt; that lists IEnumerable&lt;T&gt; again and re-implements GetEnumerator.</summary>
        private sealed class ReimplementingList : List<int>, IEnumerable<int>
        {
            public int Reimplementations { get; private set; }

            IEnumerator<int> IEnumerable<int>.GetEnumerator()
            {
                Reimplementations++;
                return GetEnumerator();
            }
        }
    }
}
