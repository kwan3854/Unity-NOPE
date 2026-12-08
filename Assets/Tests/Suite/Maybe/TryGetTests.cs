using NOPE.Runtime.Core.Maybe;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.TryGetValue (docs/testing/behavior-contract.md, section 6).
    /// </summary>
    public sealed class TryGetTests
    {
        [Test]
        public void TryGetValue_WithValue_ReturnsTrueAndOutputsValue()
        {
            var foundInt = Maybe<int>.From(42).TryGetValue(out var intValue);
            Assert.That(foundInt, Is.True);
            Assert.That(intValue, Is.EqualTo(42));

            var foundZero = Maybe<int>.From(0).TryGetValue(out var zeroValue);
            Assert.That(foundZero, Is.True);
            Assert.That(zeroValue, Is.EqualTo(0));

            var item = new ReferenceItem(7);
            var foundRef = Maybe<ReferenceItem>.From(item).TryGetValue(out var refValue);
            Assert.That(foundRef, Is.True);
            Assert.That(refValue, Is.SameAs(item));
        }

        [Test]
        public void TryGetValue_WithNone_ReturnsFalseAndOutputsDefault()
        {
            var intValue = 99;
            var foundInt = Maybe<int>.None.TryGetValue(out intValue);
            Assert.That(foundInt, Is.False);
            Assert.That(intValue, Is.EqualTo(default(int)));

            var objValue = new object();
            var foundFromNull = Maybe<object>.From(null).TryGetValue(out objValue);
            Assert.That(foundFromNull, Is.False);
            Assert.That(objValue, Is.Null);

            var refValue = new ReferenceItem(1);
            var foundRef = Maybe<ReferenceItem>.None.TryGetValue(out refValue);
            Assert.That(foundRef, Is.False);
            Assert.That(refValue, Is.Null);

            int? nullableValue = 12;
            var foundNullable = Maybe<int?>.From(null).TryGetValue(out nullableValue);
            Assert.That(foundNullable, Is.False);
            Assert.That(nullableValue, Is.Null);
        }

        private sealed class ReferenceItem
        {
            public ReferenceItem(int value)
            {
                Value = value;
            }

            public int Value { get; }
        }
    }
}
