using System;
using NOPE.Runtime.Core.Maybe;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.GetValueOrThrow (docs/testing/behavior-contract.md, section 6).
    /// </summary>
    public sealed class GetValueOrThrowTests
    {
        [Test]
        public void GetValueOrThrow_WithValue_ReturnsContainedValue()
        {
            Assert.That(Maybe<int>.From(123).GetValueOrThrow(), Is.EqualTo(123));
            Assert.That(Maybe<int>.From(0).GetValueOrThrow(), Is.EqualTo(0));
            Assert.That(Maybe<int>.From(123).GetValueOrThrow(new ArgumentException("unused")), Is.EqualTo(123));
        }

        [Test]
        public void GetValueOrThrow_WithNone_WithoutCustomException_ThrowsInvalidOperationWithContractMessage()
        {
            const string expectedMessage = "No value present in Maybe.";

            var omitted = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.GetValueOrThrow());
            var explicitNull = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.GetValueOrThrow(null));

            Assert.That(omitted.Message, Is.EqualTo(expectedMessage));
            Assert.That(explicitNull.Message, Is.EqualTo(expectedMessage));
        }

        [Test]
        public void GetValueOrThrow_WithNone_WithCustomException_ThrowsSameInstance()
        {
            var customArgument = new ArgumentException("Custom error");
            var thrownArgument = Assert.Throws<ArgumentException>(() => Maybe<int>.None.GetValueOrThrow(customArgument));
            Assert.That(thrownArgument, Is.SameAs(customArgument));

            var customInvalidOp = new InvalidOperationException("Different message");
            var thrownInvalidOp = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.GetValueOrThrow(customInvalidOp));
            Assert.That(thrownInvalidOp, Is.SameAs(customInvalidOp));
        }
    }
}
