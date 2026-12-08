using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.TryGetValue and Result.TryGetError (behavior-contract.md, section 4): true and the
    /// payload in their own state, false and default in the other. The out value is checked in both
    /// states, for a value type and for a reference type.
    /// </summary>
    public sealed class TryGetTests
    {
        [Test]
        public void TryGetValue_OnSuccess_ReturnsTrueAndTheValue()
        {
            Assert.That(Ok.TryGetValue(out var value), Is.True);
            Assert.That(value, Is.EqualTo(Value));

            Assert.That(Result<string, string>.Success("v").TryGetValue(out var text), Is.True);
            Assert.That(text, Is.EqualTo("v"));
        }

        [Test]
        public void TryGetValue_OnFailure_ReturnsFalseAndDefault()
        {
            Assert.That(Err.TryGetValue(out var value), Is.False);
            Assert.That(value, Is.EqualTo(default(int)));

            Assert.That(Result<string, string>.Failure("e").TryGetValue(out var text), Is.False);
            Assert.That(text, Is.Null);
        }

        [Test]
        public void TryGetError_OnFailure_ReturnsTrueAndTheError()
        {
            Assert.That(Err.TryGetError(out var error), Is.True);
            Assert.That(error, Is.EqualTo(Error));

            Assert.That(Result<string, int>.Failure(7).TryGetError(out var code), Is.True);
            Assert.That(code, Is.EqualTo(7));
        }

        [Test]
        public void TryGetError_OnSuccess_ReturnsFalseAndDefault()
        {
            Assert.That(Ok.TryGetError(out var error), Is.False);
            Assert.That(error, Is.Null);

            Assert.That(Result<string, int>.Success("v").TryGetError(out var code), Is.False);
            Assert.That(code, Is.EqualTo(default(int)));
        }
    }
}
