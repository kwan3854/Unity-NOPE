using System;
using System.Collections;
using System.Collections.Generic;

namespace NOPE.TestKit
{
    /// <summary>
    /// Sequence test double that records how many times it was enumerated, how many items were pulled
    /// (successful <see cref="IEnumerator.MoveNext"/> calls) and whether every enumerator it handed out
    /// was disposed.
    /// </summary>
    public sealed class CountingEnumerable<T> : IEnumerable<T>
    {
        private readonly T[] _items;

        public CountingEnumerable(params T[] items)
        {
            _items = items ?? throw new ArgumentNullException(nameof(items));
        }

        /// <summary>How many times <see cref="GetEnumerator"/> was called.</summary>
        public int EnumerationCount { get; private set; }

        /// <summary>How many items were pulled across all enumerations (successful <c>MoveNext</c> calls).</summary>
        public int ItemsPulled { get; private set; }

        /// <summary>How many distinct enumerators obtained from this sequence have been disposed.</summary>
        public int DisposedCount { get; private set; }

        /// <summary>True once enumerated at least once and every enumerator has been disposed.</summary>
        public bool IsDisposed => EnumerationCount > 0 && DisposedCount == EnumerationCount;

        public IEnumerator<T> GetEnumerator()
        {
            EnumerationCount++;
            return new Enumerator(this);
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        private sealed class Enumerator : IEnumerator<T>
        {
            private readonly CountingEnumerable<T> _owner;
            private int _index = -1;
            private bool _disposed;

            public Enumerator(CountingEnumerable<T> owner)
            {
                _owner = owner;
            }

            public T Current => _owner._items[_index];

            object IEnumerator.Current => Current;

            public bool MoveNext()
            {
                var next = _index + 1;
                if (next >= _owner._items.Length) return false;
                _index = next;
                _owner.ItemsPulled++;
                return true;
            }

            public void Reset() => throw new NotSupportedException();

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _owner.DisposedCount++;
            }
        }
    }
}
