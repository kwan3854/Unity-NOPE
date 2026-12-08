using System;
using System.Collections;
using System.Collections.Generic;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    public sealed class CountingEnumerableTests
    {
        [Test]
        public void Constructor_NullItems_ThrowsArgumentNullException()
        {
            var error = Assert.Throws<ArgumentNullException>(() => new CountingEnumerable<int>(null));

            Assert.That(error.ParamName, Is.EqualTo("items"));
        }

        [Test]
        public void BeforeEnumeration_CountsAreZero_AndNotDisposed()
        {
            var sequence = new CountingEnumerable<int>(10, 20, 30);

            Assert.That(sequence.EnumerationCount, Is.EqualTo(0));
            Assert.That(sequence.ItemsPulled, Is.EqualTo(0));
            Assert.That(sequence.DisposedCount, Is.EqualTo(0));
            Assert.That(sequence.IsDisposed, Is.False);
        }

        [Test]
        public void FullEnumeration_RecordsItemsOrderCountsAndDisposal()
        {
            var sequence = new CountingEnumerable<int>(10, 20, 30);
            var seen = new List<int>();

            foreach (var item in sequence)
            {
                seen.Add(item);
            }

            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, seen);
            Assert.That(sequence.EnumerationCount, Is.EqualTo(1));
            Assert.That(sequence.ItemsPulled, Is.EqualTo(3));
            Assert.That(sequence.DisposedCount, Is.EqualTo(1));
            Assert.That(sequence.IsDisposed, Is.True);
        }

        [Test]
        public void EmptySequence_EnumeratesOnce_PullsZeroItems_AndDisposes()
        {
            var sequence = new CountingEnumerable<int>();
            var seen = new List<int>();

            foreach (var item in sequence)
            {
                seen.Add(item);
            }

            Assert.That(seen, Is.Empty);
            Assert.That(sequence.EnumerationCount, Is.EqualTo(1));
            Assert.That(sequence.ItemsPulled, Is.EqualTo(0));
            Assert.That(sequence.DisposedCount, Is.EqualTo(1));
            Assert.That(sequence.IsDisposed, Is.True);
        }

        [Test]
        public void EarlyBreak_PullsOnlyReadItems_AndDisposesEnumerator()
        {
            var sequence = new CountingEnumerable<int>(10, 20, 30);
            var first = 0;

            foreach (var item in sequence)
            {
                first = item;
                break;
            }

            Assert.That(first, Is.EqualTo(10));
            Assert.That(sequence.EnumerationCount, Is.EqualTo(1));
            Assert.That(sequence.ItemsPulled, Is.EqualTo(1));
            Assert.That(sequence.DisposedCount, Is.EqualTo(1));
            Assert.That(sequence.IsDisposed, Is.True);
        }

        [Test]
        public void MultipleEnumerations_AndDisposeTracking_RequireEveryEnumeratorDisposedOnce()
        {
            var sequence = new CountingEnumerable<int>(1, 2);

            var first = sequence.GetEnumerator();
            Assert.That(sequence.EnumerationCount, Is.EqualTo(1));
            Assert.That(sequence.DisposedCount, Is.EqualTo(0));
            Assert.That(sequence.IsDisposed, Is.False);
            Assert.That(first.MoveNext(), Is.True);
            Assert.That(first.Current, Is.EqualTo(1));

            var second = sequence.GetEnumerator();
            Assert.That(sequence.EnumerationCount, Is.EqualTo(2));
            Assert.That(sequence.IsDisposed, Is.False);

            // Disposing the first enumerator twice must only count once and must not mark the second disposed.
            first.Dispose();
            first.Dispose();
            Assert.That(sequence.DisposedCount, Is.EqualTo(1));
            Assert.That(sequence.IsDisposed, Is.False);

            Assert.That(second.MoveNext(), Is.True);
            Assert.That(second.Current, Is.EqualTo(1));
            Assert.That(second.MoveNext(), Is.True);
            Assert.That(second.Current, Is.EqualTo(2));
            Assert.That(second.MoveNext(), Is.False);
            Assert.That(second.MoveNext(), Is.False);
            Assert.That(sequence.ItemsPulled, Is.EqualTo(3));

            second.Dispose();
            Assert.That(sequence.DisposedCount, Is.EqualTo(2));
            Assert.That(sequence.IsDisposed, Is.True);
        }

        [Test]
        public void NonGenericEnumerator_AndReset_FollowIteratorContract()
        {
            var sequence = new CountingEnumerable<string>("a", "b");
            var enumerator = ((IEnumerable)sequence).GetEnumerator();

            Assert.That(enumerator.MoveNext(), Is.True);
            Assert.That(enumerator.Current, Is.EqualTo("a"));
            Assert.Throws<NotSupportedException>(() => enumerator.Reset());

            ((IDisposable)enumerator).Dispose();
            Assert.That(sequence.EnumerationCount, Is.EqualTo(1));
            Assert.That(sequence.ItemsPulled, Is.EqualTo(1));
            Assert.That(sequence.IsDisposed, Is.True);
        }
    }
}
