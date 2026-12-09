using System;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Adapters
{
    /// <summary>
    /// The error type of the Unity adapters (#147): docs/testing/behavior-contract.md, section 12. It compiles in
    /// every build, also without Unity's built-in modules, so these tests run in every build.
    /// </summary>
    public sealed class NopeErrorTests
    {
        [Test]
        public void Constructor_KeepsKindMessageAndResponseCode()
        {
            var error = new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 404 Not Found", 404);

            Assert.That(error.Kind, Is.EqualTo(NopeErrorKind.ProtocolError));
            Assert.That(error.Message, Is.EqualTo("HTTP/1.1 404 Not Found"));
            Assert.That(error.ResponseCode, Is.EqualTo(404L));
        }

        [Test]
        public void Constructor_ResponseCodeIsZeroWhenOmitted()
        {
            Assert.That(new NopeError(NopeErrorKind.ConnectionError, "Cannot connect to destination host").ResponseCode, Is.EqualTo(0L));
        }

        [Test]
        public void Message_IsNeverNull()
        {
            Assert.That(new NopeError(NopeErrorKind.InvalidJson, null).Message, Is.SameAs(string.Empty));

            var none = default(NopeError);
            Assert.That(none.Kind, Is.EqualTo(NopeErrorKind.None));
            Assert.That(none.Message, Is.SameAs(string.Empty));
            Assert.That(none.ResponseCode, Is.EqualTo(0L));
        }

        [Test]
        public void Kind_HasStableValues()
        {
            // The numbers are public: a saved or logged kind keeps its meaning.
            Assert.That((int)NopeErrorKind.None, Is.EqualTo(0));
            Assert.That((int)NopeErrorKind.ConnectionError, Is.EqualTo(1));
            Assert.That((int)NopeErrorKind.ProtocolError, Is.EqualTo(2));
            Assert.That((int)NopeErrorKind.DataProcessingError, Is.EqualTo(3));
            Assert.That((int)NopeErrorKind.EmptyJson, Is.EqualTo(4));
            Assert.That((int)NopeErrorKind.InvalidJson, Is.EqualTo(5));
            Assert.That(Enum.GetValues(typeof(NopeErrorKind)), Has.Length.EqualTo(6));
        }

        [Test]
        public void Equality_SameKindMessageAndCode_IsEqual()
        {
            var left = new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 404 Not Found", 404);
            var right = new NopeError(NopeErrorKind.ProtocolError, new string("HTTP/1.1 404 Not Found".ToCharArray()), 404);

            Assert.That(left.Equals(right), Is.True, "Equals(NopeError)");
            Assert.That(left.Equals((object)right), Is.True, "Equals(object)");
            Assert.That(left == right, Is.True, "==");
            Assert.That(left != right, Is.False, "!=");
            Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()), "GetHashCode");
            Assert.That(new NopeError(NopeErrorKind.EmptyJson, null), Is.EqualTo(new NopeError(NopeErrorKind.EmptyJson, string.Empty)), "null is the empty message");
            Assert.That(new NopeError(NopeErrorKind.EmptyJson, null).GetHashCode(), Is.EqualTo(new NopeError(NopeErrorKind.EmptyJson, string.Empty).GetHashCode()));
        }

        [TestCase(NopeErrorKind.DataProcessingError, "HTTP/1.1 404 Not Found", 404L, TestName = "Equality_AnotherKind_IsNotEqual")]
        [TestCase(NopeErrorKind.ProtocolError, "HTTP/1.1 404 not found", 404L, TestName = "Equality_AnotherMessage_IsNotEqual_CaseSensitive")]
        [TestCase(NopeErrorKind.ProtocolError, "HTTP/1.1 404 Not Found", 410L, TestName = "Equality_AnotherResponseCode_IsNotEqual")]
        public void Equality_OneFieldDiffers_IsNotEqual(NopeErrorKind kind, string message, long responseCode)
        {
            var left = new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 404 Not Found", 404);
            var right = new NopeError(kind, message, responseCode);

            Assert.That(left.Equals(right), Is.False, "Equals(NopeError)");
            Assert.That(left.Equals((object)right), Is.False, "Equals(object)");
            Assert.That(left == right, Is.False, "==");
            Assert.That(left != right, Is.True, "!=");
        }

        [Test]
        public void Equality_WithAnotherType_IsNotEqual()
        {
            var error = new NopeError(NopeErrorKind.ConnectionError, "offline");

            Assert.That(error.Equals(null), Is.False);
            Assert.That(error.Equals("offline"), Is.False);
            Assert.That(error.Equals((object)NopeErrorKind.ConnectionError), Is.False);
        }

        [Test]
        public void HashCode_DependsOnEveryField()
        {
            var error = new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 404 Not Found", 404);

            // Different hash codes are not promised, but a hash code that ignores a field would make these equal.
            Assert.That(new NopeError(NopeErrorKind.DataProcessingError, "HTTP/1.1 404 Not Found", 404).GetHashCode(), Is.Not.EqualTo(error.GetHashCode()));
            Assert.That(new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 410 Gone", 404).GetHashCode(), Is.Not.EqualTo(error.GetHashCode()));
            Assert.That(new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 404 Not Found", 410).GetHashCode(), Is.Not.EqualTo(error.GetHashCode()));
        }

        [Test]
        public void ToString_NamesKindAndMessage_AndTheResponseCodeWhenThereIsOne()
        {
            Assert.That(new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 404 Not Found", 404).ToString(), Is.EqualTo("ProtocolError (404): HTTP/1.1 404 Not Found"));
            Assert.That(new NopeError(NopeErrorKind.EmptyJson, "The JSON text is null, empty or white space.").ToString(), Is.EqualTo("EmptyJson: The JSON text is null, empty or white space."));
            Assert.That(default(NopeError).ToString(), Is.EqualTo("None: "));
        }

        [Test]
        public void Result_ComparesNopeErrorsByValue()
        {
            var failure = Result<int, NopeError>.Failure(new NopeError(NopeErrorKind.ConnectionError, "offline"));

            Expect.Equal(failure, Result<int, NopeError>.Failure(new NopeError(NopeErrorKind.ConnectionError, "offline")));
            Expect.NotEqual(failure, Result<int, NopeError>.Failure(new NopeError(NopeErrorKind.ConnectionError, "refused")));
        }
    }
}
