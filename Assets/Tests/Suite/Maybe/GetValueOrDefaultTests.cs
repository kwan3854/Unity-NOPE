using NOPE.Runtime.Core.Maybe;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.GetValueOrDefault (docs/testing/behavior-contract.md, section 6).
    /// </summary>
    public sealed class GetValueOrDefaultTests
    {
        [Test]
        public void GetValueOrDefault_WithValue_ReturnsContainedValue()
        {
            Assert.That(Maybe<int>.From(42).GetValueOrDefault(), Is.EqualTo(42));
            Assert.That(Maybe<string>.From("Hello").GetValueOrDefault("Default"), Is.EqualTo("Hello"));
            Assert.That(Maybe<int>.From(0).GetValueOrDefault(99), Is.EqualTo(0));
        }

        [Test]
        public void GetValueOrDefault_WithNone_WithoutArgument_ReturnsTypeDefault()
        {
            Assert.That(Maybe<int>.None.GetValueOrDefault(), Is.EqualTo(default(int)));
            Assert.That(Maybe<string>.None.GetValueOrDefault(), Is.Null);
        }

        [Test]
        public void GetValueOrDefault_WithNone_WithArgument_ReturnsProvidedDefault()
        {
            Assert.That(Maybe<string>.None.GetValueOrDefault("Fallback"), Is.EqualTo("Fallback"));
            Assert.That(Maybe<int>.None.GetValueOrDefault(99), Is.EqualTo(99));
        }
    }
}
