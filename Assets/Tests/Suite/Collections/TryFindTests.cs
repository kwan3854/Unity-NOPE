using System;
using System.Collections;
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Collections
{
    /// <summary>
    /// MaybeDictionaryExtensions.TryFind (docs/testing/behavior-contract.md, sections 7 and 8 X4/X6).
    /// Covers the synchronous overload and the asynchronous overload in both UniTask and Awaitable flavors,
    /// replacing legacy Maybe_Dictionary_TryFind_Tests.
    /// </summary>
    public sealed class TryFindTests
    {
        private static readonly IDictionary<string, int>[] IntDictionaries =
        {
            new Dictionary<string, int>(),
            new Dictionary<string, int> { { "one", 1 }, { "zero", 0 } },
        };

        private static readonly IDictionary<string, string>[] StringDictionaries =
        {
            new Dictionary<string, string>(),
            new Dictionary<string, string> { { "present", "value" }, { "nullValue", null } },
        };

        // ---- Synchronous ---------------------------------------------------------------------------

        [Test]
        public void TryFind_PresentKey_ReturnsMaybeWithValue()
        {
            IDictionary<string, int> ints = new Dictionary<string, int> { { "one", 1 }, { "zero", 0 } };

            Expect.Equal(ints.TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(ints.TryFind("zero"), Maybe<int>.From(0));

            var payload = new object();
            IDictionary<string, object> objects = new Dictionary<string, object> { { "item", payload } };
            var found = objects.TryFind("item");
            Assert.That(found.HasValue, Is.True);
            Assert.That(found.Value, Is.SameAs(payload));
        }

        [Test]
        public void TryFind_AbsentKey_ReturnsNone()
        {
            IDictionary<string, int> ints = new Dictionary<string, int> { { "one", 1 } };

            var missing = ints.TryFind("two");
            Expect.Equal(missing, Maybe<int>.None);
            Assert.That(missing.HasValue, Is.False);
            Assert.Throws<InvalidOperationException>(() => { var _ = missing.Value; });

            IDictionary<string, int> empty = new Dictionary<string, int>();
            Expect.Equal(empty.TryFind("one"), Maybe<int>.None);
        }

        [Test]
        public void TryFind_KeyMapsToNull_ReturnsNone_X4_Issue62()
        {
            IDictionary<string, string> strings = new Dictionary<string, string> { { "k", null }, { "v", "ok" } };
            Expect.Equal(strings.TryFind("k"), Maybe<string>.None);
            Expect.Equal(strings.TryFind("v"), Maybe<string>.From("ok"));

            IDictionary<string, int?> nullables = new Dictionary<string, int?> { { "k", null }, { "z", 0 } };
            Expect.Equal(nullables.TryFind("k"), Maybe<int?>.None);
            Expect.Equal(nullables.TryFind("z"), Maybe<int?>.From(0));
        }

        [Test]
        public void TryFind_NullDictionary_ThrowsArgumentNullExceptionWithParamName()
        {
            IDictionary<string, int> nullDict = null;

            var error = Assert.Throws<ArgumentNullException>(() => nullDict.TryFind("key"));
            Assert.That(error.ParamName, Is.EqualTo("dict"));
        }

        [Test]
        public void TryFind_NullKey_PropagatesDictionaryException()
        {
            IDictionary<string, int> dict = new Dictionary<string, int> { { "one", 1 } };
            Assert.Throws<ArgumentNullException>(() => dict.TryFind(null));

            // Proves TryFind delegates null-key handling to dict.TryGetValue with no NOPE-side check (kills H15).
            var sentinel = new KeyNotFoundException("stub null-key");
            IDictionary<string, int> throwingStub = NullKeyStubDictionary.Throwing(sentinel);
            var caught = Assert.Throws<KeyNotFoundException>(() => throwingStub.TryFind(null));
            Assert.That(caught, Is.SameAs(sentinel));

            IDictionary<string, int> acceptingStub = NullKeyStubDictionary.Returning(42);
            Expect.Equal(acceptingStub.TryFind(null), Maybe<int>.From(42));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void TryFind_UniTask_SyncEqualsAsync()
        {
            UniTaskEquivalence.Inputs<IDictionary<string, int>, Maybe<int>>(
                "TryFind (present key)",
                IntDictionaries,
                d => d.TryFind("one"),
                d => d.TryFind("one"));

            UniTaskEquivalence.Inputs<IDictionary<string, int>, Maybe<int>>(
                "TryFind (zero value)",
                IntDictionaries,
                d => d.TryFind("zero"),
                d => d.TryFind("zero"));

            UniTaskEquivalence.Inputs<IDictionary<string, int>, Maybe<int>>(
                "TryFind (missing key)",
                IntDictionaries,
                d => d.TryFind("missing"),
                d => d.TryFind("missing"));

            UniTaskEquivalence.Inputs<IDictionary<string, string>, Maybe<string>>(
                "TryFind (null value X4)",
                StringDictionaries,
                d => d.TryFind("nullValue"),
                d => d.TryFind("nullValue"));
        }

        [Test]
        public void TryFind_UniTask_PendingDictionary_ResolvesPresentAbsentAndNullValue()
        {
            var dict = new Dictionary<string, string> { { "k", "v" }, { "n", null } };

            var presentSource = new ManualUniTask<IDictionary<string, string>>();
            var presentProbe = UniTaskProbe.Observe(() => presentSource.Task.TryFind("k"));
            Assert.That(presentProbe.IsPending, Is.True);
            presentSource.SetResult(dict);
            Expect.Equal(presentProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("v")));
            Assert.That(presentSource.AwaitCount, Is.EqualTo(1));

            var missingSource = new ManualUniTask<IDictionary<string, string>>();
            var missingProbe = UniTaskProbe.Observe(() => missingSource.Task.TryFind("missing"));
            Assert.That(missingProbe.IsPending, Is.True);
            missingSource.SetResult(dict);
            Expect.Equal(missingProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Assert.That(missingSource.AwaitCount, Is.EqualTo(1));

            var nullValueSource = new ManualUniTask<IDictionary<string, string>>();
            var nullValueProbe = UniTaskProbe.Observe(() => nullValueSource.Task.TryFind("n"));
            Assert.That(nullValueProbe.IsPending, Is.True);
            nullValueSource.SetResult(dict);
            Expect.Equal(nullValueProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
            Assert.That(nullValueSource.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void TryFind_UniTask_NullAwaitedDictionary_FaultsWithAsyncDictParamNameAndMessage()
        {
            var completedProbe = UniTaskProbe.Observe(() => ManualUniTask<IDictionary<string, int>>.Completed(null).TryFind("key"));
            AssertFaultedNullDict(completedProbe);

            var pending = new ManualUniTask<IDictionary<string, int>>();
            var pendingProbe = UniTaskProbe.Observe(() => pending.Task.TryFind("key"));
            Assert.That(pendingProbe.IsPending, Is.True);
            pending.SetResult(null);
            AssertFaultedNullDict(pendingProbe);
            Assert.That(pending.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void TryFind_UniTask_NullKey_FaultsWithDictionaryException()
        {
            IDictionary<string, int> dict = new Dictionary<string, int> { { "one", 1 } };

            var completed = UniTaskProbe.Observe(() => ManualUniTask<IDictionary<string, int>>.Completed(dict).TryFind(null));
            Assert.That(completed.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(completed.Outcome.Exception, Is.TypeOf<ArgumentNullException>());

            var pending = new ManualUniTask<IDictionary<string, int>>();
            var pendingProbe = UniTaskProbe.Observe(() => pending.Task.TryFind(null));
            Assert.That(pendingProbe.IsPending, Is.True);
            pending.SetResult(dict);
            Assert.That(pendingProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(pendingProbe.Outcome.Exception, Is.TypeOf<ArgumentNullException>());
            Assert.That(pending.AwaitCount, Is.EqualTo(1));

            // Proves async TryFind delegates null-key handling to dict.TryGetValue with no NOPE-side check.
            var sentinel = new KeyNotFoundException("stub null-key unitask");
            IDictionary<string, int> throwingStub = NullKeyStubDictionary.Throwing(sentinel);
            Expect.Equal(
                UniTaskProbe.Observe(() => ManualUniTask<IDictionary<string, int>>.Completed(throwingStub).TryFind(null)).Outcome,
                Outcome<Maybe<int>>.Faulted(sentinel));

            var pendingStub = new ManualUniTask<IDictionary<string, int>>();
            var pendingStubProbe = UniTaskProbe.Observe(() => pendingStub.Task.TryFind(null));
            pendingStub.SetResult(throwingStub);
            Expect.Equal(pendingStubProbe.Outcome, Outcome<Maybe<int>>.Faulted(sentinel));
            Assert.That(pendingStub.AwaitCount, Is.EqualTo(1));

            IDictionary<string, int> acceptingStub = NullKeyStubDictionary.Returning(42);
            Expect.Equal(
                UniTaskProbe.Observe(() => ManualUniTask<IDictionary<string, int>>.Completed(acceptingStub).TryFind(null)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void TryFind_Awaitable_SyncEqualsAsync()
        {
            AwaitableEquivalence.Inputs<IDictionary<string, int>, Maybe<int>>(
                "TryFind (present key)",
                IntDictionaries,
                d => d.TryFind("one"),
                d => d.TryFind("one"));

            AwaitableEquivalence.Inputs<IDictionary<string, int>, Maybe<int>>(
                "TryFind (zero value)",
                IntDictionaries,
                d => d.TryFind("zero"),
                d => d.TryFind("zero"));

            AwaitableEquivalence.Inputs<IDictionary<string, int>, Maybe<int>>(
                "TryFind (missing key)",
                IntDictionaries,
                d => d.TryFind("missing"),
                d => d.TryFind("missing"));

            AwaitableEquivalence.Inputs<IDictionary<string, string>, Maybe<string>>(
                "TryFind (null value X4)",
                StringDictionaries,
                d => d.TryFind("nullValue"),
                d => d.TryFind("nullValue"));
        }

        [Test]
        public void TryFind_Awaitable_PendingDictionary_ResolvesPresentAbsentAndNullValue()
        {
            var dict = new Dictionary<string, string> { { "k", "v" }, { "n", null } };

            var presentSource = new ManualAwaitable<IDictionary<string, string>>();
            var presentProbe = AwaitableProbe.Observe(() => presentSource.Task.TryFind("k"));
            Assert.That(presentProbe.IsPending, Is.True);
            presentSource.SetResult(dict);
            Expect.Equal(presentProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("v")));

            var missingSource = new ManualAwaitable<IDictionary<string, string>>();
            var missingProbe = AwaitableProbe.Observe(() => missingSource.Task.TryFind("missing"));
            Assert.That(missingProbe.IsPending, Is.True);
            missingSource.SetResult(dict);
            Expect.Equal(missingProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var nullValueSource = new ManualAwaitable<IDictionary<string, string>>();
            var nullValueProbe = AwaitableProbe.Observe(() => nullValueSource.Task.TryFind("n"));
            Assert.That(nullValueProbe.IsPending, Is.True);
            nullValueSource.SetResult(dict);
            Expect.Equal(nullValueProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));
        }

        [Test]
        public void TryFind_Awaitable_NullAwaitedDictionary_FaultsWithAsyncDictParamNameAndMessage()
        {
            var completedProbe = AwaitableProbe.Observe(() => ManualAwaitable<IDictionary<string, int>>.Completed(null).TryFind("key"));
            AssertFaultedNullDict(completedProbe);

            var pending = new ManualAwaitable<IDictionary<string, int>>();
            var pendingProbe = AwaitableProbe.Observe(() => pending.Task.TryFind("key"));
            Assert.That(pendingProbe.IsPending, Is.True);
            pending.SetResult(null);
            AssertFaultedNullDict(pendingProbe);
        }

        [Test]
        public void TryFind_Awaitable_NullKey_FaultsWithDictionaryException()
        {
            IDictionary<string, int> dict = new Dictionary<string, int> { { "one", 1 } };

            var completed = AwaitableProbe.Observe(() => ManualAwaitable<IDictionary<string, int>>.Completed(dict).TryFind(null));
            Assert.That(completed.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(completed.Outcome.Exception, Is.TypeOf<ArgumentNullException>());

            var pending = new ManualAwaitable<IDictionary<string, int>>();
            var pendingProbe = AwaitableProbe.Observe(() => pending.Task.TryFind(null));
            Assert.That(pendingProbe.IsPending, Is.True);
            pending.SetResult(dict);
            Assert.That(pendingProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(pendingProbe.Outcome.Exception, Is.TypeOf<ArgumentNullException>());

            // Proves async TryFind delegates null-key handling to dict.TryGetValue with no NOPE-side check.
            var sentinel = new KeyNotFoundException("stub null-key awaitable");
            IDictionary<string, int> throwingStub = NullKeyStubDictionary.Throwing(sentinel);
            Expect.Equal(
                AwaitableProbe.Observe(() => ManualAwaitable<IDictionary<string, int>>.Completed(throwingStub).TryFind(null)).Outcome,
                Outcome<Maybe<int>>.Faulted(sentinel));

            var pendingStub = new ManualAwaitable<IDictionary<string, int>>();
            var pendingStubProbe = AwaitableProbe.Observe(() => pendingStub.Task.TryFind(null));
            pendingStub.SetResult(throwingStub);
            Expect.Equal(pendingStubProbe.Outcome, Outcome<Maybe<int>>.Faulted(sentinel));

            IDictionary<string, int> acceptingStub = NullKeyStubDictionary.Returning(42);
            Expect.Equal(
                AwaitableProbe.Observe(() => ManualAwaitable<IDictionary<string, int>>.Completed(acceptingStub).TryFind(null)).Outcome,
                Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
        }
#endif

#if NOPE_UNITASK || NOPE_AWAITABLE
        private static void AssertFaultedNullDict(Probe<Maybe<int>> probe)
        {
            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(probe.Outcome.Exception, Is.TypeOf<ArgumentNullException>());
            var error = (ArgumentNullException)probe.Outcome.Exception;
            Assert.That(error.ParamName, Is.EqualTo("asyncDict"));
            Assert.That(error.Message, Does.StartWith("The awaited dictionary was null."));
        }
#endif

        /// <summary>
        /// Minimal <see cref="IDictionary{TKey, TValue}"/> stub whose <see cref="TryGetValue"/> either throws a
        /// caller-supplied sentinel exception or returns a value for a <c>null</c> key.
        /// </summary>
        private sealed class NullKeyStubDictionary : IDictionary<string, int>
        {
            private readonly Exception _onNullKey;
            private readonly int _nullKeyValue;

            private NullKeyStubDictionary(Exception onNullKey, int nullKeyValue)
            {
                _onNullKey = onNullKey;
                _nullKeyValue = nullKeyValue;
            }

            public static NullKeyStubDictionary Throwing(Exception exception) => new NullKeyStubDictionary(exception, 0);

            public static NullKeyStubDictionary Returning(int value) => new NullKeyStubDictionary(null, value);

            public bool TryGetValue(string key, out int value)
            {
                if (key == null)
                {
                    if (_onNullKey != null) throw _onNullKey;
                    value = _nullKeyValue;
                    return true;
                }

                value = 0;
                return false;
            }

            public int this[string key] { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public ICollection<string> Keys => Array.Empty<string>();
            public ICollection<int> Values => Array.Empty<int>();
            public int Count => 0;
            public bool IsReadOnly => true;
            public void Add(string key, int value) => throw new NotSupportedException();
            public void Add(KeyValuePair<string, int> item) => throw new NotSupportedException();
            public void Clear() => throw new NotSupportedException();
            public bool Contains(KeyValuePair<string, int> item) => false;
            public bool ContainsKey(string key) => false;
            public void CopyTo(KeyValuePair<string, int>[] array, int arrayIndex) => throw new NotSupportedException();
            public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => ((IEnumerable<KeyValuePair<string, int>>)Array.Empty<KeyValuePair<string, int>>()).GetEnumerator();
            public bool Remove(string key) => throw new NotSupportedException();
            public bool Remove(KeyValuePair<string, int> item) => throw new NotSupportedException();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
