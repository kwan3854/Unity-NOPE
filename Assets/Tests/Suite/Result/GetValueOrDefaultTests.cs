using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.GetValueOrDefault (#91, behavior-contract.md, section 4): the value of a success, the argument (or
    /// default(T) without one) of a failure, whose error is discarded. No callback, so rules S1 to S4 do not apply.
    /// </summary>
    public sealed class GetValueOrDefaultTests
    {
        [Test]
        public void GetValueOrDefault_OnSuccess_ReturnsTheValue_NotTheArgument()
        {
            Assert.That(Ok.GetValueOrDefault(42), Is.EqualTo(Value));
            Assert.That(Ok.GetValueOrDefault(), Is.EqualTo(Value));
            Assert.That(Result<int, string>.Success(0).GetValueOrDefault(42), Is.EqualTo(0));

            var item = new object();
            Assert.That(Result<object, string>.Success(item).GetValueOrDefault(new object()), Is.SameAs(item));
            Assert.That(Result<string, string>.Success(null).GetValueOrDefault("fallback"), Is.Null);
        }

        [Test]
        public void GetValueOrDefault_OnFailure_ReturnsTheArgument()
        {
            Assert.That(Err.GetValueOrDefault(42), Is.EqualTo(42));

            var fallback = new object();
            Assert.That(Result<object, string>.Failure("e").GetValueOrDefault(fallback), Is.SameAs(fallback));
        }

        [Test]
        public void GetValueOrDefault_OnFailure_WithoutAnArgument_ReturnsDefaultOfT()
        {
            Assert.That(Err.GetValueOrDefault(), Is.EqualTo(default(int)));
            Assert.That(Result<string, int>.Failure(7).GetValueOrDefault(), Is.Null);
            Assert.That(default(Result<int, string>).GetValueOrDefault(), Is.EqualTo(0));
            Assert.That(default(Result<int, string>).GetValueOrDefault(5), Is.EqualTo(5));
        }

        [Test]
        public void GetValueOrDefault_IsMatchWithTheArgumentOnFailure()
        {
            foreach (var receiver in AsyncReceivers)
            {
                Assert.That(receiver.GetValueOrDefault(-1), Is.EqualTo(receiver.Match(x => x, e => -1)), Describe(receiver));
            }
        }

        private static string Describe(Result<int, string> receiver) => NOPE.TestKit.Describe.Value(receiver);
    }
}
