using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq.Expressions;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Collections
{
    /// <summary>
    /// The TryFind overloads that #103 adds, for <c>Dictionary&lt;TKey, TValue&gt;</c> and
    /// <c>IReadOnlyDictionary&lt;TKey, TValue&gt;</c> (docs/testing/behavior-contract.md, sections 7 and 10), and where a
    /// call binds, pinned by what it returns. These calls compile in every build, Unity's included, so a compiler that
    /// made one of them CS0121 fails the build. dotnet/tests/NOPE.Analyzers.Tests/CollectionHelperBindingTests pins the
    /// overload of each call on Roslyn 3.8, 4.3 and 5.6.
    /// </summary>
    public sealed class TryFindOverloadTests
    {
        // ---- Dictionary<TKey, TValue> -------------------------------------------------------------

        [Test]
        public void TryFind_Dictionary_PresentAbsentAndNullValue()
        {
            var ints = new Dictionary<string, int> { { "one", 1 }, { "zero", 0 } };
            Expect.Equal(ints.TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(ints.TryFind("zero"), Maybe<int>.From(0));
            Expect.Equal(ints.TryFind("two"), Maybe<int>.None);
            Expect.Equal(new Dictionary<string, int>().TryFind("one"), Maybe<int>.None);

            var payload = new object();
            var found = new Dictionary<string, object> { { "item", payload } }.TryFind("item");
            Assert.That(found.HasValue, Is.True);
            Assert.That(found.Value, Is.SameAs(payload));

            // X4 (#62): a key that maps to null gives None.
            var strings = new Dictionary<string, string> { { "k", null }, { "v", "ok" } };
            Expect.Equal(strings.TryFind("k"), Maybe<string>.None);
            Expect.Equal(strings.TryFind("v"), Maybe<string>.From("ok"));
        }

        [Test]
        public void TryFind_Dictionary_UsesTheDictionarysComparer()
        {
            var ignoringCase = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "one", 1 } };

            Expect.Equal(ignoringCase.TryFind("ONE"), Maybe<int>.From(1));
        }

        [Test]
        public void TryFind_Dictionary_NullDictionaryOrKey_Throws()
        {
            Dictionary<string, int> nullDict = null;
            var error = Assert.Throws<ArgumentNullException>(() => nullDict.TryFind("key"));
            Assert.That(error.ParamName, Is.EqualTo("dict"));

            // A null key throws what the dictionary throws, as through IDictionary.
            var keyError = Assert.Throws<ArgumentNullException>(() => new Dictionary<string, int>().TryFind(null));
            Assert.That(keyError.ParamName, Is.EqualTo("key"));
        }

        [Test]
        public void TryFind_DerivedDictionary_FindsLikeTheBase()
        {
            var derived = new DerivedDictionary { { "one", 1 } };

            Expect.Equal(derived.TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(derived.TryFind("two"), Maybe<int>.None);
        }

        [Test]
        public void TryFind_ADictionarySubclassThatReimplementsIDictionaryTryGetValue_CallsDictionaryTryGetValue_Issue103()
        {
            // Behaviour note of #103, pinned on purpose. Until 1.7.0 a Dictionary argument bound to the IDictionary
            // overload, so TryFind reached a re-implementation of IDictionary<,>.TryGetValue. Now it binds to the
            // Dictionary overload, which calls Dictionary.TryGetValue, as a direct call on the subclass does.
            var reimplementing = new ReimplementingDictionary { { "one", 1 } };
            Assert.That(((IDictionary<string, int>)reimplementing).TryGetValue("one", out var throughInterface), Is.True);
            Assert.That(throughInterface, Is.EqualTo(ReimplementingDictionary.Reimplemented));

            Expect.Equal(reimplementing.TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(((IDictionary<string, int>)reimplementing).TryFind("one"), Maybe<int>.From(ReimplementingDictionary.Reimplemented));
        }

        // ---- IReadOnlyDictionary<TKey, TValue> ----------------------------------------------------

        [Test]
        public void TryFind_ReadOnlyDictionary_PresentAbsentAndNullValue()
        {
            IReadOnlyDictionary<string, int> ints = new Dictionary<string, int> { { "one", 1 }, { "zero", 0 } };
            Expect.Equal(ints.TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(ints.TryFind("zero"), Maybe<int>.From(0));
            Expect.Equal(ints.TryFind("two"), Maybe<int>.None);

            var key = "one";
            Expect.Equal(ints.TryFind(in key), Maybe<int>.From(1));

            IReadOnlyDictionary<string, string> strings = new Dictionary<string, string> { { "k", null }, { "v", "ok" } };
            Expect.Equal(strings.TryFind("k"), Maybe<string>.None);
            Expect.Equal(strings.TryFind("v"), Maybe<string>.From("ok"));
        }

        [Test]
        public void TryFind_ATypeThatIsOnlyAReadOnlyDictionary_Compiles()
        {
            // Did not compile before #103.
            var readOnly = new ReadOnlyOnly("one", 1);

            Expect.Equal(readOnly.TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(readOnly.TryFind("two"), Maybe<int>.None);
        }

        [Test]
        public void TryFind_ReadOnlyDictionary_NullDictionary_ThrowsWithParamName()
        {
            IReadOnlyDictionary<string, int> nullDict = null;

            var error = Assert.Throws<ArgumentNullException>(() => nullDict.TryFind("key"));
            Assert.That(error.ParamName, Is.EqualTo("dict"));
        }

        // ---- Types that implement both interfaces keep the IDictionary overload ------------------

        [Test]
        public void TryFind_ATypeThatImplementsBothInterfaces_BindsToTheIDictionaryOverload_Issue103()
        {
            // The IDictionary overload asks IDictionary<,>.TryGetValue, the IReadOnlyDictionary overload asks
            // IReadOnlyDictionary<,>.TryGetValue; this type answers differently, so the value says which one ran.
            var both = new BothInterfaces();

            Expect.Equal(both.TryFind("key"), Maybe<int>.From(BothInterfaces.ThroughIDictionary));
            Expect.Equal(MaybeDictionaryExtensions.TryFind(both, "key"), Maybe<int>.From(BothInterfaces.ThroughIDictionary));
            Expect.Equal(((IReadOnlyDictionary<string, int>)both).TryFind("key"), Maybe<int>.From(BothInterfaces.ThroughIReadOnlyDictionary));
        }

        [Test]
        public void TryFind_BclDictionariesThatImplementBothInterfaces_StillCompileAndFind()
        {
            var source = new Dictionary<string, int> { { "one", 1 } };

            Expect.Equal(new SortedDictionary<string, int>(source).TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(new SortedDictionary<string, int>(source).TryFind("two"), Maybe<int>.None);
            Expect.Equal(new ConcurrentDictionary<string, int>(source).TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(new ReadOnlyDictionary<string, int>(source).TryFind("one"), Maybe<int>.From(1));
            Expect.Equal(new SortedList<string, int>(source).TryFind("one"), Maybe<int>.From(1));
        }

        [Test]
        public void TryFind_EachReceiver_BindsToTheExpectedOverload_Issue103()
        {
            // The overload each receiver binds to, read from an expression tree (never compiled, so this also runs
            // under IL2CPP). Unity's compiler builds these trees, so a Unity build pins the in tie-break too. The
            // IReadOnlyDictionary overload is the only candidate for its receivers; the tests above pin it by return
            // value. (An expression tree may call it without `in`, but not with an explicit `in` argument: CS8153.)
            var source = new Dictionary<string, int> { { "one", 1 } };
            IDictionary<string, int> asInterface = source;
            var derived = new DerivedDictionary();
            var sorted = new SortedDictionary<string, int>(source);
            var concurrent = new ConcurrentDictionary<string, int>(source);
            var readOnly = new ReadOnlyDictionary<string, int>(source);
            var sortedList = new SortedList<string, int>(source);
            var both = new BothInterfaces();

            AssertReceiver(() => source.TryFind("one"), typeof(Dictionary<string, int>));
            AssertReceiver(() => derived.TryFind("one"), typeof(Dictionary<string, int>));
            AssertReceiver(() => asInterface.TryFind("one"), typeof(IDictionary<string, int>));
            AssertReceiver(() => sorted.TryFind("one"), typeof(IDictionary<string, int>));
            AssertReceiver(() => concurrent.TryFind("one"), typeof(IDictionary<string, int>));
            AssertReceiver(() => readOnly.TryFind("one"), typeof(IDictionary<string, int>));
            AssertReceiver(() => sortedList.TryFind("one"), typeof(IDictionary<string, int>));
            AssertReceiver(() => both.TryFind("one"), typeof(IDictionary<string, int>));
            AssertReceiver(() => MaybeDictionaryExtensions.TryFind(sorted, "one"), typeof(IDictionary<string, int>));
        }

        private static void AssertReceiver(Expression<Func<Maybe<int>>> call, Type receiver)
        {
            var parameters = ((MethodCallExpression)call.Body).Method.GetParameters();
            Assert.That(parameters[0].ParameterType, Is.EqualTo(receiver), call.ToString());
            Assert.That(parameters[1].ParameterType.IsByRef, Is.False, call.ToString());
        }

        private sealed class DerivedDictionary : Dictionary<string, int>
        {
        }

        private sealed class ReimplementingDictionary : Dictionary<string, int>, IDictionary<string, int>
        {
            public const int Reimplemented = -7;

            bool IDictionary<string, int>.TryGetValue(string key, out int value)
            {
                value = Reimplemented;
                return true;
            }
        }

        private sealed class ReadOnlyOnly : IReadOnlyDictionary<string, int>
        {
            private readonly Dictionary<string, int> _inner;

            public ReadOnlyOnly(string key, int value)
            {
                _inner = new Dictionary<string, int> { { key, value } };
            }

            public int this[string key] => _inner[key];

            public IEnumerable<string> Keys => _inner.Keys;

            public IEnumerable<int> Values => _inner.Values;

            public int Count => _inner.Count;

            public bool ContainsKey(string key) => _inner.ContainsKey(key);

            public bool TryGetValue(string key, out int value) => _inner.TryGetValue(key, out value);

            public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => _inner.GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private sealed class BothInterfaces : IDictionary<string, int>, IReadOnlyDictionary<string, int>
        {
            public const int ThroughIDictionary = 1;
            public const int ThroughIReadOnlyDictionary = 2;

            public int this[string key]
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public ICollection<string> Keys => throw new NotSupportedException();

            public ICollection<int> Values => throw new NotSupportedException();

            IEnumerable<string> IReadOnlyDictionary<string, int>.Keys => throw new NotSupportedException();

            IEnumerable<int> IReadOnlyDictionary<string, int>.Values => throw new NotSupportedException();

            public int Count => 1;

            public bool IsReadOnly => true;

            public void Add(string key, int value) => throw new NotSupportedException();

            public void Add(KeyValuePair<string, int> item) => throw new NotSupportedException();

            public void Clear() => throw new NotSupportedException();

            public bool Contains(KeyValuePair<string, int> item) => throw new NotSupportedException();

            public bool ContainsKey(string key) => throw new NotSupportedException();

            public void CopyTo(KeyValuePair<string, int>[] array, int arrayIndex) => throw new NotSupportedException();

            public bool Remove(string key) => throw new NotSupportedException();

            public bool Remove(KeyValuePair<string, int> item) => throw new NotSupportedException();

            bool IDictionary<string, int>.TryGetValue(string key, out int value)
            {
                value = ThroughIDictionary;
                return true;
            }

            bool IReadOnlyDictionary<string, int>.TryGetValue(string key, out int value)
            {
                value = ThroughIReadOnlyDictionary;
                return true;
            }

            public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => throw new NotSupportedException();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
