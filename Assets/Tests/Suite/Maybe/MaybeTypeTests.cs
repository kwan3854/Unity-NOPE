using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Contract tests for the <see cref="Maybe{T}"/> readonly struct (docs/testing/behavior-contract.md, section 2).
    /// </summary>
    public sealed class MaybeTypeTests
    {
        private static readonly int[] FirstArray = { 1, 2 };
        private static readonly int[] SecondArray = { 1, 2 };

        [Test]
        public void Maybe_From_NonNullValue_HasValueAndStoresIt()
        {
            var fromInt = Maybe<int>.From(42);
            Assert.That(fromInt.HasValue, Is.True);
            Assert.That(fromInt.HasNoValue, Is.False);
            Assert.That(fromInt.Value, Is.EqualTo(42));

            var fromZero = Maybe<int>.From(0);
            Assert.That(fromZero.HasValue, Is.True);
            Assert.That(fromZero.HasNoValue, Is.False);
            Assert.That(fromZero.Value, Is.EqualTo(0));

            var fromString = Maybe<string>.From("test value");
            Assert.That(fromString.HasValue, Is.True);
            Assert.That(fromString.HasNoValue, Is.False);
            Assert.That(fromString.Value, Is.EqualTo("test value"));

            var item = new ReferenceItem(7);
            var fromRef = Maybe<ReferenceItem>.From(item);
            Assert.That(fromRef.HasValue, Is.True);
            Assert.That(fromRef.HasNoValue, Is.False);
            Assert.That(fromRef.Value, Is.SameAs(item));

            var fromNullable = Maybe<int?>.From(42);
            Assert.That(fromNullable.HasValue, Is.True);
            Assert.That(fromNullable.HasNoValue, Is.False);
            Assert.That(fromNullable.Value, Is.EqualTo(42));

            var fromNullableZero = Maybe<int?>.From(0);
            Assert.That(fromNullableZero.HasValue, Is.True);
            Assert.That(fromNullableZero.HasNoValue, Is.False);
            Assert.That(fromNullableZero.Value, Is.EqualTo(0));
        }

        [Test]
        public void Maybe_From_Null_ReturnsNone()
        {
            var fromNullString = Maybe<string>.From(null);
            Assert.That(fromNullString.HasValue, Is.False);
            Assert.That(fromNullString.HasNoValue, Is.True);
            Expect.Equal(fromNullString, Maybe<string>.None);

            var fromNullObject = Maybe<object>.From(null);
            Assert.That(fromNullObject.HasValue, Is.False);
            Assert.That(fromNullObject.HasNoValue, Is.True);
            Expect.Equal(fromNullObject, Maybe<object>.None);

            var fromNullNullable = Maybe<int?>.From(null);
            Assert.That(fromNullNullable.HasValue, Is.False);
            Assert.That(fromNullNullable.HasNoValue, Is.True);
            Expect.Equal(fromNullNullable, Maybe<int?>.None);
        }

        [Test]
        public void Maybe_ImplicitConversion_NonNullValue_HasValueAndStoresIt()
        {
            Maybe<int> fromInt = 10;
            Assert.That(fromInt.HasValue, Is.True);
            Assert.That(fromInt.HasNoValue, Is.False);
            Assert.That(fromInt.Value, Is.EqualTo(10));

            Maybe<int> fromZero = 0;
            Assert.That(fromZero.HasValue, Is.True);
            Assert.That(fromZero.HasNoValue, Is.False);
            Assert.That(fromZero.Value, Is.EqualTo(0));

            Maybe<string> fromString = "hello";
            Assert.That(fromString.HasValue, Is.True);
            Assert.That(fromString.HasNoValue, Is.False);
            Assert.That(fromString.Value, Is.EqualTo("hello"));

            int? nullableValue = 7;
            Maybe<int?> fromNullable = nullableValue;
            Assert.That(fromNullable.HasValue, Is.True);
            Assert.That(fromNullable.HasNoValue, Is.False);
            Assert.That(fromNullable.Value, Is.EqualTo(7));
        }

        [Test]
        public void Maybe_ImplicitConversion_Null_ReturnsNone()
        {
            string nullString = null;
            Maybe<string> fromNullString = nullString;
            Assert.That(fromNullString.HasValue, Is.False);
            Assert.That(fromNullString.HasNoValue, Is.True);
            Expect.Equal(fromNullString, Maybe<string>.None);

            int? nullInt = null;
            Maybe<int?> fromNullNullable = nullInt;
            Assert.That(fromNullNullable.HasValue, Is.False);
            Assert.That(fromNullNullable.HasNoValue, Is.True);
            Expect.Equal(fromNullNullable, Maybe<int?>.None);
        }

        [Test]
        public void Maybe_None_AndDefault_HaveNoValueAndAreEqual()
        {
            var none = Maybe<int>.None;
            Maybe<int> defaultInt = default;
            Maybe<string> defaultString = default;

            Assert.That(none.HasValue, Is.False);
            Assert.That(none.HasNoValue, Is.True);
            Assert.That(defaultInt.HasValue, Is.False);
            Assert.That(defaultInt.HasNoValue, Is.True);
            Assert.That(defaultString.HasValue, Is.False);
            Assert.That(defaultString.HasNoValue, Is.True);
            Expect.Equal(defaultInt, Maybe<int>.None);
            Expect.Equal(defaultString, Maybe<string>.None);
        }

        [Test]
        public void Maybe_Value_OnNone_ThrowsInvalidOperationWithContractMessage()
        {
            const string expectedMessage = "No value in Maybe.";

            var fromNone = Assert.Throws<InvalidOperationException>(() => { var _ = Maybe<int>.None.Value; });
            var fromDefault = Assert.Throws<InvalidOperationException>(() => { var _ = default(Maybe<double>).Value; });
            var fromNullRef = Assert.Throws<InvalidOperationException>(() => { var _ = Maybe<string>.From(null).Value; });
            var fromNullNullable = Assert.Throws<InvalidOperationException>(() => { var _ = Maybe<int?>.From(null).Value; });
            Maybe<string> fromImplicitNull = (string)null;
            var fromImplicit = Assert.Throws<InvalidOperationException>(() => { var _ = fromImplicitNull.Value; });

            Assert.That(fromNone.Message, Is.EqualTo(expectedMessage));
            Assert.That(fromDefault.Message, Is.EqualTo(expectedMessage));
            Assert.That(fromNullRef.Message, Is.EqualTo(expectedMessage));
            Assert.That(fromNullNullable.Message, Is.EqualTo(expectedMessage));
            Assert.That(fromImplicit.Message, Is.EqualTo(expectedMessage));
        }

        [Test]
        public void Maybe_EqualsAndOperators_CompareStateAndPayloadByDefaultComparer()
        {
            // Same value
            var a = Maybe<int>.From(42);
            var b = Maybe<int>.From(42);
            Assert.That(a.Equals(b), Is.True);
            Assert.That(a == b, Is.True);
            Assert.That(a != b, Is.False);

            // Different value
            var c = Maybe<int>.From(43);
            Assert.That(a.Equals(c), Is.False);
            Assert.That(a == c, Is.False);
            Assert.That(a != c, Is.True);

            // Two None
            var none1 = Maybe<string>.None;
            var none2 = Maybe<string>.None;
            Assert.That(none1.Equals(none2), Is.True);
            Assert.That(none1 == none2, Is.True);
            Assert.That(none1 != none2, Is.False);

            // Value and None in both directions
            var hello = Maybe<string>.From("Hello");
            Assert.That(hello.Equals(none1), Is.False);
            Assert.That(hello == none1, Is.False);
            Assert.That(hello != none1, Is.True);
            Assert.That(none1.Equals(hello), Is.False);
            Assert.That(none1 == hello, Is.False);
            Assert.That(none1 != hello, Is.True);

            // EqualityComparer<T>.Default: strings compare by content, arrays by reference
            var s1 = Maybe<string>.From("ab");
            var s2 = Maybe<string>.From(new string(new[] { 'a', 'b' }));
            Assert.That(s1.Equals(s2), Is.True);
            Assert.That(s1 == s2, Is.True);

            var arr1 = Maybe<int[]>.From(FirstArray);
            var arr1Again = Maybe<int[]>.From(FirstArray);
            var arr2 = Maybe<int[]>.From(SecondArray);
            Assert.That(arr1.Equals(arr1Again), Is.True);
            Assert.That(arr1.Equals(arr2), Is.False);
            Assert.That(arr1 == arr2, Is.False);
            Assert.That(arr1 != arr2, Is.True);

            // Custom IEquatable<T>
            var key1 = Maybe<CaseInsensitiveKey>.From(new CaseInsensitiveKey("abc"));
            var key2 = Maybe<CaseInsensitiveKey>.From(new CaseInsensitiveKey("ABC"));
            var key3 = Maybe<CaseInsensitiveKey>.From(new CaseInsensitiveKey("xyz"));
            Assert.That(key1.Equals(key2), Is.True);
            Assert.That(key1.Equals(key3), Is.False);
        }

        [Test]
        public void Maybe_Equals_FromDefaultAndNone_AreNotEqual()
        {
            var fromZero = Maybe<int>.From(0);
            var noneInt = Maybe<int>.None;
            Assert.That(fromZero.Equals(noneInt), Is.False);
            Assert.That(noneInt.Equals(fromZero), Is.False);
            Assert.That(fromZero == noneInt, Is.False);
            Assert.That(noneInt == fromZero, Is.False);
            Assert.That(fromZero != noneInt, Is.True);
            Assert.That(noneInt != fromZero, Is.True);

            var fromFalse = Maybe<bool>.From(false);
            var noneBool = Maybe<bool>.None;
            Assert.That(fromFalse.Equals(noneBool), Is.False);
            Assert.That(noneBool.Equals(fromFalse), Is.False);
            Assert.That(fromFalse == noneBool, Is.False);
            Assert.That(fromFalse != noneBool, Is.True);
        }

        [Test]
        public void Maybe_EqualsObject_TrueOnlyForEqualBoxedMaybeOfSameType()
        {
            var fortyTwo = Maybe<int>.From(42);
            var fortyThree = Maybe<int>.From(43);
            var noneInt = Maybe<int>.None;

            Assert.That(fortyTwo.Equals((object)Maybe<int>.From(42)), Is.True);
            Assert.That(noneInt.Equals((object)Maybe<int>.None), Is.True);
            Assert.That(fortyTwo.Equals((object)fortyThree), Is.False);
            Assert.That(fortyTwo.Equals((object)noneInt), Is.False);
            Assert.That(noneInt.Equals((object)fortyTwo), Is.False);
            Assert.That(noneInt.Equals((object)Maybe<int>.From(0)), Is.False);

            Assert.That(fortyTwo.Equals((object)null), Is.False);
            Assert.That(noneInt.Equals((object)null), Is.False);
            Assert.That(fortyTwo.Equals((object)42), Is.False);
            Assert.That(Maybe<string>.From("a").Equals((object)"a"), Is.False);
            Assert.That(fortyTwo.Equals((object)Maybe<long>.From(42L)), Is.False);
            Assert.That(noneInt.Equals((object)Maybe<string>.None), Is.False);
        }

        [Test]
        public void Maybe_GetHashCode_ReturnsPayloadHashOrZeroForNone_AndFromZeroCollidesWithoutEquality()
        {
            Assert.That(Maybe<int>.None.GetHashCode(), Is.EqualTo(0));
            Assert.That(Maybe<string>.None.GetHashCode(), Is.EqualTo(0));
            Assert.That(default(Maybe<int>).GetHashCode(), Is.EqualTo(0));

            Assert.That(Maybe<int>.From(42).GetHashCode(), Is.EqualTo(42.GetHashCode()));
            Assert.That(Maybe<int>.From(42).GetHashCode(), Is.EqualTo(Maybe<int>.From(42).GetHashCode()));
            Assert.That(Maybe<string>.From("hello").GetHashCode(), Is.EqualTo("hello".GetHashCode()));
            Assert.That(Maybe<int>.None.GetHashCode(), Is.EqualTo(Maybe<int>.None.GetHashCode()));

            var fromZero = Maybe<int>.From(0);
            var none = Maybe<int>.None;
            Assert.That(fromZero.GetHashCode(), Is.EqualTo(0));
            Assert.That(none.GetHashCode(), Is.EqualTo(0));
            Assert.That(fromZero.Equals(none), Is.False);
            Assert.That(fromZero == none, Is.False);
        }

        [Test]
        public void Maybe_ToString_IsNotOverridden_Issue62()
        {
            // CoreCLR's ValueType.ToString() returns Type.ToString(); Mono's returns Type.FullName.
            var fromValue = Maybe<int>.From(42).ToString();
            var fromNone = Maybe<int>.None.ToString();

            Assert.That(typeof(Maybe<int>).GetMethod(nameof(object.ToString), Type.EmptyTypes).DeclaringType, Is.EqualTo(typeof(ValueType)));
            Assert.That(fromValue, Is.EqualTo(fromNone));
            Assert.That(fromValue, Does.StartWith("NOPE.Runtime.Core.Maybe.Maybe`1["));
            Assert.That(fromValue, Does.Not.Contain("42"));
            Assert.That(fromValue, Is.EqualTo(typeof(Maybe<int>).ToString()).Or.EqualTo(typeof(Maybe<int>).FullName));
        }

#if UNITY_5_3_OR_NEWER
        [Test]
        [Category("UnityOnly")]
        public void Maybe_From_DestroyedUnityObject_HasValue_Issue41_Issue62()
        {
            var go = new UnityEngine.GameObject("nope-maybe-type-test");
            UnityEngine.Object.DestroyImmediate(go);

            Assert.That(go == null, Is.True, "Unity's overloaded == reports a destroyed object as null");
            var maybe = Maybe<UnityEngine.GameObject>.From(go);
            Assert.That(maybe.HasValue, Is.True);
            Assert.That(maybe.HasNoValue, Is.False);
            Assert.That(maybe.Value, Is.SameAs(go));
        }
#endif

        private sealed class ReferenceItem
        {
            public ReferenceItem(int id)
            {
                Id = id;
            }

            public int Id { get; }
        }

        private readonly struct CaseInsensitiveKey : IEquatable<CaseInsensitiveKey>
        {
            private readonly string _text;

            public CaseInsensitiveKey(string text)
            {
                _text = text;
            }

            public bool Equals(CaseInsensitiveKey other) => string.Equals(_text, other._text, StringComparison.OrdinalIgnoreCase);

            public override bool Equals(object obj) => obj is CaseInsensitiveKey other && Equals(other);

            public override int GetHashCode() => _text == null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(_text);
        }
    }
}
