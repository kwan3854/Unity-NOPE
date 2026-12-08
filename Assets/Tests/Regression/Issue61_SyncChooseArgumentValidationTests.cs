using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NOPE.Runtime.Core.Maybe;
using NUnit.Framework;

namespace NOPE.Tests.Regression
{
    /// <summary>
    /// #61: the synchronous Choose overloads validate their arguments at the call (like LINQ and like the
    /// asynchronous Choose), and still enumerate lazily: nothing is read and no selector runs before the
    /// result is enumerated, and the selector runs again on every enumeration.
    /// </summary>
    public class Issue61_SyncChooseArgumentValidationTests
    {
        /// <summary>Counts GetEnumerator calls, so a test can see whether the source was read.</summary>
        private sealed class CountingSource : IEnumerable<Maybe<int>>
        {
            private readonly Maybe<int>[] _items;

            public CountingSource(params Maybe<int>[] items)
            {
                _items = items;
            }

            public int Enumerations { get; private set; }

            public IEnumerator<Maybe<int>> GetEnumerator()
            {
                Enumerations++;
                return ((IEnumerable<Maybe<int>>)_items).GetEnumerator();
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        [Test]
        public void Choose_NullSource_ThrowsAtTheCall()
        {
            IEnumerable<Maybe<int>> source = null;

            var ex = Assert.Throws<ArgumentNullException>(() => source.Choose());

            Assert.That(ex.ParamName, Is.EqualTo("source"));
        }

        [Test]
        public void Choose_Selector_NullSource_ThrowsAtTheCall()
        {
            IEnumerable<Maybe<int>> source = null;

            var ex = Assert.Throws<ArgumentNullException>(() => source.Choose(x => x + 1));

            Assert.That(ex.ParamName, Is.EqualTo("source"));
        }

        [Test]
        public void Choose_NullSelector_ThrowsAtTheCall_WithoutReadingTheSource()
        {
            var source = new CountingSource(1, Maybe<int>.None);
            Func<int, int> selector = null;

            var ex = Assert.Throws<ArgumentNullException>(() => source.Choose(selector));

            Assert.That(ex.ParamName, Is.EqualTo("selector"));
            Assert.That(source.Enumerations, Is.EqualTo(0));
        }

        [Test]
        public void Choose_NullSourceAndNullSelector_ReportsTheSourceFirst()
        {
            IEnumerable<Maybe<int>> source = null;
            Func<int, int> selector = null;

            var ex = Assert.Throws<ArgumentNullException>(() => source.Choose(selector));

            Assert.That(ex.ParamName, Is.EqualTo("source"));
        }

        // The two tests below pin what #61 must not change: valid input behaves exactly as in 1.4.1.

        [Test]
        public void Choose_ValidInput_StaysLazy_AndRereadsTheSourcePerEnumeration()
        {
            var source = new CountingSource(1, Maybe<int>.None, 3);

            var result = source.Choose();

            Assert.That(source.Enumerations, Is.EqualTo(0), "nothing is read at the call");
            Assert.That(result.ToArray(), Is.EqualTo(new[] { 1, 3 }));
            Assert.That(result.ToArray(), Is.EqualTo(new[] { 1, 3 }));
            Assert.That(source.Enumerations, Is.EqualTo(2));
        }

        [Test]
        public void Choose_Selector_ValidInput_StaysLazy_AndRunsTheSelectorPerEnumeration()
        {
            var source = new CountingSource(1, Maybe<int>.None, 3);
            var calls = new List<int>();

            var result = source.Choose(x =>
            {
                calls.Add(x);
                return x * 10;
            });

            Assert.That(source.Enumerations, Is.EqualTo(0), "nothing is read at the call");
            Assert.That(calls, Is.Empty, "the selector does not run at the call");
            Assert.That(result.ToArray(), Is.EqualTo(new[] { 10, 30 }));
            Assert.That(result.ToArray(), Is.EqualTo(new[] { 10, 30 }));
            Assert.That(calls, Is.EqualTo(new[] { 1, 3, 1, 3 }));
            Assert.That(source.Enumerations, Is.EqualTo(2));
        }
    }
}
